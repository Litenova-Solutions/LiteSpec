using System;
using System.Collections.Generic;

namespace LiteSpec.Model;

/// <summary>
///     The mark rules for every <see cref="CodeKind" />: which record types a mark
///     may name, how many marks the element takes, and which verb they use.
///     It also holds the finding codes of the mark findings.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
public static class MarkRules
{
    /// <summary>The record types an aggregate root mark names.</summary>
    private static readonly string[] AggregateTypes = ["aggregate"];
    /// <summary>The record types a use-case mark names.</summary>
    private static readonly string[] UseCaseTypes = ["use-case"];
    /// <summary>The record types an event mark names.</summary>
    private static readonly string[] EventTypes = ["domain-event"];
    /// <summary>The record types a rule mark names.</summary>
    private static readonly string[] RuleTypes = ["rule"];
    /// <summary>The record types a reaction mark names.</summary>
    private static readonly string[] ReactionTypes = ["reaction"];
    /// <summary>The record types a job mark names.</summary>
    private static readonly string[] JobTypes = ["job"];
    /// <summary>The record types an external-system mark names.</summary>
    private static readonly string[] ExternalSystemTypes = ["external-system"];
    /// <summary>The record types a screen mark names.</summary>
    private static readonly string[] ScreenTypes = ["screen"];
    /// <summary>The record types a frontend part mark names.</summary>
    private static readonly string[] FrontendPartTypes = ["use-case", "screen"];
    /// <summary>The record types a test mark names.</summary>
    private static readonly string[] TestTypes =
    [
        "scenario", "rule", "requirement", "decision",
        "external-system", "module-event", "integration-event", "litespec",
    ];
    /// <summary>The record types a technical class implements mark names.</summary>
    private static readonly string[] TechnicalImplementsTypes =
    [
        "aggregate", "use-case", "reaction", "job", "external-system",
        "domain-event", "rule", "notification", "setting", "module-event", "integration-event", "read-model", "process",
        "rulebook", "rule-table", "module",
    ];
    /// <summary>The record types a follows mark names.</summary>
    private static readonly string[] FollowsTypes = ["litespec", "decision", "waiver", "migration"];
    /// <summary>The record types a contract event mark names.</summary>
    private static readonly string[] ContractEventTypes = ["module-event", "integration-event"];
    /// <summary>The record types a read-model mark names.</summary>
    private static readonly string[] ReadModelTypes = ["read-model"];
    /// <summary>The record types a process mark names.</summary>
    private static readonly string[] ProcessTypes = ["process"];
    /// <summary>The record types a rule table mark names.</summary>
    private static readonly string[] RuleTableTypes = ["rule-table", "rulebook"];
    /// <summary>The record types a persistence part mark names.</summary>
    private static readonly string[] PersistencePartTypes = ["aggregate", "read-model", "module"];
    /// <summary>The record types a module entry mark names.</summary>
    private static readonly string[] ModuleTypes = ["module"];
    /// <summary>No facets: the kind takes bare marks only.</summary>
    private static readonly string[] NoFacets = [];
    /// <summary>The facets a pipeline definition mark carries on a use case.</summary>
    private static readonly string[] PipelineDefinitionFacets = ["authorization", "audit", "tenancy", "idempotency", "hold"];
    /// <summary>The facet a validator mark carries on a use case.</summary>
    private static readonly string[] ValidationFacets = ["validation"];
    /// <summary>The facet a parser mark carries on a use case.</summary>
    private static readonly string[] ParserFacets = ["parser"];
    /// <summary>The facet a mappings mark carries on a use case.</summary>
    private static readonly string[] MappingsFacets = ["mappings"];
    /// <summary>The facet an input part mark carries on a use case.</summary>
    private static readonly string[] InputFacets = ["inputs"];
    /// <summary>The facet an output part mark carries on a use case.</summary>
    private static readonly string[] OutputFacets = ["outputs"];
    /// <summary>The facets a transport part mark carries on a use case.</summary>
    private static readonly string[] TransportFacets = ["request", "response", "route", "query-string"];
    /// <summary>The facets an aggregate part mark carries on an aggregate.</summary>
    private static readonly string[] AggregatePartFacets = ["entity", "value", "closed-set", "model"];
    /// <summary>The facets a persistence part mark carries on an aggregate or module.</summary>
    private static readonly string[] PersistenceFacets = ["persistence", "snapshot", "wiring"];
    /// <summary>The facets a port part mark carries on an external system.</summary>
    private static readonly string[] PortPartFacets = ["model", "options", "exception", "outcome"];
    /// <summary>The facets a read-model part mark carries on a read model.</summary>
    private static readonly string[] ReadModelPartFacets = ["key", "reader", "projection", "persistence", "row"];
    /// <summary>The facets a job part mark carries on a job.</summary>
    private static readonly string[] JobPartFacets = ["schedule", "selection", "validation"];
    /// <summary>The facets a rule table row mark carries on a rule table or rulebook.</summary>
    private static readonly string[] RuleTableRowFacets = ["row", "closed-set"];
    /// <summary>The facets a process part mark carries on a process.</summary>
    private static readonly string[] ProcessPartFacets = ["state"];
    /// <summary>The facet a typed identifier mark carries on an aggregate.</summary>
    private static readonly string[] IdentifierFacets = ["identifier"];
    /// <summary>The facet an aggregate state mark carries on an aggregate.</summary>
    private static readonly string[] AggregateStateFacets = ["state"];
    /// <summary>The facet a repository mark carries on an aggregate.</summary>
    private static readonly string[] RepositoryFacets = ["repository"];
    /// <summary>The facet an event translator mark carries on a domain event.</summary>
    private static readonly string[] TranslationFacets = ["translation"];
    /// <summary>The facet a module part mark carries on a module.</summary>
    private static readonly string[] ContextFacets = ["context", "wiring"];
    /// <summary>The facets a frontend part mark carries on a use case or a screen.</summary>
    private static readonly string[] FrontendPartFacets =
    [
        "query", "mutation", "form", "refusal-handler", "route", "cell", "permission-gate", "prefetch",
    ];
    /// <summary>Every facet of every record type a technical class mark may name.</summary>
    private static readonly string[] TechnicalFacets =
    [
        "inputs", "outputs", "request", "response", "route", "query-string", "validation",
        "authorization", "audit", "tenancy", "idempotency", "hold", "parser", "mappings",
        "state", "entity", "value", "closed-set", "identifier", "repository", "snapshot",
        "persistence", "model", "key", "reader", "projection", "schedule", "selection",
        "options", "exception", "translation", "context", "query", "mutation", "form",
        "refusal-handler",
        "payload", "transitions", "data", "parsed", "contract", "permissions",
        "refusals", "refusal-fields", "row", "outcome", "wiring",
    ];
    /// <summary>The closed facet vocabulary of a use-case record.</summary>
    private static readonly string[] UseCaseRecordFacets =
    [
        "inputs", "outputs", "request", "response", "route", "query-string", "validation",
        "authorization", "audit", "tenancy", "idempotency", "hold", "parser", "mappings",
        "query", "mutation", "form", "refusal-handler",
        "parsed", "contract", "permissions", "refusals", "context",
    ];
    /// <summary>The closed facet vocabulary of a screen record.</summary>
    private static readonly string[] ScreenRecordFacets = ["route", "cell", "permission-gate", "prefetch"];
    /// <summary>The closed facet vocabulary of an aggregate record.</summary>
    private static readonly string[] AggregateRecordFacets =
    [
        "state", "entity", "value", "closed-set", "identifier", "repository", "snapshot",
        "persistence", "model", "transitions", "data",
    ];

