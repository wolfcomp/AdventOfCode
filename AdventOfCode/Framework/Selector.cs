namespace AdventOfCode.Framework;

/// <summary>Matches puzzle parts by year, day and part. A null field matches any value.</summary>
public readonly record struct Selector(int? Year, int? Day, int? Part)
{
    public static readonly Selector All = new(null, null, null);

    public bool Matches(PuzzleId id, int part) =>
        (Year is null || Year == id.Year) && (Day is null || Day == id.Day) && (Part is null || Part == part);

    public static Selector Parse(string text, PuzzleId? latest)
    {
        var trimmed = text.Trim();
        if (trimmed is "*" || trimmed.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            return All;
        }
        if (trimmed.Equals("latest", StringComparison.OrdinalIgnoreCase))
        {
            return latest is { } id ? new(id.Year, id.Day, null) : All;
        }

        var fields = trimmed.Split('/', StringSplitOptions.TrimEntries);
        var numbers = new int?[3];
        if (fields.Length > numbers.Length)
        {
            throw Invalid(text);
        }
        for (var i = 0; i < fields.Length; i++)
        {
            numbers[i] = int.TryParse(fields[i], out var value) ? value : throw Invalid(text);
        }
        return new(numbers[0], numbers[1], numbers[2]);
    }

    private static FormatException Invalid(string text) =>
        new($"Invalid selector '{text}'. Use 'all', 'latest', 'YYYY', 'YYYY/D' or 'YYYY/D/P'.");
}
