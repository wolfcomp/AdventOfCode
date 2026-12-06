using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 6)]
public sealed class Day06 : ISolution
{
    private const int Empty = -1;
    private const int Target = 2026;

    private readonly record struct Point(long X, long Y)
    {
        public static Point operator -(Point a, Point b) => new(a.X - b.X, a.Y - b.Y);
    }

    private static readonly (int Id, Point At)[] Anchors = [(1, new(47, 30)), (2, new(29, 59)), (3, new(56, 35))];

    // The middle light is the only light at the largest distance from the border.
    // Border lights have fewer than four wires. The search starts from all of them at the same time.
    public string? PartOne(string input)
    {
        var grid = new Grid(input);
        var queue = new int[grid.Count];
        var seeds = Select(grid.Wires, 1, 3, queue);
        if (seeds == 0)
            return null;
        var end = Search(grid, queue, seeds, new int[grid.Count]);
        return grid.Name(queue[end - 1]).ToString();
    }

    // Corner A is at row 0, column 0, and corner B is at row 0, column "side".
    // The distance from A is row + column. The distance from B is row + side - column.
    public string? PartTwo(string input)
    {
        var grid = new Grid(input);
        var (anchors, target) = Placement(input);
        var queue = new int[grid.Count];
        if (Select(grid.Wires, 2, 2, queue) != 4)
            throw new InvalidDataException("The grid does not have four corners.");
        int[] corners = [.. queue.AsSpan(0, 4)];

        var fromA = new int[grid.Count];
        queue[0] = corners[0];
        Search(grid, queue, 1, fromA);
        var b = corners[1];
        foreach (var corner in corners.AsSpan(2))
        {
            if (fromA[corner] < fromA[b])
                b = corner;
        }
        var side = fromA[b];
        var fromB = new int[grid.Count];
        queue[0] = b;
        Search(grid, queue, 1, fromB);

        Point Cell(int id)
        {
            var light = grid.Light(id);
            return new((fromA[light] - fromB[light] + side) / 2, (fromA[light] + fromB[light] - side) / 2);
        }

        var origin = Cell(anchors[0].Id);
        var d = Cell(anchors[1].Id) - origin;
        var e = Cell(anchors[2].Id) - origin;
        var t = anchors[1].At - anchors[0].At;
        var u = anchors[2].At - anchors[0].At;
        var scale = d.X * d.X + d.Y * d.Y;
        foreach (var mirror in (ReadOnlySpan<bool>)[false, true])
        {
            var matrix = Fit(d, t, mirror);
            if (Apply(matrix, e, mirror) != new Point(u.X * scale, u.Y * scale))
                continue;
            var p = Apply(matrix, Cell(target) - origin, mirror);
            var at = anchors[0].At;
            return $"{Divide(at.X, p.X, scale)},{Divide(at.Y, p.Y, scale)}";
        }
        throw new InvalidDataException("No rotation, flip and scale puts the anchor lights at their coordinates.");
    }

    // A rotation with a scale is [[p, -q], [q, p]]. A flip with a scale is [[p, q], [q, -p]].
    // The matrix holds p and q times |d|^2, which keeps all values as integers.
    private static Point Fit(Point d, Point t, bool mirror) => mirror
        ? new(t.X * d.X - t.Y * d.Y, t.X * d.Y + t.Y * d.X)
        : new(t.X * d.X + t.Y * d.Y, t.Y * d.X - t.X * d.Y);

    private static Point Apply(Point m, Point v, bool mirror) => mirror
        ? new(m.X * v.X + m.Y * v.Y, m.Y * v.X - m.X * v.Y)
        : new(m.X * v.X - m.Y * v.Y, m.Y * v.X + m.X * v.Y);

    // The site uses "." for decimals, and the local number format can use ",".
    private static string Divide(long origin, long numerator, long denominator) =>
        numerator % denominator == 0
            ? (origin + numerator / denominator).ToString()
            : (origin + (double)numerator / denominator).ToString(CultureInfo.InvariantCulture);

    // The example uses other anchors and another target than the real puzzle.
    // Lines "id=x,y" and "id=?" in the input let an example file give its own values.
    private static ((int Id, Point At)[] Anchors, int Target) Placement(string input)
    {
        var anchors = new List<(int, Point)>();
        var target = Target;
        foreach (var line in input.AsSpan().EnumerateLines())
        {
            var equals = line.IndexOf('=');
            if (equals < 0)
                continue;
            var id = int.Parse(line[..equals]);
            var at = line[(equals + 1)..];
            var comma = at.IndexOf(',');
            if (comma < 0)
                target = id;
            else
                anchors.Add((id, new Point(long.Parse(at[..comma]), long.Parse(at[(comma + 1)..]))));
        }
        return (anchors.Count == 3 ? [.. anchors] : Anchors, target);
    }

