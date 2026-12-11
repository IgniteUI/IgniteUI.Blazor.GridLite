using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace IgniteUI.Blazor.Controls.Internal;

/// <summary>
/// One column of a <see cref="ColumnarSchema"/>. Its values are read from the rows of its table: the items, or the
/// elements of the collection column <see cref="Table"/> names. A column of the item table reads its rows as the item
/// type (<c>TRow</c>), a column of an element table as <see cref="object"/>.
/// </summary>
internal abstract class Column(string name, int kind, bool missingAsNull)
{
    public string Name { get; } = name;

    public int Kind { get; } = missingAsNull ? kind | ColumnarKind.MissingAsNull : kind;

    /// <summary>The object or collection column this one belongs to; -1 for the item itself.</summary>
    public int Parent { get; set; } = -1;

    /// <summary>The collection column whose elements are this column's rows; -1 for the items.</summary>
    public int Table { get; set; } = -1;

    /// <summary>
    /// The getter for <c>row.A.B</c> over <paramref name="getters"/>, from rows of <typeparamref name="TRow"/> (an
    /// <paramref name="owner"/>), converted to <typeparamref name="TValue"/>. A property of the item type itself gets a
    /// delegate straight to its get method, which AOT compiles for the app's item type; anything else is compiled.
    /// </summary>
    public static Func<TRow?, TValue> Getter<TRow, TValue>(Type owner, MethodInfo[] getters) where TRow : class
    {
        if (getters is [var getter] && owner == typeof(TRow) && typeof(TRow) != typeof(object)
            && (getter.ReturnType == typeof(TValue) || (!getter.ReturnType.IsValueType && typeof(TValue).IsAssignableFrom(getter.ReturnType))))
        {
            return getter.CreateDelegate<Func<TRow?, TValue>>();
        }

        return Compile<TRow, TValue>(owner, getters);
    }

    /// <summary>
    /// Compiles <c>row =&gt; ((Owner)row).A.B</c>, converted to <typeparamref name="TValue"/> (an enum to its underlying
    /// type). A null row or object on the way gives the default: its object column marks it missing, and the client
    /// skips what is under it.
    /// </summary>
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode",
        Justification = "Where dynamic code is not supported, Compile falls back to the expression interpreter.")]
    private static Func<TRow?, TValue> Compile<TRow, TValue>(Type owner, MethodInfo[] getters) where TRow : class
    {
        var row = Expression.Parameter(typeof(TRow), "row");
        var done = Expression.Label(typeof(TValue));
        var locals = new List<ParameterExpression>();
        var body = new List<Expression> { ReturnDefaultIfNull(row, done) };
        Expression value = owner == typeof(TRow) ? row : Expression.Convert(row, owner);
        for (var i = 0; i < getters.Length; i++)
        {
            value = Expression.Call(value, getters[i]);
            if (i < getters.Length - 1)
            {
                var local = Expression.Variable(getters[i].ReturnType);
                locals.Add(local);
                body.Add(Expression.Assign(local, value));
                body.Add(ReturnDefaultIfNull(local, done));
                value = local;
            }
        }

        if (value.Type != typeof(TValue))
        {
            value = Expression.Convert(value, typeof(TValue));
        }

        body.Add(Expression.Label(done, value));
        return Expression.Lambda<Func<TRow?, TValue>>(Expression.Block(locals, body), row).Compile();
    }

    // ReferenceEqual: a class's own == operator must not run here.
    private static Expression ReturnDefaultIfNull(Expression value, LabelTarget done)
        => Expression.IfThen(Expression.ReferenceEqual(value, Expression.Constant(null)),
            Expression.Return(done, Expression.Default(done.Type)));
}

/// <summary>A column of doubles in <see cref="ColumnarBatch.Numbers"/>.</summary>
internal abstract class NumberColumn(string name, int kind, bool missingAsNull) : Column(name, kind, missingAsNull)
{
    /// <summary>Fills one double per row, NaN for a missing value; false on a value JSON cannot write.</summary>
    public abstract bool Fill(ReadOnlySpan<object?> rows, Span<double> dest);
}

/// <summary>A column of text: a length per row in <see cref="ColumnarBatch.Lengths"/>, characters in <see cref="ColumnarBatch.Chars"/>.</summary>
internal abstract class TextColumn(string name, int kind, bool missingAsNull) : Column(name, kind, missingAsNull)
{
    /// <summary>Appends each row's text to the batch and its length to <paramref name="lengths"/> (-1 = missing); false on a value JSON cannot write.</summary>
    public abstract bool Fill(ReadOnlySpan<object?> rows, ColumnarBatch batch, Span<int> lengths);
}

