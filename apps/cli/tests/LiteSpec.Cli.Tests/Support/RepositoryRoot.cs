using System.Runtime.CompilerServices;

namespace LiteSpec.Cli.Tests.Support;

/// <summary>
///     The LiteSpec repository root, found above the test sources, so the suite resolves
///     it the same way when the test host runs the assembly from a copy elsewhere.
/// </summary>
static class RepositoryRoot
{
    /// <summary>Gets the LiteSpec repository root, found above the test sources.</summary>
    public static string Root { get; } = FindRoot();

    /// <summary>Points the release lookup at the repository root when nothing else did.</summary>
    [ModuleInitializer]
    internal static void UseRepositoryRoot()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LITESPEC_HOME")))
        {
            Environment.SetEnvironmentVariable("LITESPEC_HOME", Root);
        }
    }

    /// <summary>Walks up from the source folder to the folder that holds the release manifest.</summary>
    /// <param name="path">The source file asking, captured from the caller.</param>
    /// <returns>The path of the repository root.</returns>
    internal static string FindRoot([CallerFilePath] string path = "")
    {
        var folder = Path.GetDirectoryName(path) is { } start ? new DirectoryInfo(start) : null;

        for (; folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "litespec.manifest.yaml")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException("The test binary sits outside a LiteSpec checkout.");
    }
}
