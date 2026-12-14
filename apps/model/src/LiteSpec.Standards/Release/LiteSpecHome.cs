using System.Threading;
using System.Text.Json.Nodes;

namespace LiteSpec.Standards;

/// <summary>
///     Finds the LiteSpec release this tool carries: the folder that holds
///     <c>litespec.manifest.yaml</c>, its schemas and its docs. The tool package
///     ships that release beside its own binary, so the tool locates it from its
///     own binary rather than from the consumer.
/// </summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
public static class LiteSpecHome
{
    /// <summary>The manifest file name.</summary>
    public const string ManifestFile = "litespec.manifest.yaml";

    /// <summary>The located release root, computed once.</summary>
    static readonly Lazy<string?> root = new(Locate);

    /// <summary>The in-process release root override of the current execution context, or null for the located root.</summary>
    static readonly AsyncLocal<string?> Override = new();

    /// <summary>Gets the LiteSpec release root, or null when none is found.</summary>
    public static string? Root => Override.Value is { } home ? ResolveConfigured(home) : root.Value;

    /// <summary>
    ///     Sets the release root for the current execution context, ahead of the
    ///     process <c>LITESPEC_HOME</c> variable, until the returned scope is disposed.
    ///     A null home clears the override. The scope flows across awaits and tasks
    ///     started inside it, so parallel checks of one command read one release root.
    /// </summary>
    /// <param name="home">The release root folder, or null to clear the override.</param>
    /// <returns>A scope that restores the previous override when disposed.</returns>
    public static IDisposable UseOverride(string? home)
    {
        var previous = Override.Value;
        Override.Value = home;

        return new OverrideScope(previous);
    }

    /// <summary>Restores the release root override that a <see cref="UseOverride"/> scope replaced.</summary>
    /// <param name="previous">The override in force before the scope.</param>
    private sealed class OverrideScope(string? previous) : IDisposable
    {
        /// <summary>Whether the scope already restored the previous override.</summary>
        bool disposed;

        /// <summary>Restores the previous override, once.</summary>
        public void Dispose()
        {
            if (!disposed)
            {
                disposed = true;
                Override.Value = previous;
            }
        }
    }

    /// <summary>Resolves a configured release root: the folder itself when it holds the manifest, else null.</summary>
    /// <param name="configured">The configured release root folder.</param>
    /// <returns>The full folder path, or null when it holds no manifest.</returns>
    static string? ResolveConfigured(string configured) =>
        !string.IsNullOrWhiteSpace(configured) && File.Exists(Path.Combine(configured, ManifestFile))
            ? Path.GetFullPath(configured)
            : null;

    /// <summary>The LiteSpec release root, or a failure naming how to point at one.</summary>
    /// <returns>The LiteSpec release root.</returns>
    public static string RequireRoot() =>
        Root ?? throw new InvalidOperationException(
            $"No LiteSpec release was found above '{AppContext.BaseDirectory}'. Set LITESPEC_HOME to the folder that holds {ManifestFile}.");

    /// <summary>Gets the <c>version</c> field of the manifest, or null when it cannot be read.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Version reads an optional manifest beside the tool binary and reports null on any read or parse failure, so a tool with no readable release reads as unversioned rather than crashing.")]
    public static string? Version
    {
        get
        {
            if (Root is null)
            {
                return null;
            }

            try
            {
                return ReadManifest(Root)["version"]?.GetValue<string>();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>Reads the manifest of a LiteSpec release.</summary>
    /// <param name="releaseRoot">The release root that holds the manifest.</param>
    /// <returns>The manifest object.</returns>
    /// <exception cref="IOException">The manifest cannot be read.</exception>
    /// <exception cref="LiteSpec.Model.JsonTextException">The manifest is not valid YAML, or not a mapping.</exception>
    public static JsonObject ReadManifest(string releaseRoot)
    {
        var file = Path.Combine(releaseRoot, ManifestFile);
        return RecordText.Read(file) as JsonObject ?? throw new LiteSpec.Model.JsonTextException($"{ManifestFile} is not a mapping.", 1);
    }

    /// <summary>A path inside the LiteSpec release, from forward-slash segments.</summary>
    /// <param name="relative">The forward-slash path inside the release.</param>
    /// <returns>The full path inside the LiteSpec release.</returns>
    public static string PathTo(string relative) =>
        Path.Combine(RequireRoot(), relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Locates the LiteSpec release root.</summary>
    /// <returns>The release root, or null when none is found.</returns>
    static string? Locate()
    {
        var configured = Environment.GetEnvironmentVariable("LITESPEC_HOME");

        if (!string.IsNullOrWhiteSpace(configured))
        {
            return File.Exists(Path.Combine(configured, ManifestFile)) ? Path.GetFullPath(configured) : null;
        }

        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, ManifestFile)))
            {
                return folder.FullName;
            }
        }

        return null;
    }
}
