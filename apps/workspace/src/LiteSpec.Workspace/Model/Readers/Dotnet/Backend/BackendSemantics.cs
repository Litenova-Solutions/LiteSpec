using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     The semantic model of one backend read: the compilation built from the parsed trees with
///     framework and package references, so checks read what the compiler knows instead of
///     guessing from syntax. A null holder wherever one is kept means the syntax-only path ran.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
sealed class BackendSemantics
{
    /// <summary>The syntax-only reader mode: no compilation was built.</summary>
    public const string SyntaxMode = "syntax";

    /// <summary>The semantic reader mode: a compilation was built from build output.</summary>
    public const string SemanticMode = "semantic";

    /// <summary>The fast reader mode: no in-process compilation was built, so the syntax path runs and Roslyn parity analyzers carry the semantic checks.</summary>
    public const string NoSemanticCompileMode = "no-semantic-compile";

    /// <summary>The environment variable forcing a reader mode: syntax, semantic or no-semantic-compile, anything else for automatic.</summary>
    internal const string ModeVariable = "LITESPEC_BACKEND_READER";

    /// <summary>The environment variable selecting the fast path: 1 or true skips the in-process compilation.</summary>
    internal const string NoSemanticCompileVariable = "LITESPEC_NO_SEMANTIC_COMPILE";

    /// <summary>The cached trusted-list framework references, shared by every read in the process.</summary>
    static List<MetadataReference>? framework;

    /// <summary>The gate guarding the framework cache.</summary>
    static readonly object FrameworkGate = new();

    /// <summary>The package binaries each assets file names for one set of wanted frameworks, by that file's stamp, so a file is parsed once per version of it.</summary>
    static readonly ConcurrentDictionary<(string Path, long Length, DateTime LastWriteTimeUtc, string Frameworks), PackageBinary[]> PackageBinariesCache = new();

    /// <summary>The target frameworks each assets file names, by that file's stamp, so a file is parsed once per version of it.</summary>
    static readonly ConcurrentDictionary<(string Path, long Length, DateTime LastWriteTimeUtc), string[]> FrameworksCache = new();

    /// <summary>The compilation built from the read trees.</summary>
    readonly CSharpCompilation compilation;

    /// <summary>The read trees by file path.</summary>
    readonly Dictionary<string, SyntaxTree> trees;

    /// <summary>The semantic model by tree path, built once per tree.</summary>
    readonly ConcurrentDictionary<string, SemanticModel> models = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="BackendSemantics" /> class.</summary>
    /// <param name="compilation">The compilation built from the read trees.</param>
    /// <param name="evidence">The build output the read was built from.</param>
    /// <param name="frameworkCount">The framework references the compilation was built from.</param>
    /// <param name="packageCount">The package references the compilation was built from.</param>
    /// <param name="assetsFileCount">The project assets files package resolution read.</param>
    /// <param name="buildDuration">How long the compilation build took.</param>
    /// <param name="unresolvedPackages">The packages the assets files name that no binary resolved on disk.</param>
    BackendSemantics(CSharpCompilation compilation, IReadOnlyList<string> evidence, int frameworkCount, int packageCount, int assetsFileCount, TimeSpan buildDuration, IReadOnlyList<string> unresolvedPackages)
    {
        this.compilation = compilation;
        trees = compilation.SyntaxTrees.ToDictionary(tree => tree.FilePath, StringComparer.Ordinal);
        Evidence = evidence;
        FrameworkReferenceCount = frameworkCount;
        PackageReferenceCount = packageCount;
        AssetsFileCount = assetsFileCount;
        BuildDuration = buildDuration;
        UnresolvedPackages = unresolvedPackages;
    }

    /// <summary>Gets the build output the read was built from: the project assets files and binaries found.</summary>
    public IReadOnlyList<string> Evidence { get; }

    /// <summary>Gets the framework references the compilation was built from.</summary>
    public int FrameworkReferenceCount { get; }

    /// <summary>Gets the package references the compilation was built from.</summary>
    public int PackageReferenceCount { get; }

    /// <summary>Gets the reference counts the mode line prints: the framework and package references the compilation was built from.</summary>
    public string ReferenceSummary => $"{FrameworkReferenceCount} framework references, {PackageReferenceCount} package references";

    /// <summary>Gets the project assets files package resolution read across the solution.</summary>
    public int AssetsFileCount { get; }

    /// <summary>Gets how long the compilation build took, from reference resolution to the built compilation.</summary>
    public TimeSpan BuildDuration { get; }

    /// <summary>Gets the whole milliseconds the compilation build took.</summary>
    public long BuildElapsedMilliseconds => (long)BuildDuration.TotalMilliseconds;

    /// <summary>Gets the timing the mode line can print for this build.</summary>
    public string TimingSummary => $"built in {BuildElapsedMilliseconds} ms";

    /// <summary>Gets the packages the assets files name that no binary resolved on disk, so a reduced compilation is never reported as complete.</summary>
    public IReadOnlyList<string> UnresolvedPackages { get; }

    /// <summary>Gets how many named packages no binary resolved on disk.</summary>
    public int UnresolvedPackageCount => UnresolvedPackages.Count;

    /// <summary>Gets the exact reference counts and build timing of this read in one line, with the unresolved package count when any package stayed unresolved.</summary>
    public string BuildSummary => UnresolvedPackageCount == 0
        ? $"{ReferenceSummary} from {AssetsFileCount} assets files, {TimingSummary}"
        : $"{ReferenceSummary} from {AssetsFileCount} assets files, {TimingSummary}, {UnresolvedPackageCount} unresolved package references";

    /// <summary>The semantic model of one tree, or null when the tree is not part of the read.</summary>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <returns>The semantic model of the tree, or null.</returns>
    public SemanticModel? ModelFor(SyntaxTree tree)
    {
        if (!trees.TryGetValue(tree.FilePath, out var owned))
        {
            return null;
        }

        return models.GetOrAdd(tree.FilePath, _ => compilation.GetSemanticModel(owned));
    }

