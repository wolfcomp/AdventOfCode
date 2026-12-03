using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 2)]
public sealed class Day02 : ISolution
{
    public static char[] pattern = ['r', 'o', 'y', 'g', 'b', 'v', 'r', 'o', 'y', 'g', 'b', 'v'];

    // The lowest set bit gives the saving, thus the bit order must agree with the pattern order.
    private const int Orange = 1 << 0;
    private const int Yellow = 1 << 1;
    private const int Green = 1 << 2;
    private const int Blue = 1 << 3;
    private const int Violet = 1 << 4;

    // Each step goes forward 1 to 6 places from red. Thus the total is the rank of the last color plus 6 for each step that does not rise in rank.
    public string PartOne(string input)
    {
        if (input.Length == 0)
        {
            return "0";
        }
        var wraps = input.Length - CountRises(input);
        return (Rank(input[^1]) + 6L * wraps).ToString();
    }

    private static int Rank(char c) => c switch
    {
        'o' => 1,
        'y' => 2,
        'g' => 3,
        'b' => 4,
        'v' => 5,
        _ => 0,
    };

    private static unsafe int CountRises(string input)
    {
        // The start is red, thus the first step rises for all colors except red.
        var rises = input[0] == 'r' ? 0 : 1;
        var i = 1;
        fixed (char* start = input)
        {
            if (Avx2.IsSupported)
            {
                rises += Rises256((short*)start, input.Length, ref i);
            }
        }

        var prev = Rank(input[i - 1]);
        for (; i < input.Length; i++)
        {
            var rank = Rank(input[i]);
            if (rank > prev)
            {
                rises++;
            }
            prev = rank;
        }
        return rises;
    }

    // Red and blue have the same low nibble. After a shift right of 1 bit, all six colors have different low nibbles.
    private static Vector128<byte> RankTable => Vector128.Create(
        (byte)0, 4, 0, 3, 0, 0, 0, 1, 0, 0, 0, 5, 2, 0, 0, 0);

    // The pack changes the order of the bytes, but the order is the same for both loads, thus the compare stays correct.
    private static unsafe int Rises256(short* chars, int length, ref int i)
    {
        var ranks = Vector256.Create(RankTable);
        const int block = 32;
        var rises = 0;
        for (; i <= length - block; i += block)
        {
            var rise = Avx2.CompareGreaterThan(Rank256(chars + i, ranks).AsSByte(), Rank256(chars + i - 1, ranks).AsSByte());
            rises += BitOperations.PopCount((uint)Avx2.MoveMask(rise));
        }
        return rises;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static unsafe Vector256<byte> Rank256(short* chars, Vector256<byte> ranks)
    {
        var lo = Avx2.ShiftRightLogical(Avx.LoadVector256(chars), 1);
        var hi = Avx2.ShiftRightLogical(Avx.LoadVector256(chars + Vector256<short>.Count), 1);
        return Avx2.Shuffle(ranks, Avx2.PackUnsignedSaturate(lo, hi));
    }

    // can be done as inputLenght * 6 - (inputHas o then 5 else inputHas y then 4 else inputHas g then 3 inputHas b then 2 else inputHas v then 1 else 0)
    public string PartTwo(string input)
    {
        var present = PresentColors(input);
        var saving = present == 0 ? 0 : 5 - BitOperations.TrailingZeroCount(present);
        return (input.Length * 6L - saving).ToString();
    }

    private static unsafe int PresentColors(string input)
    {
        if (Avx2.IsSupported && input.Length >= Vector256<byte>.Count)
        {
            fixed (char* start = input)
            {
                return PresentColors256((short*)start, input.Length);
            }
        }

        var present = 0;
        foreach (var c in input)
        {
            present |= c switch
            {
                'o' => Orange,
                'y' => Yellow,
                'g' => Green,
                'b' => Blue,
                'v' => Violet,
                _ => 0,
            };
        }
        return present;
    }

    // The five colors have different low nibbles. Red and blue share 0x2, but red has no bit, thus red does not need an entry.
    private static Vector128<byte> LetterTable => Vector128.Create(
        (byte)0, 0, (byte)'b', 0, 0, 0, (byte)'v', (byte)'g', 0, (byte)'y', 0, 0, 0, 0, 0, (byte)'o');

    private static Vector128<byte> BitTable => Vector128.Create(
        (byte)0, 0, Blue, 0, 0, 0, Violet, Green, 0, Yellow, 0, 0, 0, 0, 0, Orange);

    private static unsafe int PresentColors256(short* chars, int length)
    {
        var letters = Vector256.Create(LetterTable);
        var bits = Vector256.Create(BitTable);
        const int block = 32;
        var acc = Vector256<byte>.Zero;
        var i = 0;

        // One early exit test for each four blocks lets the four blocks run in parallel.
        for (; i <= length - 4 * block; i += 4 * block)
        {
            acc |= Classify256(chars + i, letters, bits)
                 | Classify256(chars + i + block, letters, bits)
                 | Classify256(chars + i + 2 * block, letters, bits)
                 | Classify256(chars + i + 3 * block, letters, bits);
            if (!Avx.TestZ(acc, Vector256.Create((byte)Orange)))
            {
                return Orange;
            }
        }
        for (; i < length - block; i += block)
        {
            acc |= Classify256(chars + i, letters, bits);
        }

        // The last block can overlap the previous block. This is safe because a second OR of the same bits has no effect.
        acc |= Classify256(chars + length - block, letters, bits);
        return Fold(acc);
    }

    // The pack saturates each char above 0xFF to 0xFF, thus a char that is not ASCII cannot look like a color.
    // The compare rejects a byte that has the low nibble of a color but is a different letter.
    // vpshufb ignores bits 4 to 6 of the index, thus the bytes need no nibble mask.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static unsafe Vector256<byte> Classify256(short* chars, Vector256<byte> letters, Vector256<byte> bits)
    {
        var bytes = Avx2.PackUnsignedSaturate(Avx.LoadVector256(chars), Avx.LoadVector256(chars + Vector256<short>.Count));
        var isColor = Avx2.CompareEqual(bytes, Avx2.Shuffle(letters, bytes));
        return Avx2.Shuffle(bits, bytes) & isColor;
    }

    private static int Fold(Vector256<byte> acc)
    {
        var halves = (acc.GetLower() | acc.GetUpper()).AsUInt64();
        var bits = halves.GetElement(0) | halves.GetElement(1);
        bits |= bits >> 32;
        bits |= bits >> 16;
        bits |= bits >> 8;
        return (int)bits & 0xFF;
    }
}
