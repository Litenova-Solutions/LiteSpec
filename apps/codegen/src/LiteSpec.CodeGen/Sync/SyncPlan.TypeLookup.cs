using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Shared module type and contracts-folder lookup helpers used by typed-id rendering
///     and the Roslyn model bridge.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
#pragma warning disable SA1649 // Partial class extension of SyncPlan lives in its own focused file.
static partial class SyncPlan
{
    /// <summary>Per-model cache of scanned non-generated and generated type declarations keyed by module and contracts folder paths.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ConcurrentDictionary<string, ModuleTypeIndex>> ModuleTypeCache = new();

    /// <summary>Per-model cache of normalized source-tree paths.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, NormalizedSourceTreesCache> NormalizedSourceTreesCacheByModel = new();

    /// <summary>A hand-written <c>[MessageContract]</c> declaration discovered in non-generated C# source files.</summary>
    /// <param name="TypeName">The simple C# type name declaring the attribute.</param>
    /// <param name="Namespace">The enclosing C# namespace.</param>
    /// <param name="Version">The declared contract version, defaulting to 1 when omitted.</param>
    internal sealed record MessageContractDeclaration(string TypeName, string Namespace, int Version);

    /// <summary>Indexed top-level C# type declarations discovered across a module folder and its contracts folder.</summary>
    /// <param name="ExactDeclared">Exact type-name to namespace map for non-generated files.</param>
    /// <param name="InsensitiveDeclared">Case-insensitive type-name to actual name and namespace map for non-generated files.</param>
    /// <param name="MessageContracts">Case-insensitive contract-name to hand-written type declaration map for non-generated files.</param>
    /// <param name="DomainEvents">Case-insensitive domain-event record identifier to hand-written type name and namespace map for non-generated files.</param>
    /// <param name="ContractEvents">Case-insensitive contract-event record identifier to hand-written type name and namespace map for non-generated files.</param>
    private sealed record ModuleTypeIndex(
        Dictionary<string, string> ExactDeclared,
        Dictionary<string, (string TypeName, string Namespace)> InsensitiveDeclared,
        Dictionary<string, MessageContractDeclaration> MessageContracts,
        Dictionary<string, (string TypeName, string Namespace)> DomainEvents,
        Dictionary<string, (string TypeName, string Namespace)> ContractEvents);

    /// <summary>The normalized source-tree paths of one <see cref="ProjectModel" />.</summary>
    internal sealed class NormalizedSourceTreesCache
    {
        /// <summary>Gets or sets the source-tree set the normalized paths were built from.</summary>
        internal IReadOnlyDictionary<string, SyntaxTree>? SourceTrees { get; set; }

        /// <summary>Gets or sets the count of the source-tree set when the normalized paths were built.</summary>
        internal int SourceCount { get; set; } = -1;

        /// <summary>Gets or sets the normalized source-tree lookup by full path, matching paths case-insensitively.</summary>
        internal Dictionary<string, SyntaxTree> Lookup { get; set; } = [];

        /// <summary>Gets or sets the normalized source-tree entries in ordinal file-path order.</summary>
        internal List<(string NormalizedPath, SyntaxTree Tree)> SortedEntries { get; set; } = [];
    }

    /// <summary>The default typed-ID placement segment: <c>domain</c> when no sibling Contracts project exists.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackTarget">Unused fallback target.</param>
    /// <returns>Always <c>domain</c>.</returns>
    internal static string TypedIdsPlacementOf(ProjectModel model, SyncTarget? fallbackTarget = null) => "domain";

    /// <summary>The namespace segment (<c>Contracts</c> or <c>Domain</c>) corresponding to a typed-ID placement value.</summary>
    /// <param name="placement">The placement option value.</param>
    /// <returns><c>Contracts</c> for <c>contracts</c>; otherwise <c>Domain</c>.</returns>
    internal static string TypedIdSegmentOf(string? placement) =>
        string.Equals(placement, "contracts", StringComparison.Ordinal) ? "Contracts" : "Domain";

