using System.Buffers;
using System.Runtime.InteropServices;

namespace IgniteUI.Blazor.Controls.Internal;

/// <summary>Column kinds, mirrored in igc-grid-lite-entry.js.</summary>
internal static class ColumnarKind
{
    /// <summary>A double per row in <see cref="ColumnarBatch.Numbers"/>; NaN = missing.</summary>
    public const int Number = 0;

    /// <summary>0 or 1 per row in <see cref="ColumnarBatch.Numbers"/>; NaN = missing.</summary>
    public const int Boolean = 1;

    /// <summary>A length per row in <see cref="ColumnarBatch.Lengths"/> (-1 = missing), characters in <see cref="ColumnarBatch.Chars"/>.</summary>
    public const int String = 2;

    /// <summary>A nested object: 1 per row in <see cref="ColumnarBatch.Numbers"/>; NaN = missing. Its properties' columns follow it.</summary>
    public const int Object = 3;

    /// <summary>A value's own JSON text, laid out like <see cref="String"/>; parsed on the client.</summary>
    public const int Json = 4;

    /// <summary>
    /// A collection: an element count per row in <see cref="ColumnarBatch.Lengths"/> (-1 = missing). Its one child
    /// column holds every row's elements back to back.
    /// </summary>
    public const int List = 5;

    /// <summary>Flag: write a missing value as <c>null</c> (<c>[JsonIgnore(Condition = Never)]</c>, collection elements).</summary>
    public const int MissingAsNull = 8;
}

/// <summary>
/// One encoded <c>Data</c> set for a single [JSImport] call. Each column has <see cref="Sizes"/> values (the item count,
/// or its collection's element count), column after column: in <see cref="Numbers"/> for numbers, booleans and
/// objects, in <see cref="Lengths"/> for strings, dates, JSON text and collections. The buffers are pooled; dispose the
/// batch right after the call.
/// </summary>
internal sealed class ColumnarBatch : IDisposable
{
    private double[]? numbers;
    private int[]? lengths;
    private char[]? chars;
    private readonly int numberLength;
    private readonly int lengthsLength;
    private int charLength;

    internal ColumnarBatch(int count, string[] names, int[] kinds, int[] parents, int[] sizes, int numberLength, int lengthsLength, int charCapacity)
    {
        Count = count;
        Names = names;
        Kinds = kinds;
        Parents = parents;
        Sizes = sizes;
        this.numberLength = numberLength;
        this.lengthsLength = lengthsLength;
        numbers = Rent<double>(numberLength);
        lengths = Rent<int>(lengthsLength);
        chars = Rent<char>(charCapacity > 0 ? Math.Max(charCapacity, 256) : 0);
    }

    /// <summary>The number of items.</summary>
    public int Count { get; }

    /// <summary>Per column, its key; empty for a collection's elements.</summary>
    public string[] Names { get; }

    /// <summary>Per column, a <see cref="ColumnarKind"/>.</summary>
    public int[] Kinds { get; }

    /// <summary>Per column, the object or collection column it belongs to; -1 for the item itself.</summary>
    public int[] Parents { get; }

    /// <summary>Per column, its number of values.</summary>
    public int[] Sizes { get; }

    public Span<double> Numbers => numbers.AsSpan(0, numberLength);

    public Span<int> Lengths => lengths.AsSpan(0, lengthsLength);

    public Span<char> Chars => chars.AsSpan(0, charLength);

    /// <summary><see cref="Chars"/> as UTF-16LE bytes (WebAssembly is little-endian).</summary>
    public Span<byte> CharBytes => MemoryMarshal.AsBytes(Chars);

    /// <summary>Room for at least <paramref name="size"/> more characters at the end of <see cref="Chars"/>.</summary>
    internal Span<char> GetCharSpan(int size)
    {
        var buffer = chars!;
        if (buffer.Length - charLength < size)
        {
            var grown = ArrayPool<char>.Shared.Rent(Math.Max(buffer.Length * 2, charLength + size));
            buffer.AsSpan(0, charLength).CopyTo(grown);
            Return(buffer);
            chars = buffer = grown;
        }

        return buffer.AsSpan(charLength);
    }

    internal void AdvanceChars(int count) => charLength += count;

    public void Dispose()
    {
        Return(numbers);
        Return(lengths);
        Return(chars);
        numbers = null;
        lengths = null;
        chars = null;
    }

    private static T[] Rent<T>(int length) => length == 0 ? [] : ArrayPool<T>.Shared.Rent(length);

    private static void Return<T>(T[]? array)
    {
        if (array is { Length: > 0 })
        {
            ArrayPool<T>.Shared.Return(array);
        }
    }
}