    /// <summary>The finding codes of the mark findings, in rule id order.</summary>
    private static readonly string[] Codes =
    [
        "mark-missing",
        "mark-unknown",
        "mark-count-invalid",
        "mark-style-invalid",
        "runtime-value-drift",
        "partial-missing",
        "act-event-undeclared",
        "act-event-unimplemented",
    ];

    /// <summary>
    ///     The record types an <c>implements</c> or <c>proves</c> mark on the kind
    ///     may name, as bare type names without the trailing slash: a mark matches
    ///     when its identifier starts with one of these types followed by <c>/</c>.
    ///     For a technical class these are the Behavior record types its
    ///     <c>implements</c> marks take; its <c>follows</c> marks take
    ///     <see cref="FollowsRecordTypes" /> instead.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>The accepted record types.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static IReadOnlyList<string> RecordTypes(CodeKind kind) => RuleOf(kind).RecordTypes;

    /// <summary>
    ///     Gets the record types a <c>follows</c> mark may name, as bare type names:
    ///     the provision namespace, the decision and waiver records, and a migration.
    ///     A migration follows mark rides in a SQL comment such as
    ///     <c>-- &lt;follows&gt;migration/&lt;id&gt;&lt;/follows&gt;</c>.
    /// </summary>
    public static IReadOnlyList<string> FollowsRecordTypes => FollowsTypes;

