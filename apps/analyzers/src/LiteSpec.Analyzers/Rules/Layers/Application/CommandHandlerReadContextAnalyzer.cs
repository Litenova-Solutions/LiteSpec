using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2077: a command handler takes no read context or query session, and a list query handler pages in the store query instead of loading the full list and paging in memory.</summary>
/// <follows>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommandHandlerReadContextAnalyzer : LayerAnalyzer
{
    /// <summary>Type names of the read contexts a command handler must not take.</summary>
    private static readonly ImmutableArray<string> ReadContextNames = ImmutableArray.Create("IReadDbContext", "IQuerySession", "IDocumentStore", "ICommandSession");

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2077);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the command handler read context analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => AnalyzeType(c, scope), SymbolKind.NamedType);
        context.RegisterSyntaxTreeAction(c => AnalyzeTree(c, scope));
    }

    /// <summary>Analyzes one command handler's constructor parameters and fields for a read context.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeType(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (!IsCommandHandler(type))
        {
            return;
        }

        foreach (var constructor in type.InstanceConstructors)
        {
            if (constructor.IsImplicitlyDeclared)
            {
                continue;
            }

            foreach (var parameter in constructor.Parameters)
            {
                var taken = Unwrap(parameter.Type) as INamedTypeSymbol;
                if (taken is not null && ReadContextNames.Contains(taken.Name) && ParameterTypeLocation(parameter) is Location location)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS2077, location, type.Name,
                        "takes read context '" + taken.Name + "' in its constructor; stage writes through a Domain repository"));
                }
            }
        }

        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            var held = Unwrap(field.Type) as INamedTypeSymbol;
            if (held is not null && ReadContextNames.Contains(held.Name) && FieldTypeLocation(field) is Location location)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2077, location, type.Name,
                    "holds read context '" + held.Name + "' in field '" + field.Name + "'; stage writes through a Domain repository"));
            }
        }
    }

    /// <summary>Analyzes one tree for list query handlers that load the full list and then page in memory.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void AnalyzeTree(SyntaxTreeAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Tree))
        {
            return;
        }

        var root = context.Tree.GetRoot(context.CancellationToken);
        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (!IsListQueryHandler(type.Identifier.Text))
            {
                continue;
            }

            foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
            {
                AnalyzeMethod(context, type, method);
            }
        }
    }

    /// <summary>Reports the first Skip or Take that follows a full-list load in one method.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="handler">The list query handler declaration.</param>
    /// <param name="method">The method under inspection.</param>
    private static void AnalyzeMethod(SyntaxTreeAnalysisContext context, TypeDeclarationSyntax handler, MethodDeclarationSyntax method)
    {
        var loadStarts = method.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(invocation => IsFullListLoad(InvocationName(invocation)))
            .Select(invocation => InvocationNameLocation(invocation).SourceSpan.Start)
            .ToList();
        if (loadStarts.Count == 0)
        {
            return;
        }

        foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Where(invocation => IsPaging(InvocationName(invocation)))
            .OrderBy(invocation => InvocationNameLocation(invocation).SourceSpan.Start))
        {
            var name = InvocationName(invocation);
            var pagingStart = InvocationNameLocation(invocation).SourceSpan.Start;
            if (loadStarts.Any(start => start < pagingStart))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS2077, InvocationNameLocation(invocation), handler.Identifier.Text,
                    "loads the full list and then pages in memory with '" + name + "'; page in the store query before loading"));
                return;
            }
        }
    }

    /// <summary>Returns true when the name is a full-list load; otherwise false.</summary>
    /// <param name="name">The invoked member name.</param>
    /// <returns>True for LoadListAsync and ToListAsync.</returns>
    private static bool IsFullListLoad(string? name) => name is "LoadListAsync" or "ToListAsync";

    /// <summary>Returns true when the name pages a sequence; otherwise false.</summary>
    /// <param name="name">The invoked member name.</param>
    /// <returns>True for Skip and Take.</returns>
    private static bool IsPaging(string? name) => name is "Skip" or "Take";

    /// <summary>Returns true when the name starts with List and ends in QueryHandler; otherwise false.</summary>
    /// <param name="name">The type name under inspection.</param>
    /// <returns>True for a list query handler name.</returns>
    private static bool IsListQueryHandler(string name) =>
        name.StartsWith("List", StringComparison.Ordinal) && name.EndsWith("QueryHandler", StringComparison.Ordinal);

    /// <summary>Returns true when the type is a command handler; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name ends in CommandHandler or the type implements the command handler contract.</returns>
    private static bool IsCommandHandler(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "ICommandHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the simple name an invocation calls, or null when it calls no simple name.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The called member name, or null.</returns>
    private static string? InvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.Identifier.Text,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
        IdentifierNameSyntax identifier => identifier.Identifier.Text,
        _ => null,
    };

    /// <summary>Returns the location of the called member name of an invocation.</summary>
    /// <param name="invocation">The invocation under inspection.</param>
    /// <returns>The called member name location, or the invocation location.</returns>
    private static Location InvocationNameLocation(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name.GetLocation(),
        MemberBindingExpressionSyntax binding => binding.Name.GetLocation(),
        _ => invocation.Expression.GetLocation(),
    };

    /// <summary>Returns the type with a nullable wrapper removed.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The type without its nullable wrapper.</returns>
    private static ITypeSymbol Unwrap(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named
            && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            && named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type;
    }

    /// <summary>Returns the location of a constructor parameter's declared type, or null when it has none.</summary>
    /// <param name="parameter">The parameter under inspection.</param>
    /// <returns>The parameter type location, or null.</returns>
    private static Location? ParameterTypeLocation(IParameterSymbol parameter)
    {
        foreach (var reference in parameter.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is ParameterSyntax declaration && declaration.Type is not null)
            {
                return declaration.Type.GetLocation();
            }
        }

        return null;
    }

    /// <summary>Returns the location of a field's declared type, or null when it has none.</summary>
    /// <param name="field">The field under inspection.</param>
    /// <returns>The field type location, or null.</returns>
    private static Location? FieldTypeLocation(IFieldSymbol field)
    {
        foreach (var reference in field.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax declaration })
            {
                return declaration.Type.GetLocation();
            }
        }

        return null;
    }
}
