using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

using static LiteSpec.Model.Roslyn.BaseTypeNames;
using static LiteSpec.Model.Roslyn.GeneratedCode;
using static LiteSpec.Model.Roslyn.MarkReader;

namespace LiteSpec.Model.Roslyn;

/// <summary>
///     Recognizes the LiteSpec code kind of a type or method from the code,
///     never from the mark, except for ports, domain services, and job hosts,
///     which are recognized by their own mark, for adapters, recognized
///     through the marked port they implement, and for a public aggregate-root
///     method that neither raises nor assigns state, recognized once it carries a mark.
///     The syntax overloads read one declaration; the symbol overloads walk base types and
///     interfaces semantically. Both agree on the same code
///     except where syntax cannot see across files: transitive handler and job
///     bases resolve only from symbols, and transitive aggregate roots, domain
///     exceptions, and marked ports resolve from syntax only through the
///     <see cref="KindContext" /> names the host collected. When several kinds
///     match one declaration, the first in the design table order wins; a test
///     attribute wins over an aggregate method body. A technical class is last:
///     a top-level class in an outer-layer project that takes no other kind and
///     declares an ordinary method, excluding generated code, migrations,
///     nested types, and message definition classes, which take no mark.
///     FrontendModule is a frontend kind and is never recognized from C#.
/// </summary>
public static class KindReader
{
    /// <summary>The record id prefix a port mark names.</summary>
    private const string ExternalSystemPrefix = "external-system/";

    /// <summary>The record id prefix a domain service mark names.</summary>
    private const string RulePrefix = "rule/";

    /// <summary>The record id prefix a setting mark names.</summary>
    private const string SettingPrefix = "setting/";

    /// <summary>The record id prefix a job mark names.</summary>
    private const string JobPrefix = "job/";

    /// <summary>The record id prefix an integration event mark names.</summary>
    private const string IntegrationEventPrefix = "integration-event/";

    /// <summary>The record id prefix a view mark names.</summary>
    private const string ReadModelPrefix = "read-model/";

    /// <summary>The record id prefix a rulebook mark names.</summary>
    private const string RulebookPrefix = "rulebook/";

