using System.Text.Json;

namespace AdventOfCode.Framework;

public sealed class RunSettings
{
    public const string FileName = "aoc.settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public List<string> Include { get; set; } = ["latest"];
    public List<string> Exclude { get; set; } = [];
    public bool DownloadMissingInput { get; set; } = true;
    public string Contact { get; set; } = "";

    public static RunSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new RunSettings();
        }
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<RunSettings>(stream, JsonOptions) ?? new RunSettings();
    }
}