    // An ID that is not in the manual has zero wires. The byte subtraction wraps zero to 255, which is out of range.
    private static int Select(ReadOnlySpan<byte> wires, byte min, byte max, Span<int> output)
    {
        var found = 0;
        var i = 0;
        if (Vector256.IsHardwareAccelerated)
        {
            var low = Vector256.Create(min);
            var range = Vector256.Create((byte)(max - min));
            for (; i <= wires.Length - Vector256<byte>.Count; i += Vector256<byte>.Count)
            {
                var hit = Vector256.LessThanOrEqual(Vector256.Create(wires[i..]) - low, range).ExtractMostSignificantBits();
                for (; hit != 0; hit &= hit - 1)
                    output[found++] = i + BitOperations.TrailingZeroCount(hit);
            }
        }

        for (; i < wires.Length; i++)
        {
            if ((byte)(wires[i] - min) <= max - min)
                output[found++] = i;
        }
        return found;
    }

    private static int Search(Grid grid, Span<int> queue, int seeds, Span<int> distance)
    {
        distance.Fill(Empty);
        foreach (var light in queue[..seeds])
            distance[light] = 0;

        var end = seeds;
        for (var head = 0; head < end; head++)
        {
            var light = queue[head];
            var next = distance[light] + 1;
            foreach (var neighbour in grid.Slots.AsSpan(light * 4, 4))
            {
                if (neighbour >= 0 && distance[neighbour] < 0)
                {
                    distance[neighbour] = next;
                    queue[end++] = neighbour;
                }
            }
        }
        return end;
    }

    private sealed class Grid
    {
        private readonly int[]? _names;
        private readonly Dictionary<int, int>? _index;

        // A grid light has a maximum of four wires. One Vector128 holds all wires of one light.
        public int[] Slots { get; }

        public byte[] Wires { get; }

        public int Count => Wires.Length;

        // The edge list has approximately four entries for each light.
        // If the largest ID is more than the list length, a direct index uses too much memory.
        public Grid(string input)
        {
            var edges = Parse(input, out var maxId);
            var span = CollectionsMarshal.AsSpan(edges);
            if (maxId >= span.Length)
                (_names, _index) = Compact(span);
            var count = _names?.Length ?? maxId + 1;

            Slots = new int[count * 4];
            Slots.AsSpan().Fill(Empty);
            Wires = new byte[count];
            for (var i = 0; i < span.Length; i += 2)
            {
                Link(span[i], span[i + 1]);
                Link(span[i + 1], span[i]);
            }
        }

        public int Name(int light) => _names?[light] ?? light;

        public int Light(int id)
        {
            var light = _index is null ? id : _index.GetValueOrDefault(id, -1);
            if ((uint)light >= (uint)Count || Wires[light] == 0)
                throw new InvalidDataException($"Light {id} is not in the manual.");
            return light;
        }

        // The manual can give a wire from both ends. A copy must not use a slot.
        private void Link(int from, int to)
        {
            ref var start = ref Slots[from * 4];
            var wires = Vector128.LoadUnsafe(ref start);
            if (Vector128.EqualsAny(wires, Vector128.Create(to)))
                return;
            var free = Vector128.Equals(wires, Vector128.Create(Empty)).ExtractMostSignificantBits();
            if (free == 0)
                throw new InvalidDataException($"Light {Name(from)} has more than four wires.");
            Unsafe.Add(ref start, BitOperations.TrailingZeroCount(free)) = to;
            Wires[from]++;
        }

        private static (int[] Names, Dictionary<int, int> Index) Compact(Span<int> edges)
        {
            var index = new Dictionary<int, int>();
            var names = new List<int>();
            foreach (ref var id in edges)
            {
                ref var compact = ref CollectionsMarshal.GetValueRefOrAddDefault(index, id, out var exists);
                if (!exists)
                {
                    compact = names.Count;
                    names.Add(id);
                }
                id = compact;
            }
            return ([.. names], index);
        }

        // A placement line can hold a negative coordinate, so a dash alone does not identify a wire line.
        private static List<int> Parse(string input, out int maxId)
        {
            var edges = new List<int>(input.Length / 2);
            maxId = 0;
            foreach (var line in input.AsSpan().EnumerateLines())
            {
                var dash = line.IndexOf('-');
                if (dash < 0 || line.Contains('='))
                    continue;
                var from = int.Parse(line[..dash]);
                maxId = Math.Max(maxId, from);
                var targets = line[(dash + 1)..];
                foreach (var range in targets.Split(','))
                {
                    var to = int.Parse(targets[range]);
                    maxId = Math.Max(maxId, to);
                    edges.Add(from);
                    edges.Add(to);
                }
            }
            return edges;
        }
    }
}
