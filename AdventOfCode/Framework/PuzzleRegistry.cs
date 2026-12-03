using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace AdventOfCode.Framework;

public sealed record PuzzleEntry(
    PuzzleId Id,
    string Title,
    string Variant,
    [param: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
    [property: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)]
    Type Type)
{
    public ISolution Create() => (ISolution)Activator.CreateInstance(Type)!;
}

public static class PuzzleRegistry
{
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project file roots this assembly, thus the trimmer keeps all solution types.")]
    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "The project file roots this assembly, thus the trimmer keeps all solution constructors.")]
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
            entries.Add(new PuzzleEntry(new PuzzleId(attribute.Year, attribute.Day), attribute.Title, attribute.Variant, type));
        }

        var duplicate = entries.GroupBy(e => (e.Id, e.Variant)).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            var variant = duplicate.Key.Variant.Length > 0 ? $" variant '{duplicate.Key.Variant}'" : "";
            throw new InvalidOperationException(
                $"More than one solution is registered for {duplicate.Key.Id}{variant}: {string.Join(", ", duplicate.Select(e => e.Type.FullName))}.");
        }

        // The runner times variants against the main solution, thus the main solution must come first.
        return entries.OrderBy(e => e.Id.Year).ThenBy(e => e.Id.Day).ThenBy(e => e.Variant, StringComparer.Ordinal).ToList();
    }
}
