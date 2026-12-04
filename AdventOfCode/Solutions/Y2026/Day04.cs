using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 4)]
public sealed class Day04 : ISolution
{
    [Flags]
    public enum Colors : byte
    {
        Red = 1,
        Orange = 2,
        Yellow = 4,
        Green = 8,
        Blue = 16,
        Violet = 32
    }

    public string? PartOne(string input)
    {
        long total = 0;
        foreach (var line in input.AsSpan().EnumerateLines())
        {
            if (!line.IsEmpty)
                total += ShortestPeriod(line);
        }
        return total.ToString();
    }

    public string? PartTwo(string input)
    {
        return ShortestPeriod(string.Join("", input.Split('\n')).AsSpan()).ToString();
    }

    // The known mask and the three code bits share one vector so that one shift moves all four.
    // Conflicts reads one vector past the last word.
    private static int ShortestPeriod(ReadOnlySpan<char> barcode)
    {
        if (barcode.Length <= 64)
            return ShortestPeriodInWord(barcode);

        var words = (barcode.Length + 63) >> 6;
        Span<Vector256<ulong>> planes = words < 64 ? stackalloc Vector256<ulong>[words + 1] : new Vector256<ulong>[words + 1];
        BuildPlanes(barcode, planes);
        for (var period = 1; period < barcode.Length; period++)
        {
            if (Fits(barcode, planes, period))
                return period;
        }
        return barcode.Length;
    }

    // On short lines, the setup of the vector buffer costs more than the check.
    private static int ShortestPeriodInWord(ReadOnlySpan<char> barcode)
    {
        ulong bit0 = 0, bit1 = 0, bit2 = 0;
        for (var i = 0; i < barcode.Length; i++)
        {
            ulong code = Codes[(barcode[i] >> 1) & 15];
            bit0 |= (code & 1) << i;
            bit1 |= ((code >> 1) & 1) << i;
            bit2 |= (code >> 2) << i;
        }

        var known = bit0 | bit1 | bit2;
        ulong conflicts = 0;
        for (var distance = 1; distance < barcode.Length; distance++)
        {
            var diff = (bit0 ^ (bit0 >> distance)) | (bit1 ^ (bit1 >> distance)) | (bit2 ^ (bit2 >> distance));
            if ((known & (known >> distance) & diff) != 0)
                conflicts |= 1UL << distance;
        }

        for (var period = 1; period < barcode.Length; period++)
        {
            if ((conflicts & Multiples[period]) == 0)
                return period;
        }
        return barcode.Length;
    }

    private static readonly ulong[] Multiples = BuildMultiples();

    private static ulong[] BuildMultiples()
    {
        var multiples = new ulong[64];
        for (var period = 1; period < 64; period++)
        {
            for (var distance = period; distance < 64; distance += period)
                multiples[period] |= 1UL << distance;
        }
        return multiples;
    }

    // Each multiple costs a scan of the remaining words. If a period has many multiples, one slot pass costs less.
    private static bool Fits(ReadOnlySpan<char> barcode, ReadOnlySpan<Vector256<ulong>> planes, int period)
    {
        if (Conflicts(planes, barcode.Length, period))
            return false;
        if (period * 64L < barcode.Length)
            return FitsBySlots(barcode, period);
        for (var distance = 2 * period; distance < barcode.Length; distance += period)
        {
            if (Conflicts(planes, barcode.Length, distance))
                return false;
        }
        return true;
    }

    // Under the known mask, lane 0 of the XOR is always zero. Only a color difference can set a bit.
    // The shift count wraps at 64. Two shifts give zero when right is 0.
    private static bool Conflicts(ReadOnlySpan<Vector256<ulong>> planes, int length, int distance)
    {
        var skip = distance >> 6;
        var right = distance & 63;
        var left = 63 - right;
        var count = (length - distance + 63) >> 6;
        for (var j = 0; j < count; j++)
        {
            var shifted = (planes[j + skip] >>> right) | ((planes[j + skip + 1] << 1) << left);
            var both = planes[j] & shifted;
            var diff = planes[j] ^ shifted;
            if ((diff & Vector256.Shuffle(both, Vector256<ulong>.Zero)) != Vector256<ulong>.Zero)
                return true;
        }
        return false;
    }

