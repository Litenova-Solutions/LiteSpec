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

        /// <summary>Gets the cached shared/fallback namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> SharedNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached Kernel namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> KernelNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached all-roots namespace lookups keyed by simple type name.</summary>
        public ConcurrentDictionary<string, string?> AnyNamespaces { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached member inspections keyed by <c>TypeName\0MemberName</c>.</summary>
        public ConcurrentDictionary<string, (bool FoundType, string? MemberName, string? MemberType)> TypeMembers { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the cached read-context inspections keyed by fallback persistence namespace.</summary>
        public ConcurrentDictionary<string, (string ReadContextNamespace, bool UseQueryMethod, bool HasLoadFirstOrDefaultAsync, bool HasLoadListAsync, IReadOnlyList<string> LoadHelperUsings)> ReadDbContexts { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>Returns the coherent per-model lookup cache when <see cref="ProjectModel.SourceTrees" /> is populated, or null for synthetic test models whose files live only on disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The coherent <see cref="LocatorCache" /> for <paramref name="model" />, or null when unpopulated or during deleted-path simulation.</returns>
    private static LocatorCache? GetCache(ProjectModel model)
    {
        var count = model.SourceTrees.Count;
        if (count == 0 || SyncPlan.CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            return null;
        }

        var cache = CacheByModel.GetOrCreateValue(model);
        if (cache.SourceTreeCount != count)
        {
            lock (cache)
            {
                if (cache.SourceTreeCount != count)
                {
                    cache.SharedNamespaces.Clear();
                    cache.KernelNamespaces.Clear();
                    cache.AnyNamespaces.Clear();
                    cache.TypeMembers.Clear();
                    cache.ReadDbContexts.Clear();
                    cache.SourceTreeCount = count;
                }
            }
        }

        return cache;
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
            ? cache.SharedNamespaces.GetOrAdd(typeName, name => ResolveSharedNamespaceCore(model, name))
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
                fallback => InspectReadDbContextCore(model, fallback))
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
            ? cache.KernelNamespaces.GetOrAdd(typeName, name => ResolveKernelTypeNamespaceCore(model, name))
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
                _ => InspectTypeMemberCore(model, typeName, memberName))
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
            ? cache.AnyNamespaces.GetOrAdd(typeName, name => ResolveAnyTypeNamespaceCore(model, name))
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

    /// <summary>Normalizes a source tree key for deduplication across path separators.</summary>
    /// <param name="file">The source file path or synthetic key.</param>
    /// <returns>The full path when rooted, otherwise the input with native directory separators.</returns>
    private static string NormalizeKey(string file) =>
        Path.IsPathFullyQualified(file)
            ? Path.GetFullPath(file)
            : file.Replace('/', Path.DirectorySeparatorChar);
}
