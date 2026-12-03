namespace AdventOfCode.Framework;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PuzzleAttribute(int year, int day, string title = "") : Attribute
{
    public int Year { get; } = year;
    public int Day { get; } = day;
    public string Title { get; } = title;
    public string Variant { get; set; } = "";
}

public readonly record struct PuzzleId(int Year, int Day)
{
    public override string ToString() => $"{Year} Day {Day:00}";
}
