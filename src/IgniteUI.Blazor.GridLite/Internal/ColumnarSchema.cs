using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace IgniteUI.Blazor.Controls.Internal;

/// <summary>
/// Encodes <c>Data</c> items into a <see cref="ColumnarBatch"/> that the client turns into the same rows
/// <c>JSON.parse</c> gives for <see cref="AppValueSerializer"/>'s output. Columns come from that serializer's contract
/// for <typeparamref name="TItem"/>, built once per type.
/// </summary>
/// <remarks>
/// <para>Supported property types: string, the numeric primitives, bool, DateTime, DateTimeOffset, DateOnly, enums
/// without a converter, their nullables, and classes made of these (nested objects, each a column of its own whose
/// properties follow it). Any other type, a class that contains itself, or a contract feature that changes the output
/// (converter, number handling, extension data, polymorphism, callbacks, fields, a <c>__proto__</c> key), makes
/// <see cref="Instance"/> null and the type goes as JSON; <see cref="UnsupportedReason"/> says why.</para>
/// <para>A data set with a null item or a non-finite number goes as JSON too, which writes or throws as before.</para>
/// </remarks>
internal sealed class ColumnarSchema<TItem> where TItem : class
{
    // Every date format is at most this long ("9999-12-31T23:59:59.9999999+14:00").
    private const int MaxDateLength = 33;

    private static readonly (ColumnarSchema<TItem>? Schema, string? Reason) Built = Build();

    private readonly NumberColumn[] numberColumns;
    private readonly TextColumn[] textColumns;
    private readonly string[] names;
    private readonly int[] kinds;
    private readonly int[] parents;

    private ColumnarSchema(Column[] columns)
    {
        names = [.. columns.Select(c => c.Name)];
        kinds = [.. columns.Select(c => c.Kind)];
        parents = [.. columns.Select(c => c.Parent)];
        numberColumns = [.. columns.OfType<NumberColumn>()];
        textColumns = [.. columns.OfType<TextColumn>()];
    }

    /// <summary>The schema for <typeparamref name="TItem"/>, or null when it has to go as JSON.</summary>
    public static ColumnarSchema<TItem>? Instance => Built.Schema;

    /// <summary>Why <see cref="Instance"/> is null.</summary>
    public static string? UnsupportedReason => Built.Reason;

    /// <summary>
    /// Encodes <paramref name="data"/>, enumerating it once. On false, <paramref name="items"/> holds what was read,
    /// for the JSON path.
    /// </summary>
    public static bool TryEncode(IEnumerable<TItem> data, [NotNullWhen(true)] out ColumnarBatch? batch, out IEnumerable<TItem> items)
    {
        items = data;
        batch = null;
        if (Instance is not { } schema)
        {
            return false;
        }

        ReadOnlySpan<TItem> rows;
        switch (data)
        {
            case TItem[] array:
                rows = array;
                break;
            case List<TItem> list:
                rows = CollectionsMarshal.AsSpan(list);
                break;
            default:
                var copy = data.ToArray();
                items = copy;
                rows = copy;
                break;
        }

        return schema.TryEncode(rows, out batch);
    }

    /// <summary>Encodes <paramref name="rows"/>; false for a null item or a value JSON cannot write.</summary>
    public bool TryEncode(ReadOnlySpan<TItem> rows, [NotNullWhen(true)] out ColumnarBatch? batch)
    {
        batch = null;
        foreach (var row in rows)
        {
            if (row is null)
            {
                return false;
            }
        }

        var n = rows.Length;
        var result = new ColumnarBatch(n, names, kinds, parents, numberColumns.Length, textColumns.Length, n * textColumns.Length * 16);
        try
        {
            var numbers = result.Numbers;
            for (var c = 0; c < numberColumns.Length; c++)
            {
                if (!numberColumns[c].Fill(rows, numbers.Slice(c * n, n)))
                {
                    return false;
                }
            }

            var lengths = result.Lengths;
            for (var c = 0; c < textColumns.Length; c++)
            {
                textColumns[c].Fill(rows, result, lengths.Slice(c * n, n));
            }

            ReplaceLoneSurrogates(result.Chars, lengths);
            batch = result;
            result = null;
            return true;
        }
        finally
        {
            result?.Dispose();
        }
    }