    /// <summary>Whether a module uses a separate sibling <c>{Module}.Contracts</c> project directory on disk.</summary>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <returns>True when the sibling <c>.Contracts</c> directory exists; otherwise false.</returns>
    internal static bool HasSeparateContractsProject(string moduleFolder)
    {
        var trimmed = moduleFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return Directory.Exists(trimmed + ".Contracts");
    }

    /// <summary>Whether a module in the project model uses a separate <c>{Module}.Contracts</c> project directory.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <returns>True when a sibling <c>.Contracts</c> directory or configured contracts project exists for the module; otherwise false.</returns>
    internal static bool HasSeparateContractsProject(ProjectModel model, string module)
    {
        var dotnetTarget = model.Config.Sync.FirstOrDefault(item =>
            string.Equals(item.Stack, "dotnet", StringComparison.Ordinal) && item.Path.Length > 0);

        if (dotnetTarget is not null && HasSeparateContractsProject(ResolveDotnetFolder(model.Config.Root, dotnetTarget, module)))
        {
            return true;
        }

        var modulePascal = SyncNaming.ModulePascal(module);

        return model.Config.ModulesRoots.Any(root =>
            SourceRoots.IsContractsProject(root)
            && string.Equals(SourceRoots.ModuleNameOf(root), modulePascal, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Resolves the Contracts output root for a module: the sibling <c>{Module}.Contracts</c> project when it exists on disk, otherwise the <c>Contracts</c> subfolder inside the module.</summary>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <returns>The Contracts root directory path.</returns>
    internal static string ResolveContractsFolder(string moduleFolder)
    {
        var trimmed = moduleFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var sibling = trimmed + ".Contracts";
        return Directory.Exists(sibling)
            ? sibling
            : Path.Combine(moduleFolder, "Contracts");
    }

    /// <summary>Computes a forward-slash path relative to <paramref name="root"/>.</summary>
    /// <param name="root">The consumer root path.</param>
    /// <param name="path">The target path.</param>
    /// <returns>The relative POSIX path.</returns>
    internal static string RelativeTo(string? root, string path) =>
        string.IsNullOrWhiteSpace(root)
            ? path.Replace('\\', '/')
            : Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Finds the declared namespace of a hand-written type in non-<c>*.generated.cs</c> files.</summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="typeName">The C# type name to locate.</param>
    /// <param name="ignoreCase">Whether to match <paramref name="typeName" /> case-insensitively.</param>
    /// <returns>The declared namespace when found; otherwise null.</returns>
    internal static string? FindDeclaredTypeNamespace(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string typeName,
        bool ignoreCase = false) =>
        FindDeclaredType(model, moduleFolder, contractsFolder, typeName, ignoreCase)?.Namespace;

    /// <summary>Finds the actual declared C# type name and namespace of a hand-written type.</summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="typeName">The C# type name to locate.</param>
    /// <param name="ignoreCase">Whether to match <paramref name="typeName" /> case-insensitively.</param>
    /// <returns>The actual declared type name and namespace when found; otherwise null.</returns>
    internal static (string TypeName, string Namespace)? FindDeclaredType(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string typeName,
        bool ignoreCase = false)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        if (index.ExactDeclared.TryGetValue(typeName, out var exactNs))
        {
            return (typeName, exactNs);
        }

        if (ignoreCase && index.InsensitiveDeclared.TryGetValue(typeName, out var insensitive))
        {
            return insensitive;
        }

        return null;
    }

    /// <summary>Finds a hand-written type declaring <c>[MessageContract("<paramref name="contractName" />", ...)]</c>.</summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="contractName">The stable message contract name to locate.</param>
    /// <returns>The declared type name, namespace, and version when found; otherwise null.</returns>
    internal static MessageContractDeclaration? FindDeclaredMessageContract(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string contractName)
    {
        if (string.IsNullOrWhiteSpace(contractName))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        return index.MessageContracts.TryGetValue(contractName, out var declaration)
            ? declaration
            : null;
    }

    /// <summary>Finds a hand-written contract event carrying both <c>[MessageContract]</c> and <c>&lt;implements&gt;<paramref name="recordId" />&lt;/implements&gt;</c>.</summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="recordId">The module-event or integration-event record identifier to locate.</param>
    /// <returns>The declared type name and namespace when found; otherwise null.</returns>
    internal static (string TypeName, string Namespace)? FindDeclaredContractEvent(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string recordId)
    {
        if (string.IsNullOrWhiteSpace(recordId))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        return index.ContractEvents.TryGetValue(recordId, out var declared)
            ? declared
            : null;
    }

    /// <summary>Finds a hand-written domain event carrying <c>&lt;implements&gt;<paramref name="recordId" />&lt;/implements&gt;</c>.</summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="recordId">The domain-event record identifier to locate.</param>
    /// <returns>The declared type name and namespace when found; otherwise null.</returns>
    internal static (string TypeName, string Namespace)? FindDeclaredDomainEvent(
        ProjectModel? model,
        string moduleFolder,
        string recordId)
    {
        if (string.IsNullOrWhiteSpace(moduleFolder) || string.IsNullOrWhiteSpace(recordId))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder: null);

        return index.DomainEvents.TryGetValue(recordId, out var declared)
            ? declared
            : null;
    }

    /// <summary>Resolves the C# type name and namespace of a <c>domain-event/*</c> record.</summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="recordId">The domain-event record identifier.</param>
    /// <param name="aggregate">The aggregate name segment in kebab-case.</param>
    /// <param name="eventName">The event name segment in kebab-case.</param>
    /// <param name="fallbackNamespace">The fallback namespace when no hand-written declaration exists.</param>
    /// <returns>The resolved C# type name and namespace.</returns>
    internal static (string TypeName, string Namespace) ResolveDomainEventType(
        ProjectModel? model,
        string moduleFolder,
        string recordId,
        string aggregate,
        string eventName,
        string fallbackNamespace)
    {
        if (FindDeclaredDomainEvent(model, moduleFolder, recordId) is { } declared)
        {
            return declared;
        }

        var defaultType = SyncConventions.DomainEventTypeNameOf(aggregate, eventName);
        var declaredNs = FindDeclaredTypeNamespace(model, moduleFolder, ResolveContractsFolder(moduleFolder), defaultType);

        return (defaultType, declaredNs ?? fallbackNamespace);
    }

    /// <summary>Gets the normalized source-tree paths of <paramref name="model" />, building them once per source-tree set.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The normalized source-tree lookup and entries in ordinal file-path order.</returns>
    internal static NormalizedSourceTreesCache GetNormalizedSourceTrees(ProjectModel model)
    {
        var cache = NormalizedSourceTreesCacheByModel.GetOrCreateValue(model);
        var sourceTrees = model.SourceTrees;

        if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
        {
            lock (cache)
            {
                if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
                {
                    var lookup = new Dictionary<string, SyntaxTree>(sourceTrees.Count, StringComparer.OrdinalIgnoreCase);
                    var sortedEntries = new List<(string NormalizedPath, SyntaxTree Tree)>(sourceTrees.Count);

                    foreach (var (file, tree) in sourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                    {
                        var normalized = Path.IsPathFullyQualified(file)
                            ? Path.GetFullPath(file)
                            : file.Replace('/', Path.DirectorySeparatorChar);
                        lookup.TryAdd(normalized, tree);
                        sortedEntries.Add((normalized, tree));
                    }

                    cache.SourceTrees = sourceTrees;
                    cache.SourceCount = sourceTrees.Count;
                    cache.Lookup = lookup;
                    cache.SortedEntries = sortedEntries;
                }
            }
        }

        return cache;
    }

    /// <summary>Gets or builds the module type index, cached on <paramref name="model" /> when supplied.</summary>
    /// <param name="model">The optional built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <returns>The scanned <see cref="ModuleTypeIndex" />.</returns>
    private static ModuleTypeIndex GetModuleTypeIndex(ProjectModel? model, string moduleFolder, string? contractsFolder)
    {
        if (model is null || CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            return BuildModuleTypeIndex(model, moduleFolder, contractsFolder);
        }

        var cache = ModuleTypeCache.GetOrCreateValue(model);
        var normalizedModule = NormalizeFolderKey(moduleFolder);
        var normalizedContracts = string.IsNullOrWhiteSpace(contractsFolder) ? "" : NormalizeFolderKey(contractsFolder);
        var key = normalizedModule + "|" + normalizedContracts;

        return cache.GetOrAdd(key, _ => BuildModuleTypeIndex(model, moduleFolder, contractsFolder));
    }

    /// <summary>Scans non-generated C# files under <paramref name="moduleFolder" /> and <paramref name="contractsFolder" /> using Roslyn.</summary>
    /// <param name="model">The optional built project model whose source trees are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <returns>The built <see cref="ModuleTypeIndex" />.</returns>
    private static ModuleTypeIndex BuildModuleTypeIndex(ProjectModel? model, string moduleFolder, string? contractsFolder)
    {
        var exactDeclared = new Dictionary<string, string>(StringComparer.Ordinal);
        var insensitiveDeclared = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);
        var messageContracts = new Dictionary<string, MessageContractDeclaration>(StringComparer.OrdinalIgnoreCase);
        var domainEvents = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);
        var contractEvents = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);