internal sealed class NumberColumn<TRow, TValue>(string name, bool missingAsNull, Func<TRow?, TValue> get, bool skipDefault)
    : NumberColumn(name, ColumnarKind.Number, missingAsNull) where TRow : class where TValue : struct, INumberBase<TValue>
{
    public override bool Fill(ReadOnlySpan<object?> rows, Span<double> dest)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            var value = get((TRow?)rows[i]);
            var number = ColumnValues.ToDouble(value);
            if (!double.IsFinite(number))
            {
                return false;
            }

            dest[i] = skipDefault && EqualityComparer<TValue>.Default.Equals(value, default) ? double.NaN : number;
        }

        return true;
    }
}

internal sealed class NullableNumberColumn<TRow, TValue>(string name, bool missingAsNull, Func<TRow?, TValue?> get)
    : NumberColumn(name, ColumnarKind.Number, missingAsNull) where TRow : class where TValue : struct, INumberBase<TValue>
{
    public override bool Fill(ReadOnlySpan<object?> rows, Span<double> dest)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            if (get((TRow?)rows[i]) is not { } value)
            {
                dest[i] = double.NaN;
                continue;
            }

            var number = ColumnValues.ToDouble(value);
            if (!double.IsFinite(number))
            {
                return false;
            }

            dest[i] = number;
        }

        return true;
    }
}

internal sealed class BooleanColumn<TRow>(string name, bool missingAsNull, Func<TRow?, bool> get, bool skipDefault)
    : NumberColumn(name, ColumnarKind.Boolean, missingAsNull) where TRow : class
{
    public override bool Fill(ReadOnlySpan<object?> rows, Span<double> dest)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            dest[i] = get((TRow?)rows[i]) ? 1 : skipDefault ? double.NaN : 0;
        }

        return true;
    }
}

internal sealed class NullableBooleanColumn<TRow>(string name, bool missingAsNull, Func<TRow?, bool?> get)
    : NumberColumn(name, ColumnarKind.Boolean, missingAsNull) where TRow : class
{
    public override bool Fill(ReadOnlySpan<object?> rows, Span<double> dest)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            dest[i] = get((TRow?)rows[i]) switch { true => 1, false => 0, null => double.NaN };
        }

        return true;
    }
}

/// <summary>A nested object: 1 where it is there, NaN where it is null.</summary>
internal sealed class ObjectColumn<TRow>(string name, bool missingAsNull, Func<TRow?, object?> get)
    : NumberColumn(name, ColumnarKind.Object, missingAsNull) where TRow : class
{
    public override bool Fill(ReadOnlySpan<object?> rows, Span<double> dest)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            dest[i] = get((TRow?)rows[i]) is null ? double.NaN : 1;
        }

        return true;
    }
}

internal sealed class StringColumn<TRow>(string name, bool missingAsNull, Func<TRow?, string?> get)
    : TextColumn(name, ColumnarKind.String, missingAsNull) where TRow : class
{
    public override bool Fill(ReadOnlySpan<object?> rows, ColumnarBatch batch, Span<int> lengths)
    {
        var start = batch.Chars.Length;
        for (var i = 0; i < rows.Length; i++)
        {
            if (get((TRow?)rows[i]) is not { } value)
            {
                lengths[i] = -1;
                continue;
            }

            value.CopyTo(batch.GetCharSpan(value.Length));
            batch.AdvanceChars(value.Length);
            lengths[i] = value.Length;
        }

        // One scan for the column; strings are walked only when it finds a surrogate.
        var text = batch.Chars[start..];
        if (text.ContainsAnyInRange('\uD800', '\uDFFF'))
        {
            foreach (var length in lengths)
            {
                if (length > 0)
                {
                    ColumnValues.ReplaceLoneSurrogates(text[..length]);
                    text = text[length..];
                }
            }
        }

        return true;
    }
}

/// <summary>A value written as text: a date, or a Guid (<see cref="ColumnValues.Format{TValue}"/>).</summary>
internal sealed class FormattedColumn<TRow, TValue>(string name, bool missingAsNull, Func<TRow?, TValue> get, bool skipDefault)
    : TextColumn(name, ColumnarKind.String, missingAsNull) where TRow : class where TValue : struct
{
    public override bool Fill(ReadOnlySpan<object?> rows, ColumnarBatch batch, Span<int> lengths)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            var value = get((TRow?)rows[i]);
            if (skipDefault && EqualityComparer<TValue>.Default.Equals(value, default))
            {
                lengths[i] = -1;
                continue;
            }

            var written = ColumnValues.Format(value, batch.GetCharSpan(ColumnValues.MaxFormattedLength));
            batch.AdvanceChars(written);
            lengths[i] = written;
        }

        return true;
    }
}

internal sealed class NullableFormattedColumn<TRow, TValue>(string name, bool missingAsNull, Func<TRow?, TValue?> get)
    : TextColumn(name, ColumnarKind.String, missingAsNull) where TRow : class where TValue : struct
{
    public override bool Fill(ReadOnlySpan<object?> rows, ColumnarBatch batch, Span<int> lengths)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            if (get((TRow?)rows[i]) is not { } value)
            {
                lengths[i] = -1;
                continue;
            }

            var written = ColumnValues.Format(value, batch.GetCharSpan(ColumnValues.MaxFormattedLength));
            batch.AdvanceChars(written);
            lengths[i] = written;
        }

        return true;
    }
}