    /// <summary>
    /// System.Text.Json writes an unpaired surrogate as U+FFFD. Done per string: the client's single decode would pair a
    /// high surrogate ending one string with a low one starting the next.
    /// </summary>
    private static void ReplaceLoneSurrogates(Span<char> chars, ReadOnlySpan<int> lengths)
    {
        if (chars.IndexOfAnyInRange('\uD800', '\uDFFF') < 0)
        {
            return;
        }

        var at = 0;
        foreach (var length in lengths)
        {
            if (length <= 0)
            {
                continue;
            }

            var value = chars.Slice(at, length);
            at += length;
            for (var i = 0; i < value.Length; i++)
            {
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    i++;
                }
                else if (char.IsSurrogate(value[i]))
                {
                    value[i] = '\uFFFD';
                }
            }
        }
    }

    private static (ColumnarSchema<TItem>?, string?) Build()
    {
        try
        {
            var columns = new List<Column>();
            var reason = AddColumns(AppValueSerializer.GetTypeInfo(typeof(TItem)), [], -1, [], columns);
            return reason is null ? (new ColumnarSchema<TItem>([.. columns]), null) : (null, reason);
        }
        catch (Exception ex)
        {
            // Metadata or getter binding failed (duplicate names, say): the JSON path reports it.
            return (null, ex.Message);
        }
    }

    /// <summary>
    /// Adds a column per property <paramref name="info"/> writes, depth first, in the order they are written.
    /// <paramref name="path"/> holds the getters from the item to this object. Returns why the type cannot be encoded.
    /// </summary>
    private static string? AddColumns(JsonTypeInfo info, MethodInfo[] path, int parent, HashSet<Type> expanding, List<Column> columns)
    {
        if (info.Kind != JsonTypeInfoKind.Object)
        {
            return $"{info.Type} is not written as a JSON object with properties ({info.Kind}).";
        }

        if (info.PolymorphismOptions is not null || info.NumberHandling is not null
            || info.OnSerializing is not null || info.OnSerialized is not null)
        {
            return $"{info.Type} uses polymorphism, number handling or serialization callbacks.";
        }

        if (!expanding.Add(info.Type))
        {
            return $"{info.Type} contains itself.";
        }

        foreach (var p in info.Properties)
        {
            // No getter: never written ([JsonIgnore], a set-only or non-public-get property).
            if (p.Get is null)
            {
                continue;
            }

            if (p.IsExtensionData || p.CustomConverter is not null || p.NumberHandling is not null)
            {
                return $"{p.Name} has extension data, a custom converter or number handling.";
            }

            if (p.AttributeProvider is not PropertyInfo { GetMethod: { } getter } property)
            {
                return $"{p.Name} is not a property with a getter (an included field?).";
            }

            // An assignment to row["__proto__"] would set the prototype, where JSON.parse adds a key.
            if (p.Name == "__proto__")
            {
                return "A key named __proto__.";
            }

            if (!TryGetMissingRule(p, property, out var missingAsNull, out var skipDefault))
            {
                return $"{p.Name} has an ignore condition that is not supported.";
            }

            MethodInfo[] getters = [.. path, getter];
            var column = CreateColumn(p.Name, p.PropertyType, getters, missingAsNull, skipDefault);
            if (column is not null)
            {
                column.Parent = parent;
                columns.Add(column);
                continue;
            }

            if (!p.PropertyType.IsClass)
            {
                return $"{p.Name} is of type {p.PropertyType}, which has no column kind.";
            }

            var index = columns.Count;
            columns.Add(new ObjectColumn(p.Name, missingAsNull, Compile<object?>(getters)) { Parent = parent });
            var reason = AddColumns(AppValueSerializer.GetTypeInfo(p.PropertyType), getters, index, expanding, columns);
            if (reason is not null)
            {
                return reason;
            }
        }

        expanding.Remove(info.Type);
        return null;
    }

    /// <summary>
    /// Whether a missing value is written as null and whether defaults count as missing. Without its own condition, a
    /// property follows the serializer's <c>WhenWritingNull</c>.
    /// </summary>
    private static bool TryGetMissingRule(JsonPropertyInfo p, PropertyInfo property, out bool missingAsNull, out bool skipDefault)
    {
        missingAsNull = false;
        skipDefault = false;
        if (p.ShouldSerialize is null)
        {
            return true;
        }

        switch (property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition)
        {
            case JsonIgnoreCondition.Never:
                missingAsNull = true;
                return true;
            case JsonIgnoreCondition.WhenWritingNull:
                return true;
            case JsonIgnoreCondition.WhenWritingDefault:
                skipDefault = true;
                return true;
            default:
                return false;
        }
    }

    /// <summary>A column for a value property, or null when its type is not one (a nested object, or unsupported).</summary>
    private static Column? CreateColumn(string name, Type type, MethodInfo[] getters, bool missingAsNull, bool skipDefault)
    {
        if (type == typeof(string))
            return new StringColumn(name, missingAsNull, Compile<string?>(getters));
        if (type == typeof(bool))
            return new BooleanColumn(name, missingAsNull, Compile<bool>(getters), skipDefault);
        if (type == typeof(bool?))
            return new NullableBooleanColumn(name, missingAsNull, Compile<bool?>(getters));

        if (type == typeof(DateTime))
            return new DateColumn<DateTime>(name, missingAsNull, Compile<DateTime>(getters), skipDefault);
        if (type == typeof(DateTime?))
            return new NullableDateColumn<DateTime>(name, missingAsNull, Compile<DateTime?>(getters));
        if (type == typeof(DateTimeOffset))
            return new DateColumn<DateTimeOffset>(name, missingAsNull, Compile<DateTimeOffset>(getters), skipDefault);
        if (type == typeof(DateTimeOffset?))
            return new NullableDateColumn<DateTimeOffset>(name, missingAsNull, Compile<DateTimeOffset?>(getters));
        if (type == typeof(DateOnly))
            return new DateColumn<DateOnly>(name, missingAsNull, Compile<DateOnly>(getters), skipDefault);
        if (type == typeof(DateOnly?))
            return new NullableDateColumn<DateOnly>(name, missingAsNull, Compile<DateOnly?>(getters));

        var valueType = Nullable.GetUnderlyingType(type);
        var nullable = valueType is not null;
        valueType ??= type;

        // Enums are written as numbers: read as their underlying type (the getter converts).
        if (valueType.IsEnum)
        {
            // A converter on the enum type (JsonStringEnumConverter, say) changes what is written.
            if (valueType.IsDefined(typeof(JsonConverterAttribute), inherit: false))
            {
                return null;
            }

            valueType = Enum.GetUnderlyingType(valueType);
        }

        return Number<int>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<double>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<long>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<float>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<decimal>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<short>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<byte>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<sbyte>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<ushort>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<uint>(name, valueType, nullable, getters, missingAsNull, skipDefault)
            ?? Number<ulong>(name, valueType, nullable, getters, missingAsNull, skipDefault);
    }

    private static Column? Number<TValue>(string name, Type valueType, bool nullable, MethodInfo[] getters, bool missingAsNull, bool skipDefault)
        where TValue : struct, INumberBase<TValue>
        => valueType != typeof(TValue) ? null
            : nullable ? new NullableNumberColumn<TValue>(name, missingAsNull, Compile<TValue?>(getters))
            : new NumberColumn<TValue>(name, missingAsNull, Compile<TValue>(getters), skipDefault);

    /// <summary>
    /// Compiles <c>item =&gt; item.A.B.C</c> over <paramref name="getters"/>, converted to <typeparamref name="TValue"/>
    /// (an enum to its underlying type). A null object on the way gives the default: that object's column marks it
    /// missing, and the client skips what is under it.
    /// </summary>
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
        Justification = "Where dynamic code is not supported, Compile falls back to the expression interpreter.")]
    private static Func<TItem, TValue> Compile<TValue>(MethodInfo[] getters)
    {
        var item = Expression.Parameter(typeof(TItem), "item");
        var done = Expression.Label(typeof(TValue));
        var locals = new List<ParameterExpression>();
        var body = new List<Expression>();
        Expression current = item;
        for (var i = 0; i < getters.Length - 1; i++)
        {
            var local = Expression.Variable(getters[i].ReturnType);
            locals.Add(local);
            body.Add(Expression.Assign(local, Expression.Call(current, getters[i])));
            // ReferenceEqual: a class's own == operator must not run here.
            body.Add(Expression.IfThen(Expression.ReferenceEqual(local, Expression.Constant(null)),
                Expression.Return(done, Expression.Default(typeof(TValue)))));
            current = local;
        }

        Expression value = Expression.Call(current, getters[^1]);
        if (value.Type != typeof(TValue))
        {
            value = Expression.Convert(value, typeof(TValue));
        }

        body.Add(Expression.Label(done, value));
        return Expression.Lambda<Func<TItem, TValue>>(Expression.Block(locals, body), item).Compile();
    }

    /// <summary>
    /// The double <c>JSON.parse</c> gives for System.Text.Json's text of the value. Floats and decimals go through that
    /// text; integers convert directly. Non-finite values pass through for the caller to reject.
    /// </summary>
    private static double ToDouble<TValue>(TValue value) where TValue : struct, INumberBase<TValue>
    {
        if (typeof(TValue) == typeof(float))
        {
            var single = Unsafe.As<TValue, float>(ref value);
            return float.IsFinite(single) ? ParseText(single) : single;
        }

        if (typeof(TValue) == typeof(decimal))
        {
            return ParseText(Unsafe.As<TValue, decimal>(ref value));
        }

        return double.CreateTruncating(value);
    }

    private static double ParseText<TValue>(TValue value) where TValue : ISpanFormattable
    {
        Span<char> text = stackalloc char[64];
        value.TryFormat(text, out var written, default, CultureInfo.InvariantCulture);
        return double.Parse(text[..written], NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// System.Text.Json's date text: "O" with trailing fraction zeros dropped, and the dot when none remain.
    /// A <see cref="DateTimeOffset"/> keeps "+00:00" rather than "Z".
    /// </summary>
    private static int FormatDate<TValue>(TValue value, Span<char> dest)
    {
        int written;
        if (typeof(TValue) == typeof(DateOnly))
        {
            Unsafe.As<TValue, DateOnly>(ref value).TryFormat(dest, out written, "O", CultureInfo.InvariantCulture);
            return written;
        }

        if (typeof(TValue) == typeof(DateTime))
        {
            Unsafe.As<TValue, DateTime>(ref value).TryFormat(dest, out written, "O", CultureInfo.InvariantCulture);
        }
        else
        {
            Unsafe.As<TValue, DateTimeOffset>(ref value).TryFormat(dest, out written, "O", CultureInfo.InvariantCulture);
        }

        // "yyyy-MM-ddTHH:mm:ss.fffffff" then "", "Z" or "+hh:mm": the fraction digits are 20..26.
        const int FractionStart = 20, FractionEnd = 27;
        var last = FractionEnd - 1;
        while (last >= FractionStart && dest[last] == '0')
        {
            last--;
        }

        var keep = last >= FractionStart ? last + 1 : FractionStart - 1;
        if (keep == FractionEnd)
        {
            return written;
        }

        dest[FractionEnd..written].CopyTo(dest[keep..]);
        return written - (FractionEnd - keep);
    }

    private abstract class Column(string name, int kind, bool missingAsNull)
    {
        public string Name { get; } = name;

        /// <summary>The index of the nested object's column this property belongs to; -1 for the item itself.</summary>
        public int Parent { get; set; } = -1;

        public int Kind { get; } = missingAsNull ? kind | ColumnarKind.MissingAsNull : kind;
    }

    private abstract class NumberColumn(string name, int kind, bool missingAsNull) : Column(name, kind, missingAsNull)
    {
        /// <summary>Fills one double per row, NaN for a missing value; false on a value JSON cannot write.</summary>
        public abstract bool Fill(ReadOnlySpan<TItem> rows, Span<double> dest);
    }

    private abstract class TextColumn(string name, bool missingAsNull) : Column(name, ColumnarKind.String, missingAsNull)
    {
        /// <summary>Appends each row's text to the batch and its length to <paramref name="lengths"/>, -1 for a missing value.</summary>
        public abstract void Fill(ReadOnlySpan<TItem> rows, ColumnarBatch batch, Span<int> lengths);
    }

    private sealed class NumberColumn<TValue>(string name, bool missingAsNull, Func<TItem, TValue> get, bool skipDefault)
        : NumberColumn(name, ColumnarKind.Number, missingAsNull) where TValue : struct, INumberBase<TValue>
    {
        public override bool Fill(ReadOnlySpan<TItem> rows, Span<double> dest)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                var value = get(rows[i]);
                var number = ToDouble(value);
                if (!double.IsFinite(number))
                {
                    return false;
                }

                dest[i] = skipDefault && EqualityComparer<TValue>.Default.Equals(value, default) ? double.NaN : number;
            }

            return true;
        }
    }

    private sealed class NullableNumberColumn<TValue>(string name, bool missingAsNull, Func<TItem, TValue?> get)
        : NumberColumn(name, ColumnarKind.Number, missingAsNull) where TValue : struct, INumberBase<TValue>
    {
        public override bool Fill(ReadOnlySpan<TItem> rows, Span<double> dest)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                if (get(rows[i]) is not { } value)
                {
                    dest[i] = double.NaN;
                    continue;
                }

                var number = ToDouble(value);
                if (!double.IsFinite(number))
                {
                    return false;
                }

                dest[i] = number;
            }

            return true;
        }
    }

    private sealed class BooleanColumn(string name, bool missingAsNull, Func<TItem, bool> get, bool skipDefault)
        : NumberColumn(name, ColumnarKind.Boolean, missingAsNull)
    {
        public override bool Fill(ReadOnlySpan<TItem> rows, Span<double> dest)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                dest[i] = get(rows[i]) ? 1 : skipDefault ? double.NaN : 0;
            }

            return true;
        }
    }

    private sealed class NullableBooleanColumn(string name, bool missingAsNull, Func<TItem, bool?> get)
        : NumberColumn(name, ColumnarKind.Boolean, missingAsNull)
    {
        public override bool Fill(ReadOnlySpan<TItem> rows, Span<double> dest)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                dest[i] = get(rows[i]) switch { true => 1, false => 0, null => double.NaN };
            }

            return true;
        }
    }

    /// <summary>1 where the nested object is there, NaN where it is null.</summary>
    private sealed class ObjectColumn(string name, bool missingAsNull, Func<TItem, object?> get)
        : NumberColumn(name, ColumnarKind.Object, missingAsNull)
    {
        public override bool Fill(ReadOnlySpan<TItem> rows, Span<double> dest)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                dest[i] = get(rows[i]) is null ? double.NaN : 1;
            }

            return true;
        }
    }

    private sealed class StringColumn(string name, bool missingAsNull, Func<TItem, string?> get) : TextColumn(name, missingAsNull)
    {
        public override void Fill(ReadOnlySpan<TItem> rows, ColumnarBatch batch, Span<int> lengths)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                if (get(rows[i]) is not { } value)
                {
                    lengths[i] = -1;
                    continue;
                }

                value.CopyTo(batch.GetCharSpan(value.Length));
                batch.AdvanceChars(value.Length);
                lengths[i] = value.Length;
            }
        }
    }

    private sealed class DateColumn<TValue>(string name, bool missingAsNull, Func<TItem, TValue> get, bool skipDefault)
        : TextColumn(name, missingAsNull) where TValue : struct
    {
        public override void Fill(ReadOnlySpan<TItem> rows, ColumnarBatch batch, Span<int> lengths)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                var value = get(rows[i]);
                if (skipDefault && EqualityComparer<TValue>.Default.Equals(value, default))
                {
                    lengths[i] = -1;
                    continue;
                }

                var written = FormatDate(value, batch.GetCharSpan(MaxDateLength));
                batch.AdvanceChars(written);
                lengths[i] = written;
            }
        }
    }

    private sealed class NullableDateColumn<TValue>(string name, bool missingAsNull, Func<TItem, TValue?> get)
        : TextColumn(name, missingAsNull) where TValue : struct
    {
        public override void Fill(ReadOnlySpan<TItem> rows, ColumnarBatch batch, Span<int> lengths)
        {
            for (var i = 0; i < rows.Length; i++)
            {
                if (get(rows[i]) is not { } value)
                {
                    lengths[i] = -1;
                    continue;
                }

                var written = FormatDate(value, batch.GetCharSpan(MaxDateLength));
                batch.AdvanceChars(written);
                lengths[i] = written;
            }
        }
    }
}