    /// <summary>Whether the kind takes exactly one mark rather than one or more.</summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>True for exactly one mark, false for one or more.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static bool TakesExactlyOne(CodeKind kind) => RuleOf(kind).TakesExactlyOne;

    /// <summary>
    ///     The verb of <c>implements</c> and <c>proves</c> marks on the kind:
    ///     <see cref="MarkVerb.Proves" /> for tests,
    ///     <see cref="MarkVerb.Implements" /> otherwise, including technical
    ///     classes. A technical class also takes <see cref="MarkVerb.Follows" />;
    ///     use <see cref="TakesVerb" /> to test either verb.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>The expected verb.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static MarkVerb Verb(CodeKind kind) => RuleOf(kind).Verb;

    /// <summary>
    ///     Whether a mark with the verb satisfies the kind's presence: a technical
    ///     class takes <c>implements</c> or <c>follows</c>, every other kind takes
    ///     only <see cref="Verb" />.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <param name="verb">The mark verb.</param>
    /// <returns>True when the verb counts as the kind's mark.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static bool TakesVerb(CodeKind kind, MarkVerb verb)
    {
        var rule = RuleOf(kind);

        return kind == CodeKind.Technical
            ? verb == MarkVerb.Implements || verb == MarkVerb.Follows
            : verb == rule.Verb;
    }

    /// <summary>
    ///     Whether a record identifier is of a type the kind's <c>implements</c> or
    ///     <c>proves</c> marks take: the identifier starts with one of the kind's
    ///     record types followed by <c>/</c> and a non-empty name. An
    ///     <c>implements</c> identifier may carry a <c>#facet</c> suffix, which this
    ///     method validates with the base record type; a malformed facet never
    ///     accepts. For a technical class this tests the Behavior types its
    ///     <c>implements</c> marks take; use <see cref="AcceptsFollows" /> for its
    ///     <c>follows</c> marks.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <param name="recordId">The full record identifier from the mark.</param>
    /// <returns>True when the kind takes that record type.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    /// <exception cref="ArgumentNullException">The record identifier is null.</exception>
    public static bool Accepts(CodeKind kind, string recordId) => AcceptsFacet(kind, recordId, null);

