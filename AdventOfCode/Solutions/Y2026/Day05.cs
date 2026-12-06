using System.Numerics;
using System.Runtime.Intrinsics;

namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 5)]
public sealed class Day05 : ISolution
{
    private const int Presses = 3;

    // The screen shows at most four digits.
    private const int Limit = 9999;

    private enum Kind : byte
    {
        Append,
        Multiply,
        Divide,
        Replace,
        Octal,
        Backspace
    }

    // Scale is 10 to the power of the text length, so a leading zero in a button label keeps its place.
    private readonly record struct Button(Kind Kind, ulong Value = 0, ulong Scale = 1, int Digit = -1, string? From = null, string? To = null);

    public string? PartOne(string input)
    {
        var buttons = Parse(input);
        var n = (long)buttons.Length;
        var reachable = n + n * n + n * n * n;
        var capacity = (int)BitOperations.RoundUpToPowerOf2((ulong)Math.Max(16, reachable * 2));
        Span<ulong> table = capacity <= 4096 ? stackalloc ulong[capacity] : new ulong[capacity];
        table.Clear();
        var shift = 64 - BitOperations.Log2((uint)capacity);

        var frontierSize = (int)(1 + n + n * n);
        Span<ulong> frontier = frontierSize <= 1024 ? stackalloc ulong[frontierSize] : new ulong[frontierSize];
        frontier[0] = 0;
        int start = 0, end = 1;
        UInt128 sum = 0;

        // A value that was seen at an earlier press already has all of its children in the set.
        // The buttons are the outer loop, so the branch on the button kind stays predictable.
        for (var press = 1; press <= Presses; press++)
        {
            var next = end;
            foreach (ref readonly var button in buttons.AsSpan())
            {
                for (var i = start; i < end; i++)
                {
                    var value = Press(frontier[i], button);
                    if (!Add(table, shift, value))
                        continue;
                    sum += value;
                    if (press < Presses)
                        frontier[next++] = value;
                }
            }
            start = end;
            end = next;
        }
        return sum.ToString();
    }

    public string? PartTwo(string input)
    {
        var buttons = Array.ConvertAll(Parse(input), Clamp);
        Span<ulong> seen = stackalloc ulong[(Limit >> 6) + 1];
        seen.Clear();
        seen[0] = 1;
        // The last vector load of a layer can read past the end of the queue, so the queue has one extra vector of space.
        Span<int> queue = stackalloc int[Limit + 1 + Vector256<int>.Count];
        queue[0] = 0;
        int start = 0, end = 1;
        long sum = 0;

        // If all values are seen, no press can add a new one.
        while (start < end && end <= Limit)
        {
            var next = end;
            foreach (ref readonly var button in buttons.AsSpan())
            {
                if (Vector256.IsHardwareAccelerated && CanVectorize(button))
                    PressLayer256(queue, start, end, button, seen, ref next, ref sum);
                else
                    PressLayer(queue, start, end, button, seen, ref next, ref sum);
            }
            start = end;
            end = next;
        }
        return sum.ToString();
    }

    private static void PressLayer(Span<int> queue, int start, int end, in Button button, Span<ulong> seen, ref int next, ref long sum)
    {
        for (var i = start; i < end; i++)
        {
            var value = Press((ulong)queue[i], button);
            if (value <= Limit && Mark(seen, (int)value))
            {
                sum += (long)value;
                queue[next++] = (int)value;
            }
        }
    }

