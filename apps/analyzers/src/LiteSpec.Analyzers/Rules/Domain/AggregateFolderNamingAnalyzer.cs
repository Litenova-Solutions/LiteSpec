using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>
///     LS1040: enforces aggregate-to-folder plural naming parity across Domain,
///     Infrastructure/Persistence, Application, ModuleApi, and WebApi, and keeps
///     module HTTP endpoints under WebApi/.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateFolderNamingAnalyzer : LayerAnalyzer
{
    /// <summary>Application and ModuleApi top-level folders exempt from single-aggregate parity.</summary>
    private static readonly HashSet<string> ExemptApplicationFolders = new(StringComparer.Ordinal)
    {
        "Processes",
        "Reactions",
        "Jobs",
        "Reports",
        "Notifications",
        "Contexts",
        "ExternalSystems",
        "ReadModels",
        "Settings",
        "Services",
    };

    /// <summary>WebApi top-level folders exempt from single-aggregate parity.</summary>
    private static readonly HashSet<string> ExemptWebApiFolders = new(StringComparer.Ordinal)
    {
        "Reports",
        "Webhooks",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1040);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the compilation-end analysis action for aggregate folder naming parity.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterCompilationEndAction(c => Analyze(c, scope, map));
    }

    /// <summary>Runs all four aggregate folder naming checks across the compilation.</summary>
    /// <param name="context">The compilation analysis context.</param>
    /// <param name="scope">The file scope gate for this analyzer.</param>
    /// <param name="map">The architectural code map for the compilation.</param>
    private static void Analyze(CompilationAnalysisContext context, FileScope scope, CodeMap map)
    {
        var types = new List<INamedTypeSymbol>();
        CollectTopLevelConcreteTypes(context.Compilation.Assembly.GlobalNamespace, types);

        var roots = new List<RootInfo>();
        var rootBySymbol = new Dictionary<INamedTypeSymbol, RootInfo>(SymbolEqualityComparer.Default);
        var rootByName = new Dictionary<string, RootInfo>(StringComparer.Ordinal);

        foreach (var type in types)
        {
            if (!Aggregates.IsRoot(type))
            {
                continue;
            }

            var normalizedPath = GetNormalizedSourcePath(type, context.Compilation);
            if (normalizedPath is null || IsGeneratedPath(normalizedPath))
            {
                continue;
            }

            var segments = normalizedPath.Split('/');
            var afterDomain = FindSegmentsAfter(segments, "Domain");
            if (afterDomain is null)
            {
                continue;
            }

            var pluralName = Naming.PluralPascal(type.Name);
            var info = new RootInfo(type, type.Name, pluralName);
            roots.Add(info);
            rootBySymbol[type] = info;
            rootByName[type.Name] = info;

            // Check 1: Domain aggregate root must sit directly in Domain/{PluralOfAggregateRoot}/{Root}.cs.
            if (afterDomain.Length != 2 || !string.Equals(afterDomain[0], pluralName, StringComparison.Ordinal))
            {
                var actual = FormatRelativeFolder("Domain", afterDomain);
                var expected = $"Domain/{pluralName}/";
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS1040, type.Locations[0], type.Name, actual, expected));
            }
        }

        if (roots.Count == 0)
        {
            return;
        }

        _ = scope;
        _ = map;

        foreach (var type in types)
        {
            var normalizedPath = GetNormalizedSourcePath(type, context.Compilation);
            if (normalizedPath is null || IsGeneratedPath(normalizedPath))
            {
                continue;
            }

            var segments = normalizedPath.Split('/');

            CheckPersistenceType(type, segments, roots, rootBySymbol, rootByName, context);
            CheckApplicationOrModuleApiHandler(type, segments, roots, rootByName, context);
            CheckHttpEndpoint(type, segments, roots, context);
        }
    }

    /// <summary>Checks Infrastructure/Persistence maps and repositories for plural root folder parity.</summary>
    /// <param name="type">The concrete type under inspection.</param>
    /// <param name="segments">The normalized source path segments.</param>
    /// <param name="roots">The declared aggregate roots in the compilation.</param>
    /// <param name="rootBySymbol">Lookup of roots by symbol.</param>
    /// <param name="rootByName">Lookup of roots by singular name.</param>
    /// <param name="context">The compilation analysis context.</param>
    private static void CheckPersistenceType(
        INamedTypeSymbol type,
        string[] segments,
        List<RootInfo> roots,
        Dictionary<INamedTypeSymbol, RootInfo> rootBySymbol,
        Dictionary<string, RootInfo> rootByName,
        CompilationAnalysisContext context)
    {
        var afterPersistence = FindSegmentsAfter(segments, "Infrastructure", "Persistence");
        if (afterPersistence is null || afterPersistence.Length < 2)
        {
            return;
        }

        var actualFolder = afterPersistence[0];
        var matchedRoot = FindPersistenceOwner(type, roots, rootBySymbol, rootByName);
        if (matchedRoot is null)
        {
            return;
        }

        if (!string.Equals(actualFolder, matchedRoot.PluralName, StringComparison.Ordinal))
        {
            var actual = $"Infrastructure/Persistence/{actualFolder}/";
            var expected = $"Infrastructure/Persistence/{matchedRoot.PluralName}/";
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1040, type.Locations[0], type.Name, actual, expected));
        }
    }

    /// <summary>Checks Application and ModuleApi single-aggregate handlers for plural root folder parity.</summary>
    /// <param name="type">The concrete type under inspection.</param>
    /// <param name="segments">The normalized source path segments.</param>
    /// <param name="roots">The declared aggregate roots in the compilation.</param>
    /// <param name="rootByName">Lookup of roots by singular name.</param>
    /// <param name="context">The compilation analysis context.</param>
    private static void CheckApplicationOrModuleApiHandler(
        INamedTypeSymbol type,
        string[] segments,
        List<RootInfo> roots,
        Dictionary<string, RootInfo> rootByName,
        CompilationAnalysisContext context)
    {
        string layerName;
        string[]? afterLayer = FindSegmentsAfter(segments, "Application");
        if (afterLayer is not null)
        {
            layerName = "Application";
        }
        else
        {
            afterLayer = FindSegmentsAfter(segments, "ModuleApi");
            if (afterLayer is null)
            {
                return;
            }

            layerName = "ModuleApi";
        }

        if (afterLayer.Length < 2 || ExemptApplicationFolders.Contains(afterLayer[0]))
        {
            return;
        }

        var isCommandOrQueryHandler = ImplementsAnyInterfaceByName(type, "ICommandHandler", "IQueryHandler", "IStreamQueryHandler");
        var isAsyncMessageHandler = ImplementsAnyInterfaceByName(type, "IAsyncMessageHandler");
        if (!isCommandOrQueryHandler && !isAsyncMessageHandler)
        {
            return;
        }

        RootInfo? matchedRoot = null;
        if (isCommandOrQueryHandler)
        {
            matchedRoot = FindUniqueConstructorRepositoryRoot(type, rootByName);
        }

        matchedRoot ??= FindUniqueRootByPascalWords(type.Name, roots);
        if (matchedRoot is null)
        {
            return;
        }

        var actualFolder = afterLayer[0];
        if (!string.Equals(actualFolder, matchedRoot.PluralName, StringComparison.Ordinal))
        {
            var actual = $"{layerName}/{actualFolder}/";
            var expected = $"{layerName}/{matchedRoot.PluralName}/";
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1040, type.Locations[0], type.Name, actual, expected));
        }
    }

    /// <summary>Checks module HTTP endpoints sit under WebApi/ and match their unique root's plural folder.</summary>
    /// <param name="type">The concrete type under inspection.</param>
    /// <param name="segments">The normalized source path segments.</param>
    /// <param name="roots">The declared aggregate roots in the compilation.</param>
    /// <param name="context">The compilation analysis context.</param>
    private static void CheckHttpEndpoint(
        INamedTypeSymbol type,
        string[] segments,
        List<RootInfo> roots,
        CompilationAnalysisContext context)
    {
        if (!IsHttpEndpoint(type))
        {
            return;
        }

        var afterWebApi = FindSegmentsAfter(segments, "WebApi");
        if (afterWebApi is null)
        {
            var actualFolder = FormatMisplacedEndpointFolder(segments);
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1040, type.Locations[0], type.Name, actualFolder, "WebApi/"));
            return;
        }

        if (afterWebApi.Length < 2 || ExemptWebApiFolders.Contains(afterWebApi[0]))
        {
            return;
        }

        var matchedRoot = FindUniqueRootByPascalWords(type.Name, roots);
        if (matchedRoot is null)
        {
            return;
        }

        var actual = afterWebApi[0];
        if (!string.Equals(actual, matchedRoot.PluralName, StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1040,
                type.Locations[0],
                type.Name,
                $"WebApi/{actual}/",
                $"WebApi/{matchedRoot.PluralName}/"));
        }
    }

    /// <summary>Resolves the single aggregate root owned by a persistence map or repository, if any.</summary>
    /// <param name="type">The persistence type under inspection.</param>
    /// <param name="roots">The declared aggregate roots in the compilation.</param>
    /// <param name="rootBySymbol">Lookup of roots by symbol.</param>
    /// <param name="rootByName">Lookup of roots by singular name.</param>
    /// <returns>The owning root, or null when the type is not bound to a declared root.</returns>
    private static RootInfo? FindPersistenceOwner(
        INamedTypeSymbol type,
        List<RootInfo> roots,
        Dictionary<INamedTypeSymbol, RootInfo> rootBySymbol,
        Dictionary<string, RootInfo> rootByName)
    {
        foreach (var iface in type.AllInterfaces)
        {
            var def = iface.OriginalDefinition;
            if ((def.Name == "IDocumentMap" || def.Name == "ITableMap") && iface.TypeArguments.Length == 1)
            {
                if (iface.TypeArguments[0] is INamedTypeSymbol arg && rootBySymbol.TryGetValue(arg, out var mapRoot))
                {
                    return mapRoot;
                }
            }

            if (iface.Name.StartsWith("I", StringComparison.Ordinal)
                && iface.Name.EndsWith("Repository", StringComparison.Ordinal)
                && iface.Name.Length > "IRepository".Length)
            {
                var candidate = iface.Name.Substring(1, iface.Name.Length - 1 - "Repository".Length);
                if (rootByName.TryGetValue(candidate, out var repoRoot))
                {
                    return repoRoot;
                }
            }
        }

        foreach (var root in roots)
        {
            if (string.Equals(type.Name, root.Name + "Repository", StringComparison.Ordinal)
                || string.Equals(type.Name, root.Name + "DocumentMap", StringComparison.Ordinal)
                || string.Equals(type.Name, root.Name + "TableMap", StringComparison.Ordinal))
            {
                return root;
            }
        }

        return null;
    }

    /// <summary>Finds a unique declared root whose repository interface is injected into a handler constructor.</summary>
    /// <param name="handler">The handler type whose constructors are inspected.</param>
    /// <param name="rootByName">Lookup of roots by singular name.</param>
    /// <returns>The single matched root, or null if zero or multiple roots match.</returns>
    private static RootInfo? FindUniqueConstructorRepositoryRoot(
        INamedTypeSymbol handler,
        Dictionary<string, RootInfo> rootByName)
    {
        var matched = new HashSet<string>(StringComparer.Ordinal);
        RootInfo? unique = null;

        foreach (var ctor in handler.InstanceConstructors)
        {
            foreach (var parameter in ctor.Parameters)
            {
                var paramType = parameter.Type;
                if (paramType.TypeKind != TypeKind.Interface)
                {
                    continue;
                }

                var name = paramType.Name;
                if (name.StartsWith("I", StringComparison.Ordinal)
                    && name.EndsWith("Repository", StringComparison.Ordinal)
                    && name.Length > "IRepository".Length)
                {
                    var candidate = name.Substring(1, name.Length - 1 - "Repository".Length);
                    if (rootByName.TryGetValue(candidate, out var root) && matched.Add(root.Name))
                    {
                        unique = root;
                    }
                }
            }
        }

        return matched.Count == 1 ? unique : null;
    }

    /// <summary>
    ///     Matches a type name against declared aggregate roots by contiguous PascalCase word slices,
    ///     ignoring shorter matches subsumed by a longer match and returning a root only when unique.
    /// </summary>
    /// <param name="typeName">The type name to match.</param>
    /// <param name="roots">The declared aggregate roots in the compilation.</param>
    /// <returns>The unique matched root, or null when zero or multiple roots match.</returns>
    private static RootInfo? FindUniqueRootByPascalWords(string typeName, List<RootInfo> roots)
    {
        var typeWords = SplitPascalWords(typeName);
        if (typeWords.Count == 0)
        {
            return null;
        }

        var matches = new List<(RootInfo Root, int Start, int End)>();

        foreach (var root in roots)
        {
            foreach (var candidateWords in new[] { root.NameWords, root.PluralWords })
            {
                if (candidateWords.Count == 0 || candidateWords.Count > typeWords.Count)
                {
                    continue;
                }

                for (var start = 0; start <= typeWords.Count - candidateWords.Count; start++)
                {
                    if (SliceEquals(typeWords, start, candidateWords))
                    {
                        matches.Add((root, start, start + candidateWords.Count));
                    }
                }
            }
        }

        if (matches.Count == 0)
        {
            return null;
        }

        var maximalRoots = new HashSet<string>(StringComparer.Ordinal);
        RootInfo? unique = null;

        for (var i = 0; i < matches.Count; i++)
        {
            var current = matches[i];
            var subsumed = false;
            for (var j = 0; j < matches.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var other = matches[j];
                var otherLen = other.End - other.Start;
                var currentLen = current.End - current.Start;
                if (otherLen > currentLen && other.Start <= current.Start && other.End >= current.End)
                {
                    subsumed = true;
                    break;
                }
            }

            if (!subsumed && maximalRoots.Add(current.Root.Name))
            {
                unique = current.Root;
            }
        }

        return maximalRoots.Count == 1 ? unique : null;
    }

    /// <summary>Splits a PascalCase identifier into individual word tokens.</summary>
    /// <param name="identifier">The PascalCase identifier to split.</param>
    /// <returns>The ordered list of word tokens.</returns>
    private static List<string> SplitPascalWords(string identifier)
    {
        var words = new List<string>();
        if (string.IsNullOrEmpty(identifier))
        {
            return words;
        }

        var start = 0;
        for (var i = 1; i < identifier.Length; i++)
        {
            var current = identifier[i];
            var previous = identifier[i - 1];
            var next = i + 1 < identifier.Length ? identifier[i + 1] : '\0';

            var startsNewWord =
                (char.IsUpper(current) && (char.IsLower(previous) || char.IsDigit(previous)))
                || (char.IsUpper(current) && char.IsUpper(previous) && next != '\0' && char.IsLower(next));

            if (startsNewWord)
            {
                words.Add(identifier.Substring(start, i - start));
                start = i;
            }
        }

        words.Add(identifier.Substring(start));
        return words;
    }

    /// <summary>Compares a contiguous slice of word tokens ordinally.</summary>
    /// <param name="source">The source word list.</param>
    /// <param name="start">The starting index in <paramref name="source"/>.</param>
    /// <param name="target">The target word sequence to match.</param>
    /// <returns>True when the slice matches <paramref name="target"/> ordinally; otherwise false.</returns>
    private static bool SliceEquals(List<string> source, int start, List<string> target)
    {
        for (var i = 0; i < target.Count; i++)
        {
            if (!string.Equals(source[start + i], target[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the type is a concrete non-static HTTP endpoint implementing I*Endpoint with MapEndpoint.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a module HTTP endpoint; otherwise false.</returns>
    private static bool IsHttpEndpoint(INamedTypeSymbol type)
    {
        if (type.IsStatic
            || !type.Name.EndsWith("Endpoint", StringComparison.Ordinal)
            || type.Name.EndsWith("Endpoints", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var iface in type.AllInterfaces)
        {
            if (!iface.Name.EndsWith("Endpoint", StringComparison.Ordinal))
            {
                continue;
            }

            if (HasMapEndpointMethod(iface) || HasMapEndpointMethod(type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares a method named MapEndpoint.</summary>
    /// <param name="symbol">The interface or class symbol to inspect.</param>
    /// <returns>True when a MapEndpoint method is declared; otherwise false.</returns>
    private static bool HasMapEndpointMethod(INamedTypeSymbol symbol)
    {
        foreach (var member in symbol.GetMembers("MapEndpoint"))
        {
            if (member is IMethodSymbol)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements any interface whose metadata name matches one of the supplied names.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="names">The metadata names of candidate interfaces.</param>
    /// <returns>True when at least one interface matches; otherwise false.</returns>
    private static bool ImplementsAnyInterfaceByName(INamedTypeSymbol type, params string[] names)
    {
        foreach (var iface in type.AllInterfaces)
        {
            var defName = iface.OriginalDefinition.Name;
            foreach (var name in names)
            {
                if (string.Equals(defName, name, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the segments strictly following the first occurrence of the marker sequence, or null.</summary>
    /// <param name="segments">The full path segment array.</param>
    /// <param name="marker">The consecutive folder segments to locate.</param>
    /// <returns>The trailing segments after the marker, or null when not found.</returns>
    private static string[]? FindSegmentsAfter(string[] segments, params string[] marker)
    {
        for (var i = 0; i + marker.Length < segments.Length; i++)
        {
            var matched = true;
            for (var j = 0; j < marker.Length; j++)
            {
                if (!string.Equals(segments[i + j], marker[j], StringComparison.Ordinal))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                var remaining = segments.Length - (i + marker.Length);
                var result = new string[remaining];
                Array.Copy(segments, i + marker.Length, result, 0, remaining);
                return result;
            }
        }

        return null;
    }

    /// <summary>Formats the actual folder path relative to a layer root.</summary>
    /// <param name="layer">The layer folder name.</param>
    /// <param name="afterLayer">The path segments following the layer folder.</param>
    /// <returns>The formatted relative folder path ending with a slash.</returns>
    private static string FormatRelativeFolder(string layer, string[] afterLayer)
    {
        if (afterLayer.Length <= 1)
        {
            return layer + "/";
        }

        return layer + "/" + string.Join("/", afterLayer, 0, afterLayer.Length - 1) + "/";
    }

    /// <summary>Formats a readable location for an HTTP endpoint declared outside WebApi/.</summary>
    /// <param name="segments">The normalized source path segments.</param>
    /// <returns>The formatted folder location.</returns>
    private static string FormatMisplacedEndpointFolder(string[] segments)
    {
        if (segments.Length <= 1)
        {
            return string.Empty;
        }

        foreach (var layer in new[] { "Mcp", "Application", "ModuleApi", "Infrastructure", "Domain" })
        {
            var after = FindSegmentsAfter(segments, layer);
            if (after is not null)
            {
                return FormatRelativeFolder(layer, after);
            }
        }

        return segments[segments.Length - 2] + "/";
    }

    /// <summary>Returns the normalized forward-slash source file path for a symbol, or null.</summary>
    /// <param name="symbol">The symbol whose declaring file path is requested.</param>
    /// <param name="compilation">The compilation owning the syntax trees.</param>
    /// <returns>The forward-slash file path, or null when unavailable.</returns>
    private static string? GetNormalizedSourcePath(ISymbol symbol, Compilation compilation)
    {
        var path = CodeMap.SourceFileOf(symbol, compilation);
        return string.IsNullOrEmpty(path) ? null : path!.Replace('\\', '/');
    }

    /// <summary>Returns true when a normalized path points to generated build output or a generated source file.</summary>
    /// <param name="normalizedPath">The forward-slash file path to inspect.</param>
    /// <returns>True for generated paths; otherwise false.</returns>
    private static bool IsGeneratedPath(string normalizedPath) =>
        normalizedPath.IndexOf("/obj/", StringComparison.OrdinalIgnoreCase) >= 0
        || normalizedPath.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) >= 0
        || normalizedPath.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
        || normalizedPath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);

    /// <summary>Collects all top-level concrete non-implicitly-declared classes in a namespace subtree.</summary>
    /// <param name="space">The namespace subtree to walk.</param>
    /// <param name="types">The list receiving collected type symbols.</param>
    private static void CollectTopLevelConcreteTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            if (member.ContainingType is null
                && !member.IsImplicitlyDeclared
                && member.DeclaringSyntaxReferences.Length > 0
                && member.TypeKind == TypeKind.Class
                && !member.IsAbstract)
            {
                types.Add(member);
            }
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTopLevelConcreteTypes(child, types);
        }
    }

    /// <summary>Metadata for one declared aggregate root in the compilation.</summary>
    private sealed class RootInfo
    {
        /// <summary>Initializes a new instance of the <see cref="RootInfo"/> class.</summary>
        /// <param name="symbol">The aggregate root symbol.</param>
        /// <param name="name">The singular root type name.</param>
        /// <param name="pluralName">The expected PascalCase plural folder name.</param>
        public RootInfo(INamedTypeSymbol symbol, string name, string pluralName)
        {
            Symbol = symbol;
            Name = name;
            PluralName = pluralName;
            NameWords = SplitPascalWords(name);
            PluralWords = SplitPascalWords(pluralName);
        }

        /// <summary>Gets the aggregate root symbol.</summary>
        public INamedTypeSymbol Symbol { get; }

        /// <summary>Gets the singular root type name.</summary>
        public string Name { get; }

        /// <summary>Gets the expected PascalCase plural folder name.</summary>
        public string PluralName { get; }

        /// <summary>Gets the PascalCase word tokens of <see cref="Name"/>.</summary>
        public List<string> NameWords { get; }

        /// <summary>Gets the PascalCase word tokens of <see cref="PluralName"/>.</summary>
        public List<string> PluralWords { get; }
    }
}
