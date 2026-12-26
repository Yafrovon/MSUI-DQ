namespace Fps.Core.Tests;

/// <summary>Finds shipped data files under the repository root so tests validate the real rows.</summary>
public static class RepoData
{
    public static string Root { get; } = FindRoot();

    public static string Read(string relativePath) => File.ReadAllText(Path.Combine(Root, relativePath));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SuperUIFps.slnx"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("SuperUIFps.slnx not found above " + AppContext.BaseDirectory);
    }
}