        var roots = new List<string>();
        var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddRoot(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seenRoots.Add(full))
            {
                roots.Add(full);
            }
        }

        AddRoot(contractsFolder);
        AddRoot(moduleFolder);

        var normalizedSourceTrees = model is null ? null : GetNormalizedSourceTrees(model);
        var treeLookup = normalizedSourceTrees?.Lookup ?? new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase);
        var inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void IndexTree(string filePath, SyntaxTree tree)
        {
            if (Path.GetFileName(filePath).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var root = tree.GetRoot();

            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                var name = declaration.Identifier.ValueText;

                if (name.Length == 0)
                {
                    continue;
                }

                var parts = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Select(space => space.Name.ToString())
                    .Reverse()
                    .Where(part => part.Length > 0)
                    .ToList();

                if (parts.Count == 0)
                {
                    continue;
                }

                var ns = string.Join('.', parts);
                exactDeclared.TryAdd(name, ns);
                insensitiveDeclared.TryAdd(name, (name, ns));

                var hasMessageContract = TryReadMessageContract(declaration, root, out var contractName, out var version);

                if (hasMessageContract)
                {
                    messageContracts.TryAdd(contractName, new MessageContractDeclaration(name, ns, version));
                }

                foreach (var mark in MarkReader.Read(declaration))
                {
                    if (mark.Verb != MarkVerb.Implements || !mark.ProvesImplementation)
                    {
                        continue;
                    }

                    if (mark.RecordId.StartsWith("domain-event/", StringComparison.OrdinalIgnoreCase))
                    {
                        domainEvents.TryAdd(mark.RecordId, (name, ns));
                    }
                    else if (hasMessageContract
                        && (mark.RecordId.StartsWith("module-event/", StringComparison.OrdinalIgnoreCase)
                            || mark.RecordId.StartsWith("integration-event/", StringComparison.OrdinalIgnoreCase)))
                    {
                        contractEvents.TryAdd(mark.RecordId, (name, ns));
                    }
                }
            }
        }

        foreach (var root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                var full = Path.GetFullPath(file);

                if (IsBuildOutputUnder(root, full) || IsDeletedPath(full) || !inspectedFiles.Add(full))
                {
                    continue;
                }

                if (treeLookup.TryGetValue(full, out var cachedTree))
                {
                    IndexTree(full, cachedTree);
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(full);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                IndexTree(full, CSharpSyntaxTree.ParseText(text));
            }
        }

        if (normalizedSourceTrees is not null)
        {
            var rootPrefixes = roots
                .Select(root => root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .ToList();

            foreach (var (normalized, tree) in normalizedSourceTrees.SortedEntries)
            {
                if (!Path.IsPathFullyQualified(normalized)
                    || !rootPrefixes.Any(prefix => normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    || IsDeletedPath(normalized)
                    || !File.Exists(normalized)
                    || !inspectedFiles.Add(normalized))
                {
                    continue;
                }

                IndexTree(normalized, tree);
            }
        }

        return new ModuleTypeIndex(exactDeclared, insensitiveDeclared, messageContracts, domainEvents, contractEvents);
    }

    /// <summary>Extracts a <c>[MessageContract(name, version)]</c> attribute applied to <paramref name="declaration" />.</summary>
    /// <param name="declaration">The top-level type declaration syntax.</param>
    /// <param name="root">The syntax tree root for resolving local constant references.</param>
    /// <param name="contractName">The resolved contract name.</param>
    /// <param name="version">The resolved contract version, defaulting to 1 when omitted.</param>
    /// <returns>True when a valid <c>[MessageContract]</c> attribute with a non-empty contract name was found; otherwise false.</returns>
    private static bool TryReadMessageContract(
        TypeDeclarationSyntax declaration,
        SyntaxNode root,
        out string contractName,
        out int version)
    {
        contractName = "";
        version = 1;

        foreach (var list in declaration.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                if (!IsMessageContractAttribute(attribute.Name))
                {
                    continue;
                }

                var arguments = attribute.ArgumentList?.Arguments;

                if (arguments is null || arguments.Value.Count == 0)
                {
                    continue;
                }

                ExpressionSyntax? nameExpr = null;
                ExpressionSyntax? versionExpr = null;
                var positional = 0;

                foreach (var argument in arguments.Value)
                {
                    if (argument.NameEquals is not null)
                    {
                        continue;
                    }

                    if (argument.NameColon is { Name.Identifier.ValueText: var colonName })
                    {
                        if (string.Equals(colonName, "name", StringComparison.Ordinal))
                        {
                            nameExpr = argument.Expression;
                        }
                        else if (string.Equals(colonName, "version", StringComparison.Ordinal))
                        {
                            versionExpr = argument.Expression;
                        }

                        continue;
                    }

                    if (positional == 0)
                    {
                        nameExpr = argument.Expression;
                    }
                    else if (positional == 1)
                    {
                        versionExpr = argument.Expression;
                    }

                    positional++;
                }

                if (nameExpr is not null
                    && TryEvaluateStringConstant(nameExpr, declaration, root, out var resolvedName)
                    && !string.IsNullOrWhiteSpace(resolvedName))
                {
                    contractName = resolvedName;

                    if (versionExpr is not null
                        && TryEvaluateIntConstant(versionExpr, declaration, root, out var resolvedVersion))
                    {
                        version = resolvedVersion;
                    }

                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether <paramref name="name" /> refers to <c>MessageContract</c> or <c>MessageContractAttribute</c>.</summary>
    /// <param name="name">The attribute name syntax.</param>
    /// <returns>True when the simple attribute name matches <c>MessageContract</c>; otherwise false.</returns>
    private static bool IsMessageContractAttribute(NameSyntax name)
    {
        var simple = name switch
        {
            SimpleNameSyntax simpleName => simpleName.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            _ => "",
        };

        return string.Equals(simple, "MessageContract", StringComparison.Ordinal)
            || string.Equals(simple, "MessageContractAttribute", StringComparison.Ordinal);
    }

    /// <summary>Evaluates a string literal, concatenation, or local <c>const string</c> reference in syntax.</summary>
    /// <param name="expression">The attribute argument expression.</param>
    /// <param name="declaration">The enclosing type declaration.</param>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="value">The evaluated string value.</param>
    /// <returns>True when the expression resolved to a constant string; otherwise false.</returns>
    private static bool TryEvaluateStringConstant(
        ExpressionSyntax expression,
        TypeDeclarationSyntax declaration,
        SyntaxNode root,
        out string value)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                value = literal.Token.ValueText;
                return true;

            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression):
                if (TryEvaluateStringConstant(binary.Left, declaration, root, out var left)
                    && TryEvaluateStringConstant(binary.Right, declaration, root, out var right))
                {
                    value = left + right;
                    return true;
                }

                break;

            case IdentifierNameSyntax identifier:
                if (FindConstantInitializer(declaration, identifier.Identifier.ValueText) is { } localExpr)
                {
                    return TryEvaluateStringConstant(localExpr, declaration, root, out value);
                }

                break;

            case MemberAccessExpressionSyntax memberAccess:
                if (FindMemberConstantInitializer(root, memberAccess) is { } memberResult)
                {
                    return TryEvaluateStringConstant(memberResult.Initializer, memberResult.Owner, root, out value);
                }

                break;
        }

        value = "";
        return false;
    }

    /// <summary>Evaluates an integer literal or local <c>const int</c> reference in syntax.</summary>
    /// <param name="expression">The attribute argument expression.</param>
    /// <param name="declaration">The enclosing type declaration.</param>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="value">The evaluated integer value.</param>
    /// <returns>True when the expression resolved to a constant integer; otherwise false.</returns>
    private static bool TryEvaluateIntConstant(
        ExpressionSyntax expression,
        TypeDeclarationSyntax declaration,
        SyntaxNode root,
        out int value)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression):
                if (literal.Token.Value is int intVal)
                {
                    value = intVal;
                    return true;
                }

                return int.TryParse(literal.Token.ValueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

            case IdentifierNameSyntax identifier:
                if (FindConstantInitializer(declaration, identifier.Identifier.ValueText) is { } localExpr)
                {
                    return TryEvaluateIntConstant(localExpr, declaration, root, out value);
                }

                break;

            case MemberAccessExpressionSyntax memberAccess:
                if (FindMemberConstantInitializer(root, memberAccess) is { } memberResult)
                {
                    return TryEvaluateIntConstant(memberResult.Initializer, memberResult.Owner, root, out value);
                }

                break;
        }

        value = 0;
        return false;
    }

    /// <summary>Finds the initializer expression of a <c>const</c> field named <paramref name="fieldName" /> inside <paramref name="declaration" />.</summary>
    /// <param name="declaration">The type declaration to search.</param>
    /// <param name="fieldName">The constant field identifier.</param>
    /// <returns>The constant initializer expression when found; otherwise null.</returns>
    private static ExpressionSyntax? FindConstantInitializer(TypeDeclarationSyntax declaration, string fieldName)
    {
        foreach (var field in declaration.Members.OfType<FieldDeclarationSyntax>())
        {
            if (!field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ConstKeyword)))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (string.Equals(variable.Identifier.ValueText, fieldName, StringComparison.Ordinal))
                {
                    return variable.Initializer?.Value;
                }
            }
        }

        return null;
    }

    /// <summary>Finds the owning type and initializer of a <c>Type.ConstField</c> access within <paramref name="root" />.</summary>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="memberAccess">The member access syntax expression.</param>
    /// <returns>The owning type and initializer when resolved; otherwise null.</returns>
    private static (TypeDeclarationSyntax Owner, ExpressionSyntax Initializer)? FindMemberConstantInitializer(
        SyntaxNode root,
        MemberAccessExpressionSyntax memberAccess)
    {
        var typeName = memberAccess.Expression switch
        {
            IdentifierNameSyntax id => id.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => "",
        };

        if (typeName.Length == 0)
        {
            return null;
        }

        var fieldName = memberAccess.Name.Identifier.ValueText;

        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (string.Equals(type.Identifier.ValueText, typeName, StringComparison.Ordinal)
                && FindConstantInitializer(type, fieldName) is { } initializer)
            {
                return (type, initializer);
            }
        }

        return null;
    }

    /// <summary>Normalizes a directory path key for type-index cache lookups.</summary>
    /// <param name="folder">The directory path to normalize.</param>
    /// <returns>The normalized full path without a trailing separator.</returns>
    private static string NormalizeFolderKey(string folder) =>
        Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    /// <summary>Whether a file lies under a <c>bin</c> or <c>obj</c> build output folder beneath <paramref name="root" />.</summary>
    /// <param name="root">The root directory path.</param>
    /// <param name="file">The full file path.</param>
    /// <returns>True when any relative path segment is <c>bin</c> or <c>obj</c>; otherwise false.</returns>
    private static bool IsBuildOutputUnder(string root, string file) =>
        Path.GetRelativePath(root, file)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
}
#pragma warning restore SA1649
