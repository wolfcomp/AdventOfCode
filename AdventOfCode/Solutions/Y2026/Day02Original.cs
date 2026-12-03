namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 2, Variant = "original")]
public sealed class Day02Original : ISolution
{
    public static char[] pattern = ['r', 'o', 'y', 'g', 'b', 'v', 'r', 'o', 'y', 'g', 'b', 'v'];

    public string PartOne(string input)
    {
        var programPattern = input.ToCharArray();
        var traveled = 0;

        foreach (var p in programPattern)
        {
            var k = pattern[(traveled % (pattern.Length / 2))..].IndexOf(p);
            if (k == 0) k = pattern.Length / 2;
            traveled += k;
        }

        return traveled.ToString();
    }

    public string PartTwo(string input)
    {
        var programPattern = input.ToCharArray();
        programPattern = [..programPattern.OrderByDescending(k => pattern.IndexOf(k) != 0 ? pattern.IndexOf(k) : 6)];
        var traveled = 0;

        foreach (var p in programPattern)
        {
            var k = pattern[(traveled % (pattern.Length / 2))..].IndexOf(p);
            if (k == 0) k = pattern.Length / 2;
            traveled += k;
        }

        return traveled.ToString();
    }
}