    /// <summary>
    ///     Whether a record identifier is of a type a <c>follows</c> mark takes:
    ///     the identifier starts with one of <see cref="FollowsRecordTypes" />
    ///     followed by <c>/</c> and a non-empty name.
    /// </summary>
    /// <param name="recordId">The full record identifier from the mark.</param>
    /// <returns>True when a <c>follows</c> mark takes that record type.</returns>
    /// <exception cref="ArgumentNullException">The record identifier is null.</exception>
    public static bool AcceptsFollows(string recordId)
    {
        if (recordId is null)
        {
            throw new ArgumentNullException(nameof(recordId));
        }

        foreach (var type in FollowsTypes)
        {
            var prefix = type + "/";
            if (recordId.StartsWith(prefix, StringComparison.Ordinal) && recordId.Length > prefix.Length)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a bare or faceted identifier satisfies the kind: the base record
    ///     identifier is of a type the kind takes, and the facet, when the caller or
    ///     the identifier states one, is in the kind's closed facet vocabulary and in
    ///     the named record type's vocabulary. Bare-only kinds accept no facet. The
    ///     record identifier may carry the facet as a <c>#facet</c> suffix, in which
    ///     case it must agree with the <paramref name="facet" /> argument; a malformed
    ///     facet never accepts. A method-level <c>external-system/&lt;id&gt;#&lt;op&gt;</c>
    ///     operation anchor is not a type facet and never accepts here; a
    ///     <c>process/&lt;id&gt;#step-&lt;act&gt;</c> step facet accepts on a process part
    ///     and on a technical class, with the declared step identifiers judged
    ///     against the process record by the CLI check.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <param name="recordId">The bare record identifier, with or without a <c>#facet</c> suffix.</param>
    /// <param name="facet">The facet to test, or null to read it from the identifier.</param>
    /// <returns>True when the kind takes that record type under that facet.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    /// <exception cref="ArgumentNullException">The record identifier is null.</exception>
    public static bool AcceptsFacet(CodeKind kind, string recordId, string? facet)
    {
        if (recordId is null)
        {
            throw new ArgumentNullException(nameof(recordId));
        }

        var rule = RuleOf(kind);

        if (!Identifiers.TrySplitFacet(recordId, rule.Verb, out var baseId, out var embeddedFacet))
        {
            return false;
        }

        if (facet is not null && embeddedFacet is not null
            && !string.Equals(facet, embeddedFacet, StringComparison.Ordinal))
        {
            return false;
        }

        var effectiveFacet = facet ?? embeddedFacet;
        string? recordType = null;

        foreach (var type in rule.RecordTypes)
        {
            var prefix = type + "/";
            if (baseId.StartsWith(prefix, StringComparison.Ordinal) && baseId.Length > prefix.Length)
            {
                recordType = type;
                break;
            }
        }

        if (recordType is null)
        {
            return false;
        }

        return effectiveFacet is null
            || FacetAccepted(kind, rule, recordType, effectiveFacet);
    }

    /// <summary>
    ///     Whether the facet vocabulary of the kind and of the named record type
    ///     accepts the facet. A parameterized <c>step-&lt;act&gt;</c> facet accepts on a
    ///     process part, and on a technical class naming a process, because the
    ///     act names one of the process record's declared step identifiers rather
    ///     than a closed facet word.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <param name="rule">The kind's mark rule.</param>
    /// <param name="recordType">The record type name before the slash.</param>
    /// <param name="facet">The facet under test.</param>
    /// <returns>True when the kind takes that record type under that facet.</returns>
    private static bool FacetAccepted(CodeKind kind, KindRule rule, string recordType, string facet)
    {
        // A proves mark on a scenario or rule carries a proof plane, not a type
        // facet: the facet accepts exactly when it is one of the closed planes.
        if (rule.Verb == MarkVerb.Proves && recordType is "scenario" or "rule")
        {
            return Identifiers.IsProofPlane(facet);
        }

        if (kind == CodeKind.FrontendPart)
        {
            return recordType switch
            {
                "use-case" => facet is "query" or "mutation" or "form" or "refusal-handler",
                "screen" => facet is "route" or "cell" or "permission-gate" or "prefetch",
                _ => false,
            };
        }

        if (ContainsFacet(rule.Facets, facet) && ContainsFacet(RecordTypeFacets(recordType), facet))
        {
            return true;
        }

        return IsStepFacet(facet)
            && ((kind == CodeKind.ProcessPart && recordType == "process")
                || (kind == CodeKind.Technical && recordType == "process"));
    }

    /// <summary>
    ///     Whether the facet is a parameterized process step facet:
    ///     <c>step-&lt;act&gt;</c> with a non-empty kebab-case act.
    /// </summary>
    /// <param name="facet">The facet under test.</param>
    /// <returns>True when the facet names a process step act.</returns>
    private static bool IsStepFacet(string facet)
    {
        const string prefix = "step-";

        if (!facet.StartsWith(prefix, StringComparison.Ordinal) || facet.Length <= prefix.Length)
        {
            return false;
        }

        var act = facet.Substring(prefix.Length);
        if (act[0] < 'a' || act[0] > 'z')
        {
            return false;
        }

        foreach (var character in act)
        {
            var insideWord = (character >= 'a' && character <= 'z')
                || (character >= '0' && character <= '9')
                || character == '-';
            if (!insideWord)
            {
                return false;
            }
        }

        return !act.EndsWith("-", StringComparison.Ordinal) && act.IndexOf("--", StringComparison.Ordinal) < 0;
    }

    /// <summary>
    ///     Whether an <c>implements</c> mark is the read-model persistence mark: a
    ///     <c>read-model/&lt;id&gt;#persistence</c> mark, valid under the read-model
    ///     part facets. The generated EF Core configuration of a read model carries
    ///     this mark under <c>Persistence/ReadModelMappings/</c>, a placement no
    ///     read-model part kind claims, so the CLI check admits the mark by this
    ///     rule together with the configuration class shape and placement.
    /// </summary>
    /// <param name="recordId">The bare record identifier, with or without a <c>#facet</c> suffix.</param>
    /// <param name="facet">The facet the mark carries, or null to read it from the identifier.</param>
    /// <returns>True when the mark names a read model under the persistence facet; otherwise false.</returns>
    /// <exception cref="ArgumentNullException">The record identifier is null.</exception>
    public static bool IsReadModelPersistenceMark(string recordId, string? facet)
    {
        if (recordId is null)
        {
            throw new ArgumentNullException(nameof(recordId));
        }

        var effectiveFacet = facet;

        if (effectiveFacet is null
            && Identifiers.TrySplitFacet(recordId, MarkVerb.Implements, out _, out var embeddedFacet))
        {
            effectiveFacet = embeddedFacet;
        }

        return string.Equals(effectiveFacet, "persistence", StringComparison.Ordinal)
            && AcceptsFacet(CodeKind.ReadModelPart, recordId, effectiveFacet);
    }

    /// <summary>
    ///     The closed facet vocabulary of the kind: the facets its marks may carry
    ///     after the record identifier's number sign. An empty list takes bare
    ///     marks only.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>The facets the kind accepts.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static IReadOnlyList<string> FacetsOf(CodeKind kind) => RuleOf(kind).Facets;

    /// <summary>
    ///     The proof planes a <c>proves</c> mark on the kind may carry after
    ///     the number sign: the closed proof-plane vocabulary for the test
    ///     kinds, empty for every other kind. The test kinds take no type
    ///     facet (<see cref="FacetsOf" /> stays empty); a plane is not a facet.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>The proof planes the kind's proves marks accept.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static IReadOnlyList<string> ProvesFacetsOf(CodeKind kind)
    {
        _ = RuleOf(kind);

        return kind is CodeKind.Test or CodeKind.BrowserTest ? Identifiers.ProofPlanes : NoFacets;
    }

    /// <summary>
    ///     Whether a bare mark on the kind proves the implementation: primary kinds
    ///     prove it, supporting kinds and technical classes do not, and neither do
    ///     the test kinds, which prove records in the <c>proves</c> verb instead.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>True when a bare mark on the kind proves the implementation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static bool ProvesImplementation(CodeKind kind) => RuleOf(kind).ProvesImplementation;

    /// <summary>
    ///     Whether an element of the kind must carry a mark: primary kinds and the
    ///     required supporting kinds do; the permitted supporting kinds, present
    ///     only when the record calls for that part, need not.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>True when the kind requires a mark.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    public static bool IsRequired(CodeKind kind) => RuleOf(kind).IsRequired;

    /// <summary>Whether the facet list holds the facet.</summary>
    /// <param name="facets">The facet vocabulary to read.</param>
    /// <param name="facet">The facet to find.</param>
    /// <returns>True when the facet is in the vocabulary.</returns>
    private static bool ContainsFacet(IReadOnlyList<string> facets, string facet)
    {
        foreach (var candidate in facets)
        {
            if (string.Equals(candidate, facet, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     The closed facet vocabulary of one record type: <c>module</c> and every
    ///     bare-only record type take no facet.
    /// </summary>
    /// <param name="recordType">The record type name before the slash.</param>
    /// <returns>The facets that record type accepts.</returns>
    private static string[] RecordTypeFacets(string recordType)
    {
        switch (recordType)
        {
            case "use-case":
                return UseCaseRecordFacets;
            case "aggregate":
                return AggregateRecordFacets;
            case "read-model":
                return ReadModelPartFacets;
            case "job":
                return JobPartFacets;
            case "process":
                return ProcessPartFacets;
            case "rule-table":
                return ["row"];
            case "rulebook":
                return RuleTableRowFacets;
            case "external-system":
                return PortPartFacets;
            case "domain-event":
                return ["translation", "payload"];
            case "module-event":
            case "integration-event":
                return ["payload"];
            case "rule":
                return ["refusal-fields"];
            case "module":
                return ContextFacets;
            case "screen":
                return ScreenRecordFacets;
            default:
                return NoFacets;
        }
    }

    /// <summary>
    ///     Decides whether an element's marks violate its kind's count rule: the
    ///     kind takes exactly one mark and the element carries more, or one record
    ///     id appears twice. An element with no marks is no violation: its missing
    ///     mark is <c>mark-missing</c>, not <c>mark-count-invalid</c>. Both hosts call this,
    ///     so the CLI and the analyzer agree on every kind.
    /// </summary>
    /// <param name="kind">The code kind.</param>
    /// <param name="recordIds">The mark record ids, one entry per mark, in source order.</param>
    /// <returns>The verdict, with the twice-named id when one id appears twice.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    /// <exception cref="ArgumentNullException">The record ids are null.</exception>
    public static MarkCount CheckCount(CodeKind kind, IReadOnlyList<string> recordIds)
    {
        if (recordIds is null)
        {
            throw new ArgumentNullException(nameof(recordIds));
        }

        var takesExactlyOne = TakesExactlyOne(kind);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var id in recordIds)
        {
            if (!seen.Add(id))
            {
                return new MarkCount(true, id);
            }
        }

        return takesExactlyOne && recordIds.Count > 1
            ? new MarkCount(true, null)
            : new MarkCount(false, null);
    }

    /// <summary>Gets the finding codes of the mark findings.</summary>
    public static IReadOnlyList<string> FindingCodes => Codes;

    /// <summary>Reads the rule for one code kind.</summary>
    /// <param name="kind">The code kind.</param>
    /// <returns>The kind's rule.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is not a known value.</exception>
    private static KindRule RuleOf(CodeKind kind)
    {
        switch (kind)
        {
            case CodeKind.AggregateRoot:
                return new KindRule(AggregateTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.AggregateMethod:
                return new KindRule(UseCaseTypes, false, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.DomainEvent:
                return new KindRule(EventTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.RuleException:
                return new KindRule(RuleTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.Handler:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.EventHandler:
                return new KindRule(ReactionTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.Job:
                return new KindRule(JobTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.Port:
                return new KindRule(ExternalSystemTypes, false, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.Adapter:
                return new KindRule(ExternalSystemTypes, false, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.Endpoint:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.FrontendModule:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.FrontendRoute:
                return new KindRule(ScreenTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.BrowserTest:
                return new KindRule(TestTypes, false, MarkVerb.Proves, NoFacets, false, true);
            case CodeKind.DomainService:
                return new KindRule(RuleTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.Test:
                return new KindRule(TestTypes, false, MarkVerb.Proves, NoFacets, false, true);
            case CodeKind.Technical:
                return new KindRule(TechnicalImplementsTypes, false, MarkVerb.Implements, TechnicalFacets, false, true);
            case CodeKind.PipelineDefinition:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, PipelineDefinitionFacets, false, true);
            case CodeKind.Validator:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, ValidationFacets, false, true);
            case CodeKind.Parser:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, ParserFacets, false, false);
            case CodeKind.Mappings:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, MappingsFacets, false, false);
            case CodeKind.InputPart:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, InputFacets, false, false);
            case CodeKind.OutputPart:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, OutputFacets, false, false);
            case CodeKind.TransportPart:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, TransportFacets, false, false);
            case CodeKind.McpTool:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.ContractEvent:
                return new KindRule(ContractEventTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.ReadModelDocument:
                return new KindRule(ReadModelTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.ReadModelPart:
                return new KindRule(ReadModelTypes, true, MarkVerb.Implements, ReadModelPartFacets, false, false);
            case CodeKind.ProcessOrchestrator:
                return new KindRule(ProcessTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.ProcessPart:
                return new KindRule(ProcessTypes, true, MarkVerb.Implements, ProcessPartFacets, false, true);
            case CodeKind.JobPart:
                return new KindRule(JobTypes, true, MarkVerb.Implements, JobPartFacets, false, true);
            case CodeKind.TypedIdentifier:
                return new KindRule(AggregateTypes, true, MarkVerb.Implements, IdentifierFacets, false, false);
            case CodeKind.AggregateState:
                return new KindRule(AggregateTypes, true, MarkVerb.Implements, AggregateStateFacets, false, false);
            case CodeKind.AggregatePart:
                return new KindRule(AggregateTypes, true, MarkVerb.Implements, AggregatePartFacets, false, false);
            case CodeKind.Repository:
                return new KindRule(AggregateTypes, true, MarkVerb.Implements, RepositoryFacets, false, false);
            case CodeKind.PersistencePart:
                return new KindRule(PersistencePartTypes, true, MarkVerb.Implements, PersistenceFacets, false, false);
            case CodeKind.PortPart:
                return new KindRule(ExternalSystemTypes, true, MarkVerb.Implements, PortPartFacets, false, false);
            case CodeKind.RuleTable:
                return new KindRule(RuleTableTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.RuleTableRow:
                return new KindRule(RuleTableTypes, true, MarkVerb.Implements, RuleTableRowFacets, false, false);
            case CodeKind.ModuleEntry:
                return new KindRule(ModuleTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.PipelineHandler:
                return new KindRule(UseCaseTypes, true, MarkVerb.Implements, NoFacets, true, true);
            case CodeKind.EventTranslator:
                return new KindRule(EventTypes, true, MarkVerb.Implements, TranslationFacets, true, true);
            case CodeKind.ModulePart:
                return new KindRule(ModuleTypes, true, MarkVerb.Implements, ContextFacets, false, true);
            case CodeKind.FrontendPart:
                return new KindRule(FrontendPartTypes, true, MarkVerb.Implements, FrontendPartFacets, false, false);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown code kind.");
        }
    }

    /// <summary>One kind's mark rule: its record types, count rule, verb, facets, and proof and presence verdicts.</summary>
    private sealed class KindRule
    {
        /// <summary>Initializes a new instance of the <see cref="KindRule"/> class.</summary>
        /// <param name="recordTypes">The record types the kind's marks name.</param>
        /// <param name="takesExactlyOne">Whether the kind takes exactly one mark.</param>
        /// <param name="verb">The verb the kind's marks use.</param>
        /// <param name="facets">The facets the kind's marks may carry.</param>
        /// <param name="provesImplementation">Whether a bare mark on the kind proves the implementation.</param>
        /// <param name="isRequired">Whether an element of the kind must carry a mark.</param>
        public KindRule(
            string[] recordTypes,
            bool takesExactlyOne,
            MarkVerb verb,
            string[] facets,
            bool provesImplementation,
            bool isRequired)
        {
            RecordTypes = recordTypes;
            TakesExactlyOne = takesExactlyOne;
            Verb = verb;
            Facets = facets;
            ProvesImplementation = provesImplementation;
            IsRequired = isRequired;
        }

        /// <summary>Gets the record types the kind's marks name.</summary>
        public IReadOnlyList<string> RecordTypes { get; }

        /// <summary>Gets a value indicating whether the kind takes exactly one mark.</summary>
        public bool TakesExactlyOne { get; }

        /// <summary>Gets the verb the kind's marks use.</summary>
        public MarkVerb Verb { get; }

        /// <summary>Gets the facets the kind's marks may carry.</summary>
        public IReadOnlyList<string> Facets { get; }

        /// <summary>Gets a value indicating whether a bare mark on the kind proves the implementation.</summary>
        public bool ProvesImplementation { get; }

        /// <summary>Gets a value indicating whether an element of the kind must carry a mark.</summary>
        public bool IsRequired { get; }
    }
}
