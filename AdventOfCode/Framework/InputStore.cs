namespace AdventOfCode.Framework;

public sealed class InputUnavailableException(string message) : Exception(message);

/// <param name="Expected">The answer from the last line of an example file, or null if there is no answer to compare.</param>
public sealed record PuzzleInput(string Text, string? Expected);

/// <summary>
/// Reads inputs from <c>inputs/&lt;year&gt;/dayDD.txt</c>. Example inputs are <c>dayDD.example.txt</c>,
/// or <c>dayDD.example2.txt</c> when part 2 has a different example.
/// The last line of an example file holds the expected answers as <c>part1|part2</c>.
/// In <c>dayDD.example2.txt</c>, the last line holds only the part 2 answer.
/// </summary>
public sealed class InputStore(string root, RunSettings settings)
{
    private const string SessionFileName = ".aoc-session";
    private const string SessionVariable = "AOC_SESSION";

    // Puzzles unlock at midnight US Eastern Standard Time.
    private static readonly TimeSpan UnlockOffset = TimeSpan.FromHours(-5);

    private static readonly HttpClient Http = new() { BaseAddress = new Uri("https://adventofcode.com/") };

    private readonly string _inputRoot = Path.Combine(root, "inputs");

    public string PathFor(PuzzleId id, int part, bool example)
    {
        var folder = Path.Combine(_inputRoot, id.Year.ToString());
        if (!example)
        {
            return Path.Combine(folder, $"day{id.Day:00}.txt");
        }
        var partExample = Path.Combine(folder, $"day{id.Day:00}.example{part}.txt");
        return File.Exists(partExample) ? partExample : Path.Combine(folder, $"day{id.Day:00}.example.txt");
    }

    public async Task<PuzzleInput> LoadAsync(PuzzleId id, int part, bool example)
    {
        var path = PathFor(id, part, example);
        if (!File.Exists(path))
        {
            if (example || !settings.DownloadMissingInput)
            {
                throw new InputUnavailableException($"No input file at {path}");
            }
            await DownloadAsync(id, path);
        }

        var text = Normalize(await File.ReadAllTextAsync(path));
        return example
            ? SplitExample(text, part, path.EndsWith($".example{part}.txt", StringComparison.Ordinal))
            : new PuzzleInput(text, null);
    }

    // Editors on Windows can save CRLF, and most puzzles split on "\n" and do not expect a final empty line.
    private static string Normalize(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n');

    private static PuzzleInput SplitExample(string text, int part, bool isPartFile)
    {
        var split = text.LastIndexOf('\n');
        var body = split < 0 ? "" : text[..split].TrimEnd('\n');
        var answerLine = text[(split + 1)..].Trim();
        var expected = isPartFile
            ? answerLine
            : answerLine.Split('|', StringSplitOptions.TrimEntries).ElementAtOrDefault(part - 1);
        return new PuzzleInput(body, string.IsNullOrEmpty(expected) ? null : expected);
    }

    private async Task DownloadAsync(PuzzleId id, string path)
    {
        // The site asks automated tools not to request an input before the puzzle unlocks.
        var unlock = new DateTimeOffset(id.Year, 12, id.Day, 0, 0, 0, UnlockOffset);
        if (DateTimeOffset.UtcNow < unlock)
        {
            throw new InputUnavailableException($"{id} unlocks at {unlock.ToLocalTime():yyyy-MM-dd HH:mm}.");
        }

        var session = ReadSession()
            ?? throw new InputUnavailableException(
                $"No input file at {path}. Set {SessionVariable} or create {SessionFileName} in the repository root to download it.");

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{id.Year}/day/{id.Day}/input");
        request.Headers.Add("Cookie", $"session={session}");
        var contact = string.IsNullOrWhiteSpace(settings.Contact) ? "" : $" ({settings.Contact})";
        request.Headers.TryAddWithoutValidation("User-Agent", $"AdventOfCode-CSharp-Runner{contact}");

        using var response = await Http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new InputUnavailableException(
                $"Download of {id} input failed with {(int)response.StatusCode} {response.ReasonPhrase}. Check that the session cookie is current.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, await response.Content.ReadAsStringAsync());
        Console.WriteLine($"  Downloaded input to {path}");
    }

    private string? ReadSession()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable(SessionVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment.Trim();
        }
        var file = Path.Combine(root, SessionFileName);
        return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
    }
}
