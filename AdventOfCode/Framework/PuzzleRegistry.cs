using System.Reflection;

namespace AdventOfCode.Framework;

public sealed record PuzzleEntry(PuzzleId Id, string Title, Type Type)
{
    public ISolution Create() => (ISolution)Activator.CreateInstance(Type)!;
}

public static class PuzzleRegistry
{
    public static IReadOnlyList<PuzzleEntry> Discover()
    {
        var entries = new List<PuzzleEntry>();
        var solutionTypes = typeof(PuzzleRegistry).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ISolution).IsAssignableFrom(t));

        foreach (var type in solutionTypes)
        {
            // A solution without the attribute never runs, and the user gets no other sign of that.
            var attribute = type.GetCustomAttribute<PuzzleAttribute>()
                ?? throw new InvalidOperationException($"{type.FullName} implements ISolution but has no [Puzzle] attribute.");
            entries.Add(new PuzzleEntry(new PuzzleId(attribute.Year, attribute.Day), attribute.Title, type));
        }

        var duplicate = entries.GroupBy(e => e.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException(
                $"More than one solution is registered for {duplicate.Key}: {string.Join(", ", duplicate.Select(e => e.Type.FullName))}.");
        }

        return entries.OrderBy(e => e.Id.Year).ThenBy(e => e.Id.Day).ToList();
    }
}
