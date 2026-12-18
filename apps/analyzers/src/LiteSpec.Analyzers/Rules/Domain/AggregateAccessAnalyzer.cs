using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Domain;

/// <summary>LS1014: a file outside an aggregate's Domain folder constructs no type from that folder, the root's input types and typed ids aside.</summary>
/// <follows>litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AggregateAccessAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS1014);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the aggregate access analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        var contracts = new ConcurrentDictionary<INamedTypeSymbol, HashSet<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
        context.RegisterOperationAction(c => AnalyzeCreation(c, scope, map, contracts), OperationKind.ObjectCreation);
    }

    /// <summary>Analyzes the creation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="contracts">The types each implementing type may build, by the interfaces it implements.</param>
    private static void AnalyzeCreation(OperationAnalysisContext context, FileScope scope, CodeMap map, ConcurrentDictionary<INamedTypeSymbol, HashSet<INamedTypeSymbol>> contracts)
    {
        if (context.Operation.Syntax is null || !scope.AppliesTo(context.Operation.Syntax.SyntaxTree))
        {
            return;
        }

        if (((IObjectCreationOperation)context.Operation).Type is not INamedTypeSymbol created)
        {
            return;
        }

        if (CodeMap.SourceFileOf(created, context.Compilation) is not string declared
            || map.AggregateOf(declared) is not string aggregate)
        {
            return;
        }

        var file = context.Operation.Syntax.SyntaxTree.FilePath;
        if (map.AggregateOf(file) is string home && home.Equals(aggregate, StringComparison.Ordinal))
        {
            return;
        }

        if (IsAllowed(created, aggregate, context.Compilation, file))
        {
            return;
        }

        // A repository or an adapter builds what the interface it implements returns: a repository query
        // result declared beside the aggregate, a port result the module Domain defines.
        if (context.ContainingSymbol?.ContainingType is INamedTypeSymbol builder
            && contracts.GetOrAdd(builder, type => ContractTypesOf(type, context.Compilation)).Contains(created.OriginalDefinition))
        {
            return;
        }

        // The aggregate's own repository, and any same-module message handler, may throw the
        // not-found refusal the aggregate declares: the handler cannot ask a repository to
        // refuse for it, and the repository is the one other place that load lives.
        if (context.ContainingSymbol?.ContainingType is INamedTypeSymbol thrower
            && IsRefusalThrowAllowed(thrower, created, aggregate, context.Compilation))
        {
            return;
        }

        // A Domain service holds a rule that spans aggregates: it returns the values it computes and throws the refusal
        // of the rule's aggregate, but never builds a root or an entity, which only the root builds.
        if (IsServiceFile(file) && !Aggregates.IsRoot(created) && !Aggregates.IsEntity(created))
        {
            return;
        }

        var location = context.Operation.Syntax is ObjectCreationExpressionSyntax creation
            ? creation.Type.GetLocation()
            : context.Operation.Syntax.GetLocation();
        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS1014, location, created.Name, CodeMap.FolderName(aggregate)));
    }

    /// <summary>Returns the types the source interfaces the type implements reach through their member signatures.</summary>
    /// <param name="type">The type that constructs.</param>
    /// <param name="compilation">The compilation whose source types the reach follows.</param>
    /// <returns>The reachable types by original definition.</returns>
    private static HashSet<INamedTypeSymbol> ContractTypesOf(INamedTypeSymbol type, Compilation compilation)
    {
        var interfaces = new List<INamedTypeSymbol>();
        foreach (var face in type.AllInterfaces)
        {
            if (CodeMap.SourceFileOf(face, compilation) is not null)
            {
                interfaces.Add(face.OriginalDefinition);
            }
        }

        return SignatureReach.Of(interfaces, compilation);
    }

    /// <summary>Returns true when the file sits in a module's Domain/Services/ folder; otherwise false.</summary>
    /// <param name="file">The path of the constructing file.</param>
    /// <returns>True for a Domain service file.</returns>
    private static bool IsServiceFile(string file) =>
        file.Replace('\\', '/').IndexOf("/Domain/Services/", StringComparison.Ordinal) >= 0;

    /// <summary>Returns true when the created type is a Domain exception declared in the aggregate's Exceptions folder; otherwise false.</summary>
    /// <param name="created">The constructed type.</param>
    /// <param name="aggregate">The aggregate folder holding the constructed type.</param>
    /// <param name="compilation">The compilation whose source types the check reads.</param>
    /// <returns>True for a refusal of the aggregate.</returns>
    private static bool IsAggregateRefusal(INamedTypeSymbol created, string aggregate, Compilation compilation) =>
        CodeMap.SourceFileOf(created, compilation) is string declared
        && declared.Replace('\\', '/').StartsWith(aggregate + "/Exceptions/", StringComparison.Ordinal)
        && Aggregates.IsException(created);

    /// <summary>Returns true when the constructing type may throw the aggregate refusal: it is the aggregate's own repository, or a same-module message handler; otherwise false.</summary>
    /// <param name="builder">The type that constructs.</param>
    /// <param name="created">The constructed type.</param>
    /// <param name="aggregate">The aggregate folder holding the constructed type.</param>
    /// <param name="compilation">The compilation whose source types the refusal check reads.</param>
    /// <returns>True when a repository of the aggregate or a same-module handler builds its refusal.</returns>
    private static bool IsRefusalThrowAllowed(INamedTypeSymbol builder, INamedTypeSymbol created, string aggregate, Compilation compilation)
    {
        if (!IsAggregateRefusal(created, aggregate, compilation))
        {
            return false;
        }

        // An Application handler or a mappings class never constructs a DomainException refusal
        // itself: the aggregate act or the repository refuses. A repository of the aggregate
        // keeps throwing its not-found refusal below.
        if (created.Name.IndexOf("DomainException", StringComparison.Ordinal) >= 0
            && (builder.Name.EndsWith("Mappings", StringComparison.Ordinal)
                || (IsMessageHandler(builder) && IsApplicationType(builder, compilation))))
        {
            return false;
        }

        if (IsMessageHandler(builder) && IsSameModule(builder, aggregate, compilation))
        {
            return true;
        }

        foreach (var face in builder.AllInterfaces)
        {
            var definition = face.OriginalDefinition;
            if (!definition.Name.StartsWith("I", StringComparison.Ordinal)
                || !definition.Name.EndsWith("Repository", StringComparison.Ordinal))
            {
                continue;
            }

            if (Aggregates.DeclaredIn(definition, aggregate))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is a message handler: it implements a command, query, or event handler contract or a domain event reaction, or its name ends in CommandHandler, QueryHandler, or EventHandler; otherwise false.</summary>
    /// <param name="builder">The type that constructs.</param>
    /// <returns>True for a message handler type.</returns>
    private static bool IsMessageHandler(INamedTypeSymbol builder)
    {
        if (builder.Name.EndsWith("CommandHandler", StringComparison.Ordinal)
            || builder.Name.EndsWith("QueryHandler", StringComparison.Ordinal)
            || builder.Name.EndsWith("EventHandler", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var face in builder.AllInterfaces)
        {
            if (face.Name.Equals("ICommandHandler", StringComparison.Ordinal)
                || face.Name.Equals("IQueryHandler", StringComparison.Ordinal)
                || face.Name.Equals("IEventHandler", StringComparison.Ordinal)
                || face.Name.Equals("IDomainEventReaction", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is declared in the same module as the aggregate: its file sits under the module folder that holds the aggregate Domain folder; otherwise false.</summary>
    /// <param name="builder">The type that constructs.</param>
    /// <param name="aggregate">The aggregate folder holding the constructed type.</param>
    /// <param name="compilation">The compilation whose source files place the type.</param>
    /// <returns>True when the type belongs to the aggregate module.</returns>
    private static bool IsSameModule(INamedTypeSymbol builder, string aggregate, Compilation compilation)
    {
        var domainAt = aggregate.IndexOf("/Domain/", StringComparison.Ordinal);
        if (domainAt < 0)
        {
            return false;
        }

        var module = aggregate.Substring(0, domainAt);
        return CodeMap.SourceFileOf(builder, compilation) is string declared
            && declared.Replace('\\', '/').StartsWith(module + "/", StringComparison.Ordinal);
    }

    /// <summary>Returns true when the constructing type sits in an Application folder; otherwise false.</summary>
    /// <param name="builder">The type that constructs.</param>
    /// <param name="compilation">The compilation whose source files place the type.</param>
    /// <returns>True when a declaring file sits under an Application folder.</returns>
    private static bool IsApplicationType(INamedTypeSymbol builder, Compilation compilation) =>
        CodeMap.SourceFileOf(builder, compilation) is string declared
        && IsApplicationFile(declared);

    /// <summary>Returns true when the file sits under an Application folder; otherwise false.</summary>
    /// <param name="file">The path of the constructing file.</param>
    /// <returns>True for an Application file.</returns>
    private static bool IsApplicationFile(string file)
    {
        var normalized = file.Replace('\\', '/');
        return normalized.StartsWith("Application/", StringComparison.Ordinal)
            || normalized.IndexOf("/Application/", StringComparison.Ordinal) >= 0;
    }

    /// <summary>Returns true when the aggregate type may be constructed outside its folder; otherwise false.</summary>
    /// <param name="created">The constructed type.</param>
    /// <param name="aggregate">The aggregate folder holding the constructed type.</param>
    /// <param name="compilation">The compilation whose source types the input reach follows.</param>
    /// <param name="file">The path of the constructing file.</param>
    /// <returns>True for an input type, a value record an Application file builds, or a typed id.</returns>
    private static bool IsAllowed(INamedTypeSymbol created, string aggregate, Compilation compilation, string file)
    {
        if (created.Name.EndsWith("Id", StringComparison.Ordinal) || ImplementsStronglyTypedId(created))
        {
            return true;
        }

        if (IsApplicationValueConstruction(created, aggregate, compilation, file))
        {
            return true;
        }

        return IsInputType(created, aggregate, compilation);
    }

    /// <summary>Returns true when an Application handler, parser, or mapping constructs an immutable Domain value record or a Domain service model record; otherwise false.</summary>
    /// <param name="created">The constructed type.</param>
    /// <param name="aggregate">The aggregate folder holding the constructed type.</param>
    /// <param name="compilation">The compilation whose source types the check reads.</param>
    /// <param name="file">The path of the constructing file.</param>
    /// <returns>True for an immutable record under the aggregate Values folder or a Domain service Models folder, built from Application.</returns>
    private static bool IsApplicationValueConstruction(INamedTypeSymbol created, string aggregate, Compilation compilation, string file)
    {
        if (!IsApplicationFile(file)
            || Aggregates.IsRoot(created)
            || Aggregates.IsEntity(created)
            || !IsImmutableRecord(created)
            || CodeMap.SourceFileOf(created, compilation) is not string declared)
        {
            return false;
        }

        var normalized = declared.Replace('\\', '/');
        if (normalized.StartsWith(aggregate + "/Values/", StringComparison.Ordinal))
        {
            return true;
        }

        var servicesAt = normalized.IndexOf("/Domain/Services/", StringComparison.Ordinal);
        return servicesAt >= 0 && normalized.IndexOf("/Models/", servicesAt, StringComparison.Ordinal) >= 0;
    }

    /// <summary>Returns true when the type is a record whose data a caller cannot mutate after construction; otherwise false.</summary>
    /// <param name="created">The constructed type.</param>
    /// <returns>True for a record with no settable property and no mutable instance field.</returns>
    private static bool IsImmutableRecord(INamedTypeSymbol created)
    {
        if (!created.IsRecord)
        {
            return false;
        }

        foreach (var member in created.GetMembers())
        {
            if (member is IPropertySymbol { IsStatic: false } property
                && property.SetMethod is not null
                && !property.SetMethod.IsInitOnly)
            {
                return false;
            }

            if (member is IFieldSymbol { IsStatic: false, IsReadOnly: false } field
                && field.Name.IndexOf("k__BackingField", StringComparison.Ordinal) < 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when the type implements the strongly typed identifier contract; otherwise false.</summary>
    /// <param name="created">The constructed type.</param>
    /// <returns>True when an implemented contract is the strongly typed identifier.</returns>
    private static bool ImplementsStronglyTypedId(INamedTypeSymbol created)
    {
        foreach (var contract in created.AllInterfaces)
        {
            if (contract.Name.Equals("IStronglyTypedId", StringComparison.Ordinal)
                || contract.Name.Equals("ITypedId", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is an input of the aggregate root's public factories or methods, or of the public methods of a Domain service of the module, followed transitively through input properties, constructor parameters and type arguments; otherwise false.</summary>
    /// <param name="created">The constructed type.</param>
    /// <param name="aggregate">The aggregate folder holding the constructed type.</param>
    /// <param name="compilation">The compilation whose source types the input reach follows.</param>
    /// <returns>True when the root or a Domain service reaches the type from a public method parameter.</returns>
    private static bool IsInputType(INamedTypeSymbol created, string aggregate, Compilation compilation)
    {
        var seeds = new List<ITypeSymbol>();
        for (var space = created.ContainingNamespace; space is not null && !space.IsGlobalNamespace; space = space.ContainingNamespace)
        {
            foreach (var candidate in space.GetTypeMembers())
            {
                if (!Aggregates.IsRoot(candidate) || !Aggregates.DeclaredIn(candidate, aggregate))
                {
                    continue;
                }

                AddMethodInputs(candidate, constructors: true, seeds);
                if (space.ContainingNamespace is INamespaceSymbol domain)
                {
                    AddServiceInputs(domain, compilation, seeds);
                }
            }
        }

        if (seeds.Count == 0)
        {
            return false;
        }

        return SignatureReach.InputsOf(seeds, compilation).Contains(created.OriginalDefinition);
    }

    /// <summary>Adds the parameter types of the type's public methods to the seeds.</summary>
    /// <param name="type">The root or Domain service whose method inputs count.</param>
    /// <param name="constructors">Whether public constructor parameters count: a root's do, a Domain service's injected collaborators do not.</param>
    /// <param name="seeds">The input seeds being collected.</param>
    private static void AddMethodInputs(INamedTypeSymbol type, bool constructors, List<ITypeSymbol> seeds)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method
                && !method.IsImplicitlyDeclared
                && method.AssociatedSymbol is null
                && (constructors || method.MethodKind != MethodKind.Constructor)
                && method.DeclaredAccessibility == Accessibility.Public)
            {
                foreach (var parameter in method.Parameters)
                {
                    seeds.Add(parameter.Type);
                }
            }
        }
    }

    /// <summary>Adds the method inputs of every Domain service declared in the module's Domain/Services/ folder or its concept folders to the seeds.</summary>
    /// <param name="domain">The module Domain namespace that holds the aggregate namespace.</param>
    /// <param name="compilation">The compilation whose source files place each service.</param>
    /// <param name="seeds">The input seeds being collected.</param>
    private static void AddServiceInputs(INamespaceSymbol domain, Compilation compilation, List<ITypeSymbol> seeds)
    {
        foreach (var services in domain.GetNamespaceMembers())
        {
            if (!services.Name.Equals("Services", StringComparison.Ordinal))
            {
                continue;
            }

            AddNamespaceServiceInputs(services, compilation, seeds);
        }
    }

    /// <summary>Adds the method inputs of every Domain service in a Services namespace and the namespaces nested in it, so a concept folder with its own namespace counts too.</summary>
    /// <param name="services">The Services namespace or one nested in it.</param>
    /// <param name="compilation">The compilation whose source files place each service.</param>
    /// <param name="seeds">The input seeds being collected.</param>
    private static void AddNamespaceServiceInputs(INamespaceSymbol services, Compilation compilation, List<ITypeSymbol> seeds)
    {
        foreach (var service in services.GetTypeMembers())
        {
            if (CodeMap.SourceFileOf(service, compilation) is string file && IsServiceFile(file))
            {
                AddMethodInputs(service, constructors: false, seeds);
            }
        }

        foreach (var nested in services.GetNamespaceMembers())
        {
            AddNamespaceServiceInputs(nested, compilation, seeds);
        }
    }
}
