using System.Diagnostics;
using System.Globalization;

namespace AdventOfCode.Framework;

public sealed class Runner(InputStore inputs, IReadOnlyList<Selector> include, IReadOnlyList<Selector> exclude, bool useExample)
{
    private static readonly int[] Parts = [1, 2];

    private int _failures;

    /// <returns>False if an answer does not match the expected example answer.</returns>
    public async Task<bool> RunAsync(IEnumerable<PuzzleEntry> puzzles)
    {
        var ranAny = false;
        foreach (var puzzle in puzzles)
        {
            var parts = Parts.Where(p => ShouldRun(puzzle.Id, p)).ToArray();
            if (parts.Length == 0)
            {
                continue;
            }

            ranAny = true;
            var title = puzzle.Title.Length > 0 ? $": {puzzle.Title}" : "";
            var mode = useExample ? " [example input]" : "";
            Console.WriteLine($"{puzzle.Id}{title}{mode}");

            var solution = puzzle.Create();
            foreach (var part in parts)
            {
                await RunPartAsync(solution, puzzle.Id, part);
            }
        }

        if (!ranAny)
        {
            Console.WriteLine($"No puzzle matches the selection. Check {RunSettings.FileName} or the command-line selectors.");
        }
        else if (_failures > 0)
        {
            Write($"{_failures} example answer(s) do not match.", ConsoleColor.Red);
        }
        return _failures == 0;
    }

    private bool ShouldRun(PuzzleId id, int part) =>
        include.Any(s => s.Matches(id, part)) && !exclude.Any(s => s.Matches(id, part));

    private async Task RunPartAsync(ISolution solution, PuzzleId id, int part)
    {
        PuzzleInput input;
        try
        {
            input = await inputs.LoadAsync(id, part, useExample);
        }
        catch (InputUnavailableException ex)
        {
            Write($"  Part {part}: {ex.Message}", ConsoleColor.Yellow);
            return;
        }

        var timer = Stopwatch.StartNew();
        try
        {
            var answer = part == 1 ? solution.PartOne(input.Text) : solution.PartTwo(input.Text);
            timer.Stop();
            if (answer is null)
            {
                Write($"  Part {part}: not solved", ConsoleColor.DarkGray);
                return;
            }

            var elapsed = Format(timer.Elapsed);
            // The site and the example files use "." for decimals, so the local number format must not apply.
            var actual = Convert.ToString(answer, CultureInfo.InvariantCulture);

            if (input.Expected is null)
            {
                var note = useExample ? "  (no expected answer in the example file)" : "";
                Write($"  Part {part}: {actual}  ({elapsed}){note}", useExample ? ConsoleColor.Yellow : ConsoleColor.Green);
            }
            else if (actual == input.Expected)
            {
                Write($"  Part {part}: {actual}  PASS  ({elapsed})", ConsoleColor.Green);
            }
            else
            {
                _failures++;
                Write($"  Part {part}: {actual}  FAIL, expected {input.Expected}  ({elapsed})", ConsoleColor.Red);
            }
        }
        // With a debugger attached, let the exception go so that the debugger stops where it occurs.
        catch (Exception ex) when (!Debugger.IsAttached)
        {
            Write($"  Part {part}: {ex}", ConsoleColor.Red);
        }
    }

    private static string Format(TimeSpan elapsed) =>
        elapsed.TotalSeconds >= 1 ? $"{elapsed.TotalSeconds:F2} s" : $"{elapsed.TotalMilliseconds:F2} ms";

    private static void Write(string text, ConsoleColor color)
    {
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ResetColor();
    }
}
