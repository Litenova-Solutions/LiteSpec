using System;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1015: a type of an aggregate exposes no public setter, no public constructor and no public mutable collection; a root also exposes no internal setter and no internal mutable collection.</summary>
/// <follows>litespec/packs/dotnet/domain#model-child-entities-as-sealed-classes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateMutationAnalyzer : LayerAnalyzer
{
    /// <summary>The mutable collection types, by original definition name.</summary>
    private static readonly string[] MutableCollections =
    [
        "List", "Dictionary", "HashSet", "Collection", "ObservableCollection",
        "LinkedList", "Queue", "Stack", "SortedList", "SortedDictionary", "SortedSet",
        "IList", "IDictionary", "ICollection", "ISet",
        "ArrayList", "Hashtable",
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1015);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer == ArchitectureLayer.Domain;

    /// <summary>
    ///     Registers the analysis actions for the aggregate mutation analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope, map), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope, CodeMap map)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is not TypeKind.Class and not TypeKind.Struct)
        {
            return;
        }

        if (FirstSourceFile(type) is not string file)
        {
            return;
        }

        if (type.Name.EndsWith("Id", StringComparison.Ordinal)
            || Aggregates.IsDomainEvent(type)
            || Aggregates.IsException(type))
        {
            return;
        }

        var isValueObject = ImplementsInterface(type, "IValueObject");
        var aggregate = map.AggregateOf(file);
        if (aggregate is null && !isValueObject)
        {
            return;
        }

        var scopeName = aggregate is not null ? CodeMap.FolderName(aggregate) : "Domain";
        var isRoot = Aggregates.IsRoot(type);
        var isService = IsInServicesFolder(file);
        foreach (var member in type.GetMembers())
        {
            AnalyzeMember(context, type, member, aggregate, scopeName, isRoot, isService, isValueObject);
        }
    }

    /// <summary>Analyzes the member.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="member">The member under inspection.</param>
    /// <param name="aggregate">The aggregate folder holding the type, or null for module-shared value objects.</param>
    /// <param name="aggregateName">The display name reported for the aggregate or Domain scope.</param>
    /// <param name="isRoot">Whether the type is the aggregate root.</param>
    /// <param name="isService">Whether the type is a domain service declared under a Services folder.</param>
    /// <param name="isValueObject">Whether the type implements IValueObject.</param>
    private static void AnalyzeMember(
        SymbolAnalysisContext context,
        INamedTypeSymbol type,
        ISymbol member,
        string? aggregate,
        string aggregateName,
        bool isRoot,
        bool isService,
        bool isValueObject)
    {
        if (member.IsStatic || member.IsImplicitlyDeclared)
        {
            return;
        }

        if (member is IPropertySymbol property)
        {
            AnalyzeProperty(context, type, property, aggregateName, isRoot);
            return;
        }

        if (member is IFieldSymbol field)
        {
            if ((IsPublic(field.DeclaredAccessibility)
                    || (isRoot && IsPublicOrInternal(field.DeclaredAccessibility)))
                && IsMutableCollection(field.Type))
            {
                Report(context, type, field, aggregateName, "it must not expose the mutable collection '" + field.Name + "'");
            }

            return;
        }

        if (member is IMethodSymbol method
            && method.MethodKind == MethodKind.Constructor
            && IsPublic(method.DeclaredAccessibility)
            && !type.IsAbstract
            && !isService
            && !IsDomainState(type)
            && (isValueObject || (!type.IsRecord && (aggregate is null || !IsInputType(type, aggregate)))))
        {
            Report(context, type, method, aggregateName, "it must not declare the public constructor '" + type.Name + "'");
        }
    }

    /// <summary>Returns true when the type implements the named interface; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="interfaceName">The simple interface name.</param>
    /// <returns>True when the type implements the named interface; otherwise false.</returns>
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

    /// <summary>Returns true when the type is an aggregate lifecycle state record; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type implements IDomainState or derives from a *State record; otherwise false.</returns>
    private static bool IsDomainState(INamedTypeSymbol type)
    {
        if (ImplementsInterface(type, "IDomainState"))
        {
            return true;
        }

        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.IsRecord && current.Name.EndsWith("State", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Analyzes the property.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="property">The property under inspection.</param>
    /// <param name="aggregateName">The aggregate name the diagnostic reports.</param>
    /// <param name="isRoot">Whether the type is the aggregate root.</param>
    private static void AnalyzeProperty(SymbolAnalysisContext context, INamedTypeSymbol type, IPropertySymbol property, string aggregateName, bool isRoot)
    {
        if (property.SetMethod is not null && !property.SetMethod.IsInitOnly)
        {
            if (isRoot && IsPublicOrInternal(property.SetMethod.DeclaredAccessibility))
            {
                Report(context, type, property.SetMethod, aggregateName,
                    "it must not declare the " + AccessibilityWord(property.SetMethod.DeclaredAccessibility) + " setter '" + property.Name + "'");
            }
            else if (!isRoot
                && IsPublic(property.DeclaredAccessibility)
                && IsPublic(property.SetMethod.DeclaredAccessibility))
            {
                Report(context, type, property.SetMethod, aggregateName, "it must not declare the public setter '" + property.Name + "'");
            }
        }

        if ((IsPublic(property.DeclaredAccessibility)
                || (isRoot && IsPublicOrInternal(property.DeclaredAccessibility)))
            && IsMutableCollection(property.Type))
        {
            Report(context, type, property, aggregateName, "it must not expose the mutable collection '" + property.Name + "'");
        }
    }

    /// <summary>Reports the mutation surface on the member's name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="type">The type under inspection.</param>
    /// <param name="member">The member under inspection.</param>
    /// <param name="aggregateName">The aggregate name the diagnostic reports.</param>
    /// <param name="finding">The mutation the message names.</param>
    private static void Report(
        SymbolAnalysisContext context, INamedTypeSymbol type, ISymbol member, string aggregateName, string finding)
    {
        foreach (var reference in member.DeclaringSyntaxReferences)
        {
            if (NameLocationOf(reference.GetSyntax()) is Location location)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS1015, location, type.Name, aggregateName, finding));
                return;
            }
        }
    }

    /// <summary>Returns the name location of a member declaration: the keyword of a setter, or the identifier; otherwise null.</summary>
    /// <param name="syntax">The member declaration.</param>
    /// <returns>The name location, or null when the declaration names none.</returns>
    private static Location? NameLocationOf(SyntaxNode syntax) =>
        syntax switch
        {
            AccessorDeclarationSyntax accessor => accessor.Keyword.GetLocation(),
            ConstructorDeclarationSyntax constructor => constructor.Identifier.GetLocation(),
            PropertyDeclarationSyntax property => property.Identifier.GetLocation(),
            VariableDeclaratorSyntax field => field.Identifier.GetLocation(),
            _ => null,
        };

    /// <summary>Returns true when the type is an input of the aggregate root's factories or methods; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="aggregate">The aggregate folder holding the type.</param>
    /// <returns>True when the root takes the type as a parameter.</returns>
    private static bool IsInputType(INamedTypeSymbol type, string aggregate)
    {
        foreach (var candidate in type.ContainingNamespace.GetTypeMembers())
        {
            if (!Aggregates.IsRoot(candidate) || !Aggregates.DeclaredIn(candidate, aggregate))
            {
                continue;
            }

            foreach (var member in candidate.GetMembers())
            {
                if (member is IMethodSymbol method && !method.IsImplicitlyDeclared)
                {
                    foreach (var parameter in method.Parameters)
                    {
                        if (parameter.Type is INamedTypeSymbol input
                            && SymbolEqualityComparer.Default.Equals(input.OriginalDefinition, type.OriginalDefinition))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a mutable collection: an array, or a named type whose original definition names a mutable collection; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is an array or its original definition names a mutable collection.</returns>
    private static bool IsMutableCollection(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol)
        {
            return true;
        }

        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        var name = named.OriginalDefinition.Name;
        foreach (var mutable in MutableCollections)
        {
            if (name.Equals(mutable, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the accessibility is public; otherwise false.</summary>
    /// <param name="accessibility">The declared accessibility.</param>
    /// <returns>True when the accessibility is public.</returns>
    private static bool IsPublic(Accessibility accessibility) => accessibility == Accessibility.Public;

    /// <summary>Returns true when the accessibility reaches every type in the assembly: public, internal, or protected internal; otherwise false.</summary>
    /// <param name="accessibility">The declared accessibility.</param>
    /// <returns>True when the accessibility is public, internal, or protected internal.</returns>
    private static bool IsPublicOrInternal(Accessibility accessibility) =>
        accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

    /// <summary>Returns the accessibility word a setter diagnostic names.</summary>
    /// <param name="accessibility">The declared accessibility of the setter.</param>
    /// <returns>The word for the accessibility: public, internal, or protected internal.</returns>
    private static string AccessibilityWord(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Internal => "internal",
        Accessibility.ProtectedOrInternal => "protected internal",
        _ => "public",
    };

    /// <summary>Returns true when the source file sits inside a Services folder under the aggregate; otherwise false.</summary>
    /// <param name="filePath">The source file path.</param>
    /// <returns>True when the path contains a Services directory segment.</returns>
    private static bool IsInServicesFolder(string filePath)
    {
        var normalized = filePath.Replace('\\', '/');
        return normalized.IndexOf("/Services/", StringComparison.Ordinal) >= 0;
    }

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
}