    private static bool FitsBySlots(ReadOnlySpan<char> barcode, int period)
    {
        Span<Colors> masks = period <= 1024 ? stackalloc Colors[period] : new Colors[period];
        masks.Clear();
        var slot = 0;
        foreach (var ch in barcode)
        {
            var mask = masks[slot] |= ToColor(ch);
            if ((mask & (mask - 1)) != 0)
                return false;
            if (++slot == masks.Length)
                slot = 0;
        }
        return true;
    }

    private static Colors ToColor(char ch) => ch switch
    {
        'r' => Colors.Red,
        'o' => Colors.Orange,
        'y' => Colors.Yellow,
        'g' => Colors.Green,
        'b' => Colors.Blue,
        'v' => Colors.Violet,
        _ => 0
    };

    private static unsafe void BuildPlanes(ReadOnlySpan<char> barcode, Span<Vector256<ulong>> planes)
    {
        planes.Clear();
        var lanes = MemoryMarshal.Cast<Vector256<ulong>, ulong>(planes);
        var i = 0;
        if (Avx2.IsSupported)
        {
            fixed (char* start = barcode)
            {
                Planes256((short*)start, barcode.Length, lanes, ref i);
            }
        }

        for (; i < barcode.Length; i++)
        {
            int code = Codes[(barcode[i] >> 1) & 15];
            if (code == 0)
                continue;
            var word = (i >> 6) * 4;
            lanes[word] |= 1UL << i;
            lanes[word + 1] |= (ulong)(code & 1) << i;
            lanes[word + 2] |= (ulong)((code >> 1) & 1) << i;
            lanes[word + 3] |= (ulong)(code >> 2) << i;
        }
    }

    // After a shift right by 1, each color and '?' has a different low nibble.
    // The scalar paths use this table too, to keep the codes equal.
    private static ReadOnlySpan<byte> Codes => [0, 5, 0, 4, 0, 0, 0, 2, 0, 1, 0, 6, 3, 0, 0, 0];

    // The pack interleaves the 128-bit halves. The permute puts the bytes back in position order.
    // AVX2 has no byte shift. A code has only 3 bits, so the 16-bit shift cannot reach the sign bit of the high byte.
    private static unsafe void Planes256(short* chars, int length, Span<ulong> lanes, ref int i)
    {
        var codes = Vector256.Create(Vector128.Create(Codes));
        const int block = 32;
        for (; i <= length - block; i += block)
        {
            var lo = Avx2.ShiftRightLogical(Avx.LoadVector256(chars + i), 1);
            var hi = Avx2.ShiftRightLogical(Avx.LoadVector256(chars + i + Vector256<short>.Count), 1);
            var bytes = Avx2.Permute4x64(Avx2.PackUnsignedSaturate(lo, hi).AsUInt64(), 0b11_01_10_00).AsByte();
            var code = Avx2.Shuffle(codes, bytes);
            var word = (i >> 6) * 4;
            var half = i & 32;
            lanes[word] |= (ulong)~(uint)Avx2.MoveMask(Avx2.CompareEqual(code, Vector256<byte>.Zero)) << half;
            lanes[word + 1] |= (ulong)(uint)Avx2.MoveMask(Avx2.ShiftLeftLogical(code.AsUInt16(), 7).AsByte()) << half;
            lanes[word + 2] |= (ulong)(uint)Avx2.MoveMask(Avx2.ShiftLeftLogical(code.AsUInt16(), 6).AsByte()) << half;
            lanes[word + 3] |= (ulong)(uint)Avx2.MoveMask(Avx2.ShiftLeftLogical(code.AsUInt16(), 5).AsByte()) << half;
        }
    }
}
