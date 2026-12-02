namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 1)]
public sealed class Day01 : ISolution
{
    public string PartOne(string input)
    {
        var ints = input.Split('\n').Select(int.Parse);
        Dictionary<int, int> pairs = [];
        foreach (var i in ints)
        {
            if (pairs.TryGetValue(i, out int value))
                pairs[i] = ++value;
            else
                pairs[i] = 1;
        }
        return pairs.OrderByDescending(k => k.Value).Take(3).Aggregate(1, (a,k) => a * k.Key).ToString();
    }

    public string PartTwo(string input)
    {
        var ints = input.Split('\n').Select(int.Parse);
        Dictionary<int, int> pairs = [];
        foreach (var i in ints)
        {
            if (pairs.TryGetValue(i, out int value))
                pairs[i] = ++value;
            else
                pairs[i] = 1;
        }
        return pairs.OrderBy(k => k.Value).Take(3).Aggregate(1, (a,k) => a * k.Key).ToString();
    }
}
