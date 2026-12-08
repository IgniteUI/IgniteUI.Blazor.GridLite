using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace IgniteUI.Blazor.Controls.Internal;

/// <summary>
/// Encodes <c>Data</c> items into a <see cref="ColumnarBatch"/> that the client turns into the same rows
/// <c>JSON.parse</c> gives for <see cref="AppValueSerializer"/>'s output. The columns come from that serializer's
/// contract for the item type, in the order it writes them.
/// </summary>
/// <remarks>
/// <para>Strings, numbers, booleans, dates, Guids and enums get typed columns. A nested object is a column of its own,
/// followed by its properties' columns. A collection is an element count per row, followed by one column for its
/// elements: every row's elements back to back, as the rows of a child table. Any other value (a dictionary, a struct,
/// <see cref="object"/>, an object that contains itself) is its own JSON text.</para>
/// <para>The item type goes as JSON when its contract changes how the item itself is written: polymorphism, number
/// handling or callbacks on the type; a converter, number handling or extension data on one of its properties; an
/// included field; a <c>__proto__</c> key. So does a data set with a null item or a value JSON cannot write.</para>
/// </remarks>
internal sealed class ColumnarSchema
{
    private readonly Column[] columns;
    private readonly string[] names;
    private readonly int[] kinds;
    private readonly int[] parents;

    private ColumnarSchema(Column[] columns)
    {
        this.columns = columns;
        names = [.. columns.Select(c => c.Name)];
        kinds = [.. columns.Select(c => c.Kind)];
        parents = [.. columns.Select(c => c.Parent)];
    }

    /// <summary>The schema for <typeparamref name="TItem"/>, or why it goes as JSON.</summary>
    public static (ColumnarSchema? Schema, string? Reason) Build<TItem>() where TItem : class
    {
        try
        {
            var columns = new List<Column>();
            var reason = AddProperties<TItem>(AppValueSerializer.GetTypeInfo(typeof(TItem)), typeof(TItem), [], -1, -1, [typeof(TItem)], columns);
            return reason is null ? (new ColumnarSchema([.. columns]), null) : (null, reason);
        }
        catch (Exception ex)
        {
            // Metadata or getter binding failed (duplicate names, say): the JSON path reports it.
            return (null, ex.Message);
        }
    }

