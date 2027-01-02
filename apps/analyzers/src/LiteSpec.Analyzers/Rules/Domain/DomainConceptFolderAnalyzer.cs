using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1035: enforces recursive concept-folder organization under Domain.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainConceptFolderAnalyzer : LayerAnalyzer
{
    /// <summary>Fixed Domain subfolder names exempt from the 1-file concept folder rule.</summary>
    private static readonly HashSet<string> FixedFolderNames = new(StringComparer.Ordinal)
    {
        "Events",
        "Exceptions",
        "States",
        "Policies",
        "Services",
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1035);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to Domain; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>Registers symbol collection and the compilation-end action that inspects Domain folder structure.</summary>
    /// <param name="context">The compilation start analysis context.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var collected = new ConcurrentBag<(string NormalizedPath, INamedTypeSymbol Type)>();
        context.RegisterSymbolAction(symbolContext => CollectType(symbolContext, scope, collected), SymbolKind.NamedType);
        context.RegisterCompilationEndAction(endContext => Analyze(endContext, scope, collected));
    }

    /// <summary>Records top-level named types declared in hand-written Domain files.</summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    /// <param name="collected">Thread-safe bag collecting top-level type symbols with their normalized file paths.</param>
    private static void CollectType(
        SymbolAnalysisContext context,
        FileScope scope,
        ConcurrentBag<(string NormalizedPath, INamedTypeSymbol Type)> collected)
    {
        if (context.Symbol is not INamedTypeSymbol type || type.ContainingType is not null)
        {
            return;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var tree = reference.SyntaxTree;
            var path = tree.FilePath;
            if (string.IsNullOrEmpty(path)
                || path.Contains(".generated.", StringComparison.Ordinal)
                || !scope.AppliesTo(tree))
            {
                continue;
            }

            collected.Add((path.Replace('\\', '/'), type));
        }
    }

    /// <summary>Inspects all hand-written Domain folders for LS1035 violations.</summary>
    /// <param name="context">The compilation analysis context.</param>
    /// <param name="scope">The file scope gating this analyzer.</param>
    /// <param name="collected">All collected top-level Domain types.</param>
    private static void Analyze(
        CompilationAnalysisContext context,
        FileScope scope,
        ConcurrentBag<(string NormalizedPath, INamedTypeSymbol Type)> collected)
    {
        var filesByFolder = new Dictionary<string, Dictionary<string, List<INamedTypeSymbol>>>(StringComparer.Ordinal);
        var childFolders = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var domainRoots = new HashSet<string>(StringComparer.Ordinal);

        // Register every hand-written Domain syntax tree so files without top-level types are counted accurately.
        foreach (var tree in context.Compilation.SyntaxTrees)
        {
            var path = tree.FilePath;
            if (string.IsNullOrEmpty(path)
                || path.Contains(".generated.", StringComparison.Ordinal)
                || !scope.AppliesTo(tree))
            {
                continue;
            }

            var normalized = path.Replace('\\', '/');
            RegisterFile(normalized, filesByFolder, childFolders, domainRoots);
        }

        foreach (var (normalized, type) in collected)
        {
            var folder = FolderOf(normalized);
            if (folder is null || FindDomainRoot(folder) is null)
            {
                continue;
            }

            var fileMap = filesByFolder[folder];
            if (!fileMap.TryGetValue(normalized, out var types))
            {
                types = new List<INamedTypeSymbol>();
                fileMap.Add(normalized, types);
            }

            if (!types.Contains(type, SymbolEqualityComparer.Default))
            {
                types.Add(type);
            }
        }

        if (filesByFolder.Count == 0)
        {
            return;
        }

        var sortedFolders = filesByFolder.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        foreach (var folder in sortedFolders)
        {
            var fileMap = filesByFolder[folder];
            var folderName = LastSegment(folder);
            var isDomainRoot = domainRoots.Contains(folder);
            var allTypes = fileMap.Values.SelectMany(list => list).Distinct(SymbolEqualityComparer.Default).Cast<INamedTypeSymbol>().ToList();
            var rootsInFolder = allTypes.Where(Aggregates.IsRoot).ToList();
            var hasSubfolders = childFolders.TryGetValue(folder, out var children) && children.Count > 0;

            // (a) 1-file concept folder
            if (!isDomainRoot
                && !FixedFolderNames.Contains(folderName)
                && rootsInFolder.Count == 0
                && !hasSubfolders
                && fileMap.Count == 1)
            {
                var soleTypes = fileMap.Values.First();
                var primaryType = soleTypes.OrderBy(t => t.Name, StringComparer.Ordinal).FirstOrDefault();
                if (primaryType is not null)
                {
                    Report(
                        context,
                        primaryType,
                        $"Move single-file concept '{primaryType.Name}' beside its parent instead of keeping a 1-file folder '{folderName}'");
                }
            }

            var polymorphicUnions = allTypes
                .Where(IsPolymorphicValueObjectBase)
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .ToList();

            // (b) Polymorphic VO union flat beside an aggregate root
            if (rootsInFolder.Count > 0)
            {
                foreach (var union in polymorphicUnions)
                {
                    Report(
                        context,
                        union,
                        $"Move polymorphic value union '{union.Name}' into its own concept folder under '{folderName}'");
                }
            }
            // (c) Multiple distinct polymorphic VO unions flat in the same folder
            else if (polymorphicUnions.Count >= 2)
            {
                var names = string.Join(", ", polymorphicUnions.Select(u => u.Name));
                foreach (var extra in polymorphicUnions.Skip(1))
                {
                    Report(
                        context,
                        extra,
                        $"Folder '{folderName}' mixes multiple polymorphic value unions ({names}); place each union in its own concept subfolder");
                }
            }

            // (d) Indirect sub-VO sitting flat beside an aggregate root
            if (rootsInFolder.Count > 0)
            {
                CheckIndirectSubValueObjects(context, folder, rootsInFolder, allTypes, filesByFolder);
            }
        }
    }

    /// <summary>Registers a normalized Domain file path and its ancestor directories up to the owning <c>Domain</c> root.</summary>
    /// <param name="normalizedPath">The forward-slash file path.</param>
    /// <param name="filesByFolder">The folder-to-file index.</param>
    /// <param name="childFolders">The parent-to-child folder index.</param>
    /// <param name="domainRoots">The discovered <c>Domain</c> root paths.</param>
    private static void RegisterFile(
        string normalizedPath,
        Dictionary<string, Dictionary<string, List<INamedTypeSymbol>>> filesByFolder,
        Dictionary<string, HashSet<string>> childFolders,
        HashSet<string> domainRoots)
    {
        var folder = FolderOf(normalizedPath);
        if (folder is null)
        {
            return;
        }

        var domainRoot = FindDomainRoot(folder);
        if (domainRoot is null)
        {
            return;
        }

        domainRoots.Add(domainRoot);

        if (!filesByFolder.TryGetValue(folder, out var fileMap))
        {
            fileMap = new Dictionary<string, List<INamedTypeSymbol>>(StringComparer.Ordinal);
            filesByFolder.Add(folder, fileMap);
        }

        if (!fileMap.ContainsKey(normalizedPath))
        {
            fileMap.Add(normalizedPath, new List<INamedTypeSymbol>());
        }

        var current = folder;
        while (!current.Equals(domainRoot, StringComparison.Ordinal))
        {
            var parent = FolderOf(current);
            if (parent is null)
            {
                break;
            }

            if (!childFolders.TryGetValue(parent, out var children))
            {
                children = new HashSet<string>(StringComparer.Ordinal);
                childFolders.Add(parent, children);
            }

            children.Add(current);
            current = parent;
        }
    }

    /// <summary>Reports concrete value objects sitting beside an aggregate root when only referenced by other types in the aggregate.</summary>
    /// <param name="context">The compilation analysis context.</param>
    /// <param name="aggregateFolder">The aggregate root folder path.</param>
    /// <param name="roots">The aggregate root types declared in the folder.</param>
    /// <param name="folderTypes">All top-level types declared directly in the folder.</param>
    /// <param name="filesByFolder">All indexed Domain files grouped by folder.</param>
    private static void CheckIndirectSubValueObjects(
        CompilationAnalysisContext context,
        string aggregateFolder,
        List<INamedTypeSymbol> roots,
        List<INamedTypeSymbol> folderTypes,
        Dictionary<string, Dictionary<string, List<INamedTypeSymbol>>> filesByFolder)
    {
        var rootSet = new HashSet<INamedTypeSymbol>(roots.Select(r => r.OriginalDefinition), SymbolEqualityComparer.Default);
        var directRootRefs = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var root in roots)
        {
            CollectReferencedTypes(root, directRootRefs);
        }

        var aggregatePrefix = aggregateFolder + "/";
        var otherAggregateRefs = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var kvp in filesByFolder)
        {
            if (!kvp.Key.Equals(aggregateFolder, StringComparison.Ordinal)
                && !kvp.Key.StartsWith(aggregatePrefix, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var types in kvp.Value.Values)
            {
                foreach (var type in types)
                {
                    if (rootSet.Contains(type.OriginalDefinition))
                    {
                        continue;
                    }

                    CollectReferencedTypes(type, otherAggregateRefs, excludeSelf: type.OriginalDefinition);
                }
            }
        }

        var rootName = roots[0].Name;
        var candidates = folderTypes
            .Where(t => !t.IsAbstract
                && !rootSet.Contains(t.OriginalDefinition)
                && !Aggregates.IsEntity(t)
                && !ImplementsInterface(t, "IEntity")
                && !ImplementsInterface(t, "IDomainState")
                && ImplementsInterface(t, "IValueObject")
                && !IsDerivedFromPolymorphicValueObject(t))
            .OrderBy(t => t.Name, StringComparer.Ordinal);

        foreach (var candidate in candidates)
        {
            var def = candidate.OriginalDefinition;
            if (!directRootRefs.Contains(def) && otherAggregateRefs.Contains(def))
            {
                Report(
                    context,
                    candidate,
                    $"'{candidate.Name}' is not directly referenced by '{rootName}'; group it with its owning concept inside a concept subfolder");
            }
        }
    }

    /// <summary>Collects all named type definitions referenced on a type's properties, fields, constructors, and methods.</summary>
    /// <param name="type">The type symbol to inspect.</param>
    /// <param name="target">The destination set of referenced type definitions.</param>
    /// <param name="excludeSelf">Optional self definition to omit from the result.</param>
    private static void CollectReferencedTypes(
        INamedTypeSymbol type,
        HashSet<INamedTypeSymbol> target,
        INamedTypeSymbol? excludeSelf = null)
    {
        foreach (var member in type.GetMembers())
        {
            if (member.IsImplicitlyDeclared)
            {
                continue;
            }

            switch (member)
            {
                case IPropertySymbol property:
                    AddUnwrapped(property.Type, target, excludeSelf);
                    break;
                case IFieldSymbol field:
                    AddUnwrapped(field.Type, target, excludeSelf);
                    break;
                case IMethodSymbol method when method.MethodKind is MethodKind.Ordinary or MethodKind.Constructor:
                    if (method.MethodKind == MethodKind.Ordinary)
                    {
                        AddUnwrapped(method.ReturnType, target, excludeSelf);
                    }

                    foreach (var parameter in method.Parameters)
                    {
                        AddUnwrapped(parameter.Type, target, excludeSelf);
                    }

                    break;
            }
        }
    }

    /// <summary>Unwraps arrays, nullables, and generic arguments, adding every named type definition to <paramref name="target"/>.</summary>
    /// <param name="type">The type symbol to unwrap.</param>
    /// <param name="target">The destination set of referenced type definitions.</param>
    /// <param name="excludeSelf">Optional self definition to omit from the result.</param>
    private static void AddUnwrapped(
        ITypeSymbol type,
        HashSet<INamedTypeSymbol> target,
        INamedTypeSymbol? excludeSelf)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                AddUnwrapped(array.ElementType, target, excludeSelf);
                break;
            case INamedTypeSymbol named:
                var def = named.OriginalDefinition;
                if (def.SpecialType == SpecialType.System_Nullable_T && named.TypeArguments.Length == 1)
                {
                    AddUnwrapped(named.TypeArguments[0], target, excludeSelf);
                    break;
                }

                if (excludeSelf is null || !SymbolEqualityComparer.Default.Equals(def, excludeSelf))
                {
                    target.Add(def);
                }

                foreach (var arg in named.TypeArguments)
                {
                    AddUnwrapped(arg, target, excludeSelf);
                }

                break;
        }
    }

    /// <summary>Returns the parent directory of a normalized forward-slash path, or null when none exists.</summary>
    /// <param name="normalizedPath">The forward-slash path.</param>
    /// <returns>The parent directory path, or null.</returns>
    private static string? FolderOf(string normalizedPath)
    {
        var lastSlash = normalizedPath.LastIndexOf('/');
        return lastSlash > 0 ? normalizedPath.Substring(0, lastSlash) : null;
    }

    /// <summary>Returns the normalized path of the owning <c>Domain</c> folder, or null when the folder is not inside one.</summary>
    /// <param name="folder">The normalized forward-slash directory path.</param>
    /// <returns>The <c>Domain</c> root path, or null.</returns>
    private static string? FindDomainRoot(string folder)
    {
        var segments = folder.Split('/');
        for (var i = segments.Length - 1; i >= 0; i--)
        {
            if (segments[i].Equals("Domain", StringComparison.Ordinal))
            {
                return string.Join("/", segments, 0, i + 1);
            }
        }

        return null;
    }

    /// <summary>Returns the final path segment of a normalized folder path.</summary>
    /// <param name="folder">The normalized forward-slash directory path.</param>
    /// <returns>The folder name.</returns>
    private static string LastSegment(string folder)
    {
        var index = folder.LastIndexOf('/');
        return index >= 0 ? folder.Substring(index + 1) : folder;
    }

    /// <summary>Returns true when the type is an abstract record implementing <c>IValueObject</c> and not <c>IDomainState</c>.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when it is a polymorphic value object union base; otherwise false.</returns>
    private static bool IsPolymorphicValueObjectBase(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && type.IsRecord
        && type.IsAbstract
        && ImplementsInterface(type, "IValueObject")
        && !ImplementsInterface(type, "IDomainState");

    /// <summary>Returns true when the type derives from an abstract record implementing <c>IValueObject</c> and not <c>IDomainState</c>.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a case of a polymorphic value object union; otherwise false.</returns>
    private static bool IsDerivedFromPolymorphicValueObject(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (IsPolymorphicValueObjectBase(current))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements the named interface; otherwise false.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="interfaceName">The simple interface name.</param>
    /// <returns>True when implemented; otherwise false.</returns>
    private static bool ImplementsInterface(INamedTypeSymbol type, string interfaceName)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals(interfaceName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports LS1035 at the first source location of <paramref name="type"/>.</summary>
    /// <param name="context">The compilation analysis context.</param>
    /// <param name="type">The offending type symbol.</param>
    /// <param name="message">The concrete organization message.</param>
    private static void Report(CompilationAnalysisContext context, INamedTypeSymbol type, string message)
    {
        foreach (var location in type.Locations)
        {
            if (location.IsInSource)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1035, location, message));
                return;
            }
        }
    }
}
