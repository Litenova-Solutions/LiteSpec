using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.ModelBridge;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace LiteSpec.Analyzers.Rules.Parity;

/// <summary>LS5018: code disagrees with the synced litespec-model.json AdditionalFile bridge.</summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SpecParityAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS5018);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) =>
        layer == ArchitectureLayer.Application
        || layer == ArchitectureLayer.Domain
        || layer == ArchitectureLayer.Infrastructure
        || layer == ArchitectureLayer.WebApi;

    /// <summary>
    ///     Registers the analysis actions for the spec parity analyzer rule with the
    ///     compilation context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var model = new Lazy<LiteSpecModelIndex>(
            () => LiteSpecModelIndex.Load(context.Options.AdditionalFiles, context.CancellationToken));
        var dispatchSources = new Lazy<Dictionary<IMethodSymbol, List<DispatchSource>>>(
            () => DispatchSourcesFor(context.Compilation, scope, model.Value, context.CancellationToken));
        context.RegisterSymbolAction(c => AnalyzeSymbol(c, scope, model), SymbolKind.NamedType);
        context.RegisterOperationAction(c => AnalyzeInvocation(c, scope, model, dispatchSources), OperationKind.Invocation);
    }

    /// <summary>One handler use case a method is reachable from, for dispatch attribution through helper types.</summary>
    private sealed class DispatchSource
    {
        /// <summary>Initializes a new instance of the <see cref="DispatchSource" /> class.</summary>
        /// <param name="useCase">The synced use case entry of the handler.</param>
        /// <param name="handlerType">The handler type the method is reachable from.</param>
        public DispatchSource(LiteSpecModelIndex.UseCaseEntry useCase, INamedTypeSymbol handlerType)
        {
            UseCase = useCase;
            HandlerType = handlerType;
        }

        /// <summary>Gets the synced use case entry of the handler.</summary>
        public LiteSpecModelIndex.UseCaseEntry UseCase { get; }

        /// <summary>Gets the handler type the method is reachable from.</summary>
        public INamedTypeSymbol HandlerType { get; }
    }

    /// <summary>Analyzes one named type for handler mark, reaction event, and audit definition parity.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="model">The model bridge index, loaded once per compilation on first use.</param>
    private static void AnalyzeSymbol(SymbolAnalysisContext context, FileScope scope, Lazy<LiteSpecModelIndex> model)
    {
        if (!scope.AppliesTo(context.Symbol))
        {
            return;
        }

        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsImplicitlyDeclared
            || type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || type.DeclaringSyntaxReferences.Length == 0)
        {
            return;
        }

        var index = model.Value;
        if (!index.IsPresent)
        {
            return;
        }

        CheckAuditDefinitionType(context, index, type);

        if (index.SchemaVersion >= 2)
        {
            CheckSyncSuppressed(context, index, type);
            CheckCustomHandlerReason(context, index, type);
            CheckEndpointDrift(context, index, type);
            CheckReaderRegistration(context, index, type);
        }

        if (type.IsAbstract)
        {
            return;
        }

        List<string>? marks = null;
        if (TryMessageOf(type, out var messageName, out _)
            && index.UseCasesByMessageType.TryGetValue(messageName, out var useCase))
        {
            marks = ImplementsMarkIds(type);

            // A handler carrying a valid mark for another synced use case keeps that mark:
            // two use cases can share one message type, and a cross-module handler often marks
            // the use case it implements rather than the one the shared message name resolves to.
            if (!marks.Contains(useCase.Id, StringComparer.Ordinal)
                && !marks.Any(mark => index.UseCasesById.ContainsKey(mark)))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS5018,
                    IdentifierLocation(type),
                    type.Name,
                    "handler for '" + messageName + "' is missing implements mark '" + useCase.Id + "'"));
            }
        }

        if (TryEventOf(type, out var eventName, out var eventSymbol)
            && eventSymbol?.TypeKind != TypeKind.Interface
            && !IsHostCompositionType(type))
        {
            CheckReaction(context, index, type, eventName, marks);
        }
    }

    /// <summary>Reports a hand-written type that suppresses a generated slot declared in the Bridge v2 index.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="type">The type under inspection.</param>
    private static void CheckSyncSuppressed(SymbolAnalysisContext context, LiteSpecModelIndex index, INamedTypeSymbol type)
    {
        if (!index.GeneratedTypesByName.TryGetValue(type.Name, out var generated))
        {
            return;
        }

        if (index.CustomHandlersByType.ContainsKey(type.Name))
        {
            return;
        }

        var hasSanctionedPartial = index.SanctionedPartials
            .Any(partial => string.Equals(partial.TypeName, type.Name, StringComparison.Ordinal));

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree is null || IsGeneratedFile(reference.SyntaxTree))
            {
                continue;
            }

            if (hasSanctionedPartial
                && reference.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax partialDeclaration
                && IsPartialDeclaration(partialDeclaration))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5018,
                DeclarationLocation(reference),
                type.Name,
                "Hand-written type '" + type.Name + "' suppresses generated '" + generated.Kind
                    + "' slot for '" + generated.RecordId + "'"));
            return;
        }
    }

    /// <summary>Reports a custom handler declared in the Bridge v2 index without its closed reason.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="type">The type under inspection.</param>
    private static void CheckCustomHandlerReason(SymbolAnalysisContext context, LiteSpecModelIndex index, INamedTypeSymbol type)
    {
        if (!index.CustomHandlersByType.TryGetValue(type.Name, out var entry)
            || !string.IsNullOrWhiteSpace(entry.Reason))
        {
            return;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree is null || IsGeneratedFile(reference.SyntaxTree))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5018,
                DeclarationLocation(reference),
                type.Name,
                "custom handler '" + type.Name + "' for '" + entry.UseCaseId
                    + "' is missing its customHandlerReason"));
            return;
        }
    }

    /// <summary>Reports an endpoint mapping whose HTTP verb disagrees with its Bridge v2 endpoint entry.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="type">The type under inspection.</param>
    private static void CheckEndpointDrift(SymbolAnalysisContext context, LiteSpecModelIndex index, INamedTypeSymbol type)
    {
        var entries = index.Endpoints
            .Where(candidate => string.Equals(candidate.EndpointType, type.Name, StringComparison.Ordinal))
            .ToList();
        if (entries.Count == 0)
        {
            return;
        }

        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(context.CancellationToken) is not TypeDeclarationSyntax declaration
                || IsGeneratedDeclaration(declaration))
            {
                continue;
            }

            foreach (var invocation in declaration.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                var verb = EndpointVerbOf(invocation);
                if (verb is null
                    || entries.Any(entry => string.Equals(entry.Method, verb, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var entry = entries[0];
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS5018,
                    MemberLocation(invocation),
                    type.Name,
                    "endpoint '" + type.Name + "' maps '" + verb + "' but litespec-model.json declares '"
                        + entry.Method + "' for '" + entry.UseCaseId + "'"));
            }
        }
    }

    /// <summary>Reports a module entry that leaves a generated reader unregistered when the generated reader is in the compilation.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="type">The type under inspection.</param>
    private static void CheckReaderRegistration(SymbolAnalysisContext context, LiteSpecModelIndex index, INamedTypeSymbol type)
    {
        const string moduleSuffix = "Module";
        if (!type.Name.EndsWith(moduleSuffix, StringComparison.Ordinal)
            || type.Name.Length <= moduleSuffix.Length)
        {
            return;
        }

        var stem = type.Name.Substring(0, type.Name.Length - moduleSuffix.Length);
        var registrations = index.ReaderRegistrations
            .Where(candidate => ModuleSlugMatches(candidate.Module, stem))
            .ToList();
        if (registrations.Count == 0)
        {
            return;
        }

        var sourceTypes = new List<INamedTypeSymbol>();
        CollectSourceTypes(context.Compilation.SourceModule.GlobalNamespace, sourceTypes);

        var generatedReaders = new List<string>();
        var readerTrees = new HashSet<SyntaxTree>();
        foreach (var registration in registrations)
        {
            if (string.IsNullOrEmpty(registration.ImplementationType)
                || generatedReaders.Contains(registration.ImplementationType, StringComparer.Ordinal))
            {
                continue;
            }

            foreach (var candidate in sourceTypes.Where(source => string.Equals(source.Name, registration.ImplementationType, StringComparison.Ordinal)))
            {
                var generated = false;
                foreach (var reference in candidate.DeclaringSyntaxReferences)
                {
                    if (reference.SyntaxTree is not null && IsGeneratedFile(reference.SyntaxTree))
                    {
                        generated = true;
                        readerTrees.Add(reference.SyntaxTree);
                    }
                }

                if (generated)
                {
                    generatedReaders.Add(registration.ImplementationType);
                    break;
                }
            }
        }

        if (generatedReaders.Count == 0
            || IsReaderWired(context.Compilation, generatedReaders, readerTrees, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS5018,
            IdentifierLocation(type),
            type.Name,
            "module '" + type.Name + "' does not register generated reader '" + generatedReaders[0]
                + "' declared in litespec-model.json readerRegistrations"));
    }

    /// <summary>Returns true when the module slug names the type stem; otherwise false.</summary>
    /// <param name="module">The declared module slug.</param>
    /// <param name="stem">The type name without its Module suffix.</param>
    /// <returns>True when the slug equals the stem, ignoring case and dashes; otherwise false.</returns>
    private static bool ModuleSlugMatches(string? module, string stem)
    {
        if (module is null || module.Length == 0)
        {
            return false;
        }

        return string.Equals(module, stem, StringComparison.OrdinalIgnoreCase)
            || string.Equals(module.Replace("-", string.Empty), stem, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns true when generated wiring or a reference registers a generated reader; otherwise false.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <param name="generatedReaders">The generated reader simple type names in the compilation.</param>
    /// <param name="readerTrees">The syntax trees declaring those readers.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when any tree calls an AddGenerated method or references a reader implementation outside its own declaration.</returns>
    private static bool IsReaderWired(
        Compilation compilation, List<string> generatedReaders, HashSet<SyntaxTree> readerTrees, CancellationToken cancellationToken)
    {
        var readerNames = new HashSet<string>(generatedReaders, StringComparer.Ordinal);
        foreach (var tree in compilation.SyntaxTrees)
        {
            var root = tree.GetRoot(cancellationToken);
            foreach (var invocation in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (SimpleInvocationName(invocation).StartsWith("AddGenerated", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            if (readerTrees.Contains(tree))
            {
                continue;
            }

            foreach (var node in root.DescendantNodes())
            {
                string? written = node switch
                {
                    IdentifierNameSyntax identifier => identifier.Identifier.Text,
                    GenericNameSyntax generic => generic.Identifier.Text,
                    _ => null,
                };
                if (written is not null && readerNames.Contains(written))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Returns the uppercase HTTP verb an endpoint mapping invocation writes, or null when it maps none.</summary>
    /// <param name="invocation">The invocation syntax under inspection.</param>
    /// <returns>The verb of a MapGet, MapPost, MapPut, MapPatch, or MapDelete call; otherwise null.</returns>
    private static string? EndpointVerbOf(InvocationExpressionSyntax invocation) => SimpleInvocationName(invocation) switch
    {
        "MapGet" => "GET",
        "MapPost" => "POST",
        "MapPut" => "PUT",
        "MapPatch" => "PATCH",
        "MapDelete" => "DELETE",
        _ => null,
    };

    /// <summary>Returns the simple name written last in an invocation expression.</summary>
    /// <param name="invocation">The invocation syntax under inspection.</param>
    /// <returns>The invoked member simple name, or an empty string when none resolves.</returns>
    private static string SimpleInvocationName(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax access => SimpleName(access.Name),
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.Text,
        SimpleNameSyntax simple => simple.Identifier.Text,
        _ => string.Empty,
    };

    /// <summary>Returns true when the type declaration carries the partial modifier; otherwise false.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <returns>True when the declaration is partial; otherwise false.</returns>
    private static bool IsPartialDeclaration(TypeDeclarationSyntax declaration) =>
        declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));

    /// <summary>Returns the identifier location of one type declaration reference.</summary>
    /// <param name="reference">The declaring syntax reference under inspection.</param>
    /// <returns>The declaration identifier location, or the reference location when no type declaration resolves.</returns>
    private static Location DeclarationLocation(SyntaxReference reference) =>
        reference.GetSyntax() is TypeDeclarationSyntax declaration
            ? declaration.Identifier.GetLocation()
            : reference.GetSyntax().GetLocation();

    /// <summary>Returns true when any declaring syntax tree of the type sits inside a host composition folder (such as Hosting/Composition or Hosts/*/Seeding).</summary>
    /// <param name="type">The named type under inspection.</param>
    /// <returns>True when the type belongs to host composition wiring or development seeding; otherwise false.</returns>
    private static bool IsHostCompositionType(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (IsHostCompositionPath(reference.SyntaxTree.FilePath))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when a source path sits inside a host composition root folder (Hosting/Composition or Hosts/*/Seeding) rather than a module handler or reaction.</summary>
    /// <param name="filePath">The source file path.</param>
    /// <returns>True when the file belongs to host composition wiring or development seeding; otherwise false.</returns>
    private static bool IsHostCompositionPath(string? filePath)
    {
        if (filePath is null || filePath.Length == 0)
        {
            return false;
        }

        var segments = filePath.Replace('\\', '/').Split('/');
        var inHosts = false;

        for (var i = 0; i < segments.Length; i++)
        {
            if (segments[i].Equals("Hosts", StringComparison.OrdinalIgnoreCase))
            {
                inHosts = true;
            }

            if (i + 1 < segments.Length
                && segments[i].Equals("Hosting", StringComparison.OrdinalIgnoreCase)
                && segments[i + 1].Equals("Composition", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (inHosts && (segments[i].Equals("Composition", StringComparison.OrdinalIgnoreCase)
                || segments[i].Equals("Seeding", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports a reaction handler whose subscribed event disagrees with its synced reaction entry.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="type">The reaction handler type under inspection.</param>
    /// <param name="eventName">The simple name of the event type the handler subscribes to.</param>
    /// <param name="marks">The implements mark identifiers already read for the type, or null to read them here.</param>
    private static void CheckReaction(
        SymbolAnalysisContext context, LiteSpecModelIndex index, INamedTypeSymbol type, string eventName, List<string>? marks)
    {
        marks ??= ImplementsMarkIds(type);

        // The bridge lists one reaction entry per trigger event, so a reaction with several
        // triggers has several entries under the same identifier; resolve every entry by mark.
        var marked = new List<LiteSpecModelIndex.ReactionEntry>();
        foreach (var entry in index.Reactions)
        {
            if (marks.Contains(entry.Id, StringComparer.Ordinal)
                && marked.All(existing => existing.Id != entry.Id || existing.TriggerEventId != entry.TriggerEventId))
            {
                marked.Add(entry);
            }
        }

        if (marked.Count > 0)
        {
            var matched = new List<LiteSpecModelIndex.ReactionEntry>();
            foreach (var entry in marked)
            {
                if (!index.EventsById.TryGetValue(entry.TriggerEventId, out var trigger))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS5018,
                        IdentifierLocation(type),
                        type.Name,
                        "reaction '" + entry.Id + "' trigger event '" + entry.TriggerEventId
                            + "' is missing from litespec-model.json events"));
                    continue;
                }

                if (string.Equals(trigger.ClrType, eventName, StringComparison.Ordinal))
                {
                    matched.Add(entry);
                }
            }

            if (matched.Count == 0)
            {
                // A reaction declared on a domain event is handled in another module through the
                // module or integration event translating that domain event, so a subscribed
                // contract event naming the translated event matches the domain trigger.
                foreach (var entry in marked)
                {
                    if (index.EventsById.TryGetValue(entry.TriggerEventId, out var trigger)
                        && IsDomainTranslationMatch(index, trigger, eventName))
                    {
                        matched.Add(entry);
                    }
                }
            }

            if (matched.Count == 0)
            {
                var expected = marked
                    .Where(entry => index.EventsById.TryGetValue(entry.TriggerEventId, out _))
                    .Select(entry => "'" + index.EventsById[entry.TriggerEventId].ClrType + "'")
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToList();
                if (expected.Count > 0)
                {
                    var reactionIds = marked
                        .Select(entry => "'" + entry.Id + "'")
                        .Distinct(StringComparer.Ordinal)
                        .OrderBy(name => name, StringComparer.Ordinal)
                        .ToList();
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS5018,
                        IdentifierLocation(type),
                        type.Name,
                        "reaction " + string.Join(", ", reactionIds) + " expects event " + string.Join(", ", expected)
                            + " but handler subscribes to '" + eventName + "'"));
                }

                return;
            }

            foreach (var entry in matched)
            {
                var trigger = index.EventsById[entry.TriggerEventId];
                if (!string.IsNullOrEmpty(entry.ExpectedVisibility)
                    && !string.Equals(trigger.Visibility, entry.ExpectedVisibility, StringComparison.OrdinalIgnoreCase))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS5018,
                        IdentifierLocation(type),
                        type.Name,
                        "reaction '" + entry.Id + "' expects visibility '" + entry.ExpectedVisibility
                            + "' for event '" + trigger.ClrType + "' but event '" + eventName
                            + "' declares visibility '" + trigger.Visibility + "'"));
                }
            }

            return;
        }

        var candidates = index.Reactions
            .Where(reaction => index.EventsById.TryGetValue(reaction.TriggerEventId, out var trigger)
                && (string.Equals(trigger.ClrType, eventName, StringComparison.Ordinal)
                    || IsDomainTranslationMatch(index, trigger, eventName)))
            .Select(reaction => reaction.Id)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count > 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5018,
                IdentifierLocation(type),
                type.Name,
                "reaction handler subscribing to '" + eventName + "' is missing implements mark "
                    + string.Join(", ", candidates.Select(id => "'" + id + "'"))));
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS5018,
            IdentifierLocation(type),
            type.Name,
            "reaction handler subscribing to '" + eventName
                + "' has no synced reaction for that event and is missing an implements mark"));
    }

    /// <summary>Returns true when a subscribed contract event names the translation of a domain trigger event; otherwise false.</summary>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="trigger">The synced trigger event entry of a reaction.</param>
    /// <param name="eventName">The simple name of the event type the handler subscribes to.</param>
    /// <returns>True when the trigger is a domain event and the subscribed event is a synced module or integration event naming its translation.</returns>
    private static bool IsDomainTranslationMatch(LiteSpecModelIndex index, LiteSpecModelIndex.EventEntry trigger, string eventName)
    {
        if (!string.Equals(trigger.Visibility, "domain", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!index.EventsByClrType.TryGetValue(eventName, out var subscribed)
            || (!string.Equals(subscribed.Visibility, "module", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(subscribed.Visibility, "integration", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var triggerStem = EventNameStem(trigger.ClrType);
        var eventStem = EventNameStem(eventName);

        return triggerStem.Length > 0
            && eventStem.Length > 0
            && (string.Equals(triggerStem, eventStem, StringComparison.Ordinal)
                || triggerStem.EndsWith(eventStem, StringComparison.Ordinal)
                || eventStem.EndsWith(triggerStem, StringComparison.Ordinal));
    }

    /// <summary>Returns the event name stem of a simple CLR event type name, without its visibility suffix.</summary>
    /// <param name="clrType">The simple CLR event type name.</param>
    /// <returns>The type name without a trailing IntegrationEvent, ModuleEvent, or DomainEvent suffix.</returns>
    private static string EventNameStem(string clrType)
    {
        foreach (var suffix in new[] { "IntegrationEvent", "ModuleEvent", "DomainEvent" })
        {
            if (clrType.EndsWith(suffix, StringComparison.Ordinal) && clrType.Length > suffix.Length)
            {
                return clrType.Substring(0, clrType.Length - suffix.Length);
            }
        }

        return clrType;
    }

    /// <summary>Checks one type that declares an audit definition for a synced message.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="type">The type under inspection.</param>
    private static void CheckAuditDefinitionType(SymbolAnalysisContext context, LiteSpecModelIndex index, INamedTypeSymbol type)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (!contract.OriginalDefinition.Name.Equals("IAuditDefinition", StringComparison.Ordinal)
                || contract.TypeArguments.Length != 1
                || contract.TypeArguments[0] is IErrorTypeSymbol)
            {
                continue;
            }

            var messageSymbol = contract.TypeArguments[0];
            if (!index.UseCasesByMessageType.TryGetValue(messageSymbol.Name, out var useCase)
                || string.IsNullOrEmpty(useCase.AuditReasonSource))
            {
                continue;
            }

            CheckAuditDefinitions(context, useCase, messageSymbol, type);
        }
    }

    /// <summary>Reports audit definitions whose reason selector contradicts the declared audit reason source.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="useCase">The synced use case entry for the handler message.</param>
    /// <param name="messageSymbol">The handler message type symbol.</param>
    /// <param name="definition">The audit definition type under inspection.</param>
    private static void CheckAuditDefinitions(
        SymbolAnalysisContext context, LiteSpecModelIndex.UseCaseEntry useCase, ITypeSymbol messageSymbol, INamedTypeSymbol definition)
    {
        var declared = useCase.AuditReasonSource ?? string.Empty;
        var isRuntime = string.Equals(declared, "runtime", StringComparison.OrdinalIgnoreCase);
        var property = isRuntime ? null : DeclaredMessageProperty(declared);
        if (!isRuntime && property is null)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5018,
                IdentifierLocation(definition),
                definition.Name,
                "audit definition for '" + useCase.Id + "' declares invalid auditReasonSource '" + declared + "'"));
            return;
        }

        foreach (var reference in definition.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not TypeDeclarationSyntax typeDeclaration
                || IsGeneratedDeclaration(typeDeclaration))
            {
                continue;
            }

#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
            var semanticModel = context.Compilation.GetSemanticModel(typeDeclaration.SyntaxTree);
#pragma warning restore RS1030
            foreach (var candidate in typeDeclaration.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (semanticModel.GetOperation(candidate) is not IInvocationOperation invocation
                    || invocation.TargetMethod.Name is not ("WithReasonFrom" or "WithReasonFromResult"))
                {
                    continue;
                }

                if (isRuntime)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS5018,
                        MemberLocation(candidate),
                        definition.Name,
                        "audit definition for '" + useCase.Id
                            + "' sets audit reason from the message but the declared auditReasonSource is 'runtime'"));
                }
                else if (!SelectorReadsDeclaredProperty(invocation, messageSymbol, property!))
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Descriptors.LS5018,
                        MemberLocation(candidate),
                        definition.Name,
                        "audit definition for '" + useCase.Id + "' sets audit reason not from declared source '"
                            + declared + "'"));
                }
            }
        }
    }

    /// <summary>Returns true when a reason selector reads only the declared message property; otherwise false.</summary>
    /// <param name="invocation">The reason selector invocation under inspection.</param>
    /// <param name="messageSymbol">The handler message type symbol.</param>
    /// <param name="property">The declared message property name.</param>
    /// <returns>True when a selector argument is a lambda over the message parameter that reads only that property.</returns>
    private static bool SelectorReadsDeclaredProperty(IInvocationOperation invocation, ITypeSymbol messageSymbol, string property)
    {
        foreach (var argument in invocation.Arguments)
        {
            var value = UnwrapConversions(argument.Value);
            if (value is IDelegateCreationOperation creation)
            {
                value = UnwrapConversions(creation.Target);
            }

            if (value is not IAnonymousFunctionOperation lambda
                || lambda.Symbol.Parameters.Length == 0
                || lambda.Body is null)
            {
                continue;
            }

            var messageParameter = lambda.Symbol.Parameters[0];
            if (!SymbolEqualityComparer.Default.Equals(messageParameter.Type, messageSymbol))
            {
                continue;
            }

            var assignments = LocalAssignmentsWithin(lambda.Body);
            return ReadsOnlyDeclaredProperty(lambda.Body, messageParameter, property, assignments);
        }

        return false;
    }

    /// <summary>Analyzes one invocation for undeclared cross-module dispatches and handler audit reason parity.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="model">The model bridge index, loaded once per compilation on first use.</param>
    /// <param name="dispatchSources">The handler-reachable dispatch sources, built once per compilation on first use.</param>
    private static void AnalyzeInvocation(
        OperationAnalysisContext context, FileScope scope, Lazy<LiteSpecModelIndex> model,
        Lazy<Dictionary<IMethodSymbol, List<DispatchSource>>> dispatchSources)
    {
        var syntax = context.Operation.Syntax;
        if (syntax is null || !scope.AppliesTo(syntax.SyntaxTree))
        {
            return;
        }

        var index = model.Value;
        if (!index.IsPresent)
        {
            return;
        }

        var invocation = (IInvocationOperation)context.Operation;
        var enclosing = InnermostType(context.ContainingSymbol);
        if (enclosing is null)
        {
            return;
        }

        if (IsMediatorCall(invocation.TargetMethod))
        {
            if (IsHostCompositionPath(syntax.SyntaxTree.FilePath))
            {
                return;
            }

            if (TrySourceUseCase(enclosing, index, out var useCase, out var handlerType))
            {
                CheckDispatch(context, index, useCase!, invocation, handlerType.Name);
                return;
            }

            var reported = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in LookupDispatchSources(context.ContainingSymbol, dispatchSources.Value))
            {
                if (IsHostCompositionType(source.HandlerType))
                {
                    continue;
                }

                if (reported.Add(source.UseCase.Id + "/" + source.HandlerType.Name))
                {
                    CheckDispatch(context, index, source.UseCase, invocation, source.HandlerType.Name);
                }
            }

            return;
        }

        if (invocation.TargetMethod.Name.Equals("WithReason", StringComparison.Ordinal)
            && IsAuditScopeReceiver(invocation)
            && TrySourceUseCase(enclosing, index, out var reasonUseCase, out var reasonHandler)
            && TryMessageOf(reasonHandler, out var messageName, out var messageSymbol))
        {
            CheckHandlerReason(context, reasonUseCase!, invocation, reasonHandler, messageSymbol, messageName);
        }
    }

    /// <summary>Returns the handler use case of a type or any type containing it; otherwise false.</summary>
    /// <param name="enclosing">The enclosing type under inspection.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="useCase">The synced use case entry when this method returns true.</param>
    /// <param name="handlerType">The handler type when this method returns true; otherwise the enclosing type.</param>
    /// <returns>True when the type or a containing type handles a synced use case; otherwise false.</returns>
    private static bool TrySourceUseCase(
        INamedTypeSymbol enclosing, LiteSpecModelIndex index,
        out LiteSpecModelIndex.UseCaseEntry? useCase, out INamedTypeSymbol handlerType)
    {
        for (INamedTypeSymbol? current = enclosing; current is not null; current = current.ContainingType)
        {
            // A valid implements mark names the use case this handler implements even when the
            // message type name resolves to a different use case, so dispatch attribution
            // follows the mark first and the message type only when no valid mark is present.
            foreach (var mark in ImplementsMarkIds(current))
            {
                if (index.UseCasesById.TryGetValue(mark, out var marked))
                {
                    useCase = marked;
                    handlerType = current;
                    return true;
                }
            }

            if (TryMessageOf(current, out var messageName, out _)
                && index.UseCasesByMessageType.TryGetValue(messageName, out var found))
            {
                useCase = found;
                handlerType = current;
                return true;
            }
        }

        useCase = null;
        handlerType = enclosing;
        return false;
    }

    /// <summary>Reports a mediator dispatch of a message the synced use case does not declare.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="useCase">The synced use case entry for the enclosing handler.</param>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <param name="handlerName">The name of the handler type the dispatch is attributed to.</param>
    private static void CheckDispatch(
        OperationAnalysisContext context, LiteSpecModelIndex index, LiteSpecModelIndex.UseCaseEntry useCase,
        IInvocationOperation invocation, string handlerName)
    {
        var assignments = LocalAssignmentsOf(invocation);
        var dispatched = DispatchedMessageName(invocation, index, useCase, assignments);
        if (dispatched is null || ContainsOrdinal(useCase.CrossModuleDispatches, dispatched))
        {
            return;
        }

        if (index.UseCasesByMessageType.TryGetValue(dispatched, out var target))
        {
            if (!string.Equals(target.Module, useCase.Module, StringComparison.Ordinal))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.LS5018,
                    MemberLocation(invocation),
                    handlerName,
                    "handler for '" + useCase.Id + "' dispatches '" + dispatched + "' of module '" + target.Module
                        + "' which is not declared in crossModuleDispatches"));
            }

            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS5018,
            MemberLocation(invocation),
            handlerName,
            "handler for '" + useCase.Id + "' dispatches '" + dispatched
                + "' which has no entry in litespec-model.json useCases and is not declared in crossModuleDispatches"));
    }

    /// <summary>Reports a handler audit reason that contradicts the declared message reason source.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="useCase">The synced use case entry for the enclosing handler.</param>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <param name="enclosing">The enclosing handler type.</param>
    /// <param name="messageSymbol">The handler message type symbol, or null when only its name resolved.</param>
    /// <param name="messageName">The simple handler message type name.</param>
    private static void CheckHandlerReason(
        OperationAnalysisContext context, LiteSpecModelIndex.UseCaseEntry useCase, IInvocationOperation invocation,
        INamedTypeSymbol enclosing, ITypeSymbol? messageSymbol, string messageName)
    {
        var declared = useCase.AuditReasonSource;
        if (string.IsNullOrEmpty(declared)
            || string.Equals(declared, "runtime", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var property = DeclaredMessageProperty(declared!);
        if (property is null)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5018,
                MemberLocation(invocation),
                enclosing.Name,
                "handler for '" + useCase.Id + "' declares invalid auditReasonSource '" + declared + "'"));
            return;
        }

        var messageParameter = MessageParameter(InnermostMethod(context.ContainingSymbol), messageSymbol, messageName);
        if (messageParameter is null)
        {
            return;
        }

        // A static call through an unreduced extension method carries the scope as its first argument.
        var first = invocation.Instance is null
            && invocation.TargetMethod.IsExtensionMethod
            && invocation.TargetMethod.ReducedFrom is null
            ? 1
            : 0;
        if (invocation.Arguments.Length <= first)
        {
            return;
        }

        var assignments = LocalAssignmentsOf(invocation);
        if (!ReadsOnlyDeclaredProperty(invocation.Arguments[first].Value, messageParameter, property, assignments))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.LS5018,
                MemberLocation(invocation),
                enclosing.Name,
                "handler for '" + useCase.Id + "' sets audit reason not from declared source '" + declared + "'"));
        }
    }

    /// <summary>Returns the simple name of the message type a mediator invocation dispatches, or null when none resolves.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="useCase">The synced use case entry for the enclosing handler.</param>
    /// <param name="assignments">The single-assignment values of locals in the enclosing member body.</param>
    /// <returns>The dispatched message type name, preferring a declared or bridged candidate over the static type.</returns>
    private static string? DispatchedMessageName(
        IInvocationOperation invocation, LiteSpecModelIndex index, LiteSpecModelIndex.UseCaseEntry useCase,
        Dictionary<ILocalSymbol, IOperation> assignments)
    {
        IOperation? argumentValue = null;
        foreach (var argument in invocation.Arguments)
        {
            if (!argument.IsImplicit)
            {
                argumentValue = argument.Value;
                break;
            }
        }

        if (argumentValue is null)
        {
            return null;
        }

        var candidates = new List<ITypeSymbol>();
        AddDispatchedCandidate(candidates, UnderlyingDispatchedType(argumentValue, assignments, new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)));
        AddDispatchedCandidate(candidates, UnwrapConversions(argumentValue).Type);
        AddDispatchedCandidate(candidates, argumentValue.Type);
        if (invocation.TargetMethod.TypeArguments.Length > 0)
        {
            AddDispatchedCandidate(candidates, invocation.TargetMethod.TypeArguments[0]);
        }

        foreach (var candidate in candidates)
        {
            if (ContainsOrdinal(useCase.CrossModuleDispatches, candidate.Name))
            {
                return candidate.Name;
            }
        }

        foreach (var candidate in candidates)
        {
            if (index.UseCasesByMessageType.ContainsKey(candidate.Name))
            {
                return candidate.Name;
            }
        }

        return candidates.Count > 0 ? candidates[0].Name : null;
    }

    /// <summary>Adds a dispatch candidate type unless it is missing, an error type, or already present.</summary>
    /// <param name="candidates">The candidate types collected so far.</param>
    /// <param name="type">The candidate type under inspection.</param>
    private static void AddDispatchedCandidate(List<ITypeSymbol> candidates, ITypeSymbol? type)
    {
        if (type is null || type is IErrorTypeSymbol || type.Name.Length == 0)
        {
            return;
        }

        if (candidates.All(existing => !string.Equals(existing.Name, type.Name, StringComparison.Ordinal)))
        {
            candidates.Add(type);
        }
    }

    /// <summary>Returns the concrete type a dispatched value was created as, or null when only its static type is known.</summary>
    /// <param name="operation">The dispatched argument value.</param>
    /// <param name="assignments">The single-assignment values of locals in the enclosing member body.</param>
    /// <param name="visitedLocals">The locals already traced on this path.</param>
    /// <returns>The creation type behind conversions, locals, and conditionals, or null.</returns>
    private static ITypeSymbol? UnderlyingDispatchedType(
        IOperation operation, Dictionary<ILocalSymbol, IOperation> assignments, HashSet<ILocalSymbol> visitedLocals)
    {
        var current = UnwrapConversions(operation);
        switch (current)
        {
            case IObjectCreationOperation creation:
                return creation.Type;
            case ILocalReferenceOperation localReference:
                if (!visitedLocals.Add(localReference.Local)
                    || !assignments.TryGetValue(localReference.Local, out var assigned))
                {
                    return null;
                }

                return UnderlyingDispatchedType(assigned, assignments, visitedLocals)
                    ?? UnwrapConversions(assigned).Type;
            case IParenthesizedOperation parenthesized:
                return UnderlyingDispatchedType(parenthesized.Operand, assignments, visitedLocals);
            case IConditionalOperation conditional:
                return UnderlyingDispatchedType(conditional.WhenTrue, assignments, visitedLocals)
                    ?? (conditional.WhenFalse is null
                        ? null
                        : UnderlyingDispatchedType(conditional.WhenFalse, assignments, visitedLocals));
            default:
                return null;
        }
    }

    /// <summary>Builds the map from methods reachable from a handler to that handler use case.</summary>
    /// <param name="compilation">The compilation under analysis.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="index">The parsed model bridge index.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The reachable dispatch sources by defining method.</returns>
    private static Dictionary<IMethodSymbol, List<DispatchSource>> DispatchSourcesFor(
        Compilation compilation, FileScope scope, LiteSpecModelIndex index, CancellationToken cancellationToken)
    {
        var result = new Dictionary<IMethodSymbol, List<DispatchSource>>(SymbolEqualityComparer.Default);
        if (!index.IsPresent)
        {
            return result;
        }

        var sourceTypes = new List<INamedTypeSymbol>();
        CollectSourceTypes(compilation.SourceModule.GlobalNamespace, sourceTypes);

        foreach (var handlerType in sourceTypes)
        {
            if (!scope.AppliesTo(handlerType)
                || !TrySourceUseCase(handlerType, index, out var useCase, out _)
                || useCase is null)
            {
                continue;
            }

            var source = new DispatchSource(useCase, handlerType);
            var visited = new Dictionary<IMethodSymbol, HashSet<string>>(SymbolEqualityComparer.Default);
            var queue = new Queue<IMethodSymbol>();
            void Enqueue(IMethodSymbol method)
            {
                var key = method.OriginalDefinition;
                if (!visited.TryGetValue(key, out var useCaseIds))
                {
                    useCaseIds = new HashSet<string>(StringComparer.Ordinal);
                    visited[key] = useCaseIds;
                }

                if (useCaseIds.Add(useCase!.Id))
                {
                    queue.Enqueue(key);
                }
            }

            var seeds = new List<IMethodSymbol>();
            CollectSeedMethods(handlerType, seeds);
            foreach (var seed in seeds)
            {
                Enqueue(seed);
            }

            while (queue.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var method = queue.Dequeue();
                foreach (var reference in method.DeclaringSyntaxReferences)
                {
                    var syntax = reference.GetSyntax(cancellationToken);
                    if (IsGeneratedFile(syntax.SyntaxTree) || !scope.AppliesTo(syntax.SyntaxTree))
                    {
                        continue;
                    }

#pragma warning disable RS1030 // The declaration tree belongs to this compilation.
                    var semanticModel = compilation.GetSemanticModel(syntax.SyntaxTree);
#pragma warning restore RS1030
                    foreach (var candidate in syntax.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
                    {
                        if (semanticModel.GetOperation(candidate, cancellationToken) is not IInvocationOperation call)
                        {
                            continue;
                        }

                        var target = call.TargetMethod;
                        if (IsMediatorCall(target))
                        {
                            AddDispatchSource(result, method.OriginalDefinition, source);
                        }
                        else
                        {
                            foreach (var reachable in ReachableMethods(target, sourceTypes))
                            {
                                Enqueue(reachable);
                            }
                        }
                    }
                }
            }
        }

        return result;
    }

    /// <summary>Adds one dispatch source to a method unless that source is already recorded.</summary>
    /// <param name="result">The reachable dispatch sources collected so far.</param>
    /// <param name="method">The defining method key.</param>
    /// <param name="source">The handler dispatch source to add.</param>
    private static void AddDispatchSource(
        Dictionary<IMethodSymbol, List<DispatchSource>> result, IMethodSymbol method, DispatchSource source)
    {
        if (!result.TryGetValue(method, out var sources))
        {
            sources = [];
            result[method] = sources;
        }

        if (sources.All(existing => existing.UseCase.Id != source.UseCase.Id
            || existing.HandlerType.Name != source.HandlerType.Name))
        {
            sources.Add(source);
        }
    }

    /// <summary>Returns the dispatch sources recorded for the containing method or any method containing it.</summary>
    /// <param name="containingSymbol">The symbol containing the invocation.</param>
    /// <param name="sources">The reachable dispatch sources by defining method.</param>
    /// <returns>The handler sources recorded for the innermost enclosing method chain.</returns>
    private static List<DispatchSource> LookupDispatchSources(
        ISymbol containingSymbol, Dictionary<IMethodSymbol, List<DispatchSource>> sources)
    {
        for (ISymbol? current = containingSymbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is IMethodSymbol method
                && sources.TryGetValue(method.OriginalDefinition, out var found))
            {
                return found;
            }
        }

        return [];
    }

    /// <summary>Returns the source methods an invocation target reaches in this compilation.</summary>
    /// <param name="target">The invoked method.</param>
    /// <param name="sourceTypes">Every source type in the compilation.</param>
    /// <returns>The target itself, plus its interface implementations when it declares no source body.</returns>
    private static List<IMethodSymbol> ReachableMethods(IMethodSymbol target, List<INamedTypeSymbol> sourceTypes)
    {
        var reachable = new List<IMethodSymbol> { target };
        if (target.DeclaringSyntaxReferences.Length > 0 && !target.IsAbstract)
        {
            return reachable;
        }

        var containing = target.ContainingType;
        if (containing?.TypeKind is not TypeKind.Interface)
        {
            return reachable;
        }

        foreach (var sourceType in sourceTypes)
        {
            if (sourceType.TypeKind is not (TypeKind.Class or TypeKind.Struct))
            {
                continue;
            }

            var implements = sourceType.AllInterfaces.Any(face =>
                SymbolEqualityComparer.Default.Equals(face.OriginalDefinition, containing.OriginalDefinition));
            if (!implements)
            {
                continue;
            }

            if (sourceType.FindImplementationForInterfaceMember(target.OriginalDefinition) is IMethodSymbol implementation)
            {
                reachable.Add(implementation);
            }
        }

        return reachable;
    }

    /// <summary>Collects every source named type in a namespace subtree.</summary>
    /// <param name="space">The namespace under inspection.</param>
    /// <param name="found">The source types collected so far.</param>
    private static void CollectSourceTypes(INamespaceSymbol space, List<INamedTypeSymbol> found)
    {
        foreach (var type in space.GetTypeMembers())
        {
            CollectSourceType(type, found);
        }

        foreach (var nested in space.GetNamespaceMembers())
        {
            CollectSourceTypes(nested, found);
        }
    }

    /// <summary>Collects a source type and its nested types.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="found">The source types collected so far.</param>
    private static void CollectSourceType(INamedTypeSymbol type, List<INamedTypeSymbol> found)
    {
        if (type.DeclaringSyntaxReferences.Length > 0)
        {
            found.Add(type);
        }

        foreach (var nested in type.GetTypeMembers())
        {
            CollectSourceType(nested, found);
        }
    }

    /// <summary>Collects the methods and property accessors a handler type and its nested types declare.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="found">The seed methods collected so far.</param>
    private static void CollectSeedMethods(INamedTypeSymbol type, List<IMethodSymbol> found)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IMethodSymbol method)
            {
                found.Add(method);
            }
            else if (member is IPropertySymbol property)
            {
                if (property.GetMethod is not null)
                {
                    found.Add(property.GetMethod);
                }

                if (property.SetMethod is not null)
                {
                    found.Add(property.SetMethod);
                }
            }
        }

        foreach (var nested in type.GetTypeMembers())
        {
            CollectSeedMethods(nested, found);
        }
    }

    /// <summary>Returns true when the call dispatches through a command or query mediator; otherwise false.</summary>
    /// <param name="method">The invoked method.</param>
    /// <returns>True for SendAsync, TrySendAsync, or EvaluateAsync on ICommandMediator, and QueryAsync, TryQueryAsync, or StreamAsync on IQueryMediator; otherwise false.</returns>
    private static bool IsMediatorCall(IMethodSymbol method)
    {
        var containing = method.ContainingType;
        if (containing is null)
        {
            return false;
        }

        return (containing.Name.Equals("ICommandMediator", StringComparison.Ordinal)
                && (method.Name.Equals("SendAsync", StringComparison.Ordinal)
                    || method.Name.Equals("TrySendAsync", StringComparison.Ordinal)
                    || method.Name.Equals("EvaluateAsync", StringComparison.Ordinal)))
            || (containing.Name.Equals("IQueryMediator", StringComparison.Ordinal)
                && (method.Name.Equals("QueryAsync", StringComparison.Ordinal)
                    || method.Name.Equals("TryQueryAsync", StringComparison.Ordinal)
                    || method.Name.Equals("StreamAsync", StringComparison.Ordinal)));
    }

    /// <summary>Returns true when the invocation receiver is an IAuditScope; otherwise false.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>True when the receiver type is named IAuditScope; otherwise false.</returns>
    private static bool IsAuditScopeReceiver(IInvocationOperation invocation)
    {
        if (invocation.Instance?.Type is { } instanceType)
        {
            return instanceType.Name.Equals("IAuditScope", StringComparison.Ordinal);
        }

        if (invocation.TargetMethod.IsExtensionMethod
            && invocation.TargetMethod.ReducedFrom is null
            && invocation.Arguments.Length > 0)
        {
            return invocation.Arguments[0].Value.Type?.Name.Equals("IAuditScope", StringComparison.Ordinal) == true;
        }

        return invocation.TargetMethod.ContainingType?.Name.Equals("IAuditScope", StringComparison.Ordinal) == true;
    }

    /// <summary>Returns true when the operation reads only the declared property of the message parameter; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="messageParameter">The message parameter the read must start from.</param>
    /// <param name="property">The declared message property name.</param>
    /// <param name="assignments">The single-assignment values of locals to trace.</param>
    /// <returns>True when the operation reads the message parameter and every rooted member is the declared property or its typed identifier Value.</returns>
    private static bool ReadsOnlyDeclaredProperty(
        IOperation operation, IParameterSymbol messageParameter, string property,
        Dictionary<ILocalSymbol, IOperation> assignments)
    {
        var sawMessage = false;
        return ReadsOnlyDeclaredProperty(
                operation, messageParameter, property, assignments,
                new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default), ref sawMessage)
            && sawMessage;
    }

    /// <summary>Returns true when the reads-only-declared-property condition holds; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="messageParameter">The message parameter the read must start from.</param>
    /// <param name="property">The declared message property name.</param>
    /// <param name="assignments">The single-assignment values of locals to trace.</param>
    /// <param name="visitedLocals">The locals already traced on this path.</param>
    /// <param name="sawMessage">Whether the message parameter has been read on this path.</param>
    /// <returns>True when every read on this path is the declared property or its typed identifier Value.</returns>
    private static bool ReadsOnlyDeclaredProperty(
        IOperation operation, IParameterSymbol messageParameter, string property,
        Dictionary<ILocalSymbol, IOperation> assignments, HashSet<ILocalSymbol> visitedLocals, ref bool sawMessage)
    {
        switch (operation)
        {
            case IParameterReferenceOperation parameter:
                if (!SymbolEqualityComparer.Default.Equals(parameter.Parameter, messageParameter))
                {
                    return false;
                }

                sawMessage = true;
                return true;
            case ILocalReferenceOperation localReference:
                return visitedLocals.Add(localReference.Local)
                    && assignments.TryGetValue(localReference.Local, out var assigned)
                    && IsSimpleTrace(assigned)
                    && ReadsOnlyDeclaredProperty(assigned, messageParameter, property, assignments, visitedLocals, ref sawMessage);
            case IAnonymousFunctionOperation:
                return false;
            case IFieldReferenceOperation field:
                if (field.Field.IsConst)
                {
                    return true;
                }

                if (field.Instance is null)
                {
                    return InSystem(field.Field.ContainingType?.ContainingNamespace);
                }

                if (IsRootedAtParameter(field.Instance, messageParameter, assignments)
                    && !IsAllowedRootedMember(field.Field.Name, field.Instance, messageParameter, property, assignments))
                {
                    return false;
                }

                return ReadsOnlyDeclaredProperty(field.Instance, messageParameter, property, assignments, visitedLocals, ref sawMessage);
            case IPropertyReferenceOperation propertyReference:
                if (propertyReference.Instance is null)
                {
                    return InSystem(propertyReference.Property.ContainingType?.ContainingNamespace);
                }

                if (IsRootedAtParameter(propertyReference.Instance, messageParameter, assignments)
                    && !IsAllowedRootedMember(propertyReference.Property.Name, propertyReference.Instance, messageParameter, property, assignments))
                {
                    return false;
                }

                return ReadsOnlyDeclaredProperty(propertyReference.Instance, messageParameter, property, assignments, visitedLocals, ref sawMessage)
                    && ArgumentsClean(propertyReference.Arguments, messageParameter, property, assignments, visitedLocals, ref sawMessage);
            case IInvocationOperation invocation:
                if (invocation.Instance is not null
                    && !ReadsOnlyDeclaredProperty(invocation.Instance, messageParameter, property, assignments, visitedLocals, ref sawMessage))
                {
                    return false;
                }

                if (invocation.Instance is null
                    && !InSystem(invocation.TargetMethod.ContainingType?.ContainingNamespace))
                {
                    return false;
                }

                return ArgumentsClean(invocation.Arguments, messageParameter, property, assignments, visitedLocals, ref sawMessage);
            case IObjectCreationOperation creation:
                return creation.Type is not null
                    && InSystem(creation.Type.ContainingNamespace)
                    && ArgumentsClean(creation.Arguments, messageParameter, property, assignments, visitedLocals, ref sawMessage)
                    && (creation.Initializer is null
                        || ReadsOnlyDeclaredProperty(creation.Initializer, messageParameter, property, assignments, visitedLocals, ref sawMessage));
            default:
                foreach (var child in operation.ChildOperations)
                {
                    if (!ReadsOnlyDeclaredProperty(child, messageParameter, property, assignments, visitedLocals, ref sawMessage))
                    {
                        return false;
                    }
                }

                return true;
        }
    }

    /// <summary>Returns true when every argument reads only the declared property; otherwise false.</summary>
    /// <param name="arguments">The argument list under inspection.</param>
    /// <param name="messageParameter">The message parameter the read must start from.</param>
    /// <param name="property">The declared message property name.</param>
    /// <param name="assignments">The single-assignment values of locals to trace.</param>
    /// <param name="visitedLocals">The locals already traced on this path.</param>
    /// <param name="sawMessage">Whether the message parameter has been read on this path.</param>
    /// <returns>True when every argument satisfies the reads-only-declared-property condition.</returns>
    private static bool ArgumentsClean(
        ImmutableArray<IArgumentOperation> arguments, IParameterSymbol messageParameter, string property,
        Dictionary<ILocalSymbol, IOperation> assignments, HashSet<ILocalSymbol> visitedLocals, ref bool sawMessage)
    {
        foreach (var argument in arguments)
        {
            if (!ReadsOnlyDeclaredProperty(argument.Value, messageParameter, property, assignments, visitedLocals, ref sawMessage))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when a rooted member is the declared property or the Value of a declared typed identifier property; otherwise false.</summary>
    /// <param name="memberName">The rooted member name under inspection.</param>
    /// <param name="instance">The instance the member is read from.</param>
    /// <param name="messageParameter">The message parameter the chain must start from.</param>
    /// <param name="property">The declared message property name.</param>
    /// <param name="assignments">The single-assignment values of locals to trace.</param>
    /// <returns>True for the declared property itself, or for Value read directly from it.</returns>
    private static bool IsAllowedRootedMember(
        string memberName, IOperation instance, IParameterSymbol messageParameter, string property,
        Dictionary<ILocalSymbol, IOperation> assignments)
    {
        if (string.Equals(memberName, property, StringComparison.Ordinal))
        {
            return true;
        }

        return string.Equals(memberName, "Value", StringComparison.Ordinal)
            && string.Equals(FirstRootedMemberName(instance, messageParameter, assignments), property, StringComparison.Ordinal);
    }

    /// <summary>Returns the name of the member read directly from the message parameter in a chain, or null.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="messageParameter">The parameter the chain must start from.</param>
    /// <param name="assignments">The single-assignment values of locals to trace.</param>
    /// <returns>The innermost rooted member name, or null when the chain does not start at the parameter.</returns>
    private static string? FirstRootedMemberName(
        IOperation operation, IParameterSymbol messageParameter, Dictionary<ILocalSymbol, IOperation> assignments)
    {
        var visitedLocals = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        string? first = null;
        var current = UnwrapConversions(operation);
        while (true)
        {
            if (current is IParameterReferenceOperation parameterReference)
            {
                return SymbolEqualityComparer.Default.Equals(parameterReference.Parameter, messageParameter) ? first : null;
            }

            if (current is ILocalReferenceOperation localReference)
            {
                if (!visitedLocals.Add(localReference.Local)
                    || !assignments.TryGetValue(localReference.Local, out var assigned))
                {
                    return null;
                }

                current = UnwrapConversions(assigned);
                continue;
            }

            if (current is IPropertyReferenceOperation propertyReference && propertyReference.Instance is not null)
            {
                first = propertyReference.Property.Name;
                current = UnwrapConversions(propertyReference.Instance);
                continue;
            }

            if (current is IFieldReferenceOperation fieldReference && fieldReference.Instance is not null)
            {
                first = fieldReference.Field.Name;
                current = UnwrapConversions(fieldReference.Instance);
                continue;
            }

            if (current is IParenthesizedOperation parenthesized)
            {
                current = UnwrapConversions(parenthesized.Operand);
                continue;
            }

            return null;
        }
    }

    /// <summary>Returns true when the assigned value is a simple read a local may trace through; otherwise false.</summary>
    /// <param name="operation">The assigned value under inspection.</param>
    /// <returns>True for a member, parameter, local, literal, conversion, or composed binary or unary read.</returns>
    private static bool IsSimpleTrace(IOperation operation)
    {
        while (operation is IConversionOperation { IsImplicit: true } conversion)
        {
            operation = conversion.Operand;
        }

        return operation switch
        {
            IPropertyReferenceOperation or IFieldReferenceOperation or IParameterReferenceOperation
                or ILocalReferenceOperation or ILiteralOperation or IParenthesizedOperation => true,
            IBinaryOperation binary => IsSimpleTrace(binary.LeftOperand) && IsSimpleTrace(binary.RightOperand),
            IUnaryOperation unary => IsSimpleTrace(unary.Operand),
            _ => false,
        };
    }

    /// <summary>Returns true when the namespace is a System namespace; otherwise false.</summary>
    /// <param name="space">The namespace under inspection, or null when the symbol has none.</param>
    /// <returns>True for System and its nested namespaces.</returns>
    private static bool InSystem(INamespaceSymbol? space)
    {
        var name = space?.ToDisplayString();
        return name is not null
            && (name.Equals("System", StringComparison.Ordinal)
                || name.StartsWith("System.", StringComparison.Ordinal));
    }

    /// <summary>Returns the single-assignment values of the locals in the operation tree holding the operation.</summary>
    /// <param name="operation">An operation inside the member body.</param>
    /// <returns>The assignment values by local symbol, for locals assigned exactly once.</returns>
    private static Dictionary<ILocalSymbol, IOperation> LocalAssignmentsOf(IOperation operation)
    {
        IOperation root = operation;
        while (root.Parent is not null)
        {
            root = root.Parent;
        }

        return LocalAssignmentsWithin(root);
    }

    /// <summary>Returns the single-assignment values of the locals declared inside one operation.</summary>
    /// <param name="scope">The operation whose subtree the local scan reads.</param>
    /// <returns>The assignment values by local symbol, for locals assigned exactly once in the subtree.</returns>
    private static Dictionary<ILocalSymbol, IOperation> LocalAssignmentsWithin(IOperation scope)
    {
        var counts = new Dictionary<ILocalSymbol, int>(SymbolEqualityComparer.Default);
        var values = new Dictionary<ILocalSymbol, IOperation>(SymbolEqualityComparer.Default);
        foreach (var candidate in scope.DescendantsAndSelf())
        {
            ILocalSymbol? local = null;
            IOperation? assigned = null;
            if (candidate is IVariableDeclaratorOperation declarator && declarator.Initializer?.Value is { } declared)
            {
                local = declarator.Symbol;
                assigned = declared;
            }
            else if (candidate is ISimpleAssignmentOperation assignment
                && assignment.Target is ILocalReferenceOperation target)
            {
                local = target.Local;
                assigned = assignment.Value;
            }

            if (local is null || assigned is null)
            {
                continue;
            }

            counts[local] = counts.TryGetValue(local, out var count) ? count + 1 : 1;
            values[local] = assigned;
        }

        var single = new Dictionary<ILocalSymbol, IOperation>(SymbolEqualityComparer.Default);
        foreach (var pair in values)
        {
            if (counts[pair.Key] == 1)
            {
                single[pair.Key] = pair.Value;
            }
        }

        return single;
    }

    /// <summary>Returns true when the operation chain starts at the given parameter; otherwise false.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <param name="messageParameter">The parameter the chain must start from.</param>
    /// <param name="assignments">The single-assignment values of locals to trace.</param>
    /// <returns>True for a parameter reference, a traced single-assignment local, or a member chain rooted at one, behind any conversion.</returns>
    private static bool IsRootedAtParameter(
        IOperation operation, IParameterSymbol messageParameter, Dictionary<ILocalSymbol, IOperation> assignments)
    {
        var visitedLocals = new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default);
        var current = UnwrapConversions(operation);
        while (true)
        {
            if (current is IParameterReferenceOperation parameterReference)
            {
                return SymbolEqualityComparer.Default.Equals(parameterReference.Parameter, messageParameter);
            }

            if (current is ILocalReferenceOperation localReference)
            {
                if (!visitedLocals.Add(localReference.Local)
                    || !assignments.TryGetValue(localReference.Local, out var assigned))
                {
                    return false;
                }

                current = UnwrapConversions(assigned);
                continue;
            }

            if (current is IPropertyReferenceOperation propertyReference && propertyReference.Instance is not null)
            {
                current = UnwrapConversions(propertyReference.Instance);
                continue;
            }

            if (current is IFieldReferenceOperation fieldReference && fieldReference.Instance is not null)
            {
                current = UnwrapConversions(fieldReference.Instance);
                continue;
            }

            if (current is IParenthesizedOperation parenthesized)
            {
                current = UnwrapConversions(parenthesized.Operand);
                continue;
            }

            return false;
        }
    }

    /// <summary>Returns the operation under any conversion operations.</summary>
    /// <param name="operation">The operation under inspection.</param>
    /// <returns>The innermost operand operation.</returns>
    private static IOperation UnwrapConversions(IOperation operation)
    {
        while (operation is IConversionOperation conversion)
        {
            operation = conversion.Operand;
        }

        return operation;
    }

    /// <summary>Returns the property name of a declared message audit reason source, or null for any other shape.</summary>
    /// <param name="declared">The declared audit reason source.</param>
    /// <returns>The property after the message. prefix, or null when the source names none.</returns>
    private static string? DeclaredMessageProperty(string declared)
    {
        const string prefix = "message.";
        return declared.StartsWith(prefix, StringComparison.Ordinal) && declared.Length > prefix.Length
            ? declared.Substring(prefix.Length)
            : null;
    }

    /// <summary>
    ///     Reads the command or query message of a handler type: the first type argument of its
    ///     command or query handler interface, else its first Handle parameter type, else the
    ///     message name its handler suffix names.
    /// </summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="messageName">The simple message type name when this method returns true.</param>
    /// <param name="messageSymbol">The message type symbol, or null when only its name resolved.</param>
    /// <returns>True when the type handles a command or query message; otherwise false.</returns>
    private static bool TryMessageOf(INamedTypeSymbol type, out string messageName, out ITypeSymbol? messageSymbol)
    {
        foreach (var face in type.AllInterfaces)
        {
            if (face.Name is "ICommandHandler" or "IQueryHandler"
                && face.TypeArguments.Length > 0
                && face.TypeArguments[0] is not IErrorTypeSymbol)
            {
                messageName = face.TypeArguments[0].Name;
                messageSymbol = face.TypeArguments[0];
                return true;
            }
        }

        if (HandleParameterTypeOf(type) is { } handleType)
        {
            messageName = handleType.Name;
            messageSymbol = handleType;
            return true;
        }

        foreach (var suffix in new[] { "CommandHandler", "QueryHandler" })
        {
            if (type.Name.EndsWith(suffix, StringComparison.Ordinal))
            {
                messageName = type.Name.Substring(0, type.Name.Length - "Handler".Length);
                messageSymbol = null;
                return true;
            }
        }

        messageName = string.Empty;
        messageSymbol = null;
        return false;
    }

    /// <summary>
    ///     Reads the event a reaction type subscribes to: the first type argument of its event
    ///     handler interface, else its first Handle parameter type on an event handler name.
    /// </summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="eventName">The simple event type name when this method returns true.</param>
    /// <param name="eventSymbol">The event type symbol, or null when only its name resolved.</param>
    /// <returns>True when the type subscribes to an event; otherwise false.</returns>
    private static bool TryEventOf(INamedTypeSymbol type, out string eventName, out ITypeSymbol? eventSymbol)
    {
        foreach (var face in type.AllInterfaces)
        {
            if (face.Name is "IEventHandler" or "IDomainEventReaction"
                && face.TypeArguments.Length > 0
                && face.TypeArguments[0] is not IErrorTypeSymbol)
            {
                eventName = face.TypeArguments[0].Name;
                eventSymbol = face.TypeArguments[0];
                return true;
            }
        }

        if (type.Name.EndsWith("EventHandler", StringComparison.Ordinal)
            && HandleParameterTypeOf(type) is { } handleType)
        {
            eventName = handleType.Name;
            eventSymbol = handleType;
            return true;
        }

        eventName = string.Empty;
        eventSymbol = null;
        return false;
    }

    /// <summary>Returns the first Handle parameter type of the type, or null when it declares no Handle method.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The first parameter type of its Handle or HandleAsync method, or null.</returns>
    private static ITypeSymbol? HandleParameterTypeOf(INamedTypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is not IMethodSymbol method
                || method.Name is not ("Handle" or "HandleAsync")
                || method.Parameters.Length == 0)
            {
                continue;
            }

            var parameterType = method.Parameters[0].Type;
            if (parameterType is not IErrorTypeSymbol
                && !parameterType.Name.Equals("CancellationToken", StringComparison.Ordinal))
            {
                return parameterType;
            }
        }

        return null;
    }

    /// <summary>Reads the implements mark record identifiers declared on the type, across its partial parts.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The bare record identifiers of its implements marks, in source order.</returns>
    private static List<string> ImplementsMarkIds(INamedTypeSymbol type)
    {
        var ids = new List<string>();
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is not MemberDeclarationSyntax member)
            {
                continue;
            }

            foreach (var mark in MarkReader.Read(member))
            {
                if (mark.Verb == MarkVerb.Implements && mark.HasRecordId)
                {
                    ids.Add(mark.RecordId);
                }
            }
        }

        return ids;
    }

    /// <summary>Returns the handler message parameter of a method, or null when the method has none.</summary>
    /// <param name="method">The method under inspection.</param>
    /// <param name="messageSymbol">The handler message type symbol, or null when only its name resolved.</param>
    /// <param name="messageName">The simple handler message type name.</param>
    /// <returns>The parameter typed as the handler message, or the first parameter when none matches by type.</returns>
    private static IParameterSymbol? MessageParameter(IMethodSymbol? method, ITypeSymbol? messageSymbol, string messageName)
    {
        if (method is null || method.Parameters.Length == 0)
        {
            return null;
        }

        foreach (var parameter in method.Parameters)
        {
            if (messageSymbol is not null
                && SymbolEqualityComparer.Default.Equals(parameter.Type, messageSymbol))
            {
                return parameter;
            }

            if (messageSymbol is null
                && string.Equals(parameter.Type.Name, messageName, StringComparison.Ordinal))
            {
                return parameter;
            }
        }

        return method.Parameters[0];
    }

    /// <summary>Returns the type.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The enclosing named type, or null when there is none.</returns>
    private static INamedTypeSymbol? InnermostType(ISymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is INamedTypeSymbol type)
            {
                return type;
            }
        }

        return null;
    }

    /// <summary>Returns the method.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The enclosing method, or null when there is none.</returns>
    private static IMethodSymbol? InnermostMethod(ISymbol symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is IMethodSymbol method)
            {
                return method;
            }
        }

        return null;
    }

    /// <summary>Returns the identifier location of the type.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The identifier location of its first declaration, or its first symbol location.</returns>
    private static Location IdentifierLocation(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree is not null
                && reference.GetSyntax() is TypeDeclarationSyntax declaration)
            {
                return declaration.Identifier.GetLocation();
            }
        }

        return type.Locations[0];
    }

    /// <summary>Returns the location.</summary>
    /// <param name="invocation">The invocation operation whose target and arguments the check reads.</param>
    /// <returns>The invoked member name location.</returns>
    private static Location MemberLocation(IInvocationOperation invocation) =>
        invocation.Syntax is InvocationExpressionSyntax syntax
            ? MemberLocation(syntax)
            : invocation.Syntax.GetLocation();

    /// <summary>Returns the location.</summary>
    /// <param name="syntax">The invocation syntax under inspection.</param>
    /// <returns>The invoked member name location.</returns>
    private static Location MemberLocation(InvocationExpressionSyntax syntax)
    {
        if (syntax.Expression is MemberAccessExpressionSyntax access)
        {
            return access.Name is GenericNameSyntax generic
                ? generic.Identifier.GetLocation()
                : access.Name.GetLocation();
        }

        if (syntax.Expression is MemberBindingExpressionSyntax binding)
        {
            return binding.Name.GetLocation();
        }

        return syntax.Expression.GetLocation();
    }

    /// <summary>Returns true when the values contain the name by ordinal comparison; otherwise false.</summary>
    /// <param name="values">The values under inspection.</param>
    /// <param name="name">The name to find.</param>
    /// <returns>True when one value equals the name; otherwise false.</returns>
    private static bool ContainsOrdinal(ImmutableArray<string> values, string name)
    {
        foreach (var value in values)
        {
            if (string.Equals(value, name, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type declaration is generated by file name, auto-generated header, or a GeneratedCode attribute; otherwise false.</summary>
    /// <param name="declaration">The type declaration under inspection.</param>
    /// <returns>True when the declaring file is a generated file or the declaration carries GeneratedCode.</returns>
    private static bool IsGeneratedDeclaration(TypeDeclarationSyntax declaration)
    {
        if (IsGeneratedFile(declaration.SyntaxTree))
        {
            return true;
        }

        return declaration.AttributeLists.SelectMany(list => list.Attributes)
            .Any(attribute => SimpleName(attribute.Name).Equals("GeneratedCode", StringComparison.Ordinal)
                || SimpleName(attribute.Name).Equals("GeneratedCodeAttribute", StringComparison.Ordinal));
    }

    /// <summary>Returns true when a syntax tree is a generated file by extension, build folder, or auto-generated header; otherwise false.</summary>
    /// <param name="tree">The syntax tree under inspection.</param>
    /// <returns>True when the file name ends in .generated.cs, .g.cs, or .g.i.cs, sits under an obj or bin folder, or carries an auto-generated header.</returns>
    private static bool IsGeneratedFile(SyntaxTree tree)
    {
        var path = tree.FilePath?.Replace('\\', '/') ?? string.Empty;
        if (path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.IndexOf("/obj/", StringComparison.OrdinalIgnoreCase) >= 0
            || path.IndexOf("/bin/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        if (!tree.TryGetText(out var text))
        {
            return false;
        }

        var limit = Math.Min(5, text.Lines.Count);
        for (var index = 0; index < limit; index++)
        {
            var line = text.Lines[index].ToString().TrimStart();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("//", StringComparison.Ordinal)
                && line.IndexOf("<auto-generated", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (!line.StartsWith("//", StringComparison.Ordinal))
            {
                break;
            }
        }

        return false;
    }

    /// <summary>Returns the last identifier of a written name.</summary>
    /// <param name="name">The written name under inspection.</param>
    /// <returns>The simple name written last in the name syntax.</returns>
    private static string SimpleName(NameSyntax name) => name switch
    {
        SimpleNameSyntax simple => simple.Identifier.Text,
        QualifiedNameSyntax qualified => SimpleName(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleName(alias.Name),
        _ => name.ToString(),
    };

}
