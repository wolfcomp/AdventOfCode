namespace AdventOfCode.Framework;

public static class Scaffolder
{
    public static int Create(string root, int year, int day)
    {
        if (year < 2015 || day is < 1 or > 25)
        {
            Console.Error.WriteLine("The year must be 2015 or later, and the day must be from 1 to 25.");
            return 1;
        }

        var solutionFile = Path.Combine(root, "AdventOfCode", "Solutions", $"Y{year}", $"Day{day:00}.cs");
        if (File.Exists(solutionFile))
        {
            Console.Error.WriteLine($"{solutionFile} already exists.");
            return 1;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(solutionFile)!);
        File.WriteAllText(solutionFile, Template(year, day));
        Console.WriteLine($"Created {solutionFile}");

        var exampleFile = Path.Combine(root, "inputs", $"{year}", $"day{day:00}.example.txt");
        if (!File.Exists(exampleFile))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(exampleFile)!);
            File.WriteAllText(exampleFile, "");
            Console.WriteLine($"Created {exampleFile}");
        }
        return 0;
    }

    private static string Template(int year, int day) => $$"""
        namespace AdventOfCode.Solutions.Y{{year}};

        [Puzzle({{year}}, {{day}})]
        public sealed class Day{{day:00}} : ISolution
        {
            public string? PartOne(string input)
            {
                return null;
            }

            public string? PartTwo(string input)
            {
                return null;
            }
        }

        """;
}
