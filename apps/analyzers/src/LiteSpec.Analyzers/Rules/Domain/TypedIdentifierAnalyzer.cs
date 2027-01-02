using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1012: an aggregate identity is a readonly record struct wrapping one Guid, implementing ITypedId and ISpanParsable, with static New() and From(Guid) factories, a private constructor, a Guid.Empty guard, and no implicit conversion. Typed identifiers declared in a Contracts assembly or folder are checked here as well, because the file classification places Contracts in Application.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypedIdentifierAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1012);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the typed identifier analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var guid = context.Compilation.GetTypeByMetadataName("System.Guid");
        var spanParsable = context.Compilation.GetTypeByMetadataName("System.ISpanParsable`1");
        IFieldSymbol? empty = null;

        foreach (var member in guid?.GetMembers("Empty") ?? [])
        {
            if (member is IFieldSymbol field)
            {
                empty = field;
                break;
            }
        }

        var reported = new ConcurrentDictionary<ISymbol, byte>(SymbolEqualityComparer.Default);
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var compilation = context.Compilation;
        context.RegisterSymbolAction(
            symbol => Analyze(symbol, scope, guid, spanParsable, empty, compilation, reported), SymbolKind.NamedType);
    }

    /// <summary>Analyzes one named type declared in Domain.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="guid">The guid supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="spanParsable">The ISpanParsable contract definition, or null when the compilation does not provide it.</param>
    /// <param name="empty">The Guid.Empty field, or null when the compilation does not provide it.</param>
    /// <param name="compilation">The compilation whose semantic models resolve each guard.</param>
    /// <param name="reported">The identity types already reported, so one type draws one finding.</param>
    private static void Analyze(
        SymbolAnalysisContext context,
        FileScope scope,
        INamedTypeSymbol? guid,
        INamedTypeSymbol? spanParsable,
        IFieldSymbol? empty,
        Compilation compilation,
        ConcurrentDictionary<ISymbol, byte> reported)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        var isKernel = IsKernelAssembly(scope.AssemblyName) || IsDeclaredInKernel(type);
        if (!scope.AppliesTo(context.Symbol) && !IsContractsSymbol(scope, type) && !isKernel)
        {
            return;
        }
        if (type.DeclaringSyntaxReferences.Length == 0)
        {
            return;
        }

        if (type.TypeKind == TypeKind.Struct && type.Name.EndsWith("Id", StringComparison.Ordinal)
            && !IsWellFormedIdentifier(type, guid, spanParsable, empty, compilation))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1012, type.Locations[0], type.Name));
        }

        AnalyzeTypeArgument(context, type, guid, spanParsable, empty, compilation, reported);
    }

    /// <summary>Analyzes the identity type argument of an aggregate root or entity base.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="guid">The guid supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="spanParsable">The ISpanParsable contract definition, or null when the compilation does not provide it.</param>
    /// <param name="empty">The Guid.Empty field, or null when the compilation does not provide it.</param>
    /// <param name="compilation">The compilation whose semantic models resolve each guard.</param>
    /// <param name="reported">The identity types already reported, so one type draws one finding.</param>
    private static void AnalyzeTypeArgument(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        INamedTypeSymbol? guid,
        INamedTypeSymbol? spanParsable,
        IFieldSymbol? empty,
        Compilation compilation,
        ConcurrentDictionary<ISymbol, byte> reported)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return;
        }

        var baseType = type.BaseType;
        if (baseType == null || baseType.TypeArguments.Length != 1)
        {
            return;
        }

        var definition = baseType.OriginalDefinition;
        if (definition.TypeKind != TypeKind.Class
            || definition.Arity != 1
            || (definition.Name != "AggregateRoot" && definition.Name != "Entity"))
        {
            return;
        }

        var identity = baseType.TypeArguments[0];
        if (guid != null && SymbolEqualityComparer.Default.Equals(identity, guid))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1012, BaseTypeLocation(type), "Guid"));
            return;
        }

        if (identity is INamedTypeSymbol identityType
            && identityType.DeclaringSyntaxReferences.Length != 0
            && (identityType.TypeKind != TypeKind.Struct || !identityType.Name.EndsWith("Id", StringComparison.Ordinal))
            && !IsWellFormedIdentifier(identityType, guid, spanParsable, empty, compilation)
            && reported.TryAdd(identityType, 0))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1012, identityType.Locations[0], identityType.Name));
        }
    }

    /// <summary>Returns true when the declaration sits in a Contracts assembly or Contracts file; otherwise false.</summary>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a Contracts declaration, which the file classification otherwise places in Application.</returns>
    private static bool IsContractsSymbol(FileScope scope, INamedTypeSymbol type)
    {
        if (CodeMap.IsContractsAssembly(scope.AssemblyName))
        {
            return true;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (CodeMap.IsContracts(reference.SyntaxTree.FilePath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the assembly is a Kernel project; otherwise false.</summary>
    /// <param name="assemblyName">The compilation assembly name.</param>
    /// <returns>True for a Kernel assembly.</returns>
    private static bool IsKernelAssembly(string? assemblyName) =>
        !string.IsNullOrEmpty(assemblyName)
        && (assemblyName!.Equals("Kernel", StringComparison.Ordinal)
            || assemblyName.EndsWith(".Kernel", StringComparison.Ordinal));

    /// <summary>Returns true when any source declaration of the type sits inside a Kernel project folder; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when declared inside a Kernel folder.</returns>
    private static bool IsDeclaredInKernel(INamedTypeSymbol type)
    {
        foreach (var location in type.Locations)
        {
            if (!location.IsInSource || location.SourceTree is null)
            {
                continue;
            }

            if (HasKernelSegment(location.SourceTree.FilePath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the path contains a Kernel or *.Kernel segment; otherwise false.</summary>
    /// <param name="filePath">The file path as the host reports it.</param>
    /// <returns>True when a segment equals Kernel or ends with .Kernel.</returns>
    private static bool HasKernelSegment(string? filePath)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return false;
        }

        foreach (var segment in filePath!.Replace('\\', '/').Split('/'))
        {
            if (segment.Equals("Kernel", StringComparison.Ordinal)
                || segment.EndsWith(".Kernel", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a well-formed typed identifier; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="guid">The guid supplied for the check, or null when the compilation does not provide it.</param>
    /// <param name="spanParsable">The ISpanParsable contract definition, or null when the compilation does not provide it.</param>
    /// <param name="empty">The Guid.Empty field, or null when the compilation does not provide it.</param>
    /// <param name="compilation">The compilation whose semantic models resolve each guard.</param>
    /// <returns>True when the type is a readonly record struct over one Guid implementing ITypedId and ISpanParsable of itself, with static New() and From(Guid) factories, only a private constructor, a Guid.Empty guard, and no implicit conversion; otherwise false.</returns>
    private static bool IsWellFormedIdentifier(
        INamedTypeSymbol type, INamedTypeSymbol? guid, INamedTypeSymbol? spanParsable, IFieldSymbol? empty, Compilation compilation)
    {
        if (!type.IsRecord || type.TypeKind != TypeKind.Struct || !type.IsReadOnly)
        {
            return false;
        }

        var fields = 0;
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol field && !field.IsStatic)
            {
                if (fields != 0 || guid == null || !SymbolEqualityComparer.Default.Equals(field.Type, guid))
                {
                    return false;
                }

                fields++;
            }
        }

        if (fields == 0)
        {
            return false;
        }

        foreach (var member in type.GetMembers("op_Implicit"))
        {
            if (member is IMethodSymbol method && method.MethodKind == MethodKind.Conversion && !method.IsImplicitlyDeclared)
            {
                return false;
            }
        }

        return ImplementsTypedId(type)
            && ImplementsSpanParsable(type, spanParsable)
            && HasFactoryMethods(type, guid)
            && HasOnlyPrivateConstructors(type)
            && HasEmptyGuidGuard(type, empty, compilation);
    }

    /// <summary>Returns true when the type implements the shared typed identifier contract; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when an implemented interface is named ITypedId; otherwise false.</returns>
    private static bool ImplementsTypedId(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.Equals("ITypedId", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type implements ISpanParsable of itself; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="spanParsable">The ISpanParsable contract definition, or null when the compilation does not provide it.</param>
    /// <returns>True when an implemented interface is ISpanParsable with the type itself as its type argument; otherwise false.</returns>
    private static bool ImplementsSpanParsable(INamedTypeSymbol type, INamedTypeSymbol? spanParsable)
    {
        if (spanParsable is null)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, spanParsable)
                && contract.TypeArguments.Length == 1
                && SymbolEqualityComparer.Default.Equals(contract.TypeArguments[0], type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declares static New() and From(Guid) factory methods returning itself; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="guid">The System.Guid symbol, or null when unavailable.</param>
    /// <returns>True when both static New() and From(Guid) exist and return <paramref name="type"/>.</returns>
    private static bool HasFactoryMethods(INamedTypeSymbol type, INamedTypeSymbol? guid)
    {
        if (guid is null)
        {
            return false;
        }

        var hasNew = false;
        var hasFrom = false;
        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method
                || !method.IsStatic
                || method.MethodKind != MethodKind.Ordinary
                || !SymbolEqualityComparer.Default.Equals(method.ReturnType, type))
            {
                continue;
            }

            if (method.Name.Equals("New", StringComparison.Ordinal) && method.Parameters.Length == 0)
            {
                hasNew = true;
            }
            else if (method.Name.Equals("From", StringComparison.Ordinal)
                && method.Parameters.Length == 1
                && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, guid))
            {
                hasFrom = true;
            }
        }

        return hasNew && hasFrom;
    }

    /// <summary>Returns true when the type declares an explicit constructor and every explicit instance constructor is private; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when at least one explicit instance constructor exists and all of them are private; otherwise false.</returns>
    private static bool HasOnlyPrivateConstructors(INamedTypeSymbol type)
    {
        var found = false;

        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol constructor
                || constructor.MethodKind != MethodKind.Constructor
                || constructor.IsStatic
                || constructor.IsImplicitlyDeclared)
            {
                continue;
            }

            found = true;

            if (constructor.DeclaredAccessibility != Accessibility.Private)
            {
                return false;
            }
        }

        return found;
    }

    /// <summary>Returns true when a constructor or static factory of the type reads Guid.Empty; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="empty">The Guid.Empty field, or null when the compilation does not provide it.</param>
    /// <param name="compilation">The compilation whose semantic models resolve each read.</param>
    /// <returns>True when a constructor body or a static method body resolves a read of the Guid.Empty field; otherwise false.</returns>
    private static bool HasEmptyGuidGuard(INamedTypeSymbol type, IFieldSymbol? empty, Compilation compilation)
    {
        if (empty is null)
        {
            return false;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method || method.IsImplicitlyDeclared)
            {
                continue;
            }

            var isConstructor = method.MethodKind == MethodKind.Constructor && !method.IsStatic;
            var isStaticFactory = method.IsStatic && method.MethodKind == MethodKind.Ordinary;

            if (!isConstructor && !isStaticFactory)
            {
                continue;
            }

            foreach (var reference in method.DeclaringSyntaxReferences)
            {
                var syntax = reference.GetSyntax();
#pragma warning disable RS1030 // The guard check reads only the identifier's own constructors and factories.
                var model = compilation.GetSemanticModel(reference.SyntaxTree);
#pragma warning restore RS1030

                if (ReferencesEmptyGuid(syntax, model, empty))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the node resolves a read of the Guid.Empty field; otherwise false.</summary>
    /// <param name="node">The syntax node under inspection.</param>
    /// <param name="model">The semantic model that resolves symbols for the tree.</param>
    /// <param name="empty">The Guid.Empty field.</param>
    /// <returns>True when a name in the node resolves to the Guid.Empty field; otherwise false.</returns>
    private static bool ReferencesEmptyGuid(SyntaxNode node, SemanticModel model, IFieldSymbol empty)
    {
        foreach (var descendant in node.DescendantNodes().OfType<ExpressionSyntax>())
        {
            if (descendant is MemberAccessExpressionSyntax or IdentifierNameSyntax
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(descendant).Symbol, empty))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the type location.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The type location.</returns>
    private static Location BaseTypeLocation(INamedTypeSymbol type)
    {
        if (type.DeclaringSyntaxReferences.Length != 0
            && type.DeclaringSyntaxReferences[0].GetSyntax() is BaseTypeDeclarationSyntax declaration
            && declaration.BaseList != null)
        {
            foreach (var baseType in declaration.BaseList.Types)
            {
                var name = baseType.Type is QualifiedNameSyntax qualified ? qualified.Right : baseType.Type;
                if (name is GenericNameSyntax generic
                    && (generic.Identifier.Text == "AggregateRoot" || generic.Identifier.Text == "Entity"))
                {
                    return baseType.Type.GetLocation();
                }
            }
        }

        return type.Locations[0];
    }
}