    // Each lane gets one value of the layer and the same button.
    // The lanes past the end of the layer hold values of the next layer, so the mask removes them.
    private static void PressLayer256(Span<int> queue, int start, int end, in Button button, Span<ulong> seen, ref int next, ref long sum)
    {
        var value = Vector256.Create((int)button.Value);
        var scale = Vector256.Create((int)button.Scale);
        var digit = Vector256.Create(button.Digit);
        var (magic, shift) = Reciprocal(button.Kind == Kind.Divide ? (int)button.Value : 10);
        var limit = Vector256.Create(Limit);
        Span<int> results = stackalloc int[Vector256<int>.Count];
        for (var i = start; i < end; i += Vector256<int>.Count)
        {
            var lanes = Vector256.LoadUnsafe(ref queue[i]);
            var pressed = button.Kind switch
            {
                Kind.Append => lanes * scale + value,
                Kind.Multiply => lanes * value,
                Kind.Divide or Kind.Backspace => (lanes * magic) >>> shift,
                Kind.Replace => ReplaceDigit256(lanes, digit, value, scale, magic, shift),
                _ => Octal256(lanes)
            };
            pressed.CopyTo(results);
            var valid = Vector256.LessThanOrEqual(pressed, limit).ExtractMostSignificantBits();
            if (end - i < Vector256<int>.Count)
                valid &= (1u << (end - i)) - 1;
            for (; valid != 0; valid &= valid - 1)
            {
                var result = results[BitOperations.TrailingZeroCount(valid)];
                if (Mark(seen, result))
                {
                    sum += result;
                    queue[next++] = result;
                }
            }
        }
    }

    // A zero divisor must throw like the scalar path. A replace of more than one digit needs string math.
    private static bool CanVectorize(in Button button) => button.Kind switch
    {
        Kind.Divide => button.Value != 0,
        Kind.Replace => button.Digit >= 0,
        _ => true
    };

    // AVX2 has no integer divide. Values stay below 2^14, so this multiply and shift is exact and fits in 32 bits.
    private static (Vector256<int> Magic, int Shift) Reciprocal(int divisor)
    {
        var shift = 14 + BitOperations.Log2(BitOperations.RoundUpToPowerOf2((uint)divisor));
        var magic = (int)(((1L << shift) + divisor - 1) / divisor);
        return (Vector256.Create(magic), shift);
    }

    // A value up to the limit has at most five octal digits.
    private static Vector256<int> Octal256(Vector256<int> value)
    {
        var seven = Vector256.Create(7);
        return (value & seven)
            + ((value >>> 3) & seven) * 10
            + ((value >>> 6) & seven) * 100
            + ((value >>> 9) & seven) * 1000
            + (value >>> 12) * 10000;
    }

    // Leading zeros are not on the screen, so a digit counts only if the value has that many digits.
    // A place above the limit gives the same result as the true place, and the clamp keeps the products in 32 bits.
    private static Vector256<int> ReplaceDigit256(Vector256<int> value, Vector256<int> digit, Vector256<int> replacement, Vector256<int> scale, Vector256<int> magic, int shift)
    {
        var ten = Vector256.Create(10);
        var maxPlace = Vector256.Create(Limit + 1);
        var result = Vector256<int>.Zero;
        var place = Vector256<int>.One;
        for (var k = 0; k < 4; k++)
        {
            var quotient = (value * magic) >>> shift;
            var current = value - quotient * ten;
            var hit = Vector256.Equals(current, digit);
            var piece = Vector256.ConditionalSelect(hit, replacement, current);
            if (k > 0)
                piece &= ~Vector256.Equals(value, Vector256<int>.Zero);
            result += piece * place;
            place = Vector256.Min(place * Vector256.ConditionalSelect(hit, scale, ten), maxPlace);
            value = quotient;
        }
        return result;
    }

    private static bool Mark(Span<ulong> seen, int value)
    {
        ref var word = ref seen[value >> 6];
        var bit = 1UL << value;
        if ((word & bit) != 0)
            return false;
        word |= bit;
        return true;
    }

    // A number above the limit still pushes the result above the limit after the clamp, but the math cannot overflow.
    private static Button Clamp(Button button) =>
        button with { Value = Math.Min(button.Value, Limit + 1), Scale = Math.Min(button.Scale, (Limit + 1) * 10UL) };

