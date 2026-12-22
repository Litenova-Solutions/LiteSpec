using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the canonical Marten repository of every aggregate the records declare:
///     one sealed non-partial class per aggregate implementing its repository interface over
///     the <c>MartenDocumentRepository</c> base the renderer emits once per module. The base
///     holds the scoped document session and the changed-aggregate collector, keeps a
///     per-message identity map of loaded aggregates behind <c>LoadedAggregates</c> and
///     <c>Canonical</c>, loads through <c>LoadRequiredAsync</c> and
///     <c>LoadOptionalAsync</c>, and fuses staging into the collector through
///     <c>Stage</c>. The generated class declares the standard load, find, stage and
///     removal methods. Any hand-written class carrying the generated class name,
///     partial or non-partial, blocks the generated file. Loading refuses an unknown
///     identity with the aggregate's not-found domain exception, and staging and
///     removal only stage into the pipeline commit.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class MartenRepositoriesRenderer
{
    /// <summary>One canonical Marten repository the records determine for an aggregate.</summary>
    /// <param name="AggregateId">The aggregate identifier, such as <c>aggregate/lending.copy</c>.</param>
    /// <param name="Aggregate">The aggregate name in kebab-case, the name segment of its record identifier, such as copy.</param>
    /// <param name="DeclaresDeletion">Whether a command of the aggregate declares its removal, so the repository stages removals beside loads and stores.</param>
    /// <param name="NotFoundException">The aggregate's declared not-found refusal exception class name, such as CopyNotFoundDomainException.</param>
    /// <param name="IdNamespace">Optional resolved namespace of the aggregate's typed identifier; defaults to the module domain Identifiers folder when null.</param>
    /// <param name="AggregateType">Optional resolved C# aggregate class/record name; defaults to PascalCase of <paramref name="Aggregate"/>.</param>
    /// <param name="RepositoryInterface">Optional resolved C# repository interface name; defaults to <c>I{Aggregate}Repository</c>.</param>
    /// <param name="DomainNamespace">Optional resolved C# namespace declaring the aggregate type.</param>
    /// <param name="RepositoryInterfaceNamespace">Optional resolved C# namespace declaring the repository interface.</param>
    /// <param name="IdType">Optional resolved typed identifier type name; defaults to <c>{Aggregate}Id</c>.</param>
    /// <param name="ExceptionsNamespace">Optional resolved C# namespace declaring the not-found domain exception.</param>
    /// <param name="BaseRepositoryNamespace">Optional resolved Platform namespace declaring <c>MartenDocumentRepository</c>; when null, uses the module's <c>Infrastructure.Persistence</c> base.</param>
    /// <param name="CollectorNamespace">Optional resolved Platform namespace declaring <c>IChangedAggregateCollector</c>; when null, uses the module's <c>Infrastructure.Persistence</c> collector.</param>
    public sealed record MartenRepository(
        string AggregateId,
        string Aggregate,
        bool DeclaresDeletion,
        string NotFoundException,
        string? IdNamespace = null,
        string? AggregateType = null,
        string? RepositoryInterface = null,
        string? DomainNamespace = null,
        string? RepositoryInterfaceNamespace = null,
        string? IdType = null,
        string? ExceptionsNamespace = null,
        string? BaseRepositoryNamespace = null,
        string? CollectorNamespace = null);

    /// <summary>Per-model cache of parsed folder syntax trees and hand-written repository candidate trees, so each module folder is walked and parsed once per model.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ModelCache> CacheByModel = new();

    /// <summary>Holds the parsed syntax trees of one <see cref="ProjectModel" />: the folder syntax trees keyed by folder and generated-file inclusion, and the candidate trees of the hand-written repository check keyed by module folder.</summary>
    private sealed class ModelCache
    {
        /// <summary>Gets or sets the source-tree set the cached trees were built from.</summary>
        internal IReadOnlyDictionary<string, SyntaxTree>? SourceTrees { get; set; }

        /// <summary>Gets or sets the count of the source-tree set when the cached trees were built.</summary>
        internal int SourceCount { get; set; } = -1;

        /// <summary>Gets or sets the count of repository implementations when the candidate trees were built.</summary>
        internal int RepositoryImplementationCount { get; set; } = -1;

        /// <summary>Gets the parsed syntax roots by folder and generated-file inclusion, matching folder paths case-insensitively.</summary>
        internal ConcurrentDictionary<string, List<(string File, SyntaxNode Root)>> FolderTrees { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Gets the candidate trees of the hand-written repository check by module folder, matching folder paths case-insensitively.</summary>
        internal ConcurrentDictionary<string, BlockCandidateTrees> BlockTrees { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The candidate trees the hand-written repository check parses for one module folder, with the candidate files it could not read.</summary>
    private sealed class BlockCandidateTrees
    {
        /// <summary>Gets or sets the parsed candidate trees in candidate-file order.</summary>
        internal List<(string File, SyntaxNode Root)> ParsedTrees { get; set; } = [];

        /// <summary>Gets or sets the candidate files that could not be read from disk.</summary>
        internal List<string> UnreadableFiles { get; set; } = [];

        /// <summary>Gets or sets a value indicating whether enumerating the module folder failed.</summary>
        internal bool EnumerationFailed { get; set; }
    }

    /// <summary>
    ///     Renders one aggregate's canonical Marten repository as C#: an internal sealed
    ///     non-partial class over the document session and the changed-aggregate collector,
    ///     inheriting the module <c>MartenDocumentRepository</c> base, loading by identity
    ///     with the aggregate's not-found refusal exception, finding optionally, staging
    ///     through the collector-fused stage, and staging removals when deletion is declared.
    /// </summary>
    /// <param name="repository">The aggregate and its declared deletion.</param>
    /// <param name="namespace">The C# namespace of the module the repository belongs to.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(MartenRepository repository, string @namespace)
    {
        var pascal = repository.AggregateType is { Length: > 0 } explicitAggregate
            ? explicitAggregate
            : SyncNaming.ModulePascal(repository.Aggregate);
        var repoInterface = repository.RepositoryInterface is { Length: > 0 } explicitInterface
            ? explicitInterface
            : $"I{pascal}Repository";
        var idType = repository.IdType is { Length: > 0 } explicitIdType
            ? explicitIdType
            : $"{pascal}Id";
        var kebab = Naming.Kebab(repository.Aggregate);
        var variable = char.ToLowerInvariant(pascal[0]) + pascal[1..];
        var defaultDomain = @namespace + ".Domain." + Naming.PluralPascal(repository.Aggregate);
        var domain = repository.DomainNamespace is { Length: > 0 } explicitDomain
            ? explicitDomain
            : defaultDomain;
        var exceptionsNamespace = repository.ExceptionsNamespace is { Length: > 0 } explicitExceptions
            ? explicitExceptions
            : defaultDomain + ".Exceptions";
        var idNamespace = repository.IdNamespace is { Length: > 0 } explicitIdNamespace
            ? explicitIdNamespace
            : defaultDomain + ".Identifiers";
        var className = "Marten" + pascal + "Repository";
        var repositoryNamespace = @namespace + ".Infrastructure.Persistence." + Naming.PluralPascal(repository.Aggregate);
        const string collectorSimple = "IChangedAggregateCollector";
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Marten",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            domain,
            exceptionsNamespace,
            idNamespace,
        };

        if (repository.RepositoryInterfaceNamespace is { Length: > 0 } interfaceNamespace)
        {
            usings.Add(interfaceNamespace);
        }

        if (repository.BaseRepositoryNamespace is { Length: > 0 } baseRepositoryNamespace)
        {
            usings.Add(baseRepositoryNamespace);
        }

        if (repository.CollectorNamespace is { Length: > 0 } collectorNamespace)
        {
            usings.Add(collectorNamespace);
        }

        var currentNamespace = repositoryNamespace;
        var lines = new List<string>
        {
            $"namespace {currentNamespace};",
            "",
            $"/// <summary>The generated Marten repository of the {SyncNaming.EscapeXml(kebab)} aggregate ({SyncNaming.EscapeXml(repository.AggregateId)}).</summary>",
            SyncNaming.ImplementsLine(repository.AggregateId, "repository"),
            $"internal sealed class {className} : MartenDocumentRepository<{pascal}, {idType}>, {repoInterface}",
            "{",
        };

        var emitted = false;

        void BlankBefore()
        {
            if (emitted)
            {
                lines.Add("");
            }

            emitted = true;
        }

        BlankBefore();
        lines.Add($"    /// <summary>Creates a new <see cref=\"{className}\"/>.</summary>");
        lines.Add("    /// <param name=\"session\">The scoped document session the repository loads and stages through.</param>");
        lines.Add("    /// <param name=\"collector\">The collector that tracks the aggregates this repository stages.</param>");
        lines.Add($"    public {className}(IDocumentSession session, {collectorSimple} collector)");
        lines.Add("        : base(session, collector)");
        lines.Add("    {");
        lines.Add("    }");

        BlankBefore();
        lines.Add($"    /// <summary>Loads one {SyncNaming.EscapeXml(kebab)} by its identity, refusing an unknown one.</summary>");
        lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}.</returns>");
        lines.Add($"    /// <exception cref=\"{SyncNaming.EscapeXml(repository.NotFoundException)}\">No {SyncNaming.EscapeXml(kebab)} carries the identity.</exception>");
        lines.Add($"    public Task<{pascal}> GetByIdAsync({idType} id, CancellationToken cancellationToken) =>");

        lines.Add($"        LoadRequiredAsync<{repository.NotFoundException}>(id, cancellationToken);");

        BlankBefore();
        lines.Add($"    /// <summary>Loads one {SyncNaming.EscapeXml(kebab)} by its identity, or null when no stored {SyncNaming.EscapeXml(kebab)} carries it.</summary>");
        lines.Add($"    /// <param name=\"id\">The identity of the {SyncNaming.EscapeXml(kebab)}.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add($"    /// <returns>The stored {SyncNaming.EscapeXml(kebab)}, or null when none carries the identity.</returns>");
        lines.Add($"    public Task<{pascal}?> FindByIdAsync({idType} id, CancellationToken cancellationToken) =>");
        lines.Add("        LoadOptionalAsync(id, cancellationToken);");

        BlankBefore();
        lines.Add($"    /// <summary>Stages a new or changed {SyncNaming.EscapeXml(kebab)} for the pipeline commit.</summary>");
        lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to stage.</param>");
        lines.Add($"    public void Store({pascal} {variable}) => Stage({variable});");

        BlankBefore();
        lines.Add($"    /// <summary>Stages a new or changed {SyncNaming.EscapeXml(kebab)} for the pipeline commit and tracks it in the changed-aggregate collector.</summary>");
        lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to stage.</param>");
        lines.Add($"    public new void Stage({pascal} {variable}) => base.Stage({variable});");

        if (repository.DeclaresDeletion)
        {
            BlankBefore();
            lines.Add($"    /// <summary>Stages the removal of one {SyncNaming.EscapeXml(kebab)} for the pipeline commit.</summary>");
            lines.Add($"    /// <param name=\"{variable}\">The {SyncNaming.EscapeXml(kebab)} to remove.</param>");
            lines.Add($"    public void Remove({pascal} {variable}) => StageRemoval({variable});");
        }

        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), currentNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>
    ///     Renders the changed-aggregate collector contract of one module as C#: the
    ///     interface the canonical repository base stages through, collecting the
    ///     aggregates one message changed for the pipeline commit.
    /// </summary>
    /// <param name="namespace">The C# namespace of the module the collector belongs to.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCollectorInterfaceDotnet(string @namespace)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System.Collections.Generic",
        };
        var currentNamespace = $"{@namespace}.Infrastructure.Persistence";
        var lines = new List<string>
        {
            $"namespace {currentNamespace};",
            "",
            "/// <summary>Collects the aggregates one message changed, in the order staging tracked them, for the pipeline commit.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "internal interface IChangedAggregateCollector",
            "{",
            "    /// <summary>Tracks one changed aggregate for the pipeline commit.</summary>",
            "    /// <param name=\"aggregate\">The changed aggregate.</param>",
            "    void Track(object aggregate);",
            "",
            "    /// <summary>The changed aggregates tracked so far, in tracking order.</summary>",
            "    IReadOnlyCollection<object> ChangedAggregates { get; }",
            "}",
        };

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), currentNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>
    ///     Renders the tracking implementation of the changed-aggregate collector of
    ///     one module as C#: it tracks every changed aggregate of one message once,
    ///     by reference, in tracking order.
    /// </summary>
    /// <param name="namespace">The C# namespace of the module the collector belongs to.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCollectorDotnet(string @namespace)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
        };
        var currentNamespace = $"{@namespace}.Infrastructure.Persistence";
        var lines = new List<string>
        {
            $"namespace {currentNamespace};",
            "",
            "/// <summary>Tracks every changed aggregate of one message once, by reference, in tracking order.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "internal sealed class ChangedAggregateCollector : IChangedAggregateCollector",
            "{",
            "    private readonly List<object> _changed = [];",
            "    private readonly HashSet<object> _tracked = new(ReferenceEqualityComparer.Instance);",
            "",
            "    /// <inheritdoc />",
            "    public IReadOnlyCollection<object> ChangedAggregates => _changed;",
            "",
            "    /// <inheritdoc />",
            "    public void Track(object aggregate)",
            "    {",
            "        ArgumentNullException.ThrowIfNull(aggregate);",
            "",
            "        if (_tracked.Add(aggregate))",
            "        {",
            "            _changed.Add(aggregate);",
            "        }",
            "    }",
            "}",
        };

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), currentNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>
    ///     Renders the canonical Marten document repository base of one module as C#:
    ///     the abstract generic repository over the scoped document session that keeps
    ///     the per-message identity map, loads required and optional documents through
    ///     it, and fuses staging with collector tracking. A hand-written part returns
    ///     <c>Canonical</c> for a document its custom query loaded, so one message sees
    ///     one instance per identity.
    /// </summary>
    /// <param name="namespace">The C# namespace of the module the base belongs to.</param>
    /// <param name="collectorNamespace">Optional Platform namespace declaring <c>IChangedAggregateCollector</c>; when null, uses the module's own persistence namespace.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDocumentRepositoryDotnet(string @namespace, string? collectorNamespace = null)
    {
        var root = @namespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            root + ".Kernel.Domain",
            root + ".Kernel.Values",
            "Marten",
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
        };
        if (collectorNamespace is { Length: > 0 })
        {
            usings.Add(collectorNamespace);
        }
        var currentNamespace = $"{@namespace}.Infrastructure.Persistence";
        var lines = new List<string>
        {
            $"namespace {currentNamespace};",
            "",
            "/// <summary>The canonical Marten repository base: loads documents through a per-message identity map and stages changes into the session and the changed-aggregate collector together.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "/// <typeparam name=\"T\">The aggregate document type.</typeparam>",
            "/// <typeparam name=\"TId\">The aggregate identity type.</typeparam>",
            "internal abstract class MartenDocumentRepository<T, TId>",
            "    where T : class, IAggregateRootEvents",
            "    where TId : struct, ITypedId",
            "{",
            "    private readonly IDocumentSession _session;",
            "    private readonly IChangedAggregateCollector _collector;",
            "    private readonly Dictionary<TId, T> _loadedById = [];",
            "    private readonly List<T> _loaded = [];",
            "",
            "    /// <summary>Creates the canonical Marten repository base over the scoped document session and the changed-aggregate collector.</summary>",
            "    /// <param name=\"session\">The scoped document session the repository loads and stages through.</param>",
            "    /// <param name=\"collector\">The collector that tracks the aggregates this repository stages.</param>",
            "    protected MartenDocumentRepository(IDocumentSession session, IChangedAggregateCollector collector)",
            "    {",
            "        _session = session ?? throw new ArgumentNullException(nameof(session));",
            "        _collector = collector ?? throw new ArgumentNullException(nameof(collector));",
            "    }",
            "",
            "    /// <summary>The scoped document session the repository loads and stages through.</summary>",
            "    protected IDocumentSession Session => _session;",
            "",
            "    /// <summary>The collector that tracks the aggregates this repository stages.</summary>",
            "    protected IChangedAggregateCollector Collector => _collector;",
            "",
            "    /// <summary>The aggregates loaded in this message, in load order; one identity loads one canonical instance.</summary>",
            "    public IReadOnlyCollection<T> LoadedAggregates => _loaded;",
        };
        AddBaseMethodsOf(lines);
        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), currentNamespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        fileLines.Add("");
        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>Adds the identity-map, load, stage and removal methods of the canonical repository base.</summary>
    /// <param name="lines">The output lines to append the methods to.</param>
    private static void AddBaseMethodsOf(List<string> lines)
    {
        lines.Add("");
        lines.Add("    /// <summary>Returns the canonical loaded instance for an identity, recording the aggregate on first load; a hand-written part returns this for a document its custom query loaded.</summary>");
        lines.Add("    /// <param name=\"id\">The identity of the document.</param>");
        lines.Add("    /// <param name=\"aggregate\">The loaded document.</param>");
        lines.Add("    /// <returns>The canonical loaded instance for the identity.</returns>");
        lines.Add("    protected T Canonical(TId id, T aggregate)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(aggregate);");
        lines.Add("");
        lines.Add("        if (_loadedById.TryGetValue(id, out var loaded))");
        lines.Add("        {");
        lines.Add("            return loaded;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        _loadedById.Add(id, aggregate);");
        lines.Add("        _loaded.Add(aggregate);");
        lines.Add("");
        lines.Add("        return aggregate;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Loads one document by its identity through the identity map, or null when no stored document carries it.</summary>");
        lines.Add("    /// <param name=\"id\">The identity of the document.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The canonical loaded document, or null when none carries the identity.</returns>");
        lines.Add("    protected async Task<T?> LoadOptionalAsync(TId id, CancellationToken cancellationToken)");
        lines.Add("    {");
        lines.Add("        if (_loadedById.TryGetValue(id, out var loaded))");
        lines.Add("        {");
        lines.Add("            return loaded;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        var document = await Session.LoadAsync<T>(id, cancellationToken).ConfigureAwait(false);");
        lines.Add("");
        lines.Add("        return document is null ? null : Canonical(id, document);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Loads one document by its identity through the identity map, refusing an unknown one.</summary>");
        lines.Add("    /// <typeparam name=\"TException\">The not-found refusal exception of the document type.</typeparam>");
        lines.Add("    /// <param name=\"id\">The identity of the document.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The canonical loaded document.</returns>");
        lines.Add("    /// <exception cref=\"TException\">No document carries the identity.</exception>");
        lines.Add("    protected async Task<T> LoadRequiredAsync<TException>(TId id, CancellationToken cancellationToken)");
        lines.Add("        where TException : Exception, new() =>");
        lines.Add("        await LoadOptionalAsync(id, cancellationToken).ConfigureAwait(false)");
        lines.Add("            ?? throw new TException();");

        lines.Add("");
        lines.Add("    /// <summary>Stages a new or changed document for the pipeline commit and tracks it in the changed-aggregate collector.</summary>");
        lines.Add("    /// <param name=\"aggregate\">The document to stage.</param>");
        lines.Add("    protected void Stage(T aggregate)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(aggregate);");
        lines.Add("        Session.Store(aggregate);");
        lines.Add("        Collector.Track(aggregate);");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Stages the removal of one document for the pipeline commit.</summary>");
        lines.Add("    /// <param name=\"aggregate\">The document to remove.</param>");
        lines.Add("    protected void StageRemoval(T aggregate)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(aggregate);");
        lines.Add("        Session.Delete(aggregate);");
        lines.Add("    }");
    }

    /// <summary>
    ///     Collects one generated repository file for each Marten-backed aggregate of the target
    ///     module, plus the canonical repository base file once per module that has a generated
    ///     repository: the consumer declares Marten as its .NET ORM. A hand-written repository
    ///     under another class name replaces the standard repository and blocks its file; any
    ///     hand-written class carrying the generated class name, partial or non-partial, also
    ///     blocks its file. A generated file from an earlier sync is the standard repository
    ///     itself, not an override, so it never blocks the next render.
    /// </summary>
    /// <param name="model">The built project model holding the aggregate and use case records.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        if (!string.Equals(model.Config.DotnetPersistenceOrm, "marten", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var bypass = SyncPlan.CurrentOptions.BypassSuppression;
        const string classPrefix = "Marten";
        const bool emitBases = true;
        var emittedBases = new HashSet<string>(StringComparer.Ordinal);
        var platformBaseNamespace = PlatformTypeLocator.ResolvePlatformTypeNamespace(model, "MartenDocumentRepository");
        var platformCollectorNamespace = PlatformTypeLocator.ResolvePlatformTypeNamespace(model, "IChangedAggregateCollector");

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);
            var module = record.Module!;

            if (!SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var folder = SyncPlan.ResolveCaseInsensitivePath(
                moduleFolder,
                "Infrastructure",
                "Persistence",
                Naming.PluralPascal(name));
            var generatedName = classPrefix + SyncNaming.ModulePascal(name) + "Repository";
            var targetFile = Path.Combine(folder, $"{generatedName}.generated.cs");

            if (!TryFindAggregateAndRepository(model, moduleFolder, pascal, out var aggregateType, out var aggregateNs, out var repoInterface, out var repoInterfaceNs))
            {
                RecordAudit(model, module, record.Id, targetFile, "shape-refused", null, "shape-gate", "The aggregate type or its repository interface is not declared under Domain or Ports.");
                continue;
            }

            generatedName = classPrefix + aggregateType + "Repository";
            targetFile = Path.Combine(folder, $"{generatedName}.generated.cs");
            var (blocked, trigger) = BlockReasonOf(model, pascal, repoInterface, generatedName, moduleFolder);

            if (blocked && !bypass)
            {
                RecordAudit(
                    model,
                    module,
                    record.Id,
                    targetFile,
                    "suppressed",
                    null,
                    trigger,
                    trigger == "partial-companion"
                        ? "A hand-written partial repository class carries the generated class name."
                        : trigger == "non-partial-type"
                            ? "A hand-written repository class carries the generated class name."
                            : "A hand-written repository already implements the repository interface or replaces the standard repository.");
                continue;
            }

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var idType = aggregateType + "Id";
            var defaultIdNamespace = SyncPlan.TypedIdNamespaceOf(model, target, module, name);
            var idNamespace = PlatformTypeLocator.ResolveNamespace(model, idType, defaultIdNamespace);
            var notFoundException = NotFoundExceptionName(model, record, name);
            var exceptionsNamespace = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder: null, notFoundException, ignoreCase: true);

            files.Add(new SyncPlan.SyncedFile(
                targetFile,
                RenderDotnet(
                    new MartenRepository(
                        record.Id,
                        name,
                        DeclaresDeletion(model, record),
                        notFoundException,
                        idNamespace,
                        aggregateType,
                        repoInterface,
                        aggregateNs,
                        repoInterfaceNs,
                        idType,
                        exceptionsNamespace,
                        platformBaseNamespace,
                        platformCollectorNamespace),
                    moduleNamespace)));

            if (emitBases && emittedBases.Add(module))
            {
                var persistenceFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Infrastructure", "Persistence");
                var baseNamespace = moduleNamespace + ".Infrastructure.Persistence";
                var baseFiles = new List<(string FileName, string TypeName, string Content)>();

                if (platformCollectorNamespace is null)
                {
                    baseFiles.Add(("IChangedAggregateCollector.generated.cs", "IChangedAggregateCollector", RenderCollectorInterfaceDotnet(moduleNamespace)));
                    baseFiles.Add(("ChangedAggregateCollector.generated.cs", "ChangedAggregateCollector", RenderCollectorDotnet(moduleNamespace)));
                }

                if (platformBaseNamespace is null)
                {
                    baseFiles.Add(("MartenDocumentRepository.generated.cs", "MartenDocumentRepository", RenderDocumentRepositoryDotnet(moduleNamespace, platformCollectorNamespace)));
                }

                foreach (var (fileName, typeName, content) in baseFiles)
                {
                    var basePath = Path.Combine(moduleFolder, "Infrastructure", "Persistence", fileName);

                    if (!bypass && HandWrittenBaseSuppressorOf(model, persistenceFolder, baseNamespace, typeName) is { } baseSuppressor)
                    {
                        RecordAudit(model, module, record.Id, basePath, "suppressed", baseSuppressor.Path, baseSuppressor.Trigger, $"A hand-written type '{typeName}' suppresses the generated base type.");
                        continue;
                    }

                    files.Add(new SyncPlan.SyncedFile(basePath, content));
                }
            }
        }
    }

    /// <summary>The hand-written file that suppresses one generated base type of a module, if one stands in the Persistence folder: the type file name itself, or any non-generated file declaring the type in the base namespace, partial or non-partial. Each base type is suppressed independently.</summary>
    /// <param name="model">The built project model holding the code read.</param>
    /// <param name="persistenceFolder">The resolved Persistence folder of the module.</param>
    /// <param name="baseNamespace">The namespace the generated base type belongs to.</param>
    /// <param name="typeName">The generated base type name.</param>
    /// <returns>The suppressor path and its trigger, or null when no hand-written file suppresses the base type.</returns>
    private static (string Path, string Trigger)? HandWrittenBaseSuppressorOf(ProjectModel model, string persistenceFolder, string baseNamespace, string typeName)
    {
        var named = Path.Combine(persistenceFolder, typeName + ".cs");

        if (File.Exists(named) && !SyncPlan.IsDeletedPath(named))
        {
            var verdict = DeclaresBaseTypeOfFile(named, typeName, baseNamespace);

            return (named, verdict is true ? "partial-companion" : verdict is false ? "non-partial-type" : "file-name");
        }

        foreach (var (file, root) in EnumerateFolderSyntaxTrees(model, persistenceFolder, includeGenerated: false))
        {
            if (DeclaresBaseTypeOf(root, typeName, baseNamespace) is { } scanVerdict)
            {
                return (file, scanVerdict ? "partial-companion" : "non-partial-type");
            }
        }

        return null;
    }

    /// <summary>Whether one file declares the named base type in the base namespace: true for a partial-only declaration, false when a non-partial declaration stands, and null when the file declares no such type or cannot be read.</summary>
    /// <param name="file">The file to read.</param>
    /// <param name="typeName">The type name to find.</param>
    /// <param name="baseNamespace">The namespace the declaration must sit in.</param>
    /// <returns>The partial verdict, or null.</returns>
    private static bool? DeclaresBaseTypeOfFile(string file, string typeName, string baseNamespace)
    {
        try
        {
            return DeclaresBaseTypeOf(CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot(), typeName, baseNamespace);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Whether a syntax root declares the named base type in the base namespace without <c>partial</c>: true for a partial-only declaration, false when a non-partial declaration stands, and null when no such type is declared.</summary>
    /// <param name="root">The parsed file root.</param>
    /// <param name="typeName">The type name to find.</param>
    /// <param name="baseNamespace">The namespace the declaration must sit in.</param>
    /// <returns>The partial verdict, or null.</returns>
    private static bool? DeclaresBaseTypeOf(SyntaxNode root, string typeName, string baseNamespace)
    {
        bool? verdict = null;

        foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal)
                || !string.Equals(EnclosingNamespaceOf(declaration), baseNamespace, StringComparison.Ordinal))
            {
                continue;
            }

            var partial = declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
            verdict = partial ? verdict ?? true : false;

            if (!partial)
            {
                return false;
            }
        }

        return verdict;
    }

    /// <summary>Records one audit entry for a Marten repository the sync plan suppressed or refused.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The aggregate record identifier.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="status">The audit status: suppressed or shape-refused.</param>
    /// <param name="suppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression or refusal trigger.</param>
    /// <param name="reason">The suppression or refusal reason.</param>
    private static void RecordAudit(ProjectModel model, string module, string recordId, string targetPath, string status, string? suppressorPath, string trigger, string reason) =>
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            "marten-repositories",
            module,
            recordId,
            RelativePathOf(model, targetPath),
            status,
            suppressorPath is null ? null : RelativePathOf(model, suppressorPath),
            trigger,
            reason));

    /// <summary>The consumer-relative path of one absolute file path, with forward slashes.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="path">The absolute file path.</param>
    /// <returns>The relative path text.</returns>
    private static string RelativePathOf(ProjectModel model, string path) =>
        Path.GetRelativePath(model.Config.Root, path).Replace('\\', '/');

    /// <summary>The use-case verbs that declare the removal of the aggregate they write.</summary>
    private static readonly HashSet<string> DeletionVerbs = new(StringComparer.Ordinal) { "remove", "delete", "erase" };

    /// <summary>
    ///     Verifies via Roslyn that both the domain aggregate type (<c>class</c> or <c>record</c> under
    ///     <c>{moduleFolder}/Domain/</c>) and its repository interface (<c>I{Aggregate}Repository</c> under
    ///     <c>{moduleFolder}/Domain/</c> or <c>{moduleFolder}/Ports/</c>) exist, matching names case-insensitively.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="pascal">The PascalCase aggregate name.</param>
    /// <param name="aggregateType">The actual declared aggregate type name.</param>
    /// <param name="aggregateNamespace">The declared namespace of the aggregate type.</param>
    /// <param name="repositoryInterface">The actual declared repository interface name.</param>
    /// <param name="repositoryInterfaceNamespace">The declared namespace of the repository interface.</param>
    /// <returns>True when both the aggregate type and repository interface exist; otherwise false.</returns>
    private static bool TryFindAggregateAndRepository(
        ProjectModel model,
        string moduleFolder,
        string pascal,
        out string aggregateType,
        out string? aggregateNamespace,
        out string repositoryInterface,
        out string? repositoryInterfaceNamespace)
    {
        aggregateType = "";
        aggregateNamespace = null;
        repositoryInterface = "";
        repositoryInterfaceNamespace = null;

        var domainRoot = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain");
        var portsRoot = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Ports");
        var expectedInterface = "I" + pascal + "Repository";

        foreach (var (_, root) in EnumerateFolderSyntaxTrees(model, domainRoot, includeGenerated: false))
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                if (declaration is ClassDeclarationSyntax or RecordDeclarationSyntax
                    && string.Equals(declaration.Identifier.ValueText, pascal, StringComparison.OrdinalIgnoreCase))
                {
                    aggregateType = declaration.Identifier.ValueText;
                    aggregateNamespace = EnclosingNamespaceOf(declaration);
                }
                else if (declaration is InterfaceDeclarationSyntax
                    && string.Equals(declaration.Identifier.ValueText, expectedInterface, StringComparison.OrdinalIgnoreCase))
                {
                    repositoryInterface = declaration.Identifier.ValueText;
                    repositoryInterfaceNamespace = EnclosingNamespaceOf(declaration);
                }
            }
        }

        if (aggregateType.Length == 0)
        {
            return false;
        }

        if (repositoryInterface.Length == 0)
        {
            foreach (var (_, root) in EnumerateFolderSyntaxTrees(model, portsRoot, includeGenerated: false))
            {
                foreach (var declaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax
                        || !string.Equals(declaration.Identifier.ValueText, expectedInterface, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    repositoryInterface = declaration.Identifier.ValueText;
                    repositoryInterfaceNamespace = EnclosingNamespaceOf(declaration);
                    break;
                }

                if (repositoryInterface.Length > 0)
                {
                    break;
                }
            }
        }

        return repositoryInterface.Length > 0;
    }

    /// <summary>
    ///     Whether a hand-written repository blocks the generated repository, and why: a
    ///     class under another name directly or indirectly implementing
    ///     <c>I{Aggregate}Repository</c> replaces the standard repository, and any hand-written
    ///     class carrying the generated class name, partial or non-partial, blocks its file
    ///     because a second declaration beside it would not compile.
    /// </summary>
    /// <param name="model">The built project model holding the code read.</param>
    /// <param name="pascal">The aggregate name in PascalCase.</param>
    /// <param name="actualInterface">The declared repository interface name.</param>
    /// <param name="generatedName">The generated repository class name.</param>
    /// <param name="moduleFolder">The resolved folder of the aggregate's module.</param>
    /// <returns>True with the block trigger when a hand-written repository replaces the standard one; otherwise false with an empty trigger.</returns>
    private static (bool Blocked, string Trigger) BlockReasonOf(
        ProjectModel model,
        string pascal,
        string actualInterface,
        string generatedName,
        string moduleFolder)
    {
        var candidateTrees = SyncPlan.CurrentOptions.DeletedPaths is { Count: > 0 }
            ? BuildBlockCandidateTrees(model, moduleFolder)
            : GetModelCache(model).BlockTrees.GetOrAdd(moduleFolder, _ => BuildBlockCandidateTrees(model, moduleFolder));

        if (candidateTrees.EnumerationFailed)
        {
            return (true, "interface-impl");
        }

        if (candidateTrees.UnreadableFiles.Any(file =>
            string.Equals(Path.GetFileNameWithoutExtension(file), generatedName, StringComparison.OrdinalIgnoreCase)))
        {
            return (true, "interface-impl");
        }

        var parsedTrees = candidateTrees.ParsedTrees;

        var targetInterfaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "I" + pascal + "Repository",
            actualInterface,
        };
        var interfaces = new List<(string Name, List<string> BaseNames)>();

        foreach (var (_, root) in parsedTrees)
        {
            foreach (var iface in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (iface.Parent is TypeDeclarationSyntax || iface.BaseList is null)
                {
                    continue;
                }

                interfaces.Add((
                    iface.Identifier.ValueText,
                    [.. iface.BaseList.Types.Select(entry => SimpleTypeNameOf(entry.Type)).Where(name => name.Length > 0)]));
            }
        }

        var expanded = true;

        while (expanded)
        {
            expanded = false;

            foreach (var (ifaceName, baseNames) in interfaces)
            {
                if (baseNames.Any(baseName => targetInterfaces.Contains(baseName))
                    && targetInterfaces.Add(ifaceName))
                {
                    expanded = true;
                }
            }
        }

        foreach (var implementation in model.Code.RepositoryImplementations.Where(implementation =>
            targetInterfaces.Contains(implementation.Interface)
            && !Path.GetFileName(implementation.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            && IsUnderFolder(implementation.File, moduleFolder)
            && !SyncPlan.IsDeletedPath(implementation.File)))
        {
            if (!string.Equals(implementation.Class, generatedName, StringComparison.OrdinalIgnoreCase))
            {
                return (true, "interface-impl");
            }
        }

        foreach (var (_, root) in parsedTrees)
        {
            foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (type.Parent is TypeDeclarationSyntax
                    || type is not (ClassDeclarationSyntax or RecordDeclarationSyntax))
                {
                    continue;
                }

                if (!string.Equals(type.Identifier.ValueText, generatedName, StringComparison.OrdinalIgnoreCase))
                {
                    if (type.BaseList is not null
                        && type.BaseList.Types.Any(entry => targetInterfaces.Contains(SimpleTypeNameOf(entry.Type))))
                    {
                        return (true, "interface-impl");
                    }

                    continue;
                }

                return type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                    ? (true, "partial-companion")
                    : (true, "non-partial-type");
            }
        }

        return (false, "");
    }

    /// <summary>Gets the per-model cache of parsed folder trees, clearing trees built from a superseded source-tree set or repository implementation list.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The per-model cache.</returns>
    private static ModelCache GetModelCache(ProjectModel model)
    {
        var cache = CacheByModel.GetOrCreateValue(model);
        var sourceTrees = model.SourceTrees;
        var implementationCount = model.Code.RepositoryImplementations.Count;
        var sourcesStale = !ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count;
        var implementationsStale = cache.RepositoryImplementationCount != implementationCount;

        if (sourcesStale || implementationsStale)
        {
            lock (cache)
            {
                if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
                {
                    cache.FolderTrees.Clear();
                    cache.BlockTrees.Clear();
                    cache.SourceTrees = sourceTrees;
                    cache.SourceCount = sourceTrees.Count;
                    cache.RepositoryImplementationCount = implementationCount;
                }
                else if (cache.RepositoryImplementationCount != implementationCount)
                {
                    cache.BlockTrees.Clear();
                    cache.RepositoryImplementationCount = implementationCount;
                }
            }
        }

        return cache;
    }

    /// <summary>Builds the candidate trees of one module folder for the hand-written repository check: the non-generated C# files under the folder, the repository implementations under the folder, and the matching source trees, parsed in candidate-file order.</summary>
    /// <param name="model">The built project model holding the code read.</param>
    /// <param name="moduleFolder">The resolved folder of the aggregate's module.</param>
    /// <returns>The parsed candidate trees, the candidate files it could not read, and whether enumerating the folder failed.</returns>
    private static BlockCandidateTrees BuildBlockCandidateTrees(ProjectModel model, string moduleFolder)
    {
        var candidateTrees = new BlockCandidateTrees();
        var candidateFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(moduleFolder))
        {
            try
            {
                foreach (var file in EnumerateCSharpSourceFiles(moduleFolder))
                {
                    candidateFiles.Add(Path.GetFullPath(file));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                candidateTrees.EnumerationFailed = true;
                return candidateTrees;
            }
        }

        foreach (var implementation in model.Code.RepositoryImplementations.Where(implementation =>
            !Path.GetFileName(implementation.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            && IsUnderFolder(implementation.File, moduleFolder)
            && !SyncPlan.IsDeletedPath(implementation.File)))
        {
            candidateFiles.Add(Path.GetFullPath(implementation.File));
        }

        var normalizedSourceTrees = SyncPlan.GetNormalizedSourceTrees(model);
        var treeLookup = normalizedSourceTrees.Lookup;

        foreach (var (normalized, _) in normalizedSourceTrees.SortedEntries)
        {
            if (SyncPlan.IsDeletedPath(normalized))
            {
                continue;
            }

            if (!Path.GetFileName(normalized).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && IsUnderFolder(normalized, moduleFolder))
            {
                candidateFiles.Add(normalized);
            }
        }

        foreach (var file in candidateFiles.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (!SyncPlan.IsDeletedPath(file) && treeLookup.TryGetValue(file, out var cachedTree))
            {
                candidateTrees.ParsedTrees.Add((file, cachedTree.GetRoot()));
                continue;
            }

            if (!File.Exists(file))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                candidateTrees.UnreadableFiles.Add(file);
                continue;
            }

            candidateTrees.ParsedTrees.Add((file, CSharpSyntaxTree.ParseText(text).GetRoot()));
        }

        return candidateTrees;
    }

    /// <summary>Enumerates syntax roots for all C# files under <paramref name="folder" /> and matching <see cref="ProjectModel.SourceTrees" />.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="folder">The directory to scan.</param>
    /// <param name="includeGenerated">Whether to include <c>*.generated.cs</c> files.</param>
    /// <returns>The parsed file path and root syntax node pairs in deterministic order.</returns>
    private static List<(string File, SyntaxNode Root)> EnumerateFolderSyntaxTrees(ProjectModel model, string folder, bool includeGenerated)
    {
        if (SyncPlan.CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            return BuildFolderSyntaxTrees(model, folder, includeGenerated);
        }

        var cache = GetModelCache(model);
        var key = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + (includeGenerated ? "|generated" : "|hand-written");

        return cache.FolderTrees.GetOrAdd(key, _ => BuildFolderSyntaxTrees(model, folder, includeGenerated));
    }

    /// <summary>Builds the syntax roots of the C# files under <paramref name="folder" /> and the matching normalized source trees, in disk-file then source-tree order.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="folder">The directory to scan.</param>
    /// <param name="includeGenerated">Whether to include <c>*.generated.cs</c> files.</param>
    /// <returns>The parsed file path and root syntax node pairs in deterministic order.</returns>
    private static List<(string File, SyntaxNode Root)> BuildFolderSyntaxTrees(ProjectModel model, string folder, bool includeGenerated)
    {
        var results = new List<(string File, SyntaxNode Root)>();
        var normalizedSourceTrees = SyncPlan.GetNormalizedSourceTrees(model);
        var treeLookup = normalizedSourceTrees.Lookup;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(folder))
        {
            IEnumerable<string> files;

            try
            {
                files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                files = [];
            }

            foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
            {
                var full = Path.GetFullPath(file);

                if ((!includeGenerated && Path.GetFileName(full).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                    || !seen.Add(full))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(folder, full);
                var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

                if (segments.Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (!SyncPlan.IsDeletedPath(full) && treeLookup.TryGetValue(full, out var cachedTree))
                {
                    results.Add((full, cachedTree.GetRoot()));
                    continue;
                }

                try
                {
                    results.Add((full, CSharpSyntaxTree.ParseText(File.ReadAllText(full)).GetRoot()));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Ignore unreadable files.
                }
            }
        }

        foreach (var (normalized, tree) in normalizedSourceTrees.SortedEntries)
        {
            if ((!includeGenerated && Path.GetFileName(normalized).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                || !IsUnderFolder(normalized, folder)
                || !seen.Add(normalized))
            {
                continue;
            }

            results.Add((normalized, tree.GetRoot()));
        }

        return results;
    }

    /// <summary>Extracts the simple identifier from a type syntax node.</summary>
    /// <param name="type">The type syntax node.</param>
    /// <returns>The simple type name, or an empty string.</returns>
    private static string SimpleTypeNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleTypeNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleTypeNameOf(alias.Name),
        _ => "",
    };

    /// <summary>Returns the dotted namespace enclosing <paramref name="node" />, or null when none wraps it.</summary>
    /// <param name="node">The syntax node to inspect.</param>
    /// <returns>The enclosing namespace text, or null.</returns>
    private static string? EnclosingNamespaceOf(SyntaxNode node)
    {
        var parts = node.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .Reverse()
            .Where(part => part.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
    }

    /// <summary>Enumerates non-generated C# source files under a module folder, skipping build output folders.</summary>
    /// <param name="moduleFolder">The resolved module folder.</param>
    /// <returns>The non-generated C# file paths under the module folder.</returns>
    private static IEnumerable<string> EnumerateCSharpSourceFiles(string moduleFolder)
    {
        foreach (var file in Directory.EnumerateFiles(moduleFolder, "*.cs", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = Path.GetRelativePath(moduleFolder, file);
            var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

            if (segments.Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            yield return file;
        }
    }

    /// <summary>Whether a file sits under a folder.</summary>
    /// <param name="file">The file path under test.</param>
    /// <param name="folder">The folder path.</param>
    /// <returns>True when the file path lies under the folder path.</returns>
    private static bool IsUnderFolder(string file, string folder)
    {
        var root = Path.GetFullPath(folder);
        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;

        return Path.GetFullPath(file).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     The exception class name of the aggregate's declared not-found refusal: the refusal
    ///     the aggregate's refusal set declares for an unknown identity, named as the domain
    ///     exception shells name it. An aggregate-specific name, such as <c>copy-unknown</c>,
    ///     wins over the generic <c>not-found</c> name; when the aggregate declares neither,
    ///     the name derives from the generic not-found refusal.
    /// </summary>
    /// <param name="model">The built project model holding the refusal sets.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <param name="name">The aggregate name in kebab-case.</param>
    /// <returns>The not-found refusal exception class name.</returns>
    private static string NotFoundExceptionName(ProjectModel model, Record aggregate, string name)
    {
        var kebab = Naming.Kebab(name);
        string? generic = null;

        foreach (RefusalEntry entry in model.RefusalSets)
        {
            if (entry.Aggregate is not { Length: > 0 } folder
                || !string.Equals(entry.Module, aggregate.Module, StringComparison.Ordinal)
                || !(string.Equals(folder, name, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(folder, Naming.PluralKebab(name), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var refusalName = entry.Code.Contains('.', StringComparison.Ordinal)
                ? entry.Code[(entry.Code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : entry.Code;

            if (refusalName == kebab + "-not-found" || refusalName == kebab + "-unknown")
            {
                return DomainExceptionsRenderer.NameOf(name, refusalName);
            }

            if (refusalName is "not-found" or "unknown")
            {
                generic ??= refusalName;
            }
        }

        return DomainExceptionsRenderer.NameOf(name, generic ?? "not-found");
    }

    /// <summary>
    ///     Whether deletion of the aggregate is declared: a command use case writing the aggregate
    ///     whose name opens with a removal verb.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="aggregate">The aggregate record.</param>
    /// <returns>True when a removal command writes the aggregate.</returns>
    private static bool DeclaresDeletion(ProjectModel model, Record aggregate) =>
        model.Records.Any(record =>
            record.Type == RecordTypes.UseCase
            && !record.Derived
            && record.Field(RecordFields.Kind) == "command"
            && record.Ids(RecordFields.Writes).Contains(aggregate.Id, StringComparer.Ordinal)
            && Identifiers.TrySplit(record.Id, out _, out _, out var useCaseName)
            && DeletionVerbs.Contains(useCaseName.Split('-')[0]));
}

// The renderer and the sync plan part it implements share one file, one per sync kind.
#pragma warning disable SA1402
/// <summary>The canonical Marten repositories part of the sync plan: the files the marten-repositories target renders.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated Marten repository files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectMartenRepositories(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        MartenRepositoriesRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
