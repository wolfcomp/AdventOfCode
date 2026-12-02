namespace AdventOfCode.Framework;

public static class RepoPaths
{
    private const string Marker = "AdventOfCode.slnx";

    // Inputs and settings stay in the source tree, not in bin, so a clean build does not delete downloaded inputs.
    public static string FindRoot()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, Marker)))
                {
                    return dir.FullName;
                }
            }
        }
        throw new InvalidOperationException($"Cannot find {Marker} in the current directory, the build directory or their parents.");
    }
}