    /// <summary>Encodes <paramref name="rows"/>; false for a null item or a value JSON cannot write.</summary>
    public bool TryEncode(ReadOnlySpan<object?> rows, [NotNullWhen(true)] out ColumnarBatch? batch)
    {
        batch = null;
        foreach (var row in rows)
        {
            if (row is null)
            {
                return false;
            }
        }

        // A collection's elements are the rows of its table. Its column comes before its elements' columns, so each
        // table is collected before a column reads it.
        var tables = new ArraySegment<object?>[columns.Length];
        var counts = new int[]?[columns.Length];
        var sizes = new int[columns.Length];
        int numberLength = 0, lengthsLength = 0, textCells = 0;
        for (var c = 0; c < columns.Length; c++)
        {
            ReadOnlySpan<object?> tableRows = columns[c].Table < 0 ? rows : tables[columns[c].Table];
            sizes[c] = tableRows.Length;
            switch (columns[c])
            {
                case NumberColumn:
                    numberLength += tableRows.Length;
                    break;
                case TextColumn:
                    lengthsLength += tableRows.Length;
                    textCells += tableRows.Length;
                    break;
                case ListColumn list:
                    lengthsLength += tableRows.Length;
                    (counts[c], tables[c]) = list.Collect(tableRows);
                    break;
            }
        }

        var result = new ColumnarBatch(rows.Length, names, kinds, parents, sizes, numberLength, lengthsLength, textCells * 16);
        try
        {
            var numbers = result.Numbers;
            var lengths = result.Lengths;
            int numberAt = 0, lengthAt = 0;
            for (var c = 0; c < columns.Length; c++)
            {
                ReadOnlySpan<object?> tableRows = columns[c].Table < 0 ? rows : tables[columns[c].Table];
                var size = sizes[c];
                switch (columns[c])
                {
                    case NumberColumn number:
                        if (!number.Fill(tableRows, numbers.Slice(numberAt, size)))
                        {
                            return false;
                        }

                        numberAt += size;
                        break;
                    case TextColumn text:
                        if (!text.Fill(tableRows, result, lengths.Slice(lengthAt, size)))
                        {
                            return false;
                        }

                        lengthAt += size;
                        break;
                    default:
                        counts[c].CopyTo(lengths.Slice(lengthAt, size));
                        lengthAt += size;
                        break;
                }
            }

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
    /// Adds the columns for the properties <paramref name="info"/> writes, in that order. <paramref name="path"/> holds
    /// the getters from the table's row (an <paramref name="owner"/>, read as <typeparamref name="TRow"/>) to this
    /// object. Returns why it cannot be encoded.
    /// </summary>
    private static string? AddProperties<TRow>(JsonTypeInfo info, Type owner, MethodInfo[] path, int parent, int table, HashSet<Type> expanding, List<Column> columns)
        where TRow : class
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

            var reason = AddValue<TRow>(p.Name, AppValueSerializer.GetTypeInfo(p.PropertyType), owner, [.. path, getter],
                missingAsNull, skipDefault, parent, table, expanding, columns);
            if (reason is not null)
            {
                return reason;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds the columns for one value: a typed column; a nested object or a collection, followed by its columns; or,
    /// when those do not fit, its JSON text.
    /// </summary>
    private static string? AddValue<TRow>(string name, JsonTypeInfo info, Type owner, MethodInfo[] getters, bool missingAsNull,
        bool skipDefault, int parent, int table, HashSet<Type> expanding, List<Column> columns) where TRow : class
    {
        if (CreateTypedColumn<TRow>(name, info.Type, owner, getters, missingAsNull, skipDefault) is { } column)
        {
            column.Parent = parent;
            column.Table = table;
            columns.Add(column);
            return null;
        }

        // JSON text has no default to compare with; references compare with null.
        if (skipDefault && info.Type.IsValueType)
        {
            return $"{name} skips its default, which a {info.Type} written as JSON text cannot.";
        }

        var start = columns.Count;
        if ((info.Kind == JsonTypeInfoKind.Enumerable
                && TryAddList<TRow>(name, info, owner, getters, missingAsNull, parent, table, expanding, columns))
            || (info.Kind == JsonTypeInfoKind.Object && !info.Type.IsValueType
                && TryAddObject<TRow>(name, info, owner, getters, missingAsNull, parent, table, expanding, columns)))
        {
            return null;
        }

        columns.RemoveRange(start, columns.Count - start);
        columns.Add(new JsonColumn<TRow>(name, missingAsNull, Column.Getter<TRow, object?>(owner, getters), info) { Parent = parent, Table = table });
        return null;
    }

    /// <summary>A nested object: its column, then its properties' columns. False when it has to be JSON text.</summary>
    private static bool TryAddObject<TRow>(string name, JsonTypeInfo info, Type owner, MethodInfo[] getters, bool missingAsNull,
        int parent, int table, HashSet<Type> expanding, List<Column> columns) where TRow : class
    {
        // A type inside itself would add columns forever: from there on it is JSON text.
        if (!expanding.Add(info.Type))
        {
            return false;
        }

        try
        {
            var index = columns.Count;
            columns.Add(new ObjectColumn<TRow>(name, missingAsNull, Column.Getter<TRow, object?>(owner, getters)) { Parent = parent, Table = table });
            return AddProperties<TRow>(info, owner, getters, index, table, expanding, columns) is null;
        }
        finally
        {
            expanding.Remove(info.Type);
        }
    }

    /// <summary>A collection: its column, then the column of its elements, which are the rows of its table.</summary>
    private static bool TryAddList<TRow>(string name, JsonTypeInfo info, Type owner, MethodInfo[] getters, bool missingAsNull,
        int parent, int table, HashSet<Type> expanding, List<Column> columns) where TRow : class
    {
        if (info.ElementType is not { } elementType)
        {
            return false;
        }

        var index = columns.Count;
        columns.Add(new ListColumn<TRow>(name, missingAsNull, Column.Getter<TRow, IEnumerable?>(owner, getters)) { Parent = parent, Table = table });

        // Elements are read as objects (they may be boxed values). JSON writes a null element as null.
        return AddValue<object>("", AppValueSerializer.GetTypeInfo(elementType), elementType, [], missingAsNull: true,
            skipDefault: false, index, index, expanding, columns) is null;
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

    /// <summary>A typed column for a value of <paramref name="type"/>, or null when it has none.</summary>
    private static Column? CreateTypedColumn<TRow>(string name, Type type, Type owner, MethodInfo[] getters, bool missingAsNull, bool skipDefault)
        where TRow : class
    {
        if (type == typeof(string))
            return new StringColumn<TRow>(name, missingAsNull, Column.Getter<TRow, string?>(owner, getters));
        if (type == typeof(bool))
            return new BooleanColumn<TRow>(name, missingAsNull, Column.Getter<TRow, bool>(owner, getters), skipDefault);
        if (type == typeof(bool?))
            return new NullableBooleanColumn<TRow>(name, missingAsNull, Column.Getter<TRow, bool?>(owner, getters));

        var valueType = Nullable.GetUnderlyingType(type);
        var nullable = valueType is not null;
        valueType ??= type;

        if (valueType == typeof(DateTime))
            return Formatted<TRow, DateTime>(name, nullable, owner, getters, missingAsNull, skipDefault);
        if (valueType == typeof(DateTimeOffset))
            return Formatted<TRow, DateTimeOffset>(name, nullable, owner, getters, missingAsNull, skipDefault);
        if (valueType == typeof(DateOnly))
            return Formatted<TRow, DateOnly>(name, nullable, owner, getters, missingAsNull, skipDefault);
        if (valueType == typeof(Guid))
            return Formatted<TRow, Guid>(name, nullable, owner, getters, missingAsNull, skipDefault);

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

        return Number<TRow, int>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, double>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, long>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, float>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, decimal>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, short>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, byte>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, sbyte>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, ushort>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, uint>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault)
            ?? Number<TRow, ulong>(name, valueType, nullable, owner, getters, missingAsNull, skipDefault);
    }

    private static Column Formatted<TRow, TValue>(string name, bool nullable, Type owner, MethodInfo[] getters, bool missingAsNull, bool skipDefault)
        where TRow : class where TValue : struct
        => nullable
            ? new NullableFormattedColumn<TRow, TValue>(name, missingAsNull, Column.Getter<TRow, TValue?>(owner, getters))
            : new FormattedColumn<TRow, TValue>(name, missingAsNull, Column.Getter<TRow, TValue>(owner, getters), skipDefault);

    private static Column? Number<TRow, TValue>(string name, Type valueType, bool nullable, Type owner, MethodInfo[] getters, bool missingAsNull, bool skipDefault)
        where TRow : class where TValue : struct, INumberBase<TValue>
        => valueType != typeof(TValue) ? null
            : nullable ? new NullableNumberColumn<TRow, TValue>(name, missingAsNull, Column.Getter<TRow, TValue?>(owner, getters))
            : new NumberColumn<TRow, TValue>(name, missingAsNull, Column.Getter<TRow, TValue>(owner, getters), skipDefault);
}

/// <summary>The <see cref="ColumnarSchema"/> for <typeparamref name="TItem"/>, built once.</summary>
internal static class ColumnarSchema<TItem> where TItem : class
{
    private static readonly (ColumnarSchema? Schema, string? Reason) Built = ColumnarSchema.Build<TItem>();

    /// <summary>The schema, or null when <typeparamref name="TItem"/> goes as JSON.</summary>
    public static ColumnarSchema? Instance => Built.Schema;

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

        // TItem is a class: its references read as objects in place.
        var objects = MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<TItem, object?>(ref MemoryMarshal.GetReference(rows)), rows.Length);
        return schema.TryEncode(objects, out batch);
    }
}
