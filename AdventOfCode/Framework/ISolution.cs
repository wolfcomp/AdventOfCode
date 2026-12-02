namespace AdventOfCode.Framework;

/// <summary>
/// One day's puzzle. Mark the class with <see cref="PuzzleAttribute"/> so the runner finds it.
/// Return <c>null</c> from a part that is not solved yet.
/// </summary>
public interface ISolution
{
    string? PartOne(string input);

    string? PartTwo(string input);
}
