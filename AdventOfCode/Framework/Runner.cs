using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace AdventOfCode.Framework;

public sealed class Runner(InputStore inputs, IReadOnlyList<Selector> include, IReadOnlyList<Selector> exclude, bool useExample)
{
    private static readonly int[] Parts = [1, 2];

    private int _failures;

    private readonly record struct Result(string Answer, double Nanoseconds);

    /// <returns>False if an answer does not match the expected example answer, or a variant does not match the main solution.</returns>
    public async Task<bool> RunAsync(IEnumerable<PuzzleEntry> puzzles)
    {
        var ranAny = false;
        foreach (var variants in puzzles.GroupBy(p => p.Id))
        {
            var id = variants.Key;
            var parts = Parts.Where(p => ShouldRun(id, p)).ToArray();
            if (parts.Length == 0)
            {
                continue;
            }

            ranAny = true;
            var main = variants.First();
            var title = main.Title.Length > 0 ? $": {main.Title}" : "";
            var mode = useExample ? " [example input]" : "";
            Console.WriteLine($"{id}{title}{mode}");

            var solutions = variants.Select(v => (v.Variant, Solution: Create(v))).ToList();
            foreach (var part in parts)
            {
                var cases = await LoadInputsAsync(id, part);
                for (var i = 0; i < cases.Count; i++)
                {
                    var name = cases.Count > 1 ? $"Part {part} #{i + 1}" : $"Part {part}";
                    Result? mainResult = null;
                    foreach (var (variant, solution) in solutions)
                    {
                        var result = RunPart(solution, variant, part, name, cases[i], mainResult);
                        if (variant.Length == 0)
                        {
                            mainResult = result;
                        }
                    }
                }
            }
        }

        if (!ranAny)
        {
            Console.WriteLine($"No puzzle matches the selection. Check {RunSettings.FileName} or the command-line selectors.");
        }
        else if (_failures > 0)
        {
            Write($"{_failures} answer(s) do not match.", ConsoleColor.Red);
        }
        return _failures == 0;
    }

    private static ISolution Create(PuzzleEntry entry)
    {
        var solution = entry.Create();
        PrepareMethods(solution.GetType());
        return solution;
    }

    // Without this, the timer includes the JIT compilation of each method on its first call.
    // This compilation can take more time than the solution, often more than 1 ms.
    // Nested types hold the lambdas and iterators that the compiler makes.
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Native AOT has no JIT, thus this method does no reflection there.")]
    private static void PrepareMethods(Type type)
    {
        if (!RuntimeFeature.IsDynamicCodeCompiled || type.ContainsGenericParameters)
        {
            return;
        }

        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var method in type.GetMethods(all).Concat<MethodBase>(type.GetConstructors(all)))
        {
            if (!method.IsAbstract && !method.ContainsGenericParameters)
            {
                RuntimeHelpers.PrepareMethod(method.MethodHandle);
            }
        }
        foreach (var nested in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            PrepareMethods(nested);
        }
    }

    private bool ShouldRun(PuzzleId id, int part) =>
        include.Any(s => s.Matches(id, part)) && !exclude.Any(s => s.Matches(id, part));

    private async Task<IReadOnlyList<PuzzleInput>> LoadInputsAsync(PuzzleId id, int part)
    {
        try
        {
            return await inputs.LoadAsync(id, part, useExample);
        }
        catch (InputUnavailableException ex)
        {
            Write($"  Part {part}: {ex.Message}", ConsoleColor.Yellow);
            return [];
        }
    }

    private Result? RunPart(ISolution solution, string variant, int part, string name, PuzzleInput input, Result? main)
    {
        var label = variant.Length == 0 ? name : $"{name} [{variant}]";
        var start = Stopwatch.GetTimestamp();
        try
        {
            var answer = Solve(solution, part, input.Text);
            var first = Stopwatch.GetElapsedTime(start).TotalNanoseconds;
            if (answer is null)
            {
                // A variant can solve only the part that it compares.
                if (variant.Length == 0)
                {
                    Write($"  {label}: not solved", ConsoleColor.DarkGray);
                }
                return null;
            }

            var best = Repeat(solution, part, input.Text, first);
            var elapsed = best < first ? $"best {Format(best)}, first {Format(first)}" : Format(first);
            if (main is { } baseline)
            {
                elapsed += $", {Compare(best, baseline.Nanoseconds)}";
            }
            // The site and the example files use "." for decimals, so the local number format must not apply.
            var actual = Convert.ToString(answer, CultureInfo.InvariantCulture);

            if (input.Expected is not null)
            {
                if (actual == input.Expected)
                {
                    Write($"  {label}: {actual}  PASS  ({elapsed})", ConsoleColor.Green);
                }
                else
                {
                    _failures++;
                    Write($"  {label}: {actual}  FAIL, expected {input.Expected}  ({elapsed})", ConsoleColor.Red);
                }
            }
            // The real input has no expected answer, thus the main answer is the reference for a variant.
            else if (main is { } reference && actual != reference.Answer)
            {
                _failures++;
                Write($"  {label}: {actual}  FAIL, main solution gives {reference.Answer}  ({elapsed})", ConsoleColor.Red);
            }
            else
            {
                var note = useExample ? "  (no expected answer in the example file)" : "";
                Write($"  {label}: {actual}  ({elapsed}){note}", useExample ? ConsoleColor.Yellow : ConsoleColor.Green);
            }
            return new Result(actual, best);
        }
        // With a debugger attached, let the exception go so that the debugger stops where it occurs.
        catch (Exception ex) when (!Debugger.IsAttached)
        {
            Write($"  {label}: {ex}", ConsoleColor.Red);
            return null;
        }
    }

    private static string? Solve(ISolution solution, int part, string input) =>
        part == 1 ? solution.PartOne(input) : solution.PartTwo(input);

    private const double RepeatBudgetNs = 50_000_000;
    private const double MinBatchNs = 10_000;

    // The first run includes the first touch of code and data pages, thus it is not a fair time to compare.
    // The timer resolution is 100 ns, thus a fast solution runs in batches that are long enough to measure.
    private static double Repeat(ISolution solution, int part, string input, double firstNs)
    {
        var best = firstNs;
        var total = firstNs;
        for (var batch = 1; total < RepeatBudgetNs; )
        {
            var start = Stopwatch.GetTimestamp();
            for (var i = 0; i < batch; i++)
            {
                Solve(solution, part, input);
            }
            var elapsed = Stopwatch.GetElapsedTime(start).TotalNanoseconds;
            total += elapsed;
            if (elapsed >= MinBatchNs)
            {
                best = Math.Min(best, elapsed / batch);
            }
            else
            {
                batch *= 2;
            }
        }
        return best;
    }

    private static string Compare(double ns, double mainNs)
    {
        if (mainNs <= 0)
        {
            return "main solution too fast to compare";
        }
        var ratio = ns / mainNs;
        return ratio >= 1 ? $"{ratio:F1}x slower" : $"{1 / ratio:F1}x faster";
    }

    private static string Format(double ns) =>
        ns >= 1e9 ? $"{ns / 1e9:F2} s"
        : ns >= 1e6 ? $"{ns / 1e6:F2} ms"
        : ns >= 1e3 ? $"{ns / 1e3:F1} µs"
        : $"{ns:F0} ns";

    private static void Write(string text, ConsoleColor color)
    {
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ResetColor();
    }
}
