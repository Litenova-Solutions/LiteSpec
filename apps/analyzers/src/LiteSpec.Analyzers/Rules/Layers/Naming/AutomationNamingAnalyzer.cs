using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Naming;

/// <summary>LS2007: a reaction or job names its trigger.</summary>
/// <follows>litespec/workspace/naming#use-architectural-suffixes</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AutomationNamingAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2007);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application || layer == ArchitectureLayer.Infrastructure || layer == ArchitectureLayer.Worker;

    /// <summary>
    ///     Registers the analysis actions for the automation naming analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        context.RegisterSymbolAction(c => Analyze(c, scope), SymbolKind.NamedType);
    }

    /// <summary>Analyzes the void.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    private static void Analyze(SymbolAnalysisContext context, FileScope scope)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind != TypeKind.Class)
        {
            return;
        }

        if (IsReaction(type) && !IsReadModelProjection(type) && !HasReactionName(type))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2007, type.Locations[0], type.Name, "reaction", "{Action}On{Fact}EventHandler"));
        }

        if (IsJob(type) && !HasJobName(type.Name))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS2007, type.Locations[0], type.Name, "job", "{Job}Job"));
        }
    }

    /// <summary>Returns true when the type is reaction; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is reaction; otherwise false.</returns>
    private static bool IsReaction(INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is "IEventHandler" or "IDomainEventReaction")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Returns true when the type is a view projection: a reaction named {View}On{Fact}Projection, or
    ///     one filed in a ReadModels folder of a module. A projection rebuilds a view row and publishes nothing,
    ///     so it keeps the view's name rather than the reaction shape.
    /// </summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is a view projection; otherwise false.</returns>
    private static bool IsReadModelProjection(INamedTypeSymbol type)
    {
        if (type.Name.EndsWith("Projection", StringComparison.Ordinal)
            || type.Name.EndsWith("Projector", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IEnrichedProjection")
            {
                return true;
            }
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            var path = reference.SyntaxTree.FilePath ?? string.Empty;
            foreach (var segment in path.Split('/', '\\'))
            {
                if (segment.Equals("ReadModels", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is job; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is job; otherwise false.</returns>
    private static bool IsJob(INamedTypeSymbol type)
    {
        // A one-shot startup hook implementing bare IHostedService is host-lifecycle
        // wiring, not a job; only a BackgroundService carries scheduled work.
        for (var current = type.BaseType; current != null; current = current.BaseType)
        {
            if (current.Name == "BackgroundService")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is named {Action}On{Fact}EventHandler for the event it handles; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the name carries the reaction shape and its fact matches the handled event stem.</returns>
    private static bool HasReactionName(INamedTypeSymbol type)
    {
        // {Action}On{Fact}EventHandler, such as NotifySubscribersOnPostPublishedEventHandler.
        const string suffix = "EventHandler";
        var name = type.Name;
        if (!name.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var stems = HandledEventStems(type);
        var foundCandidate = false;
        for (var marker = name.IndexOf("On", StringComparison.Ordinal); marker > 0; marker = name.IndexOf("On", marker + 1, StringComparison.Ordinal))
        {
            if (marker + "On".Length >= name.Length - suffix.Length)
            {
                continue;
            }

            foundCandidate = true;
            var fact = name.Substring(marker + "On".Length, name.Length - suffix.Length - marker - "On".Length);
            foreach (var stem in stems)
            {
                if (fact.Equals(stem, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return foundCandidate && stems.Count == 0;
    }

    /// <summary>Returns the stems of the events the type handles, with every event suffix removed, plus publishing-module-prefixed stems for cross-module events.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The handled event stems, in interface order.</returns>
    private static List<string> HandledEventStems(INamedTypeSymbol type)
    {
        var stems = new List<string>();
        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name is not ("IEventHandler" or "IDomainEventReaction") || contract.TypeArguments.Length == 0)
            {
                continue;
            }

            var eventType = contract.TypeArguments[0];
            var stem = EventStemOf(eventType.Name);
            if (!stems.Contains(stem))
            {
                stems.Add(stem);
            }

            var publishingModule = PublishingModuleOf(eventType);
            if (publishingModule.Length > 0)
            {
                var prefixed = publishingModule + stem;
                if (!stems.Contains(prefixed))
                {
                    stems.Add(prefixed);
                }
            }
        }

        return stems;
    }

    /// <summary>Returns the publishing module name for a cross-module event type from its assembly or namespace, or empty when none can be inferred.</summary>
    /// <param name="eventType">The handled event type.</param>
    /// <returns>The module segment, such as Identity for Product.Identity.Contracts.</returns>
    private static string PublishingModuleOf(ITypeSymbol eventType)
    {
        var assembly = eventType.ContainingAssembly?.Name ?? string.Empty;
        if (assembly.Length > 0)
        {
            var parts = assembly.Split('.');
            if (parts.Length >= 3 && parts[parts.Length - 1].Equals("Contracts", StringComparison.Ordinal))
            {
                return parts[parts.Length - 2];
            }

            if (parts.Length >= 2)
            {
                return parts[parts.Length - 1];
            }
        }

        return string.Empty;
    }

    /// <summary>Returns the stem of an event type name, with its kind suffix removed.</summary>
    /// <param name="name">The name to convert or match.</param>
    /// <returns>The event stem, such as OrderPlaced for OrderPlacedDomainEvent.</returns>
    private static string EventStemOf(string name)
    {
        // An interface-style event name drops its leading I: IIntegrationEvent names the
        // Integration kind, IDomainEvent the Domain kind, IEvent the plain Event kind.
        var bare = name.Length > 1 && name[0] == 'I' && char.IsUpper(name[1])
            ? name.Substring(1)
            : name;
        foreach (var suffix in new[] { "IntegrationEvent", "DomainEvent", "ModuleEvent", "Event" })
        {
            if (!bare.EndsWith(suffix, StringComparison.Ordinal))
            {
                continue;
            }

            var stem = bare.Substring(0, bare.Length - suffix.Length);
            if (stem.Length > 0)
            {
                return stem;
            }

            // The bare kind name alone (IntegrationEvent, DomainEvent) keeps the kind word
            // as its stem, so OnIntegrationEventHandler and OnDomainEventHandler match.
            return suffix == "Event" ? stem : bare.Substring(0, bare.Length - "Event".Length);
        }

        return bare;
    }

    /// <summary>Returns true when the name has job name; otherwise false.</summary>
    /// <param name="name">The name to convert or match.</param>
    /// <returns>True when the name ends in Job; otherwise false.</returns>
    private static bool HasJobName(string name) =>
        name.EndsWith("Job", StringComparison.Ordinal);
}
