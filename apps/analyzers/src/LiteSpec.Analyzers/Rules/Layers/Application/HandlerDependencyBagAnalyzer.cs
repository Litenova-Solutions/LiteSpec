using System;
using System.Collections.Immutable;
using System.Linq;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Application;

/// <summary>LS2073: a handler or job constructor takes no Application-declared dependency and no bag that bundles two or more repositories, read contexts, document sessions, or ports.</summary>
/// <follows>litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerDependencyBagAnalyzer : LayerAnalyzer
{
    /// <summary>Type names the pipeline supplies that a handler may take even from an Application namespace.</summary>
    private static readonly ImmutableArray<string> AllowedApplicationTypes = ImmutableArray.Create("IOptions", "IMessageContext", "IParsedMessage");

    /// <summary>The folder segments that hold data carriers rather than services.</summary>
    private static readonly string[] DataCarrierFolders =
    [
        "Inputs", "Outputs", "Requests", "Responses", "Events", "Models", "Values",
    ];

    /// <summary>The code kinds that carry data rather than service behavior.</summary>
    private static readonly CodeKind[] DataCarrierKinds =
    [
        CodeKind.DomainEvent, CodeKind.ContractEvent, CodeKind.InputPart, CodeKind.OutputPart,
        CodeKind.TransportPart, CodeKind.PortPart, CodeKind.ReadModelDocument,
        CodeKind.TypedIdentifier, CodeKind.AggregateState, CodeKind.RuleTableRow, CodeKind.ProcessPart,
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2073);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the handler dependency bag analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the constructor parameters of one handler or job type.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (!IsHandlerOrJob(type))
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
                if (taken is null || IsAllowedPlumbing(taken))
                {
                    continue;
                }

                string? reason = null;
                if (IsApplicationNamespace(taken)
                    && !(type.Name.EndsWith("Job", StringComparison.Ordinal) && taken.Name.EndsWith("Selection", StringComparison.Ordinal))
                    && !IsGeneratedNotificationDispatcher(taken))
                {
                    reason = "it is declared in an Application namespace";
                }
                else if (BagMemberCount(taken) >= 2)
                {
                    reason = "it bundles " + BagMemberCount(taken) + " repository, session or port members";
                }

                if (reason is not null && ParameterTypeLocation(parameter) is Location location)
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.LS2073, location, type.Name, taken.Name, reason));
                }
            }
        }
    }

    /// <summary>Returns true when the type is a command, query or event handler, or a job; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name ends in CommandHandler, QueryHandler, EventHandler or Job, or the type implements a handler contract.</returns>
    private static bool IsHandlerOrJob(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("QueryHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("EventHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("Job", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "ICommandHandler" or "IQueryHandler" or "IEventHandler")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is pipeline plumbing a handler may take from any namespace; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for IOptions, IMessageContext and IParsedMessage.</returns>
    private static bool IsAllowedPlumbing(INamedTypeSymbol type) => AllowedApplicationTypes.Contains(type.Name);

    /// <summary>Returns true when the type is a LiteSpec-generated notification dispatcher under Application.Notifications; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True for a notification dispatcher declared in an Application.Notifications namespace.</returns>
    private static bool IsGeneratedNotificationDispatcher(INamedTypeSymbol type)
    {
        if (!type.Name.EndsWith("NotificationDispatcher", StringComparison.Ordinal))
        {
            return false;
        }

        var segments = NamespaceSegments(type);
        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (segments[i].Equals("Application", StringComparison.Ordinal)
                && segments[i + 1].Equals("Notifications", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the number of repository, read context, document session or port members the type exposes.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The count of bag members, or 0 for a Platform type.</returns>
    private static int BagMemberCount(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Interface && !IsDataCarrier(type) && !IsPlainHolder(type))
        {
            return 0;
        }

        if (NamespaceSegments(type).Any(segment => segment.Equals("Platform", StringComparison.Ordinal)))
        {
            return 0;
        }

        var count = 0;
        foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
        {
            if (IsBagMemberType(property.Type))
            {
                count++;
            }
        }

        foreach (var field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.AssociatedSymbol is null && IsBagMemberType(field.Type))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Returns true when the type is a data carrier by its folder or its code kind; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when a declaring file sits in a data carrier folder or the kind reader reads a data kind; otherwise false.</returns>
    private static bool IsDataCarrier(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named)
        {
            return false;
        }

        foreach (var reference in named.DeclaringSyntaxReferences)
        {
            var segments = (reference.SyntaxTree.FilePath ?? string.Empty).Split('/', '\\');
            foreach (var segment in segments)
            {
                if (DataCarrierFolders.Contains(segment, StringComparer.Ordinal))
                {
                    return true;
                }
            }
        }

        var kind = KindReader.KindOf(named, KindContext.Empty);
        return kind is { } found && DataCarrierKinds.Contains(found);
    }

    /// <summary>Returns true when the type declares no ordinary method, so it is a plain holder shape; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a class or struct whose declared methods are all implicit.</returns>
    private static bool IsPlainHolder(ITypeSymbol type) =>
        type is INamedTypeSymbol named
        && (named.TypeKind == TypeKind.Class || named.TypeKind == TypeKind.Struct)
        && named.GetMembers().OfType<IMethodSymbol>().All(method =>
            method.MethodKind != MethodKind.Ordinary || method.IsImplicitlyDeclared);

    /// <summary>Returns true when the member type is a repository, a read context, a document session, or a port; otherwise false.</summary>
    /// <param name="type">The member type under inspection.</param>
    /// <returns>True when the type ends in Repository, is IReadDbContext or IDocumentSession, or sits in a Ports namespace.</returns>
    private static bool IsBagMemberType(ITypeSymbol type)
    {
        var named = Unwrap(type) as INamedTypeSymbol;
        if (named is null)
        {
            return false;
        }

        return named.Name.EndsWith("Repository", StringComparison.Ordinal)
            || named.Name is "IReadDbContext" or "IDocumentSession"
            || NamespaceSegments(named).Any(segment => segment.Equals("Ports", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the type's namespace carries an Application segment; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when one namespace segment equals Application.</returns>
    private static bool IsApplicationNamespace(INamedTypeSymbol type) =>
        NamespaceSegments(type).Any(segment => segment.Equals("Application", StringComparison.Ordinal));

    /// <summary>Returns the namespace segments of a type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The namespace segments.</returns>
    private static string[] NamespaceSegments(INamedTypeSymbol type) =>
        (type.ContainingNamespace?.ToDisplayString() ?? string.Empty).Split('.');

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
}