    /// <summary>The semantic model of one file, or null when the file is not part of the read.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>The semantic model of the file, or null.</returns>
    public SemanticModel? ModelFor(string file) =>
        trees.TryGetValue(file, out var tree) ? ModelFor(tree) : null;

    /// <summary>Whether the file is part of the read, with every declaration of the type it holds.</summary>
    /// <param name="file">The file to read.</param>
    /// <param name="typeName">The simple type name.</param>
    /// <param name="parts">Each declaration with its tree, or empty when the file is not part of the read.</param>
    /// <returns>True when the file is part of the read; otherwise false.</returns>
    public bool TryTypesIn(string file, string typeName, out IReadOnlyList<(SyntaxTree Tree, TypeDeclarationSyntax Declared)> parts)
    {
        parts = [];

        if (!trees.TryGetValue(file, out var tree))
        {
            return false;
        }

        parts =
        [
            .. tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
                .Where(declared => declared.Identifier.ValueText == typeName)
                .Select(declared => (tree, declared)),
        ];

        return true;
    }

    /// <summary>
    ///     Builds the semantics of one read: a compilation when the backend has build output,
    ///     else null for the syntax-only path. The mode variable forces either path.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    /// <returns>The read semantics, or null when the syntax-only path runs.</returns>
    public static BackendSemantics? TryCreate(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees) =>
        TryCreate(config, trees, CliHost.Variable(ModeVariable));

    /// <summary>
    ///     Builds the semantics of one read with an explicit mode: syntax forces the
    ///     syntax-only path, semantic forces a build, and anything else builds only when the
    ///     backend has build output. A build that fails falls back to the syntax-only path.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    /// <param name="mode">The forced mode, or null for automatic.</param>
    /// <returns>The read semantics, or null when the syntax-only path runs.</returns>
    internal static BackendSemantics? TryCreate(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees, string? mode) =>
        TryCreateWithReason(config, trees, mode, noSemanticCompile: false).Semantics;

    /// <summary>
    ///     Builds the semantics of one read with an explicit mode and fast-path choice:
    ///     <c>no-semantic-compile</c> or a true <paramref name="noSemanticCompile" /> forces the
    ///     syntax-only path, syntax forces the syntax-only path, semantic forces a build, and
    ///     anything else builds only when the backend has build output and the Roslyn parity
    ///     analyzers are not already active through the model bridge.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    /// <param name="mode">The forced mode, or null for automatic.</param>
    /// <param name="noSemanticCompile">Whether to skip the in-process compilation and rely on the syntax path and the parity analyzers.</param>
    /// <returns>The read semantics, or null when the syntax-only path runs.</returns>
    internal static BackendSemantics? TryCreate(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees, string? mode, bool noSemanticCompile) =>
        TryCreateWithReason(config, trees, mode, noSemanticCompile).Semantics;

    /// <summary>
    ///     Builds the semantics of one read with the reason when semantic mode is unavailable:
    ///     a compilation when the backend has build output and framework references exist,
    ///     else null for the syntax-only path. The mode variable forces either path.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    /// <returns>The read semantics with the reason when semantic mode is unavailable.</returns>
    public static (BackendSemantics? Semantics, string? UnavailableReason) TryCreateWithReason(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees) =>
        TryCreateWithReason(config, trees, CliHost.Variable(ModeVariable));

    /// <summary>
    ///     Builds the semantics of one read with an explicit mode and the reason when semantic
    ///     mode is unavailable: syntax forces the syntax-only path, semantic forces a build, and
    ///     anything else builds only when the backend has build output. A build without framework
    ///     references falls back to the syntax-only path with the reason, rather than running
    ///     semantic with no base library; any other failed build falls back silently.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    /// <param name="mode">The forced mode, or null for automatic.</param>
    /// <returns>The read semantics with the reason when semantic mode is unavailable.</returns>
    internal static (BackendSemantics? Semantics, string? UnavailableReason) TryCreateWithReason(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees, string? mode) =>
        TryCreateWithReason(config, trees, mode, noSemanticCompile: false);

