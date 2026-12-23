namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     One convention-derived file set <c>litespec sync</c> writes from the records:
///     the kind of facts, the stack to write for, the folder the files go in,
///     the C# namespace for .NET targets, and the closed persistence dialect (<c>marten</c> or <c>efcore</c>).
/// </summary>
/// <param name="Kind">The record facts the target writes.</param>
/// <param name="Stack">The stack the target writes for: <c>dotnet</c> writes C#, <c>svelte</c> writes TypeScript or Svelte.</param>
/// <param name="Path">The folder the target writes into, relative to the consumer root with forward slashes.</param>
/// <param name="Namespace">The C# namespace of the synced files, with <c>{Module}</c> where per-module; empty for non-.NET stacks.</param>
/// <param name="PersistenceDialect">The closed persistence dialect (<c>marten</c> or <c>efcore</c>, or empty for non-persistence targets).</param>
public sealed record SyncTarget(
    string Kind,
    string Stack,
    string Path,
    string Namespace,
    string PersistenceDialect)
{
    /// <summary>Every supported convention-derived sync kind in canonical order.</summary>
    internal static readonly IReadOnlyList<string> AllowedKinds =
    [
        "refusal-codes",
        "permissions",
        "event-decisions",
        "closed-sets",
        "module-wiring",
        "cast",
        "typed-ids",
        "aggregate-states",
        "domain-events",
        "domain-exceptions",
        "marten-repositories",
        "efcore-repositories",
        "pipeline-definitions",
        "use-case-messages",
        "webapi-transport",
        "svelte-use-case-hooks",
        "calculation-examples",
        "aggregate-transitions",
        "scenario-harness",
        "efcore-configurations",
        "marten-configurations",
        "read-models",
        "contract-events",
        "rule-tables",
        "persistence-registry",
        "validators",
        "parsers",
        "context-loaders",
        "settings-accessors",
        "aggregate-transition-guards",
        "mcp-tools",
        "read-model-projectors",
        "cross-module-readers",
        "scope-owners-and-erasers",
        "outbox-wiring",
        "reaction-dispatch",
        "process-dispatch",
        "recurring-jobs",
        "telemetry-wiring",
        "scenario-tests",
        "browser-scenario-harness",
        "command-handlers",
        "sweep-persistence",
        "query-handlers",
        "external-systems",
        "notifications",
        "screen-data-slices",
        "screen-forms",
        "screen-shells",
        "withheld-tests",
        "stored-contracts",
    ];

    /// <summary>The allowed sync kinds set for fast lookup.</summary>
    private static readonly HashSet<string> AllowedKindSet = new(AllowedKinds, StringComparer.Ordinal);

    /// <summary>Whether <paramref name="kind"/> names a supported sync target kind.</summary>
    /// <param name="kind">The candidate sync target kind.</param>
    /// <returns>True when the kind is supported; otherwise false.</returns>
    internal static bool IsKnownKind(string kind) => AllowedKindSet.Contains(kind);
}
