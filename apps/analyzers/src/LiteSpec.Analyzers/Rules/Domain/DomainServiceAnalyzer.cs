using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1023: every Domain service class in Domain/Services/ ends in DomainService, is sealed, holds no mutable instance state, and injects no outer-layer dependency; no type outside Domain/Services/ ends in DomainService.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainServiceAnalyzer : LayerAnalyzer
{
    /// <summary>The folder holding every Domain service of a module.</summary>
    private const string ServicesFolder = "/Domain/Services/";

    /// <summary>The folder holding the input and output records of one Domain service.</summary>
    private const string ModelsFolder = "/Models/";

    /// <summary>The suffix every Domain service class carries.</summary>
    private const string ServiceSuffix = "DomainService";

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1023);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the domain service analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var compilation = context.Compilation;
        context.RegisterSymbolAction(c => Analyze(c, scope, compilation), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the named type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="compilation">The compilation whose source files place each type.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope, Compilation compilation)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.ContainingType is not null || type.IsImplicitlyDeclared)
        {
            return;
        }

        if (!scope.AppliesTo(type))
        {
            return;
        }

        var file = CodeMap.SourceFileOf(type, compilation);
        if (file is null || file.Length == 0)
        {
            return;
        }

        var unified = file.Replace('\\', '/');
        if (unified.IndexOf(ServicesFolder, StringComparison.Ordinal) >= 0)
        {
            AnalyzeServiceFile(context, type, unified, scope, compilation);
        }
        else if (type.Name.EndsWith(ServiceSuffix, StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1023, type.Locations[0], type.Name, "ends in 'DomainService' and must live in 'Domain/Services/'"));
        }
    }

    /// <summary>Analyzes a type declared in a module Domain Services folder.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="file">The declaring file path with forward slashes.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="compilation">The compilation whose product prefix identifies referenced rulebook assemblies.</param>
    private static void AnalyzeServiceFile(SymbolAnalysisContext context, INamedTypeSymbol type, string file, FileScope scope, Compilation compilation)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return;
        }

        // Service-only input and output records live in a Models folder below the service
        // and keep their own names.
        var rest = file.Substring(file.IndexOf(ServicesFolder, StringComparison.Ordinal) + ServicesFolder.Length);
        if (rest.StartsWith("Models/", StringComparison.Ordinal)
            || rest.IndexOf(ModelsFolder, StringComparison.Ordinal) >= 0)
        {
            return;
        }

        var fragments = new List<string>();

        if (!type.Name.EndsWith(ServiceSuffix, StringComparison.Ordinal))
        {
            fragments.Add("is a Domain service class and must end in 'DomainService'");
        }

        if (!type.IsSealed)
        {
            fragments.Add("must be sealed");
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol field
                && !field.IsStatic
                && !field.IsConst
                && !field.IsReadOnly
                && field.AssociatedSymbol is null)
            {
                fragments.Add($"holds mutable field '{field.Name}'");
            }
            else if (member is IPropertySymbol property
                && !property.IsStatic
                && !property.IsIndexer
                && property.SetMethod is not null
                && !property.SetMethod.IsInitOnly)
            {
                fragments.Add($"exposes mutable property '{property.Name}'");
            }
        }

        var injected = new HashSet<string>(StringComparer.Ordinal);

        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol constructor
                || constructor.MethodKind != MethodKind.Constructor
                || constructor.IsStatic)
            {
                continue;
            }

            foreach (var parameter in constructor.Parameters)
            {
                if (OuterLayerDependencyName(parameter.Type, scope, compilation) is { } dependency
                    && injected.Add(dependency))
                {
                    fragments.Add($"injects outer-layer dependency '{dependency}'");
                }
            }
        }

        if (fragments.Count > 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1023, type.Locations[0], type.Name, string.Join("; ", fragments)));
        }
    }

    /// <summary>Returns the name of the outer-layer dependency a constructor parameter type carries, or null when the type is allowed.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <param name="scope">Whether the rule applies to each file, and the layer reader for each declared type.</param>
    /// <param name="compilation">The compilation whose product prefix identifies referenced rulebook assemblies.</param>
    /// <returns>The simple name of the type that no Domain service may inject, or null when every part of the type is allowed.</returns>
    private static string? OuterLayerDependencyName(ITypeSymbol type, FileScope scope, Compilation compilation)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return OuterLayerDependencyName(array.ElementType, scope, compilation);
            case INamedTypeSymbol named:
                foreach (var argument in named.TypeArguments)
                {
                    if (OuterLayerDependencyName(argument, scope, compilation) is { } dependency)
                    {
                        return dependency;
                    }
                }

                return IsAllowedDependency(named, scope, compilation) ? null : named.Name;
            default:
                return null;
        }
    }

    /// <summary>Returns true when a Domain service may depend on the type; otherwise false.</summary>
    /// <param name="type">The dependency type under inspection.</param>
    /// <param name="scope">The layer reader for each type declared in source.</param>
    /// <param name="compilation">The compilation whose product prefix identifies referenced rulebook assemblies.</param>
    /// <returns>True when the type is declared in Domain, in the Kernel, in a Rulebook model, or in the base class library; otherwise false.</returns>
    private static bool IsAllowedDependency(INamedTypeSymbol type, FileScope scope, Compilation compilation)
    {
        if (type.DeclaringSyntaxReferences.Length > 0)
        {
            var layer = scope.LayerOf(type);
            return layer == ArchitectureLayer.Domain
                || layer == ArchitectureLayer.RulebookSet
                || layer == ArchitectureLayer.None
                || layer == ArchitectureLayer.Unknown;
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;

        if (space.StartsWith("System", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var segment in space.Split('.'))
        {
            if (segment.Equals("Domain", StringComparison.Ordinal)
                || segment.Equals("Kernel", StringComparison.Ordinal)
                || segment.Equals("Rulebooks", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return IsPureRulebookAssembly(type.ContainingAssembly, compilation);
    }

    /// <summary>Returns true when a referenced product assembly is a pure Domain rulebook model with no outer-layer framework references; otherwise false.</summary>
    /// <param name="assembly">The assembly declaring the dependency type.</param>
    /// <param name="compilation">The compilation whose product prefix must match.</param>
    /// <returns>True for a pure same-product rulebook model assembly.</returns>
    private static bool IsPureRulebookAssembly(IAssemblySymbol? assembly, Compilation compilation)
    {
        if (assembly is null)
        {
            return false;
        }

        var name = assembly.Name;
        var current = compilation.AssemblyName ?? string.Empty;
        var dot = current.IndexOf('.');
        if (dot <= 0)
        {
            return false;
        }

        var product = current.Substring(0, dot + 1);
        if (!name.StartsWith(product, StringComparison.Ordinal) || !Rulebooks.IsModelProject(name))
        {
            return false;
        }

        if (name.EndsWith(".Platform", StringComparison.Ordinal)
            || name.EndsWith(".WebApi", StringComparison.Ordinal)
            || name.EndsWith(".Worker", StringComparison.Ordinal)
            || name.EndsWith(".Mcp", StringComparison.Ordinal)
            || name.EndsWith(".Api", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var module in assembly.Modules)
        {
            foreach (var referenced in module.ReferencedAssemblySymbols)
            {
                var refName = referenced.Name;
                if (refName.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
                    || refName.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                    || refName.StartsWith("Marten", StringComparison.Ordinal)
                    || refName.StartsWith("LiteBus", StringComparison.Ordinal)
                    || refName.EndsWith(".Platform", StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
