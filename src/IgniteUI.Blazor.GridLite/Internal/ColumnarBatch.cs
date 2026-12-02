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

    /// <summary>A nested object: 1 per row in <see cref="ColumnarBatch.Numbers"/>; NaN = missing. Its properties name it in <see cref="ColumnarBatch.Parents"/>.</summary>
    public const int Object = 3;

    /// <summary>Flag: write a missing value as <c>null</c> (<c>[JsonIgnore(Condition = Never)]</c>) instead of leaving the key out.</summary>
    public const int MissingAsNull = 4;
}

/// <summary>
/// One encoded <c>Data</c> set for a single [JSImport] call. Each column has <see cref="Count"/> values, column after
/// column: in <see cref="Numbers"/> for numbers, booleans and nested objects, in <see cref="Lengths"/> plus <see cref="Chars"/> for
/// strings and dates. The buffers are pooled; dispose the batch right after the call.
/// </summary>
internal sealed class ColumnarBatch : IDisposable
{
    private double[]? numbers;
    private int[]? lengths;
    private char[]? chars;
    private readonly int numberLength;
    private readonly int lengthsLength;
    private int charLength;

    internal ColumnarBatch(int count, string[] names, int[] kinds, int[] parents, int numberColumns, int stringColumns, int charCapacity)
    {
        Count = count;
        Names = names;
        Kinds = kinds;
        Parents = parents;
        numberLength = numberColumns * count;
        lengthsLength = stringColumns * count;
        numbers = Rent<double>(numberLength);
        lengths = Rent<int>(lengthsLength);
        chars = Rent<char>(lengthsLength > 0 ? Math.Max(charCapacity, 256) : 0);
    }

    public int Count { get; }

    /// <summary>Row keys, in System.Text.Json's order.</summary>
    public string[] Names { get; }

    /// <summary>A <see cref="ColumnarKind"/> per name.</summary>
    public int[] Kinds { get; }

    /// <summary>Per name, the index of the nested object's column it belongs to; -1 for the item itself.</summary>
    public int[] Parents { get; }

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
