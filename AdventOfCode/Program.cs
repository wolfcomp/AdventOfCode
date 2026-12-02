var root = RepoPaths.FindRoot();

if (args is ["new", var yearText, var dayText])
{
    if (!int.TryParse(yearText, out var year) || !int.TryParse(dayText, out var day))
    {
        Console.Error.WriteLine("Usage: new <year> <day>");
        return 1;
    }
    return Scaffolder.Create(root, year, day);
}

var puzzles = PuzzleRegistry.Discover();
var settings = RunSettings.Load(Path.Combine(root, RunSettings.FileName));
var useExample = args.Contains("--example");
var cliSelectors = args.Where(a => !a.StartsWith("--")).ToList();
PuzzleId? latest = puzzles.Count > 0 ? puzzles[^1].Id : null;

List<Selector> include, exclude;
try
{
    // An explicit request on the command line must always run, so it also ignores the exclude list.
    include = [.. (cliSelectors.Count > 0 ? cliSelectors : settings.Include).Select(s => Selector.Parse(s, latest))];
    exclude = cliSelectors.Count > 0 ? [] : [.. settings.Exclude.Select(s => Selector.Parse(s, latest))];
}
catch (FormatException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

var runner = new Runner(new InputStore(root, settings), include, exclude, useExample);
return await runner.RunAsync(puzzles) ? 0 : 1;