/// <summary>
/// A value without a column kind of its own, written by the serializer with the same contract and options as the
/// JSON path. A value it cannot write (NaN in a dictionary, a cycle) sends the data set as JSON, which fails as before.
/// </summary>
internal sealed class JsonColumn<TRow>(string name, bool missingAsNull, Func<TRow?, object?> get, JsonTypeInfo typeInfo)
    : TextColumn(name, ColumnarKind.Json, missingAsNull) where TRow : class
{
    public override bool Fill(ReadOnlySpan<object?> rows, ColumnarBatch batch, Span<int> lengths)
    {
        for (var i = 0; i < rows.Length; i++)
        {
            if (get((TRow?)rows[i]) is not { } value)
            {
                lengths[i] = -1;
                continue;
            }

            string json;
            try
            {
                json = JsonSerializer.Serialize(value, typeInfo);
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException or NotSupportedException)
            {
                return false;
            }

            json.CopyTo(batch.GetCharSpan(json.Length));
            batch.AdvanceChars(json.Length);
            lengths[i] = json.Length;
        }

        return true;
    }
}

/// <summary>
/// A collection: a count per row, and its elements, every row's back to back, as the rows of the one column that
/// follows it.
/// </summary>
internal abstract class ListColumn(string name, bool missingAsNull) : Column(name, ColumnarKind.List, missingAsNull)
{
    /// <summary>Reads each row's collection once: its element count (-1 = missing), and all elements in order.</summary>
    public abstract (int[] Counts, ArraySegment<object?> Elements) Collect(ReadOnlySpan<object?> rows);
}

internal sealed class ListColumn<TRow>(string name, bool missingAsNull, Func<TRow?, IEnumerable?> get)
    : ListColumn(name, missingAsNull) where TRow : class
{
    public override (int[] Counts, ArraySegment<object?> Elements) Collect(ReadOnlySpan<object?> rows)
    {
        var counts = new int[rows.Length];
        var elements = new object?[Math.Max(rows.Length, 16)];
        var count = 0;
        for (var i = 0; i < rows.Length; i++)
        {
            if (get((TRow?)rows[i]) is not { } collection)
            {
                counts[i] = -1;
                continue;
            }

            var start = count;
            if (collection is ICollection sized)
            {
                // Lists and arrays copy (and box) in one runtime call instead of an enumeration per element.
                Reserve(ref elements, count, sized.Count);
                sized.CopyTo(elements, count);
                count += sized.Count;
            }
            else
            {
                foreach (var element in collection)
                {
                    Reserve(ref elements, count, 1);
                    elements[count++] = element;
                }
            }

            counts[i] = count - start;
        }

        return (counts, new ArraySegment<object?>(elements, 0, count));
    }

    private static void Reserve(ref object?[] elements, int count, int more)
    {
        if (elements.Length - count < more)
        {
            Array.Resize(ref elements, Math.Max(elements.Length * 2, count + more));
        }
    }
}

/// <summary>How values are written, matching System.Text.Json's text and <c>JSON.parse</c>.</summary>
internal static class ColumnValues
{
    /// <summary>The longest <see cref="Format{TValue}"/> text ("9999-12-31T23:59:59.9999999+14:00", or a Guid's 36).</summary>
    public const int MaxFormattedLength = 36;

    /// <summary>
    /// The double <c>JSON.parse</c> gives for System.Text.Json's text of the value. Floats and decimals go through that
    /// text; integers convert directly. Non-finite values pass through for the caller to reject.
    /// </summary>
    public static double ToDouble<TValue>(TValue value) where TValue : struct, INumberBase<TValue>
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
    /// System.Text.Json's text for a Guid ("D") or a date: "O" with trailing fraction zeros dropped, and the dot when
    /// none remain. A <see cref="DateTimeOffset"/> keeps "+00:00" rather than "Z".
    /// </summary>
    public static int Format<TValue>(TValue value, Span<char> dest) where TValue : struct
    {
        int written;
        if (typeof(TValue) == typeof(Guid))
        {
            Unsafe.As<TValue, Guid>(ref value).TryFormat(dest, out written, "D");
            return written;
        }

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

    /// <summary>
    /// System.Text.Json writes an unpaired surrogate as U+FFFD. Done per string: the client's single decode would pair a
    /// high surrogate ending one string with a low one starting the next.
    /// </summary>
    public static void ReplaceLoneSurrogates(Span<char> value)
    {
        if (!value.ContainsAnyInRange('\uD800', '\uDFFF'))
        {
            return;
        }

        for (var i = 0; i < value.Length; i++)
        {
            if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                i++;
            }
            else if (char.IsSurrogate(value[i]))
            {
                value[i] = '�';
            }
        }
    }
}
