using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1023: every Domain service class in Domain/Services/ ends in DomainService with no stacked ServiceDomainService suffix, is sealed and not static, holds no mutable instance state, injects no repository, port, or outer-layer dependency, takes at most three constructor dependencies, declares at most three public methods and 150 executable lines; no type outside Domain/Services/ ends in DomainService.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DomainServiceAnalyzer : LayerAnalyzer
{
    /// <summary>The folder holding every Domain service of a module.</summary>
    private const string ServicesFolder = "/Domain/Services/";

    /// <summary>The suffix every Domain service class carries.</summary>
    private const string ServiceSuffix = "DomainService";

    /// <summary>The stacked suffix no Domain service class may carry.</summary>
    private const string StackedSuffix = "ServiceDomainService";

    /// <summary>The most constructor dependencies a Domain service takes.</summary>
    private const int MaxDependencies = 3;

    /// <summary>The most executable lines a Domain service holds.</summary>
    private const int MaxExecutableLines = 150;

    /// <summary>The most public methods a Domain service declares.</summary>
    private const int MaxPublicMethods = 3;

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

        var fragments = new List<string>();

        if (!type.Name.EndsWith(ServiceSuffix, StringComparison.Ordinal))
        {
            fragments.Add("is a Domain service class and must end in 'DomainService'");
        }

        if (type.Name.EndsWith(StackedSuffix, StringComparison.Ordinal))
        {
            fragments.Add("has the stacked suffix 'ServiceDomainService'");
        }

        if (!type.IsSealed)
        {
            fragments.Add("must be sealed");
        }

        if (type.IsStatic)
        {
            fragments.Add("must not be static");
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

        var reported = new HashSet<string>(StringComparer.Ordinal);
        var dependencies = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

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
                dependencies.Add(UnwrappedDependency(parameter.Type));

                if (ForbiddenDependencyFragment(parameter.Type, scope, compilation) is { } fragment
                    && reported.Add(fragment))
                {
                    fragments.Add(fragment);
                }
            }
        }

        if (dependencies.Count > MaxDependencies)
        {
            fragments.Add($"injects {dependencies.Count} constructor dependencies; a Domain service takes at most {MaxDependencies}");
        }

        var publicMethods = 0;

        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method
                && method.MethodKind == MethodKind.Ordinary
                && method.DeclaredAccessibility == Accessibility.Public
                && !method.IsImplicitlyDeclared)
            {
                publicMethods++;
            }
        }

        if (publicMethods > MaxPublicMethods)
        {
            fragments.Add($"declares {publicMethods} public methods; a Domain service takes at most {MaxPublicMethods}");
        }

        var executableLines = CountExecutableLines(type);

        if (executableLines > MaxExecutableLines)
        {
            fragments.Add($"holds {executableLines} executable lines; a Domain service takes at most {MaxExecutableLines}");
        }

        if (fragments.Count > 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS1023, type.Locations[0], type.Name, string.Join("; ", fragments)));
        }
    }

    /// <summary>Returns the fragment naming the forbidden dependency a constructor parameter type carries, or null when the type is allowed.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <param name="scope">Whether the rule applies to each file, and the layer reader for each declared type.</param>
    /// <param name="compilation">The compilation whose product prefix identifies referenced rulebook assemblies.</param>
    /// <returns>The fragment that no Domain service may inject, or null when every part of the type is allowed.</returns>
    private static string? ForbiddenDependencyFragment(ITypeSymbol type, FileScope scope, Compilation compilation)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return ForbiddenDependencyFragment(array.ElementType, scope, compilation);
            case INamedTypeSymbol named:
                if (RepositoryDependencyName(named) is { } repository)
                {
                    return $"injects repository dependency '{repository}'";
                }

                if (PortDependencyName(named, compilation) is { } port)
                {
                    return $"injects port dependency '{port}'";
                }

                foreach (var argument in named.TypeArguments)
                {
                    if (ForbiddenDependencyFragment(argument, scope, compilation) is { } dependency)
                    {
                        return dependency;
                    }
                }

                return IsAllowedDependency(named, scope, compilation)
                    ? null
                    : $"injects outer-layer dependency '{named.Name}'";
            default:
                return null;
        }
    }

    /// <summary>Returns the name of the repository interface the dependency type is or implements, or null when it carries none.</summary>
    /// <param name="type">The dependency type under inspection.</param>
    /// <returns>The simple name of the repository interface, or null.</returns>
    private static string? RepositoryDependencyName(INamedTypeSymbol type)
    {
        if (IsRepositoryInterface(type.OriginalDefinition))
        {
            return type.Name;
        }

        foreach (var face in type.AllInterfaces)
        {
            if (IsRepositoryInterface(face.OriginalDefinition))
            {
                return face.OriginalDefinition.Name;
            }
        }

        return null;
    }

    /// <summary>Returns true when the type is an interface named I followed by a stem ending in Repository; otherwise false.</summary>
    /// <param name="type">The interface under inspection.</param>
    /// <returns>True for a repository interface.</returns>
    private static bool IsRepositoryInterface(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Interface
        && type.Name.StartsWith("I", StringComparison.Ordinal)
        && type.Name.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>Returns the name of the port interface the dependency type is or implements, or null when it carries none.</summary>
    /// <param name="type">The dependency type under inspection.</param>
    /// <param name="compilation">The compilation whose source files place each declared type.</param>
    /// <returns>The simple name of the port interface, or null.</returns>
    private static string? PortDependencyName(INamedTypeSymbol type, Compilation compilation)
    {
        if (IsPortDeclared(type, compilation))
        {
            return type.Name;
        }

        foreach (var face in type.AllInterfaces)
        {
            if (IsPortDeclared(face, compilation))
            {
                return face.OriginalDefinition.Name;
            }
        }

        return null;
    }

    /// <summary>Returns true when the type is declared in a Ports folder or, for a referenced type, in a Ports namespace; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose source files place each declared type.</param>
    /// <returns>True for a type declared under Ports.</returns>
    private static bool IsPortDeclared(INamedTypeSymbol type, Compilation compilation)
    {
        if (CodeMap.SourceFileOf(type, compilation) is string declared)
        {
            var unified = declared.Replace('\\', '/');
            return unified.StartsWith("Ports/", StringComparison.Ordinal)
                || unified.IndexOf("/Ports/", StringComparison.Ordinal) >= 0;
        }

        var space = type.ContainingNamespace?.ToDisplayString() ?? string.Empty;

        foreach (var segment in space.Split('.'))
        {
            if (segment.Equals("Ports", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the dependency type with array wrappers removed.</summary>
    /// <param name="type">The parameter type under inspection.</param>
    /// <returns>The element type of an array parameter, or the parameter type itself.</returns>
    private static ITypeSymbol UnwrappedDependency(ITypeSymbol type) =>
        type is IArrayTypeSymbol array ? UnwrappedDependency(array.ElementType) : type;

    /// <summary>Counts the executable lines of the type: the distinct source lines its statements, expression bodies, and initializers span, summed across declarations.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The count of executable lines.</returns>
    private static int CountExecutableLines(INamedTypeSymbol type)
    {
        var count = 0;

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax declaration)
            {
                continue;
            }

            var text = declaration.SyntaxTree.GetText();
            var lines = new HashSet<int>();

            foreach (var node in declaration.DescendantNodes())
            {
                SyntaxNode? counted = null;

                if (node is StatementSyntax statement)
                {
                    counted = statement;
                }
                else if (node is ArrowExpressionClauseSyntax arrow)
                {
                    counted = arrow.Expression;
                }
                else if (node is EqualsValueClauseSyntax initializer)
                {
                    counted = initializer.Value;
                }

                if (counted is null)
                {
                    continue;
                }

                var span = counted.Span;
                var start = text.Lines.GetLineFromPosition(span.Start).LineNumber;
                var end = text.Lines.GetLineFromPosition(span.End).LineNumber;

                for (var line = start; line <= end; line++)
                {
                    lines.Add(line);
                }
            }

            count += lines.Count;
        }

        return count;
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
                || layer == ArchitectureLayer.RulebookSet;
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
