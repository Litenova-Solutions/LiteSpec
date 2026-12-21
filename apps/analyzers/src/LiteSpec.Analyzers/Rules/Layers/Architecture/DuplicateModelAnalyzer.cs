using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>LS2026: two homes of one module declare no data model class or record with the same name and members.</summary>
/// <follows>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DuplicateModelAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2026);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the duplicate model analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterCompilationEndAction(c => Analyze(c, scope, map));
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void Analyze(CompilationAnalysisContext context, FileScope scope, CodeMap map)
    {
        var models = new List<INamedTypeSymbol>();
        CollectTypes(context.Compilation.Assembly.GlobalNamespace, models);

        var groups = new Dictionary<string, List<UseCaseModel>>(StringComparer.Ordinal);
        foreach (var model in models)
        {
            if (!IsDataModel(model, scope, map, out var home))
            {
                continue;
            }

            var key = KeyOf(model, map);
            if (!groups.TryGetValue(key, out var group))
            {
                group = new List<UseCaseModel>();
                groups[key] = group;
            }

            group.Add(new UseCaseModel(model, FirstSourceFile(model)!, home));
        }

        foreach (var group in groups.Values)
        {
            if (group.Count < 2)
            {
                continue;
            }

            group.Sort(static (left, right) =>
            {
                var files = string.Compare(left.File, right.File, StringComparison.Ordinal);
                return files != 0
                    ? files
                    : left.Model.Locations[0].SourceSpan.Start.CompareTo(right.Model.Locations[0].SourceSpan.Start);
            });

            var keeper = group[0];
            var fix = FixOf(keeper.Model, map, context.Compilation);
            for (var index = 1; index < group.Count; index++)
            {
                var duplicate = group[index];
                if (duplicate.Home.Equals(keeper.Home, StringComparison.Ordinal))
                {
                    continue;
                }

                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2026,
                    duplicate.Model.Locations[0],
                    duplicate.Model.Name,
                    CodeMap.FolderName(duplicate.Home),
                    CodeMap.FolderName(keeper.Home),
                    fix));
            }
        }
    }

    /// <summary>Returns the fix clause: the shared value when one matches, or the aggregate folder.</summary>
    /// <param name="keeper">The first declaration of the duplicated model.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The fix clause of the diagnostic message.</returns>
    private static string FixOf(INamedTypeSymbol keeper, CodeMap map, Compilation compilation)
    {
        if (SharedValueOf(keeper, map, compilation) is string shared)
        {
            return "; reference the shared value '" + shared + "' instead";
        }

        return "; declare it once beside the aggregate instead";
    }

    /// <summary>Returns the shared value matching the model, or null when none does.</summary>
    /// <param name="keeper">The first declaration of the duplicated model.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The shared value display name, or null when none matches.</returns>
    private static string? SharedValueOf(INamedTypeSymbol keeper, CodeMap map, Compilation compilation)
    {
        var signature = SignatureOf(keeper);
        var candidates = new List<INamedTypeSymbol>();
        CollectTypes(compilation.Assembly.GlobalNamespace, candidates);
        foreach (var candidate in candidates)
        {
            if (candidate.Name.Equals(keeper.Name, StringComparison.Ordinal)
                && !SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, keeper.OriginalDefinition)
                && SignatureOf(candidate).Equals(signature, StringComparison.Ordinal)
                && FirstSourceFile(candidate) is string file
                && map.ModuleOf(file) is null
                && map.LayerOf(file) == ArchitectureLayer.Domain)
            {
                return candidate.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            }
        }

        foreach (var reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is not IAssemblySymbol assembly
                || !IsKernelAssembly(assembly.Name))
            {
                continue;
            }

            var matches = new List<INamedTypeSymbol>();
            CollectByName(assembly.GlobalNamespace, keeper.Name, matches);
            foreach (var match in matches)
            {
                if (SignatureOf(match).Equals(signature, StringComparison.Ordinal))
                {
                    return match.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                }
            }
        }

        return null;
    }

    /// <summary>Returns true when the type is a data model class or record in a message, DTO, value or use case folder; otherwise false.</summary>
    /// <param name="model">The type under inspection.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="home">The home key holding the model: its use case, aggregate or folder.</param>
    /// <returns>True when the model is a duplicate candidate.</returns>
    private static bool IsDataModel(INamedTypeSymbol model, FileScope scope, CodeMap map, out string home)
    {
        home = string.Empty;
        if (model.TypeKind != TypeKind.Class || model.IsImplicitlyDeclared || model.DeclaringSyntaxReferences.Length == 0)
        {
            return false;
        }

        if (!scope.AppliesTo(model) || FirstSourceFile(model) is not string file)
        {
            return false;
        }

        var kind = KindReader.KindOf(model, KindContext.Empty, ProjectOf(map.LayerOf(file), scope.AssemblyName));
        var useCase = map.UseCaseOf(file);
        if (useCase is not null && kind is null)
        {
            home = NormalizeHome(useCase);
            return true;
        }

        if (kind is not (CodeKind.InputPart or CodeKind.OutputPart or CodeKind.TransportPart or CodeKind.AggregatePart))
        {
            return false;
        }

        home = useCase is not null ? NormalizeHome(useCase) : map.AggregateOf(file) ?? FolderPathOf(file);
        return true;
    }

    /// <summary>Returns the project name the kind reader checks the symbol against, from its layer.</summary>
    /// <param name="layer">The architecture layer of the file declaring the model.</param>
    /// <param name="assemblyName">The assembly name that names the module or modules project.</param>
    /// <returns>The project name.</returns>
    private static string ProjectOf(ArchitectureLayer layer, string assemblyName) =>
        layer switch
        {
            ArchitectureLayer.Domain => "Domain",
            ArchitectureLayer.Application => "Application",
            ArchitectureLayer.Ports => "Ports",
            ArchitectureLayer.Infrastructure => "Infrastructure",
            ArchitectureLayer.WebApi => "WebApi",
            ArchitectureLayer.Worker => "Worker",
            ArchitectureLayer.Mcp => "Mcp",
            ArchitectureLayer.ReadModels => "ReadModels",
            ArchitectureLayer.Test => "Test",
            _ => assemblyName,
        };

    /// <summary>Returns the home key without a trailing message, DTO or value part folder, so parts of one use case share one home.</summary>
    /// <param name="home">The home key holding the model.</param>
    /// <returns>The normalized home key.</returns>
    private static string NormalizeHome(string home)
    {
        var slash = home.LastIndexOf('/');
        if (slash < 0)
        {
            return home;
        }

        var last = home.Substring(slash + 1);
        return last is "Inputs" or "Outputs" or "Requests" or "Responses" or "Models" or "Values"
            ? home.Substring(0, slash)
            : home;
    }

    /// <summary>Returns the folder path holding the file.</summary>
    /// <param name="file">The source file path.</param>
    /// <returns>The folder path, or the file path when it holds no folder.</returns>
    private static string FolderPathOf(string file)
    {
        var normalized = file.Replace('\\', '/');
        var slash = normalized.LastIndexOf('/');
        return slash < 0 ? normalized : normalized.Substring(0, slash);
    }

    /// <summary>Returns the group key: the module, the simple name and the member signature.</summary>
    /// <param name="model">The type under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <returns>The group key.</returns>
    private static string KeyOf(INamedTypeSymbol model, CodeMap map)
    {
        var file = FirstSourceFile(model);
        var module = file is null ? string.Empty : map.ModuleOf(file) ?? string.Empty;
        return module + "|" + model.Name + "|" + SignatureOf(model);
    }

    /// <summary>Returns the member signature: the sorted instance properties and fields with their types.</summary>
    /// <param name="model">The type under inspection.</param>
    /// <returns>The member signature.</returns>
    private static string SignatureOf(INamedTypeSymbol model)
    {
        var members = new List<string>();
        foreach (var member in model.GetMembers())
        {
            if (member.IsStatic)
            {
                continue;
            }

            if (member is IPropertySymbol property && !property.IsIndexer)
            {
                // A positional property is implicitly declared, and it is the member
                // that matters; EqualityContract is identical on every record class.
                if (!property.IsImplicitlyDeclared || !property.Name.Equals("EqualityContract", StringComparison.Ordinal))
                {
                    members.Add("P:" + property.Name + ":" + property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
                }
            }
            else if (member is IFieldSymbol field && !field.IsImplicitlyDeclared)
            {
                members.Add("F:" + field.Name + ":" + field.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
            }
        }

        members.Sort(StringComparer.Ordinal);
        return string.Join(";", members);
    }

    /// <summary>Collects the types.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectTypes(INamespaceSymbol space, List<INamedTypeSymbol> types)
    {
        foreach (var member in space.GetTypeMembers())
        {
            CollectType(member, types);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectTypes(child, types);
        }
    }

    /// <summary>Collects the type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="types">The types collected so far, in discovery order.</param>
    private static void CollectType(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        types.Add(type);
        foreach (var nested in type.GetTypeMembers())
        {
            CollectType(nested, types);
        }
    }

    /// <summary>Collects the types with the simple name.</summary>
    /// <param name="space">The namespace that contains the types under inspection.</param>
    /// <param name="name">The simple name to match.</param>
    /// <param name="matches">The matches collected so far, in discovery order.</param>
    private static void CollectByName(INamespaceSymbol space, string name, List<INamedTypeSymbol> matches)
    {
        foreach (var member in space.GetTypeMembers(name))
        {
            matches.Add(member);
        }

        foreach (var child in space.GetNamespaceMembers())
        {
            CollectByName(child, name, matches);
        }
    }

    /// <summary>Returns true when the assembly is the business kernel; otherwise false.</summary>
    /// <param name="assemblyName">The assembly name.</param>
    /// <returns>True when the assembly is the kernel.</returns>
    private static bool IsKernelAssembly(string assemblyName) =>
        assemblyName.Equals("Kernel", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal)
        || assemblyName.Equals("Kernel", StringComparison.Ordinal)
        || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal);

    /// <summary>Returns the first source file declaring the type, or null for metadata.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The source file path, or null when the type comes from metadata.</returns>
    private static string? FirstSourceFile(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (!string.IsNullOrEmpty(reference.SyntaxTree.FilePath))
            {
                return reference.SyntaxTree.FilePath;
            }
        }

        return null;
    }

    /// <summary>One data model declared in a message, DTO, value or use case folder: its symbol, file and home key.</summary>
    private sealed class UseCaseModel
    {
        /// <summary>Initializes a new instance of the <see cref="UseCaseModel"/> class.</summary>
        /// <param name="model">The model symbol.</param>
        /// <param name="file">The source file declaring the model.</param>
        /// <param name="home">The home key holding the file.</param>
        public UseCaseModel(INamedTypeSymbol model, string file, string home)
        {
            Model = model;
            File = file;
            Home = home;
        }

        /// <summary>Gets the model symbol.</summary>
        public INamedTypeSymbol Model { get; }

        /// <summary>Gets the source file declaring the model.</summary>
        public string File { get; }

        /// <summary>Gets the home key holding the file.</summary>
        public string Home { get; }
    }
}