    /// <summary>
    ///     Builds the semantics of one read with an explicit mode, the fast-path choice, and the
    ///     reason when semantic mode is unavailable. The fast path wins over every mode: a true
    ///     <paramref name="noSemanticCompile" />, the <c>no-semantic-compile</c> mode, or the
    ///     no-semantic-compile variable set to 1 or true runs the syntax-only path without
    ///     building a compilation. In automatic mode an actively wired model bridge delegates
    ///     the semantic read to the Roslyn parity analyzers, so the syntax-only path runs; a
    ///     forced semantic mode still builds. Package references resolve from every project
    ///     assets file in the solution, matching the target framework each file names. When
    ///     the assets files name packages but no binary resolves, semantic mode is unavailable
    ///     with the unresolved packages named as the reason; a partial resolution builds and
    ///     carries the unresolved packages on the semantics.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="trees">The parsed syntax trees by file path.</param>
    /// <param name="mode">The forced mode, or null for automatic.</param>
    /// <param name="noSemanticCompile">Whether to skip the in-process compilation.</param>
    /// <returns>The read semantics with the reason when semantic mode is unavailable.</returns>
    internal static (BackendSemantics? Semantics, string? UnavailableReason) TryCreateWithReason(ConsumerConfig config, IReadOnlyDictionary<string, SyntaxTree> trees, string? mode, bool noSemanticCompile)
    {
        if (noSemanticCompile || mode is SyntaxMode or NoSemanticCompileMode || NoSemanticCompileRequested())
        {
            return (null, null);
        }

        if (mode != SemanticMode && FuseDelegated(config))
        {
            return (null, null);
        }

        var stopwatch = Stopwatch.StartNew();
        var assetsFiles = DiscoveredAssetsFiles(config);
        var evidence = MergeEvidence(ProjectAssets.Evidence(config), assetsFiles);

        if (mode != SemanticMode && evidence.Count == 0)
        {
            return (null, null);
        }

        try
        {
            var (frameworkReferences, unavailableReason) = FrameworkReferences(config);

            if (frameworkReferences.Count == 0)
            {
                return (null, unavailableReason ?? "no framework references were found");
            }

            var resolution = ResolvePackages(assetsFiles, WantedFrameworks(config, assetsFiles));
            var (packageReferences, loadUnresolved) = ReferencesOf(resolution.Existing);
            var unresolved = resolution.MissingLibraries
                .Concat(loadUnresolved)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (resolution.NamedCount > 0 && packageReferences.Count == 0)
            {
                return (null, $"no package references resolved from {assetsFiles.Count} assets files; unresolved packages: {string.Join(", ", unresolved)}");
            }

            var references = new List<MetadataReference>(frameworkReferences.Count + packageReferences.Count);
            references.AddRange(frameworkReferences);
            references.AddRange(packageReferences);
            var compilation = CSharpCompilation.Create(
                "LiteSpecBackendRead",
                trees.Values,
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, concurrentBuild: true));
            stopwatch.Stop();

            return (new BackendSemantics(compilation, evidence, frameworkReferences.Count, packageReferences.Count, assetsFiles.Count, stopwatch.Elapsed, unresolved), null);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or BadImageFormatException)
        {
            // A failed semantic build degrades the read to syntax: report the concrete
            // failure as the unavailable reason instead of swallowing it silently, so
            // the check can name why semantic facts are missing.
            return (null, $"semantic compilation failed ({exception.GetType().Name}): {exception.Message}");
        }
    }

    /// <summary>Whether the fast path was selected through the no-semantic-compile variable: 1 or true, case ignored.</summary>
    /// <returns>True when the variable selects the fast path; otherwise false.</returns>
    static bool NoSemanticCompileRequested()
    {
        var value = CliHost.Variable(NoSemanticCompileVariable);

        return value is "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Whether the fast path applies to one read: the explicit flag, the no-semantic-compile
    ///     mode or variable, or (outside a forced semantic mode) an actively wired model bridge
    ///     delegating to the parity analyzers. The model build asks this before reading so the
    ///     mode line can name the delegated run instead of the syntax fallback.
    /// </summary>
    /// <param name="config">The consumer configuration holding the root the bridge file sits under.</param>
    /// <param name="mode">The forced mode, or null for automatic.</param>
    /// <param name="noSemanticCompile">Whether the caller selected the fast path.</param>
    /// <returns>True when no in-process compilation will be built; otherwise false.</returns>
    internal static bool FastPathApplies(ConsumerConfig config, string? mode, bool noSemanticCompile) =>
        noSemanticCompile
        || mode == NoSemanticCompileMode
        || NoSemanticCompileRequested()
        || (mode is not SemanticMode and not SyntaxMode && FuseDelegated(config));

    /// <summary>The reader mode one read ran in: semantic when a compilation was built, no-semantic-compile on the fast path, else syntax.</summary>
    /// <param name="semantics">The read semantics, or null when no compilation was built.</param>
    /// <param name="fastPath">Whether the fast path was selected for the read.</param>
    /// <returns>The reader mode name.</returns>
    public static string ResolveMode(BackendSemantics? semantics, bool fastPath) =>
        semantics is not null ? SemanticMode : fastPath ? NoSemanticCompileMode : SyntaxMode;

    /// <summary>
    ///     Whether the Roslyn parity analyzers are active, so the semantic read delegates to
    ///     them and no in-process compilation is built in automatic mode. Active means the
    ///     model bridge file exists and build wiring both references the LiteSpec analyzers
    ///     and supplies the bridge as an additional file; a bridge file alone proves neither,
    ///     so the in-process compilation still runs.
    /// </summary>
    /// <param name="config">The consumer configuration holding the root the bridge file sits under.</param>
    /// <returns>True when the bridge exists and the analyzer wiring names it; otherwise false.</returns>
    internal static bool FuseDelegated(ConsumerConfig config) =>
        File.Exists(Path.Combine(config.Root, SyncNaming.ModelBridgeRelativePath.Replace('/', Path.DirectorySeparatorChar)))
        && ParityAnalyzersActive(config);

    /// <summary>Whether build wiring references the LiteSpec analyzers and supplies the model bridge as an additional file.</summary>
    /// <param name="config">The consumer configuration naming the backend roots the wiring sits under.</param>
    /// <returns>True when both signals appear in the wiring files; otherwise false.</returns>
    static bool ParityAnalyzersActive(ConsumerConfig config)
    {
        var analyzerReferenced = false;
        var bridgeSupplied = false;

        foreach (var wiringFile in WiringFiles(config))
        {
            XDocument document;

            try
            {
                document = XDocument.Load(wiringFile);
            }
            catch (Exception exception) when (exception is System.Xml.XmlException or IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var element in document.Descendants())
            {
                var include = element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "Include")?.Value;

                if (include is null)
                {
                    continue;
                }

                if ((element.Name.LocalName is "PackageReference" or "ProjectReference")
                    && string.Equals(include.Trim(), "LiteSpec.Analyzers", StringComparison.OrdinalIgnoreCase))
                {
                    analyzerReferenced = true;
                }

                if (element.Name.LocalName == "AdditionalFiles"
                    && include.Replace('\\', '/').EndsWith("litespec-model.json", StringComparison.OrdinalIgnoreCase))
                {
                    bridgeSupplied = true;
                }
            }

            if (analyzerReferenced && bridgeSupplied)
            {
                return true;
            }
        }

        return analyzerReferenced && bridgeSupplied;
    }

    /// <summary>Every build wiring file that can reference the analyzers: the <c>Directory.Build.props</c> chain above each backend root up to the consumer root, plus each backend root's own project files.</summary>
    /// <param name="config">The consumer configuration naming the backend roots.</param>
    /// <returns>The wiring files that exist, in search order.</returns>
    static List<string> WiringFiles(ConsumerConfig config)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(string path)
        {
            if (File.Exists(path) && seen.Add(Path.GetFullPath(path)))
            {
                found.Add(path);
            }
        }

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            var folder = Path.GetFullPath(root);
            var rootFullPath = Path.GetFullPath(config.Root);

            while (true)
            {
                Add(Path.Combine(folder, "Directory.Build.props"));

                if (string.Equals(folder, rootFullPath, StringComparison.OrdinalIgnoreCase)
                    || Path.GetDirectoryName(folder) is not { Length: > 0 } parent
                    || string.Equals(parent, folder, StringComparison.Ordinal))
                {
                    break;
                }

                folder = parent;
            }

            try
            {
                foreach (var project in Directory.GetFiles(root, "*.csproj"))
                {
                    Add(project);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        return found;
    }

    /// <summary>
    ///     Every project assets file in the solution: the backend roots first in root order, then
    ///     every assets file under the consumer root that belongs to a discovered project, in
    ///     path order. Both restore layouts count: <c>obj/project.assets.json</c> beside its
    ///     project file, and the central artifacts layout <c>artifacts/obj/&lt;Project&gt;/project.assets.json</c>
    ///     whose folder names a discovered project. An assets file no discovered project owns
    ///     (a stray fixture tree) is not read. Each folder is visited once by its resolved path,
    ///     so a linked ancestor folder cannot repeat the walk.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The assets files that exist, in read order.</returns>
    internal static IReadOnlyList<string> DiscoveredAssetsFiles(ConsumerConfig config)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            AddAssetsFile(Path.Combine(root, "obj", "project.assets.json"), found, seen);
        }

        if (!Directory.Exists(config.Root))
        {
            return found;
        }

        var scanned = new List<string>();
        var projectFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var projectNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(config.Root);

        while (pending.TryPop(out var folder))
        {
            if (!visited.Add(CanonicalFolder(folder)))
            {
                continue;
            }

            try
            {
                foreach (var child in Directory.GetDirectories(folder))
                {
                    if (Path.GetFileName(child) is not (".git" or "node_modules" or "bin" or ".cache"))
                    {
                        pending.Push(child);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }

            try
            {
                foreach (var file in Directory.GetFiles(folder))
                {
                    var name = Path.GetFileName(file);

                    if (name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                    {
                        projectFolders.Add(CanonicalFolder(folder));
                        projectNames.Add(Path.GetFileNameWithoutExtension(name));
                    }
                    else if (string.Equals(name, "project.assets.json", StringComparison.Ordinal))
                    {
                        scanned.Add(file);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }

        scanned.Sort(StringComparer.Ordinal);

        foreach (var file in scanned)
        {
            if (OwnedByDiscoveredProject(file, projectFolders, projectNames))
            {
                AddAssetsFile(file, found, seen);
            }
        }

        return found;
    }

    /// <summary>One folder path with symbolic links resolved, so a linked folder and its target visit once.</summary>
    /// <param name="folder">The folder path.</param>
    /// <returns>The resolved full path.</returns>
    static string CanonicalFolder(string folder)
    {
        string fullPath;

        try
        {
            fullPath = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            if (fullPath.Length == 0)
            {
                fullPath = Path.GetFullPath(folder);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return folder;
        }

        try
        {
            return new DirectoryInfo(fullPath).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? fullPath;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return fullPath;
        }
    }

    /// <summary>Whether one assets file belongs to a discovered project: the classic layout beside its project folder, or the central artifacts layout naming its project.</summary>
    /// <param name="assetsFile">The assets file path.</param>
    /// <param name="projectFolders">The resolved folders holding a discovered project file.</param>
    /// <param name="projectNames">The discovered project names without extension.</param>
    /// <returns>True when a discovered project owns the file; otherwise false.</returns>
    static bool OwnedByDiscoveredProject(string assetsFile, HashSet<string> projectFolders, HashSet<string> projectNames)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(assetsFile));

        if (folder is null)
        {
            return false;
        }

        var folderName = Path.GetFileName(folder);

        if (string.Equals(folderName, "obj", StringComparison.OrdinalIgnoreCase))
        {
            var projectFolder = Path.GetDirectoryName(folder);

            return projectFolder is not null && projectFolders.Contains(CanonicalFolder(projectFolder));
        }

        var intermediate = Path.GetDirectoryName(folder);

        if (intermediate is null
            || !string.Equals(Path.GetFileName(intermediate), "obj", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var artifacts = Path.GetDirectoryName(intermediate);

        return artifacts is not null
            && string.Equals(Path.GetFileName(artifacts), "artifacts", StringComparison.OrdinalIgnoreCase)
            && projectNames.Contains(folderName);
    }

    /// <summary>Adds one assets file when it exists and no earlier file names the same path.</summary>
    /// <param name="path">The assets file path.</param>
    /// <param name="found">The assets files found so far.</param>
    /// <param name="seen">The full paths already taken.</param>
    static void AddAssetsFile(string path, List<string> found, HashSet<string> seen)
    {
        try
        {
            if (File.Exists(path) && seen.Add(Path.GetFullPath(path)))
            {
                found.Add(path);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
        }
    }

    /// <summary>The build output evidence with every discovered assets file appended in read order.</summary>
    /// <param name="evidence">The evidence the backend roots hold.</param>
    /// <param name="assetsFiles">The discovered assets files.</param>
    /// <returns>The merged evidence, each path once.</returns>
    static List<string> MergeEvidence(IReadOnlyList<string> evidence, IReadOnlyList<string> assetsFiles)
    {
        var found = new List<string>(evidence);
        var seen = new HashSet<string>(found.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);

        foreach (var file in assetsFiles)
        {
            if (seen.Add(Path.GetFullPath(file)))
            {
                found.Add(file);
            }
        }

        return found;
    }

    /// <summary>
    ///     Every package binary the solution assets files name that exists on disk, one per
    ///     distinct path. Two projects may carry different versions of one assembly file name;
    ///     both paths stay, so scan order never silently drops the later version.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The package binaries that exist on disk, in assets file order.</returns>
    internal static IReadOnlyList<string> PackageBinaries(ConsumerConfig config)
    {
        var assetsFiles = DiscoveredAssetsFiles(config);

        return ResolvePackages(assetsFiles, WantedFrameworks(config, assetsFiles)).Existing
            .Select(binary => binary.Path)
            .ToList();
    }

    /// <summary>
    ///     How the given assets files resolve: the binaries that exist on disk, the named
    ///     packages no binary resolved, and how many packages the files name in all.
    /// </summary>
    /// <param name="Existing">The resolved binaries in assets file order, one per distinct path.</param>
    /// <param name="MissingLibraries">The named packages with no existing binary, in read order.</param>
    /// <param name="NamedCount">How many package binaries the files name in all.</param>
    sealed record PackageResolution(IReadOnlyList<PackageBinary> Existing, IReadOnlyList<string> MissingLibraries, int NamedCount);

    /// <summary>One package binary one assets file names: its library key, such as Fake.Package/1.0.0, and its resolved path.</summary>
    /// <param name="Library">The library key the assets file names.</param>
    /// <param name="Path">The resolved binary path under a package folder.</param>
    sealed record PackageBinary(string Library, string Path);

    /// <summary>Every package binary the given assets files name for the wanted frameworks, split into the ones that exist on disk and the libraries none exists for.</summary>
    /// <param name="assetsFiles">The assets files to read.</param>
    /// <param name="wantedFrameworks">The target frameworks package resolution prefers, such as net8.0.</param>
    /// <returns>The resolution: existing binaries, missing libraries, and the named count.</returns>
    static PackageResolution ResolvePackages(IReadOnlyList<string> assetsFiles, IReadOnlyList<string> wantedFrameworks)
    {
        var existing = new List<PackageBinary>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        var missingSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var named = 0;

        foreach (var assetsFile in assetsFiles)
        {
            foreach (var binary in PackageBinariesCached(assetsFile, wantedFrameworks))
            {
                named++;

                if (File.Exists(binary.Path))
                {
                    if (seenPaths.Add(binary.Path))
                    {
                        existing.Add(binary);
                    }
                }
                else if (missingSeen.Add(binary.Library))
                {
                    missing.Add(binary.Library);
                }
            }
        }

        return new PackageResolution(existing, missing, named);
    }

    /// <summary>The metadata references of the resolved binaries; a binary that will not load joins the unresolved libraries instead of vanishing.</summary>
    /// <param name="existing">The resolved binaries that exist on disk.</param>
    /// <returns>The references that loaded, with every unresolved library in read order.</returns>
    static (List<MetadataReference> References, List<string> Unresolved) ReferencesOf(IReadOnlyList<PackageBinary> existing)
    {
        var found = new List<MetadataReference>(existing.Count);
        var unresolved = new List<string>();

        foreach (var binary in existing)
        {
            try
            {
                found.Add(ProjectAssets.ReferenceFor(binary.Path));
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or BadImageFormatException)
            {
                if (!unresolved.Contains(binary.Library, StringComparer.OrdinalIgnoreCase))
                {
                    unresolved.Add(binary.Library);
                }
            }
        }

        return (found, unresolved);
    }

    /// <summary>Every target framework the discovered assets files name, distinct in read order: each target before its slash, else each project framework.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="assetsFiles">The discovered assets files.</param>
    /// <returns>The target frameworks the files name.</returns>
    static List<string> WantedFrameworks(ConsumerConfig config, IReadOnlyList<string> assetsFiles)
    {
        var found = new List<string>(ProjectAssets.TargetFrameworks(config));
        var seen = new HashSet<string>(found, StringComparer.OrdinalIgnoreCase);

        foreach (var assetsFile in assetsFiles)
        {
            foreach (var framework in TargetFrameworksCached(assetsFile))
            {
                if (seen.Add(framework))
                {
                    found.Add(framework);
                }
            }
        }

        return found;
    }

    /// <summary>The target frameworks one assets file names, read once per version of the file.</summary>
    /// <param name="assetsFile">The project assets file.</param>
    /// <returns>The target frameworks the file names.</returns>
    static string[] TargetFrameworksCached(string assetsFile) =>
        StampOf(assetsFile, out var stamp)
            ? FrameworksCache.GetOrAdd(stamp, static key => TargetFrameworksOf(key.Path).ToArray())
            : TargetFrameworksOf(assetsFile).ToArray();

    /// <summary>Every target framework one assets file names: each target before its slash, else each project framework.</summary>
    /// <param name="assetsFile">The project assets file.</param>
    /// <returns>The target frameworks the file names.</returns>
    static List<string> TargetFrameworksOf(string assetsFile)
    {
        var found = new List<string>();
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(File.ReadAllText(assetsFile));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return found;
        }

        using (document)
        {
            if (document.RootElement.TryGetProperty("targets", out var targets)
                && targets.ValueKind == JsonValueKind.Object)
            {
                foreach (var target in targets.EnumerateObject())
                {
                    var framework = FrameworkOf(target.Name);

                    if (framework.Length > 0 && !found.Contains(framework, StringComparer.OrdinalIgnoreCase))
                    {
                        found.Add(framework);
                    }
                }
            }

            if (found.Count == 0
                && document.RootElement.TryGetProperty("project", out var project)
                && project.ValueKind == JsonValueKind.Object
                && project.TryGetProperty("frameworks", out var frameworks)
                && frameworks.ValueKind == JsonValueKind.Object)
            {
                foreach (var framework in frameworks.EnumerateObject())
                {
                    if (framework.Name.Length > 0 && !found.Contains(framework.Name, StringComparer.OrdinalIgnoreCase))
                    {
                        found.Add(framework.Name);
                    }
                }
            }
        }

        return found;
    }

    /// <summary>The package binaries one assets file names for the wanted frameworks, read once per version of the file.</summary>
    /// <param name="assetsFile">The project assets file.</param>
    /// <param name="wantedFrameworks">The target frameworks package resolution prefers, such as net8.0.</param>
    /// <returns>The package binaries the file names.</returns>
    static PackageBinary[] PackageBinariesCached(string assetsFile, IReadOnlyList<string> wantedFrameworks) =>
        StampOf(assetsFile, out var stamp)
            ? PackageBinariesCache.GetOrAdd(
                (stamp.Path, stamp.Length, stamp.LastWriteTimeUtc, string.Join("\n", wantedFrameworks)),
                static key => PackageBinariesOf(key.Path, key.Frameworks.Split('\n', StringSplitOptions.RemoveEmptyEntries)).ToArray())
            : PackageBinariesOf(assetsFile, wantedFrameworks).ToArray();

    /// <summary>
    ///     Every package binary one assets file names: the best matching target first, resolved
    ///     through the package folders the file names and then the fallback cache folders. A later
    ///     target is read only when the best target resolves no binary that exists on disk.
    /// </summary>
    /// <param name="assetsFile">The project assets file.</param>
    /// <param name="wantedFrameworks">The target frameworks package resolution prefers, such as net8.0.</param>
    /// <returns>The package binaries the file names, whether or not they exist on disk.</returns>
    static List<PackageBinary> PackageBinariesOf(string assetsFile, IReadOnlyList<string> wantedFrameworks)
    {
        var found = new List<PackageBinary>();
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(File.ReadAllText(assetsFile));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return found;
        }

        using (document)
        {
            if (!document.RootElement.TryGetProperty("targets", out var targets)
                || targets.ValueKind != JsonValueKind.Object)
            {
                return found;
            }

            var names = new List<string>();

            foreach (var target in targets.EnumerateObject())
            {
                names.Add(target.Name);
            }

            var folders = PackageFoldersOf(document.RootElement);
            var libraryPaths = LibraryPathsOf(document.RootElement);

            foreach (var fallback in FallbackPackageFolders())
            {
                AddFolder(folders, fallback);
            }

            List<PackageBinary>? first = null;

            foreach (var targetName in RankTargets(names, wantedFrameworks))
            {
                JsonElement target = default;

                foreach (var candidate in targets.EnumerateObject())
                {
                    if (candidate.Name == targetName)
                    {
                        target = candidate.Value;
                        break;
                    }
                }

                var binaries = BinariesOfTarget(target, targetName, folders, libraryPaths);
                first ??= binaries;

                if (binaries.Any(binary => File.Exists(binary.Path)))
                {
                    return binaries;
                }
            }

            return first ?? found;
        }
    }

    /// <summary>Every package binary one assets target names, each resolved through the first package folder that holds it on disk.</summary>
    /// <param name="target">The target entry of the assets file.</param>
    /// <param name="targetName">The target name, such as net8.0 or net8.0/win-x64.</param>
    /// <param name="folders">The package cache folders to resolve through.</param>
    /// <param name="libraryPaths">The package paths the assets libraries section names, by library key.</param>
    /// <returns>The package binaries the target names, whether or not they exist on disk.</returns>
    static List<PackageBinary> BinariesOfTarget(JsonElement target, string targetName, IReadOnlyList<string> folders, IReadOnlyDictionary<string, string> libraryPaths)
    {
        var found = new List<PackageBinary>();

        if (target.ValueKind != JsonValueKind.Object)
        {
            return found;
        }

        var framework = FrameworkOf(targetName);

        foreach (var library in target.EnumerateObject())
        {
            if (library.Value.ValueKind != JsonValueKind.Object
                || CompileAssetOf(library.Value, library.Name, framework, libraryPaths) is not { } asset)
            {
                continue;
            }

            string? chosen = null;
            string? first = null;

            foreach (var folder in folders)
            {
                var candidate = Path.Combine(folder, asset);
                first ??= candidate;

                if (File.Exists(candidate))
                {
                    chosen = candidate;
                    break;
                }
            }

            if ((chosen ?? first) is { } resolved)
            {
                found.Add(new PackageBinary(library.Name, resolved));
            }
        }

        return found;
    }

    /// <summary>
    ///     The package folders one assets root names, in every shape NuGet writes them: an object
    ///     keyed by folder path, an array of folder strings, or an array of objects with a path.
    /// </summary>
    /// <param name="root">The assets root element.</param>
    /// <returns>The package folders, normalized and distinct in read order.</returns>
    static List<string> PackageFoldersOf(JsonElement root)
    {
        var found = new List<string>();

        if (!root.TryGetProperty("packageFolders", out var folders))
        {
            return found;
        }

        if (folders.ValueKind == JsonValueKind.Array)
        {
            foreach (var folder in folders.EnumerateArray())
            {
                if (folder.ValueKind == JsonValueKind.String
                    && folder.GetString() is { Length: > 0 } path)
                {
                    AddFolder(found, path);
                }
                else if (folder.ValueKind == JsonValueKind.Object
                    && folder.TryGetProperty("path", out var named)
                    && named.ValueKind == JsonValueKind.String
                    && named.GetString() is { Length: > 0 } namedPath)
                {
                    AddFolder(found, namedPath);
                }
            }
        }
        else if (folders.ValueKind == JsonValueKind.Object)
        {
            foreach (var folder in folders.EnumerateObject())
            {
                if (folder.Name.Length > 0)
                {
                    AddFolder(found, folder.Name);
                }
            }
        }

        return found;
    }

    /// <summary>The fallback cache folders when an assets file names none that hold the package: the NUGET_PACKAGES folder, then the user profile cache.</summary>
    /// <returns>The fallback folders that exist on disk.</returns>
    static List<string> FallbackPackageFolders()
    {
        var found = new List<string>();

        void Add(string? folder)
        {
            if (folder is { Length: > 0 }
                && Directory.Exists(folder)
                && !found.Contains(NormalizeSeparators(folder), StringComparer.OrdinalIgnoreCase))
            {
                found.Add(NormalizeSeparators(folder));
            }
        }

        Add(CliHost.Variable("NUGET_PACKAGES"));
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        if (profile.Length > 0)
        {
            Add(Path.Combine(profile, ".nuget", "packages"));
        }

        return found;
    }

    /// <summary>Adds one package folder when no earlier folder names the same path.</summary>
    /// <param name="found">The folders found so far.</param>
    /// <param name="folder">The folder to add.</param>
    static void AddFolder(List<string> found, string folder)
    {
        var normalized = NormalizeSeparators(folder);

        if (!found.Contains(normalized, StringComparer.OrdinalIgnoreCase))
        {
            found.Add(normalized);
        }
    }

    /// <summary>The package paths the assets libraries section names, by library key such as Newtonsoft.Json/13.0.3. A restored target entry carries no path of its own, so resolution reads the path from here.</summary>
    /// <param name="root">The assets root element.</param>
    /// <returns>The library paths, keyed by library key.</returns>
    static Dictionary<string, string> LibraryPathsOf(JsonElement root)
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!root.TryGetProperty("libraries", out var libraries) || libraries.ValueKind != JsonValueKind.Object)
        {
            return found;
        }

        foreach (var library in libraries.EnumerateObject())
        {
            if (library.Value.ValueKind == JsonValueKind.Object
                && library.Value.TryGetProperty("path", out var path)
                && path.ValueKind == JsonValueKind.String
                && path.GetString() is { Length: > 0 } named)
            {
                found[library.Name] = named;
            }
        }

        return found;
    }

    /// <summary>One binary of a package library: the preferred asset across both the compile and runtime tables, so a framework match in either table wins. The package folder path is the entry path when it names one, else the libraries section path for its key, else the lowercased key the cache folder uses.</summary>
    /// <param name="library">The package library entry of the assets target.</param>
    /// <param name="libraryKey">The library key, such as Newtonsoft.Json/13.0.3.</param>
    /// <param name="framework">The target framework the asset should match, such as net8.0.</param>
    /// <param name="libraryPaths">The package paths the assets libraries section names, by library key.</param>
    /// <returns>The binary path under its package folder, or null when the entry names none.</returns>
    static string? CompileAssetOf(JsonElement library, string libraryKey, string framework, IReadOnlyDictionary<string, string> libraryPaths)
    {
        if (!library.TryGetProperty("type", out var kind)
            || kind.ValueKind != JsonValueKind.String
            || kind.GetString() != "package")
        {
            return null;
        }

        string? package = null;

        if (library.TryGetProperty("path", out var packagePath)
            && packagePath.ValueKind == JsonValueKind.String
            && packagePath.GetString() is { Length: > 0 } named)
        {
            package = named;
        }
        else if (libraryPaths.TryGetValue(libraryKey, out var libraryPath))
        {
            package = libraryPath;
        }
        else if (libraryKey.Length > 0)
        {
            package = libraryKey.Replace('\\', '/').ToLowerInvariant();
        }

        if (package is null)
        {
            return null;
        }

        var names = new List<string>();

        foreach (var table in new[] { "compile", "runtime" })
        {
            if (!library.TryGetProperty(table, out var assets) || assets.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            foreach (var asset in assets.EnumerateObject())
            {
                names.Add(asset.Name);
            }
        }

        return PreferredAsset(names, framework) is { } preferred
            ? Path.Combine(NormalizeSeparators(package), NormalizeSeparators(preferred))
            : null;
    }

    /// <summary>The asset to compile against: a reference asset for the framework first, then a library asset for the framework, then any reference asset, then the first asset. A framework match outranks the reference folder, so a mismatched reference asset never beats a matching library asset.</summary>
    /// <param name="assets">The compile or runtime asset paths of one package.</param>
    /// <param name="framework">The target framework the asset should match, such as net8.0.</param>
    /// <returns>The preferred asset path, or null when the package names none.</returns>
    internal static string? PreferredAsset(IReadOnlyList<string> assets, string framework)
    {
        string? firstRefMatching = null;
        string? firstRef = null;
        string? firstMatching = null;
        string? first = null;
        var segment = "/" + framework.Replace('\\', '/') + "/";

        foreach (var asset in assets)
        {
            var comparison = asset.Replace('\\', '/');

            if (comparison.EndsWith("/_._", StringComparison.Ordinal))
            {
                continue;
            }

            first ??= NormalizeSeparators(asset);
            var isRef = comparison.StartsWith("ref/", StringComparison.OrdinalIgnoreCase);
            var matches = framework.Length > 0 && comparison.Contains(segment, StringComparison.OrdinalIgnoreCase);

            if (isRef && matches)
            {
                firstRefMatching ??= NormalizeSeparators(asset);
            }
            else if (isRef)
            {
                firstRef ??= NormalizeSeparators(asset);
            }
            else if (matches)
            {
                firstMatching ??= NormalizeSeparators(asset);
            }
        }

        return firstRefMatching ?? firstMatching ?? firstRef ?? first;
    }

    /// <summary>The best target to resolve packages from: a wanted plain target first, then a wanted runtime-specific target, then any plain target, then any target.</summary>
    /// <param name="targets">The target names an assets file holds, such as net8.0 and net8.0/win-x64.</param>
    /// <param name="wantedFrameworks">The target frameworks package resolution prefers, such as net8.0.</param>
    /// <returns>The best target name, or null when the assets file holds no target.</returns>
    internal static string? ChooseTarget(IReadOnlyList<string> targets, IReadOnlyList<string> wantedFrameworks) =>
        RankTargets(targets, wantedFrameworks).FirstOrDefault();

    /// <summary>The targets in resolution order: wanted plain first, then wanted runtime-specific, then plain, then runtime-specific, each group in read order.</summary>
    /// <param name="targets">The target names an assets file holds.</param>
    /// <param name="wantedFrameworks">The target frameworks package resolution prefers.</param>
    /// <returns>The target names in resolution order.</returns>
    static List<string> RankTargets(IReadOnlyList<string> targets, IReadOnlyList<string> wantedFrameworks) =>
        targets.Select((name, index) => (Name: name, Index: index))
            .OrderBy(entry => TargetTier(entry.Name, wantedFrameworks))
            .ThenBy(entry => entry.Index)
            .Select(entry => entry.Name)
            .ToList();

    /// <summary>The resolution tier of one target: 0 wanted plain, 1 wanted runtime-specific, 2 plain, 3 runtime-specific.</summary>
    /// <param name="target">The target name, such as net8.0 or net8.0/win-x64.</param>
    /// <param name="wantedFrameworks">The target frameworks package resolution prefers.</param>
    /// <returns>The tier rank, lower resolved first.</returns>
    static int TargetTier(string target, IReadOnlyList<string> wantedFrameworks)
    {
        var wanted = wantedFrameworks.Contains(FrameworkOf(target), StringComparer.OrdinalIgnoreCase);
        var plain = !target.Contains('/');

        return (wanted, plain) switch
        {
            (true, true) => 0,
            (true, false) => 1,
            (false, true) => 2,
            _ => 3,
        };
    }

    /// <summary>The target framework one target names: the part before its slash, else the whole name.</summary>
    /// <param name="target">The target name, such as net8.0/win-x64.</param>
    /// <returns>The target framework, such as net8.0.</returns>
    static string FrameworkOf(string target)
    {
        var slash = target.IndexOf('/');
        return slash < 0 ? target : target[..slash];
    }

    /// <summary>One assets-file path with both separators read as folder separators, so a file written on Windows still resolves on Unix.</summary>
    /// <param name="path">The path as the assets file names it.</param>
    /// <returns>The path with every separator replaced by the platform separator.</returns>
    static string NormalizeSeparators(string path) =>
        path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

    /// <summary>The stamp of one file: its full path, length and last write time, or false when the file cannot be stated.</summary>
    /// <param name="path">The file.</param>
    /// <param name="stamp">The file's stamp, when it was stated.</param>
    /// <returns>True when the file was stated.</returns>
    static bool StampOf(string path, out (string Path, long Length, DateTime LastWriteTimeUtc) stamp)
    {
        stamp = default;

        try
        {
            var info = new FileInfo(Path.GetFullPath(path));

            if (!info.Exists)
            {
                return false;
            }

            stamp = (info.FullName, info.Length, info.LastWriteTimeUtc);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>The framework assemblies the read builds from: the running runtime, else the targeting pack matching the consumer.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The framework references with the reason when none was found.</returns>
    static (IReadOnlyList<MetadataReference> References, string? UnavailableReason) FrameworkReferences(ConsumerConfig config)
    {
        if (framework is not null)
        {
            if (framework.Count > 0)
            {
                return (framework, null);
            }
        }
        else
        {
            lock (FrameworkGate)
            {
                framework ??= LoadTrustedPlatform();
            }

            if (framework.Count > 0)
            {
                return (framework, null);
            }
        }

        return TargetingPack.Load(config);
    }

    /// <summary>
    ///     Loads the two framework assemblies symbol resolution needs that exist on disk, skipping
    ///     the rest: the core library defines the predefined types, and the runtime forwards them.
    ///     Every other framework member a check reads falls back to its syntax guess, which names
    ///     no source file either way. A native process has no trusted list, so this loads nothing
    ///     there and the targeting pack resolves instead.
    /// </summary>
    /// <returns>The core library and runtime references that exist on disk.</returns>
    static List<MetadataReference> LoadTrustedPlatform()
    {
        var found = new List<MetadataReference>();

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is not string list)
        {
            return found;
        }

        // The trusted list joins with the platform separator: a semicolon on Windows, a
        // colon anywhere else. Splitting on a semicolon finds no framework on Unix.
        // The list names the core library twice, so each file loads once.
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var path in list.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = Path.GetFileName(path);

            if (name is not ("System.Private.CoreLib.dll" or "System.Runtime.dll")
                || !File.Exists(path)
                || !seen.Add(name))
            {
                continue;
            }

            try
            {
                found.Add(ProjectAssets.ReferenceFor(path));
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or BadImageFormatException)
            {
                continue;
            }
        }

        return found;
    }

    /// <summary>
    ///     A semantic model fetched on first use: the compilation model of one tree, built
    ///     only when a read first needs binding for that tree. One instance serves one file
    ///     read on one thread, so a file with no candidate needing binding never builds one.
    /// </summary>
    internal sealed class LazySemanticModel
    {
        /// <summary>The read semantics, or null when the syntax-only path runs.</summary>
        readonly BackendSemantics? semantics;

        /// <summary>The parsed syntax tree the model belongs to.</summary>
        readonly SyntaxTree tree;

        /// <summary>The fetched semantic model, or null when the fetch found none.</summary>
        SemanticModel? model;

        /// <summary>Whether the model was fetched yet.</summary>
        bool fetched;

        /// <summary>Initializes a new instance of the <see cref="LazySemanticModel" /> class.</summary>
        /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
        /// <param name="tree">The parsed syntax tree.</param>
        public LazySemanticModel(BackendSemantics? semantics, SyntaxTree tree)
        {
            this.semantics = semantics;
            this.tree = tree;
        }

        /// <summary>Gets the semantic model of the tree, fetched on first use, or null when the tree is not part of the read.</summary>
        public SemanticModel? Model
        {
            get
            {
                if (!fetched)
                {
                    fetched = true;
                    model = semantics?.ModelFor(tree);
                }

                return model;
            }
        }
    }
}