    /// <summary>The attribute names that mark a test method.</summary>
    private static readonly HashSet<string> TestAttributeNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "Test",
        "Case",
        "Property",
        "Simulation",
        "Theorem",
        "Fact",
        "Theory",
        "Scenario",
        "TestCase",
        "TestCaseSource",
        "TestMethod",
        "DataTestMethod",
    };

    /// <summary>Recognizes the kind of a type declaration from syntax.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <param name="containingProject">
    ///     The short project name holding the type, such as <c>Shop.Billing</c> or
    ///     <c>Shop.WebApi</c>, or null when unknown. A null project skips the
    ///     project check, so a marked interface reads as a port, a marked class reads
    ///     as a job, and a type named <c>*Endpoint</c> reads as an endpoint.
    /// </param>
    /// <param name="containingLayer">
    ///     The layer holding the type, such as <c>Domain</c> or <c>Application</c>, or null when unknown.
    ///     A known layer matches beside the project, so a type in a module project reads by its layer.
    /// </param>
    /// <returns>The kind, or null when the type is of no markable kind.</returns>
    /// <exception cref="ArgumentNullException">The type or context is null.</exception>
    public static CodeKind? KindOf(TypeDeclarationSyntax type, KindContext context, string? containingProject = null, string? containingLayer = null)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }

        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (TestSupportNames.IsExemptTestSupport(type.SyntaxTree.FilePath, type.Identifier.ValueText))
        {
            return null;
        }

        if (IsAggregateRoot(type, context))
        {
            return CodeKind.AggregateRoot;
        }

        if (IsDomainEvent(type))
        {
            return CodeKind.DomainEvent;
        }

        if (IsEventTranslator(type))
        {
            return CodeKind.EventTranslator;
        }

        if (IsRuleException(type, context))
        {
            return CodeKind.RuleException;
        }

        if (IsPipelineDefinition(type, context))
        {
            return CodeKind.PipelineDefinition;
        }

        if (IsReadModelProjection(type))
        {
            return CodeKind.ReadModelPart;
        }

        if (IsHandler(type))
        {
            return CodeKind.Handler;
        }

        if (IsEventHandler(type))
        {
            return CodeKind.EventHandler;
        }

        if (IsModuleEntry(type))
        {
            return CodeKind.ModuleEntry;
        }

        if (IsMcpTool(type, context))
        {
            return CodeKind.McpTool;
        }

        if (IsValidator(type, context))
        {
            return CodeKind.Validator;
        }

        if (IsJobPart(type))
        {
            return CodeKind.JobPart;
        }

        if (IsRepository(type, context))
        {
            return CodeKind.Repository;
        }

        if (IsJob(type, containingProject, containingLayer))
        {
            return CodeKind.Job;
        }

        if (IsPort(type, containingProject, containingLayer))
        {
            return CodeKind.Port;
        }

        if (IsAdapter(type, context))
        {
            return CodeKind.Adapter;
        }

        if (IsPortPart(type))
        {
            return CodeKind.PortPart;
        }

        if (IsEndpoint(type, containingProject, containingLayer))
        {
            return CodeKind.Endpoint;
        }

        if (IsDomainService(type, containingProject, containingLayer))
        {
            return CodeKind.DomainService;
        }

        if (TransitiveKindOf(type, context) is CodeKind transitive)
        {
            return transitive;
        }

        if (IsProcessOrchestrator(type))
        {
            return CodeKind.ProcessOrchestrator;
        }

        if (IsProcessPart(type))
        {
            return CodeKind.ProcessPart;
        }

        if (IsContractEvent(type))
        {
            return CodeKind.ContractEvent;
        }

        if (IsReadModelDocument(type))
        {
            return CodeKind.ReadModelDocument;
        }

        if (IsReadModelPart(type))
        {
            return CodeKind.ReadModelPart;
        }

        if (IsTypedIdentifier(type))
        {
            return CodeKind.TypedIdentifier;
        }

        if (IsAggregateState(type, context))
        {
            return CodeKind.AggregateState;
        }

        if (IsAggregatePart(type))
        {
            return CodeKind.AggregatePart;
        }

        if (IsModulePart(type, containingProject, containingLayer))
        {
            return CodeKind.ModulePart;
        }

        if (IsPersistencePart(type, containingProject, containingLayer))
        {
            return CodeKind.PersistencePart;
        }

        if (IsRuleTableRow(type))
        {
            return CodeKind.RuleTableRow;
        }

        if (IsRuleTable(type, containingProject, containingLayer))
        {
            return CodeKind.RuleTable;
        }

        if (IsPipelineHandler(type, containingProject, containingLayer))
        {
            return CodeKind.PipelineHandler;
        }

        if (IsInputPart(type, containingProject, containingLayer))
        {
            return CodeKind.InputPart;
        }

        if (IsOutputPart(type, containingProject, containingLayer))
        {
            return CodeKind.OutputPart;
        }

        if (IsParser(type, context, containingProject, containingLayer))
        {
            return CodeKind.Parser;
        }

        if (IsMappings(type, containingProject, containingLayer))
        {
            return CodeKind.Mappings;
        }

        if (IsTransportPart(type, containingProject, containingLayer))
        {
            return CodeKind.TransportPart;
        }

        if (IsHoistedOrStructural(type))
        {
            return CodeKind.Technical;
        }

        return IsTechnical(type, context, containingProject, containingLayer) ? CodeKind.Technical : (CodeKind?)null;
    }

    /// <summary>Recognizes the kind of a method declaration from syntax.</summary>
    /// <param name="method">The method declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>The kind, or null when the method is of no markable kind.</returns>
    /// <exception cref="ArgumentNullException">The method or context is null.</exception>
    public static CodeKind? KindOf(MethodDeclarationSyntax method, KindContext context)
    {
        if (method is null)
        {
            throw new ArgumentNullException(nameof(method));
        }

        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (IsTestMethod(method))
        {
            return CodeKind.Test;
        }

        if (IsAggregateMethod(method, context))
        {
            return CodeKind.AggregateMethod;
        }

        return null;
    }

    /// <summary>Recognizes the kind of a type symbol, walking base types and interfaces.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <param name="containingProject">
    ///     The short project name holding the type, such as <c>Shop.Billing</c> or
    ///     <c>Shop.WebApi</c>, or null when unknown. A null project skips the
    ///     project check, so a marked interface reads as a port, a marked class reads
    ///     as a job, and a type named <c>*Endpoint</c> reads as an endpoint.
    /// </param>
    /// <param name="containingLayer">
    ///     The layer holding the type, such as <c>Domain</c> or <c>Application</c>, or null when unknown.
    ///     A known layer matches beside the project, so a type in a module project reads by its layer.
    /// </param>
    /// <returns>The kind, or null when the type is of no markable kind.</returns>
    /// <exception cref="ArgumentNullException">The type or context is null.</exception>
    public static CodeKind? KindOf(INamedTypeSymbol type, KindContext context, string? containingProject = null, string? containingLayer = null)
    {
        if (type is null)
        {
            throw new ArgumentNullException(nameof(type));
        }

        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (TestSupportNames.IsExemptTestSupport(FilePathOf(type), type.Name))
        {
            return null;
        }

        if (IsAggregateRoot(type, context))
        {
            return CodeKind.AggregateRoot;
        }

        if (IsDomainEvent(type))
        {
            return CodeKind.DomainEvent;
        }

        if (IsEventTranslator(type))
        {
            return CodeKind.EventTranslator;
        }

        if (IsRuleException(type, context))
        {
            return CodeKind.RuleException;
        }

        if (IsPipelineDefinition(type, context))
        {
            return CodeKind.PipelineDefinition;
        }

        if (IsReadModelProjection(type))
        {
            return CodeKind.ReadModelPart;
        }

        if (IsHandler(type))
        {
            return CodeKind.Handler;
        }

        if (IsEventHandler(type))
        {
            return CodeKind.EventHandler;
        }

        if (IsModuleEntry(type))
        {
            return CodeKind.ModuleEntry;
        }

        if (IsMcpTool(type, context))
        {
            return CodeKind.McpTool;
        }

        if (IsValidator(type, context))
        {
            return CodeKind.Validator;
        }

        if (IsJobPart(type))
        {
            return CodeKind.JobPart;
        }

        if (IsRepository(type, context))
        {
            return CodeKind.Repository;
        }

        if (IsJob(type, containingProject, containingLayer))
        {
            return CodeKind.Job;
        }

        if (IsPort(type, containingProject, containingLayer))
        {
            return CodeKind.Port;
        }

        if (IsAdapter(type, context))
        {
            return CodeKind.Adapter;
        }

        if (IsPortPart(type))
        {
            return CodeKind.PortPart;
        }

        if (IsEndpoint(type, containingProject, containingLayer))
        {
            return CodeKind.Endpoint;
        }

        if (IsDomainService(type, containingProject, containingLayer))
        {
            return CodeKind.DomainService;
        }

        if (IsProcessOrchestrator(type))
        {
            return CodeKind.ProcessOrchestrator;
        }

        if (IsProcessPart(type))
        {
            return CodeKind.ProcessPart;
        }

        if (IsContractEvent(type))
        {
            return CodeKind.ContractEvent;
        }

        if (IsReadModelDocument(type))
        {
            return CodeKind.ReadModelDocument;
        }

        if (IsReadModelPart(type))
        {
            return CodeKind.ReadModelPart;
        }

        if (IsTypedIdentifier(type))
        {
            return CodeKind.TypedIdentifier;
        }

        if (IsAggregateState(type, context))
        {
            return CodeKind.AggregateState;
        }

        if (IsAggregatePart(type))
        {
            return CodeKind.AggregatePart;
        }

        if (IsModulePart(type, containingProject, containingLayer))
        {
            return CodeKind.ModulePart;
        }

        if (IsPersistencePart(type, containingProject, containingLayer))
        {
            return CodeKind.PersistencePart;
        }

        if (IsRuleTableRow(type))
        {
            return CodeKind.RuleTableRow;
        }

        if (IsRuleTable(type, containingProject, containingLayer))
        {
            return CodeKind.RuleTable;
        }

        if (IsPipelineHandler(type, containingProject, containingLayer))
        {
            return CodeKind.PipelineHandler;
        }

        if (IsInputPart(type, containingProject, containingLayer))
        {
            return CodeKind.InputPart;
        }

        if (IsOutputPart(type, containingProject, containingLayer))
        {
            return CodeKind.OutputPart;
        }

        if (IsParser(type, context, containingProject, containingLayer))
        {
            return CodeKind.Parser;
        }

        if (IsMappings(type, containingProject, containingLayer))
        {
            return CodeKind.Mappings;
        }

        if (IsTransportPart(type, containingProject, containingLayer))
        {
            return CodeKind.TransportPart;
        }

        if (IsHoistedOrStructural(type))
        {
            return CodeKind.Technical;
        }

        return IsTechnical(type, containingProject, containingLayer) ? CodeKind.Technical : (CodeKind?)null;
    }

    /// <summary>Recognizes the kind of a method symbol.</summary>
    /// <param name="method">The method symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>The kind, or null when the method is of no markable kind.</returns>
    /// <exception cref="ArgumentNullException">The method or context is null.</exception>
    public static CodeKind? KindOf(IMethodSymbol method, KindContext context)
    {
        if (method is null)
        {
            throw new ArgumentNullException(nameof(method));
        }

        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        if (IsTestMethod(method))
        {
            return CodeKind.Test;
        }

        if (IsAggregateMethod(method, context))
        {
            return CodeKind.AggregateMethod;
        }

        return null;
    }

    /// <summary>
    ///     Whether a declaration is another part of a partial type declared elsewhere: a top-level
    ///     partial declaration with no base list. Only such a part takes its kind from its name;
    ///     any other type is known by its bases, so a nested type sharing a root's simple name is
    ///     never mistaken for the root.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the declaration is another part of a partial type.</returns>
    private static bool IsOtherPart(TypeDeclarationSyntax type) =>
        type.BaseList is null
        && type.Parent is not TypeDeclarationSyntax
        && type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));

    /// <summary>Whether the declaration is an aggregate root, from its bases or the collected root names.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an aggregate root.</returns>
    private static bool IsAggregateRoot(TypeDeclarationSyntax type, KindContext context)
    {
        if (IsOtherPart(type) && context.AggregateRoots.Contains(type.Identifier.ValueText))
        {
            return true;
        }

        foreach (var baseType in BaseTypes(type))
        {
            if (IsAggregateRootBase(baseType) || context.AggregateRoots.Contains(SyntaxNames.SimpleName(baseType)))
            {
                return true;
            }
        }

        return false;
    }

    // A symbol sees its whole base chain across every partial part, so it is known by its bases
    // only; its own name would mistake a nested type sharing a root's simple name for the root.
    /// <summary>Whether the symbol is an aggregate root, from its base chain.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an aggregate root.</returns>
    private static bool IsAggregateRoot(INamedTypeSymbol type, KindContext context)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            var definition = current.OriginalDefinition;
            if (definition.Name == "AggregateRoot" && definition.Arity == 1)
            {
                return true;
            }

            if (context.AggregateRoots.Contains(current.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a base type is the generic aggregate root base.</summary>
    /// <param name="type">The base type as written.</param>
    /// <returns>True when the base is the aggregate root base.</returns>
    private static bool IsAggregateRootBase(TypeSyntax type)
    {
        switch (type)
        {
            case GenericNameSyntax generic:
                return generic.Identifier.ValueText == "AggregateRoot"
                    && generic.TypeArgumentList.Arguments.Count == 1;
            case QualifiedNameSyntax qualified:
                return IsAggregateRootBase(qualified.Right);
            case AliasQualifiedNameSyntax alias:
                return IsAggregateRootBase(alias.Name);
            default:
                return false;
        }
    }

    /// <summary>Whether the declaration is a domain event.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a domain event.</returns>
    private static bool IsDomainEvent(TypeDeclarationSyntax type) =>
        !(type is InterfaceDeclarationSyntax) && HasBaseName(type, "IDomainEvent");

    /// <summary>Whether the symbol is a domain event.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a domain event.</returns>
    private static bool IsDomainEvent(INamedTypeSymbol type) =>
        type.TypeKind != TypeKind.Interface && Implements(type, "IDomainEvent");

    /// <summary>Whether the declaration is an event translator: a class implementing <c>IDomainEventTranslator&lt;T&gt;</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is an event translator.</returns>
    private static bool IsEventTranslator(TypeDeclarationSyntax type) =>
        IsClassLike(type) && !IsNested(type) && HasBaseName(type, "IDomainEventTranslator");

    /// <summary>Whether the symbol is an event translator, from its implemented contract.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is an event translator.</returns>
    private static bool IsEventTranslator(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class && Implements(type, "IDomainEventTranslator");

    /// <summary>
    ///     Whether the declaration is a module part: a hand-written module store class deriving
    ///     <c>DbContext</c> or a derived context base, or named for the context it holds,
    ///     outside Platform and host projects.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The project name holding the type, or null.</param>
    /// <param name="containingLayer">The architecture layer holding the type, or null.</param>
    /// <returns>True when the type is a module part.</returns>
    private static bool IsModulePart(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (!IsClassLike(type) || IsNested(type) || IsPlatformOrHost(SegmentsOf(type), containingProject, containingLayer))
        {
            return false;
        }

        if (type.Identifier.ValueText.EndsWith("DbContext", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var baseType in BaseTypes(type))
        {
            var simple = SyntaxNames.SimpleName(baseType);
            if (simple == "DbContext" || (simple?.EndsWith("DbContext", StringComparison.Ordinal) ?? false))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is a module part, from its base chain or its context name, outside Platform and host projects.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The project name holding the type, or null.</param>
    /// <param name="containingLayer">The architecture layer holding the type, or null.</param>
    /// <returns>True when the type is a module part.</returns>
    private static bool IsModulePart(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null || IsPlatformOrHost(SegmentsOf(type), containingProject, containingLayer))
        {
            return false;
        }

        if (type.Name.EndsWith("DbContext", StringComparison.Ordinal))
        {
            return true;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name == "DbContext" || current.Name.EndsWith("DbContext", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a rule exception.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a rule exception.</returns>
    private static bool IsRuleException(TypeDeclarationSyntax type, KindContext context)
    {
        if (type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AbstractKeyword)))
        {
            return false;
        }

        if (IsOtherPart(type) && context.DomainExceptions.Contains(type.Identifier.ValueText))
        {
            return true;
        }

        foreach (var baseType in BaseTypes(type))
        {
            var name = SyntaxNames.SimpleName(baseType);
            if (name == "DomainException" || context.DomainExceptions.Contains(name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is a rule exception.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a rule exception.</returns>
    private static bool IsRuleException(INamedTypeSymbol type, KindContext context)
    {
        if (type.TypeKind != TypeKind.Class || type.IsAbstract)
        {
            return false;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name == "DomainException" || context.DomainExceptions.Contains(current.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a command, query, or module-operation handler.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a handler.</returns>
    private static bool IsHandler(TypeDeclarationSyntax type) =>
        IsClassLike(type)
        && (HasBaseName(type, "ICommandHandler")
            || HasBaseName(type, "IQueryHandler")
            || (type.Identifier.ValueText.EndsWith("OperationHandler", StringComparison.Ordinal)
                && (HasBaseName(type, "IAsyncMessageHandler") || HasBaseName(type, "IStreamMessageHandler"))));

    /// <summary>Whether the symbol is a command, query, or module-operation handler.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a handler.</returns>
    private static bool IsHandler(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && (Implements(type, "ICommandHandler")
            || Implements(type, "IQueryHandler")
            || (type.Name.EndsWith("OperationHandler", StringComparison.Ordinal)
                && (Implements(type, "IAsyncMessageHandler") || Implements(type, "IStreamMessageHandler"))));

    /// <summary>Whether the declaration is an event handler.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is an event handler.</returns>
    private static bool IsEventHandler(TypeDeclarationSyntax type) =>
        IsClassLike(type)
        && (HasBaseName(type, "IEventHandler") || HasBaseName(type, "IDomainEventReaction"))
        && !IsHostBridgeHandler(type);

    /// <summary>Whether the symbol is an event handler.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is an event handler.</returns>
    private static bool IsEventHandler(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && (Implements(type, "IEventHandler") || Implements(type, "IDomainEventReaction"))
        && !IsHostBridgeHandler(type);

    /// <summary>Whether the declaration is a job host.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a job host.</returns>
    private static bool IsJob(TypeDeclarationSyntax type, string? containingProject, string? containingLayer) =>
        IsClassLike(type) && (
            ((HasBaseName(type, "BackgroundService") || HasBaseName(type, "IHostedService"))
                && HasJobName(type.Identifier.ValueText))
            || (ProjectMatches(containingProject, containingLayer, "Application", "Infrastructure", "Worker")
                && HasBareMark(type, JobPrefix)));

    /// <summary>Whether the symbol is a job host.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a job host.</returns>
    private static bool IsJob(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (HasJobName(type.Name) && current.Name == "BackgroundService")
            {
                return true;
            }
        }

        if (HasJobName(type.Name) && Implements(type, "IHostedService"))
        {
            return true;
        }

        return ProjectMatches(containingProject, containingLayer, "Application", "Infrastructure", "Worker")
            && HasBareMark(type, JobPrefix);
    }

    /// <summary>Whether the name is a job name: it ends in Job or Worker.</summary>
    /// <param name="name">The type name.</param>
    /// <returns>True when the name ends in Job or Worker.</returns>
    private static bool HasJobName(string name) =>
        name.EndsWith("Job", StringComparison.Ordinal) || name.EndsWith("Worker", StringComparison.Ordinal);

    /// <summary>Whether the declaration is a port: a marked interface in an application, ports or infrastructure layer.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a port.</returns>
    private static bool IsPort(TypeDeclarationSyntax type, string? containingProject, string? containingLayer) =>
        type is InterfaceDeclarationSyntax
        && ProjectMatches(containingProject, containingLayer, "Application", "Ports", "Infrastructure")
        && HasExternalSystemMark(type);

    /// <summary>Whether the symbol is a port: a marked interface in an application, ports or infrastructure layer.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a port.</returns>
    private static bool IsPort(INamedTypeSymbol type, string? containingProject, string? containingLayer) =>
        type.TypeKind == TypeKind.Interface
        && ProjectMatches(containingProject, containingLayer, "Application", "Ports", "Infrastructure")
        && HasExternalSystemMark(type);

    /// <summary>
    ///     Whether the declaration is a domain service: a rule-marked class in the domain
    ///     project, or a rule-marked catalog class under <c>Domain/Rulebooks/</c> whose
    ///     layer the folder stack reads as a rulebook set rather than Domain.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a domain service.</returns>
    private static bool IsDomainService(TypeDeclarationSyntax type, string? containingProject, string? containingLayer) =>
        type is ClassDeclarationSyntax
        && HasBareMark(type, RulePrefix)
        && (ProjectMatches(containingProject, containingLayer, "Domain")
            || HasSegmentPair(SegmentsOf(type), "Domain", "Rulebooks"));

    /// <summary>
    ///     Whether the symbol is a domain service: a rule-marked class in the domain
    ///     project, or a rule-marked catalog class under <c>Domain/Rulebooks/</c>.
    /// </summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a domain service.</returns>
    private static bool IsDomainService(INamedTypeSymbol type, string? containingProject, string? containingLayer) =>
        type.TypeKind == TypeKind.Class
        && HasBareMark(type, RulePrefix)
        && (ProjectMatches(containingProject, containingLayer, "Domain")
            || HasSegmentPair(SegmentsOf(type), "Domain", "Rulebooks"));

    /// <summary>Whether the declaration carries an external-system mark.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type carries an external-system mark.</returns>
    private static bool HasExternalSystemMark(TypeDeclarationSyntax type) => HasBareMark(type, ExternalSystemPrefix);

    /// <summary>Whether the symbol carries an external-system mark.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type carries an external-system mark.</returns>
    private static bool HasExternalSystemMark(INamedTypeSymbol type) => HasBareMark(type, ExternalSystemPrefix);

    /// <summary>Whether the declaration is an adapter: a class implementing a marked port.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an adapter.</returns>
    private static bool IsAdapter(TypeDeclarationSyntax type, KindContext context)
    {
        if (!IsClassLike(type))
        {
            return false;
        }

        foreach (var baseType in BaseTypes(type))
        {
            if (context.MarkedPorts.Contains(SyntaxNames.SimpleName(baseType)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is an adapter: a class implementing a marked port.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an adapter.</returns>
    private static bool IsAdapter(INamedTypeSymbol type, KindContext context)
    {
        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (context.MarkedPorts.Contains(contract.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is an endpoint.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is an endpoint.</returns>
    private static bool IsEndpoint(TypeDeclarationSyntax type, string? containingProject, string? containingLayer) =>
        IsClassLike(type)
        && (HasBaseName(type, "IEndpoint")
            || (type.Identifier.ValueText.EndsWith("Endpoint", StringComparison.Ordinal)
                && ProjectMatches(containingProject, containingLayer, "WebApi")));

    /// <summary>Whether the symbol is an endpoint.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is an endpoint.</returns>
    private static bool IsEndpoint(INamedTypeSymbol type, string? containingProject, string? containingLayer) =>
        type.TypeKind == TypeKind.Class
        && (Implements(type, "IEndpoint")
            || (type.Name.EndsWith("Endpoint", StringComparison.Ordinal)
                && ProjectMatches(containingProject, containingLayer, "WebApi")));

    /// <summary>Whether the declaration is a message definition class: it implements a definition contract.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when a base type name ends in Definition.</returns>
    private static bool IsDefinition(TypeDeclarationSyntax type)
    {
        foreach (var baseType in BaseTypes(type))
        {
            if (SyntaxNames.SimpleName(baseType)?.EndsWith("Definition", StringComparison.Ordinal) == true)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is a message definition class: it implements a definition contract.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when an implemented contract name ends in Definition.</returns>
    private static bool IsDefinition(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name.EndsWith("Definition", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a persistence part: a stored, mapped, or configured type under <c>Persistence/</c>, outside platform, hosts, and read-model mappings.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a persistence part.</returns>
    private static bool IsPersistencePart(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (IsNested(type))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return !IsPlatformOrHost(segments, containingProject, containingLayer)
            && HasSegment(segments, "Persistence")
            && !HasSegment(segments, "ReadModels")
            && !HasSegment(segments, "ReadModelMappings");
    }

    /// <summary>Whether the symbol is a persistence part, from its <c>Persistence/</c> placement, outside platform, hosts, and read-model mappings.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a persistence part.</returns>
    private static bool IsPersistencePart(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.ContainingType is not null || type.TypeKind == TypeKind.Enum)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return !IsPlatformOrHost(segments, containingProject, containingLayer)
            && HasSegment(segments, "Persistence")
            && !HasSegment(segments, "ReadModels")
            && !HasSegment(segments, "ReadModelMappings");
    }

    /// <summary>Whether the declaration is a rule table row: a table row type, or a row of a rulebook table.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a rule table row.</returns>
    private static bool IsRuleTableRow(TypeDeclarationSyntax type)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        if (type.Identifier.ValueText.EndsWith("TableRow", StringComparison.Ordinal))
        {
            return true;
        }

        if (!HasSegment(SegmentsOf(type), "Rulebooks"))
        {
            return false;
        }

        foreach (var baseType in BaseTypes(type))
        {
            if (SyntaxNames.SimpleName(baseType).EndsWith("Table", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is a rule table row, from its name or its rulebook base.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a rule table row.</returns>
    private static bool IsRuleTableRow(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        if (type.Name.EndsWith("TableRow", StringComparison.Ordinal))
        {
            return true;
        }

        if (!HasSegment(SegmentsOf(type), "Rulebooks"))
        {
            return false;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name.EndsWith("Table", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether the declaration is a rule table: a top-level class named <c>*RuleTable</c>
    ///     or under <c>Rulebooks/</c>, outside platform and hosts. A catalog class under
    ///     <c>Domain/Rulebooks/</c> that neither carries the name nor derives a rule table
    ///     base is a domain service, not a rule table, so folder placement alone never
    ///     claims it here.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a rule table.</returns>
    private static bool IsRuleTable(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return !IsPlatformOrHost(segments, containingProject, containingLayer)
            && (type.Identifier.ValueText.EndsWith("RuleTable", StringComparison.Ordinal)
                || HasRuleTableBase(type)
                || (HasSegment(segments, "Rulebooks") && !HasSegmentPair(segments, "Domain", "Rulebooks")));
    }

    /// <summary>Whether the symbol is a rule table, from its name, its base chain, or its rulebook placement outside <c>Domain/Rulebooks/</c> catalogs, outside platform and hosts.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a rule table.</returns>
    private static bool IsRuleTable(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return !IsPlatformOrHost(segments, containingProject, containingLayer)
            && (type.Name.EndsWith("RuleTable", StringComparison.Ordinal)
                || HasRuleTableBase(type)
                || (HasSegment(segments, "Rulebooks") && !HasSegmentPair(segments, "Domain", "Rulebooks")));
    }

    /// <summary>Whether a base of the declaration is a rule table base: its simple name ends in <c>RuleTable</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when a base is a rule table.</returns>
    private static bool HasRuleTableBase(TypeDeclarationSyntax type)
    {
        foreach (var baseType in BaseTypes(type))
        {
            if (SyntaxNames.SimpleName(baseType)?.EndsWith("RuleTable", StringComparison.Ordinal) == true)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a base in the symbol base chain is a rule table base.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when a base is a rule table.</returns>
    private static bool HasRuleTableBase(INamedTypeSymbol type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name.EndsWith("RuleTable", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a pipeline handler: a top-level class under <c>Infrastructure/Pipeline/</c> serving one use case.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a pipeline handler.</returns>
    private static bool IsPipelineHandler(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (IsPlatformOrHost(segments, containingProject, containingLayer))
        {
            return false;
        }

        if (HasPipelineHandlerBase(type))
        {
            return true;
        }

        var name = type.Identifier.ValueText;
        var hasHandlerSuffix = name.EndsWith("PipelineHandler", StringComparison.Ordinal)
            || name.EndsWith("PreHandler", StringComparison.Ordinal)
            || name.EndsWith("PostHandler", StringComparison.Ordinal);

        return hasHandlerSuffix
            && (HasSegmentPair(segments, "Infrastructure", "Pipeline")
                || HasSegment(segments, "Infrastructure")
                || ExplicitProjectMatches(containingProject, containingLayer, "Infrastructure"));
    }

    /// <summary>Whether the symbol is a pipeline handler, from its LiteBus pipeline contract or <c>Infrastructure/</c> handler name.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a pipeline handler.</returns>
    private static bool IsPipelineHandler(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (IsPlatformOrHost(segments, containingProject, containingLayer))
        {
            return false;
        }

        if (ImplementsPipelineHandler(type))
        {
            return true;
        }

        var hasHandlerSuffix = type.Name.EndsWith("PipelineHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("PreHandler", StringComparison.Ordinal)
            || type.Name.EndsWith("PostHandler", StringComparison.Ordinal);

        return hasHandlerSuffix
            && (HasSegmentPair(segments, "Infrastructure", "Pipeline")
                || HasSegment(segments, "Infrastructure")
                || ExplicitProjectMatches(containingProject, containingLayer, "Infrastructure"));
    }

    /// <summary>Whether the declaration lists a LiteBus pipeline pre/post handler base interface.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when a base interface names a LiteBus pre-handler or post-handler contract.</returns>
    private static bool HasPipelineHandlerBase(TypeDeclarationSyntax type) =>
        HasBaseName(type, "ICommandPreHandler")
        || HasBaseName(type, "ICommandPostHandler")
        || HasBaseName(type, "IQueryPreHandler")
        || HasBaseName(type, "IQueryPostHandler")
        || HasBaseName(type, "IEventPreHandler")
        || HasBaseName(type, "IEventPostHandler")
        || HasBaseName(type, "IMessagePreHandler")
        || HasBaseName(type, "IMessagePostHandler");

    /// <summary>Whether the symbol implements a LiteBus pipeline pre/post handler interface.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when an implemented interface names a LiteBus pre-handler or post-handler contract.</returns>
    private static bool ImplementsPipelineHandler(INamedTypeSymbol type) =>
        Implements(type, "ICommandPreHandler")
        || Implements(type, "ICommandPostHandler")
        || Implements(type, "IQueryPreHandler")
        || Implements(type, "IQueryPostHandler")
        || Implements(type, "IEventPreHandler")
        || Implements(type, "IEventPostHandler")
        || Implements(type, "IMessagePreHandler")
        || Implements(type, "IMessagePostHandler");

    /// <summary>Whether a type sits in a Platform or Hosts project or folder.</summary>
    /// <param name="segments">The placement segments.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type belongs to Platform or Hosts.</returns>
    private static bool IsPlatformOrHost(IReadOnlyList<string> segments, string? containingProject, string? containingLayer)
    {
        if (containingProject is not null
            && (containingProject.Equals("Platform", StringComparison.Ordinal)
                || containingProject.EndsWith(".Platform", StringComparison.Ordinal)))
        {
            return true;
        }

        if (string.Equals(containingLayer, "Platform", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var segment in segments)
        {
            if (string.Equals(segment, "Platform", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "Hosts", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is an input part: a message or input type outside the web transport folders.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is an input part.</returns>
    private static bool IsInputPart(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (IsNested(type) || type is StructDeclarationSyntax or InterfaceDeclarationSyntax)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (HasSegment(segments, "WebApi") && (HasSegment(segments, "Requests") || HasSegment(segments, "Responses")))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        var isMessage = name.EndsWith("Command", StringComparison.Ordinal)
            || name.EndsWith("Query", StringComparison.Ordinal)
            || name.EndsWith("Operation", StringComparison.Ordinal);
        return HasSegment(segments, "Inputs")
            || (isMessage && HasSegment(segments, "Contracts"))
            || (isMessage && HasSegment(segments, "UseCases"))
            || (isMessage && ExplicitProjectMatches(containingProject, containingLayer, "Application", "Domain"));
    }

    /// <summary>Whether the symbol is an input part, from its <c>Inputs/</c> or contracts placement or its message name.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is an input part.</returns>
    private static bool IsInputPart(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (HasSegment(segments, "WebApi") && (HasSegment(segments, "Requests") || HasSegment(segments, "Responses")))
        {
            return false;
        }

        var isMessage = type.Name.EndsWith("Command", StringComparison.Ordinal)
            || type.Name.EndsWith("Query", StringComparison.Ordinal)
            || type.Name.EndsWith("Operation", StringComparison.Ordinal);
        return HasSegment(segments, "Inputs")
            || (isMessage && HasSegment(segments, "Contracts"))
            || (isMessage && HasSegment(segments, "UseCases"))
            || (isMessage && ExplicitProjectMatches(containingProject, containingLayer, "Application", "Domain"));
    }

    /// <summary>Whether the declaration is an output part: a result or output type outside the web transport folders.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is an output part.</returns>
    private static bool IsOutputPart(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (IsNested(type) || type is StructDeclarationSyntax or InterfaceDeclarationSyntax)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (HasSegment(segments, "WebApi") && HasSegment(segments, "Responses"))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        return HasSegment(segments, "Outputs")
            || ((name.EndsWith("Result", StringComparison.Ordinal) || name.EndsWith("Response", StringComparison.Ordinal))
                && HasSegment(segments, "Contracts"))
            || (name.EndsWith("Result", StringComparison.Ordinal)
                && ExplicitProjectMatches(containingProject, containingLayer, "Application"));
    }

    /// <summary>Whether the symbol is an output part, from its <c>Outputs/</c> placement or its result name.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is an output part.</returns>
    private static bool IsOutputPart(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (HasSegment(segments, "WebApi") && HasSegment(segments, "Responses"))
        {
            return false;
        }

        return HasSegment(segments, "Outputs")
            || ((type.Name.EndsWith("Result", StringComparison.Ordinal) || type.Name.EndsWith("Response", StringComparison.Ordinal))
                && HasSegment(segments, "Contracts"))
            || (type.Name.EndsWith("Result", StringComparison.Ordinal)
                && ExplicitProjectMatches(containingProject, containingLayer, "Application"));
    }

    /// <summary>Whether the declaration is a parser: a parser type in a use-case folder or by its parser contract.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a parser.</returns>
    private static bool IsParser(TypeDeclarationSyntax type, KindContext context, string? containingProject, string? containingLayer)
    {
        if (!IsClassLike(type) || IsNested(type) || HasSegment(SegmentsOf(type), "Ports"))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return (type.Identifier.ValueText.EndsWith("Parser", StringComparison.Ordinal)
                && (HasSegment(segments, "UseCases")
                    || HasSegment(segments, "WebApi")
                    || HasSegment(segments, "ModuleApi")
                    || ExplicitProjectMatches(containingProject, containingLayer, "Application", "WebApi", "ModuleApi", "Mcp", "Worker")))
            || HasBaseName(type, "IParser")
            || HasBaseName(type, "IMessageParser")
            || (IsOtherPart(type) && context.Parsers.Contains(type.Identifier.ValueText))
            || BaseCarries(type, context.Parsers);
    }

    /// <summary>Whether the symbol is a parser, from its name and placement, its contract, or the collected parser names.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a parser.</returns>
    private static bool IsParser(INamedTypeSymbol type, KindContext context, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null || HasSegment(SegmentsOf(type), "Ports"))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return (type.Name.EndsWith("Parser", StringComparison.Ordinal)
                && (HasSegment(segments, "UseCases")
                    || HasSegment(segments, "WebApi")
                    || HasSegment(segments, "ModuleApi")
                    || ExplicitProjectMatches(containingProject, containingLayer, "Application", "WebApi", "ModuleApi", "Mcp", "Worker")))
            || Implements(type, "IParser")
            || Implements(type, "IMessageParser")
            || context.Parsers.Contains(type.Name)
            || BaseChainCarries(type, context.Parsers);
    }

    /// <summary>Whether the declaration is a mappings type: a mappings type in a use-case or web folder.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a mappings type.</returns>
    private static bool IsMappings(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        var name = type.Identifier.ValueText;
        return name.EndsWith("ApiMappings", StringComparison.Ordinal)
            || (name.EndsWith("Mappings", StringComparison.Ordinal)
                && (HasSegment(segments, "UseCases")
                    || HasSegment(segments, "WebApi")
                    || HasSegment(segments, "ModuleApi")
                    || ExplicitProjectMatches(containingProject, containingLayer, "Application", "WebApi", "ModuleApi", "Mcp", "Worker")));
    }

    /// <summary>Whether the symbol is a mappings type, from its name and placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a mappings type.</returns>
    private static bool IsMappings(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return type.Name.EndsWith("ApiMappings", StringComparison.Ordinal)
            || (type.Name.EndsWith("Mappings", StringComparison.Ordinal)
                && (HasSegment(segments, "UseCases")
                    || HasSegment(segments, "WebApi")
                    || HasSegment(segments, "ModuleApi")
                    || ExplicitProjectMatches(containingProject, containingLayer, "Application", "WebApi", "ModuleApi", "Mcp", "Worker")));
    }

    /// <summary>Whether the declaration is a transport part: a request, response, route, or query-string model of the web layer, never a domain type.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a transport part.</returns>
    private static bool IsTransportPart(TypeDeclarationSyntax type, string? containingProject, string? containingLayer)
    {
        if (IsNested(type) || type is StructDeclarationSyntax or InterfaceDeclarationSyntax)
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        if (name == "WorkspaceRoute")
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (HasSegment(segments, "Domain"))
        {
            return false;
        }

        var webContext = HasSegment(segments, "WebApi")
            || ExplicitProjectMatches(containingProject, containingLayer, "WebApi");
        return webContext
            && (HasSegment(segments, "Requests")
                || HasSegment(segments, "Responses")
                || name.EndsWith("Request", StringComparison.Ordinal)
                || name.EndsWith("Response", StringComparison.Ordinal)
                || name.EndsWith("Route", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is a transport part, from its web placement and model name, never for a domain type.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a transport part.</returns>
    private static bool IsTransportPart(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null || type.Name == "WorkspaceRoute")
        {
            return false;
        }

        var segments = SegmentsOf(type);
        if (HasSegment(segments, "Domain"))
        {
            return false;
        }

        var webContext = HasSegment(segments, "WebApi")
            || ExplicitProjectMatches(containingProject, containingLayer, "WebApi");
        return webContext
            && (HasSegment(segments, "Requests")
                || HasSegment(segments, "Responses")
                || type.Name.EndsWith("Request", StringComparison.Ordinal)
                || type.Name.EndsWith("Response", StringComparison.Ordinal)
                || type.Name.EndsWith("Route", StringComparison.Ordinal));
    }

    /// <summary>Whether the declaration is a read-model document: a read-model type under <c>ReadModels/</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a read-model document.</returns>
    private static bool IsReadModelDocument(TypeDeclarationSyntax type)
    {
        if (IsNested(type) || type is StructDeclarationSyntax)
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        var inReadModels = HasSegment(SegmentsOf(type), "ReadModels");
        return (name.EndsWith("ReadModel", StringComparison.Ordinal) && inReadModels)
            || (inReadModels && HasBareMark(type, ReadModelPrefix))
            || (name.EndsWith("ReadModel", StringComparison.Ordinal) && HasBareMark(type, ReadModelPrefix));
    }

    /// <summary>Whether the symbol is a read-model document, from its name and placement or its bare mark.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a read-model document.</returns>
    private static bool IsReadModelDocument(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        var inReadModels = HasSegment(SegmentsOf(type), "ReadModels");
        return (type.Name.EndsWith("ReadModel", StringComparison.Ordinal) && inReadModels)
            || (inReadModels && HasBareMark(type, ReadModelPrefix))
            || (type.Name.EndsWith("ReadModel", StringComparison.Ordinal) && HasBareMark(type, ReadModelPrefix));
    }

    /// <summary>Whether the declaration is a read-model part: a key, row, reader, projection, or persistence type under <c>ReadModels/</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a read-model part.</returns>
    private static bool IsReadModelPart(TypeDeclarationSyntax type)
    {
        if (IsNested(type))
        {
            return false;
        }

        if (!HasSegment(SegmentsOf(type), "ReadModels"))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        if (type is StructDeclarationSyntax)
        {
            return name.EndsWith("Key", StringComparison.Ordinal);
        }

        return name.EndsWith("Key", StringComparison.Ordinal)
            || name.EndsWith("Row", StringComparison.Ordinal)
            || name.EndsWith("Reader", StringComparison.Ordinal)
            || name.EndsWith("Projection", StringComparison.Ordinal)
            || name.EndsWith("Configuration", StringComparison.Ordinal)
            || name.EndsWith("Mapping", StringComparison.Ordinal)
            || name.EndsWith("Mappings", StringComparison.Ordinal)
            || name.EndsWith("Persistence", StringComparison.Ordinal);
    }

    /// <summary>Whether the symbol is a read-model part, from its name and its <c>ReadModels/</c> placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a read-model part.</returns>
    private static bool IsReadModelPart(INamedTypeSymbol type)
    {
        if (type.ContainingType is not null || !HasSegment(SegmentsOf(type), "ReadModels"))
        {
            return false;
        }

        if (type.TypeKind == TypeKind.Struct)
        {
            return type.Name.EndsWith("Key", StringComparison.Ordinal);
        }

        if (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Interface)
        {
            return false;
        }

        return type.Name.EndsWith("Key", StringComparison.Ordinal)
            || type.Name.EndsWith("Row", StringComparison.Ordinal)
            || type.Name.EndsWith("Reader", StringComparison.Ordinal)
            || type.Name.EndsWith("Projection", StringComparison.Ordinal)
            || type.Name.EndsWith("Configuration", StringComparison.Ordinal)
            || type.Name.EndsWith("Mapping", StringComparison.Ordinal)
            || type.Name.EndsWith("Mappings", StringComparison.Ordinal)
            || type.Name.EndsWith("Persistence", StringComparison.Ordinal);
    }

    /// <summary>Whether the declaration is a typed identifier: a typed-id type, or any type in an <c>Identifiers/</c> folder.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a typed identifier.</returns>
    private static bool IsTypedIdentifier(TypeDeclarationSyntax type)
    {
        if (IsNested(type) || type is InterfaceDeclarationSyntax)
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return HasBaseName(type, "ITypedId")
            || HasBaseName(type, "IStronglyTypedId")
            || HasSegment(segments, "Identifiers")
            || (HasSegment(segments, "Contracts")
                && type.Identifier.ValueText.Length > 2
                && type.Identifier.ValueText.EndsWith("Id", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is a typed identifier, from its contracts or its <c>Identifiers/</c> placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a typed identifier.</returns>
    private static bool IsTypedIdentifier(INamedTypeSymbol type)
    {
        if (type.ContainingType is not null || (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        return Implements(type, "ITypedId")
            || Implements(type, "IStronglyTypedId")
            || HasSegment(segments, "Identifiers")
            || (HasSegment(segments, "Contracts")
                && type.Name.Length > 2
                && type.Name.EndsWith("Id", StringComparison.Ordinal));
    }

    /// <summary>Whether the declaration is an aggregate state: a state base or case under <c>States/</c>, or a case deriving a state base.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an aggregate state.</returns>
    private static bool IsAggregateState(TypeDeclarationSyntax type, KindContext context)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        if (!name.EndsWith("State", StringComparison.Ordinal))
        {
            return false;
        }

        if (HasSegment(SegmentsOf(type), "States")
            || (IsOtherPart(type) && context.StateTypes.Contains(name))
            || BaseCarries(type, context.StateTypes))
        {
            return true;
        }

        foreach (var baseType in BaseTypes(type))
        {
            if (SyntaxNames.SimpleName(baseType).EndsWith("State", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is an aggregate state, from its placement, its base, or the collected state names.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an aggregate state.</returns>
    private static bool IsAggregateState(INamedTypeSymbol type, KindContext context)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null || !type.Name.EndsWith("State", StringComparison.Ordinal))
        {
            return false;
        }

        if (HasSegment(SegmentsOf(type), "States")
            || context.StateTypes.Contains(type.Name)
            || BaseChainCarries(type, context.StateTypes))
        {
            return true;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name.EndsWith("State", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is an aggregate part: a child entity, a value or closed set, or a shared contract model.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is an aggregate part.</returns>
    private static bool IsAggregatePart(TypeDeclarationSyntax type)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        if (HasBaseName(type, "Entity"))
        {
            return true;
        }

        var segments = SegmentsOf(type);
        var name = type.Identifier.ValueText;
        return HasSegment(segments, "Entities")
            || HasSegment(segments, "Values")
            || (HasSegment(segments, "Contracts")
                && !HasSegment(segments, "Events")
                && !name.EndsWith("Command", StringComparison.Ordinal)
                && !name.EndsWith("Query", StringComparison.Ordinal)
                && !name.EndsWith("Request", StringComparison.Ordinal)
                && !name.EndsWith("Response", StringComparison.Ordinal)
                && !name.EndsWith("Result", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is an aggregate part, from its entity base or its placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is an aggregate part.</returns>
    private static bool IsAggregatePart(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.OriginalDefinition.Name == "Entity" && current.OriginalDefinition.Arity == 1)
            {
                return true;
            }
        }

        var segments = SegmentsOf(type);
        return HasSegment(segments, "Entities")
            || HasSegment(segments, "Values")
            || (HasSegment(segments, "Contracts")
                && !HasSegment(segments, "Events")
                && !type.Name.EndsWith("Command", StringComparison.Ordinal)
                && !type.Name.EndsWith("Query", StringComparison.Ordinal)
                && !type.Name.EndsWith("Request", StringComparison.Ordinal)
                && !type.Name.EndsWith("Response", StringComparison.Ordinal)
                && !type.Name.EndsWith("Result", StringComparison.Ordinal));
    }

    /// <summary>Whether the declaration is a job part: a schedule under <c>Jobs/</c> or a selection under an application job folder.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a job part.</returns>
    private static bool IsJobPart(TypeDeclarationSyntax type)
    {
        if (IsNested(type) || type is StructDeclarationSyntax)
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        return HasSegment(SegmentsOf(type), "Jobs")
            && (name.EndsWith("Schedule", StringComparison.Ordinal) || name.EndsWith("Selection", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is a job part, from its name and its <c>Jobs/</c> placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a job part.</returns>
    private static bool IsJobPart(INamedTypeSymbol type) =>
        (type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Interface)
        && type.ContainingType is null
        && HasSegment(SegmentsOf(type), "Jobs")
        && (type.Name.EndsWith("Schedule", StringComparison.Ordinal) || type.Name.EndsWith("Selection", StringComparison.Ordinal));

    /// <summary>Whether a simple name is a repository interface name: <c>I</c> followed by a name ending in <c>Repository</c>.</summary>
    /// <param name="name">The simple name.</param>
    /// <returns>True for a repository interface name.</returns>
    private static bool IsRepositoryInterfaceName(string name) =>
        name.Length > "IRepository".Length
        && name.StartsWith("I", StringComparison.Ordinal)
        && name.EndsWith("Repository", StringComparison.Ordinal);

    /// <summary>Whether the declaration is a repository: its interface, or an implementation in a persistence folder.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a repository.</returns>
    private static bool IsRepository(TypeDeclarationSyntax type, KindContext context)
    {
        if (IsNested(type))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        if (type is InterfaceDeclarationSyntax)
        {
            return IsRepositoryInterfaceName(name) || context.Repositories.Contains(name);
        }

        if (!IsClassLike(type))
        {
            return false;
        }

        if (context.Repositories.Contains(name) || BaseCarries(type, context.Repositories))
        {
            return true;
        }

        foreach (var baseType in BaseTypes(type))
        {
            if (IsRepositoryInterfaceName(SyntaxNames.SimpleName(baseType)))
            {
                return true;
            }
        }

        return HasSegment(SegmentsOf(type), "Persistence") && name.EndsWith("Repository", StringComparison.Ordinal);
    }

    /// <summary>Whether the symbol is a repository, from its interface, its contracts, or its persistence placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a repository.</returns>
    private static bool IsRepository(INamedTypeSymbol type, KindContext context)
    {
        if (type.ContainingType is not null)
        {
            return false;
        }

        if (type.TypeKind == TypeKind.Interface)
        {
            return IsRepositoryInterfaceName(type.Name) || context.Repositories.Contains(type.Name);
        }

        if (type.TypeKind != TypeKind.Class)
        {
            return false;
        }

        if (context.Repositories.Contains(type.Name) || BaseChainCarries(type, context.Repositories))
        {
            return true;
        }

        foreach (var face in type.AllInterfaces)
        {
            if (IsRepositoryInterfaceName(face.Name))
            {
                return true;
            }
        }

        return HasSegment(SegmentsOf(type), "Persistence") && type.Name.EndsWith("Repository", StringComparison.Ordinal);
    }

    /// <summary>Whether the declaration is a port part: a model, options, or exception type of a port, under its <c>Models/</c> folder.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a port part.</returns>
    private static bool IsPortPart(TypeDeclarationSyntax type)
    {
        if (IsNested(type))
        {
            return false;
        }

        var segments = SegmentsOf(type);
        var name = type.Identifier.ValueText;
        return HasSegment(segments, "Ports")
            && (HasSegment(segments, "Models")
                || name.EndsWith("Options", StringComparison.Ordinal)
                || name.EndsWith("Exception", StringComparison.Ordinal)
                || name.EndsWith("Outcome", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is a port part, from its name and its <c>Ports/</c> placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a port part.</returns>
    private static bool IsPortPart(INamedTypeSymbol type)
    {
        var segments = SegmentsOf(type);
        return type.ContainingType is null
            && (type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Interface)
            && HasSegment(segments, "Ports")
            && (HasSegment(segments, "Models")
                || type.Name.EndsWith("Options", StringComparison.Ordinal)
                || type.Name.EndsWith("Exception", StringComparison.Ordinal)
                || type.Name.EndsWith("Outcome", StringComparison.Ordinal));
    }

    /// <summary>Whether the declaration is a process orchestrator: a process orchestrator type, or a saga orchestrator under <c>Processes/</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a process orchestrator.</returns>
    private static bool IsProcessOrchestrator(TypeDeclarationSyntax type) =>
        IsClassLike(type)
        && !IsNested(type)
        && (type.Identifier.ValueText.EndsWith("ProcessOrchestrator", StringComparison.Ordinal)
            || (HasBaseName(type, "ISagaOrchestrator") && HasSegment(SegmentsOf(type), "Processes")));

    /// <summary>Whether the symbol is a process orchestrator, from its name or its saga contract under <c>Processes/</c>.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a process orchestrator.</returns>
    private static bool IsProcessOrchestrator(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && type.ContainingType is null
        && (type.Name.EndsWith("ProcessOrchestrator", StringComparison.Ordinal)
            || (Implements(type, "ISagaOrchestrator") && HasSegment(SegmentsOf(type), "Processes")));

    /// <summary>Whether the declaration is a process part: a process state type under <c>Processes/</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a process part.</returns>
    private static bool IsProcessPart(TypeDeclarationSyntax type)
    {
        var name = type.Identifier.ValueText;
        return !IsNested(type)
            && HasSegment(SegmentsOf(type), "Processes")
            && name.EndsWith("State", StringComparison.Ordinal);
    }

    /// <summary>Whether the symbol is a process part, from its name and its <c>Processes/</c> placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a process part.</returns>
    private static bool IsProcessPart(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && type.ContainingType is null
        && HasSegment(SegmentsOf(type), "Processes")
        && type.Name.EndsWith("State", StringComparison.Ordinal);

    /// <summary>Whether the declaration is a contract event: a module or integration event type, in the contracts or by its contract.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a contract event.</returns>
    private static bool IsContractEvent(TypeDeclarationSyntax type)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        return HasBaseName(type, "IModuleEvent")
            || HasBaseName(type, "IIntegrationEvent")
            || HasBaseName(type, "IEvent")
            || name.EndsWith("ModuleEvent", StringComparison.Ordinal)
            || name.EndsWith("IntegrationEvent", StringComparison.Ordinal);
    }

    /// <summary>Whether the symbol is a contract event, from its contracts or its name.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a contract event.</returns>
    private static bool IsContractEvent(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && type.ContainingType is null
        && (Implements(type, "IModuleEvent")
            || Implements(type, "IIntegrationEvent")
            || Implements(type, "IEvent")
            || type.Name.EndsWith("ModuleEvent", StringComparison.Ordinal)
            || type.Name.EndsWith("IntegrationEvent", StringComparison.Ordinal));

    /// <summary>Whether an interface name is a typed pipeline definition contract.</summary>
    /// <param name="name">The simple interface name.</param>
    /// <returns>True for a typed definition contract name.</returns>
    private static bool IsPipelineDefinitionInterface(string name) =>
        name is "IAuthorizationDefinition" or "IAuditDefinition" or "IAuditTargetDefinition"
            or "ITenancyDefinition" or "IIdempotencyDefinition" or "IHoldDefinition";

    /// <summary>Whether the declaration is a pipeline definition: a top-level class beside a message implementing a typed definition contract.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a pipeline definition.</returns>
    private static bool IsPipelineDefinition(TypeDeclarationSyntax type, KindContext context)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        var name = type.Identifier.ValueText;
        if ((IsOtherPart(type) && context.PipelineDefinitions.Contains(name)) || BaseCarries(type, context.PipelineDefinitions))
        {
            return true;
        }

        foreach (var baseType in BaseTypes(type))
        {
            var simple = SyntaxNames.SimpleName(baseType);
            if (IsPipelineDefinitionInterface(simple))
            {
                return true;
            }

            if (simple == "IMessageDefinition"
                && baseType is GenericNameSyntax generic
                && generic.TypeArgumentList.Arguments.Count == 2
                && SyntaxNames.SimpleName(generic.TypeArgumentList.Arguments[1]) is "RequiredAuthorization" or "RequiredSelf")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol is a pipeline definition, from its implemented contracts.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a pipeline definition.</returns>
    private static bool IsPipelineDefinition(INamedTypeSymbol type, KindContext context)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        if (context.PipelineDefinitions.Contains(type.Name) || BaseChainCarries(type, context.PipelineDefinitions))
        {
            return true;
        }

        foreach (var face in type.AllInterfaces)
        {
            if (IsPipelineDefinitionInterface(face.Name))
            {
                return true;
            }

            if (face.Name == "IMessageDefinition"
                && face.TypeArguments.Length == 2
                && face.TypeArguments[1].Name is "RequiredAuthorization" or "RequiredSelf")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a validator: a top-level class implementing a message validator contract, outside <c>Ports/</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a validator.</returns>
    private static bool IsValidator(TypeDeclarationSyntax type, KindContext context)
    {
        if (!IsClassLike(type) || IsNested(type) || HasSegment(SegmentsOf(type), "Ports") || HasBaseName(type, "IValidateOptions"))
        {
            return false;
        }

        return HasBaseName(type, "IValidator")
            || HasBaseName(type, "IMessageValidator")
            || HasBaseName(type, "ICommandValidator")
            || HasBaseName(type, "IQueryValidator")
            || (IsOtherPart(type) && context.Validators.Contains(type.Identifier.ValueText))
            || BaseCarries(type, context.Validators);
    }

    /// <summary>Whether the symbol is a validator, from its implemented contracts.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is a validator.</returns>
    private static bool IsValidator(INamedTypeSymbol type, KindContext context)
    {
        if (type.TypeKind != TypeKind.Class
            || type.ContainingType is not null
            || HasSegment(SegmentsOf(type), "Ports")
            || Implements(type, "IValidateOptions"))
        {
            return false;
        }

        return Implements(type, "IValidator")
            || Implements(type, "IMessageValidator")
            || Implements(type, "ICommandValidator")
            || Implements(type, "IQueryValidator")
            || context.Validators.Contains(type.Name)
            || BaseChainCarries(type, context.Validators);
    }

    /// <summary>Whether the declaration is an MCP tool: a top-level class implementing the MCP tool contract, or a tool under <c>Mcp/</c>.</summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an MCP tool.</returns>
    private static bool IsMcpTool(TypeDeclarationSyntax type, KindContext context)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        return HasBaseName(type, "IMcpTool")
            || (IsOtherPart(type) && context.McpTools.Contains(type.Identifier.ValueText))
            || BaseCarries(type, context.McpTools)
            || (HasSegment(SegmentsOf(type), "Mcp")
                && type.Identifier.ValueText.EndsWith("Tool", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is an MCP tool, from its implemented contracts or its <c>Mcp/</c> placement.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the type is an MCP tool.</returns>
    private static bool IsMcpTool(INamedTypeSymbol type, KindContext context)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        return Implements(type, "IMcpTool")
            || context.McpTools.Contains(type.Name)
            || BaseChainCarries(type, context.McpTools)
            || (HasSegment(SegmentsOf(type), "Mcp") && type.Name.EndsWith("Tool", StringComparison.Ordinal));
    }

    /// <summary>Whether the declaration is a module entry: a top-level class implementing the module contract, outside host and platform code.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a module entry.</returns>
    private static bool IsModuleEntry(TypeDeclarationSyntax type)
    {
        var segments = SegmentsOf(type);
        return IsClassLike(type)
            && !IsNested(type)
            && !HasSegment(segments, "Hosts")
            && !HasSegment(segments, "Platform")
            && HasBaseName(type, "IModule");
    }

    /// <summary>Whether the symbol is a module entry, from its implemented contract.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a module entry.</returns>
    private static bool IsModuleEntry(INamedTypeSymbol type)
    {
        var segments = SegmentsOf(type);
        return type.TypeKind == TypeKind.Class
            && type.ContainingType is null
            && !HasSegment(segments, "Hosts")
            && !HasSegment(segments, "Platform")
            && Implements(type, "IModule");
    }

    /// <summary>
    ///     Whether the declaration is a hoisted payload or structural generated type:
    ///     non-event payload/row types under <c>Events/</c>, payload helpers under <c>States/</c>,
    ///     <c>*Transitions</c>, <c>*Data</c>, <c>*Parsed</c>, <c>*EndpointContract</c>,
    ///     <c>*RefusalFields</c>, <c>*Permissions</c>, or <c>*RefusalCodes</c>.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the declaration matches a hoisted or structural role.</returns>
    private static bool IsHoistedOrStructural(TypeDeclarationSyntax type)
    {
        if (!IsClassLike(type) || IsNested(type))
        {
            return false;
        }

        return IsHoistedOrStructuralName(type.Identifier.ValueText, SegmentsOf(type));
    }

    /// <summary>Whether the symbol is a hoisted payload or structural generated type.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the symbol matches a hoisted or structural role.</returns>
    private static bool IsHoistedOrStructural(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.ContainingType is not null)
        {
            return false;
        }

        return IsHoistedOrStructuralName(type.Name, SegmentsOf(type));
    }

    /// <summary>Shared name-and-folder test for hoisted payload and structural types.</summary>
    /// <param name="name">The simple type name.</param>
    /// <param name="segments">The file path or namespace segments.</param>
    /// <returns>True when the type is a hoisted payload or structural type.</returns>
    private static bool IsHoistedOrStructuralName(string name, IReadOnlyList<string> segments)
    {
        if (name.EndsWith("Parsed", StringComparison.Ordinal)
            || name.EndsWith("EndpointContract", StringComparison.Ordinal)
            || name.EndsWith("RefusalFields", StringComparison.Ordinal)
            || name.EndsWith("Permissions", StringComparison.Ordinal)
            || name.EndsWith("RefusalCodes", StringComparison.Ordinal)
            || name.EndsWith("MessageContract", StringComparison.Ordinal)
            || name.EndsWith("MessageContracts", StringComparison.Ordinal)
            || name.EndsWith("ModuleWiring", StringComparison.Ordinal)
            || name.EndsWith("RefusalWiring", StringComparison.Ordinal)
            || name.EndsWith("EventDecisions", StringComparison.Ordinal)
            || name.EndsWith("OutboxHarvestEntry", StringComparison.Ordinal)
            || name.EndsWith("OutboxWiring", StringComparison.Ordinal)
            || name.EndsWith("ReactionFailurePolicyEntry", StringComparison.Ordinal)
            || name.EndsWith("RecurringJobPolicyEntry", StringComparison.Ordinal)
            || name.EndsWith("RecurringJobWiring", StringComparison.Ordinal)
            || name.EndsWith("RefusalProblemEntry", StringComparison.Ordinal)
            || name.EndsWith("TelemetryWiring", StringComparison.Ordinal)
            || name.EndsWith("UseCaseTelemetry", StringComparison.Ordinal)
            || name.EndsWith("Notification", StringComparison.Ordinal)
            || name.EndsWith("NotificationDeduplicationKey", StringComparison.Ordinal)
            || name.EndsWith("NotificationDispatcher", StringComparison.Ordinal)
            || name.EndsWith("NotificationExpectedTemplate", StringComparison.Ordinal)
            || name.EndsWith("WireRequest", StringComparison.Ordinal)
            || name.EndsWith("WireResponse", StringComparison.Ordinal))
        {
            return true;
        }

        if (HasSegment(segments, "Events")
            && !name.EndsWith("DomainEvent", StringComparison.Ordinal)
            && !name.EndsWith("ModuleEvent", StringComparison.Ordinal)
            && !name.EndsWith("IntegrationEvent", StringComparison.Ordinal))
        {
            return true;
        }

        if (HasSegment(segments, "States") && !name.EndsWith("State", StringComparison.Ordinal))
        {
            return true;
        }

        return HasSegment(segments, "Domain")
            && (name.EndsWith("Transitions", StringComparison.Ordinal)
                || name.EndsWith("Data", StringComparison.Ordinal));
    }

    /// <summary>Whether the declaration is a read-model projection, which is a read-model part even when it also handles the fact.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the type is a projection.</returns>
    private static bool IsReadModelProjection(TypeDeclarationSyntax type)
    {
        var name = type.Identifier.ValueText;
        return IsClassLike(type)
            && !IsNested(type)
            && name.EndsWith("Projection", StringComparison.Ordinal)
            && (HasSegment(SegmentsOf(type), "ReadModels") || name.StartsWith("On", StringComparison.Ordinal));
    }

    /// <summary>Whether the symbol is a read-model projection, which is a read-model part even when it also handles the fact.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True when the type is a projection.</returns>
    private static bool IsReadModelProjection(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class
        && type.ContainingType is null
        && type.Name.EndsWith("Projection", StringComparison.Ordinal)
        && (HasSegment(SegmentsOf(type), "ReadModels") || type.Name.StartsWith("On", StringComparison.Ordinal));

    /// <summary>Whether the type declaration sits inside another type declaration.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the declaration is nested.</returns>
    private static bool IsNested(TypeDeclarationSyntax type) => type.Parent is TypeDeclarationSyntax;

    /// <summary>The folder or namespace segments that place a declaration, from its file path or its namespace.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>The segments in path order.</returns>
    private static IReadOnlyList<string> SegmentsOf(TypeDeclarationSyntax type)
    {
        var path = type.SyntaxTree.FilePath;
        if (!string.IsNullOrEmpty(path))
        {
            return SplitPath(path);
        }

        var segments = new List<string>();
        foreach (var space in type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse())
        {
            segments.AddRange(space.Name.ToString().Split('.'));
        }

        return segments;
    }

    /// <summary>The folder or namespace segments that place a type symbol, from its source path or its namespace.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>The segments in path order.</returns>
    private static IReadOnlyList<string> SegmentsOf(INamedTypeSymbol type)
    {
        var path = FilePathOf(type);
        if (!string.IsNullOrEmpty(path))
        {
            return SplitPath(path!);
        }

        var chain = new List<string>();
        for (var space = type.ContainingNamespace; space is not null && !space.IsGlobalNamespace; space = space.ContainingNamespace)
        {
            chain.Add(space.Name);
        }

        chain.Reverse();
        return chain;
    }

    /// <summary>The source file path of a type symbol, or null when it has none.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>The file path, or null.</returns>
    private static string? FilePathOf(INamedTypeSymbol type)
    {
        foreach (var location in type.Locations)
        {
            if (location.SourceTree is { } tree && !string.IsNullOrEmpty(tree.FilePath))
            {
                return tree.FilePath;
            }
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath;
            if (!string.IsNullOrEmpty(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>Splits a file path into segments on either separator.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The path segments.</returns>
    private static string[] SplitPath(string path) => path.Replace('\\', '/').Split('/');

    /// <summary>Whether the segments hold the folder name, compared case-insensitively.</summary>
    /// <param name="segments">The placement segments.</param>
    /// <param name="name">The folder name.</param>
    /// <returns>True when one segment matches.</returns>
    private static bool HasSegment(IReadOnlyList<string> segments, string name)
    {
        foreach (var segment in segments)
        {
            if (string.Equals(segment, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the segments hold the two folder names side by side.</summary>
    /// <param name="segments">The placement segments.</param>
    /// <param name="first">The outer folder name.</param>
    /// <param name="second">The inner folder name.</param>
    /// <returns>True when the pair sits side by side.</returns>
    private static bool HasSegmentPair(IReadOnlyList<string> segments, string first, string second)
    {
        for (var index = 0; index + 1 < segments.Count; index++)
        {
            if (string.Equals(segments[index], first, StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[index + 1], second, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the known project or layer explicitly names one of the projects, unlike a null project that matches all.</summary>
    /// <param name="containingProject">The short project name, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <param name="shortNames">The project names that match.</param>
    /// <returns>True when the project or the layer names one of them.</returns>
    private static bool ExplicitProjectMatches(string? containingProject, string? containingLayer, params string[] shortNames)
    {
        foreach (var shortName in shortNames)
        {
            if (containingLayer is not null && LayerMatches(containingLayer, shortName))
            {
                return true;
            }

            if (containingProject is not null
                && (containingProject.Equals(shortName, StringComparison.Ordinal)
                    || containingProject.EndsWith("." + shortName, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration is a host composition bridge handler, which is technical host code, not an event handler.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True for a <c>Bridge*</c> handler under <c>Hosts/</c>.</returns>
    private static bool IsHostBridgeHandler(TypeDeclarationSyntax type) =>
        type.Identifier.ValueText.StartsWith("Bridge", StringComparison.Ordinal)
        && HasSegment(SegmentsOf(type), "Hosts");

    /// <summary>Whether the symbol is a host composition bridge handler, which is technical host code, not an event handler.</summary>
    /// <param name="type">The type symbol.</param>
    /// <returns>True for a <c>Bridge*</c> handler under <c>Hosts/</c>.</returns>
    private static bool IsHostBridgeHandler(INamedTypeSymbol type) =>
        type.Name.StartsWith("Bridge", StringComparison.Ordinal)
        && HasSegment(SegmentsOf(type), "Hosts");

    /// <summary>Whether a base type or implemented interface of the symbol is one of the known names.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="known">The known base names.</param>
    /// <returns>True when a base or interface carries a known name.</returns>
    private static bool BaseChainCarries(INamedTypeSymbol type, IReadOnlyCollection<string> known)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (known.Contains(current.Name))
            {
                return true;
            }
        }

        foreach (var face in type.AllInterfaces)
        {
            if (known.Contains(face.Name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether the declaration carries a bare mark with the record id prefix: a mark
    ///     with no facet. A faceted mark never proves the element's own kind, so it cannot
    ///     trick the reader into classifying a supporting class as a primary kind.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="prefix">The record id prefix.</param>
    /// <returns>True when the type carries such a bare mark.</returns>
    private static bool HasBareMark(TypeDeclarationSyntax type, string prefix)
    {
        foreach (var mark in MarkReader.Read(type))
        {
            if (mark.ProvesImplementation && mark.RecordId.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the symbol carries a bare mark with the record id prefix.</summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="prefix">The record id prefix.</param>
    /// <returns>True when the type carries such a bare mark.</returns>
    private static bool HasBareMark(INamedTypeSymbol type, string prefix)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (BareAttributeMark(attribute, prefix))
            {
                return true;
            }
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MemberDeclarationSyntax member)
            {
                foreach (var mark in MarkReader.Read(member))
                {
                    if (mark.ProvesImplementation && mark.RecordId.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Whether the attribute is a bare mark with the record id prefix.</summary>
    /// <param name="attribute">The attribute to read.</param>
    /// <param name="prefix">The record id prefix.</param>
    /// <returns>True when the attribute carries such a bare mark.</returns>
    private static bool BareAttributeMark(AttributeData attribute, string prefix)
    {
        if (!MarkVerbNames.TryParseAttributeName(attribute.AttributeClass?.Name, out var verb))
        {
            return false;
        }

        if (!IsGeneratedMarkAttribute(attribute.AttributeClass))
        {
            return false;
        }

        string? value = null;
        if (attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is string positional)
        {
            value = positional.Trim();
        }
        else
        {
            foreach (var named in attribute.NamedArguments)
            {
                if (named.Value.Value is string namedValue)
                {
                    value = namedValue.Trim();
                    break;
                }
            }
        }

        if (value is null)
        {
            return false;
        }

        var mark = new Mark(value, MarkStyle.Attribute, verb, 1, default(TextSpan));
        return mark.ProvesImplementation && mark.RecordId.StartsWith(prefix, StringComparison.Ordinal);
    }

    /// <summary>Whether the attribute type is a generated mark attribute in the <c>LiteSpec</c> namespace.</summary>
    /// <param name="attribute">The attribute type, or null.</param>
    /// <returns>True when the attribute type is a generated mark attribute.</returns>
    private static bool IsGeneratedMarkAttribute(INamedTypeSymbol? attribute) =>
        attribute is not null
        && attribute.ContainingNamespace is { } space
        && space.ContainingNamespace is { IsGlobalNamespace: true }
        && space.Name == "LiteSpec";

    /// <summary>
    ///     Whether the type declaration is a technical class: a top-level class in an
    ///     outer-layer project that declares an ordinary method, excluding generated
    ///     code, migrations, model snapshots, and message definition classes, which
    ///     take no mark. A null project leaves the class unrecognized: without a
    ///     project name no layer can be confirmed. A partial part reads through the
    ///     context names the host collected, so partial parts count as one class.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a technical class.</returns>
    private static bool IsTechnical(TypeDeclarationSyntax type, KindContext context, string? containingProject, string? containingLayer)
    {
        // A composition type under Platform/Rulebooks is technical by its placement
        // even when the host states no project: the platform folder names the layer.
        var segments = SegmentsOf(type);
        var platformRulebook = HasSegment(segments, "Platform") && HasSegment(segments, "Rulebooks");

        if (type.Parent is TypeDeclarationSyntax
            || (!platformRulebook
                && (containingProject is null
                    || !ProjectMatches(containingProject, containingLayer, "Application", "ReadModels", "Infrastructure", "WebApi", "ModuleApi", "Mcp", "Worker", "Platform"))))
        {
            return false;
        }

        var isGeneratedSettingAccessor = type.Identifier.ValueText.EndsWith("SettingAccessor", StringComparison.Ordinal)
            && HasBareMark(type, SettingPrefix);

        if (((IsGeneratedFile(type.SyntaxTree) || HasGeneratedCodeAttribute(type)) && !isGeneratedSettingAccessor)
            || IsMigration(type)
            || IsDefinition(type))
        {
            return false;
        }

        // An integration event contract and a view type are technical by their mark: a record,
        // an interface or a class with no method carries it, as the mark names the type's role.
        if (HasBareMark(type, IntegrationEventPrefix) || HasBareMark(type, ReadModelPrefix))
        {
            return true;
        }

        if (type is not ClassDeclarationSyntax)
        {
            return false;
        }

        // An options class binds a keyed setting with properties alone, so its setting mark makes it technical.
        return DeclaresOrdinaryMethod(type)
            || HasBareMark(type, SettingPrefix)
            || (platformRulebook && HasBareMark(type, RulebookPrefix))
            || (IsOtherPart(type) && context.TechnicalClasses.Contains(type.Identifier.ValueText));
    }

    /// <summary>
    ///     Whether the type symbol is a technical class: a top-level non-record class
    ///     in an outer-layer project that declares an ordinary method, excluding
    ///     generated code, migrations, model snapshots, and message definition
    ///     classes, which take no mark. Partial parts merge in the symbol, so no
    ///     context names are needed.
    /// </summary>
    /// <param name="type">The type symbol.</param>
    /// <param name="containingProject">The short project name holding the type, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <returns>True when the type is a technical class.</returns>
    private static bool IsTechnical(INamedTypeSymbol type, string? containingProject, string? containingLayer)
    {
        var segments = SegmentsOf(type);
        var platformRulebook = HasSegment(segments, "Platform") && HasSegment(segments, "Rulebooks");

        if (type.TypeKind != TypeKind.Class
            || type.IsRecord
            || type.ContainingType is not null
            || (!platformRulebook
                && (containingProject is null
                    || !ProjectMatches(containingProject, containingLayer, "Application", "ReadModels", "Infrastructure", "WebApi", "ModuleApi", "Mcp", "Worker", "Platform")))
            || IsDefinition(type))
        {
            return false;
        }

        var isGeneratedSettingAccessor = type.Name.EndsWith("SettingAccessor", StringComparison.Ordinal)
            && HasBareMark(type, SettingPrefix);

        foreach (var attribute in type.GetAttributes())
        {
            var name = attribute.AttributeClass?.Name;

            if (name is not null && SyntaxNames.StripAttributeSuffix(name) == "GeneratedCode" && !isGeneratedSettingAccessor)
            {
                return false;
            }
        }

        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name is "Migration" or "ModelSnapshot")
            {
                return false;
            }
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (IsGeneratedFile(reference.SyntaxTree) && !isGeneratedSettingAccessor)
            {
                return false;
            }
        }

        if (HasBareMark(type, SettingPrefix) || (platformRulebook && HasBareMark(type, RulebookPrefix)))
        {
            return true;
        }

        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method
                && method.MethodKind == MethodKind.Ordinary
                && !method.IsImplicitlyDeclared)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the declaration holds an ordinary method directly: any method declaration.</summary>
    /// <param name="type">The type declaration.</param>
    /// <returns>True when the declaration holds an ordinary method directly.</returns>
    private static bool DeclaresOrdinaryMethod(TypeDeclarationSyntax type)
    {
        foreach (var member in type.Members)
        {
            if (member is MethodDeclarationSyntax)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the method carries a test attribute.</summary>
    /// <param name="method">The method declaration.</param>
    /// <returns>True when the method is a test method.</returns>
    private static bool IsTestMethod(MethodDeclarationSyntax method)
    {
        foreach (var list in method.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                var simple = SyntaxNames.SimpleName(attribute.Name);
                if (simple is not null && TestAttributeNames.Contains(SyntaxNames.StripAttributeSuffix(simple)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether the method symbol carries a test attribute.</summary>
    /// <param name="method">The method symbol.</param>
    /// <returns>True when the method is a test method.</returns>
    private static bool IsTestMethod(IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            var name = attribute.AttributeClass?.Name;
            if (name is not null && TestAttributeNames.Contains(SyntaxNames.StripAttributeSuffix(name)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the method is an aggregate act: a public method of an aggregate root that raises, assigns, or carries a mark.</summary>
    /// <param name="method">The method declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the method is an aggregate method.</returns>
    private static bool IsAggregateMethod(MethodDeclarationSyntax method, KindContext context)
    {
        if (!method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword)))
        {
            return false;
        }

        if (method.Parent is not TypeDeclarationSyntax parent || !IsAggregateRoot(parent, context))
        {
            return false;
        }

        // A method that assigns state without raising an event is still an act:
        // the assignment is what recognizes it, and the mark it carries names its use case.
        // A method that neither raises nor assigns is recognized once it carries a mark.
        return RaisesEvent(method, parent) || StateChanges.Changes(method, parent) || MarkReader.Read(method).Count > 0;
    }

    /// <summary>Whether the method symbol is an aggregate act.</summary>
    /// <param name="method">The method symbol.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>True when the method is an aggregate method.</returns>
    private static bool IsAggregateMethod(IMethodSymbol method, KindContext context)
    {
        if (method.DeclaredAccessibility != Accessibility.Public)
        {
            return false;
        }

        if (!IsAggregateRoot(method.ContainingType, context))
        {
            return false;
        }

        foreach (var reference in method.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is MethodDeclarationSyntax declaration
                && declaration.Parent is TypeDeclarationSyntax parent
                && (RaisesEvent(declaration, parent) || StateChanges.Changes(declaration, parent) || MarkReader.Read(declaration).Count > 0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the method raises a domain event.</summary>
    /// <param name="method">The method declaration.</param>
    /// <param name="parent">The type declaring the method.</param>
    /// <returns>True when the method raises an event.</returns>
    private static bool RaisesEvent(MethodDeclarationSyntax method, TypeDeclarationSyntax parent) =>
        RaisedEvents.Of(method, parent).Count != 0;

    /// <summary>
    ///     The kind a type carries through a base declared in another file: a handler, event
    ///     handler, job or domain event whose contract the host's cross-file closure names.
    ///     Null when the type carries no such contract or fails the kind's shape.
    /// </summary>
    /// <param name="type">The type declaration.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <returns>The transitive kind, or null when the type carries none.</returns>
    private static CodeKind? TransitiveKindOf(TypeDeclarationSyntax type, KindContext context)
    {
        var name = type.Identifier.ValueText;

        if (type is not InterfaceDeclarationSyntax
            && ((IsOtherPart(type) && context.DomainEvents.Contains(name)) || BaseCarries(type, context.DomainEvents)))
        {
            return CodeKind.DomainEvent;
        }

        if (IsClassLike(type)
            && ((IsOtherPart(type) && (context.CommandHandlers.Contains(name) || context.QueryHandlers.Contains(name)))
                || BaseCarries(type, context.CommandHandlers)
                || BaseCarries(type, context.QueryHandlers)))
        {
            return CodeKind.Handler;
        }

        if (IsClassLike(type)
            && ((IsOtherPart(type) && context.EventHandlers.Contains(name)) || BaseCarries(type, context.EventHandlers)))
        {
            return CodeKind.EventHandler;
        }

        if (IsClassLike(type)
            && HasJobName(name)
            && ((IsOtherPart(type) && context.JobHosts.Contains(name)) || BaseCarries(type, context.JobHosts)))
        {
            return CodeKind.Job;
        }

        return null;
    }

    /// <summary>Whether the containing project or layer is one of the named projects.</summary>
    /// <param name="containingProject">The short project name, or null when unknown.</param>
    /// <param name="containingLayer">The layer holding the type, or null when unknown.</param>
    /// <param name="shortNames">The project names that match.</param>
    /// <returns>True when the project or the layer matches; a null project matches every name.</returns>
    private static bool ProjectMatches(string? containingProject, string? containingLayer, params string[] shortNames)
    {
        if (containingProject is null)
        {
            return true;
        }

        foreach (var shortName in shortNames)
        {
            if (containingProject.Equals(shortName, StringComparison.Ordinal)
                || containingProject.EndsWith("." + shortName, StringComparison.Ordinal))
            {
                return true;
            }

            if (containingLayer is not null && LayerMatches(containingLayer, shortName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the layer answers for the project name.</summary>
    /// <param name="layer">The layer holding the type.</param>
    /// <param name="shortName">The project name to match.</param>
    /// <returns>True when the layer answers for the project name.</returns>
    private static bool LayerMatches(string layer, string shortName) =>
        layer == shortName;
}
