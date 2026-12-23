using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the command handlers the use case records determine: one
///     <c>internal sealed class {Message}Handler</c> implementing
///     <c>ICommandHandler&lt;{Message}, {Result}&gt;</c> under
///     <c>Application/UseCases/{Aggregates}/{Stem}/</c>, loading the written aggregate
///     through its repository (or creating it through the static factory a creation
///     transition names), calling the aggregate act with the command arguments,
///     staging the change, and mapping the result from the aggregate, the command, the act outcome, or a mappings companion.
///     A simple declarative handler is sealed and non-partial with no hand-written companion.
///     A use case whose record sets <c>customHandler: true</c> generates no handler file: the
///     hand-written <c>{Message}Handler.cs</c> owns its constructor and <c>HandleAsync</c> as the
///     sanctioned custom handler slot, so it may inject dependencies beyond the generated shape
///     without a conflicting generated constructor and without a suppressed audit entry.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class CommandHandlersRenderer
{
    /// <summary>Holds cached string-converting factory lookups for a single <see cref="ProjectModel" />.</summary>
    /// <param name="Count">The source tree count when populated.</param>
    /// <param name="Factories">The discovered highest-ranked single-string factories by simple type name.</param>
    private sealed record CachedStringFactories(
        int Count,
        Dictionary<string, (string Method, string? NamespaceName, bool NullableReturn, int Rank)> Factories);

    /// <summary>Caches string-converting factory methods discovered across <see cref="ProjectModel.SourceTrees" /> per model.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, CachedStringFactories> SourceTreeStringFactoriesCache = new();

    /// <summary>Caches parsed syntax roots of shared <c>KernelRoot</c> folders per model so value-object discovery stays fast even on module-scoped sync runs.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, List<SyntaxNode>> KernelRootsCache = new();

    /// <summary>Per-model cache of parsed folder syntax roots keyed by folder and generated-file inclusion, so each folder is walked and parsed once per model.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, FolderRootsCache> FolderRootsByModel = new();

    /// <summary>The model of the active collection pass whose folder scan cache the folder helpers read, or null outside a collection pass.</summary>
    [ThreadStatic]
    private static ProjectModel? s_activeFolderScanModel;

    /// <summary>Holds the parsed folder syntax roots of one <see cref="ProjectModel" />.</summary>
    private sealed class FolderRootsCache
    {
        /// <summary>Gets or sets the source-tree set the cached roots were built from.</summary>
        internal IReadOnlyDictionary<string, SyntaxTree>? SourceTrees { get; set; }

        /// <summary>Gets or sets the count of the source-tree set when the cached roots were built.</summary>
        internal int SourceCount { get; set; } = -1;

        /// <summary>Gets the parsed root entries by folder key, matching folder paths case-insensitively.</summary>
        internal ConcurrentDictionary<string, List<CSharpRootEntry>> Entries { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Resolved command handler plan for one command use case.</summary>
    /// <param name="UseCaseId">The use case record identifier.</param>
    /// <param name="Summary">The handler class summary text.</param>
    /// <param name="MessageName">The command type name, such as <c>ExtendLoanCommand</c>.</param>
    /// <param name="ResultName">The result type name, such as <c>ExtendLoanCommandResult</c>.</param>
    /// <param name="AppNamespace">The Application use-case namespace.</param>
    /// <param name="InputsNamespace">The namespace holding the command type.</param>
    /// <param name="OutputsNamespace">The namespace holding the result type.</param>
    /// <param name="DomainNamespace">The Domain namespace of the written aggregate.</param>
    /// <param name="AggregateType">The aggregate root type name, such as <c>Loan</c>.</param>
    /// <param name="AggregateName">The aggregate name in kebab-case, such as loan.</param>
    /// <param name="Variable">The aggregate local variable name, such as loan.</param>
    /// <param name="RepositoryType">The repository interface type name, such as <c>ILoanRepository</c>.</param>
    /// <param name="RepositoryField">The repository field name, such as <c>_loanRepository</c>.</param>
    /// <param name="RepositoryParameter">The repository constructor parameter name, such as loanRepository.</param>
    /// <param name="AggregateCall">The factory call of a creation, or the awaited load call of an instance act.</param>
    /// <param name="Creation">Whether the command creates the aggregate through the factory call.</param>
    /// <param name="LoadNeedsGuard">Whether the load resolves through a nullable find and needs a null guard.</param>
    /// <param name="ActArguments">The act argument expressions in record order; empty for a creation.</param>
    /// <param name="ActName">The aggregate act the handler calls.</param>
    /// <param name="Removal">Whether the handler stages a removal instead of a store.</param>
    /// <param name="Conditional">Whether the act returns bool, so staging runs only when the act reports a change.</param>
    /// <param name="ResultExpression">The result construction expression the handler returns.</param>
    /// <param name="ClockType">The injected clock type name, or null when no act argument takes a timestamp.</param>
    /// <param name="ClockField">The clock field name, or null when no clock is injected.</param>
    /// <param name="ClockUsing">The extra using the clock type needs, or null for <c>TimeProvider</c>.</param>
    /// <param name="NotFoundException">The configured not-found exception type name thrown when the load resolves null, or null for the default <c>InvalidOperationException</c>.</param>
    /// <param name="OnMissingNoop">Whether <c>onMissing: noop</c> returns the no-op result instead of throwing when the load resolves null.</param>
    /// <param name="NoopResultExpression">The result construction returned when the aggregate is missing under <c>onMissing: noop</c>, or null to return <paramref name="ResultExpression" />.</param>
    /// <param name="Guards">The read-only guard aggregates loaded and verified before the act, in reads order; empty when the command reads no guard.</param>
    /// <param name="BulkSweep">Whether the handler sweeps every aggregate the repository lists instead of loading one aggregate.</param>
    /// <param name="BulkListCall">The awaited repository list call of a bulk sweep, or null outside a sweep.</param>
    /// <param name="BulkItemsVariable">The plural local holding the listed aggregates of a bulk sweep, or null outside a sweep.</param>
    /// <param name="ParsedType">The parsed message type injected as <c>IParsedMessage&lt;T&gt;</c>, or null when no parser exists.</param>
    /// <param name="ParsedNamespace">The namespace declaring the parsed message type, or null.</param>
    /// <param name="ContextType">The message context type injected as <c>IMessageContext&lt;T&gt;</c>, or null when no context loader exists.</param>
    /// <param name="ContextNamespace">The namespace declaring the message context type, or null.</param>
    /// <param name="MappingsType">The mappings companion type whose <c>ToResult</c> builds the result, or null for field mapping.</param>
    /// <param name="MappingsNamespace">The namespace declaring the mappings companion type, or null.</param>
    /// <param name="ActReturnsValue">Whether the Domain act returns a value captured as <c>outcome</c> for the result mapping.</param>
    /// <param name="ActAwaited">Whether the Domain act returns a task the handler awaits into <c>outcome</c>.</param>
    /// <param name="OutcomeType">The Domain act return type when it returns a value, or null.</param>
    /// <param name="NotFoundExceptionNamespace">The namespace declaring the configured not-found exception type, imported so its simple name resolves, or null when unresolved.</param>
    /// <param name="ValueObjectNamespaces">The namespaces declaring the Domain value types the act arguments convert string inputs through, imported so their factory calls resolve; empty when no conversion spells a value type name.</param>
    /// <param name="NotFoundExceptionRequiresMessage">Whether the configured not-found exception declares no parameterless constructor and requires a message string.</param>
    /// <param name="ConditionalUsesOutcome">Whether a conditional bool act result is also referenced by the result expression as <c>outcome</c>.</param>
    /// <param name="CustomHandler">Whether the use-case record sets <c>customHandler: true</c>; collection emits no file for such records, so rendered specifications carry false and stay sealed non-partial.</param>
    /// <param name="Calls">The declared port or collaborator calls the handler awaits, in declaration order; null for none.</param>
    /// <param name="StoreWhenCondition">The closed condition expression gating staging that the record declares in <c>storeWhen</c>, or null to stage unconditionally.</param>
    public sealed record HandlerSpec(
        string UseCaseId,
        string Summary,
        string MessageName,
        string ResultName,
        string AppNamespace,
        string InputsNamespace,
        string OutputsNamespace,
        string DomainNamespace,
        string AggregateType,
        string AggregateName,
        string Variable,
        string RepositoryType,
        string RepositoryField,
        string RepositoryParameter,
        string AggregateCall,
        bool Creation,
        bool LoadNeedsGuard,
        IReadOnlyList<string> ActArguments,
        string ActName,
        bool Removal,
        bool Conditional,
        string ResultExpression,
        string? ClockType,
        string? ClockField,
        string? ClockUsing,
        string? NotFoundException = null,
        bool OnMissingNoop = false,
        string? NoopResultExpression = null,
        IReadOnlyList<ReadOnlyGuardSpec>? Guards = null,
        bool BulkSweep = false,
        string? BulkListCall = null,
        string? BulkItemsVariable = null,
        string? ParsedType = null,
        string? ParsedNamespace = null,
        string? ContextType = null,
        string? ContextNamespace = null,
        string? MappingsType = null,
        string? MappingsNamespace = null,
        bool ActReturnsValue = false,
        bool ActAwaited = false,
        string? OutcomeType = null,
        string? NotFoundExceptionNamespace = null,
        IReadOnlyList<string>? ValueObjectNamespaces = null,
        bool NotFoundExceptionRequiresMessage = false,
        bool ConditionalUsesOutcome = false,
        bool CustomHandler = false,
        IReadOnlyList<CallSpec>? Calls = null,
        string? StoreWhenCondition = null)
    {
        /// <summary>Gets the declared port or collaborator calls of the handler; empty when the command declares none.</summary>
        public IReadOnlyList<CallSpec> CallList => Calls ?? [];

        /// <summary>Gets the read-only guard aggregates of the handler; empty when the command reads no guard.</summary>
        public IReadOnlyList<ReadOnlyGuardSpec> GuardList => Guards ?? [];

        /// <summary>Gets the first read-only guard aggregate, or null when the command reads no guard.</summary>
        public ReadOnlyGuardSpec? Guard => GuardList.Count > 0 ? GuardList[0] : null;
    }

    /// <summary>Resolved declared call plan of one command handler: one awaited port or collaborator invocation with its resolved argument expressions.</summary>
    /// <param name="ReceiverType">The injected port or collaborator type name, such as <c>IPaymentGateway</c>.</param>
    /// <param name="ReceiverNamespace">The namespace declaring the receiver type, or null when unresolved.</param>
    /// <param name="ReceiverField">The receiver field name, such as <c>_paymentGateway</c>.</param>
    /// <param name="ReceiverParameter">The receiver constructor parameter name, such as <c>paymentGateway</c>.</param>
    /// <param name="MethodName">The method the handler invokes on the receiver.</param>
    /// <param name="Arguments">The resolved argument expressions in declaration order.</param>
    /// <param name="ResultVariable">The local capturing the awaited result, or null when the call result is discarded.</param>
    /// <param name="BeforeAct">Whether the call runs before the aggregate act instead of after staging.</param>
    public sealed record CallSpec(
        string ReceiverType,
        string? ReceiverNamespace,
        string ReceiverField,
        string ReceiverParameter,
        string MethodName,
        IReadOnlyList<string> Arguments,
        string? ResultVariable,
        bool BeforeAct);

    /// <summary>Resolved read-only guard plan of one command handler: the guard aggregate is loaded through its repository and verified before the act.</summary>
    /// <param name="AggregateType">The guard aggregate root type name, such as <c>Copy</c>.</param>
    /// <param name="AggregateName">The guard aggregate name in kebab-case, such as copy.</param>
    /// <param name="Variable">The guard local variable name, such as copy.</param>
    /// <param name="RepositoryType">The guard repository interface type name, such as <c>ICopyRepository</c>.</param>
    /// <param name="RepositoryField">The guard repository field name, such as <c>_copyRepository</c>.</param>
    /// <param name="RepositoryParameter">The guard repository constructor parameter name, such as copyRepository.</param>
    /// <param name="DomainNamespace">The Domain namespace of the guard aggregate.</param>
    /// <param name="LoadCall">The awaited guard load call expression.</param>
    /// <param name="LoadNeedsGuard">Whether the guard load resolves through a nullable find and needs a null guard.</param>
    /// <param name="VerificationCall">The guard verification call expression without a trailing semicolon, such as <c>copy.RequireWorkspace(command.CopyId)</c>.</param>
    /// <param name="VerificationIsAsync">Whether the guard verification returns a task the handler awaits.</param>
    public sealed record ReadOnlyGuardSpec(
        string AggregateType,
        string AggregateName,
        string Variable,
        string RepositoryType,
        string RepositoryField,
        string RepositoryParameter,
        string DomainNamespace,
        string LoadCall,
        bool LoadNeedsGuard,
        string VerificationCall,
        bool VerificationIsAsync);

    /// <summary>The use-case verbs that declare the removal of the aggregate they write, matching the repository renderers.</summary>
    private static readonly HashSet<string> DeletionVerbs = new(StringComparer.Ordinal) { "remove", "delete", "erase" };

    /// <summary>The act argument names that take the injected clock timestamp instead of a command property.</summary>
    private static readonly HashSet<string> ClockArgumentNames = new(StringComparer.Ordinal) { "HandledAt", "Now", "UtcNow", "OccurredAt" };

    /// <summary>The base type names of a hand-written message parser the generated handler binds through its parsed message.</summary>
    private static readonly HashSet<string> ParserTypeNames = new(StringComparer.Ordinal) { "IParsedMessage", "ICommandParser", "IQueryParser", "IMessageParser" };

    /// <summary>The top-level record field declaring what a command does when its target aggregate is missing: <c>not-found</c> (default) or <c>noop</c>.</summary>
    private const string OnMissingField = "onMissing";

    /// <summary>The <c>onMissing</c> value that returns the no-op result instead of throwing when the aggregate is not found.</summary>
    private const string OnMissingNoopValue = "noop";

    /// <summary>The top-level record field declaring that a hand-written handler owns the use case: <c>customHandler: true</c>.</summary>
    private const string CustomHandlerField = "customHandler";

    /// <summary>The repository list method names a bulk sweep may call to enumerate the written aggregate.</summary>
    private static readonly HashSet<string> BulkListMethodNames = new(StringComparer.Ordinal) { "ListAsync", "GetAllAsync", "ListAllAsync", "FindAllAsync" };

    /// <summary>
    ///     Collects one generated sealed command handler per command use case the records
    ///     determine: the command writes exactly the aggregate whose folder holds it, reads
    ///     nothing or read-only guard aggregates it can verify (consistency holds run before
    ///     the handler, not inside it), declares no inline effect, maps every act argument
    ///     from the command, a parsed message, a message context, a value conversion or the
    ///     clock, and maps every output through the closed result table, the aggregate
    ///     state, the act outcome, or a mappings companion. A use case with <c>customHandler: true</c>
    ///     generates no handler file and records no suppressed audit entry, even under suppression
    ///     bypass, because the hand-written handler is the sanctioned custom handler slot. A hand-written
    ///     handler without <c>customHandler: true</c>, a hand-written <c>HandleAsync</c>, or any type
    ///     in the use-case subtree implementing the command handler contract silently
    ///     suppresses generation. Every other undetermined command reports one actionable
    ///     sync error and renders no file.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated <c>command-handlers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    /// <param name="warnings">The optional warning list for non-blocking Tier A/B shape-gate skips; defaults to <paramref name="errors" /> when null.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors,
        List<string>? warnings = null)
    {
        var previous = s_activeFolderScanModel;
        s_activeFolderScanModel = model;
        try
        {
            CollectCore(model, target, files, errors, warnings);
        }
        finally
        {
            s_activeFolderScanModel = previous;
        }
    }

    /// <summary>Collects generated command handler files with the folder scan cache of <paramref name="model" /> active.</summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated <c>command-handlers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    /// <param name="warnings">The optional warning list for non-blocking Tier A/B shape-gate skips; defaults to <paramref name="errors" /> when null.</param>
    private static void CollectCore(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors,
        List<string>? warnings = null)
    {
        var shapeWarnings = warnings ?? errors;
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (record.Field(RecordFields.Kind) != "command")
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(record.Id))
            {
                continue;
            }

            var aggregate = UseCaseQueries.AggregateOf(model, record);

            if (aggregate is null
                || !Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggregateName)
                || aggregateName.Length == 0)
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, "command");
            var resultName = UseCaseMessagesRenderer.ResultNameOf(stem, "command");
            var segment = Naming.PluralPascal(aggregateName);
            var aggregatePascal = Naming.Pascal(aggregateName);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";
            var (inputsNamespace, outputsNamespace) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", segment, stem);
            var domainFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain", segment);
            var handlerPath = Path.Combine(useCaseFolder, $"{SyncNaming.AppendSuffixOnce(messageName, "Handler")}.generated.cs");

            var customHandler = record.Flag(CustomHandlerField);

            // The hand-written custom handler slot owns its constructor and HandleAsync, so
            // generation emits no shell for it, even under suppression bypass, and records
            // no suppressed audit entry for the sanctioned slot.
            if (customHandler || SweepPersistenceRenderer.IsDispatchSweep(record, model))
            {
                continue;
            }

            var inspection = InspectUseCaseFolder(useCaseFolder, messageName);

            if (inspection.Suppressed
                && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                RecordAudit(
                    model,
                    module,
                    record.Id,
                    handlerPath,
                    "suppressed",
                    inspection.SuppressorPath,
                    inspection.SuppressionTrigger ?? "non-partial-type",
                    "A hand-written handler suppresses generation.");
                continue;
            }

            if (!SyncPlan.UseCaseMessageExists(model, record, module, moduleFolder, contractsFolder, messageName))
            {
                continue;
            }

            if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true) is { } declaredMessage)
            {
                messageName = declaredMessage.TypeName;
                inputsNamespace = declaredMessage.Namespace;
            }

            if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, resultName, ignoreCase: true) is { } declaredResult)
            {
                resultName = declaredResult.TypeName;
                outputsNamespace = declaredResult.Namespace;
            }

            if (inspection.PreservationReason is { Length: > 0 } preserveReason)
            {
                shapeWarnings.Add(preserveReason);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", inspection.SuppressorPath, "shape-gate", preserveReason);
                continue;
            }

            var writes = record.Ids(RecordFields.Writes);

            if (writes.Count != 1 || !string.Equals(writes[0], aggregate.Id, StringComparison.Ordinal))
            {
                var writesWarning = $"Use case '{record.Id}' writes {(writes.Count == 0 ? "nothing" : string.Join(", ", writes))} but sits under aggregate '{aggregate.Id}'; command-handlers generates only commands writing exactly their aggregate.";
                shapeWarnings.Add(writesWarning);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", writesWarning);
                continue;
            }

            var context = ContextOf(moduleFolder, useCaseFolder, contractsFolder, segment, stem, messageName);
            var companion = MappingsCompanionOf(useCaseFolder, moduleFolder, segment, stem);
            var declaredCommandProps = DeclaredMessagePropertiesOf(useCaseFolder, contractsFolder, moduleFolder, segment, stem, messageName);
            var declaredNullableProps = DeclaredNullableMessagePropertiesOf(useCaseFolder, contractsFolder, moduleFolder, segment, stem, messageName);

            var inputs = new List<ScaffoldPlan.ScaffoldInput>();
            foreach (var candidateInput in ScaffoldPlan.ReadInputs(record))
            {
                if (!SyncPlan.IsTopLevelFieldName(candidateInput.Name))
                {
                    continue;
                }

                if (!string.Equals(candidateInput.Origin, "derived", StringComparison.Ordinal))
                {
                    inputs.Add(candidateInput);
                    continue;
                }

                var derivedProp = ScaffoldNaming.PropertyName(candidateInput.Name);
                if (declaredCommandProps.ContainsKey(derivedProp))
                {
                    inputs.Add(candidateInput);
                }
                else if (candidateInput.Type == "id" && declaredCommandProps.ContainsKey(derivedProp + "Id"))
                {
                    inputs.Add(candidateInput with { Name = Naming.Kebab(derivedProp + "Id") });
                }
            }

            var inputNodes = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var node in record.Objects(RecordFields.Inputs))
            {
                var rawName = SyncPlan.EntryText(node, RecordFields.Name);
                if (!SyncPlan.IsTopLevelFieldName(rawName))
                {
                    continue;
                }

                if (!string.Equals(SyncPlan.EntryText(node, RecordFields.Origin), "derived", StringComparison.Ordinal))
                {
                    inputNodes.TryAdd(rawName, node);
                    continue;
                }

                var derivedProp = ScaffoldNaming.PropertyName(rawName);
                if (declaredCommandProps.ContainsKey(derivedProp))
                {
                    inputNodes.TryAdd(rawName, node);
                }
                else if (SyncPlan.EntryText(node, RecordFields.Type) == "id" && declaredCommandProps.ContainsKey(derivedProp + "Id"))
                {
                    inputNodes.TryAdd(Naming.Kebab(derivedProp + "Id"), node);
                }
            }
            var otherReads = ReadEntriesOf(record)
                .Where(entry => !string.Equals(entry.Purpose, "snapshot", StringComparison.Ordinal))
                .Select(entry => entry.Id)
                .Where(read => !string.Equals(read, aggregate.Id, StringComparison.Ordinal)
                    && !read.StartsWith("setting/", StringComparison.Ordinal)
                    && !read.StartsWith("rule-table/", StringComparison.Ordinal))
                .ToList();
            var guards = new List<ReadOnlyGuardSpec>();
            var guardBoundInputs = new List<ScaffoldPlan.ScaffoldInput>();
            var guardsResolved = true;

            if (context is null)
            {
                foreach (var otherRead in otherReads)
                {
                    var guard = GuardOf(model, target, record, otherRead, inputs, declaredCommandProps, declaredNullableProps, out var boundInputs);
                    if (guard is null)
                    {
                        guardsResolved = false;
                        break;
                    }

                    guards.Add(guard);
                    guardBoundInputs.AddRange(boundInputs);
                }
            }

            if (!guardsResolved)
            {
                var readsWarning = $"Use case '{record.Id}' reads {string.Join(", ", otherReads)}; command-handlers generates only commands that read nothing or only read-only guard aggregates carrying a Require, Ensure or Check verification method and an identifying input.";
                shapeWarnings.Add(readsWarning);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", readsWarning);
                continue;
            }

            if (HasInlineEffect(record))
            {
                var inlineError = $"Use case '{record.Id}' declares an inline effect; command-handlers leaves inline effects hand-written.";
                errors.Add(inlineError);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", inlineError);
                continue;
            }

            var loaders = inputs
                .Where(input => MatchesWrittenAggregate(input, aggregateName, aggregatePascal, module))
                .ToList();
            var domainSegment = segment;
            string? createsFactory = null;
            var (declaredCreates, createsAggregateId, declaredFactory) = CreatesOf(record);

            if (declaredCreates == true && createsAggregateId is { Length: > 0 })
            {
                var createsBaseId = SyncNaming.StripFragment(createsAggregateId);

                if (!string.Equals(createsBaseId, aggregate.Id, StringComparison.Ordinal))
                {
                    var createsTarget = model.Records.FirstOrDefault(candidate =>
                        candidate.Type == RecordTypes.Aggregate
                        && string.Equals(SyncNaming.StripFragment(candidate.Id), createsBaseId, StringComparison.Ordinal));

                    if (createsTarget is null
                        || !Identifiers.TrySplit(createsTarget.Id, out _, out _, out var createsName)
                        || createsName.Length == 0)
                    {
                        var createsWarning = $"Use case '{record.Id}' declares creates '{createsAggregateId}' but no such aggregate record exists; command-handlers generates only creations of a declared aggregate.";
                        shapeWarnings.Add(createsWarning);
                        RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", createsWarning);
                        continue;
                    }

                    aggregate = createsTarget;
                    aggregateName = createsName;
                    aggregatePascal = Naming.Pascal(createsName);
                    domainSegment = Naming.PluralPascal(createsName);
                    domainFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain", domainSegment);
                }
            }

            if (declaredCreates == true
                && declaredFactory is { Length: > 0 } factoryName
                && IsValidIdentifier(factoryName))
            {
                createsFactory = factoryName;
            }

            var transitions = aggregate.Transitions();
            var creationTransition = transitions.Any(transition =>
                string.Equals(transition.From.Trim(), "-", StringComparison.Ordinal)
                && string.Equals(SyncNaming.StripFragment(transition.MovedBy.Trim()), record.Id, StringComparison.Ordinal));
            var stateless = aggregate.Objects(RecordFields.States).Count == 0 && transitions.Count == 0;
            var creation = declaredCreates ?? (creationTransition || (stateless && loaders.Count == 0));
            var variable = char.ToLowerInvariant(aggregatePascal[0]) + aggregatePascal[1..];
            var escapedVariable = SyncNaming.EscapeIdentifier(variable);
            var repositoryType = "I" + aggregatePascal + "Repository";
            var repositoryField = "_" + variable + "Repository";
            ScaffoldPlan.ScaffoldInput? loader = null;
            var bulkSweep = false;
            string? bulkListCall = null;
            string? bulkItemsVariable = null;
            string? bulkActName = null;
            var bulkBoundInputs = new List<ScaffoldPlan.ScaffoldInput>();
            var aggregateCall = "";
            var loadNeedsGuard = false;
            var loadedFromContext = false;
            var contextLoadedNullable = false;
            var excludedLoaderInputs = new HashSet<ScaffoldPlan.ScaffoldInput>(ReferenceEqualityComparer.Instance);

            if (!creation && context is not null)
            {
                var matchingContextAggProps = context.Properties
                    .Where(prop => string.Equals(prop.BaseType, aggregatePascal, StringComparison.Ordinal))
                    .ToList();
                if (matchingContextAggProps.Count == 1)
                {
                    loadedFromContext = true;
                    contextLoadedNullable = matchingContextAggProps[0].Nullable;
                    loadNeedsGuard = contextLoadedNullable;
                    aggregateCall = $"_context.Value.{matchingContextAggProps[0].Name}";
                    foreach (var loaderCandidate in loaders.Where(input => RoleOf(input, inputNodes) is not "actor"))
                    {
                        loader ??= loaderCandidate;
                        excludedLoaderInputs.Add(loaderCandidate);
                    }
                }
            }

            if (!creation && !loadedFromContext)
            {
                var targetInputs = inputs.Where(input => RoleOf(input, inputNodes) == "target").ToList();
                var eligibleLoaders = loaders.Where(input => RoleOf(input, inputNodes) is not ("actor" or "scope")).ToList();
                if (eligibleLoaders.Count == 0 && loaders.Count == 1)
                {
                    eligibleLoaders = loaders;
                }

                if (targetInputs.Count > 1)
                {
                    var roleError = $"Use case '{record.Id}' names {targetInputs.Count} inputs with role target; keep exactly one target input.";
                    errors.Add(roleError);
                    RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", roleError);
                    continue;
                }

                if (targetInputs.Count == 1 && !loaders.Any(candidate => ReferenceEquals(candidate, targetInputs[0])))
                {
                    var roleError = $"Use case '{record.Id}' input '{targetInputs[0].Name}' declares role target but does not identify {aggregatePascal}Id; the target input must identify the written aggregate.";
                    errors.Add(roleError);
                    RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", roleError);
                    continue;
                }

                if (eligibleLoaders.Count == 0)
                {
                    var alternate = AlternateLoadCallOf(domainFolder, aggregatePascal, inputs, repositoryField, declaredCommandProps, declaredNullableProps, out var altNeedsGuard, out var altBoundInputs);
                    if (alternate is not null)
                    {
                        aggregateCall = alternate;
                        loadNeedsGuard = altNeedsGuard;
                        foreach (var boundInput in altBoundInputs)
                        {
                            excludedLoaderInputs.Add(boundInput);
                        }
                    }
                    else
                    {
                        var bulk = BulkOf(record, aggregate, domainFolder, aggregatePascal, aggregateName, repositoryField, inputs, out bulkBoundInputs);
                        bulkItemsVariable = bulk?.ItemsVariable;
                        bulkActName = bulk?.ActName;

                        if (bulk is null)
                        {
                            var missingWarning = $"Use case '{record.Id}' names no input identifying {aggregatePascal}Id to load; add one or declare a creation transition moved by the use case.";
                            shapeWarnings.Add(missingWarning);
                            RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", missingWarning);
                            continue;
                        }

                        bulkSweep = true;
                        bulkListCall = bulk.Value.ListCall;
                    }
                }
                else
                {
                    var targetLoaders = loaders.Where(input => RoleOf(input, inputNodes) == "target").ToList();

                    if (targetLoaders.Count == 1)
                    {
                        loader = targetLoaders[0];
                    }
                    else
                    {
                        var callerLoaders = eligibleLoaders.Where(input => input.Origin == "caller").ToList();
                        var candidates = callerLoaders.Count == 1 ? callerLoaders : eligibleLoaders;

                        if (candidates.Count != 1)
                        {
                            var loaderError = $"Use case '{record.Id}' names {candidates.Count} inputs identifying {aggregatePascal}Id; keep exactly one loader input or mark one with role target.";
                            errors.Add(loaderError);
                            RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", loaderError);
                            continue;
                        }

                        loader = candidates[0];
                    }
                }
            }

            if (!creation && !bulkSweep && !loadedFromContext && aggregateCall.Length == 0)
            {
                var load = LoadCallOf(record, domainFolder, aggregatePascal, loader!, inputs, repositoryField, errors, declaredCommandProps, declaredNullableProps, out loadNeedsGuard, out var boundInputs);

                if (load is null)
                {
                    RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", $"Use case '{record.Id}' repository loader parameters could not bind to command inputs.");
                    continue;
                }

                aggregateCall = load;
                excludedLoaderInputs.Add(loader!);

                foreach (var boundInput in boundInputs)
                {
                    excludedLoaderInputs.Add(boundInput);
                }
            }

            if (bulkSweep)
            {
                foreach (var boundInput in bulkBoundInputs)
                {
                    excludedLoaderInputs.Add(boundInput);
                }
            }

            foreach (var boundInput in guardBoundInputs)
            {
                excludedLoaderInputs.Add(boundInput);
            }

            var actInputs = inputs.Where(input => !excludedLoaderInputs.Contains(input)).ToList();
            if (!inspection.HasParser && (companion is null || companion.Builders.Count == 0))
            {
                var refusal = ActRefusalOf(record, actInputs, inputNodes, stem);
                if (refusal is not null)
                {
                    errors.Add(refusal);
                    RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", refusal);
                    continue;
                }
            }

            var actName = bulkSweep && bulkActName is not null
                ? bulkActName
                : ResolveActName(domainFolder, aggregatePascal, record, aggregate, stem, creation, actInputs.Count);

            if (creation && createsFactory is { Length: > 0 })
            {
                actName = createsFactory;
            }

            var declaredActArguments = ActArgumentsOf(record);
            var transformsNeedClock = TransformsNeedClockOf(record);
            var actSignature = InspectAggregateAct(domainFolder, aggregatePascal, actName, creation, actInputs, context?.TypeName);
            var outputsNeedClock = !UseCaseMessagesRenderer.DeclaresOutputsNone(record)
                && UseCaseMessagesRenderer.ResultFieldsOf(record, "command", resultName, aggregateName)
                    .Any(field =>
                    {
                        var prop = ScaffoldNaming.PropertyName(field.Name);
                        return field.CSharpType.TrimEnd('?') is "DateTimeOffset" or "DateTime"
                            && IsClockName(prop, inputs.Any(i => string.Equals(ScaffoldNaming.PropertyName(i.Name), prop, StringComparison.Ordinal)));
                    });
            var companionNeedsClock = companion is not null
                && companion.Builders.Any(b => b.Parameters.Any(p => p.TypeName is "DateTimeOffset" or "DateTime"));
            var (clockType, clockField, clockExpression, clockUsing) = ClockOf(
                model,
                target,
                moduleNamespace,
                actInputs,
                actSignature.ClockParameterIndex >= 0 || outputsNeedClock || companionNeedsClock || transformsNeedClock);
            var sharedRoots = SharedTypeRootsOf(model, domainFolder, moduleFolder, contractsFolder);
            var (idGeneration, idNamespace) = IdGenerationWithNamespaceOf(sharedRoots, aggregatePascal);
            var actArguments = BuildActArguments(
                actInputs,
                actSignature.ClockParameterIndex,
                clockExpression,
                actSignature.ParameterTypes,
                actSignature.ParameterNames,
                FromCodeTypeNamesOf(domainFolder, moduleFolder),
                ValueFactoriesOf(sharedRoots),
                StringFactoriesOf(model, domainFolder, moduleFolder),
                inspection.HasParser ? "_parsed.Value" : null,
                inspection.ParserProperties,
                inspection.ParserParsedType,
                context,
                actSignature.ContextParameterIndex,
                companion,
                declaredCommandProps,
                messageName,
                aggregatePascal,
                idGeneration,
                idNamespace,
                creation,
                declaredActArguments,
                escapedVariable,
                out var convertedValueTypes,
                out var unmappableArgument,
                out var usedClockInAct,
                out var usedMappingsInAct);

            if (!usedClockInAct && !outputsNeedClock && !transformsNeedClock && actSignature.ClockParameterIndex < 0)
            {
                clockType = null;
                clockField = null;
                clockExpression = null;
                clockUsing = null;
            }

            if (unmappableArgument is not null
                || actArguments.Any(argument => string.Equals(argument, "default!", StringComparison.Ordinal)))
            {
                var unmappableDetail = unmappableArgument
                    ?? "has no matching command input";
                var unmappableWarning = $"Use case '{record.Id}' act '{actName}' argument {unmappableDetail} cannot be mapped from the command inputs; command-handlers generates only handlers whose Domain arguments map from a command input, a single-string value factory, the clock, a message context, or a generated identity.";
                shapeWarnings.Add(unmappableWarning);
                RecordAudit(model, module, record.Id, Path.Combine(useCaseFolder, $"{SyncNaming.AppendSuffixOnce(messageName, "Handler")}.generated.cs"), "shape-refused", inspection.SuppressorPath, "shape-gate", unmappableWarning);
                continue;
            }

            if (!creation && !DeletionVerbs.Contains(useCaseName.Split('-')[0]) && !actSignature.ActFound && AggregateTypeDeclared(domainFolder, aggregatePascal))
            {
                var actWarning = $"Use case '{record.Id}' aggregate '{aggregatePascal}' declares no '{actName}' act; command-handlers refuses to emit a call to a missing Domain method.";
                shapeWarnings.Add(actWarning);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", actWarning);
                continue;
            }

            var (callSpecs, callsRefusal, _) = CallsOf(
                model,
                record,
                inputs.Select(input => ScaffoldNaming.PropertyName(input.Name)).ToList(),
                context,
                escapedVariable,
                clockExpression,
                idGeneration);

            if (callsRefusal is not null)
            {
                errors.Add(callsRefusal);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", callsRefusal);
                continue;
            }

            if (creation)
            {
                aggregateCall = $"{aggregatePascal}.{actName}({string.Join(", ", actArguments)})";
            }

            var actReturnsValue = !creation
                && actSignature.ActFound
                && actSignature.ReturnType is { Length: > 0 }
                && actSignature.ReturnType is not ("void" or "bool" or "Boolean");
            var outcomeType = actReturnsValue ? actSignature.ReturnType : null;
            var effectiveOutcomeType = !creation && actSignature.ReturnsBool ? "bool" : outcomeType;

            string? storeWhenCondition = null;
            var rawStoreWhen = record.Field(RecordFields.StoreWhen)?.Trim();

            if (rawStoreWhen is { Length: > 0 }
                && !string.Equals(rawStoreWhen, "always", StringComparison.OrdinalIgnoreCase))
            {
                string? condition = null;

                if (string.Equals(rawStoreWhen, "changed", StringComparison.Ordinal))
                {
                    if (!creation && actSignature.ReturnsBool)
                    {
                        condition = "outcome";
                    }
                    else if (outcomeType is { Length: > 0 }
                        && DeclaredPropertiesOfType(NormalizeType(outcomeType), sharedRoots).ContainsKey("Changed"))
                    {
                        condition = "outcome.Changed";
                    }
                }
                else
                {
                    condition = ResolveTransform(
                        rawStoreWhen,
                        escapedVariable,
                        clockExpression,
                        idGeneration,
                        inputs.Select(input => ScaffoldNaming.PropertyName(input.Name)).ToList(),
                        context,
                        effectiveOutcomeType is not null,
                        out _);

                    if (string.Equals(condition, "outcome", StringComparison.Ordinal) && !actSignature.ReturnsBool)
                    {
                        condition = null;
                    }

                    if (condition is not null
                        && condition.StartsWith("outcome.", StringComparison.Ordinal)
                        && effectiveOutcomeType is null)
                    {
                        condition = null;
                    }
                }

                if (condition is null)
                {
                    var storeWhenWarning = $"Use case '{record.Id}' declares storeWhen '{rawStoreWhen}' that cannot be resolved against the act outcome, the aggregate, the command inputs, or the context; command-handlers generates only handlers whose staging condition is closed.";
                    shapeWarnings.Add(storeWhenWarning);
                    RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", storeWhenWarning);
                    continue;
                }

                storeWhenCondition = condition;
            }

            var loaderProperty = loader is null ? null : ScaffoldNaming.PropertyName(loader.Name);
            var result = ResultExpressionOf(
                record,
                aggregate,
                module,
                aggregateName,
                aggregatePascal,
                escapedVariable,
                messageName,
                resultName,
                null,
                useCaseFolder,
                moduleFolder,
                segment,
                stem,
                loaderProperty,
                clockExpression,
                effectiveOutcomeType,
                context,
                inspection.HasParser ? inspection.ParserParsedType : null,
                sharedRoots,
                declaredCommandProps,
                contextLoadedNullable,
                out var refusal2,
                out var noopResult,
                out var mappingsType,
                out var mappingsNamespace,
                out var nullableContextNoopSupported);

            if (usedMappingsInAct && mappingsNamespace is null && companion is { NamespaceName.Length: > 0 })
            {
                mappingsNamespace = companion.NamespaceName;
            }

            if (refusal2 is not null)
            {
                errors.Add(refusal2);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", refusal2);
                continue;
            }

            var inlineSweep = SweepPersistenceRenderer.TryParse(record, model) is { Mode: "inline" } parsedSweep
                ? parsedSweep
                : null;
            if (inlineSweep is not null && !string.IsNullOrWhiteSpace(inlineSweep.ResultCountOutput))
            {
                bulkSweep = true;
            }

            if (bulkSweep && inlineSweep is null && (result!.Contains($"{escapedVariable}.", StringComparison.Ordinal) || result.Contains("outcome", StringComparison.Ordinal)))
            {
                var bulkWarning = $"Use case '{record.Id}' bulk sweep result maps from the swept aggregate; command-handlers generates bulk sweeps only with an empty result or outputs mapped from the command.";
                shapeWarnings.Add(bulkWarning);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", bulkWarning);
                continue;
            }

            if (HandWrittenResultRefusal(record.Id, resultName, result!, useCaseFolder, moduleFolder, segment, stem) is { } arityWarning)
            {
                shapeWarnings.Add(arityWarning);
                RecordAudit(model, module, record.Id, handlerPath, "shape-refused", null, "shape-gate", arityWarning);
                continue;
            }

            string? notFoundException = null;
            string? notFoundNamespace = null;
            var notFoundRequiresMessage = false;

            if (PlatformTypeLocator.ResolveKernelTypeNamespace(model, "UnknownRecordDomainException") is { Length: > 0 } kernelNotFoundNs)
            {
                notFoundException = "UnknownRecordDomainException";
                notFoundNamespace = kernelNotFoundNs;
                notFoundRequiresMessage = ExceptionRequiresMessage(model, notFoundException);
            }
            var valueObjectNamespaces = new List<string>();

            foreach (var convertedType in convertedValueTypes)
            {
                var resolvedNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, convertedType.TypeName)
                    ?? convertedType.NamespaceName;

                if (resolvedNamespace is { Length: > 0 } && !valueObjectNamespaces.Contains(resolvedNamespace, StringComparer.Ordinal))
                {
                    valueObjectNamespaces.Add(resolvedNamespace);
                }
            }

            var spec = new HandlerSpec(
                record.Id,
                SummaryOf(record),
                messageName,
                resultName,
                appNamespace,
                inputsNamespace,
                outputsNamespace,
                $"{moduleNamespace}.Domain.{domainSegment}",
                aggregatePascal,
                aggregateName,
                escapedVariable,
                repositoryType,
                repositoryField,
                variable + "Repository",
                aggregateCall,
                creation,
                loadNeedsGuard,
                creation ? [] : actArguments,
                actName,
                DeletionVerbs.Contains(useCaseName.Split('-')[0]),
                !creation && actSignature.ReturnsBool,
                result!,
                clockType,
                clockField,
                clockUsing,
                notFoundException,
                string.Equals(record.Field(OnMissingField), OnMissingNoopValue, StringComparison.Ordinal)
                    || (contextLoadedNullable && nullableContextNoopSupported),
                noopResult,
                guards,
                bulkSweep,
                bulkListCall,
                bulkItemsVariable,
                ParsedType: inspection.HasParser ? inspection.ParserParsedType : null,
                ParsedNamespace: inspection.HasParser ? inspection.ParserNamespace : null,
                ContextType: context?.TypeName,
                ContextNamespace: context?.NamespaceName,
                MappingsType: mappingsType,
                MappingsNamespace: mappingsNamespace,
                ActReturnsValue: actReturnsValue,
                ActAwaited: actSignature.ReturnIsAsync,
                OutcomeType: outcomeType,
                NotFoundExceptionNamespace: notFoundNamespace,
                ValueObjectNamespaces: valueObjectNamespaces,
                NotFoundExceptionRequiresMessage: notFoundRequiresMessage,
                ConditionalUsesOutcome: !creation && actSignature.ReturnsBool && result!.Contains("outcome", StringComparison.Ordinal),
                CustomHandler: customHandler,
                Calls: callSpecs,
                StoreWhenCondition: storeWhenCondition);

            handlerPath = Path.Combine(useCaseFolder, $"{SyncNaming.AppendSuffixOnce(messageName, "Handler")}.generated.cs");
            files.Add(new SyncPlan.SyncedFile(handlerPath, RenderDotnet(spec)));
            RecordAudit(model, module, record.Id, handlerPath, "generated", null, "file-name");
        }
    }

    /// <summary>
    ///     Rewrites the using block of one rendered file in place, keeping only the namespaces
    ///     <see cref="SyncNaming.TrimUsings" /> retains for the rendered body beyond the using block.
    /// </summary>
    /// <param name="lines">The rendered file lines, opening with the unified file header.</param>
    /// <param name="currentNamespace">The namespace the file declares.</param>
    private static void TrimRenderedUsings(List<string> lines, string currentNamespace)
    {
        const int headerLineCount = 4;

        if (lines.Count <= headerLineCount)
        {
            return;
        }

        var candidates = new List<string>();
        var index = headerLineCount;

        while (index < lines.Count
            && lines[index].StartsWith("using ", StringComparison.Ordinal)
            && lines[index].EndsWith(';'))
        {
            candidates.Add(lines[index]["using ".Length..^1].Trim());
            index++;
        }

        if (candidates.Count == 0)
        {
            return;
        }

        var restStart = index;

        if (restStart < lines.Count && lines[restStart].Length == 0)
        {
            restStart++;
        }

        var body = string.Join("\n", lines.Skip(restStart));
        var trimmed = SyncNaming.TrimUsings(candidates, body, currentNamespace).ToList();

        // TimeProvider is missing from the trimmer representative lists, so a body that
        // names it keeps the System using its clock field resolves through.
        if (candidates.Contains("System")
            && !trimmed.Contains("System")
            && body.Contains("TimeProvider", StringComparison.Ordinal))
        {
            trimmed.Add("System");
            trimmed.Sort(StringComparer.Ordinal);
        }
        lines.RemoveRange(headerLineCount, restStart - headerLineCount);

        for (var position = 0; position < trimmed.Count; position++)
        {
            lines.Insert(headerLineCount + position, $"using {trimmed[position]};");
        }

        if (trimmed.Count > 0)
        {
            lines.Insert(headerLineCount + trimmed.Count, "");
        }
    }

    /// <summary>
    ///     Renders one command handler as C#: an <c>internal sealed class</c> implementing
    ///     <c>ICommandHandler&lt;{Message}, {Result}&gt;</c> with explicit constructor-injected
    ///     fields, creating or loading the aggregate, calling the act (staging inside the act
    ///     result when the act returns bool), and returning the mapped result. Collection emits
    ///     no file for a <c>customHandler: true</c> record, so specifications reaching this
    ///     renderer are standard sealed handlers.
    /// </summary>
    /// <param name="spec">The resolved command handler specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderDotnet(HandlerSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var handlerName = SyncNaming.AppendSuffixOnce(spec.MessageName, "Handler");

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Commands.Abstractions",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
            spec.OutputsNamespace,
            spec.DomainNamespace,
        };

        if (spec.NotFoundExceptionNamespace is { Length: > 0 } notFoundNamespace)
        {
            usings.Add(notFoundNamespace);
        }

        foreach (var valueNamespace in spec.ValueObjectNamespaces ?? Array.Empty<string>())
        {
            if (valueNamespace.Length > 0)
            {
                usings.Add(valueNamespace);
            }
        }

        if (spec.ClockUsing is { Length: > 0 } clockUsing)
        {
            usings.Add(clockUsing);
        }

        foreach (var guardSpec in spec.GuardList)
        {
            usings.Add(guardSpec.DomainNamespace);
        }

        if (spec.ParsedType is not null || spec.ContextType is not null)
        {
            usings.Add("LiteBus.Messaging.Abstractions");
        }

        if (spec.ParsedNamespace is { Length: > 0 } parsedNamespace)
        {
            usings.Add(parsedNamespace);
        }

        if (spec.ContextNamespace is { Length: > 0 } contextNamespace)
        {
            usings.Add(contextNamespace);
        }

        if (spec.MappingsNamespace is { Length: > 0 } mappingsNamespace)
        {
            usings.Add(mappingsNamespace);
        }

        foreach (var call in spec.CallList)
        {
            if (call.ReceiverNamespace is { Length: > 0 } receiverNamespace)
            {
                usings.Add(receiverNamespace);
            }
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(spec.Summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.UseCaseId));
        var classDeclaration = spec.CustomHandler
            ? $"internal sealed partial class {handlerName} : ICommandHandler<{spec.MessageName}, {spec.ResultName}>"
            : $"internal sealed class {handlerName} : ICommandHandler<{spec.MessageName}, {spec.ResultName}>";
        if (classDeclaration.Length <= 140)
        {
            lines.Add(classDeclaration);
        }
        else
        {
            lines.Add(spec.CustomHandler
                ? $"internal sealed partial class {handlerName}"
                : $"internal sealed class {handlerName}");
            lines.Add($"    : ICommandHandler<{spec.MessageName}, {spec.ResultName}>");
        }
        lines.Add("{");
        lines.Add($"    /// <summary>The {spec.AggregateName} store the handler loads and stages.</summary>");
        lines.Add($"    private readonly {spec.RepositoryType} {SyncNaming.EscapeIdentifier(spec.RepositoryField)};");

        foreach (var guardSpec in spec.GuardList)
        {
            lines.Add("");
            lines.Add($"    /// <summary>The {guardSpec.AggregateName} store the handler loads as a read-only guard.</summary>");
            lines.Add($"    private readonly {guardSpec.RepositoryType} {SyncNaming.EscapeIdentifier(guardSpec.RepositoryField)};");
        }

        if (spec.ClockType is not null && spec.ClockField is not null)
        {
            lines.Add("");
            lines.Add($"    /// <summary>The {spec.ClockType} the handler stamps act timestamps from.</summary>");
            lines.Add($"    private readonly {spec.ClockType} {spec.ClockField};");
        }

        if (spec.ParsedType is { Length: > 0 } parsedType)
        {
            lines.Add("");
            lines.Add($"    /// <summary>The parsed message the handler binds act arguments from.</summary>");
            lines.Add($"    private readonly IParsedMessage<{parsedType}> _parsed;");
        }

        if (spec.ContextType is { Length: > 0 } contextType)
        {
            lines.Add("");
            lines.Add($"    /// <summary>The message context the handler passes to the act.</summary>");
            lines.Add($"    private readonly IMessageContext<{contextType}> _context;");
        }

        foreach (var receiver in spec.CallList.GroupBy(call => call.ReceiverField).Select(group => group.First()))
        {
            lines.Add("");
            lines.Add($"    /// <summary>The {receiver.ReceiverType} the handler invokes declared calls through.</summary>");
            lines.Add($"    private readonly {receiver.ReceiverType} {SyncNaming.EscapeIdentifier(receiver.ReceiverField)};");
        }

        var parameters = new List<string> { $"{spec.RepositoryType} {SyncNaming.EscapeIdentifier(spec.RepositoryParameter)}" };

        foreach (var guardSpec in spec.GuardList)
        {
            parameters.Add($"{guardSpec.RepositoryType} {SyncNaming.EscapeIdentifier(guardSpec.RepositoryParameter)}");
        }

        if (spec.ClockType is not null && spec.ClockField is not null)
        {
            parameters.Add($"{spec.ClockType} {SyncNaming.EscapeIdentifier(spec.ClockField[1..])}");
        }

        if (spec.ParsedType is { Length: > 0 } parsedParameterType)
        {
            parameters.Add($"IParsedMessage<{parsedParameterType}> parsed");
        }

        if (spec.ContextType is { Length: > 0 } contextParameterType)
        {
            parameters.Add($"IMessageContext<{contextParameterType}> context");
        }

        foreach (var receiver in spec.CallList.GroupBy(call => call.ReceiverField).Select(group => group.First()))
        {
            parameters.Add($"{receiver.ReceiverType} {SyncNaming.EscapeIdentifier(receiver.ReceiverParameter)}");
        }

        lines.Add("");
        var constructorSummary = $"    /// <summary>Initializes a new instance of the <see cref=\"{handlerName}\"/> class.</summary>";
        if (constructorSummary.Length <= 140)
        {
            lines.Add(constructorSummary);
        }
        else
        {
            lines.Add("    /// <summary>Initializes a new instance of the");
            lines.Add($"    /// <see cref=\"{handlerName}\"/> class.</summary>");
        }
        lines.Add($"    /// <param name=\"{spec.RepositoryParameter.TrimStart('@')}\">The {spec.AggregateName} store the handler loads and stages.</param>");

        foreach (var guardSpec in spec.GuardList)
        {
            lines.Add($"    /// <param name=\"{guardSpec.RepositoryParameter.TrimStart('@')}\">The {guardSpec.AggregateName} store the handler loads as a read-only guard.</param>");
        }

        if (spec.ClockType is not null && spec.ClockField is not null)
        {
            lines.Add($"    /// <param name=\"{spec.ClockField[1..].TrimStart('@')}\">The {spec.ClockType} the handler stamps act timestamps from.</param>");
        }

        if (spec.ParsedType is { Length: > 0 })
        {
            lines.Add("    /// <param name=\"parsed\">The parsed message the handler binds act arguments from.</param>");
        }

        if (spec.ContextType is { Length: > 0 })
        {
            lines.Add("    /// <param name=\"context\">The message context the handler passes to the act.</param>");
        }

        foreach (var receiver in spec.CallList.GroupBy(call => call.ReceiverField).Select(group => group.First()))
        {
            lines.Add($"    /// <param name=\"{receiver.ReceiverParameter.TrimStart('@')}\">The {receiver.ReceiverType} the handler invokes declared calls through.</param>");
        }

        lines.AddRange(SyncNaming.WrapArguments(
            $"public {handlerName}(",
            parameters,
            ")",
            "    "));
        lines.Add("    {");
        lines.Add($"        {SyncNaming.EscapeIdentifier(spec.RepositoryField)} = {SyncNaming.EscapeIdentifier(spec.RepositoryParameter)};");

        foreach (var guardSpec in spec.GuardList)
        {
            lines.Add($"        {SyncNaming.EscapeIdentifier(guardSpec.RepositoryField)} = {SyncNaming.EscapeIdentifier(guardSpec.RepositoryParameter)};");
        }

        if (spec.ClockField is not null)
        {
            lines.Add($"        {SyncNaming.EscapeIdentifier(spec.ClockField)} = {SyncNaming.EscapeIdentifier(spec.ClockField[1..])};");
        }

        if (spec.ParsedType is { Length: > 0 })
        {
            lines.Add("        _parsed = parsed;");
        }

        if (spec.ContextType is { Length: > 0 })
        {
            lines.Add("        _context = context;");
        }

        foreach (var receiver in spec.CallList.GroupBy(call => call.ReceiverField).Select(group => group.First()))
        {
            lines.Add($"        {SyncNaming.EscapeIdentifier(receiver.ReceiverField)} = {SyncNaming.EscapeIdentifier(receiver.ReceiverParameter)};");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Handles the message: loads or creates the aggregate, calls the act, and stages the change.</summary>");
        lines.Add("    /// <param name=\"command\">The command to handle.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The command result.</returns>");
        if (spec.CustomHandler)
        {
            var handleDeclaration = $"    public Task<{spec.ResultName}> HandleAsync({spec.MessageName} command, CancellationToken cancellationToken) =>";
            if (handleDeclaration.Length <= 140)
            {
                lines.Add(handleDeclaration);
            }
            else
            {
                lines.Add($"    public Task<{spec.ResultName}> HandleAsync(");
                lines.Add($"        {spec.MessageName} command,");
                lines.Add("        CancellationToken cancellationToken) =>");
            }
            lines.Add("        ExecuteAsync(command, cancellationToken);");
            lines.Add("");
            lines.Add("    /// <summary>");
            lines.Add("    ///     Executes the command; implemented by the hand-written handler companion");
            lines.Add("    ///     because the record sets <c>customHandler: true</c>.");
            lines.Add("    /// </summary>");
            lines.Add("    /// <param name=\"command\">The command to handle.</param>");
            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
            lines.Add("    /// <returns>The command result.</returns>");
            lines.AddRange(SyncNaming.WrapArguments(
                $"private partial Task<{spec.ResultName}> ExecuteAsync(",
                [$"{spec.MessageName} command", "CancellationToken cancellationToken"],
                ");",
                "    "));
            lines.Add("}");
            TrimRenderedUsings(lines, spec.AppNamespace);

            return string.Join('\n', lines) + "\n";
        }

        lines.AddRange(SyncNaming.WrapArguments(
            $"public async Task<{spec.ResultName}> HandleAsync(",
            [$"{spec.MessageName} command", "CancellationToken cancellationToken"],
            ")",
            "    "));
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(command);");

        foreach (var guardSpec in spec.GuardList)
        {
            AppendGuard(lines, spec, guardSpec);
        }

        if (spec.BulkSweep)
        {
            AppendCalls(lines, spec.CallList.Where(call => call.BeforeAct), "        ");
            lines.Add("");
            lines.Add($"        var {SyncNaming.EscapeIdentifier(spec.BulkItemsVariable ?? string.Empty)} = {spec.BulkListCall};");
            lines.Add($"        foreach (var {SyncNaming.EscapeIdentifier(spec.Variable)} in {SyncNaming.EscapeIdentifier(spec.BulkItemsVariable ?? string.Empty)})");
            lines.Add("        {");
            AppendAct(lines, spec, "            ");
            lines.Add("        }");
            AppendCalls(lines, spec.CallList.Where(call => !call.BeforeAct), "        ");
        }
        else
        {
            lines.Add("");
            lines.Add($"        var {SyncNaming.EscapeIdentifier(spec.Variable)} = {spec.AggregateCall};");

            if (spec.LoadNeedsGuard)
            {
                AppendMissingGuard(lines, spec, SyncNaming.EscapeIdentifier(spec.Variable), spec.AggregateName, "        ");
            }

            AppendCalls(lines, spec.CallList.Where(call => call.BeforeAct), "        ");
            AppendAct(lines, spec, "        ");
            AppendCalls(lines, spec.CallList.Where(call => !call.BeforeAct), "        ");
        }
        lines.Add("");
        lines.Add($"        return {spec.ResultExpression};");
        lines.Add("    }");
        lines.Add("}");

        TrimRenderedUsings(lines, spec.AppNamespace);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Appends the read-only guard lines of <c>HandleAsync</c>: load the guard aggregate, guard its null load, then verify it before the act.</summary>
    /// <param name="lines">The file lines built so far.</param>
    /// <param name="spec">The resolved command handler specification.</param>
    /// <param name="guard">The read-only guard aggregate to load and verify.</param>
    private static void AppendGuard(List<string> lines, HandlerSpec spec, ReadOnlyGuardSpec guard)
    {
        lines.Add("");
        lines.Add($"        var {SyncNaming.EscapeIdentifier(guard.Variable)} = {guard.LoadCall};");

        if (guard.LoadNeedsGuard)
        {
            AppendMissingGuard(lines, spec, SyncNaming.EscapeIdentifier(guard.Variable), guard.AggregateName, "        ");
        }

        lines.Add("");
        lines.Add(guard.VerificationIsAsync
            ? $"        await {guard.VerificationCall}.ConfigureAwait(false);"
            : $"        {guard.VerificationCall};");
    }

    /// <summary>Appends the null guard of one loaded aggregate: return the no-op result under <c>onMissing: noop</c>, else throw the not-found exception.</summary>
    /// <param name="lines">The file lines built so far.</param>
    /// <param name="spec">The resolved command handler specification.</param>
    /// <param name="variable">The loaded aggregate local variable.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case for the default not-found message.</param>
    /// <param name="indent">The indentation of the guard lines.</param>
    private static void AppendMissingGuard(List<string> lines, HandlerSpec spec, string variable, string aggregateName, string indent)
    {
        variable = SyncNaming.EscapeIdentifier(variable);
        lines.Add("");
        lines.Add($"{indent}if ({variable} is null)");
        lines.Add($"{indent}{{");

        if (spec.OnMissingNoop)
        {
            lines.Add($"{indent}    return {spec.NoopResultExpression ?? spec.ResultExpression};");
        }
        else
        {
            lines.Add($"{indent}    {ThrowLineOf(spec, aggregateName)}");
        }

        lines.Add($"{indent}}}");
    }

    /// <summary>The throw statement for one missing aggregate: the configured not-found exception, else the default <c>InvalidOperationException</c> with its message.</summary>
    /// <param name="spec">The resolved command handler specification.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case for the default not-found message.</param>
    /// <returns>The throw statement text without leading indentation.</returns>
    private static string ThrowLineOf(HandlerSpec spec, string aggregateName) =>
        spec.NotFoundException is { Length: > 0 } notFound
            ? spec.NotFoundExceptionRequiresMessage
                ? $"throw new {notFound}(\"The {SyncNaming.EscapeLiteral(aggregateName)} was not found.\");"
                : $"throw new {notFound}();"
            : $"throw new InvalidOperationException(\"The {SyncNaming.EscapeLiteral(aggregateName)} was not found.\");";

    /// <summary>Appends the act and staging lines of <c>HandleAsync</c> for one handler specification at the given indentation.</summary>
    /// <param name="lines">The file lines built so far.</param>
    /// <param name="spec">The resolved command handler specification.</param>
    /// <param name="indent">The indentation of the act lines: eight spaces, or twelve inside a bulk sweep loop.</param>
    private static void AppendAct(List<string> lines, HandlerSpec spec, string indent)
    {
        var variable = SyncNaming.EscapeIdentifier(spec.Variable);
        var stage = spec.Removal
            ? $"{SyncNaming.EscapeIdentifier(spec.RepositoryField)}.Remove({variable});"
            : $"{SyncNaming.EscapeIdentifier(spec.RepositoryField)}.Store({variable});";
        var condition = spec.StoreWhenCondition;
        lines.Add("");

        if (spec.Creation)
        {
            AppendStage(lines, stage, condition, indent);

            return;
        }

        var call = $"{variable}.{spec.ActName}({string.Join(", ", spec.ActArguments)})";

        if (spec.Conditional)
        {
            var outcomeCondition = condition is not null
                && (string.Equals(condition, "outcome", StringComparison.Ordinal)
                    || condition.StartsWith("outcome.", StringComparison.Ordinal))
                ? condition
                : null;

            if (spec.ConditionalUsesOutcome || outcomeCondition is not null)
            {
                lines.Add(spec.ActAwaited
                    ? $"{indent}var outcome = await {call}.ConfigureAwait(false);"
                    : $"{indent}var outcome = {call};");
                lines.Add($"{indent}if ({outcomeCondition ?? "outcome"})");
            }
            else
            {
                lines.Add(condition is null
                    ? $"{indent}if ({call})"
                    : $"{indent}if ({call} && {condition})");
            }

            lines.Add($"{indent}{{");
            lines.Add($"{indent}    {stage}");
            lines.Add($"{indent}}}");

            return;
        }

        if (spec.ActReturnsValue)
        {
            lines.Add(spec.ActAwaited
                ? $"{indent}var outcome = await {call}.ConfigureAwait(false);"
                : $"{indent}var outcome = {call};");

            AppendStage(lines, stage, condition, indent);

            return;
        }

        lines.Add($"{indent}{call};");
        AppendStage(lines, stage, condition, indent);
    }

    /// <summary>Appends the staging line of <c>HandleAsync</c>, wrapped in the declared <c>storeWhen</c> condition when one resolves.</summary>
    /// <param name="lines">The file lines built so far.</param>
    /// <param name="stage">The staging statement text without leading indentation.</param>
    /// <param name="condition">The resolved staging condition expression, or null to stage unconditionally.</param>
    /// <param name="indent">The indentation of the staging lines.</param>
    private static void AppendStage(List<string> lines, string stage, string? condition, string indent)
    {
        if (condition is null)
        {
            lines.Add($"{indent}{stage}");

            return;
        }

        lines.Add($"{indent}if ({condition})");
        lines.Add($"{indent}{{");
        lines.Add($"{indent}    {stage}");
        lines.Add($"{indent}}}");
    }

    /// <summary>Appends the declared call lines of <c>HandleAsync</c> at the given indentation: each call awaited, capturing its result when the record names one.</summary>
    /// <param name="lines">The file lines built so far.</param>
    /// <param name="calls">The declared calls to append, in declaration order.</param>
    /// <param name="indent">The indentation of the call lines.</param>
    private static void AppendCalls(List<string> lines, IEnumerable<CallSpec> calls, string indent)
    {
        foreach (var call in calls)
        {
            lines.Add("");
            var invocation = $"{SyncNaming.EscapeIdentifier(call.ReceiverField)}.{call.MethodName}({string.Join(", ", call.Arguments)})";

            lines.Add(call.ResultVariable is { Length: > 0 } resultVariable
                ? $"{indent}var {SyncNaming.EscapeIdentifier(SyncNaming.Camel(resultVariable))} = await {invocation}.ConfigureAwait(false);"
                : $"{indent}await {invocation}.ConfigureAwait(false);");
        }
    }

    /// <summary>The refusal for one act argument the closed mapping cannot carry, or null when every argument maps.</summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="actInputs">The inputs the act call passes, in record order.</param>
    /// <param name="inputNodes">The raw input nodes by field name.</param>
    /// <param name="actName">The aggregate act the handler calls.</param>
    /// <returns>The actionable sync error, or null when the act arguments map.</returns>
    private static string? ActRefusalOf(
        Record record,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> actInputs,
        Dictionary<string, JsonElement> inputNodes,
        string actName)
    {
        foreach (var input in actInputs)
        {
            inputNodes.TryGetValue(input.Name, out var node);
            var type = node.ValueKind == JsonValueKind.Object ? SyncPlan.EntryText(node, RecordFields.Type) : input.Type;

            if (type == "file")
            {
                return $"Use case '{record.Id}' input '{input.Name}' is a file passed to {actName}; command-handlers maps only scalar act arguments.";
            }

            if (type == "object" || input.RowFields is not null)
            {
                return $"Use case '{record.Id}' input '{input.Name}' is a {(type == "object" ? "object" : "row list")} passed to {actName}; command-handlers maps only scalar act arguments.";
            }
        }

        return null;
    }

    /// <summary>The clock injection one command needs: none when neither the act inputs nor the Domain act signature declare a timestamp argument, else the configured abstraction.</summary>
    /// <param name="model">The built project model used to resolve Platform type namespaces.</param>
    /// <param name="target">The validated <c>command-handlers</c> sync target.</param>
    /// <param name="moduleNamespace">The resolved module namespace of the command.</param>
    /// <param name="actInputs">The inputs the act call passes, in record order.</param>
    /// <param name="domainHasClockParameter">Whether the Domain act or factory declares a clock parameter beyond <paramref name="actInputs" />.</param>
    /// <returns>The clock type, field, timestamp expression, and extra using; all null when no clock binds.</returns>
    private static (string? TypeName, string? FieldName, string? Expression, string? Using) ClockOf(
        ProjectModel model,
        SyncTarget target,
        string moduleNamespace,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> actInputs,
        bool domainHasClockParameter)
    {
        if (!domainHasClockParameter && !actInputs.Any(input => ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(input.Name))))
        {
            return (null, null, null, null);
        }

        var (typeName, fieldName, expression) = SyncPlan.ClockAbstractionOf();
        string? usingName = null;

        return (typeName, fieldName, expression, usingName);
    }

    /// <summary>Whether one PascalCase parameter or output name represents an ambient clock timestamp rather than a caller input.</summary>
    /// <param name="pascalName">The PascalCase parameter or output name.</param>
    /// <param name="hasMatchingInput">Whether the command declares an input with a matching name.</param>
    /// <returns>True when the name binds to the configured clock expression.</returns>
    private static bool IsClockName(string pascalName, bool hasMatchingInput) =>
        ClockArgumentNames.Contains(pascalName)
        || (!hasMatchingInput
            && (string.Equals(pascalName, "At", StringComparison.Ordinal)
                || (pascalName.Length > 2 && pascalName.EndsWith("At", StringComparison.Ordinal))));

    /// <summary>Builds the ordered argument expressions for the aggregate act or creation factory: the clock expression for named timestamp parameters, the parsed message value for parsed properties, the message context value for context parameters, value conversions through a single-string <c>FromCode</c>, <c>Parse</c>, <c>Create</c> or <c>From</c> factory for value-object and closed-set parameters, a generated identity for an un-supplied creation identity, and command properties otherwise. A string input whose Domain parameter type declares no single-string factory, and a parameter with no matching input, are reported as unmappable instead of emitting a placeholder.</summary>
    /// <param name="actInputs">The command inputs forwarded to the act.</param>
    /// <param name="domainClockParameterIndex">The parameter index of a Domain-declared clock argument, or -1.</param>
    /// <param name="clockExpression">The bound clock timestamp expression, or null when no clock is bound.</param>
    /// <param name="parameterTypes">The Domain act parameter type names in declaration order, or empty when no act signature was read.</param>
    /// <param name="parameterNames">The Domain act parameter names in declaration order.</param>
    /// <param name="fromCodeTypes">The simple type names declaring a static <c>FromCode(string)</c> factory in the Domain folders.</param>
    /// <param name="valueFactories">The value types declaring a static <c>Create</c> or <c>From</c> factory, by simple type name with the factory method and its parameter type.</param>
    /// <param name="stringFactories">The value types declaring a single-string static <c>FromCode</c>, <c>Parse</c>, <c>Create</c> or <c>From</c> factory, by simple type name with the preferred factory method and its declaring namespace when read.</param>
    /// <param name="parsedPrefix">The parsed value prefix, such as <c>_parsed.Value</c>, or null when no parser exists.</param>
    /// <param name="parsedProperties">The PascalCase property names of the parsed type, or null to bind every input from the parsed value.</param>
    /// <param name="parsedTypeName">The parsed message type simple name, or null when no parser exists.</param>
    /// <param name="context">The resolved message context specification, or null when no context loader exists.</param>
    /// <param name="domainContextParameterIndex">The parameter index of a Domain-declared context argument, or -1.</param>
    /// <param name="companion">The resolved mappings companion specification for complex parameter construction, or null.</param>
    /// <param name="declaredCommandProps">The PascalCase properties declared on the C# command message type mapped to their normalized C# types.</param>
    /// <param name="messageName">The command message type name.</param>
    /// <param name="aggregatePascal">The aggregate root type name whose identity a creation may generate.</param>
    /// <param name="idGeneration">The generated identity expression for an un-supplied creation identity, or null.</param>
    /// <param name="idNamespace">The namespace declaring the generated identity type, or null.</param>
    /// <param name="creation">Whether the call is a static creation factory.</param>
    /// <param name="actArguments">The declared <c>actArguments</c> closed transforms by PascalCase parameter name; empty when the record declares none.</param>
    /// <param name="aggregateVariable">The aggregate local variable name a transform may reference.</param>
    /// <param name="convertedValueTypes">The Domain value types whose factory conversions the arguments spell, each with its declaring namespace when read.</param>
    /// <param name="unmappableArgument">The first act argument that cannot be mapped from the command inputs, or null when every argument maps.</param>
    /// <param name="usedClock">Receives whether at least one argument bound to the clock expression.</param>
    /// <param name="usedMappings">Receives whether at least one argument called the mappings companion.</param>
    /// <returns>The ordered C# argument expressions.</returns>
    private static List<string> BuildActArguments(
        List<ScaffoldPlan.ScaffoldInput> actInputs,
        int domainClockParameterIndex,
        string? clockExpression,
        IReadOnlyList<string> parameterTypes,
        IReadOnlyList<string> parameterNames,
        HashSet<string> fromCodeTypes,
        Dictionary<string, (string Method, string ParameterType, string? NamespaceName)> valueFactories,
        Dictionary<string, (string Method, string? NamespaceName, bool NullableReturn)> stringFactories,
        string? parsedPrefix,
        IReadOnlyList<string>? parsedProperties,
        string? parsedTypeName,
        ContextSpec? context,
        int domainContextParameterIndex,
        MappingsCompanionSpec? companion,
        Dictionary<string, string> declaredCommandProps,
        string messageName,
        string aggregatePascal,
        string? idGeneration,
        string? idNamespace,
        bool creation,
        Dictionary<string, string> actArguments,
        string aggregateVariable,
        out IReadOnlyList<(string TypeName, string? NamespaceName)> convertedValueTypes,
        out string? unmappableArgument,
        out bool usedClock,
        out bool usedMappings)
    {
        var converted = new List<(string TypeName, string? NamespaceName)>();
        var unmappable = new List<string>();
        var clockUsed = false;
        var mappingsUsed = false;
        var contextTypeName = context?.TypeName;

        string BaseOf(ScaffoldPlan.ScaffoldInput input)
        {
            var property = ScaffoldNaming.PropertyName(input.Name);
            return parsedPrefix is not null
                && (parsedProperties is null || parsedProperties.Contains(property, StringComparer.Ordinal))
                    ? $"{parsedPrefix}.{property}"
                    : "command." + property;
        }

        bool IsTypeCompatible(ScaffoldPlan.ScaffoldInput input, string parameterType)
        {
            var simple = NormalizeType(parameterType);
            if (simple is "string" or "object")
            {
                return NormalizeType(InputTypeOf(input)) == "string" || simple == "object";
            }

            var inputType = NormalizeType(InputTypeOf(input));
            if (string.Equals(inputType, simple, StringComparison.Ordinal))
            {
                return true;
            }

            if (string.Equals(inputType, "string", StringComparison.Ordinal))
            {
                return stringFactories.ContainsKey(simple)
                    || (input.Required && fromCodeTypes.Contains(simple))
                    || parsedPrefix is not null;
            }

            return valueFactories.TryGetValue(simple, out var vf)
                && string.Equals(vf.ParameterType, inputType, StringComparison.Ordinal);
        }

        string Converted(ScaffoldPlan.ScaffoldInput input, string? parameterType)
        {
            var baseExpression = BaseOf(input);
            if (parameterType is null)
            {
                return baseExpression;
            }

            var simple = NormalizeType(parameterType);
            if (string.Equals(simple, "string", StringComparison.Ordinal)
                || string.Equals(simple, "object", StringComparison.Ordinal))
            {
                return baseExpression;
            }

            var inputType = NormalizeType(InputTypeOf(input));

            if (string.Equals(inputType, "string", StringComparison.Ordinal))
            {
                if (stringFactories.TryGetValue(simple, out var stringFactory))
                {
                    converted.Add((simple, stringFactory.NamespaceName));
                    var operand = input.Required ? baseExpression : baseExpression + "!";
                    var call = $"{simple}.{stringFactory.Method}({operand})";

                    return stringFactory.NullableReturn && !parameterType.Trim().EndsWith('?')
                        ? $"{call} ?? throw new InvalidOperationException($\"The {SyncNaming.EscapeLiteral(input.Name)} '{{{operand}}}' is unknown.\")"
                        : call;
                }

                if (input.Required && fromCodeTypes.Contains(simple))
                {
                    converted.Add((simple, null));

                    return $"{simple}.FromCode({baseExpression})";
                }

                if (parsedPrefix is null)
                {
                    unmappable.Add($"'{input.Name}' is a string input for parameter type '{simple}' which declares no single-string factory");
                }

                return baseExpression;
            }

            if (valueFactories.TryGetValue(simple, out var factory)
                && string.Equals(factory.ParameterType, inputType, StringComparison.Ordinal))
            {
                converted.Add((simple, factory.NamespaceName));

                return $"{simple}.{factory.Method}({baseExpression})";
            }

            return baseExpression;
        }

        string? ResolveActTransform(string from, string? parameterType, out bool transformUsesClock, out ScaffoldPlan.ScaffoldInput? sourceInput)
        {
            transformUsesClock = false;
            sourceInput = null;
            var text = from.Trim();
            var segments = text.Split('.');

            if (segments.Length == 2
                && (string.Equals(segments[0], "input", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(segments[0], "command", StringComparison.OrdinalIgnoreCase))
                && IsTransformSegment(segments[1]))
            {
                var property = ScaffoldNaming.PropertyName(segments[1]);
                var input = actInputs.FirstOrDefault(candidate =>
                    string.Equals(ScaffoldNaming.PropertyName(candidate.Name), property, StringComparison.Ordinal));

                if (input is not null)
                {
                    sourceInput = input;
                    return Converted(input, parameterType);
                }
            }

            return ResolveTransform(
                text,
                aggregateVariable,
                clockExpression,
                idGeneration,
                actInputs.Select(input => ScaffoldNaming.PropertyName(input.Name)).ToList(),
                context,
                outcomeAvailable: false,
                out transformUsesClock);
        }

        string? TryBindCompanionBuilder(string simpleType)
        {
            if (companion is null || companion.Builders.Count == 0)
            {
                return null;
            }

            foreach (var builder in companion.Builders)
            {
                if (!string.Equals(builder.ReturnType, simpleType, StringComparison.Ordinal))
                {
                    continue;
                }

                var builderArgs = new List<string>();
                var bindsAll = true;
                var builderUsesClock = false;

                foreach (var param in builder.Parameters)
                {
                    if (string.Equals(param.TypeName, messageName, StringComparison.Ordinal)
                        || string.Equals(param.Name, "command", StringComparison.OrdinalIgnoreCase))
                    {
                        builderArgs.Add("command");
                    }
                    else if (contextTypeName is not null
                        && (string.Equals(param.TypeName, contextTypeName, StringComparison.Ordinal)
                            || string.Equals(param.Name, "context", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(param.Name, "loaded", StringComparison.OrdinalIgnoreCase)))
                    {
                        builderArgs.Add("_context.Value");
                    }
                    else if (parsedPrefix is not null
                        && parsedTypeName is { Length: > 0 }
                        && (string.Equals(param.TypeName, parsedTypeName, StringComparison.Ordinal)
                            || string.Equals(param.Name, "parsed", StringComparison.OrdinalIgnoreCase)))
                    {
                        builderArgs.Add(parsedPrefix);
                    }
                    else if (clockExpression is not null && param.TypeName is "DateTimeOffset" or "DateTime")
                    {
                        builderArgs.Add(clockExpression);
                        builderUsesClock = true;
                    }
                    else
                    {
                        bindsAll = false;
                        break;
                    }
                }

                if (bindsAll)
                {
                    if (builderUsesClock)
                    {
                        clockUsed = true;
                    }

                    mappingsUsed = true;
                    return $"{companion.TypeName}.{builder.MethodName}({string.Join(", ", builderArgs)})";
                }
            }

            return null;
        }

        if (parameterTypes.Count == 0 || parameterNames.Count != parameterTypes.Count)
        {
            var hasInputClock = actInputs.Any(input => ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(input.Name)));
            var fallback = new List<string>();
            var inputOrdinal = 0;

            foreach (var input in actInputs)
            {
                var property = ScaffoldNaming.PropertyName(input.Name);

                if (actArguments.TryGetValue(property, out var declaredFrom))
                {
                    var declaredExpression = ResolveActTransform(declaredFrom, null, out var declaredUsesClock, out _);

                    if (declaredUsesClock)
                    {
                        clockUsed = true;
                    }

                    if (declaredExpression is null)
                    {
                        unmappable.Add($"for parameter '{property}' declared actArguments transform '{declaredFrom}' cannot be resolved");
                        fallback.Add("default!");
                    }
                    else
                    {
                        fallback.Add(declaredExpression);
                    }
                }
                else if (ClockArgumentNames.Contains(property) && clockExpression is not null)
                {
                    fallback.Add(clockExpression);
                    clockUsed = true;
                }
                else
                {
                    var parameterIndex = inputOrdinal + (!hasInputClock && domainClockParameterIndex >= 0 && domainClockParameterIndex <= inputOrdinal ? 1 : 0);
                    var parameterType = parameterIndex >= 0 && parameterIndex < parameterTypes.Count ? parameterTypes[parameterIndex] : null;
                    fallback.Add(Converted(input, parameterType));
                }

                inputOrdinal++;
            }

            if (!hasInputClock && domainClockParameterIndex >= 0 && clockExpression is not null)
            {
                fallback.Insert(Math.Min(domainClockParameterIndex, fallback.Count), clockExpression);
                clockUsed = true;
            }

            if (contextTypeName is not null && domainContextParameterIndex >= 0)
            {
                fallback.Insert(Math.Min(domainContextParameterIndex, fallback.Count), "_context.Value");
            }

            convertedValueTypes = converted;
            unmappableArgument = unmappable.Count > 0 ? unmappable[0] : null;
            usedClock = clockUsed;
            usedMappings = mappingsUsed;

            return fallback;
        }

        var arguments = new List<string>();
        var consumed = new HashSet<ScaffoldPlan.ScaffoldInput>(ReferenceEqualityComparer.Instance);
        var nextInput = 0;

        ScaffoldPlan.ScaffoldInput? NextInput()
        {
            while (nextInput < actInputs.Count && consumed.Contains(actInputs[nextInput]))
            {
                nextInput++;
            }

            return nextInput < actInputs.Count ? actInputs[nextInput] : null;
        }

        for (var index = 0; index < parameterTypes.Count; index++)
        {
            var parameterType = parameterTypes[index];
            var simpleType = NormalizeType(parameterType);
            var parameterName = Naming.Pascal(parameterNames[index]);

            if (index == domainClockParameterIndex && clockExpression is not null)
            {
                arguments.Add(clockExpression);
                clockUsed = true;
                var clockInput = actInputs.FirstOrDefault(input =>
                    string.Equals(ScaffoldNaming.PropertyName(input.Name), parameterName, StringComparison.Ordinal));
                if (clockInput is not null)
                {
                    consumed.Add(clockInput);
                }

                continue;
            }

            if (contextTypeName is not null
                && (index == domainContextParameterIndex || string.Equals(simpleType, contextTypeName, StringComparison.Ordinal)))
            {
                arguments.Add("_context.Value");
                var contextInput = actInputs.FirstOrDefault(input =>
                    string.Equals(ScaffoldNaming.PropertyName(input.Name), parameterName, StringComparison.Ordinal));
                if (contextInput is not null)
                {
                    consumed.Add(contextInput);
                }

                continue;
            }

            if (actArguments.TryGetValue(parameterName, out var declaredArgumentFrom))
            {
                var declaredExpression = ResolveActTransform(declaredArgumentFrom, parameterType, out var declaredUsesClock, out var declaredSourceInput);

                if (declaredUsesClock)
                {
                    clockUsed = true;
                }

                if (declaredExpression is null)
                {
                    unmappable.Add($"for parameter '{parameterName}' declared actArguments transform '{declaredArgumentFrom}' cannot be resolved");
                    arguments.Add("default!");
                }
                else
                {
                    arguments.Add(declaredExpression);
                }

                if (declaredSourceInput is not null)
                {
                    consumed.Add(declaredSourceInput);
                }

                continue;
            }

            if (TryBindCompanionBuilder(simpleType) is { } builtByCompanion)
            {
                arguments.Add(builtByCompanion);
                foreach (var item in actInputs)
                {
                    if (!parameterNames.Skip(index + 1).Any(later =>
                        string.Equals(Naming.Pascal(later), ScaffoldNaming.PropertyName(item.Name), StringComparison.Ordinal)))
                    {
                        consumed.Add(item);
                    }
                }

                continue;
            }

            var byName = actInputs.FirstOrDefault(input =>
                !consumed.Contains(input)
                && string.Equals(ScaffoldNaming.PropertyName(input.Name), parameterName, StringComparison.Ordinal));

            if (byName is not null)
            {
                if (ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(byName.Name)) && clockExpression is not null)
                {
                    arguments.Add(clockExpression);
                    clockUsed = true;
                }
                else
                {
                    arguments.Add(Converted(byName, parameterType));
                }

                consumed.Add(byName);
                continue;
            }

            if (context is not null)
            {
                var contextByName = context.Properties.FirstOrDefault(prop =>
                    string.Equals(prop.Name, parameterName, StringComparison.Ordinal)
                    && string.Equals(prop.BaseType, simpleType, StringComparison.Ordinal)
                    && (!prop.Nullable || parameterType.Trim().EndsWith('?')));
                if (contextByName.Name is { Length: > 0 })
                {
                    arguments.Add($"_context.Value.{contextByName.Name}");
                    continue;
                }
            }

            var byIdSuffix = actInputs.FirstOrDefault(input =>
                !consumed.Contains(input)
                && IsTypeCompatible(input, parameterType)
                && (string.Equals(ScaffoldNaming.PropertyName(input.Name) + "Id", parameterName, StringComparison.Ordinal)
                    || string.Equals(ScaffoldNaming.PropertyName(input.Name), parameterName + "Id", StringComparison.Ordinal)));

            if (byIdSuffix is not null)
            {
                arguments.Add(Converted(byIdSuffix, parameterType));
                consumed.Add(byIdSuffix);
                continue;
            }

            if (creation
                && string.Equals(simpleType, aggregatePascal + "Id", StringComparison.Ordinal)
                && idGeneration is not null)
            {
                if (idNamespace is { Length: > 0 })
                {
                    converted.Add((aggregatePascal + "Id", idNamespace));
                }

                arguments.Add(idGeneration);
                continue;
            }

            if (clockExpression is not null
                && simpleType is "DateTimeOffset" or "DateTime"
                && IsClockName(parameterName, hasMatchingInput: false))
            {
                arguments.Add(clockExpression);
                clockUsed = true;
                continue;
            }

            var compatibleUnconsumed = actInputs
                .Where(input => !consumed.Contains(input) && IsTypeCompatible(input, parameterType))
                .ToList();

            if (compatibleUnconsumed.Count == 1)
            {
                arguments.Add(Converted(compatibleUnconsumed[0], parameterType));
                consumed.Add(compatibleUnconsumed[0]);
                continue;
            }

            if (context is not null && !IsScalarType(simpleType) && !string.Equals(simpleType, aggregatePascal, StringComparison.Ordinal))
            {
                var contextByUniqueType = context.Properties
                    .Where(prop => string.Equals(prop.BaseType, simpleType, StringComparison.Ordinal)
                        && (!prop.Nullable || parameterType.Trim().EndsWith('?')))
                    .ToList();
                if (contextByUniqueType.Count == 1)
                {
                    arguments.Add($"_context.Value.{contextByUniqueType[0].Name}");
                    continue;
                }
            }

            var positional = NextInput();
            if (positional is not null
                && (IsTypeCompatible(positional, parameterType)
                    || (NormalizeType(InputTypeOf(positional)) == "string"
                        && !simpleType.EndsWith("Id", StringComparison.Ordinal)
                        && !simpleType.EndsWith("Spec", StringComparison.Ordinal)
                        && !simpleType.EndsWith("Creation", StringComparison.Ordinal)
                        && !simpleType.EndsWith("Request", StringComparison.Ordinal)
                        && !simpleType.EndsWith("Details", StringComparison.Ordinal))))
            {
                if (ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(positional.Name)) && clockExpression is not null)
                {
                    arguments.Add(clockExpression);
                    clockUsed = true;
                }
                else
                {
                    arguments.Add(Converted(positional, parameterType));
                }

                consumed.Add(positional);
                continue;
            }

            if (creation
                && string.Equals(simpleType, aggregatePascal + "Id", StringComparison.Ordinal)
                && idGeneration is not null)
            {
                if (idNamespace is { Length: > 0 })
                {
                    converted.Add((aggregatePascal + "Id", idNamespace));
                }

                arguments.Add(idGeneration);
            }
            else if (TryBindDeclaredCommandProperty(declaredCommandProps, parameterName, simpleType) is { } directCommandProp)
            {
                arguments.Add($"command.{directCommandProp}");
            }
            else
            {
                unmappable.Add($"for parameter '{parameterName}' of type '{simpleType}' has no matching command input");
                arguments.Add("default!");
            }
        }

        if (parameterTypes.Count == 0)
        {
            foreach (var input in actInputs)
            {
                if (!consumed.Contains(input))
                {
                    if (ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(input.Name)) && clockExpression is not null)
                    {
                        arguments.Add(clockExpression);
                        clockUsed = true;
                    }
                    else
                    {
                        arguments.Add(Converted(input, null));
                    }
                }
            }
        }

        convertedValueTypes = converted;
        unmappableArgument = unmappable.Count > 0 ? unmappable[0] : null;
        usedClock = clockUsed;
        usedMappings = mappingsUsed;

        return arguments;
    }

    /// <summary>The <c>role</c> one input entry declares (<c>target</c>, <c>actor</c> or <c>scope</c>), or null when it declares none.</summary>
    /// <param name="input">The command input to read.</param>
    /// <param name="inputNodes">The raw input nodes by field name.</param>
    /// <returns>The declared role text, or null.</returns>
    private static string? RoleOf(ScaffoldPlan.ScaffoldInput input, Dictionary<string, JsonElement> inputNodes)
    {
        if (!inputNodes.TryGetValue(input.Name, out var node) || node.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var role = SyncPlan.EntryText(node, RecordFields.Role);

        return role.Length > 0 ? role : null;
    }

    /// <summary>The read entries of one use case record in declaration order: each entry identifier with its structured purpose, or null purpose for a plain string entry.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The read entries as written.</returns>
    private static List<(string Id, string? Purpose)> ReadEntriesOf(Record record)
    {
        var entries = new List<(string Id, string? Purpose)>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Reads, out var reads))
        {
            return entries;
        }

        if (reads.ValueKind == JsonValueKind.String && reads.GetString() is { Length: > 0 } single)
        {
            entries.Add((single, null));
            return entries;
        }

        if (reads.ValueKind != JsonValueKind.Array)
        {
            return entries;
        }

        foreach (var entry in reads.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } id)
            {
                entries.Add((id, null));
            }
            else if (entry.ValueKind == JsonValueKind.Object
                && SyncPlan.EntryText(entry, RecordFields.Source) is { Length: > 0 } source)
            {
                var purpose = SyncPlan.EntryText(entry, RecordFields.Purpose);

                entries.Add((source, purpose.Length > 0 ? purpose : null));
            }
        }

        return entries;
    }

    /// <summary>The declared creation of one command record: null when <c>creates</c> is absent, else whether the command creates, the aggregate identifier it names, and the factory method it names.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The declared creation flag, aggregate identifier, and factory method name.</returns>
    private static (bool? Declared, string? AggregateId, string? Factory) CreatesOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Creates, out var creates))
        {
            return (null, null, null);
        }

        if (creates.ValueKind == JsonValueKind.String && creates.GetString() is { Length: > 0 } aggregateId)
        {
            return (true, aggregateId, null);
        }

        if (creates.ValueKind == JsonValueKind.True)
        {
            return (true, null, null);
        }

        if (creates.ValueKind == JsonValueKind.False)
        {
            return (false, null, null);
        }

        if (creates.ValueKind == JsonValueKind.Object)
        {
            var aggregate = SyncPlan.EntryText(creates, RecordFields.Aggregate);
            var factory = SyncPlan.EntryText(creates, "factory");

            return (true, aggregate.Length > 0 ? aggregate : null, factory.Length > 0 ? factory : null);
        }

        return (null, null, null);
    }

    /// <summary>The declared <c>actArguments</c> closed transforms of one command record, by PascalCase parameter name.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The declared transforms in declaration order.</returns>
    private static Dictionary<string, string> ActArgumentsOf(Record record)
    {
        var transforms = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in record.Objects(RecordFields.ActArguments))
        {
            var name = SyncPlan.EntryText(entry, RecordFields.Name);
            var from = SyncPlan.EntryText(entry, RecordFields.From);

            if (name.Length > 0 && from.Length > 0)
            {
                transforms[ScaffoldNaming.PropertyName(name)] = from.Trim();
            }
        }

        return transforms;
    }

    /// <summary>Whether any declared closed transform of one command record sources the ambient clock through <c>from: now</c>.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when an act argument, output, or call argument transform is <c>now</c>.</returns>
    private static bool TransformsNeedClockOf(Record record)
    {
        if (record.Objects(RecordFields.ActArguments).Any(entry =>
            string.Equals(SyncPlan.EntryText(entry, RecordFields.From).Trim(), "now", StringComparison.Ordinal)))
        {
            return true;
        }

        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            && ContainsNowFrom(outputs))
        {
            return true;
        }

        return record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Calls, out var calls)
            && ContainsNowValue(calls);
    }

    /// <summary>Whether one JSON element carries a <c>from</c> member whose value is the <c>now</c> transform.</summary>
    /// <param name="element">The JSON element to walk.</param>
    /// <returns>True when a <c>now</c> transform stands anywhere inside.</returns>
    private static bool ContainsNowFrom(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty(RecordFields.From, out var from)
                && from.ValueKind == JsonValueKind.String
                && string.Equals(from.GetString()?.Trim(), "now", StringComparison.Ordinal))
            {
                return true;
            }

            return element.EnumerateObject().Any(property => ContainsNowFrom(property.Value));
        }

        return element.ValueKind == JsonValueKind.Array && element.EnumerateArray().Any(ContainsNowFrom);
    }

    /// <summary>Whether one JSON element carries the bare <c>now</c> transform as any string value inside it.</summary>
    /// <param name="element">The JSON element to walk.</param>
    /// <returns>True when a <c>now</c> string stands anywhere inside.</returns>
    private static bool ContainsNowValue(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            return string.Equals(element.GetString()?.Trim(), "now", StringComparison.Ordinal);
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            return element.EnumerateObject().Any(property => ContainsNowValue(property.Value));
        }

        return element.ValueKind == JsonValueKind.Array && element.EnumerateArray().Any(ContainsNowValue);
    }

    /// <summary>Whether one transform path segment is a closed identifier segment: a letter or underscore followed by letters, digits, hyphens, or underscores.</summary>
    /// <param name="segment">The path segment to test.</param>
    /// <returns>True when the segment can Pascal-case into one property name segment.</returns>
    private static bool IsTransformSegment(string segment) =>
        segment.Length > 0
        && (char.IsLetter(segment[0]) || segment[0] == '_')
        && segment.All(character => char.IsLetterOrDigit(character) || character is '-' or '_');

    /// <summary>Whether one name is a single valid C# identifier.</summary>
    /// <param name="name">The name to test.</param>
    /// <returns>True when the name is one identifier.</returns>
    private static bool IsValidIdentifier(string name) =>
        name.Length > 0
        && (char.IsLetter(name[0]) || name[0] == '_')
        && name.All(character => char.IsLetterOrDigit(character) || character == '_');

    /// <summary>The C# literal expression one <c>literal:</c> transform value denotes: booleans, null, and numbers as written, quoted text as a string literal, and any other text as an escaped string literal.</summary>
    /// <param name="value">The literal text after the <c>literal:</c> prefix.</param>
    /// <returns>The literal expression, or null for empty text.</returns>
    private static string? LiteralOf(string value)
    {
        if (value.Length == 0)
        {
            return null;
        }

        if (value is "true" or "false" or "null")
        {
            return value;
        }

        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            return value;
        }

        var digits = value.StartsWith('-') ? value[1..] : value;

        if (digits.Length > 0
            && digits.Any(char.IsDigit)
            && digits.All(character => char.IsDigit(character) || character is '.' or '_'))
        {
            return value;
        }

        return "\"" + SyncNaming.EscapeLiteral(value) + "\"";
    }

    /// <summary>
    ///     Resolves one closed transform expression deterministically: <c>now</c> to the clock
    ///     expression, <c>input.</c> and <c>command.</c> paths to command properties,
    ///     <c>context.</c> paths to message context properties, <c>aggregate.</c> paths to the
    ///     aggregate variable, <c>outcome.</c> paths to the captured act outcome, <c>actor.</c>
    ///     and <c>tenant.</c> paths to the matching command or context property, <c>newId</c> to
    ///     the generated identity, <c>enum:</c> and <c>literal:</c> values verbatim, a bare name
    ///     to the matching command property, and <c>cancellationToken</c> to the handler token.
    ///     Any other shape resolves to null so the caller refuses instead of emitting raw text.
    /// </summary>
    /// <param name="from">The transform expression as written.</param>
    /// <param name="variable">The aggregate local variable name.</param>
    /// <param name="clockExpression">The bound clock timestamp expression, or null when no clock binds.</param>
    /// <param name="idGeneration">The generated identity expression, or null.</param>
    /// <param name="inputProperties">The PascalCase command property names a path may bind, or null to bind any name.</param>
    /// <param name="context">The resolved message context specification, or null when no context loader exists.</param>
    /// <param name="outcomeAvailable">Whether the act outcome variable exists at the point the expression renders.</param>
    /// <param name="usesClock">Receives whether the expression binds the clock.</param>
    /// <returns>The resolved C# expression, or null when the transform is outside the closed set.</returns>
    private static string? ResolveTransform(
        string from,
        string variable,
        string? clockExpression,
        string? idGeneration,
        IReadOnlyList<string>? inputProperties,
        ContextSpec? context,
        bool outcomeAvailable,
        out bool usesClock)
    {
        usesClock = false;
        var text = from.Trim();

        if (text.Length == 0)
        {
            return null;
        }

        if (string.Equals(text, "now", StringComparison.Ordinal))
        {
            if (clockExpression is null)
            {
                return null;
            }

            usesClock = true;
            return clockExpression;
        }

        if (string.Equals(text, "cancellationToken", StringComparison.Ordinal))
        {
            return "cancellationToken";
        }

        if (text.StartsWith("literal:", StringComparison.Ordinal))
        {
            return LiteralOf(text["literal:".Length..].Trim());
        }

        if (text.StartsWith("enum:", StringComparison.Ordinal))
        {
            var parts = text["enum:".Length..].Trim().Split('.');

            return parts.Length >= 2 && parts.All(IsTransformSegment)
                ? string.Join(".", parts.Select(ScaffoldNaming.PropertyName))
                : null;
        }

        if (string.Equals(text, "newId", StringComparison.Ordinal))
        {
            return idGeneration;
        }

        var segments = text.Split('.');

        if (segments.Any(segment => !IsTransformSegment(segment)))
        {
            return null;
        }

        string PathOf(int skip) => string.Join(".", segments.Skip(skip).Select(ScaffoldNaming.PropertyName));

        if (string.Equals(segments[0], "input", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "command", StringComparison.OrdinalIgnoreCase))
        {
            if (segments.Length < 2)
            {
                return null;
            }

            var first = ScaffoldNaming.PropertyName(segments[1]);

            return inputProperties is null || inputProperties.Contains(first, StringComparer.Ordinal)
                ? "command." + PathOf(1)
                : null;
        }

        if (string.Equals(segments[0], "context", StringComparison.OrdinalIgnoreCase))
        {
            if (context is null || segments.Length < 2)
            {
                return null;
            }

            var first = ScaffoldNaming.PropertyName(segments[1]);

            return context.Properties.Any(property => string.Equals(property.Name, first, StringComparison.Ordinal))
                ? "_context.Value." + PathOf(1)
                : null;
        }

        if (string.Equals(segments[0], "aggregate", StringComparison.OrdinalIgnoreCase))
        {
            return variable.Length == 0
                ? null
                : segments.Length == 1 ? variable : variable + "." + PathOf(1);
        }

        if (string.Equals(segments[0], "outcome", StringComparison.OrdinalIgnoreCase))
        {
            return outcomeAvailable
                ? segments.Length == 1 ? "outcome" : "outcome." + PathOf(1)
                : null;
        }

        if (string.Equals(segments[0], "actor", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "tenant", StringComparison.OrdinalIgnoreCase))
        {
            if (segments.Length < 2)
            {
                return null;
            }

            var prefix = string.Equals(segments[0], "actor", StringComparison.OrdinalIgnoreCase) ? "Actor" : "Tenant";
            var candidatePath = prefix + PathOf(1);
            var candidateFirst = candidatePath.Split('.')[0];

            if (inputProperties is not null && inputProperties.Contains(candidateFirst, StringComparer.Ordinal))
            {
                return "command." + candidatePath;
            }

            return context is not null && context.Properties.Any(property => string.Equals(property.Name, candidateFirst, StringComparison.Ordinal))
                ? "_context.Value." + candidatePath
                : null;
        }

        if (segments.Length == 1)
        {
            var property = ScaffoldNaming.PropertyName(segments[0]);

            return inputProperties is not null && inputProperties.Contains(property, StringComparer.Ordinal)
                ? "command." + property
                : null;
        }

        return null;
    }

    /// <summary>Resolves the <c>from</c> transform one output field declares into its result expression, unwrapping a Guid-typed aggregate identity, and reports whether the expression is ambient (safe on the missing-aggregate no-op path).</summary>
    /// <param name="from">The transform expression as written.</param>
    /// <param name="variable">The aggregate local variable name.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="outputType">The declared output C# type.</param>
    /// <param name="clockExpression">The bound clock timestamp expression, or null.</param>
    /// <param name="outcomeType">The act outcome type when the act returns a value, or null.</param>
    /// <param name="inputProperties">The PascalCase command property names a path may bind.</param>
    /// <param name="context">The resolved message context specification, or null.</param>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <param name="ambient">Receives whether the expression may also render on the no-op path.</param>
    /// <returns>The resolved result expression, or null when the transform is outside the closed set.</returns>
    private static string? ResolveOutputTransform(
        string from,
        string variable,
        string aggregatePascal,
        string outputType,
        string? clockExpression,
        string? outcomeType,
        IReadOnlyList<string> inputProperties,
        ContextSpec? context,
        IReadOnlyList<SyntaxNode> sharedRoots,
        out bool ambient)
    {
        ambient = false;
        var text = from.Trim();
        var segments = text.Split('.');

        if (segments.Length == 2
            && string.Equals(segments[0], "aggregate", StringComparison.OrdinalIgnoreCase)
            && string.Equals(segments[1], "Id", StringComparison.OrdinalIgnoreCase)
            && IsTransformSegment(segments[1]))
        {
            var idType = PropertiesOfType(aggregatePascal, sharedRoots).GetValueOrDefault("Id");

            return string.Equals(outputType.TrimEnd('?'), "Guid", StringComparison.Ordinal)
                && !string.Equals(idType, "Guid", StringComparison.Ordinal)
                    ? $"{variable}.Id.Value"
                    : $"{variable}.Id";
        }

        var expression = ResolveTransform(
            text,
            variable,
            clockExpression,
            idGeneration: null,
            inputProperties,
            context,
            outcomeAvailable: outcomeType is not null,
            out _);

        if (expression is null)
        {
            return null;
        }

        ambient = string.Equals(text, "now", StringComparison.Ordinal)
            || text.StartsWith("literal:", StringComparison.Ordinal)
            || text.StartsWith("enum:", StringComparison.Ordinal)
            || string.Equals(segments[0], "input", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "command", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "context", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "actor", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segments[0], "tenant", StringComparison.OrdinalIgnoreCase);

        return expression;
    }

    /// <summary>The receiver type name one declared call port or operation type denotes: the last segment Pascal-cased, prefixed with <c>I</c> for a port when it carries no interface prefix.</summary>
    /// <param name="text">The port or operation type text as written.</param>
    /// <param name="prefixInterface">Whether a missing interface prefix is supplied.</param>
    /// <returns>The receiver type name, or null when the text names no type.</returns>
    private static string? ReceiverTypeOf(string text, bool prefixInterface)
    {
        var tail = text.Trim();
        var slash = tail.LastIndexOf('/');

        if (slash >= 0)
        {
            tail = tail[(slash + 1)..];
        }

        var dot = tail.LastIndexOf('.');

        if (dot > 0)
        {
            tail = tail[(dot + 1)..];
        }

        var pascal = ScaffoldNaming.PropertyName(tail);

        if (!IsValidIdentifier(pascal))
        {
            return null;
        }

        return prefixInterface
            && !(pascal.Length > 1 && pascal[0] == 'I' && char.IsUpper(pascal[1]))
                ? "I" + pascal
                : pascal;
    }

    /// <summary>The declared calls of one command record resolved to handler invocations: each entry awaited on its injected port receiver with its argument transforms resolved in declaration order.</summary>
    /// <param name="model">The built project model resolving receiver namespaces.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="inputProperties">The PascalCase command property names a transform path may bind.</param>
    /// <param name="context">The resolved message context specification, or null.</param>
    /// <param name="variable">The aggregate local variable name.</param>
    /// <param name="clockExpression">The bound clock timestamp expression, or null.</param>
    /// <param name="idGeneration">The generated identity expression, or null.</param>
    /// <returns>The resolved calls, the refusal when one entry cannot resolve, and whether any argument binds the clock.</returns>
    private static (List<CallSpec> Calls, string? Refusal, bool UsesClock) CallsOf(
        ProjectModel model,
        Record record,
        IReadOnlyList<string> inputProperties,
        ContextSpec? context,
        string variable,
        string? clockExpression,
        string? idGeneration)
    {
        var calls = new List<CallSpec>();
        var usesClock = false;

        foreach (var entry in record.Objects(RecordFields.Calls))
        {
            var portText = SyncPlan.EntryText(entry, "port");
            var operation = SyncPlan.EntryText(entry, RecordFields.Operation);
            var methodName = SyncPlan.EntryText(entry, RecordFields.Method);
            string? receiverType = null;

            if (portText.Length > 0)
            {
                receiverType = ReceiverTypeOf(portText, prefixInterface: true);

                if (methodName.Length == 0 && operation.Length > 0)
                {
                    methodName = operation.Contains('.')
                        ? operation[(operation.LastIndexOf('.') + 1)..]
                        : operation;
                }
            }
            else if (operation.Length > 0)
            {
                if (operation.Contains('.'))
                {
                    var dot = operation.LastIndexOf('.');
                    receiverType = ReceiverTypeOf(operation[..dot], prefixInterface: false);

                    if (methodName.Length == 0)
                    {
                        methodName = operation[(dot + 1)..];
                    }
                }
                else if (methodName.Length == 0)
                {
                    methodName = operation;
                }
            }

            if (receiverType is null || methodName.Length == 0 || !IsValidIdentifier(methodName))
            {
                return ([], $"Use case '{record.Id}' declares a calls entry that names no resolvable port method; declare port and method, or operation as Type.Method.", false);
            }

            var arguments = new List<string>();
            string? refusal = null;

            void AddArgument(string transform)
            {
                if (refusal is not null)
                {
                    return;
                }

                var expression = ResolveTransform(
                    transform,
                    variable,
                    clockExpression,
                    idGeneration,
                    inputProperties,
                    context,
                    outcomeAvailable: false,
                    out var argumentUsesClock);

                if (expression is null)
                {
                    refusal = $"Use case '{record.Id}' calls entry '{methodName}' argument transform '{transform}' cannot be resolved against the command inputs, the context, or the clock; command-handlers generates only closed call arguments.";
                    return;
                }

                if (argumentUsesClock)
                {
                    usesClock = true;
                }

                arguments.Add(expression);
            }

            var argumentsParsed = true;

            if (entry.TryGetProperty("arguments", out var argumentsElement))
            {
                argumentsParsed = ParseCallArguments(argumentsElement, AddArgument);
            }
            else if (entry.TryGetProperty(RecordFields.From, out var fromElement))
            {
                argumentsParsed = ParseCallArguments(fromElement, AddArgument);
            }

            if (!argumentsParsed && refusal is null)
            {
                refusal = $"Use case '{record.Id}' calls entry '{methodName}' declares arguments outside the closed shapes (a transform map, a transform list, or one transform).";
            }

            if (refusal is not null)
            {
                return ([], refusal, usesClock);
            }

            var resultAs = SyncPlan.EntryText(entry, "resultAs");

            if (resultAs.Length == 0)
            {
                resultAs = SyncPlan.EntryText(entry, "into");
            }

            if (resultAs.Length > 0 && !IsTransformSegment(resultAs))
            {
                return ([], $"Use case '{record.Id}' calls entry '{methodName}' names result '{resultAs}' that is not one identifier.", usesClock);
            }

            var timing = SyncPlan.EntryText(entry, RecordFields.Timing);

            if (timing.Length == 0)
            {
                timing = SyncPlan.EntryText(entry, RecordFields.When);
            }

            var beforeAct = string.Equals(timing, "before", StringComparison.OrdinalIgnoreCase)
                || (timing.Length == 0 && SyncPlan.EntryFlag(entry, "before"));
            var parameterBase = SyncNaming.Camel(
                receiverType.Length > 1 && receiverType[0] == 'I' && char.IsUpper(receiverType[1])
                    ? receiverType[1..]
                    : receiverType);

            calls.Add(new CallSpec(
                receiverType,
                PlatformTypeLocator.ResolveAnyTypeNamespace(model, receiverType),
                "_" + parameterBase,
                parameterBase,
                methodName,
                arguments,
                resultAs.Length > 0 ? resultAs : null,
                beforeAct));
        }

        return (calls, null, usesClock);
    }

    /// <summary>Feeds every call argument transform one declared arguments value states to the resolver: a transform map in entry order, a transform list, one transform, or one literal.</summary>
    /// <param name="element">The declared arguments value.</param>
    /// <param name="add">The sink receiving each transform text.</param>
    /// <returns>True when the value matches one closed shape; otherwise false.</returns>
    private static bool ParseCallArguments(JsonElement element, Action<string> add)
    {
        if (element.ValueKind == JsonValueKind.String && element.GetString() is { Length: > 0 } single)
        {
            add(single);
            return true;
        }

        if (element.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
        {
            add("literal:" + element.GetRawText());
            return true;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: > 0 } transform)
                {
                    add(transform);
                }
                else if (property.Value.ValueKind == JsonValueKind.Object
                    && SyncPlan.EntryText(property.Value, RecordFields.From) is { Length: > 0 } nested)
                {
                    add(nested);
                }
                else if (property.Value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
                {
                    add("literal:" + property.Value.GetRawText());
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } transform)
                {
                    add(transform);
                }
                else if (item.ValueKind == JsonValueKind.Object
                    && SyncPlan.EntryText(item, RecordFields.From) is { Length: > 0 } nested)
                {
                    add(nested);
                }
                else if (item.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
                {
                    add("literal:" + item.GetRawText());
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>Records one audit entry for one command handler when the active build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The use case identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">One of generated, suppressed, shape-refused, or unconfigured.</param>
    /// <param name="absoluteSuppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression or refusal trigger.</param>
    /// <param name="reason">Optional detail explaining the status.</param>
    private static void RecordAudit(
        ProjectModel model,
        string module,
        string recordId,
        string absoluteTargetPath,
        string status,
        string? absoluteSuppressorPath,
        string trigger,
        string? reason = null)
    {
        if (SyncPlan.CurrentOptions.AuditSink is null)
        {
            return;
        }

        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            "command-handlers",
            module,
            recordId,
            RelativePathOf(model, absoluteTargetPath),
            status,
            absoluteSuppressorPath is null ? null : RelativePathOf(model, absoluteSuppressorPath),
            trigger,
            reason));
    }

    /// <summary>The consumer-root-relative path of one absolute path with forward slashes, as audit entries state it.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="absolutePath">The absolute file path.</param>
    /// <returns>The relative path with forward slashes.</returns>
    private static string RelativePathOf(ProjectModel model, string absolutePath) =>
        Path.GetRelativePath(model.Config.Root, absolutePath).Replace('\\', '/');

    /// <summary>
    ///     The read-only guard plan of one guard aggregate: the guard aggregate loaded through
    ///     its repository by its identifying input and verified through its
    ///     <c>RequireWorkspace</c> method (or the first other <c>Require*</c>, <c>Ensure*</c> or
    ///     <c>Check*</c> verification method the guard type declares) before the act. Null when
    ///     the guard record, its identifying input, its
    ///     load binding, or a bindable verification method is missing.
    /// </summary>
    /// <param name="model">The built project model holding the guard aggregate record.</param>
    /// <param name="target">The validated <c>command-handlers</c> sync target.</param>
    /// <param name="record">The command use case record, named in guard load binding refusals.</param>
    /// <param name="guardAggregateId">The guard aggregate identifier from the command <c>reads</c> entry.</param>
    /// <param name="inputs">Every input of the command, in record order.</param>
    /// <param name="declaredCommandProps">The PascalCase properties declared on the C# command message type mapped to their normalized C# types.</param>
    /// <param name="declaredNullableProps">The PascalCase properties the C# command message declares with a nullable type.</param>
    /// <param name="boundInputs">The inputs bound by the guard load, excluded from the act arguments.</param>
    /// <returns>The guard plan, or null when the guard read cannot be determined.</returns>
    private static ReadOnlyGuardSpec? GuardOf(
        ProjectModel model,
        SyncTarget target,
        Record record,
        string guardAggregateId,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs,
        IReadOnlyDictionary<string, string> declaredCommandProps,
        IReadOnlySet<string> declaredNullableProps,
        out List<ScaffoldPlan.ScaffoldInput> boundInputs)
    {
        boundInputs = [];

        if (!Identifiers.TrySplit(guardAggregateId, out _, out var guardModule, out var guardName)
            || guardModule is null
            || guardName.Length == 0
            || model.Records.All(candidate => !string.Equals(candidate.Id, guardAggregateId, StringComparison.Ordinal)))
        {
            return null;
        }

        var guardPascal = Naming.Pascal(guardName);
        var guardSegment = Naming.PluralPascal(guardName);
        var guardVariable = char.ToLowerInvariant(guardPascal[0]) + guardPascal[1..];
        var guardLoaders = inputs
            .Where(input => MatchesWrittenAggregate(input, guardName, guardPascal, guardModule))
            .ToList();

        if (guardLoaders.Count != 1)
        {
            return null;
        }

        var guardModuleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, guardModule);
        var guardDomainFolder = SyncPlan.ResolveCaseInsensitivePath(guardModuleFolder, "Domain", guardSegment);
        var guardRepositoryField = "_" + guardVariable + "Repository";
        var loadErrors = new List<string>();
        var load = LoadCallOf(record, guardDomainFolder, guardPascal, guardLoaders[0], inputs, guardRepositoryField, loadErrors, declaredCommandProps, declaredNullableProps, out var loadNeedsGuard, out var bound);

        if (load is null)
        {
            return null;
        }

        boundInputs = bound.ToList();
        var verification = VerificationOf(guardDomainFolder, guardPascal, SyncNaming.EscapeIdentifier(guardVariable), inputs);

        if (verification is null)
        {
            return null;
        }

        var guardModuleNamespace = SyncNaming.ResolveModule(target.Namespace, guardModule);

        return new ReadOnlyGuardSpec(
            guardPascal,
            guardName,
            SyncNaming.EscapeIdentifier(guardVariable),
            "I" + guardPascal + "Repository",
            guardRepositoryField,
            guardVariable + "Repository",
            $"{guardModuleNamespace}.Domain.{guardSegment}",
            load,
            loadNeedsGuard,
            verification.Value.Call,
            verification.Value.IsAsync);
    }

    /// <summary>The verification call one guard aggregate declares: <c>RequireWorkspace</c> first, else the first <c>Require*</c>, <c>Ensure*</c> or <c>Check*</c> instance method, with parameters bound from command inputs by name.</summary>
    /// <param name="domainFolder">The Domain folder of the guard aggregate.</param>
    /// <param name="aggregatePascal">The guard aggregate root type name.</param>
    /// <param name="variable">The guard local variable name.</param>
    /// <param name="inputs">Every input of the command, in record order.</param>
    /// <returns>The verification call expression and whether it returns a task, or null when no verification method binds.</returns>
    private static (string Call, bool IsAsync)? VerificationOf(
        string domainFolder,
        string aggregatePascal,
        string variable,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs)
    {
        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            var candidates = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .Where(declaration => string.Equals(declaration.Identifier.ValueText, aggregatePascal, StringComparison.OrdinalIgnoreCase))
                .SelectMany(declaration => declaration.Members.OfType<MethodDeclarationSyntax>())
                .Where(method => !method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                    && (method.Identifier.ValueText.StartsWith("Require", StringComparison.Ordinal)
                        || method.Identifier.ValueText.StartsWith("Ensure", StringComparison.Ordinal)
                        || method.Identifier.ValueText.StartsWith("Check", StringComparison.Ordinal)))
                .OrderBy(method => string.Equals(method.Identifier.ValueText, "RequireWorkspace", StringComparison.Ordinal) ? 0
                    : method.Identifier.ValueText.StartsWith("Require", StringComparison.Ordinal) ? 1
                    : method.Identifier.ValueText.StartsWith("Ensure", StringComparison.Ordinal) ? 2
                    : 3)
                .ThenBy(method => method.Identifier.ValueText, StringComparer.Ordinal)
                .ToList();

            foreach (var method in candidates)
            {
                var arguments = new List<string>();
                var binds = true;

                foreach (var parameter in method.ParameterList.Parameters)
                {
                    var parameterType = NormalizeType(parameter.Type?.ToString() ?? "");

                    if (string.Equals(parameterType, "CancellationToken", StringComparison.Ordinal))
                    {
                        arguments.Add("cancellationToken");
                        continue;
                    }

                    var match = inputs.FirstOrDefault(input =>
                        string.Equals(ScaffoldNaming.PropertyName(input.Name), Naming.Pascal(parameter.Identifier.ValueText), StringComparison.Ordinal));

                    if (match is null)
                    {
                        binds = false;
                        break;
                    }

                    arguments.Add("command." + ScaffoldNaming.PropertyName(match.Name));
                }

                if (binds)
                {
                    var isAsync = SimpleNameOf(method.ReturnType) is "Task" or "ValueTask";

                    return ($"{variable}.{method.Identifier.ValueText}({string.Join(", ", arguments)})", isAsync);
                }
            }
        }

        return null;
    }

    /// <summary>
    ///     The bulk sweep plan of one command naming no loader input: the repository list method the
    ///     Domain folder declares (one of <c>ListAsync</c>, <c>GetAllAsync</c>, <c>ListAllAsync</c> or
    ///     <c>FindAllAsync</c> returning the written aggregate) with parameters bound from command
    ///     inputs by name, guarded by the instance act existing on the aggregate type. Null when no
    ///     list method binds or no act matches, so the missing-loader gate stands.
    /// </summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="aggregate">The written aggregate record whose transitions may name the act.</param>
    /// <param name="domainFolder">The Domain folder of the written aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case.</param>
    /// <param name="repositoryField">The repository field name.</param>
    /// <param name="inputs">Every input of the command, in record order.</param>
    /// <param name="boundInputs">The inputs bound by the list method, excluded from the act arguments.</param>
    /// <returns>The list call, items variable and resolved act name, or null when no sweep can be determined.</returns>
    private static (string ListCall, string ItemsVariable, string ActName)? BulkOf(
        Record record,
        Record aggregate,
        string domainFolder,
        string aggregatePascal,
        string aggregateName,
        string repositoryField,
        List<ScaffoldPlan.ScaffoldInput> inputs,
        out List<ScaffoldPlan.ScaffoldInput> boundInputs)
    {
        boundInputs = [];
        var stem = Naming.Pascal(record.Id[(record.Id.LastIndexOf('.', StringComparison.Ordinal) + 1)..]);
        string? listCall = null;

        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var method in root.DescendantNodes()
                .OfType<InterfaceDeclarationSyntax>()
                .Where(declaration => string.Equals(declaration.Identifier.ValueText, "I" + aggregatePascal + "Repository", StringComparison.OrdinalIgnoreCase))
                .SelectMany(declaration => declaration.Members.OfType<MethodDeclarationSyntax>())
                .Where(candidate => (BulkListMethodNames.Contains(candidate.Identifier.ValueText)
                        || ((candidate.Identifier.ValueText.StartsWith("ListBy", StringComparison.Ordinal)
                                || candidate.Identifier.ValueText.StartsWith("ListFor", StringComparison.Ordinal)
                                || string.Equals(candidate.Identifier.ValueText, "ListExpiredAsync", StringComparison.Ordinal))
                            && candidate.Identifier.ValueText.EndsWith("Async", StringComparison.Ordinal)))
                    && candidate.ReturnType.ToString().Contains(aggregatePascal, StringComparison.Ordinal)))
            {
                var arguments = new List<string>();
                var bound = new List<ScaffoldPlan.ScaffoldInput>();
                var binds = true;

                foreach (var parameter in method.ParameterList.Parameters)
                {
                    var parameterType = NormalizeType(parameter.Type?.ToString() ?? "");

                    if (string.Equals(parameterType, "CancellationToken", StringComparison.Ordinal))
                    {
                        arguments.Add("cancellationToken");
                        continue;
                    }

                    var match = inputs.FirstOrDefault(input =>
                        string.Equals(ScaffoldNaming.PropertyName(input.Name), Naming.Pascal(parameter.Identifier.ValueText), StringComparison.Ordinal));

                    if (match is null)
                    {
                        binds = false;
                        break;
                    }

                    arguments.Add("command." + ScaffoldNaming.PropertyName(match.Name));
                    bound.Add(match);
                }

                if (binds)
                {
                    listCall = $"await {repositoryField}.{method.Identifier.ValueText}({string.Join(", ", arguments)}).ConfigureAwait(false)";
                    boundInputs = bound;
                    break;
                }
            }

            if (listCall is not null)
            {
                break;
            }
        }

        if (listCall is null)
        {
            boundInputs = [];
            return null;
        }

        var actName = ResolveActName(domainFolder, aggregatePascal, record, aggregate, stem, creation: false, inputs.Count);
        var act = InspectAggregateAct(domainFolder, aggregatePascal, actName, creation: false, inputs);

        if (!act.ActFound)
        {
            boundInputs = [];
            return null;
        }

        var itemsVariable = SyncNaming.EscapeIdentifier(char.ToLowerInvariant(Naming.PluralPascal(aggregateName)[0]) + Naming.PluralPascal(aggregateName)[1..]);

        return (listCall, itemsVariable, actName);
    }

    /// <summary>The simple type names declaring a static <c>FromCode(string)</c> factory in the aggregate Domain folder or the module Domain folder.</summary>
    /// <param name="domainFolder">The Domain folder of the written aggregate.</param>
    /// <param name="moduleFolder">The owning module folder, whose Domain folder holds shared closed sets.</param>
    /// <returns>The declaring type names.</returns>
    private static HashSet<string> FromCodeTypeNamesOf(string domainFolder, string moduleFolder)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var folders = new List<string> { domainFolder };

        var moduleDomain = Path.Combine(moduleFolder, "Domain");

        if (Directory.Exists(moduleDomain) && !string.Equals(moduleDomain, domainFolder, StringComparison.OrdinalIgnoreCase))
        {
            folders.Add(moduleDomain);
        }

        foreach (var folder in folders)
        {
            foreach (var root in CSharpRootsOf(folder, includeGenerated: true))
            {
                foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    var declares = declaration.Members
                        .OfType<MethodDeclarationSyntax>()
                        .Any(method => string.Equals(method.Identifier.ValueText, "FromCode", StringComparison.Ordinal)
                            && method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                            && method.ParameterList.Parameters.Count == 1
                            && string.Equals(NormalizeType(method.ParameterList.Parameters[0].Type?.ToString() ?? ""), "string", StringComparison.Ordinal));

                    if (declares)
                    {
                        names.Add(declaration.Identifier.ValueText);
                    }
                }
            }
        }

        return names;
    }

    /// <summary>The Domain folders a value scan reads: the aggregate folder plus the module Domain folder when it differs and exists.</summary>
    /// <param name="domainFolder">The Domain folder of the written aggregate.</param>
    /// <param name="moduleDomainFolder">The module Domain folder holding shared value types.</param>
    /// <returns>The folders in scan order.</returns>
    private static List<string> DomainFoldersOf(string domainFolder, string moduleDomainFolder)
    {
        var folders = new List<string> { domainFolder };
        if (moduleDomainFolder.Length > 0
            && Directory.Exists(moduleDomainFolder)
            && !string.Equals(Path.GetFullPath(moduleDomainFolder), Path.GetFullPath(domainFolder), StringComparison.OrdinalIgnoreCase))
        {
            folders.Add(moduleDomainFolder);
        }

        return folders;
    }

    /// <summary>Collects the parsed C# syntax roots across the aggregate Domain folder, module Domain folder, Contracts folder, and Kernel root.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="domainFolder">The aggregate Domain folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="contractsFolder">The resolved Contracts folder.</param>
    /// <returns>The combined syntax roots.</returns>
    private static List<SyntaxNode> SharedTypeRootsOf(ProjectModel model, string domainFolder, string moduleFolder, string contractsFolder)
    {
        var roots = new List<SyntaxNode>();
        var moduleDomain = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain");
        foreach (var folder in DomainFoldersOf(domainFolder, moduleDomain))
        {
            roots.AddRange(CSharpRootsOf(folder, includeGenerated: true));
        }

        if (contractsFolder.Length > 0 && Directory.Exists(contractsFolder))
        {
            roots.AddRange(CSharpRootsOf(contractsFolder, includeGenerated: true));
        }

        var moduleContracts = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts");
        if (moduleContracts.Length > 0
            && Directory.Exists(moduleContracts)
            && (contractsFolder.Length == 0 || !string.Equals(Path.GetFullPath(moduleContracts), Path.GetFullPath(contractsFolder), StringComparison.OrdinalIgnoreCase)))
        {
            roots.AddRange(CSharpRootsOf(moduleContracts, includeGenerated: true));
        }

        roots.AddRange(KernelRootsOf(model));
        return roots;
    }

    /// <summary>Returns the cached C# syntax roots of the project Kernel root when configured.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <returns>The parsed Kernel syntax roots.</returns>
    private static List<SyntaxNode> KernelRootsOf(ProjectModel model)
    {
        if (KernelRootsCache.TryGetValue(model, out var cached))
        {
            return cached;
        }

        var roots = !string.IsNullOrWhiteSpace(model.Config.KernelRoot) && Directory.Exists(model.Config.KernelRoot)
            ? CSharpRootsOf(model.Config.KernelRoot, includeGenerated: true)
            : [];
        KernelRootsCache.AddOrUpdate(model, roots);
        return roots;
    }

    /// <summary>The value types declaring a static <c>Create</c> or <c>From</c> factory in the Domain, Contracts, or Kernel roots, by simple type name with the factory method (preferring <c>From</c>), single parameter type, and declaring namespace.</summary>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <returns>The factories by simple type name.</returns>
    private static Dictionary<string, (string Method, string ParameterType, string? NamespaceName)> ValueFactoriesOf(IReadOnlyList<SyntaxNode> sharedRoots)
    {
        var result = new Dictionary<string, (string Method, string ParameterType, string? NamespaceName)>(StringComparer.Ordinal);
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var root in sharedRoots)
        {
            var ns = NamespaceOf(root);
            var resolvedNs = ns.Length > 0 ? ns : null;
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    var methodName = method.Identifier.ValueText;
                    if (methodName is not ("Create" or "From")
                        || !method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                        || method.ParameterList.Parameters.Count != 1)
                    {
                        continue;
                    }

                    var rank = methodName == "From" ? 0 : 1;
                    var typeName = declaration.Identifier.ValueText;
                    if (ranks.TryGetValue(typeName, out var existing) && existing <= rank)
                    {
                        continue;
                    }

                    var parameterType = NormalizeType(method.ParameterList.Parameters[0].Type?.ToString() ?? "");
                    result[typeName] = (methodName, parameterType, resolvedNs);
                    ranks[typeName] = rank;
                }
            }
        }

        return result;
    }

    /// <summary>The value types declaring a single-string static factory in the Domain folders or the loaded source trees, by simple type name with the preferred factory method (<c>FromCode</c> over <c>Parse</c> over <c>From</c> over <c>Create</c>) and the declaring namespace when read.</summary>
    /// <param name="model">The built project model holding the loaded source trees.</param>
    /// <param name="domainFolder">The Domain folder of the written aggregate.</param>
    /// <param name="moduleFolder">The owning module folder, whose Domain folder holds shared value types.</param>
    /// <returns>The single-string factories by simple type name.</returns>
    private static Dictionary<string, (string Method, string? NamespaceName, bool NullableReturn)> StringFactoriesOf(
        ProjectModel model,
        string domainFolder,
        string moduleFolder)
    {
        var result = new Dictionary<string, (string Method, string? NamespaceName, bool NullableReturn)>(StringComparer.Ordinal);
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        var moduleDomain = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain");

        void Consider(SyntaxNode root)
        {
            var namespaceName = NamespaceOf(root);
            var resolvedNamespace = namespaceName.Length > 0 ? namespaceName : null;

            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    var methodName = method.Identifier.ValueText;
                    var rank = methodName switch
                    {
                        "FromCode" => 0,
                        "Parse" => 1,
                        "From" => 2,
                        "Create" => 3,
                        _ => -1,
                    };

                    if (rank < 0
                        || !method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                        || method.ParameterList.Parameters.Count != 1
                        || !string.Equals(NormalizeType(method.ParameterList.Parameters[0].Type?.ToString() ?? ""), "string", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var typeName = declaration.Identifier.ValueText;
                    if (ranks.TryGetValue(typeName, out var existing) && existing <= rank)
                    {
                        continue;
                    }

                    var nullableReturn = method.ReturnType is NullableTypeSyntax;
                    result[typeName] = (methodName, resolvedNamespace, nullableReturn);
                    ranks[typeName] = rank;
                }
            }
        }

        foreach (var folder in DomainFoldersOf(domainFolder, moduleDomain))
        {
            foreach (var root in CSharpRootsOf(folder, includeGenerated: true))
            {
                Consider(root);
            }
        }

        foreach (var root in KernelRootsOf(model))
        {
            Consider(root);
        }

        foreach (var (typeName, entry) in SourceTreeStringFactoriesOf(model))
        {
            if (ranks.TryGetValue(typeName, out var existing) && existing <= entry.Rank)
            {
                continue;
            }

            result[typeName] = (entry.Method, entry.NamespaceName, entry.NullableReturn);
            ranks[typeName] = entry.Rank;
        }

        return result;
    }

    /// <summary>Builds or returns the cached string-factory index across <see cref="ProjectModel.SourceTrees" /> for <paramref name="model" />.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>Map from simple type name to highest-ranked single-string factory method, namespace, nullability, and rank.</returns>
    private static Dictionary<string, (string Method, string? NamespaceName, bool NullableReturn, int Rank)> SourceTreeStringFactoriesOf(ProjectModel model)
    {
        if (SourceTreeStringFactoriesCache.TryGetValue(model, out var cached)
            && cached.Count == model.SourceTrees.Count)
        {
            return cached.Factories;
        }

        var factories = new Dictionary<string, (string Method, string? NamespaceName, bool NullableReturn, int Rank)>(StringComparer.Ordinal);
        foreach (var entry in model.SourceTrees.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var root = entry.Value.GetRoot();
            var namespaceName = NamespaceOf(root);
            var resolvedNamespace = namespaceName.Length > 0 ? namespaceName : null;

            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    var methodName = method.Identifier.ValueText;
                    var rank = methodName switch
                    {
                        "FromCode" => 0,
                        "Parse" => 1,
                        "From" => 2,
                        "Create" => 3,
                        _ => -1,
                    };

                    if (rank < 0
                        || !method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                        || method.ParameterList.Parameters.Count != 1
                        || !string.Equals(NormalizeType(method.ParameterList.Parameters[0].Type?.ToString() ?? ""), "string", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var typeName = declaration.Identifier.ValueText;
                    if (factories.TryGetValue(typeName, out var existing) && existing.Rank <= rank)
                    {
                        continue;
                    }

                    var nullableReturn = method.ReturnType is NullableTypeSyntax;
                    factories[typeName] = (methodName, resolvedNamespace, nullableReturn, rank);
                }
            }
        }

        SourceTreeStringFactoriesCache.AddOrUpdate(model, new CachedStringFactories(model.SourceTrees.Count, factories));
        return factories;
    }

    /// <summary>The generated identity expression for an un-supplied creation identity: <c>{Aggregate}Id.New()</c> when the identity type declares it, else <c>{Aggregate}Id.From(Guid.CreateVersion7())</c> when it declares a Guid factory, else <c>New()</c>.</summary>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <returns>The identity generation expression and its declaring namespace when resolved.</returns>
    private static (string Expression, string? NamespaceName) IdGenerationWithNamespaceOf(IReadOnlyList<SyntaxNode> sharedRoots, string aggregatePascal)
    {
        var idType = aggregatePascal + "Id";
        var hasNew = false;
        string? fromGuid = null;
        string? idNamespace = null;

        foreach (var root in sharedRoots)
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, idType, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var ns = NamespaceOf(root);
                if (ns.Length > 0)
                {
                    idNamespace ??= ns;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (!method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                    {
                        continue;
                    }

                    if (string.Equals(method.Identifier.ValueText, "New", StringComparison.Ordinal)
                        && method.ParameterList.Parameters.Count == 0)
                    {
                        hasNew = true;
                    }

                    if (string.Equals(method.Identifier.ValueText, "From", StringComparison.Ordinal)
                        && method.ParameterList.Parameters.Count == 1
                        && string.Equals(NormalizeType(method.ParameterList.Parameters[0].Type?.ToString() ?? ""), "Guid", StringComparison.Ordinal))
                    {
                        fromGuid = $"{idType}.From(Guid.CreateVersion7())";
                    }
                }
            }
        }

        return (hasNew || fromGuid is null ? $"{idType}.New()" : fromGuid, idNamespace);
    }

    /// <summary>Resolves an alternate single-aggregate repository load call (<c>ReadAsync</c>, <c>FindAsync</c>, <c>GetBy*Async</c>, <c>FindBy*Async</c>, <c>FindFor*Async</c>) when the command declares no primary identity loader.</summary>
    /// <param name="domainFolder">The Domain folder declaring the aggregate repository interface.</param>
    /// <param name="aggregatePascal">The PascalCase aggregate root type name.</param>
    /// <param name="inputs">The command caller inputs.</param>
    /// <param name="repositoryField">The handler repository field name.</param>
    /// <param name="declaredCommandProps">The PascalCase properties declared on the C# command message type mapped to their normalized C# types.</param>
    /// <param name="declaredNullableProps">The PascalCase properties the C# command message declares with a nullable type.</param>
    /// <param name="needsGuard">Receives whether the repository method returns a nullable aggregate requiring a not-found check.</param>
    /// <param name="boundInputs">Receives the caller inputs consumed by the repository load call.</param>
    /// <returns>The repository load invocation text, or null when no load method matches.</returns>
    private static string? AlternateLoadCallOf(
        string domainFolder,
        string aggregatePascal,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs,
        string repositoryField,
        IReadOnlyDictionary<string, string> declaredCommandProps,
        IReadOnlySet<string> declaredNullableProps,
        out bool needsGuard,
        out List<ScaffoldPlan.ScaffoldInput> boundInputs)
    {
        needsGuard = false;
        boundInputs = [];
        var interfaceName = "I" + aggregatePascal + "Repository";

        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var declaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, interfaceName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    var name = method.Identifier.ValueText;
                    if (name is "GetByIdAsync" or "FindByIdAsync"
                        || !(name is "ReadAsync" or "FindAsync"
                            || (name.EndsWith("Async", StringComparison.Ordinal)
                                && (name.StartsWith("GetBy", StringComparison.Ordinal)
                                    || name.StartsWith("FindBy", StringComparison.Ordinal)
                                    || name.StartsWith("FindFor", StringComparison.Ordinal)))))
                    {
                        continue;
                    }

                    var (innerReturn, isAsync) = UnwrappedReturnOf(method.ReturnType);
                    if (!isAsync || !string.Equals(innerReturn, aggregatePascal, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var args = new List<string>();
                    var bound = new List<ScaffoldPlan.ScaffoldInput>();
                    var binds = true;

                    foreach (var param in method.ParameterList.Parameters)
                    {
                        var paramType = NormalizeType(param.Type?.ToString() ?? "");
                        if (string.Equals(paramType, "CancellationToken", StringComparison.Ordinal))
                        {
                            args.Add("cancellationToken");
                            continue;
                        }

                        var paramPascal = Naming.Pascal(param.Identifier.ValueText);
                        var match = inputs.FirstOrDefault(input =>
                            !bound.Contains(input)
                            && (string.Equals(ScaffoldNaming.PropertyName(input.Name), paramPascal, StringComparison.Ordinal)
                                || (string.Equals(NormalizeType(InputTypeOf(input)), paramType, StringComparison.Ordinal)
                                    && (string.Equals(ScaffoldNaming.PropertyName(input.Name) + "Id", paramPascal, StringComparison.Ordinal)
                                        || string.Equals(ScaffoldNaming.PropertyName(input.Name), paramPascal + "Id", StringComparison.Ordinal)))));
                        match ??= inputs.Where(input => !bound.Contains(input) && string.Equals(NormalizeType(InputTypeOf(input)), paramType, StringComparison.Ordinal)).ToList() is { Count: 1 } unique
                            ? unique[0]
                            : null;

                        if (match is null)
                        {
                            binds = false;
                            break;
                        }

                        args.Add(LoaderArgumentOf(ScaffoldNaming.PropertyName(match.Name), match, param.Type?.ToString() ?? "", declaredCommandProps, declaredNullableProps));
                        bound.Add(match);
                    }

                    if (binds && bound.Count > 0)
                    {
                        needsGuard = name.StartsWith("Find", StringComparison.Ordinal) || HasNullableTaskReturn(method.ReturnType);
                        boundInputs = bound;
                        return $"await {repositoryField}.{name}({string.Join(", ", args)}).ConfigureAwait(false)";
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Whether one command input identifies the written aggregate rather than an unrelated module's aggregate of the same short name.</summary>
    /// <param name="input">The command input under test.</param>
    /// <param name="aggregateName">The written aggregate name in kebab-case.</param>
    /// <param name="aggregatePascal">The written aggregate type name in PascalCase.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>True when the input carries the typed identity of the written aggregate.</returns>
    private static bool MatchesWrittenAggregate(
        ScaffoldPlan.ScaffoldInput input,
        string aggregateName,
        string aggregatePascal,
        string module)
    {
        if (input.Type != "id")
        {
            return false;
        }

        if (SyncNaming.TrySplitAggregateIdentifies(input.Identifies, out var idModule, out var idAggregate))
        {
            return string.Equals(idAggregate, aggregateName, StringComparison.Ordinal)
                && (idModule is null || string.Equals(idModule, module, StringComparison.Ordinal));
        }

        return ScaffoldNaming.IdType(input.Identifies) == aggregatePascal + "Id";
    }

    /// <summary>
    ///     The awaited load call of one instance act: the repository interface loader the
    ///     Domain folder declares, binding composite parameters ahead of the aggregate
    ///     identity from matching command inputs, or the plain <c>GetByIdAsync</c> load when
    ///     no interface declares a loader.
    /// </summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="domainFolder">The Domain folder of the written aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="loader">The loader input identifying the written aggregate.</param>
    /// <param name="inputs">Every input of the command, in record order.</param>
    /// <param name="repositoryField">The repository field name.</param>
    /// <param name="errors">The error list receiving composite binding refusals.</param>
    /// <param name="declaredCommandProps">The PascalCase properties declared on the C# command message type mapped to their normalized C# types.</param>
    /// <param name="declaredNullableProps">The PascalCase properties the C# command message declares with a nullable type.</param>
    /// <param name="needsGuard">Whether the chosen loader returns null for an unknown identity.</param>
    /// <param name="boundInputs">All inputs bound by the chosen loader signature.</param>
    /// <returns>The load call expression, or null when a composite parameter cannot bind.</returns>
    private static string? LoadCallOf(
        Record record,
        string domainFolder,
        string aggregatePascal,
        ScaffoldPlan.ScaffoldInput loader,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs,
        string repositoryField,
        List<string> errors,
        IReadOnlyDictionary<string, string> declaredCommandProps,
        IReadOnlySet<string> declaredNullableProps,
        out bool needsGuard,
        out IReadOnlyList<ScaffoldPlan.ScaffoldInput> boundInputs)
    {
        needsGuard = false;
        boundInputs = [];
        var loaderProperty = ScaffoldNaming.PropertyName(loader.Name);
        var loaders = LoaderMethodsOf(domainFolder, aggregatePascal)
            .Where(method => method.IdentityIndex >= 0)
            .ToList();

        if (loaders.Count == 0)
        {
            boundInputs = [loader];
            var fallbackArgument = LoaderArgumentOf(loaderProperty, loader, "", declaredCommandProps, declaredNullableProps);
            return $"await {repositoryField}.GetByIdAsync({fallbackArgument}, cancellationToken).ConfigureAwait(false)";
        }

        var candidates = loaders
            .Select(method => BindLoaderMethod(method, loader, loaderProperty, inputs, declaredCommandProps, declaredNullableProps))
            .ToList();
        var bound = candidates
            .Where(candidate => candidate.Arguments is not null)
            .OrderBy(candidate => candidate.Method.Name == "GetByIdAsync" ? 0 : 1)
            .ThenByDescending(candidate => candidate.CompositeCount)
            .FirstOrDefault();

        if (bound.Arguments is not null)
        {
            needsGuard = bound.Method.Name == "FindByIdAsync" || bound.Method.NullableReturn;
            boundInputs = bound.BoundInputs;
            return $"await {repositoryField}.{bound.Method.Name}({string.Join(", ", bound.Arguments)}).ConfigureAwait(false)";
        }

        var failed = candidates
            .OrderBy(candidate => candidate.Method.Name == "GetByIdAsync" ? 0 : 1)
            .ThenBy(candidate => candidate.CompositeCount)
            .First();
        errors.Add($"Use case '{record.Id}' repository loader parameter '{failed.MissingParameter}' has no matching command input; command-handlers cannot bind composite keys.");
        return null;
    }

    /// <summary>Attempts to bind every parameter of one repository loader signature against the command inputs.</summary>
    /// <param name="method">The repository loader method signature.</param>
    /// <param name="loader">The aggregate identity loader input.</param>
    /// <param name="loaderProperty">The PascalCase property name of the loader input.</param>
    /// <param name="inputs">All declared command inputs in record order.</param>
    /// <param name="declaredCommandProps">The PascalCase properties declared on the C# command message type mapped to their normalized C# types.</param>
    /// <param name="declaredNullableProps">The PascalCase properties the C# command message declares with a nullable type.</param>
    /// <returns>The bound call arguments (or null when a parameter fails to bind), the bound inputs, the composite key count, and any missing parameter name.</returns>
    private static (LoaderMethod Method, List<string>? Arguments, List<ScaffoldPlan.ScaffoldInput> BoundInputs, int CompositeCount, string? MissingParameter) BindLoaderMethod(
        LoaderMethod method,
        ScaffoldPlan.ScaffoldInput loader,
        string loaderProperty,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs,
        IReadOnlyDictionary<string, string> declaredCommandProps,
        IReadOnlySet<string> declaredNullableProps)
    {
        var arguments = new List<string>();
        var boundInputs = new List<ScaffoldPlan.ScaffoldInput>();
        var compositeCount = 0;

        for (var index = 0; index < method.Parameters.Count; index++)
        {
            var parameter = method.Parameters[index];
            var normalized = NormalizeType(parameter.Type);

            if (string.Equals(normalized, "CancellationToken", StringComparison.Ordinal))
            {
                arguments.Add("cancellationToken");
                continue;
            }

            if (index == method.IdentityIndex)
            {
                arguments.Add(LoaderArgumentOf(loaderProperty, loader, parameter.Type, declaredCommandProps, declaredNullableProps));
                boundInputs.Add(loader);
                continue;
            }

            compositeCount++;
            var paramNullable = parameter.Type.Trim().EndsWith('?');
            var match = inputs.FirstOrDefault(input =>
                !ReferenceEquals(input, loader)
                && string.Equals(ScaffoldNaming.PropertyName(input.Name), Naming.Pascal(parameter.Name), StringComparison.Ordinal));

            if (match is null)
            {
                match = inputs.FirstOrDefault(input =>
                {
                    if (ReferenceEquals(input, loader))
                    {
                        return false;
                    }

                    var inputType = InputTypeOf(input);
                    var inputNullable = inputType.EndsWith('?');

                    return string.Equals(inputType.TrimEnd('?'), normalized, StringComparison.Ordinal)
                        && (!inputNullable || paramNullable);
                });
            }

            if (match is null)
            {
                return (method, null, [], compositeCount, parameter.Name);
            }

            arguments.Add(LoaderArgumentOf(ScaffoldNaming.PropertyName(match.Name), match, parameter.Type, declaredCommandProps, declaredNullableProps));
            boundInputs.Add(match);
        }

        return (method, arguments, boundInputs, compositeCount, null);
    }

    /// <summary>One repository loader signature read from the hand-written repository interface.</summary>
    /// <param name="Name">The loader method name.</param>
    /// <param name="Parameters">The declared parameters in order, each with its type text and name.</param>
    /// <param name="IdentityIndex">The index of the aggregate identity parameter, or -1 when none carries the typed identity.</param>
    /// <param name="NullableReturn">Whether the inner task result type is nullable.</param>
    private sealed record LoaderMethod(string Name, IReadOnlyList<(string Type, string Name)> Parameters, int IdentityIndex, bool NullableReturn);

    /// <summary>The result construction expression of one command, or null with a refusal when one output falls outside the closed mapping table.</summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="aggregate">The written aggregate record.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="variable">The aggregate local variable name.</param>
    /// <param name="messageName">The command type name.</param>
    /// <param name="resultName">The result type name.</param>
    /// <param name="recordStyle">The declared result record style, or null when none is stated, which constructs positionally.</param>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="loaderProperty">The PascalCase property name of the loader input, or null for a creation.</param>
    /// <param name="clockExpression">The bound clock timestamp expression, or null when no clock is bound.</param>
    /// <param name="outcomeType">The Domain act return type captured as <c>outcome</c>, or null when the act returns no value.</param>
    /// <param name="context">The resolved message context specification, or null when no context loader exists.</param>
    /// <param name="parsedTypeName">The parsed message type simple name, or null when no parser exists.</param>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <param name="declaredCommandProps">The PascalCase properties declared on the C# command message type mapped to their normalized C# types.</param>
    /// <param name="contextLoadedNullable">Whether the written aggregate property on the loaded context is nullable.</param>
    /// <param name="refusal">The actionable sync error when an output does not map, or null.</param>
    /// <param name="noopResult">The no-op result construction for <c>onMissing: noop</c>: command-mapped outputs keep their command value and the written identity keeps the loader value, every other output takes its default.</param>
    /// <param name="mappingsType">The mappings companion type whose <c>ToResult</c> builds the result, or null for field mapping.</param>
    /// <param name="mappingsNamespace">The namespace declaring the mappings companion type, or null.</param>
    /// <param name="nullableContextNoopSupported">Receives whether a null aggregate on the loaded context can return <paramref name="noopResult" /> directly.</param>
    /// <returns>The result construction expression, or null.</returns>
    private static string? ResultExpressionOf(
        Record record,
        Record aggregate,
        string module,
        string aggregateName,
        string aggregatePascal,
        string variable,
        string messageName,
        string resultName,
        string? recordStyle,
        string useCaseFolder,
        string moduleFolder,
        string segment,
        string stem,
        string? loaderProperty,
        string? clockExpression,
        string? outcomeType,
        ContextSpec? context,
        string? parsedTypeName,
        IReadOnlyList<SyntaxNode> sharedRoots,
        Dictionary<string, string> declaredCommandProps,
        bool contextLoadedNullable,
        out string? refusal,
        out string? noopResult,
        out string? mappingsType,
        out string? mappingsNamespace,
        out bool nullableContextNoopSupported)
    {
        refusal = null;
        noopResult = null;
        mappingsType = null;
        mappingsNamespace = null;
        nullableContextNoopSupported = false;
        variable = SyncNaming.EscapeIdentifier(variable);

        var mappings = MappingsOf(useCaseFolder, moduleFolder, segment, stem, resultName);
        if (mappings is not null)
        {
            var mappingArguments = new List<string>();
            var mappingNoopArguments = new List<string>();
            var mappingBinds = true;
            var allNullableForNoop = true;

            foreach (var parameter in mappings.Parameters)
            {
                if (string.Equals(parameter.TypeName, "CancellationToken", StringComparison.Ordinal))
                {
                    mappingArguments.Add("cancellationToken");
                    mappingNoopArguments.Add("cancellationToken");
                }
                else if (string.Equals(parameter.TypeName, messageName, StringComparison.Ordinal)
                    || string.Equals(parameter.Name, "command", StringComparison.OrdinalIgnoreCase))
                {
                    mappingArguments.Add("command");
                    mappingNoopArguments.Add("command");
                }
                else if (context is not null
                    && (string.Equals(parameter.TypeName, context.TypeName, StringComparison.Ordinal)
                        || string.Equals(parameter.Name, "context", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(parameter.Name, "loaded", StringComparison.OrdinalIgnoreCase)))
                {
                    mappingArguments.Add("_context.Value");
                    mappingNoopArguments.Add("_context.Value");
                }
                else if (parsedTypeName is { Length: > 0 }
                    && (string.Equals(parameter.TypeName, parsedTypeName, StringComparison.Ordinal)
                        || string.Equals(parameter.Name, "parsed", StringComparison.OrdinalIgnoreCase)))
                {
                    mappingArguments.Add("_parsed.Value");
                    mappingNoopArguments.Add("_parsed.Value");
                }
                else if (clockExpression is not null && parameter.TypeName is "DateTimeOffset" or "DateTime")
                {
                    mappingArguments.Add(clockExpression);
                    mappingNoopArguments.Add(clockExpression);
                }
                else if (outcomeType is not null
                    && (string.Equals(parameter.TypeName, NormalizeType(outcomeType), StringComparison.Ordinal)
                        || string.Equals(parameter.Name, "outcome", StringComparison.OrdinalIgnoreCase)))
                {
                    mappingArguments.Add("outcome");
                    mappingNoopArguments.Add(parameter.Nullable ? "null" : "null!");
                    if (!parameter.Nullable)
                    {
                        allNullableForNoop = false;
                    }
                }
                else if (string.Equals(parameter.TypeName, aggregatePascal, StringComparison.Ordinal)
                    || string.Equals(parameter.Name, variable.TrimStart('@'), StringComparison.OrdinalIgnoreCase))
                {
                    mappingArguments.Add(variable);
                    mappingNoopArguments.Add(parameter.Nullable ? "null" : "null!");
                    if (!parameter.Nullable)
                    {
                        allNullableForNoop = false;
                    }
                }
                else
                {
                    mappingBinds = false;
                    break;
                }
            }

            if (mappingBinds)
            {
                mappingsType = mappings.TypeName;
                mappingsNamespace = mappings.NamespaceName.Length > 0 ? mappings.NamespaceName : null;
                nullableContextNoopSupported = contextLoadedNullable && allNullableForNoop;
                noopResult = $"{mappings.TypeName}.{mappings.MethodName}({string.Join(", ", mappingNoopArguments)})";
                return $"{mappings.TypeName}.{mappings.MethodName}({string.Join(", ", mappingArguments)})";
            }
        }

        var emptyResult = UseCaseMessagesRenderer.DeclaresOutputsNone(record)
            || HasEmptyHandWrittenResult(useCaseFolder, moduleFolder, segment, stem, resultName);

        if (emptyResult)
        {
            nullableContextNoopSupported = contextLoadedNullable;
            noopResult = $"new {resultName}()";
            return noopResult;
        }

        var outputs = UseCaseMessagesRenderer.ResultFieldsOf(record, "command", resultName, aggregateName);
        var inputFields = UseCaseMessagesRenderer.InputFieldsOf(record, messageName);
        var dataProperties = new Dictionary<string, (string BaseType, bool Nullable)>(StringComparer.Ordinal);

        foreach (var entry in aggregate.Objects(RecordFields.Data))
        {
            var name = SyncPlan.EntryText(entry, RecordFields.Name);
            var type = SyncPlan.EntryText(entry, RecordFields.Type);

            if (name.Length > 0 && type.Length > 0 && AggregateDataTypeOf(entry, type) is { } dataType)
            {
                var nullable = entry.TryGetProperty(RecordFields.Required, out var requiredFlag)
                    && requiredFlag.ValueKind == JsonValueKind.False;
                dataProperties.TryAdd(ScaffoldNaming.PropertyName(name), (dataType, nullable));
            }
        }

        var partFields = new Dictionary<string, (string Expression, string BaseType, bool Nullable)>(StringComparer.Ordinal);

        foreach (var entry in aggregate.Objects(RecordFields.Parts))
        {
            var name = SyncPlan.EntryText(entry, RecordFields.Name);
            var type = SyncPlan.EntryText(entry, RecordFields.Type);

            if (name.Length > 0 && type.Length > 0 && AggregateDataTypeOf(entry, type) is { } partType)
            {
                var nullable = entry.TryGetProperty(RecordFields.Required, out var requiredFlag)
                    && requiredFlag.ValueKind == JsonValueKind.False;
                dataProperties.TryAdd(ScaffoldNaming.PropertyName(name), (partType, nullable));
            }

            if (name.Length > 0
                && entry.TryGetProperty(RecordFields.Fields, out var fields)
                && fields.ValueKind == JsonValueKind.Array)
            {
                var partProperty = ScaffoldNaming.PropertyName(name);
                foreach (var field in fields.EnumerateArray())
                {
                    var fieldName = SyncPlan.EntryText(field, RecordFields.Name);
                    var fieldType = SyncPlan.EntryText(field, RecordFields.Type);
                    if (fieldName.Length > 0 && fieldType.Length > 0 && AggregateDataTypeOf(field, fieldType) is { } nestedType)
                    {
                        var fieldProperty = ScaffoldNaming.PropertyName(fieldName);
                        var nestedNullable = field.TryGetProperty(RecordFields.Required, out var fieldRequired)
                            && fieldRequired.ValueKind == JsonValueKind.False;
                        partFields.TryAdd(fieldProperty, ($"{variable}.{partProperty}.{fieldProperty}", nestedType, nestedNullable));
                    }
                }
            }
        }

        foreach (var (declaredProp, declaredShape) in DeclaredPropertiesOfType(aggregatePascal, sharedRoots))
        {
            if (declaredProp is not ("Id" or "State"))
            {
                dataProperties[declaredProp] = declaredShape;
            }
        }

        var outcomeProperties = outcomeType is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : PropertiesOfType(NormalizeType(outcomeType), sharedRoots);

        var expressions = new List<string>();
        var noopExpressions = new List<string>();
        var allOutputsAllowNullNoop = true;

        foreach (var output in outputs)
        {
            var property = ScaffoldNaming.PropertyName(output.Name);
            var outputAllowsNull = output.CSharpType.EndsWith('?');
            var identifiesWrittenAggregate = SyncNaming.TrySplitAggregateIdentifies(output.Identifies, out var idModule, out var identified)
                && string.Equals(identified, aggregateName, StringComparison.Ordinal)
                && (idModule is null || string.Equals(idModule, module, StringComparison.Ordinal));
            var matchesWrittenIdByName = output.Identifies is null
                && (string.Equals(property, aggregatePascal + "Id", StringComparison.Ordinal)
                    || string.Equals(property, "Id", StringComparison.Ordinal))
                && (string.Equals(output.CSharpType.TrimEnd('?'), aggregatePascal + "Id", StringComparison.Ordinal)
                    || string.Equals(output.CSharpType.TrimEnd('?'), "Guid", StringComparison.Ordinal));

            if (output.From is { Length: > 0 } outputFrom)
            {
                var fromExpression = ResolveOutputTransform(
                    outputFrom,
                    variable,
                    aggregatePascal,
                    output.CSharpType,
                    clockExpression,
                    outcomeType,
                    inputFields.Select(field => ScaffoldNaming.PropertyName(field.Name)).ToList(),
                    context,
                    sharedRoots,
                    out var fromAmbient);

                if (fromExpression is null)
                {
                    refusal = $"Use case '{record.Id}' output '{output.Name}' declares from '{output.From}' outside the closed transforms (aggregate, outcome, input, context, actor, tenant, now, enum, literal); command-handlers cannot map it without a hand-written mappings companion.";
                    return null;
                }

                expressions.Add(fromExpression);

                if (fromAmbient)
                {
                    noopExpressions.Add(fromExpression);
                }
                else
                {
                    noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                    if (!outputAllowsNull)
                    {
                        allOutputsAllowNullNoop = false;
                    }
                }

                continue;
            }

            if (identifiesWrittenAggregate || matchesWrittenIdByName)
            {
                if (string.Equals(output.CSharpType.TrimEnd('?'), "Guid", StringComparison.Ordinal))
                {
                    expressions.Add($"{variable}.Id.Value");
                    noopExpressions.Add(outputAllowsNull ? "null" : loaderProperty is not null ? $"command.{loaderProperty}.Value" : "default!");
                }
                else
                {
                    expressions.Add($"{variable}.Id");
                    noopExpressions.Add(outputAllowsNull ? "null" : loaderProperty is not null ? $"command.{loaderProperty}" : "default!");
                }

                if (!outputAllowsNull && loaderProperty is null)
                {
                    allOutputsAllowNullNoop = false;
                }

                continue;
            }

            if (string.Equals(property, "StateCode", StringComparison.Ordinal)
                || string.Equals(property, "State", StringComparison.Ordinal))
            {
                if (string.Equals(output.CSharpType.TrimEnd('?'), "string", StringComparison.Ordinal))
                {
                    expressions.Add($"{variable}.State.Code");
                    noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                    if (!outputAllowsNull)
                    {
                        allOutputsAllowNullNoop = false;
                    }

                    continue;
                }

                if (output.CSharpType.TrimEnd('?').EndsWith("State", StringComparison.Ordinal))
                {
                    expressions.Add($"{variable}.State");
                    noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                    if (!outputAllowsNull)
                    {
                        allOutputsAllowNullNoop = false;
                    }

                    continue;
                }
            }

            if (dataProperties.TryGetValue(property, out var dataField)
                && string.Equals(dataField.BaseType, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal)
                && (!dataField.Nullable || output.CSharpType.EndsWith('?')))
            {
                expressions.Add($"{variable}.{property}");
                noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                if (!outputAllowsNull)
                {
                    allOutputsAllowNullNoop = false;
                }

                continue;
            }

            if (partFields.TryGetValue(property, out var partField)
                && string.Equals(partField.BaseType, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal)
                && (!partField.Nullable || output.CSharpType.EndsWith('?')))
            {
                expressions.Add(partField.Expression);
                noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                if (!outputAllowsNull)
                {
                    allOutputsAllowNullNoop = false;
                }

                continue;
            }

            if (dataProperties.TryGetValue(property, out var unwrapField))
            {
                var unwrapMember = ValueMemberOf(unwrapField.BaseType, sharedRoots);
                if (unwrapMember is not null
                    && string.Equals(unwrapMember.Value.Type, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal)
                    && (!unwrapField.Nullable || output.CSharpType.EndsWith('?')))
                {
                    expressions.Add(unwrapField.Nullable
                        ? $"{variable}.{property}?.{unwrapMember.Value.Member}"
                        : $"{variable}.{property}.{unwrapMember.Value.Member}");
                    noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                    if (!outputAllowsNull)
                    {
                        allOutputsAllowNullNoop = false;
                    }

                    continue;
                }
            }

            if (outcomeType is not null)
            {
                var outcomeSimple = NormalizeType(outcomeType);
                if (IsScalarType(outcomeSimple)
                    && (outputs.Count == 1 || string.Equals(property, "Outcome", StringComparison.Ordinal))
                    && string.Equals(outcomeSimple, output.CSharpType.TrimEnd('?'), StringComparison.OrdinalIgnoreCase))
                {
                    var isBoolOutcome = outcomeSimple is "bool" or "Boolean";
                    expressions.Add("outcome");
                    noopExpressions.Add(isBoolOutcome ? "false" : (outputAllowsNull ? "null" : "default!"));
                    if (!outputAllowsNull && !isBoolOutcome)
                    {
                        allOutputsAllowNullNoop = false;
                    }

                    continue;
                }

                if (outcomeProperties.TryGetValue(property, out var outcomeFieldType)
                    && string.Equals(outcomeFieldType, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal))
                {
                    expressions.Add($"outcome.{property}");
                    noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                    if (!outputAllowsNull)
                    {
                        allOutputsAllowNullNoop = false;
                    }

                    continue;
                }

                var outcomeMember = ValueMemberOf(outcomeSimple, sharedRoots);
                if (outputs.Count == 1
                    && outcomeMember is not null
                    && string.Equals(outcomeMember.Value.Type, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal))
                {
                    expressions.Add($"outcome.{outcomeMember.Value.Member}");
                    noopExpressions.Add(outputAllowsNull ? "null" : "default!");
                    if (!outputAllowsNull)
                    {
                        allOutputsAllowNullNoop = false;
                    }

                    continue;
                }
            }

            var commandField = inputFields.FirstOrDefault(field =>
                string.Equals(ScaffoldNaming.PropertyName(field.Name), property, StringComparison.Ordinal)
                && string.Equals(field.CSharpType, output.CSharpType, StringComparison.Ordinal));

            if (commandField is not null)
            {
                expressions.Add($"command.{property}");
                noopExpressions.Add($"command.{property}");
                continue;
            }

            var commandByName = inputFields.FirstOrDefault(field =>
                string.Equals(ScaffoldNaming.PropertyName(field.Name), property, StringComparison.Ordinal));

            if (commandByName is not null)
            {
                var commandMember = ValueMemberOf(NormalizeType(commandByName.CSharpType), sharedRoots);
                if (commandMember is not null
                    && string.Equals(commandMember.Value.Type, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal))
                {
                    expressions.Add($"command.{property}.{commandMember.Value.Member}");
                    noopExpressions.Add($"command.{property}.{commandMember.Value.Member}");
                    continue;
                }
            }

            if (declaredCommandProps.TryGetValue(property, out var declaredCmdPropType)
                && string.Equals(declaredCmdPropType, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal))
            {
                expressions.Add($"command.{property}");
                noopExpressions.Add($"command.{property}");
                continue;
            }

            if (context is not null)
            {
                var contextField = context.Properties.FirstOrDefault(prop =>
                    string.Equals(prop.Name, property, StringComparison.Ordinal)
                    && string.Equals(prop.BaseType, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal)
                    && (!prop.Nullable || output.CSharpType.EndsWith('?')));
                if (contextField.Name is { Length: > 0 })
                {
                    expressions.Add($"_context.Value.{contextField.Name}");
                    noopExpressions.Add($"_context.Value.{contextField.Name}");
                    continue;
                }
            }

            if (IsClockName(property, inputFields.Any(f => string.Equals(ScaffoldNaming.PropertyName(f.Name), property, StringComparison.Ordinal)))
                && clockExpression is not null
                && output.CSharpType.TrimEnd('?') is "DateTimeOffset" or "DateTime")
            {
                expressions.Add(clockExpression);
                noopExpressions.Add(clockExpression);
                continue;
            }

            refusal = $"Use case '{record.Id}' output '{output.Name}' falls outside the closed result mapping; map it from the aggregate identity, state code, a typed aggregate data or part field, a value member, the act outcome, the clock, or a same-name same-type command input.";
            return null;
        }

        if (expressions.Count == 0)
        {
            nullableContextNoopSupported = contextLoadedNullable;
            noopResult = $"new {resultName}()";
            return noopResult;
        }

        nullableContextNoopSupported = contextLoadedNullable && allOutputsAllowNullNoop;
        noopResult = ResultExpression(resultName, outputs, noopExpressions, recordStyle);
        return ResultExpression(resultName, outputs, expressions, recordStyle);
    }

    /// <summary>Reads the PascalCase property and primary-constructor parameter types of one C# type across the shared roots.</summary>
    /// <param name="typeName">The simple C# type name to inspect.</param>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <returns>The normalized property types keyed by PascalCase property name.</returns>
    private static Dictionary<string, string> PropertiesOfType(string typeName, IReadOnlyList<SyntaxNode> sharedRoots)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var root in sharedRoots)
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (declaration.ParameterList is not null)
                {
                    foreach (var parameter in declaration.ParameterList.Parameters)
                    {
                        result.TryAdd(
                            Naming.Pascal(parameter.Identifier.ValueText),
                            NormalizeType(parameter.Type?.ToString() ?? ""));
                    }
                }

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    result.TryAdd(property.Identifier.ValueText, NormalizeType(property.Type.ToString()));
                }
            }
        }

        return result;
    }

    /// <summary>Reads the PascalCase property and primary-constructor parameter base types and nullability flags of one C# type across the shared roots.</summary>
    /// <param name="typeName">The simple C# type name to inspect.</param>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <returns>The normalized base types and nullability flags keyed by PascalCase property name.</returns>
    private static Dictionary<string, (string BaseType, bool Nullable)> DeclaredPropertiesOfType(string typeName, IReadOnlyList<SyntaxNode> sharedRoots)
    {
        var result = new Dictionary<string, (string BaseType, bool Nullable)>(StringComparer.Ordinal);
        foreach (var root in sharedRoots)
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (declaration.ParameterList is not null)
                {
                    foreach (var parameter in declaration.ParameterList.Parameters)
                    {
                        var rawType = parameter.Type?.ToString() ?? "";
                        result.TryAdd(
                            Naming.Pascal(parameter.Identifier.ValueText),
                            (NormalizeType(rawType), parameter.Type is NullableTypeSyntax || rawType.TrimEnd().EndsWith('?')));
                    }
                }

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    var rawType = property.Type.ToString();
                    result.TryAdd(
                        property.Identifier.ValueText,
                        (NormalizeType(rawType), property.Type is NullableTypeSyntax || rawType.TrimEnd().EndsWith('?')));
                }
            }
        }

        return result;
    }

    /// <summary>Finds a <c>Value</c> or <c>Code</c> scalar member on a value object or closed-set hierarchy type.</summary>
    /// <param name="typeName">The simple C# type name to inspect.</param>
    /// <param name="sharedRoots">The parsed Domain, Contracts, and Kernel syntax roots.</param>
    /// <returns>The member name and normalized scalar type, or null when none exists.</returns>
    private static (string Member, string Type)? ValueMemberOf(string typeName, IReadOnlyList<SyntaxNode> sharedRoots)
    {
        var simple = NormalizeType(typeName);
        if (simple.Length == 0 || simple.Contains('<') || simple.Contains('['))
        {
            return null;
        }

        var candidates = new List<(string Member, string Type)>();
        foreach (var root in sharedRoots)
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, simple, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (declaration.ParameterList is not null)
                {
                    foreach (var parameter in declaration.ParameterList.Parameters)
                    {
                        candidates.Add((parameter.Identifier.ValueText, NormalizeType(parameter.Type?.ToString() ?? "")));
                    }
                }

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    candidates.Add((property.Identifier.ValueText, NormalizeType(property.Type.ToString())));
                }
            }
        }

        foreach (var preferred in new[] { "Value", "Code" })
        {
            foreach (var candidate in candidates)
            {
                if (string.Equals(candidate.Member, preferred, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    /// <summary>Whether one simple type name is a scalar the outcome itself carries.</summary>
    /// <param name="typeName">The simple type name under test.</param>
    /// <returns>True for text, numeric, boolean, identity and timestamp scalars.</returns>
    private static bool IsScalarType(string typeName) =>
        NormalizeType(typeName) is "string" or "int" or "long" or "short" or "bool" or "Boolean"
            or "Guid" or "DateTimeOffset" or "DateTime" or "double" or "decimal" or "float";

    /// <summary>The <c>ToResult</c> projection method declared on a <c>{Stem}Mappings</c> companion class.</summary>
    /// <param name="TypeName">The mappings companion simple type name.</param>
    /// <param name="NamespaceName">The namespace declaring the mappings companion.</param>
    /// <param name="MethodName">The result projection method name.</param>
    /// <param name="Parameters">The projection method parameters with simple type name, identifier, and nullability.</param>
    private sealed record MappingsSpec(
        string TypeName,
        string NamespaceName,
        string MethodName,
        IReadOnlyList<(string TypeName, string Name, bool Nullable)> Parameters);

    /// <summary>One static builder method declared on a <c>{Stem}Mappings</c> companion class for constructing a Domain act argument.</summary>
    /// <param name="MethodName">The static builder method name.</param>
    /// <param name="ReturnType">The simple return type name constructed by the method.</param>
    /// <param name="Parameters">The builder method parameter simple type names and identifiers.</param>
    private sealed record CompanionBuilderMethod(
        string MethodName,
        string ReturnType,
        IReadOnlyList<(string TypeName, string Name)> Parameters);

    /// <summary>The argument-builder methods declared on a <c>{Stem}Mappings</c> companion class.</summary>
    /// <param name="TypeName">The mappings companion simple type name.</param>
    /// <param name="NamespaceName">The namespace declaring the mappings companion.</param>
    /// <param name="Builders">The non-private static builder methods excluding <c>ToResult</c>.</param>
    private sealed record MappingsCompanionSpec(
        string TypeName,
        string NamespaceName,
        IReadOnlyList<CompanionBuilderMethod> Builders);

    /// <summary>Reads the static argument-builder methods declared on a <c>{Stem}Mappings</c> companion class when present.</summary>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use-case stem.</param>
    /// <returns>The companion builder specification, or null when no companion file exists.</returns>
    private static MappingsCompanionSpec? MappingsCompanionOf(string useCaseFolder, string moduleFolder, string segment, string stem)
    {
        var typeName = stem + "Mappings";
        string[] candidates =
        [
            Path.Combine(useCaseFolder, typeName + ".cs"),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(SyncPlan.ResolveContractsFolder(moduleFolder), segment, stem), typeName + ".cs"),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem), typeName + ".cs"),
        ];

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate) || SyncPlan.IsDeletedPath(candidate))
            {
                continue;
            }

            string text;
            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, typeName, StringComparison.OrdinalIgnoreCase));
            if (declaration is null)
            {
                continue;
            }

            var builders = new List<CompanionBuilderMethod>();
            foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                if (!method.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword))
                    || method.Modifiers.Any(m => m.IsKind(SyntaxKind.PrivateKeyword))
                    || string.Equals(method.Identifier.ValueText, "ToResult", StringComparison.Ordinal))
                {
                    continue;
                }

                var (retType, isAsync) = UnwrappedReturnOf(method.ReturnType);
                if (isAsync || retType is not { Length: > 0 } || retType is "void" or "bool" or "Boolean")
                {
                    continue;
                }

                var parameters = method.ParameterList.Parameters
                    .Select(p => (TypeName: SimpleNameOf(p.Type), Name: p.Identifier.ValueText))
                    .ToList();
                builders.Add(new CompanionBuilderMethod(method.Identifier.ValueText, retType, parameters));
            }

            return new MappingsCompanionSpec(declaration.Identifier.ValueText, NamespaceOf(root), builders);
        }

        return null;
    }

    /// <summary>Reads the <c>ToResult</c> result-projection method declared on a <c>{Stem}Mappings</c> companion class when present.</summary>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use-case stem.</param>
    /// <param name="resultName">The expected command result type name.</param>
    /// <returns>The resolved result-mappings specification, or null when no matching method exists.</returns>
    private static MappingsSpec? MappingsOf(string useCaseFolder, string moduleFolder, string segment, string stem, string resultName)
    {
        var typeName = stem + "Mappings";
        string[] candidates =
        [
            Path.Combine(useCaseFolder, typeName + ".cs"),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(SyncPlan.ResolveContractsFolder(moduleFolder), segment, stem), typeName + ".cs"),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem), typeName + ".cs"),
        ];

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate) || SyncPlan.IsDeletedPath(candidate))
            {
                continue;
            }

            string text;
            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, typeName, StringComparison.OrdinalIgnoreCase));
            if (declaration is null)
            {
                continue;
            }

            var staticMethods = declaration.Members
                .OfType<MethodDeclarationSyntax>()
                .Where(m => m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.StaticKeyword))
                    && !m.Modifiers.Any(mod => mod.IsKind(SyntaxKind.PrivateKeyword)))
                .ToList();

            var method = staticMethods.FirstOrDefault(candidateMethod =>
                string.Equals(candidateMethod.Identifier.ValueText, "ToResult", StringComparison.Ordinal));
            if (method is null)
            {
                var matchingReturn = staticMethods
                    .Where(m =>
                    {
                        var (ret, isAsync) = UnwrappedReturnOf(m.ReturnType);
                        return !isAsync && string.Equals(ret, resultName, StringComparison.Ordinal);
                    })
                    .ToList();
                if (matchingReturn.Count == 1)
                {
                    method = matchingReturn[0];
                }
            }

            if (method is null)
            {
                continue;
            }

            var parameters = method.ParameterList.Parameters
                .Select(parameter => (
                    TypeName: SimpleNameOf(parameter.Type),
                    Name: parameter.Identifier.ValueText,
                    Nullable: parameter.Type is NullableTypeSyntax || (parameter.Type?.ToString().TrimEnd().EndsWith('?') ?? false)))
                .ToList();
            return new MappingsSpec(declaration.Identifier.ValueText, NamespaceOf(root), method.Identifier.ValueText, parameters);
        }

        return null;
    }

    /// <summary>Whether a hand-written result file declares the command result type with zero constructor parameters and zero public properties.</summary>
    /// <param name="useCaseFolder">The Application use-case folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="resultName">The result type name.</param>
    /// <returns>True when a hand-written result type exists and carries no fields; otherwise false.</returns>
    private static bool HasEmptyHandWrittenResult(
        string useCaseFolder,
        string moduleFolder,
        string segment,
        string stem,
        string resultName)
    {
        var fileName = resultName + ".cs";
        string[] candidates =
        [
            Path.Combine(useCaseFolder, "Outputs", fileName),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(SyncPlan.ResolveContractsFolder(moduleFolder), segment, stem, "Outputs"), fileName),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem, "Outputs"), fileName),
        ];

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate) || SyncPlan.IsDeletedPath(candidate))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, resultName, StringComparison.OrdinalIgnoreCase));

            if (declaration is null)
            {
                continue;
            }

            var hasParams = declaration.ParameterList is { Parameters.Count: > 0 };
            var hasSettableProperties = declaration.Members
                .OfType<PropertyDeclarationSyntax>()
                .Any(property => property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                    && property.AccessorList is { Accessors: var accessors }
                    && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration)));

            return !hasParams && !hasSettableProperties;
        }

        return false;
    }

    /// <summary>The non-nullable C# type of one scalar, typed-identity, or scalar-list <c>aggregate.data[]</c> entry, or null for nested objects and row lists.</summary>
    /// <param name="entry">The <c>aggregate.data[]</c> JSON element.</param>
    /// <param name="type">The declared record field type.</param>
    /// <returns>The non-nullable C# type text matching <see cref="UseCaseMessagesRenderer" />, or null when nested.</returns>
    private static string? AggregateDataTypeOf(JsonElement entry, string type)
    {
        if (type == "object")
        {
            return null;
        }

        if (type == "id")
        {
            var identifies = SyncPlan.EntryText(entry, RecordFields.Identifies);
            return ScaffoldNaming.IdType(identifies.Length > 0 ? identifies : null);
        }

        if (type == "list")
        {
            if (entry.TryGetProperty(RecordFields.Items, out var items) && items.ValueKind == JsonValueKind.Object)
            {
                if (items.TryGetProperty(RecordFields.Fields, out _))
                {
                    return null;
                }

                var itemType = SyncPlan.EntryText(items, RecordFields.Type);
                var scalar = itemType == "id"
                    ? ScaffoldNaming.IdType(SyncPlan.EntryText(items, RecordFields.Identifies) is { Length: > 0 } itemId ? itemId : null)
                    : ScaffoldNaming.FieldType(itemType.Length > 0 ? itemType : "text", true);
                return ScaffoldNaming.FieldType("list", true, scalar);
            }

            return ScaffoldNaming.FieldType("list", true, "string");
        }

        return ScaffoldNaming.FieldType(type, true);
    }

    /// <summary>The result construction matching the declared record style: init assignments only for an explicit <c>init-properties</c> style, otherwise positional arguments matching the explicit-constructor sealed class the messages renderer generates.</summary>
    /// <param name="resultName">The result type name.</param>
    /// <param name="outputs">The declared result fields in record order.</param>
    /// <param name="expressions">The mapped value expression of each output, in record order.</param>
    /// <param name="recordStyle">The declared result record style, or null when none is stated, which constructs positionally.</param>
    /// <returns>The result construction expression.</returns>
    private static string ResultExpression(
        string resultName,
        List<UseCaseMessagesRenderer.MessageField> outputs,
        List<string> expressions,
        string? recordStyle)
    {
        var initProperties = string.Equals(recordStyle, "init-properties", StringComparison.Ordinal);

        if (initProperties)
        {
            var assignments = outputs
                .Select((output, index) => $"{ScaffoldNaming.PropertyName(output.Name)} = {expressions[index]}");

            return $"new {resultName} {{ {string.Join(", ", assignments)} }}";
        }

        return $"new {resultName}({string.Join(", ", expressions)})";
    }

    /// <summary>The C# type one input carries on the command message, with identities as typed identifiers.</summary>
    /// <param name="input">The input to type.</param>
    /// <returns>The command property type text.</returns>
    private static string InputTypeOf(ScaffoldPlan.ScaffoldInput input)
    {
        if (input.Type == "id")
        {
            var id = ScaffoldNaming.IdType(input.Identifies);

            return input.Required ? id : id + "?";
        }

        if (input.Type == "list")
        {
            var item = ScaffoldNaming.FieldType(input.ScalarItem ?? "string", true);

            return ScaffoldNaming.FieldType("list", input.Required, item);
        }

        return ScaffoldNaming.FieldType(input.Type, input.Required);
    }

    /// <summary>The simple type name of one declared parameter or field type text: the last dotted segment without a nullable suffix.</summary>
    /// <param name="typeText">The type text as written.</param>
    /// <returns>The simple type name.</returns>
    private static string NormalizeType(string typeText)
    {
        var trimmed = typeText.Trim().TrimEnd('?');
        var alias = trimmed.LastIndexOf("::", StringComparison.Ordinal);
        var unqualified = alias >= 0 ? trimmed[(alias + 2)..] : trimmed;
        var dot = unqualified.LastIndexOf('.');

        return dot >= 0 ? unqualified[(dot + 1)..] : unqualified;
    }

    /// <summary>Whether the command declares an inline effect, whose pre-commit send keeps the handler hand-written.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when one effect entry times inline.</returns>
    private static bool HasInlineEffect(Record record) =>
        record.Objects(RecordFields.Effects)
            .Any(entry => string.Equals(SyncPlan.EntryText(entry, RecordFields.Timing), "inline", StringComparison.Ordinal));

    /// <summary>The handler class summary: the first step statement, else the record title, with a closing full stop.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>The summary text.</returns>
    private static string SummaryOf(Record record)
    {
        var text = record.Objects("steps")
            .Select(step => SyncPlan.EntryText(step, "statement"))
            .FirstOrDefault(statement => statement.Length > 0)
            ?? (record.Title.Length > 0 ? record.Title : record.Id);

        return text.EndsWith('.') ? text : text + ".";
    }

    /// <summary>The hand-written facts of one use-case folder: generation suppression and parser presence.</summary>
    /// <param name="Suppressed">Whether generation is silently suppressed by a hand-written handler.</param>
    /// <param name="HasParser">Whether a type in the subtree implements the message parser contract for this command.</param>
    /// <param name="SuppressorPath">The absolute path of the first hand-written file suppressing generation, or null.</param>
    /// <param name="SuppressionTrigger">The first suppression trigger: <c>non-partial-type</c>, <c>interface-impl</c> or <c>method-decl</c>, or null.</param>
    /// <param name="ParserParsedType">The parsed message type the parser produces, or null.</param>
    /// <param name="ParserNamespace">The namespace declaring the parsed message type, or null.</param>
    /// <param name="ParserProperties">The PascalCase property names of the parsed type, or null when the declaration was not read.</param>
    /// <param name="PreservationReason">The reason a hand-written command handler must be preserved during adoption, or null.</param>
    private sealed record FolderInspection(
        bool Suppressed,
        bool HasParser,
        string? SuppressorPath = null,
        string? SuppressionTrigger = null,
        string? ParserParsedType = null,
        string? ParserNamespace = null,
        IReadOnlyList<string>? ParserProperties = null,
        string? PreservationReason = null);

    /// <summary>Inspects the non-generated C# files of one command use-case folder for hand-written handlers, partial hooks, and parsers.</summary>
    /// <param name="folder">The command use-case Application folder.</param>
    /// <param name="messageName">The command message type name.</param>
    /// <returns>The folder inspection outcome.</returns>
    private static FolderInspection InspectUseCaseFolder(string folder, string messageName)
    {
        var suppressed = false;
        var hasParser = false;
        string? suppressorPath = null;
        string? suppressionTrigger = null;
        string? parserParsedType = null;
        string? parserNamespace = null;
        string? preservationReason = null;
        var entries = CSharpRootEntriesOf(folder, includeGenerated: false);

        foreach (var entry in entries)
        {
            var root = entry.Root;
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                var isHandlerForMessage = string.Equals(declaration.Identifier.ValueText, SyncNaming.AppendSuffixOnce(messageName, "Handler"), StringComparison.OrdinalIgnoreCase);

                if (declaration.BaseList is not null)
                {
                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        var simple = SimpleNameOf(baseType.Type);

                        if (ParserTypeNames.Contains(simple)
                            && GenericNameOf(baseType.Type) is { } parserGeneric
                            && ParserMatches(parserGeneric, messageName, out var parsedType))
                        {
                            hasParser = true;
                            parserParsedType ??= parsedType;
                            parserNamespace ??= NamespaceOf(root);
                        }

                        if (string.Equals(simple, "ICommandHandler", StringComparison.Ordinal)
                            && GenericNameOf(baseType.Type) is { } generic
                            && generic.TypeArgumentList.Arguments.FirstOrDefault() is { } commandArgument
                            && string.Equals(SimpleNameOf(commandArgument), messageName, StringComparison.OrdinalIgnoreCase))
                        {
                            isHandlerForMessage = true;
                            var isPartialHandler = isHandlerForMessage
                                && declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
                            var definesExecute = declaration.Members.OfType<MethodDeclarationSyntax>().Any(method =>
                                method.Identifier.ValueText == "ExecuteAsync"
                                && (method.Body is not null || method.ExpressionBody is not null));

                            if (isPartialHandler && definesExecute)
                            {
                                suppressed = true;
                                suppressorPath ??= entry.FilePath;
                                suppressionTrigger ??= "custom-execute";
                            }
                            else
                            {
                                suppressed = true;
                                suppressorPath ??= entry.FilePath;
                                suppressionTrigger ??= "interface-impl";
                            }
                        }
                    }
                }

                if (!isHandlerForMessage)
                {
                    continue;
                }

                if (!declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                {
                    suppressed = true;
                    suppressorPath ??= entry.FilePath;
                    suppressionTrigger ??= "non-partial-type";
                    InspectHandWrittenCommandSuppressor(declaration, ref preservationReason);
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    var hasBody = method.Body is not null || method.ExpressionBody is not null;
                    var parameterCount = method.ParameterList.Parameters.Count;

                    switch (method.Identifier.ValueText)
                    {
                        case "HandleAsync":
                            suppressed = true;
                            suppressorPath ??= entry.FilePath;
                            suppressionTrigger ??= "method-decl";
                            InspectHandWrittenCommandSuppressor(declaration, ref preservationReason);
                            break;
                        case "ExecuteAsync" when hasBody && parameterCount == 2:
                            suppressed = true;
                            suppressorPath ??= entry.FilePath;
                            suppressionTrigger ??= "custom-execute";
                            break;
                    }
                }
            }
        }

        IReadOnlyList<string>? parserProperties = null;
        if (hasParser && parserParsedType is { Length: > 0 } parsedName)
        {
            var properties = new List<string>();
            foreach (var entry in entries)
            {
                foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (!string.Equals(declaration.Identifier.ValueText, parsedName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (declaration.ParameterList is not null)
                    {
                        foreach (var parameter in declaration.ParameterList.Parameters)
                        {
                            properties.Add(Naming.Pascal(parameter.Identifier.ValueText));
                        }
                    }

                    foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                    {
                        properties.Add(property.Identifier.ValueText);
                    }
                }
            }

            parserProperties = properties;
            if (parserNamespace is not { Length: > 0 })
            {
                foreach (var entry in entries)
                {
                    var declares = entry.Root.DescendantNodes()
                        .OfType<TypeDeclarationSyntax>()
                        .Any(declaration => string.Equals(declaration.Identifier.ValueText, parsedName, StringComparison.OrdinalIgnoreCase));
                    if (declares)
                    {
                        parserNamespace = NamespaceOf(entry.Root);
                        break;
                    }
                }
            }
        }

        return new FolderInspection(
            suppressed,
            hasParser,
            suppressorPath,
            suppressionTrigger,
            parserParsedType,
            parserNamespace,
            parserProperties,
            preservationReason);
    }

    /// <summary>Inspects a hand-written command handler class to determine whether adoption must preserve custom collaborators, control flow, or specialized repository calls.</summary>
    /// <param name="suppressorType">The hand-written command handler type declaration.</param>
    /// <param name="preservationReason">Receives a preservation reason when the handler exceeds the generated pipeline shape.</param>
    private static void InspectHandWrittenCommandSuppressor(TypeDeclarationSyntax suppressorType, ref string? preservationReason)
    {
        var ctorParams = new List<ParameterSyntax>();
        if (suppressorType.ParameterList is not null)
        {
            ctorParams.AddRange(suppressorType.ParameterList.Parameters);
        }

        foreach (var ctor in suppressorType.Members.OfType<ConstructorDeclarationSyntax>())
        {
            ctorParams.AddRange(ctor.ParameterList.Parameters);
        }

        var repoParamNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var param in ctorParams)
        {
            if (param.Type is null)
            {
                continue;
            }

            var depKind = SimpleNameOf(param.Type);
            if (depKind.Length == 0)
            {
                continue;
            }

            if (depKind.EndsWith("Repository", StringComparison.Ordinal))
            {
                repoParamNames.Add(param.Identifier.ValueText);
                repoParamNames.Add("_" + param.Identifier.ValueText);
                continue;
            }

            if (depKind is "IHandledClock" or "IClock" or "TimeProvider" or "IExecutionContext"
                or "IMessageContext" or "IParsedMessage" or "IAuditScope")
            {
                continue;
            }

            preservationReason ??= $"Hand-written command handler injects collaborator '{depKind}' outside the generated pipeline shape.";
            return;
        }

        var handleMethod = suppressorType.Members
            .OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => m.Identifier.ValueText == "HandleAsync");
        if (handleMethod is null || (handleMethod.Body is null && handleMethod.ExpressionBody is null))
        {
            return;
        }

        if (IsSoleThrowBody(handleMethod))
        {
            return;
        }

        if (handleMethod.DescendantNodes().OfType<TryStatementSyntax>().Any()
            || handleMethod.DescendantNodes().OfType<WhileStatementSyntax>().Any())
        {
            preservationReason ??= "Hand-written command handler performs custom control flow in HandleAsync.";
            return;
        }

        foreach (var invocation in handleMethod.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax access)
            {
                continue;
            }

            var receiverName = access.Expression switch
            {
                IdentifierNameSyntax id => id.Identifier.ValueText,
                MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } self => self.Name.Identifier.ValueText,
                _ => null,
            };

            if (receiverName is null || !repoParamNames.Contains(receiverName))
            {
                continue;
            }

            var repoMethod = access.Name.Identifier.ValueText;
            var standardRepoCall = repoMethod is "Store" or "Remove" or "GetByIdAsync" or "FindByIdAsync" or "ReadAsync" or "FindAsync"
                or "ListAsync" or "GetAllAsync" or "ListAllAsync" or "FindAllAsync" or "ListExpiredAsync"
                || (repoMethod.EndsWith("Async", StringComparison.Ordinal)
                    && (repoMethod.StartsWith("GetBy", StringComparison.Ordinal)
                        || repoMethod.StartsWith("FindBy", StringComparison.Ordinal)
                        || repoMethod.StartsWith("FindFor", StringComparison.Ordinal)
                        || repoMethod.StartsWith("ListBy", StringComparison.Ordinal)
                        || repoMethod.StartsWith("ListFor", StringComparison.Ordinal)));

            if (!standardRepoCall)
            {
                preservationReason ??= $"Hand-written command handler calls specialized repository method '{repoMethod}'.";
                return;
            }
        }
    }

    /// <summary>Whether one method body consists of a single throw and nothing else, so it carries no custom behavior to preserve.</summary>
    /// <param name="method">The method declaration to inspect.</param>
    /// <returns>True when the body is one throw statement or one throw expression.</returns>
    private static bool IsSoleThrowBody(MethodDeclarationSyntax method)
    {
        if (method.ExpressionBody is not null)
        {
            return method.ExpressionBody.Expression is ThrowExpressionSyntax;
        }

        return method.Body is not null
            && method.Body.Statements.Count == 1
            && method.Body.Statements[0] is ThrowStatementSyntax;
    }

    /// <summary>Whether one parser base type names this command message and yields its parsed type: two arguments name message then parsed type, one argument names the parsed type.</summary>
    /// <param name="generic">The parser base type syntax.</param>
    /// <param name="messageName">The command type name.</param>
    /// <param name="parsedType">The parsed type simple name when the parser matches.</param>
    /// <returns>True when the parser produces the parsed form of this command.</returns>
    private static bool ParserMatches(GenericNameSyntax generic, string messageName, out string parsedType)
    {
        var arguments = generic.TypeArgumentList.Arguments;
        if (arguments.Count == 2
            && string.Equals(SimpleNameOf(arguments[0]), messageName, StringComparison.OrdinalIgnoreCase))
        {
            parsedType = SimpleNameOf(arguments[1]);
            return parsedType.Length > 0;
        }

        if (arguments.Count == 1)
        {
            parsedType = SimpleNameOf(arguments[0]);
            return parsedType.Length > 0;
        }

        parsedType = "";
        return false;
    }

    /// <summary>The namespace a parsed C# root declares, or an empty string when it declares none.</summary>
    /// <param name="root">The syntax root.</param>
    /// <returns>The namespace name text.</returns>
    private static string NamespaceOf(SyntaxNode root) =>
        root.DescendantNodes()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .FirstOrDefault()?.Name.ToString() ?? "";

    /// <summary>The message context one command loads: its simple type name, declaring namespace, and declared properties.</summary>
    /// <param name="TypeName">The context type simple name.</param>
    /// <param name="NamespaceName">The namespace declaring the context type.</param>
    /// <param name="Properties">The PascalCase properties declared on the context type with base type and nullability.</param>
    private sealed record ContextSpec(
        string TypeName,
        string NamespaceName,
        IReadOnlyList<(string Name, string BaseType, bool Nullable)> Properties);

    /// <summary>Finds the context type loaded by the per-slice context loader in the use-case folder, the generated <c>{Stem}ContextLoader.generated.cs</c> or a hand-written loader, for this command or one of its implemented interfaces.</summary>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="useCaseFolder">The command use-case Application folder.</param>
    /// <param name="contractsFolder">The resolved module Contracts folder.</param>
    /// <param name="segment">The plural aggregate folder segment.</param>
    /// <param name="stem">The PascalCase use-case stem.</param>
    /// <param name="messageName">The command message type name.</param>
    /// <returns>The resolved command context specification, or null when no loader matches.</returns>
    private static ContextSpec? ContextOf(
        string moduleFolder,
        string useCaseFolder,
        string contractsFolder,
        string segment,
        string stem,
        string messageName)
    {
        var commandInterfaces = CommandInterfacesOf(moduleFolder, useCaseFolder, contractsFolder, segment, stem, messageName);
        var entries = new List<CSharpRootEntry>();
        entries.AddRange(CSharpRootEntriesOf(useCaseFolder, includeGenerated: true));

        string? matchedContextType = null;
        string? loaderNamespace = null;

        foreach (var entry in entries)
        {
            if (!Path.GetFileName(entry.FilePath).EndsWith("ContextLoader.cs", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(entry.FilePath).EndsWith("ContextLoader.generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax || declaration.BaseList is null)
                {
                    continue;
                }

                foreach (var baseType in declaration.BaseList.Types)
                {
                    var simple = SimpleNameOf(baseType.Type);
                    if ((string.Equals(simple, "ICommandContextLoader", StringComparison.Ordinal)
                            || string.Equals(simple, "IMessageContextLoader", StringComparison.Ordinal))
                        && GenericNameOf(baseType.Type) is { TypeArgumentList.Arguments.Count: 2 } generic)
                    {
                        var commandOrInterface = SimpleNameOf(generic.TypeArgumentList.Arguments[0]);
                        if (string.Equals(commandOrInterface, messageName, StringComparison.OrdinalIgnoreCase)
                            || commandInterfaces.Contains(commandOrInterface))
                        {
                            var contextType = SimpleNameOf(generic.TypeArgumentList.Arguments[1]);
                            if (contextType.Length > 0)
                            {
                                matchedContextType = contextType;
                                loaderNamespace = NamespaceOf(entry.Root);
                                break;
                            }
                        }
                    }
                }

                if (matchedContextType is not null)
                {
                    break;
                }
            }

            if (matchedContextType is not null)
            {
                break;
            }
        }

        if (matchedContextType is null)
        {
            return null;
        }

        var props = new List<(string Name, string BaseType, bool Nullable)>();
        var seenPropNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, matchedContextType, StringComparison.Ordinal))
                {
                    continue;
                }

                if (declaration.ParameterList is not null)
                {
                    foreach (var p in declaration.ParameterList.Parameters)
                    {
                        var propName = Naming.Pascal(p.Identifier.ValueText);
                        var rawType = p.Type?.ToString() ?? "";
                        if (seenPropNames.Add(propName))
                        {
                            props.Add((propName, NormalizeType(rawType), p.Type is NullableTypeSyntax || rawType.TrimEnd().EndsWith('?')));
                        }
                    }
                }

                foreach (var p in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    var rawType = p.Type.ToString();
                    if (seenPropNames.Add(p.Identifier.ValueText))
                    {
                        props.Add((p.Identifier.ValueText, NormalizeType(rawType), p.Type is NullableTypeSyntax || rawType.TrimEnd().EndsWith('?')));
                    }
                }
            }
        }

        return new ContextSpec(
            matchedContextType,
            ContextNamespaceOf(entries, matchedContextType) ?? loaderNamespace ?? "",
            props);
    }

    /// <summary>Reads the PascalCase property and primary-constructor parameter types declared on the C# command message type when present on disk.</summary>
    /// <param name="useCaseFolder">The command Application use-case folder.</param>
    /// <param name="contractsFolder">The resolved module Contracts folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use-case stem.</param>
    /// <param name="messageName">The command message type name.</param>
    /// <returns>The declared PascalCase property names mapped to normalized C# types.</returns>
    private static Dictionary<string, string> DeclaredMessagePropertiesOf(
        string useCaseFolder,
        string contractsFolder,
        string moduleFolder,
        string segment,
        string stem,
        string messageName)
    {
        var props = new Dictionary<string, string>(StringComparer.Ordinal);
        string[] folders =
        [
            Path.Combine(useCaseFolder, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(contractsFolder, segment, stem, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem, "Inputs"),
        ];

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in CSharpRootEntriesOf(folder, includeGenerated: true))
            {
                if (SyncPlan.IsDeletedPath(entry.FilePath))
                {
                    continue;
                }

                foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || !string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (declaration.ParameterList is not null)
                    {
                        foreach (var p in declaration.ParameterList.Parameters)
                        {
                            if (p.Type is not null)
                            {
                                props.TryAdd(Naming.Pascal(p.Identifier.ValueText), NormalizeType(p.Type.ToString()));
                            }
                        }
                    }

                    foreach (var p in declaration.Members.OfType<PropertyDeclarationSyntax>())
                    {
                        if (p.ExplicitInterfaceSpecifier is null)
                        {
                            props.TryAdd(p.Identifier.ValueText, NormalizeType(p.Type.ToString()));
                        }
                    }
                }
            }
        }

        return props;
    }

    /// <summary>The PascalCase properties the C# command message declares with a nullable type in its Inputs folders.</summary>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="contractsFolder">The resolved Contracts folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate folder segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="messageName">The command type name.</param>
    /// <returns>The declared nullable PascalCase property names.</returns>
    private static HashSet<string> DeclaredNullableMessagePropertiesOf(
        string useCaseFolder,
        string contractsFolder,
        string moduleFolder,
        string segment,
        string stem,
        string messageName)
    {
        var props = new HashSet<string>(StringComparer.Ordinal);
        string[] folders =
        [
            Path.Combine(useCaseFolder, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(contractsFolder, segment, stem, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem, "Inputs"),
        ];

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in CSharpRootEntriesOf(folder, includeGenerated: true))
            {
                if (SyncPlan.IsDeletedPath(entry.FilePath))
                {
                    continue;
                }

                foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || !string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (declaration.ParameterList is not null)
                    {
                        foreach (var p in declaration.ParameterList.Parameters)
                        {
                            if (p.Type is NullableTypeSyntax)
                            {
                                props.Add(Naming.Pascal(p.Identifier.ValueText));
                            }
                        }
                    }

                    foreach (var p in declaration.Members.OfType<PropertyDeclarationSyntax>())
                    {
                        if (p.ExplicitInterfaceSpecifier is null && p.Type is NullableTypeSyntax)
                        {
                            props.Add(p.Identifier.ValueText);
                        }
                    }
                }
            }
        }

        return props;
    }

    /// <summary>Whether one command property reads as nullable: the declared C# property type when the command message declares the property, otherwise the record input nullability.</summary>
    /// <param name="propertyName">The PascalCase command property name.</param>
    /// <param name="input">The record input bound to the property.</param>
    /// <param name="declaredProps">The PascalCase properties declared on the C# command message type.</param>
    /// <param name="nullableProps">The PascalCase properties the C# command message declares with a nullable type.</param>
    /// <returns>True when the command property is nullable.</returns>
    private static bool CommandPropertyIsNullable(
        string propertyName,
        ScaffoldPlan.ScaffoldInput input,
        IReadOnlyDictionary<string, string> declaredProps,
        IReadOnlySet<string> nullableProps) =>
        declaredProps.ContainsKey(propertyName)
            ? nullableProps.Contains(propertyName)
            : InputTypeOf(input).EndsWith('?');

    /// <summary>The command property load argument: the property itself, unwrapped through <c>.Value</c> when the property is nullable and the parameter is not.</summary>
    /// <param name="propertyName">The PascalCase command property name.</param>
    /// <param name="input">The record input bound to the property.</param>
    /// <param name="parameterType">The declared parameter type text, empty for the conventional identity loader.</param>
    /// <param name="declaredProps">The PascalCase properties declared on the C# command message type.</param>
    /// <param name="nullableProps">The PascalCase properties the C# command message declares with a nullable type.</param>
    /// <returns>The load argument expression.</returns>
    private static string LoaderArgumentOf(
        string propertyName,
        ScaffoldPlan.ScaffoldInput input,
        string parameterType,
        IReadOnlyDictionary<string, string> declaredProps,
        IReadOnlySet<string> nullableProps)
    {
        var expression = "command." + propertyName;
        var parameterNullable = parameterType.Trim().EndsWith('?');

        return !parameterNullable && CommandPropertyIsNullable(propertyName, input, declaredProps, nullableProps)
            ? expression + ".Value"
            : expression;
    }

    /// <summary>Whether the aggregate root type is declared in the Domain folder, hand-written or generated.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <returns>True when a type declaration names the aggregate root.</returns>
    private static bool AggregateTypeDeclared(string domainFolder, string aggregatePascal) =>
        CSharpRootsOf(domainFolder, includeGenerated: true).Any(root =>
            root.DescendantNodes().OfType<TypeDeclarationSyntax>()
                .Any(declaration => string.Equals(declaration.Identifier.ValueText, aggregatePascal, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The refusal reason when a hand-written result type declares no accessible constructor matching the mapped result construction, or null when the construction compiles against the declared constructors.</summary>
    /// <param name="recordId">The command use case identifier.</param>
    /// <param name="resultName">The result type name.</param>
    /// <param name="resultExpression">The mapped result construction expression.</param>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate folder segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <returns>The refusal reason, or null when no hand-written result type constrains the construction.</returns>
    private static string? HandWrittenResultRefusal(
        string recordId,
        string resultName,
        string resultExpression,
        string useCaseFolder,
        string moduleFolder,
        string segment,
        string stem)
    {
        int requiredArities;

        if (resultExpression.StartsWith($"new {resultName} {{", StringComparison.Ordinal))
        {
            requiredArities = 0;
        }
        else if (resultExpression.StartsWith($"new {resultName}(", StringComparison.Ordinal))
        {
            requiredArities = CountTopLevelArguments(resultExpression);
        }
        else
        {
            return null;
        }

        if (AccessibleResultConstructorArities(useCaseFolder, moduleFolder, segment, stem, resultName) is not { } arities
            || arities.Contains(requiredArities))
        {
            return null;
        }

        return $"Use case '{recordId}' hand-written '{resultName}' has no accessible constructor taking {requiredArities} argument(s) (accessible arities: {string.Join(", ", arities)}); command-handlers refuses to emit a result construction that does not compile against the hand-written result type.";
    }

    /// <summary>The argument count of one positional construction expression, counting only commas at the outermost call depth.</summary>
    /// <param name="expression">The construction expression text.</param>
    /// <returns>The top-level argument count, or zero for an empty argument list.</returns>
    private static int CountTopLevelArguments(string expression)
    {
        var open = expression.IndexOf('(');

        if (open < 0)
        {
            return 0;
        }

        var depth = 0;
        var commas = 0;
        var hasContent = false;
        var inString = false;
        var inChar = false;
        var escaped = false;

        for (var index = open; index < expression.Length; index++)
        {
            var current = expression[index];

            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (current == '\\')
                {
                    escaped = true;
                }
                else if (current == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (inChar)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (current == '\\')
                {
                    escaped = true;
                }
                else if (current == '\'')
                {
                    inChar = false;
                }

                continue;
            }

            if (current == '"')
            {
                inString = true;
                continue;
            }

            if (current == '\'')
            {
                inChar = true;
                continue;
            }

            if (current is '(' or '[' or '{')
            {
                depth++;

                if (index > open)
                {
                    hasContent = true;
                }

                continue;
            }

            if (current is ')' or ']' or '}')
            {
                depth--;

                if (depth == 0)
                {
                    break;
                }

                continue;
            }

            if (index > open && !char.IsWhiteSpace(current))
            {
                hasContent = true;
            }

            if (current == ',' && depth == 1)
            {
                commas++;
            }
        }

        return hasContent ? commas + 1 : 0;
    }

    /// <summary>The accessible constructor arities of the hand-written result type in its Outputs folders, or null when no hand-written result declaration exists.</summary>
    /// <param name="useCaseFolder">The Application use-case folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="resultName">The result type name.</param>
    /// <returns>The accessible constructor arities in ascending order, or null.</returns>
    private static SortedSet<int>? AccessibleResultConstructorArities(
        string useCaseFolder,
        string moduleFolder,
        string segment,
        string stem,
        string resultName)
    {
        var fileName = resultName + ".cs";
        string[] candidates =
        [
            Path.Combine(useCaseFolder, "Outputs", fileName),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(SyncPlan.ResolveContractsFolder(moduleFolder), segment, stem, "Outputs"), fileName),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem, "Outputs"), fileName),
        ];

        static bool IsAccessible(SyntaxTokenList modifiers) =>
            modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword) || modifier.IsKind(SyntaxKind.InternalKeyword));

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate) || SyncPlan.IsDeletedPath(candidate))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, resultName, StringComparison.OrdinalIgnoreCase));

            if (declaration is null)
            {
                continue;
            }

            var arities = new SortedSet<int>();
            var hasDeclaredConstructor = false;

            if (declaration.ParameterList is { } primary)
            {
                hasDeclaredConstructor = true;

                if (IsAccessible(declaration.Modifiers))
                {
                    arities.Add(primary.Parameters.Count);

                    if (primary.Parameters.All(parameter => parameter.Default is not null))
                    {
                        arities.Add(0);
                    }
                }
            }

            foreach (var constructor in declaration.Members.OfType<ConstructorDeclarationSyntax>())
            {
                if (constructor.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                {
                    continue;
                }

                hasDeclaredConstructor = true;

                if (!IsAccessible(constructor.Modifiers))
                {
                    continue;
                }

                arities.Add(constructor.ParameterList.Parameters.Count);

                if (constructor.ParameterList.Parameters.All(parameter => parameter.Default is not null))
                {
                    arities.Add(0);
                }
            }

            if (!hasDeclaredConstructor)
            {
                arities.Add(0);
            }

            return arities;
        }

        return null;
    }

    /// <summary>Matches an unconsumed Domain act parameter against an extra property declared directly on the C# command record, such as an ambient tenant scope identifier.</summary>
    /// <param name="declaredCommandProps">The declared PascalCase command properties and normalized types.</param>
    /// <param name="parameterName">The PascalCase Domain parameter name.</param>
    /// <param name="simpleType">The normalized Domain parameter type name.</param>
    /// <returns>The matching command property name, or null when none matches unambiguously.</returns>
    private static string? TryBindDeclaredCommandProperty(
        Dictionary<string, string> declaredCommandProps,
        string parameterName,
        string simpleType)
    {
        if (declaredCommandProps.TryGetValue(parameterName, out var exactType)
            && string.Equals(exactType, simpleType, StringComparison.Ordinal))
        {
            return parameterName;
        }

        if (declaredCommandProps.TryGetValue(parameterName + "Id", out var suffixedType)
            && string.Equals(suffixedType, simpleType, StringComparison.Ordinal))
        {
            return parameterName + "Id";
        }

        if (parameterName.EndsWith("Id", StringComparison.Ordinal)
            && parameterName.Length > 2
            && declaredCommandProps.TryGetValue(parameterName[..^2], out var trimmedType)
            && string.Equals(trimmedType, simpleType, StringComparison.Ordinal))
        {
            return parameterName[..^2];
        }

        if (simpleType.EndsWith("Id", StringComparison.Ordinal))
        {
            var byUniqueIdType = declaredCommandProps
                .Where(pair => string.Equals(pair.Value, simpleType, StringComparison.Ordinal))
                .Select(pair => pair.Key)
                .ToList();
            if (byUniqueIdType.Count == 1)
            {
                return byUniqueIdType[0];
            }
        }

        return null;
    }

    /// <summary>The non-framework interfaces declared on the command type in its Inputs folders.</summary>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="contractsFolder">The resolved module Contracts folder.</param>
    /// <param name="segment">The plural aggregate folder segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="messageName">The command type name.</param>
    /// <returns>The simple names of the interfaces implemented by the command type.</returns>
    private static HashSet<string> CommandInterfacesOf(
        string moduleFolder,
        string useCaseFolder,
        string contractsFolder,
        string segment,
        string stem,
        string messageName)
    {
        var interfaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] folders =
        [
            Path.Combine(useCaseFolder, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(contractsFolder, segment, stem, "Inputs"),
            SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem, "Inputs"),
        ];

        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in CSharpRootEntriesOf(folder, includeGenerated: true))
            {
                foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || !string.Equals(declaration.Identifier.ValueText, messageName, StringComparison.OrdinalIgnoreCase)
                        || declaration.BaseList is null)
                    {
                        continue;
                    }

                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        var simple = SimpleNameOf(baseType.Type);
                        if (simple.Length > 0 && simple is not ("ICommand" or "IQuery" or "IMessage"))
                        {
                            interfaces.Add(simple);
                        }
                    }
                }
            }
        }

        return interfaces;
    }

    /// <summary>The namespace declaring <paramref name="contextType" /> among the scanned context entries, or null when declared elsewhere.</summary>
    /// <param name="entries">The scanned context and use-case C# files.</param>
    /// <param name="contextType">The simple context type name.</param>
    /// <returns>The declaring namespace, or null.</returns>
    private static string? ContextNamespaceOf(IReadOnlyList<CSharpRootEntry> entries, string contextType)
    {
        foreach (var entry in entries)
        {
            foreach (var declaration in entry.Root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is not TypeDeclarationSyntax
                    && string.Equals(declaration.Identifier.ValueText, contextType, StringComparison.Ordinal))
                {
                    return NamespaceOf(entry.Root);
                }
            }
        }

        return null;
    }

    /// <summary>The loader signatures the repository interface of one aggregate declares in its Domain folder.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <returns>The <c>GetByIdAsync</c> and <c>FindByIdAsync</c> signatures in declaration order.</returns>
    private static List<LoaderMethod> LoaderMethodsOf(string domainFolder, string aggregatePascal)
    {
        var loaders = new List<LoaderMethod>();
        var interfaceName = "I" + aggregatePascal + "Repository";
        var identityType = aggregatePascal + "Id";

        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var declaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, interfaceName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (method.Identifier.ValueText is not ("GetByIdAsync" or "FindByIdAsync"))
                    {
                        continue;
                    }

                    var parameters = method.ParameterList.Parameters
                        .Select(parameter => (Type: parameter.Type?.ToString() ?? "", Name: parameter.Identifier.ValueText))
                        .ToList();
                    var identityIndex = -1;

                    for (var index = 0; index < parameters.Count; index++)
                    {
                        if (string.Equals(NormalizeType(parameters[index].Type), identityType, StringComparison.OrdinalIgnoreCase))
                        {
                            identityIndex = index;
                            break;
                        }
                    }

                    loaders.Add(new LoaderMethod(
                        method.Identifier.ValueText,
                        parameters,
                        identityIndex,
                        HasNullableTaskReturn(method.ReturnType)));
                }
            }
        }

        return loaders;
    }

    /// <summary>Whether a repository loader return type wraps a nullable aggregate (<c>Task&lt;T?&gt;</c> or <c>ValueTask&lt;T?&gt;</c>).</summary>
    /// <param name="returnType">The loader method return type syntax.</param>
    /// <returns>True when the inner awaited type is nullable.</returns>
    private static bool HasNullableTaskReturn(TypeSyntax returnType) =>
        GenericNameOf(returnType) is { TypeArgumentList.Arguments.Count: 1 } generic
        && generic.TypeArgumentList.Arguments[0] is NullableTypeSyntax;

    /// <summary>The Domain act or factory method name one command calls: the method carrying an implements mark for the use case, else the use-case stem when the aggregate declares it, else a transition target this use case moves, else the single arity-compatible method, else the stem.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="record">The command use case record.</param>
    /// <param name="aggregate">The written aggregate record.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="creation">Whether the command calls a static creation factory rather than an instance act.</param>
    /// <param name="actInputCount">The number of command inputs forwarded to the act.</param>
    /// <returns>The resolved Domain method name.</returns>
    private static string ResolveActName(
        string domainFolder,
        string aggregatePascal,
        Record record,
        Record aggregate,
        string stem,
        bool creation,
        int actInputCount)
    {
        var methods = AggregateMethodsOf(domainFolder, aggregatePascal, creation);
        foreach (var method in methods)
        {
            if (HasImplementsMark(method, record.Id))
            {
                return method.Identifier.ValueText;
            }
        }

        if (methods.Any(method => string.Equals(method.Identifier.ValueText, stem, StringComparison.Ordinal)))
        {
            return stem;
        }

        foreach (var transition in aggregate.Transitions())
        {
            if (transition.MovedBy.Length == 0
                || !string.Equals(SyncNaming.StripFragment(transition.MovedBy.Trim()), record.Id, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var candidate in new[] { Naming.Pascal(transition.To), Naming.Pascal(transition.From) })
            {
                if (candidate.Length > 0
                    && methods.Any(method => string.Equals(method.Identifier.ValueText, candidate, StringComparison.Ordinal)))
                {
                    return candidate;
                }
            }
        }

        var compatible = methods
            .Where(method => Math.Abs(method.ParameterList.Parameters.Count - actInputCount) <= 2)
            .ToList();
        return compatible.Count == 1 ? compatible[0].Identifier.ValueText : stem;
    }

    /// <summary>The act and factory methods the aggregate root type declares in its Domain folder, in declaration order.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="creation">Whether only static creation factories are read.</param>
    /// <returns>The matching methods.</returns>
    private static List<MethodDeclarationSyntax> AggregateMethodsOf(string domainFolder, string aggregatePascal, bool creation)
    {
        var methods = new List<MethodDeclarationSyntax>();
        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, aggregatePascal, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)) == creation)
                    {
                        methods.Add(method);
                    }
                }
            }
        }

        return methods;
    }

    /// <summary>Whether one Domain method carries an implements mark naming the use case in its documentation or attributes.</summary>
    /// <param name="method">The Domain method under test.</param>
    /// <param name="recordId">The use case identifier.</param>
    /// <returns>True when the mark text names the use case.</returns>
    private static bool HasImplementsMark(MethodDeclarationSyntax method, string recordId)
    {
        var text = method.GetLeadingTrivia().ToString()
            + "\n"
            + string.Join("\n", method.AttributeLists.Select(list => list.ToString()));
        return text.Contains(recordId, StringComparison.Ordinal);
    }

    /// <summary>Inspects the Domain aggregate's act or creation factory signature: bool and value returns, clock and context parameters, and the aligned parameter types and names of the best-matching overload.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="actName">The act or creation factory method name.</param>
    /// <param name="creation">Whether the command calls a static creation factory rather than an instance act.</param>
    /// <param name="actInputs">The command inputs forwarded to the act, in record order.</param>
    /// <param name="contextTypeName">The message context type name, or null when no context loader exists.</param>
    /// <returns>Whether the act returns bool, the clock and context parameter indexes (or -1), the aligned parameter types and names, whether a matching act was read, the unwrapped return type, and whether the return is awaited.</returns>
    private static (bool ReturnsBool, int ClockParameterIndex, IReadOnlyList<string> ParameterTypes, IReadOnlyList<string> ParameterNames, int ContextParameterIndex, bool ActFound, string? ReturnType, bool ReturnIsAsync) InspectAggregateAct(
        string domainFolder,
        string aggregatePascal,
        string actName,
        bool creation,
        List<ScaffoldPlan.ScaffoldInput> actInputs,
        string? contextTypeName = null)
    {
        var candidates = new List<MethodDeclarationSyntax>();

        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, aggregatePascal, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (!string.Equals(method.Identifier.ValueText, actName, StringComparison.Ordinal)
                        || method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)) != creation)
                    {
                        continue;
                    }

                    candidates.Add(method);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return (false, -1, [], [], -1, false, null, false);
        }

        var chosen = candidates
            .OrderBy(method => Math.Abs(method.ParameterList.Parameters.Count - actInputs.Count))
            .First();
        var parameters = chosen.ParameterList.Parameters;
        var types = parameters
            .Select(parameter => NormalizeType(parameter.Type?.ToString() ?? ""))
            .ToList();
        var names = parameters
            .Select(parameter => parameter.Identifier.ValueText)
            .ToList();
        var clockParameterIndex = -1;
        var contextParameterIndex = -1;

        for (var index = 0; index < parameters.Count; index++)
        {
            var parameterName = Naming.Pascal(parameters[index].Identifier.ValueText);
            var hasMatchingInput = actInputs.Any(input =>
                string.Equals(ScaffoldNaming.PropertyName(input.Name), parameterName, StringComparison.Ordinal));
            if (clockParameterIndex < 0
                && IsClockName(parameterName, hasMatchingInput)
                && types[index] is "DateTimeOffset" or "DateTime")
            {
                clockParameterIndex = index;
            }

            if (contextParameterIndex < 0
                && contextTypeName is not null
                && string.Equals(types[index], contextTypeName, StringComparison.Ordinal))
            {
                contextParameterIndex = index;
            }
        }

        var (returnType, returnIsAsync) = UnwrappedReturnOf(chosen.ReturnType);
        var returnsBool = !creation && returnType is "bool" or "Boolean" && !returnIsAsync;

        return (returnsBool, clockParameterIndex, types, names, contextParameterIndex, true, returnType, returnIsAsync);
    }

    /// <summary>The unwrapped return type of one Domain act method: a task return yields its inner type marked awaited, any other return yields itself.</summary>
    /// <param name="returnType">The declared return type syntax.</param>
    /// <returns>The simple inner return type name and whether the handler awaits it.</returns>
    private static (string? TypeName, bool IsAsync) UnwrappedReturnOf(TypeSyntax returnType)
    {
        var simple = SimpleNameOf(returnType);
        if (simple is "Task" or "ValueTask"
            && GenericNameOf(returnType) is { TypeArgumentList.Arguments.Count: 1 } generic)
        {
            return (SimpleNameOf(generic.TypeArgumentList.Arguments[0]), true);
        }

        return (NormalizeType(returnType.ToString()), false);
    }

    /// <summary>The syntax roots of the C# files under one folder, skipping generated files unless asked to keep them.</summary>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="includeGenerated">Whether generated files take part in the scan.</param>
    /// <returns>The parsed roots in path order.</returns>
    private static List<SyntaxNode> CSharpRootsOf(string folder, bool includeGenerated) =>
        CSharpRootEntriesOf(folder, includeGenerated).Select(entry => entry.Root).ToList();

    /// <summary>One parsed C# file under a scanned folder: its path and syntax root.</summary>
    /// <param name="FilePath">The absolute file path.</param>
    /// <param name="Root">The parsed syntax root.</param>
    private sealed record CSharpRootEntry(string FilePath, SyntaxNode Root);

    /// <summary>The syntax root entries of the C# files under one folder, skipping generated files unless asked to keep them and skipping in-memory deleted paths.</summary>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="includeGenerated">Whether generated files take part in the scan.</param>
    /// <returns>The parsed root entries in path order.</returns>
    private static List<CSharpRootEntry> CSharpRootEntriesOf(string folder, bool includeGenerated)
    {
        var model = s_activeFolderScanModel;
        if (model is null || SyncPlan.CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            return BuildCSharpRootEntries(model, folder, includeGenerated);
        }

        var cache = GetFolderRootsCache(model);
        var key = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + (includeGenerated ? "|generated" : "|hand-written");
        return cache.Entries.GetOrAdd(key, _ => BuildCSharpRootEntries(model, folder, includeGenerated));
    }

    /// <summary>Gets the per-model folder roots cache, clearing entries built from a superseded source-tree set.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The per-model folder roots cache.</returns>
    private static FolderRootsCache GetFolderRootsCache(ProjectModel model)
    {
        var cache = FolderRootsByModel.GetOrCreateValue(model);
        var sourceTrees = model.SourceTrees;
        if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
        {
            lock (cache)
            {
                if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
                {
                    cache.Entries.Clear();
                    cache.SourceTrees = sourceTrees;
                    cache.SourceCount = sourceTrees.Count;
                }
            }
        }

        return cache;
    }

    /// <summary>Builds the syntax root entries of the C# files under one folder in path order, reusing the matching source tree of <paramref name="model" /> when one exists.</summary>
    /// <param name="model">The built project model holding the source trees, or null outside a collection pass.</param>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="includeGenerated">Whether generated files take part in the scan.</param>
    /// <returns>The parsed root entries in path order.</returns>
    private static List<CSharpRootEntry> BuildCSharpRootEntries(ProjectModel? model, string folder, bool includeGenerated)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var roots = new List<CSharpRootEntry>();
        var treeLookup = model is null
            ? new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase)
            : SyncPlan.GetNormalizedSourceTrees(model).Lookup;

        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return roots;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!includeGenerated && Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (SyncPlan.IsDeletedPath(file))
            {
                continue;
            }

            if (treeLookup.TryGetValue(Path.GetFullPath(file), out var tree))
            {
                roots.Add(new CSharpRootEntry(file, tree.GetRoot()));
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            roots.Add(new CSharpRootEntry(file, CSharpSyntaxTree.ParseText(text).GetRoot()));
        }

        return roots;
    }

    /// <summary>The simple name of one type syntax: its identifier, without namespace qualification or type arguments.</summary>
    /// <param name="type">The type syntax to name.</param>
    /// <returns>The simple type name, or an empty string when the syntax carries none.</returns>
    private static string SimpleNameOf(TypeSyntax? type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        NullableTypeSyntax nullable => SimpleNameOf(nullable.ElementType),
        _ => "",
    };

    /// <summary>Returns true when the named exception type declared in the consumer declares explicit constructors and none of them is parameterless, meaning it requires a message string.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="exceptionTypeName">The simple C# exception type name.</param>
    /// <returns>True when the exception requires a message argument; otherwise false.</returns>
    private static bool ExceptionRequiresMessage(ProjectModel model, string exceptionTypeName)
    {
        var roots = new List<string>();
        if (!string.IsNullOrWhiteSpace(model.Config.KernelRoot) && Directory.Exists(model.Config.KernelRoot))
        {
            roots.Add(model.Config.KernelRoot);
        }

        foreach (var root in roots)
        {
            foreach (var file in LiteSpec.Cli.Files.SourceTree.Files(root, ".cs"))
            {
                if (!string.Equals(Path.GetFileName(file), exceptionTypeName + ".cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                try
                {
                    var syntaxRoot = CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file).GetCompilationUnitRoot();
                    var decl = syntaxRoot.DescendantNodes().OfType<ClassDeclarationSyntax>()
                        .FirstOrDefault(c => string.Equals(c.Identifier.ValueText, exceptionTypeName, StringComparison.Ordinal));
                    if (decl is null)
                    {
                        continue;
                    }

                    var ctors = decl.Members.OfType<ConstructorDeclarationSyntax>()
                        .Where(c => !c.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)))
                        .ToList();
                    if (ctors.Count == 0)
                    {
                        return false;
                    }

                    return !ctors.Any(c => c.ParameterList.Parameters.Count == 0);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Ignore unreadable files.
                }
            }
        }

        return true;
    }

    /// <summary>Unwraps a possibly namespace-qualified generic type syntax to its <see cref="GenericNameSyntax" />, or null.</summary>
    /// <param name="type">The type syntax to inspect.</param>
    /// <returns>The underlying generic name syntax, or null.</returns>
    private static GenericNameSyntax? GenericNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic,
        QualifiedNameSyntax qualified => GenericNameOf(qualified.Right),
        _ => null,
    };
}

/// <summary>The command handlers part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated partial command handler files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="warnings">The non-blocking warning list.</param>
    static partial void CollectCommandHandlers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings) =>
        CommandHandlersRenderer.Collect(model, target, files, errors, warnings);
}
#pragma warning restore SA1402