    // Zero can mark a free slot. The start value is zero, so zero is never new and adds nothing to the sum.
    private static bool Add(Span<ulong> table, int shift, ulong value)
    {
        if (value == 0)
            return false;
        var mask = table.Length - 1;
        var slot = (int)((value * 0x9E3779B97F4A7C15) >> shift);
        while (true)
        {
            var current = table[slot];
            if (current == value)
                return false;
            if (current == 0)
            {
                table[slot] = value;
                return true;
            }
            slot = (slot + 1) & mask;
        }
    }

    // Checked math stops the run if a result does not fit, instead of giving a wrong sum.
    private static ulong Press(ulong value, in Button button) => button.Kind switch
    {
        Kind.Append => checked(value * button.Scale + button.Value),
        Kind.Multiply => checked(value * button.Value),
        Kind.Divide => value / button.Value,
        Kind.Replace when button.Digit >= 0 => ReplaceDigit(value, button),
        Kind.Replace => ulong.Parse(value.ToString().Replace(button.From!, button.To)),
        Kind.Octal => Octal(value),
        _ => value / 10
    };

    // The loop must run once for zero, because the screen shows "0" and [0->B] can change it.
    private static ulong ReplaceDigit(ulong value, in Button button)
    {
        ulong result = 0, place = 1;
        while (true)
        {
            var digit = value % 10;
            value /= 10;
            var hit = (int)digit == button.Digit;
            result = checked(result + (hit ? button.Value : digit) * place);
            if (value == 0)
                return result;
            place = checked(place * (hit ? button.Scale : 10));
        }
    }

    private static ulong Octal(ulong value)
    {
        ulong result = 0, place = 1;
        while (true)
        {
            result = checked(result + (value & 7) * place);
            value >>= 3;
            if (value == 0)
                return result;
            place = checked(place * 10);
        }
    }

    // Each button that we drop here removes a factor from the n^3 presses at the last step.
    private static Button[] Parse(string input)
    {
        var buttons = new List<Button>();
        var rest = input.AsSpan();
        for (var open = rest.IndexOf('['); open >= 0; open = rest.IndexOf('['))
        {
            rest = rest[(open + 1)..];
            var close = rest.IndexOf(']');
            var button = ParseButton(rest[..close]);
            rest = rest[(close + 1)..];
            if (!IsIdentity(button) && !buttons.Contains(button))
                buttons.Add(button);
        }
        return [.. buttons];
    }

    private static Button ParseButton(ReadOnlySpan<char> label)
    {
        if (label.SequenceEqual("oct"))
            return new Button(Kind.Octal);
        if (label.SequenceEqual("bksp"))
            return new Button(Kind.Backspace);
        if (label[0] == '*')
            return new Button(Kind.Multiply, ulong.Parse(label[1..]));
        if (label[0] == '/')
            return new Button(Kind.Divide, ulong.Parse(label[1..]));

        var arrow = label.IndexOf("->");
        if (arrow < 0)
            return new Button(Kind.Append, ulong.Parse(label), Pow10[label.Length]);

        var from = label[..arrow];
        var to = label[(arrow + 2)..];
        var digit = from.Length == 1 ? from[0] - '0' : -1;
        return new Button(Kind.Replace, ulong.Parse(to), Pow10[to.Length], digit, from.ToString(), to.ToString());
    }

    private static bool IsIdentity(Button button) => button.Kind switch
    {
        Kind.Multiply or Kind.Divide => button.Value == 1,
        Kind.Replace => button.From == button.To,
        _ => false
    };

    private static ReadOnlySpan<ulong> Pow10 =>
    [
        1, 10, 100, 1_000, 10_000, 100_000, 1_000_000, 10_000_000, 100_000_000, 1_000_000_000,
        10_000_000_000, 100_000_000_000, 1_000_000_000_000, 10_000_000_000_000, 100_000_000_000_000,
        1_000_000_000_000_000, 10_000_000_000_000_000, 100_000_000_000_000_000, 1_000_000_000_000_000_000,
        10_000_000_000_000_000_000
    ];
}
