using System.Text.Json;
using System.Text.Json.Serialization;

namespace AdventOfCode.Framework;

public sealed class RunSettings
{
    public const string FileName = "aoc.settings.json";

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
        return JsonSerializer.Deserialize(stream, RunSettingsJsonContext.Default.RunSettings) ?? new RunSettings();
    }
}

// Native AOT cannot use reflection-based JSON, thus the serializer code comes from the source generator.
[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(RunSettings))]
internal sealed partial class RunSettingsJsonContext : JsonSerializerContext;
