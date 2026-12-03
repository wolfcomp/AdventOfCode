using AdventOfCode.Common;

namespace AdventOfCode.Solutions.Y2026;

[Puzzle(2026, 3)]
public sealed class Day03 : ISolution
{
    public string? PartOne(string input) => SquareCounter.Count(input).ToString();

    public string? PartTwo(string input) => SquareCounter.Count(input, tilted: true).ToString();
}
