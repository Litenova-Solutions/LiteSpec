using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Discovers the declared C# namespace of Platform or Kernel types from the
///     consumer's codebase so generated files emit accurate <c>using</c> directives
///     regardless of how the Platform or Kernel project organizes its subfolders.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class PlatformTypeLocator
{
    /// <summary>Per-model lookup caches avoiding repeated syntax tree scans across renderers.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, LocatorCache> CacheByModel = new();

    /// <summary>Holds cached type namespace and member lookups for a single <see cref="ProjectModel" />.</summary>
    private sealed class LocatorCache
    {
        /// <summary>Gets or sets the source tree count at the time the cache was populated.</summary>
        public int SourceTreeCount { get; set; } = -1;

        /// <summary>Gets or sets the source-tree set the indexes were built from.</summary>
        public IReadOnlyDictionary<string, SyntaxTree>? SourceTreesSnapshot { get; set; }

        /// <summary>Gets or sets the normalized deleted-path set the indexes were built for, so an adoption pass reuses one filtered cache instead of falling back to per-query disk scans.</summary>
        public HashSet<string> DeletedPathsSnapshot { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets or sets the normalized paths of every source tree in the snapshot, so disk indexes skip files the model already parsed.</summary>
        public HashSet<string> SourceTreeKeys { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets or sets the type facts of the snapshot's shared Platform and Kernel source trees.</summary>
        public TypeScanIndex SharedTrees { get; set; } = new();

        /// <summary>Gets or sets the type facts of the snapshot's Kernel source trees.</summary>
        public TypeScanIndex KernelTrees { get; set; } = new();

        /// <summary>Gets or sets the type facts of every source tree in the snapshot.</summary>
        public TypeScanIndex AllTrees { get; set; } = new();

        /// <summary>Gets or sets the type facts of the snapshot's source trees outside the shared Platform and Kernel files.</summary>
        public TypeScanIndex OtherTrees { get; set; } = new();

        /// <summary>Gets or sets the existing shared Platform and Kernel directories of the snapshot.</summary>
        public List<string> SharedRoots { get; set; } = [];

        /// <summary>Gets or sets the existing Kernel directories of the snapshot.</summary>
        public List<string> KernelRoots { get; set; } = [];

        /// <summary>Gets the disk type indexes by normalized root directory, built once per root per snapshot.</summary>
        public ConcurrentDictionary<string, TypeScanIndex> DiskRoots { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets the cached shared/fallback namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> SharedNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached Platform/Kernel-only namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> PlatformOnlyNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached Kernel namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> KernelNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached all-roots namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> AnyNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached member inspections keyed by <c>TypeName\0MemberName</c>.</summary>
        public ConcurrentDictionary<string, (bool FoundType, string? MemberName, string? MemberType)> TypeMembers { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached read-context inspections keyed by fallback persistence namespace.</summary>
        public ConcurrentDictionary<string, (string ReadContextNamespace, bool UseQueryMethod, bool HasLoadFirstOrDefaultAsync, bool HasLoadListAsync, IReadOnlyList<string> LoadHelperUsings)> ReadDbContexts { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Holds the type-name, member, and read-context facts extracted by scanning a set of syntax trees or the files of one directory once.</summary>
    private sealed class TypeScanIndex
    {
        /// <summary>Gets the first declared namespace of each type name, in scan order.</summary>
        public Dictionary<string, string> Namespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the first member facts of each type name, keyed by type name then member name.</summary>
        public Dictionary<string, Dictionary<string, (string Name, string? Type)>> Members { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets every top-level type name the scanned trees or files declare.</summary>
        public HashSet<string> FoundTypes { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the read-context facts the scanned trees or files declare.</summary>
        public ReadDbContextFacts ReadDbContext { get; } = new();
    }

    /// <summary>Holds the read-context facts one scan declares: the first <c>IReadDbContext</c> namespace, its <c>Query</c> and <c>Set</c> methods, the custom load helpers, and the namespaces declaring them.</summary>
    private sealed class ReadDbContextFacts
    {
        /// <summary>Gets or sets the first declared <c>IReadDbContext</c> namespace, or null when no scanned tree declares the interface inside a namespace.</summary>
        public string? Namespace { get; set; }

        /// <summary>Gets or sets a value indicating whether any scanned <c>IReadDbContext</c> declares a <c>Query</c> method.</summary>
        public bool HasQuery { get; set; }

        /// <summary>Gets or sets a value indicating whether any scanned <c>IReadDbContext</c> declares a <c>Set</c> method.</summary>
        public bool HasSet { get; set; }

        /// <summary>Gets or sets a value indicating whether any scanned tree declares a <c>LoadFirstOrDefaultAsync</c> method.</summary>
        public bool HasLoadFirstOrDefaultAsync { get; set; }

        /// <summary>Gets or sets a value indicating whether any scanned tree declares a <c>LoadListAsync</c> method.</summary>
        public bool HasLoadListAsync { get; set; }

        /// <summary>Gets the namespaces declaring the custom load helpers, in ordinal order.</summary>
        public SortedSet<string> HelperUsings { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Returns the coherent per-model lookup cache when <see cref="ProjectModel.SourceTrees" /> is populated, or null for synthetic test models whose files live only on disk. The cache keys on the model snapshot and the active deleted-path set: a deleted-path pass builds one filtered cache per (model, deleted set) and reuses it for every lookup instead of rescanning per query.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The coherent <see cref="LocatorCache" /> for <paramref name="model" />, or null when unpopulated.</returns>
    private static LocatorCache? GetCache(ProjectModel model)
    {
        var count = model.SourceTrees.Count;

        if (count == 0)
        {
            return null;
        }

        var deletedPaths = DeletedPathsSnapshotOf();
        var cache = CacheByModel.GetOrCreateValue(model);

        if (cache.SourceTreesSnapshot is null
            || !ReferenceEquals(cache.SourceTreesSnapshot, model.SourceTrees)
            || cache.SourceTreeCount != count
            || !cache.DeletedPathsSnapshot.SetEquals(deletedPaths))
        {
            lock (cache)
            {
                if (cache.SourceTreesSnapshot is null
                    || !ReferenceEquals(cache.SourceTreesSnapshot, model.SourceTrees)
                    || cache.SourceTreeCount != count
                    || !cache.DeletedPathsSnapshot.SetEquals(deletedPaths))
                {
                    cache.SharedNamespaces.Clear();
                    cache.PlatformOnlyNamespaces.Clear();
                    cache.KernelNamespaces.Clear();
                    cache.AnyNamespaces.Clear();
                    cache.TypeMembers.Clear();
                    cache.ReadDbContexts.Clear();
                    cache.DiskRoots.Clear();
                    var sourceTreeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var sharedTrees = new TypeScanIndex();
                    var kernelTrees = new TypeScanIndex();
                    var allTrees = new TypeScanIndex();
                    var otherTrees = new TypeScanIndex();

                    foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                    {
                        var key = NormalizeKey(file);
                        sourceTreeKeys.Add(key);

                        if (deletedPaths.Contains(key))
                        {
                            continue;
                        }

                        var facts = ExtractTreeFacts(tree);
                        MergeIndexFacts(allTrees, facts);

                        if (IsSharedFile(model.Config, file))
                        {
                            MergeIndexFacts(sharedTrees, facts);
                        }
                        else
                        {
                            MergeIndexFacts(otherTrees, facts);
                        }

                        if (IsKernelFile(model.Config, file))
                        {
                            MergeIndexFacts(kernelTrees, facts);
                        }
                    }

                    cache.SourceTreeKeys = sourceTreeKeys;
                    cache.SharedTrees = sharedTrees;
                    cache.KernelTrees = kernelTrees;
                    cache.AllTrees = allTrees;
                    cache.OtherTrees = otherTrees;
                    cache.SharedRoots = SharedRootsOf(model.Config);
                    cache.KernelRoots = KernelRootsOf(model.Config);
                    cache.SourceTreesSnapshot = model.SourceTrees;
                    cache.SourceTreeCount = count;
                    cache.DeletedPathsSnapshot = deletedPaths;
                }
            }
        }

        return cache;
    }

    /// <summary>The normalized deleted-path set of the active sync build, or an empty set outside a deleted-path pass. Each cache build snapshots its own copy, so a later pass with a different set rebuilds instead of mutating a published snapshot.</summary>
    /// <returns>The normalized deleted paths of the active build options.</returns>
    private static HashSet<string> DeletedPathsSnapshotOf()
    {
        var deleted = SyncPlan.CurrentOptions.DeletedPaths;

        if (deleted is null || deleted.Count == 0)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        return new HashSet<string>(deleted.Select(NormalizeKey), StringComparer.OrdinalIgnoreCase);
    }
    /// <summary>
    ///     Resolves the declared C# namespace of <paramref name="typeName" /> by scanning
    ///     <see cref="ProjectModel.SourceTrees" /> and Platform or Kernel C# files under
    ///     the configured Platform and Kernel roots (or <c>apps/api/src/*.Platform</c>
    ///     and <c>apps/api/src/*.Kernel</c>), falling back to
    ///     <paramref name="fallbackNamespace" /> when no matching type declaration exists.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name (<c>class</c>, <c>interface</c>, <c>record</c>, or <c>struct</c>).</param>
    /// <param name="fallbackNamespace">The default namespace returned when the type is not found.</param>
    /// <returns>The declared namespace of the type, or <paramref name="fallbackNamespace" />.</returns>
    internal static string ResolveNamespace(ProjectModel model, string typeName, string fallbackNamespace)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackNamespace);

        if (string.IsNullOrWhiteSpace(typeName))
        {
            return fallbackNamespace;
        }

        var resolved = GetCache(model) is { } cache
            ? cache.SharedNamespaces.GetOrAdd(typeName, name => ResolveSharedNamespaceIndexed(cache, model, name))
            : ResolveSharedNamespaceCore(model, typeName);
        return resolved ?? fallbackNamespace;
    }

    /// <summary>Uncached resolution of a shared or loaded type namespace without applying a fallback.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>The declared namespace, or null when not found.</returns>
    private static string? ResolveSharedNamespaceCore(ProjectModel model, string typeName)
    {
        var sharedTreeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!IsSharedFile(model.Config, file))
            {
                continue;
            }

            sharedTreeFiles.Add(NormalizeKey(file));

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        foreach (var sharedRoot in SharedRootsOf(model.Config))
        {
            if (FindTypeNamespaceOnDisk(sharedRoot, typeName, model.SourceTrees, sharedTreeFiles) is { } found)
            {
                return found;
            }
        }

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (sharedTreeFiles.Contains(NormalizeKey(file)))
            {
                continue;
            }

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Resolves a shared or loaded type namespace from the per-model indexes: shared trees first, then the shared roots on disk, then the remaining trees.</summary>
    /// <param name="cache">The per-model cache holding the snapshot indexes.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>The declared namespace, or null when not found.</returns>
    private static string? ResolveSharedNamespaceIndexed(LocatorCache cache, ProjectModel model, string typeName)
    {
        if (cache.SharedTrees.Namespaces.TryGetValue(typeName, out var shared))
        {
            return shared;
        }

        foreach (var sharedRoot in cache.SharedRoots)
        {
            if (DiskIndexOf(cache, model, sharedRoot).Namespaces.TryGetValue(typeName, out var onDisk))
            {
                return onDisk;
            }
        }

        return cache.AllTrees.Namespaces.TryGetValue(typeName, out var any) ? any : null;
    }

    /// <summary>
    ///     Resolves the declared namespace of a type strictly within shared Platform or Kernel
    ///     projects (never falling back to module-internal trees), or null when no shared
    ///     Platform or Kernel project declares it.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name (<c>class</c>, <c>interface</c>, <c>record</c>, or <c>struct</c>).</param>
    /// <returns>The declared Platform/Kernel namespace, or null when not declared there.</returns>
    internal static string? ResolvePlatformTypeNamespace(ProjectModel model, string typeName)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        if (GetCache(model) is { } cache)
        {
            return cache.PlatformOnlyNamespaces.GetOrAdd(typeName, name =>
            {
                if (cache.SharedTrees.Namespaces.TryGetValue(name, out var shared))
                {
                    return shared;
                }

                foreach (var sharedRoot in cache.SharedRoots)
                {
                    if (DiskIndexOf(cache, model, sharedRoot).Namespaces.TryGetValue(name, out var onDisk))
                    {
                        return onDisk;
                    }
                }

                return null;
            });
        }

        var sharedTreeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!IsSharedFile(model.Config, file))
            {
                continue;
            }

            sharedTreeFiles.Add(NormalizeKey(file));

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        foreach (var sharedRoot in SharedRootsOf(model.Config))
        {
            if (FindTypeNamespaceOnDisk(sharedRoot, typeName, model.SourceTrees, sharedTreeFiles) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    ///     Inspects Platform, Kernel, and model source trees for <c>IReadDbContext</c>
    ///     and custom async query load helpers (<c>LoadFirstOrDefaultAsync</c> and
    ///     <c>LoadListAsync</c>) so EF Core query handlers match the consumer's read-context contract.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackPersistenceNamespace">The default persistence namespace when <c>IReadDbContext</c> is absent.</param>
    /// <returns>The resolved <c>IReadDbContext</c> namespace, whether <c>IReadDbContext</c> declares <c>Query</c> instead of <c>Set</c>, whether <c>LoadFirstOrDefaultAsync</c> and <c>LoadListAsync</c> exist, and the namespaces declaring those load helpers.</returns>
    internal static (
        string ReadContextNamespace,
        bool UseQueryMethod,
        bool HasLoadFirstOrDefaultAsync,
        bool HasLoadListAsync,
        IReadOnlyList<string> LoadHelperUsings) InspectReadDbContext(
        ProjectModel model,
        string fallbackPersistenceNamespace)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackPersistenceNamespace);

        return GetCache(model) is { } cache
            ? cache.ReadDbContexts.GetOrAdd(
                fallbackPersistenceNamespace,
                fallback => InspectReadDbContextIndexed(cache, model, fallback))
            : InspectReadDbContextCore(model, fallbackPersistenceNamespace);
    }

    /// <summary>Uncached inspection of <c>IReadDbContext</c> and custom async load helpers.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackPersistenceNamespace">The fallback persistence namespace.</param>
    /// <returns>The resolved read-context contract tuple.</returns>
    private static (
        string ReadContextNamespace,
        bool UseQueryMethod,
        bool HasLoadFirstOrDefaultAsync,
        bool HasLoadListAsync,
        IReadOnlyList<string> LoadHelperUsings) InspectReadDbContextCore(
        ProjectModel model,
        string fallbackPersistenceNamespace)
    {
        string? readContextNamespace = null;
        var hasQuery = false;
        var hasSet = false;
        var hasLoadFirstOrDefault = false;
        var hasLoadList = false;
        var helperUsings = new SortedSet<string>(StringComparer.Ordinal);

        void InspectTree(SyntaxTree tree)
        {
            var root = tree.GetRoot();

            foreach (var iface in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (iface.Parent is TypeDeclarationSyntax
                    || !string.Equals(iface.Identifier.ValueText, "IReadDbContext", StringComparison.Ordinal))
                {
                    continue;
                }

                readContextNamespace ??= NamespaceOf(iface);

                foreach (var method in iface.Members.OfType<MethodDeclarationSyntax>())
                {
                    switch (method.Identifier.ValueText)
                    {
                        case "Query":
                            hasQuery = true;
                            break;
                        case "Set":
                            hasSet = true;
                            break;
                    }
                }
            }

            foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                var name = method.Identifier.ValueText;

                if (name is not ("LoadFirstOrDefaultAsync" or "LoadListAsync"))
                {
                    continue;
                }

                if (name == "LoadFirstOrDefaultAsync")
                {
                    hasLoadFirstOrDefault = true;
                }
                else
                {
                    hasLoadList = true;
                }

                if (NamespaceOf(method) is { Length: > 0 } ns)
                {
                    helperUsings.Add(ns);
                }
            }
        }

        var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!IsSharedFile(model.Config, file))
            {
                continue;
            }

            checkedFiles.Add(NormalizeKey(file));
            InspectTree(tree);
        }

        foreach (var sharedRoot in SharedRootsOf(model.Config))
        {
            IEnumerable<string> files;

            try
            {
                files = Directory.EnumerateFiles(sharedRoot, "*.cs", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
            {
                if (IsBuildOutputPath(sharedRoot, file))
                {
                    continue;
                }

                var normalized = NormalizeKey(file);

                if (!checkedFiles.Add(normalized) || model.SourceTrees.ContainsKey(file))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (!text.Contains("IReadDbContext", StringComparison.Ordinal)
                    && !text.Contains("LoadFirstOrDefaultAsync", StringComparison.Ordinal)
                    && !text.Contains("LoadListAsync", StringComparison.Ordinal))
                {
                    continue;
                }

                InspectTree(CSharpSyntaxTree.ParseText(text));
            }
        }

        if (readContextNamespace is null)
        {
            foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (checkedFiles.Contains(NormalizeKey(file)))
                {
                    continue;
                }

                InspectTree(tree);
            }
        }

        return (
            readContextNamespace ?? fallbackPersistenceNamespace,
            hasQuery && !hasSet,
            hasLoadFirstOrDefault,
            hasLoadList,
            helperUsings.ToList());
    }

    /// <summary>Inspects <c>IReadDbContext</c> and custom async load helpers from the per-model indexes.</summary>
    /// <param name="cache">The per-model cache holding the snapshot indexes.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackPersistenceNamespace">The fallback persistence namespace.</param>
    /// <returns>The resolved read-context contract tuple.</returns>
    private static (
        string ReadContextNamespace,
        bool UseQueryMethod,
        bool HasLoadFirstOrDefaultAsync,
        bool HasLoadListAsync,
        IReadOnlyList<string> LoadHelperUsings) InspectReadDbContextIndexed(
        LocatorCache cache,
        ProjectModel model,
        string fallbackPersistenceNamespace)
    {
        var shared = cache.SharedTrees.ReadDbContext;
        string? readContextNamespace = shared.Namespace;
        var hasQuery = shared.HasQuery;
        var hasSet = shared.HasSet;
        var hasLoadFirstOrDefault = shared.HasLoadFirstOrDefaultAsync;
        var hasLoadList = shared.HasLoadListAsync;
        var helperUsings = new SortedSet<string>(shared.HelperUsings, StringComparer.Ordinal);

        foreach (var sharedRoot in cache.SharedRoots)
        {
            var onDisk = DiskIndexOf(cache, model, sharedRoot).ReadDbContext;
            readContextNamespace ??= onDisk.Namespace;
            hasQuery |= onDisk.HasQuery;
            hasSet |= onDisk.HasSet;
            hasLoadFirstOrDefault |= onDisk.HasLoadFirstOrDefaultAsync;
            hasLoadList |= onDisk.HasLoadListAsync;
            helperUsings.UnionWith(onDisk.HelperUsings);
        }

        if (readContextNamespace is null)
        {
            var other = cache.OtherTrees.ReadDbContext;
            readContextNamespace ??= other.Namespace;
            hasQuery |= other.HasQuery;
            hasSet |= other.HasSet;
            hasLoadFirstOrDefault |= other.HasLoadFirstOrDefaultAsync;
            hasLoadList |= other.HasLoadListAsync;
            helperUsings.UnionWith(other.HelperUsings);
        }

        return (
            readContextNamespace ?? fallbackPersistenceNamespace,
            hasQuery && !hasSet,
            hasLoadFirstOrDefault,
            hasLoadList,
            helperUsings.ToList());
    }

    /// <summary>
    ///     Resolves the declared C# namespace of <paramref name="typeName" /> when declared
    ///     inside the consumer's Kernel project (<see cref="ConsumerConfig.KernelRoot" /> or
    ///     <c>*.Kernel</c> source files), or null when the Kernel does not declare the type.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name (<c>class</c>, <c>interface</c>, <c>record</c>, or <c>struct</c>).</param>
    /// <returns>The declared Kernel namespace of the type, or null.</returns>
    internal static string? ResolveKernelTypeNamespace(ProjectModel model, string typeName)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        return GetCache(model) is { } cache
            ? cache.KernelNamespaces.GetOrAdd(typeName, name => ResolveKernelTypeNamespaceIndexed(cache, model, name))
            : ResolveKernelTypeNamespaceCore(model, typeName);
    }

    /// <summary>Uncached resolution of a Kernel-declared type namespace.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>The declared Kernel namespace, or null.</returns>
    private static string? ResolveKernelTypeNamespaceCore(ProjectModel model, string typeName)
    {
        var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!IsKernelFile(model.Config, file))
            {
                continue;
            }

            checkedFiles.Add(NormalizeKey(file));

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        foreach (var kernelRoot in KernelRootsOf(model.Config))
        {
            if (FindTypeNamespaceOnDisk(kernelRoot, typeName, model.SourceTrees, checkedFiles) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Resolves a Kernel-declared type namespace from the per-model indexes: Kernel trees first, then the Kernel roots on disk.</summary>
    /// <param name="cache">The per-model cache holding the snapshot indexes.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>The declared Kernel namespace, or null.</returns>
    private static string? ResolveKernelTypeNamespaceIndexed(LocatorCache cache, ProjectModel model, string typeName)
    {
        if (cache.KernelTrees.Namespaces.TryGetValue(typeName, out var kernel))
        {
            return kernel;
        }

        foreach (var kernelRoot in cache.KernelRoots)
        {
            if (DiskIndexOf(cache, model, kernelRoot).Namespaces.TryGetValue(typeName, out var onDisk))
            {
                return onDisk;
            }
        }

        return null;
    }

    /// <summary>
    ///     Reports whether <paramref name="typeName" /> declares a property or positional record
    ///     parameter named <paramref name="memberName" />, returning <c>null</c> when the type
    ///     declaration itself cannot be found in the model or shared Platform/Kernel sources.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name to inspect (such as <c>VerifiedWorkspace</c>).</param>
    /// <param name="memberName">The member property or parameter name to check (such as <c>Session</c>).</param>
    /// <returns><c>true</c> if the member exists, <c>false</c> if the type exists without it, or <c>null</c> if the type was not found.</returns>
    internal static bool? HasTypeMember(ProjectModel model, string typeName, string memberName)
    {
        var lookup = InspectTypeMember(model, typeName, memberName);
        return !lookup.FoundType ? null : lookup.MemberName is not null;
    }

    /// <summary>
    ///     Finds the declared member name and C# type text of <paramref name="memberName" /> on
    ///     <paramref name="typeName" /> across shared Platform/Kernel trees and loaded sources.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name to inspect.</param>
    /// <param name="memberName">The property or positional parameter name to look up.</param>
    /// <returns>Whether the enclosing type was found, and the matched member name and type text when present.</returns>
    internal static (bool FoundType, string? MemberName, string? MemberType) InspectTypeMember(
        ProjectModel model,
        string typeName,
        string memberName)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (string.IsNullOrWhiteSpace(typeName) || string.IsNullOrWhiteSpace(memberName))
        {
            return (false, null, null);
        }

        return GetCache(model) is { } cache
            ? cache.TypeMembers.GetOrAdd(
                typeName + "\0" + memberName,
                _ => InspectTypeMemberIndexed(cache, model, typeName, memberName))
            : InspectTypeMemberCore(model, typeName, memberName);
    }

    /// <summary>Uncached inspection of a member on <paramref name="typeName" />.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <param name="memberName">The member property or parameter name.</param>
    /// <returns>Whether the enclosing type was found, and the matched member name and type text when present.</returns>
    private static (bool FoundType, string? MemberName, string? MemberType) InspectTypeMemberCore(
        ProjectModel model,
        string typeName,
        string memberName)
    {
        var foundType = false;
        string? matchedName = null;
        string? matchedType = null;
        var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void InspectTree(SyntaxTree tree)
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal))
                {
                    continue;
                }

                foundType = true;

                if (declaration.ParameterList is { Parameters: var parameters })
                {
                    foreach (var parameter in parameters)
                    {
                        if (string.Equals(parameter.Identifier.ValueText, memberName, StringComparison.Ordinal))
                        {
                            matchedName = parameter.Identifier.ValueText;
                            matchedType = parameter.Type?.ToString();
                            return;
                        }
                    }
                }

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    if (string.Equals(property.Identifier.ValueText, memberName, StringComparison.Ordinal))
                    {
                        matchedName = property.Identifier.ValueText;
                        matchedType = property.Type.ToString();
                        return;
                    }
                }
            }
        }

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!IsSharedFile(model.Config, file))
            {
                continue;
            }

            checkedFiles.Add(NormalizeKey(file));
            InspectTree(tree);

            if (matchedName is not null)
            {
                return (true, matchedName, matchedType);
            }
        }

        foreach (var sharedRoot in SharedRootsOf(model.Config))
        {
            ScanDiskForTypeMember(sharedRoot, typeName, model.SourceTrees, checkedFiles, InspectTree, () => matchedName is not null);

            if (matchedName is not null)
            {
                return (true, matchedName, matchedType);
            }
        }

        if (!foundType)
        {
            foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (checkedFiles.Contains(NormalizeKey(file)))
                {
                    continue;
                }

                InspectTree(tree);

                if (matchedName is not null)
                {
                    return (true, matchedName, matchedType);
                }
            }
        }

        return (foundType, matchedName, matchedType);
    }

    /// <summary>Inspects a member on <paramref name="typeName" /> from the per-model indexes: shared trees first, then the shared roots on disk, then the remaining trees only when no earlier phase declared the type.</summary>
    /// <param name="cache">The per-model cache holding the snapshot indexes.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <param name="memberName">The member property or parameter name.</param>
    /// <returns>Whether the enclosing type was found, and the matched member name and type text when present.</returns>
    private static (bool FoundType, string? MemberName, string? MemberType) InspectTypeMemberIndexed(
        LocatorCache cache,
        ProjectModel model,
        string typeName,
        string memberName)
    {
        if (cache.SharedTrees.Members.TryGetValue(typeName, out var sharedMembers)
            && sharedMembers.TryGetValue(memberName, out var sharedHit))
        {
            return (true, sharedHit.Name, sharedHit.Type);
        }

        var foundType = cache.SharedTrees.FoundTypes.Contains(typeName);

        foreach (var sharedRoot in cache.SharedRoots)
        {
            var index = DiskIndexOf(cache, model, sharedRoot);

            if (index.Members.TryGetValue(typeName, out var diskMembers)
                && diskMembers.TryGetValue(memberName, out var diskHit))
            {
                return (true, diskHit.Name, diskHit.Type);
            }

            foundType |= index.FoundTypes.Contains(typeName);
        }

        if (foundType)
        {
            return (true, null, null);
        }

        if (cache.OtherTrees.Members.TryGetValue(typeName, out var otherMembers)
            && otherMembers.TryGetValue(memberName, out var otherHit))
        {
            return (true, otherHit.Name, otherHit.Type);
        }

        return (cache.OtherTrees.FoundTypes.Contains(typeName), null, null);
    }

    /// <summary>
    ///     Resolves the declared C# namespace of <paramref name="typeName" /> across Kernel,
    ///     Platform, <see cref="ProjectModel.SourceTrees" />, and module source folders on disk.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name to locate.</param>
    /// <returns>The declared namespace, or null when not found.</returns>
    internal static string? ResolveAnyTypeNamespace(ProjectModel model, string typeName)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        return GetCache(model) is { } cache
            ? cache.AnyNamespaces.GetOrAdd(typeName, name => ResolveAnyTypeNamespaceIndexed(cache, model, name))
            : ResolveAnyTypeNamespaceCore(model, typeName);
    }

    /// <summary>Uncached resolution of a type namespace across Kernel, loaded source trees, and module folders.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>The declared namespace, or null when not found.</returns>
    private static string? ResolveAnyTypeNamespaceCore(ProjectModel model, string typeName)
    {
        if (ResolveKernelTypeNamespace(model, typeName) is { Length: > 0 } kernelNamespace)
        {
            return kernelNamespace;
        }

        var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            checkedFiles.Add(NormalizeKey(file));

            if (FindTypeNamespace(tree, typeName) is { } found)
            {
                return found;
            }
        }

        foreach (var root in model.Config.ModulesRoots.Concat(SharedRootsOf(model.Config)))
        {
            if (Directory.Exists(root)
                && FindTypeNamespaceOnDisk(root, typeName, model.SourceTrees, checkedFiles) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Resolves a type namespace from the per-model indexes: Kernel first, then every tree, then the module and shared roots on disk.</summary>
    /// <param name="cache">The per-model cache holding the snapshot indexes.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="typeName">The simple C# type name.</param>
    /// <returns>The declared namespace, or null when not found.</returns>
    private static string? ResolveAnyTypeNamespaceIndexed(LocatorCache cache, ProjectModel model, string typeName)
    {
        if (ResolveKernelTypeNamespace(model, typeName) is { Length: > 0 } kernelNamespace)
        {
            return kernelNamespace;
        }

        if (cache.AllTrees.Namespaces.TryGetValue(typeName, out var any))
        {
            return any;
        }

        foreach (var root in model.Config.ModulesRoots.Concat(cache.SharedRoots))
        {
            if (Directory.Exists(root)
                && DiskIndexOf(cache, model, root).Namespaces.TryGetValue(typeName, out var onDisk))
            {
                return onDisk;
            }
        }

        return null;
    }

    /// <summary>The dotted namespace enclosing a syntax node, or null when none wraps it.</summary>
    /// <param name="node">The syntax node to inspect.</param>
    /// <returns>The enclosing namespace text, or null.</returns>
    private static string? NamespaceOf(SyntaxNode node)
    {
        var parts = node.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(namespaceNode => namespaceNode.Name.ToString())
            .Reverse()
            .Where(name => name.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
    }

    /// <summary>Finds the declared namespace of one top-level type declaration in a syntax tree.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <param name="typeName">The simple C# type identifier to match.</param>
    /// <returns>The declared namespace, or null when the tree declares no matching type inside a namespace.</returns>
    private static string? FindTypeNamespace(SyntaxTree tree, string typeName)
    {
        var root = tree.GetRoot();

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal))
            {
                continue;
            }

            var parts = declaration.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .Select(namespaceNode => namespaceNode.Name.ToString())
                .Reverse()
                .Where(name => name.Length > 0)
                .ToList();

            if (parts.Count > 0)
            {
                return string.Join('.', parts);
            }
        }

        return null;
    }

    /// <summary>Extracts the type facts of one syntax tree: the first namespace-bearing namespace and the first parameter or property fact of each top-level type, every declared type name, and the read-context facts.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <returns>The extracted type facts.</returns>
    private static TypeScanIndex ExtractTreeFacts(SyntaxTree tree)
    {
        var index = new TypeScanIndex();
        var root = tree.GetRoot();

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax)
            {
                continue;
            }

            var name = declaration.Identifier.ValueText;
            index.FoundTypes.Add(name);

            if (!index.Namespaces.ContainsKey(name))
            {
                var parts = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Select(namespaceNode => namespaceNode.Name.ToString())
                    .Reverse()
                    .Where(part => part.Length > 0)
                    .ToList();

                if (parts.Count > 0)
                {
                    index.Namespaces[name] = string.Join('.', parts);
                }
            }

            if (!index.Members.TryGetValue(name, out var members))
            {
                members = new Dictionary<string, (string Name, string? Type)>(StringComparer.Ordinal);
                index.Members[name] = members;
            }

            if (declaration.ParameterList is { Parameters: var parameters })
            {
                foreach (var parameter in parameters)
                {
                    members.TryAdd(
                        parameter.Identifier.ValueText,
                        (parameter.Identifier.ValueText, parameter.Type?.ToString()));
                }
            }

            foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
            {
                members.TryAdd(
                    property.Identifier.ValueText,
                    (property.Identifier.ValueText, property.Type.ToString()));
            }
        }

        foreach (var iface in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
        {
            if (iface.Parent is TypeDeclarationSyntax
                || !string.Equals(iface.Identifier.ValueText, "IReadDbContext", StringComparison.Ordinal))
            {
                continue;
            }

            index.ReadDbContext.Namespace ??= NamespaceOf(iface);

            foreach (var method in iface.Members.OfType<MethodDeclarationSyntax>())
            {
                if (string.Equals(method.Identifier.ValueText, "Query", StringComparison.Ordinal))
                {
                    index.ReadDbContext.HasQuery = true;
                }
                else if (string.Equals(method.Identifier.ValueText, "Set", StringComparison.Ordinal))
                {
                    index.ReadDbContext.HasSet = true;
                }
            }
        }

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var methodName = method.Identifier.ValueText;

            if (string.Equals(methodName, "LoadFirstOrDefaultAsync", StringComparison.Ordinal))
            {
                index.ReadDbContext.HasLoadFirstOrDefaultAsync = true;
            }
            else if (string.Equals(methodName, "LoadListAsync", StringComparison.Ordinal))
            {
                index.ReadDbContext.HasLoadListAsync = true;
            }
            else
            {
                continue;
            }

            if (NamespaceOf(method) is { Length: > 0 } helperNamespace)
            {
                index.ReadDbContext.HelperUsings.Add(helperNamespace);
            }
        }

        return index;
    }

    /// <summary>Merges one extracted fact set into an index, keeping the first namespace, member, and read-context namespace already present.</summary>
    /// <param name="target">The index receiving the facts.</param>
    /// <param name="source">The extracted facts to merge.</param>
    private static void MergeIndexFacts(TypeScanIndex target, TypeScanIndex source)
    {
        foreach (var (name, ns) in source.Namespaces)
        {
            target.Namespaces.TryAdd(name, ns);
        }

        foreach (var foundType in source.FoundTypes)
        {
            target.FoundTypes.Add(foundType);
        }

        foreach (var (typeName, members) in source.Members)
        {
            if (!target.Members.TryGetValue(typeName, out var targetMembers))
            {
                targetMembers = new Dictionary<string, (string Name, string? Type)>(StringComparer.Ordinal);
                target.Members[typeName] = targetMembers;
            }

            foreach (var (memberName, fact) in members)
            {
                targetMembers.TryAdd(memberName, fact);
            }
        }

        target.ReadDbContext.Namespace ??= source.ReadDbContext.Namespace;
        target.ReadDbContext.HasQuery |= source.ReadDbContext.HasQuery;
        target.ReadDbContext.HasSet |= source.ReadDbContext.HasSet;
        target.ReadDbContext.HasLoadFirstOrDefaultAsync |= source.ReadDbContext.HasLoadFirstOrDefaultAsync;
        target.ReadDbContext.HasLoadListAsync |= source.ReadDbContext.HasLoadListAsync;
        target.ReadDbContext.HelperUsings.UnionWith(source.ReadDbContext.HelperUsings);
    }

    /// <summary>Returns the disk type index of one root, building it by scanning the root once on first use.</summary>
    /// <param name="cache">The per-model cache holding the disk indexes.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="root">The directory root to index.</param>
    /// <returns>The type facts of the root's files outside the model's source trees.</returns>
    private static TypeScanIndex DiskIndexOf(LocatorCache cache, ProjectModel model, string root)
    {
        var key = Path.IsPathFullyQualified(root) ? Path.GetFullPath(root) : root;
        return cache.DiskRoots.GetOrAdd(key, _ => BuildDiskIndex(cache, model, root));
    }

    /// <summary>Scans the C# files under one root on disk once, outside build output folders and the model's source trees, and extracts their type facts in path order.</summary>
    /// <param name="cache">The per-model cache holding the snapshot source-tree keys.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="root">The directory root to scan.</param>
    /// <returns>The extracted disk type facts.</returns>
    private static TypeScanIndex BuildDiskIndex(LocatorCache cache, ProjectModel model, string root)
    {
        var index = new TypeScanIndex();
        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return index;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (IsBuildOutputPath(root, file))
            {
                continue;
            }

            if (cache.SourceTreeKeys.Contains(NormalizeKey(file)) || model.SourceTrees.ContainsKey(file))
            {
                continue;
            }

            if (SyncPlan.IsDeletedPath(file))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            MergeIndexFacts(index, ExtractTreeFacts(CSharpSyntaxTree.ParseText(text)));
        }

        return index;
    }

    /// <summary>Scans C# files under one Platform directory on disk for a type declaration.</summary>
    /// <param name="platformRoot">The Platform directory to search.</param>
    /// <param name="typeName">The simple C# type identifier to match.</param>
    /// <param name="sourceTrees">The already parsed trees from the model.</param>
    /// <param name="checkedFiles">The normalized file paths already inspected from <paramref name="sourceTrees" />.</param>
    /// <returns>The declared namespace, or null when no file declares the type.</returns>
    private static string? FindTypeNamespaceOnDisk(
        string platformRoot,
        string typeName,
        IReadOnlyDictionary<string, SyntaxTree> sourceTrees,
        HashSet<string> checkedFiles)
    {
        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(platformRoot, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (IsBuildOutputPath(platformRoot, file))
            {
                continue;
            }

            var normalized = NormalizeKey(file);

            if (checkedFiles.Contains(normalized) || sourceTrees.ContainsKey(file))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (!text.Contains(typeName, StringComparison.Ordinal))
            {
                continue;
            }

            if (FindTypeNamespace(CSharpSyntaxTree.ParseText(text), typeName) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Scans C# files under one root directory for type declarations matching <paramref name="typeName" />.</summary>
    /// <param name="root">The directory root to scan.</param>
    /// <param name="typeName">The simple C# type name to match.</param>
    /// <param name="sourceTrees">The already parsed trees from the model.</param>
    /// <param name="checkedFiles">The normalized file paths already inspected from <paramref name="sourceTrees" />.</param>
    /// <param name="inspectTree">Callback inspecting a matching syntax tree.</param>
    /// <param name="shouldStop">Returns true once the sought member has been located.</param>
    private static void ScanDiskForTypeMember(
        string root,
        string typeName,
        IReadOnlyDictionary<string, SyntaxTree> sourceTrees,
        HashSet<string> checkedFiles,
        Action<SyntaxTree> inspectTree,
        Func<bool> shouldStop)
    {
        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (IsBuildOutputPath(root, file))
            {
                continue;
            }

            var normalized = NormalizeKey(file);

            if (!checkedFiles.Add(normalized) || sourceTrees.ContainsKey(file))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            if (!text.Contains(typeName, StringComparison.Ordinal))
            {
                continue;
            }

            inspectTree(CSharpSyntaxTree.ParseText(text));

            if (shouldStop())
            {
                return;
            }
        }
    }

    /// <summary>The existing Kernel project directories to search on disk in deterministic order.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The existing Kernel directories.</returns>
    private static List<string> KernelRootsOf(ConsumerConfig config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string candidate)
        {
            if (candidate.Length == 0 || !Directory.Exists(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seen.Add(full))
            {
                roots.Add(full);
            }
        }

        AddIfExists(config.KernelRoot);

        if (ApiSrcDirectoryOf(config.Root) is { } apiSrc)
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Kernel")
                    .OrderBy(path => path, StringComparer.Ordinal))
                {
                    AddIfExists(dir);
                }

                AddIfExists(Path.Combine(apiSrc, "Kernel"));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable source directories.
            }
        }

        return roots;
    }

    /// <summary>The existing Platform project directories on disk in deterministic order.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The existing Platform directories.</returns>
    private static List<string> PlatformRootsOf(ConsumerConfig config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string candidate)
        {
            if (candidate.Length == 0 || !Directory.Exists(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seen.Add(full))
            {
                roots.Add(full);
            }
        }

        AddIfExists(config.PlatformRoot);

        if (ApiSrcDirectoryOf(config.Root) is { } apiSrc)
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Platform")
                    .OrderBy(path => path, StringComparer.Ordinal))
                {
                    AddIfExists(dir);
                }

                AddIfExists(Path.Combine(apiSrc, "Platform"));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable source directories.
            }
        }

        return roots;
    }

    /// <summary>Whether a Platform project directory exists on disk for the model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when a configured or <c>*.Platform</c> directory exists; otherwise false.</returns>
    internal static bool HasPlatformDirectory(ProjectModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        foreach (var root in PlatformRootsOf(model.Config))
        {
            if (Directory.EnumerateFiles(root, "*.csproj", SearchOption.TopDirectoryOnly).Any())
            {
                return true;
            }

            if (Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
                .Any(file => !file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether generated handlers read the current instant from <c>IHandledClock</c>; false reads it through an injected <c>TimeProvider</c>. A tree with no Platform directory declares no platform clock surface, so it keeps <c>IHandledClock</c>; a Platform directory without an <c>IHandledClock</c> declaration switches to <c>TimeProvider</c>.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when handlers keep <c>IHandledClock</c>; otherwise false.</returns>
    internal static bool UseHandledClockOf(ProjectModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        return !HasPlatformDirectory(model) || ResolveAnyTypeNamespace(model, "IHandledClock") is not null;
    }

    /// <summary>The existing Platform and Kernel project directories to search on disk in deterministic order.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <returns>The existing Platform and Kernel directories.</returns>
    private static List<string> SharedRootsOf(ConsumerConfig config)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string candidate)
        {
            if (candidate.Length == 0 || !Directory.Exists(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seen.Add(full))
            {
                roots.Add(full);
            }
        }

        AddIfExists(config.PlatformRoot);
        AddIfExists(config.KernelRoot);

        if (ApiSrcDirectoryOf(config.Root) is { } apiSrc)
        {
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Platform")
                    .OrderBy(path => path, StringComparer.Ordinal))
                {
                    AddIfExists(dir);
                }

                AddIfExists(Path.Combine(apiSrc, "Platform"));

                foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Kernel")
                    .OrderBy(path => path, StringComparer.Ordinal))
                {
                    AddIfExists(dir);
                }

                AddIfExists(Path.Combine(apiSrc, "Kernel"));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable source directories.
            }
        }

        return roots;
    }

    /// <summary>Resolves <c>apps/api/src</c> (case-insensitively on disk) beneath the consumer root when present.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <returns>The resolved <c>apps/api/src</c> path, or null.</returns>
    private static string? ApiSrcDirectoryOf(string root)
    {
        if (root.Length == 0 || !Directory.Exists(root))
        {
            return null;
        }

        var direct = Path.Combine(root, "apps", "api", "src");

        if (Directory.Exists(direct))
        {
            return direct;
        }

        var current = root;

        foreach (var segment in new[] { "apps", "api", "src" })
        {
            string? match;

            try
            {
                match = Directory.EnumerateDirectories(current)
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .FirstOrDefault(dir => string.Equals(Path.GetFileName(dir), segment, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }

            if (match is null)
            {
                return null;
            }

            current = match;
        }

        return current;
    }

    /// <summary>Whether a file path sits under the configured Kernel root or a <c>*.Kernel</c> folder.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="file">The file path to inspect.</param>
    /// <returns>True when the path belongs to Kernel; otherwise false.</returns>
    private static bool IsKernelFile(ConsumerConfig config, string file)
    {
        if (config.KernelRoot.Length > 0 && IsUnder(config.KernelRoot, file))
        {
            return true;
        }

        return file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "Kernel", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Kernel", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a file path sits under the configured Platform or Kernel root, or a <c>*.Platform</c> or <c>*.Kernel</c> folder.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="file">The file path to inspect.</param>
    /// <returns>True when the path belongs to Platform or Kernel; otherwise false.</returns>
    private static bool IsSharedFile(ConsumerConfig config, string file)
    {
        if ((config.PlatformRoot.Length > 0 && IsUnder(config.PlatformRoot, file))
            || (config.KernelRoot.Length > 0 && IsUnder(config.KernelRoot, file)))
        {
            return true;
        }

        return file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "Platform", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "Kernel", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Kernel", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a candidate path lies under a root directory.</summary>
    /// <param name="root">The root directory path.</param>
    /// <param name="file">The candidate file path.</param>
    /// <returns>True when the file is under the root; otherwise false.</returns>
    private static bool IsUnder(string root, string file)
    {
        if (!Path.IsPathFullyQualified(file))
        {
            return false;
        }

        var normalizedRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedFile = Path.GetFullPath(file);

        return normalizedFile.StartsWith(normalizedRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a file under the Platform root sits inside a <c>bin</c> or <c>obj</c> build output folder.</summary>
    /// <param name="platformRoot">The Platform root directory.</param>
    /// <param name="file">The candidate file path.</param>
    /// <returns>True when any relative segment is <c>bin</c> or <c>obj</c>; otherwise false.</returns>
    private static bool IsBuildOutputPath(string platformRoot, string file)
    {
        var relative = Path.GetRelativePath(platformRoot, file);

        return relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Resolves the single product <c>DbContext</c> type name and namespace (such as <c>{Product}DbContext</c>
    ///     under <c>{Product}.Platform.Persistence</c>) from Platform source trees or disk files, falling back to
    ///     <c>{rootNamespace}DbContext</c> under <c>{rootNamespace}.Platform.Persistence</c> when none exists yet.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackRootNamespace">The product root namespace used for the default type and namespace.</param>
    /// <returns>The resolved product DbContext type name and namespace.</returns>
    internal static (string TypeName, string Namespace) ResolveProductDbContext(ProjectModel model, string fallbackRootNamespace)
    {
        ArgumentNullException.ThrowIfNull(model);
        var rootNs = string.IsNullOrWhiteSpace(fallbackRootNamespace)
            ? SyncPlan.DeriveProductNamespace(model.Config)
            : fallbackRootNamespace.Trim();
        var defaultType = $"{rootNs}DbContext";
        var defaultNs = $"{rootNs}.Platform.Persistence";

        static (string TypeName, string Namespace)? MatchFromIndex(TypeScanIndex index, string preferredType)
        {
            if (index.Namespaces.TryGetValue(preferredType, out var preferredNs))
            {
                return (preferredType, preferredNs);
            }

            foreach (var entry in index.Namespaces.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (entry.Key.EndsWith("DbContext", StringComparison.Ordinal)
                    && !entry.Key.StartsWith('I')
                    && !entry.Key.EndsWith("Factory", StringComparison.Ordinal))
                {
                    return (entry.Key, entry.Value);
                }
            }

            return null;
        }

        if (GetCache(model) is { } cache)
        {
            if (MatchFromIndex(cache.SharedTrees, defaultType) is { } fromShared)
            {
                return fromShared;
            }

            foreach (var root in cache.SharedRoots)
            {
                var diskIndex = DiskIndexOf(cache, model, root);
                if (MatchFromIndex(diskIndex, defaultType) is { } fromDisk)
                {
                    return fromDisk;
                }
            }

            if (MatchFromIndex(cache.AllTrees, defaultType) is { } fromAll)
            {
                return fromAll;
            }

            return (defaultType, defaultNs);
        }

        var uncachedNs = ResolveNamespace(model, defaultType, defaultNs);
        return (defaultType, uncachedNs);
    }

    /// <summary>Normalizes a source tree key for deduplication across path separators.</summary>
    /// <param name="file">The source file path or synthetic key.</param>
    /// <returns>The full path when rooted, otherwise the input with native directory separators.</returns>
    private static string NormalizeKey(string file) =>
        Path.IsPathFullyQualified(file)
            ? Path.GetFullPath(file)
            : file.Replace('/', Path.DirectorySeparatorChar);
}
