using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The code with no record behind one finding each: a use-case folder holding a command or
///     query message and its handler with no use case record, an event handler with no reaction
///     record, and a job host with no job record. The folders and classes it names cover their
///     per-class mark findings, so one gap reads as one finding. The class also judges parity
///     between the declared domain exceptions, domain events and domain policies and the types
///     the Domain code implements for each aggregate, and reports C# files that declare no type.
/// </summary>
/// <follows>litespec/core/layers#implement-only-declared-behavior</follows>
internal sealed class UnrecordedCode
{
    /// <summary>Initializes a new instance of the <see cref="UnrecordedCode" /> class.</summary>
    /// <param name="config">The consumer configuration that maps each file to its module folder.</param>
    /// <param name="folders">The use-case folders with no use case record.</param>
    /// <param name="triggers">The event handlers and job hosts with no record.</param>
    private UnrecordedCode(ConsumerConfig config, List<UnrecordedFolder> folders, List<UnrecordedTrigger> triggers)
    {
        Config = config;
        Folders = folders;
        Triggers = triggers;
        FolderKeys = folders.Select(folder => folder.Key).ToHashSet(StringComparer.Ordinal);
        TriggerClasses = triggers.Select(trigger => (trigger.File, trigger.Class)).ToHashSet();
    }

    /// <summary>Gets the consumer configuration that maps each file to its module folder.</summary>
    private ConsumerConfig Config { get; }

    /// <summary>Gets the use-case folders with no use case record, in read order.</summary>
    internal IReadOnlyList<UnrecordedFolder> Folders { get; }

    /// <summary>Gets the event handlers and job hosts with no record, in read order.</summary>
    internal IReadOnlyList<UnrecordedTrigger> Triggers { get; }

    /// <summary>Gets the implied record ids of the unrecorded folders, one per folder.</summary>
    private HashSet<string> FolderKeys { get; }

    /// <summary>Gets the file and class of each unrecorded event handler and job host.</summary>
    private HashSet<(string File, string Class)> TriggerClasses { get; }

    /// <summary>
    ///     Finds every unrecorded folder, event handler and job host: an Application use-case
    ///     folder holding a handler with a message counts when its implied use case names no
    ///     written record and no mark in the folder names a written use case; an event handler
    ///     or job host the reader recognized counts when no mark on it names a written record
    ///     and no written record carries its derived name. A trigger pointing at a written
    ///     record stays per-class: the mark checks judge whether the named type fits, and a
    ///     read-model projection keeps its read-model mark untouched.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record, handler, reaction and job.</param>
    /// <returns>The unrecorded folders and triggers.</returns>
    internal static UnrecordedCode Find(ProjectModel model)
    {
        var folders = FindFolders(model);
        var triggers = FindTriggers(model, model.Code.Reactions.Select(reaction => (reaction.Class, reaction.File, reaction.Line, reaction.RecordId, false)).ToList());
        triggers.AddRange(FindTriggers(model, model.Code.Jobs.Select(job => (job.Class, job.File, job.Line, job.RecordId, true)).ToList()));

        return new UnrecordedCode(model.Config, folders, triggers);
    }

    /// <summary>Whether the element sits in an unrecorded folder or is an unrecorded trigger, so its mark findings stay silent.</summary>
    /// <param name="element">The marked code element under test.</param>
    /// <returns>True when an unrecorded folder or trigger covers the element.</returns>
    internal bool Covers(MarkedElement element) =>
        TriggerClasses.Contains((element.File, element.Class))
        || (FolderKeyOf(Config, element.File) is { } key && FolderKeys.Contains(key));

    /// <summary>Whether the stray mark sits in an unrecorded folder or on an unrecorded trigger, so its mark finding stays silent.</summary>
    /// <param name="stray">The stray mark under test.</param>
    /// <returns>True when an unrecorded folder or trigger covers the stray mark.</returns>
    internal bool Covers(StrayMark stray) =>
        TriggerClasses.Contains((stray.File, stray.Class))
        || (FolderKeyOf(Config, stray.File) is { } key && FolderKeys.Contains(key));

    /// <summary>
    ///     Finds every Application use-case folder holding a handler with a message whose implied
    ///     use case names no written record and no mark in the folder names a written use case,
    ///     once per folder. A folder whose implied name already names a written use case keeps its
    ///     per-class marks: the record states the behavior, so a missing or mistyped mark is the gap.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and handler.</param>
    /// <returns>The unrecorded folders, in handler read order.</returns>
    private static List<UnrecordedFolder> FindFolders(ProjectModel model)
    {
        var folders = new List<UnrecordedFolder>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var handler in model.Code.Handlers)
        {
            if (handler.MessageType.Length == 0
                || !string.Equals(SourceRoots.LayerOf(model.Config, handler.File), "Application", StringComparison.Ordinal)
                || FolderKeyOf(model.Config, handler.File) is not { } key)
            {
                continue;
            }

            if (!seen.Add(key))
            {
                continue;
            }

            if (RecordedUseCase(model, key))
            {
                continue;
            }

            folders.Add(FolderOf(model, handler, key));
        }

        return folders;
    }

    /// <summary>Whether the implied use case names a written record, by id or by name, or a mark in its folder names a written use case.</summary>
    /// <param name="model">The loaded project model that holds every record and mark.</param>
    /// <param name="key">The implied use case id of the folder.</param>
    /// <returns>True when a written use case states the behavior or a mark in the folder names one.</returns>
    private static bool RecordedUseCase(ProjectModel model, string key)
    {
        if (model.ById.TryGetValue(key, out var record) && record.Type == RecordTypes.UseCase)
        {
            return true;
        }

        if (Identifiers.TrySplit(key, out _, out _, out var name)
            && model.RecordsByName[name].Any(candidate => candidate.Type == RecordTypes.UseCase))
        {
            return true;
        }

        foreach (var element in model.Code.Elements)
        {
            if (FolderKeyOf(model.Config, element.File) == key
                && element.Marks.Any(mark => mark.Verb == MarkVerb.Implements && NamesRecord(model, mark.RecordId, RecordTypes.UseCase)))
            {
                return true;
            }
        }

        foreach (var stray in model.Code.StrayMarks)
        {
            if (FolderKeyOf(model.Config, stray.File) == key
                && stray.Marks.Any(mark => mark.Verb == MarkVerb.Implements && NamesRecord(model, mark.RecordId, RecordTypes.UseCase)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The unrecorded folder of one handler: its display folder, message type, implied record id and record path.</summary>
    /// <param name="model">The loaded project model that holds the behavior docs root.</param>
    /// <param name="handler">The first handler read in the folder.</param>
    /// <param name="key">The implied use case id of the folder.</param>
    /// <returns>The unrecorded folder behind the finding.</returns>
    private static UnrecordedFolder FolderOf(ProjectModel model, CodeHandler handler, string key)
    {
        var segments = SourceRoots.ModulePath(model.Config, handler.File)!;
        var folder = "Application/" + string.Join("/", segments[1..^1]);
        var aggregates = segments.Length >= 4 ? Naming.Kebab(segments[1]) : null;
        var path = RecordPathOf(model, key, aggregates);

        return new UnrecordedFolder(
            key,
            folder,
            handler.MessageType,
            key,
            path,
            handler.File,
            handler.Line,
            $"Use-case folder '{folder}' holds message '{handler.MessageType}' with no use case record; write the record at '{path}', or delete the code.");
    }

    /// <summary>The record path the implied use case would have: its module file, under its aggregates folder when the code folder names one.</summary>
    /// <param name="model">The loaded project model that holds the behavior docs root.</param>
    /// <param name="key">The implied use case id of the folder.</param>
    /// <param name="aggregates">The aggregates folder, or null for a module-level use case.</param>
    /// <returns>The record path under the behavior docs root, with forward slashes.</returns>
    private static string RecordPathOf(ProjectModel model, string key, string? aggregates)
    {
        Identifiers.TrySplit(key, out _, out var home, out var name);

        var middle = aggregates is not null ? $"aggregates/{aggregates}/" : "";

        return $"{BehaviorPrefix(model)}/modules/{home}/{middle}use-cases/{name}/{name}.yaml";
    }

    /// <summary>
    ///     Finds every recognized event handler and job host with no record: one whose marks name
    ///     no written record and whose derived name names none either. The derived name comes from
    ///     the mark when one names a reaction or job id, else from the class stem. A class under a
    ///     ReadModels folder is a read-model projection, not a reaction, so it never counts.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and mark.</param>
    /// <param name="rows">The recognized reactions or jobs: class, file, line, record id and whether it is a job.</param>
    /// <returns>The unrecorded triggers, in read order.</returns>
    private static List<UnrecordedTrigger> FindTriggers(ProjectModel model, List<(string Class, string File, int Line, string? RecordId, bool IsJob)> rows)
    {
        var triggers = new List<UnrecordedTrigger>();

        foreach (var (cls, file, line, recordId, isJob) in rows)
        {
            var kind = isJob ? CodeKind.Job : CodeKind.EventHandler;
            var type = isJob ? RecordTypes.Job : RecordTypes.Reaction;
            var element = model.Code.Elements.FirstOrDefault(candidate =>
                candidate.Kind == kind
                && string.Equals(candidate.File, file, StringComparison.Ordinal)
                && string.Equals(candidate.Class, cls, StringComparison.Ordinal));

            if (element?.InTests == true)
            {
                continue;
            }

            if (!isJob && IsInReadModelsFolder(file))
            {
                continue;
            }

            if (recordId is { Length: > 0 } && model.ById.ContainsKey(recordId))
            {
                continue;
            }

            if (element?.Marks.Any(mark => mark.Verb == MarkVerb.Implements && model.ById.ContainsKey(mark.RecordId)) == true)
            {
                continue;
            }

            var (module, name) = TargetOf(model, element, cls, file, type, isJob);

            if (model.RecordsByName[name].Any(candidate => candidate.Type == type))
            {
                continue;
            }

            // An unmarked event handler beside an unimplemented reaction to the same fact is that reaction
            // missing its mark: mark-missing names that fix, so this finding stays out of the way.
            if (!isJob
                && element?.Marks.Any(mark => mark.Verb == MarkVerb.Implements) != true
                && module is not null
                && HasUnimplementedReactionToFact(model, module, name))
            {
                continue;
            }

            triggers.Add(TriggerOf(model, element, cls, file, line, type, isJob, module, name));
        }

        return triggers;
    }

    /// <summary>Whether the module holds a reaction to the same fact that no implements mark names.</summary>
    /// <param name="model">The loaded project model that holds every record and mark.</param>
    /// <param name="module">The module the handler file sits in.</param>
    /// <param name="name">The record name derived from the handler class, `{act}-on-{fact}`.</param>
    /// <returns>True when such a reaction exists; otherwise false.</returns>
    private static bool HasUnimplementedReactionToFact(ProjectModel model, string module, string name)
    {
        var at = name.LastIndexOf("-on-", StringComparison.Ordinal);
        if (at < 0)
        {
            return false;
        }

        var fact = name.Substring(at);
        var prefix = RecordTypes.Reaction + "/" + module + ".";
        var implemented = model.Code.Elements
            .SelectMany(element => element.Marks)
            .Where(mark => mark.Verb == MarkVerb.Implements)
            .Select(mark => mark.RecordId)
            .ToHashSet(StringComparer.Ordinal);
        return model.ById.Keys.Any(id =>
            id.StartsWith(prefix, StringComparison.Ordinal)
            && id.EndsWith(fact, StringComparison.Ordinal)
            && !implemented.Contains(id));
    }

    /// <summary>The module and name the record would carry: from the mark when one names the id, else from the file's module and the class stem.</summary>
    /// <param name="model">The loaded project model that maps the file to its module folder.</param>
    /// <param name="element">The trigger element, or null when the read holds no element for the row.</param>
    /// <param name="cls">The trigger class name.</param>
    /// <param name="file">The trigger file.</param>
    /// <param name="type">The record type: reaction or job.</param>
    /// <param name="isJob">Whether the trigger is a job host rather than an event handler.</param>
    /// <returns>The module, or null outside the module layout, and the record name.</returns>
    private static (string? Module, string Name) TargetOf(ProjectModel model, MarkedElement? element, string cls, string file, string type, bool isJob)
    {
        if (element is not null)
        {
            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Implements
                    && mark.RecordId.StartsWith(type + "/", StringComparison.Ordinal)
                    && Identifiers.TrySplit(mark.RecordId, out _, out var home, out var marked)
                    && home is { Length: > 0 }
                    && marked.Length > 0)
                {
                    return (home, marked);
                }
            }
        }

        var stem = isJob ? JobStem(cls) : ReactionStem(cls);
        var module = SourceRoots.ModulePath(model.Config, file) is { } segments ? Naming.Kebab(segments[0]) : null;

        return (module, Naming.Kebab(stem));
    }

    /// <summary>The unrecorded trigger behind the finding: its class, derived record id and record path when the file sits in the module layout.</summary>
    /// <param name="model">The loaded project model that holds the behavior docs root.</param>
    /// <param name="element">The trigger element, or null when the read holds no element for the row.</param>
    /// <param name="cls">The trigger class name.</param>
    /// <param name="file">The trigger file.</param>
    /// <param name="line">The trigger line.</param>
    /// <param name="type">The record type: reaction or job.</param>
    /// <param name="isJob">Whether the trigger is a job host rather than an event handler.</param>
    /// <param name="module">The module, or null outside the module layout.</param>
    /// <param name="name">The record name.</param>
    /// <returns>The unrecorded trigger behind the finding.</returns>
    private static UnrecordedTrigger TriggerOf(ProjectModel model, MarkedElement? element, string cls, string file, int line, string type, bool isJob, string? module, string name)
    {
        var code = isJob ? "job-unrecorded" : "reaction-unrecorded";
        var label = isJob ? "Job host" : "Event handler";
        var lineOf = element?.Line ?? line;
        var fileOf = element?.File ?? file;

        if (module is null)
        {
            return new UnrecordedTrigger(
                code, fileOf, cls, lineOf, null,
                $"{label} '{cls}' has no {type} record; write the {type} record, or delete the {(isJob ? "host" : "handler")}.");
        }

        var id = $"{type}/{module}.{name}";
        var folder = isJob ? "jobs" : "reactions";
        var path = $"{BehaviorPrefix(model)}/modules/{module}/{folder}/{name}/{name}.yaml";

        return new UnrecordedTrigger(
            code, fileOf, cls, lineOf, id,
            $"{label} '{cls}' has no {type} record; write the {type} at '{path}', or delete the {(isJob ? "host" : "handler")}.");
    }

    /// <summary>The reaction name the class states: without its Handler suffix.</summary>
    /// <param name="cls">The event handler class name.</param>
    /// <returns>The stem without the Handler suffix, or the class name when it carries none.</returns>
    private static string ReactionStem(string cls) =>
        cls.EndsWith("Handler", StringComparison.Ordinal) && cls.Length > "Handler".Length
            ? cls[..^"Handler".Length]
            : cls;

    /// <summary>The job name the class states: without its Job or Worker suffix.</summary>
    /// <param name="cls">The job host class name.</param>
    /// <returns>The stem without the suffix, or the class name when it carries none.</returns>
    private static string JobStem(string cls)
    {
        if (cls.EndsWith("Job", StringComparison.Ordinal) && cls.Length > "Job".Length)
        {
            return cls[..^"Job".Length];
        }

        if (cls.EndsWith("Worker", StringComparison.Ordinal) && cls.Length > "Worker".Length)
        {
            return cls[..^"Worker".Length];
        }

        return cls;
    }

    /// <summary>Whether the id names a written record of the type.</summary>
    /// <param name="model">The loaded project model that resolves the id.</param>
    /// <param name="id">The record id from the mark.</param>
    /// <param name="type">The record type the id must carry.</param>
    /// <returns>True when a written record of the type carries the id.</returns>
    private static bool NamesRecord(ProjectModel model, string id, string type) =>
        model.ById.TryGetValue(id, out var record) && record.Type == type;

    /// <summary>
    ///     Whether the file sits under a module ReadModels folder: a ReadModels folder below
    ///     another folder holds a read model's code, so an event-handler-shaped class there is a
    ///     projection. The module layout drops layer folders, so the raw path is read.
    /// </summary>
    /// <param name="file">The full path of the file under test.</param>
    /// <returns>True when the file sits under a ReadModels folder.</returns>
    private static bool IsInReadModelsFolder(string file)
    {
        var folders = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        return folders.Length > 2
            && folders[1..^1].Any(folder => string.Equals(folder, "ReadModels", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The implied use case id of the file's folder, or null outside a use-case folder.</summary>
    /// <param name="config">The consumer configuration that maps the file to its module folder.</param>
    /// <param name="file">The file whose folder key is wanted.</param>
    /// <returns>The implied use case id, or null when the file sits outside a use-case folder.</returns>
    private static string? FolderKeyOf(ConsumerConfig config, string file)
    {
        if (SourceRoots.ModulePath(config, file) is not { } segments || segments.Length < 3)
        {
            return null;
        }

        var useCase = segments.Length >= 4 ? segments[2] : segments[1];

        return $"use-case/{Naming.Kebab(segments[0])}.{Naming.Kebab(useCase)}";
    }

    /// <summary>The behavior docs root under the consumer root, with forward slashes.</summary>
    /// <param name="model">The loaded project model that holds the behavior docs root.</param>
    /// <returns>The behavior docs prefix, or the default when the project names none.</returns>
    private static string BehaviorPrefix(ProjectModel model)
    {
        if (model.Config.BehaviorDocs.Length > 0)
        {
            var relative = Path.GetRelativePath(model.Config.Root, model.Config.BehaviorDocs);

            if (relative.Length > 0
                && !relative.StartsWith("..", StringComparison.Ordinal)
                && !Path.IsPathRooted(relative)
                && relative != ".")
            {
                return relative.Replace('\\', '/').TrimEnd('/');
            }
        }

        return ".litespec/behavior";
    }

    /// <summary>
    ///     Reports domain-exception-drift, domain-event-drift and domain-policy-drift: for each
    ///     aggregate whose root code stands, the domain exceptions its rules refuse with, the
    ///     domain events its records declare and the policies its rules name match the types in
    ///     the aggregate Domain folders in both directions, one finding per gap. Each direction
    ///     judges on its own: a declared refusal, domain event or rule reports when no type
    ///     implements it, even when the folder holds no type of its kind at all, and a type in
    ///     the folder reports when no declared refusal, domain event or rule names it.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record, refusal set and marked element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunParityChecks(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.ReadsCode)
        {
            return;
        }

        var aggregates = model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived)
            .ToList();

        if (aggregates.Count == 0)
        {
            return;
        }

        var roots = ParityRootsOf(model);
        var trees = ReviewSources.Trees(model);
        var byClass = new Dictionary<string, List<MarkedElement>>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            if (!byClass.TryGetValue(element.Class, out var list))
            {
                list = [];
                byClass[element.Class] = list;
            }

            list.Add(element);
        }

        foreach (var aggregate in aggregates)
        {
            if (!roots.TryGetValue(aggregate.Id, out var root))
            {
                continue;
            }

            var implemented = ImplementedTypes(model, trees, root);
            CheckAggregateExceptions(model, aggregate, implemented, byClass, findings);
            CheckAggregateEvents(model, aggregate, implemented, byClass, findings);
            CheckAggregatePolicies(model, aggregate, root, implemented, byClass, findings);
        }
    }

    /// <summary>The aggregate root each aggregate record carries in code: its class and folder, by aggregate identifier.</summary>
    /// <param name="model">The loaded project model that holds each aggregate root element and its marks.</param>
    /// <returns>The first root element per aggregate identifier, in element order.</returns>
    private static Dictionary<string, ParityRootFact> ParityRootsOf(ProjectModel model)
    {
        var roots = new Dictionary<string, ParityRootFact>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements.Where(element => element.Kind == CodeKind.AggregateRoot))
        {
            string? found = null;

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows
                    || !mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal))
                {
                    continue;
                }

                if (found is not null)
                {
                    found = null;
                    break;
                }

                found = mark.RecordId;
            }

            if (found is not null)
            {
                roots.TryAdd(found, new ParityRootFact(
                    element.Class,
                    Path.GetDirectoryName(element.File) ?? element.File));
            }
        }

        return roots;
    }

    /// <summary>Every top-level type the Domain code implements in the Exceptions, Events or Policies folder of one aggregate.</summary>
    /// <param name="model">The loaded project model that holds the parsed backend trees.</param>
    /// <param name="trees">The parsed backend trees.</param>
    /// <param name="root">The aggregate root whose folder bounds the types.</param>
    /// <returns>Each implemented type with its folder kind, name, file and line, in file order.</returns>
    private static List<FolderTypeFact> ImplementedTypes(ProjectModel model, IReadOnlyList<ReviewSources.ReviewSource> trees, ParityRootFact root)
    {
        var config = model.Config;
        var implemented = new List<FolderTypeFact>();

        foreach (var source in trees)
        {
            if (SourceRoots.LayerOf(config, source.File) != "Domain"
                || !SourceRoots.IsUnder(root.Folder, source.File))
            {
                continue;
            }

            var relative = PathText.Relative(root.Folder, source.File).Split('/');
            var kind = relative.Length > 1 ? relative[0] : string.Empty;

            if (kind is not ("Exceptions" or "Events" or "Policies"))
            {
                continue;
            }

            foreach (var declared in source.Tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declared.Parent is TypeDeclarationSyntax
                    || GeneratedCode.HasGeneratedCodeAttribute(declared)
                    || GeneratedCode.IsMigration(declared))
                {
                    continue;
                }

                var line = source.Tree.GetLineSpan(declared.Identifier.Span).StartLinePosition.Line + 1;
                implemented.Add(new FolderTypeFact(kind, declared.Identifier.ValueText, source.File, line));
            }
        }

        return implemented;
    }

    /// <summary>Reports each declared refusal of one aggregate with no DomainException type and each hand-written DomainException type no declared rule names.</summary>
    /// <param name="model">The loaded project model that holds every rule record, refusal set and marked element.</param>
    /// <param name="aggregate">The aggregate record under test.</param>
    /// <param name="implemented">The types the Domain code implements under the aggregate root.</param>
    /// <param name="byClass">The marked elements by class name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateExceptions(ProjectModel model, Record aggregate, List<FolderTypeFact> implemented, Dictionary<string, List<MarkedElement>> byClass, List<Finding> findings)
    {
        var types = implemented
            .Where(type => type.Kind == "Exceptions" && type.Name.EndsWith("DomainException", StringComparison.Ordinal))
            .ToList();

        if (!Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggName)
            || aggName.Length == 0)
        {
            return;
        }

        var module = ModuleKebabOf(aggregate);
        var refusals = new Dictionary<string, RefusalEntry>(StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets)
        {
            refusals.TryAdd(entry.Code, entry);
        }

        var declared = new List<(Record Rule, string Code, string Expected)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var rule in model.RecordsOfType(RecordTypes.Rule)
            .Where(record => !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var code = RefusalCode.Of(rule);

            if (code is null
                || !seen.Add(code)
                || !refusals.TryGetValue(code, out var entry)
                || entry.Aggregate is not { Length: > 0 } entryAggregate
                || !ModuleMatches(entry.Module, module)
                || !string.Equals(Naming.Plural(Naming.Kebab(aggName)), Naming.Kebab(entryAggregate), StringComparison.Ordinal))
            {
                continue;
            }

            var refusalName = code.Contains('.', StringComparison.Ordinal)
                ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : code;
            declared.Add((rule, code, DomainExceptionsRenderer.NameOf(Naming.Kebab(aggName), refusalName)));
        }

        var names = types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
        var expectedNames = declared.Select(item => item.Expected).ToHashSet(StringComparer.Ordinal);

        foreach (var item in declared)
        {
            if (names.Contains(item.Expected)
                || model.Code.Elements.Any(element => element.Kind == CodeKind.RuleException
                    && string.Equals(element.Class, item.Expected, StringComparison.Ordinal)))
            {
                continue;
            }

            findings.Add(new Finding(
                "domain-exception-drift",
                $"Aggregate '{aggregate.Id}' declares refusal '{item.Code}' under rule '{item.Rule.Id}', but no '{item.Expected}' exception implements it in Exceptions/.",
                aggregate.File, aggregate.Line, SubjectOf(aggregate)));
        }

        foreach (var type in types)
        {
            if (!expectedNames.Contains(type.Name) && !MarksRecord(model, byClass, type.Name, RecordTypes.Rule))
            {
                findings.Add(new Finding(
                    "domain-exception-drift",
                    $"Type '{type.Name}' in Exceptions/ implements a refusal that no declared rule of aggregate '{aggregate.Id}' names.",
                    type.File, type.Line, SubjectOf(aggregate)));
            }
        }
    }

    /// <summary>Reports each declared domain event of one aggregate with no DomainEvent type and each hand-written DomainEvent type no declared domain event names.</summary>
    /// <param name="model">The loaded project model that holds every domain-event record and marked element.</param>
    /// <param name="aggregate">The aggregate record under test.</param>
    /// <param name="implemented">The types the Domain code implements under the aggregate root.</param>
    /// <param name="byClass">The marked elements by class name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregateEvents(ProjectModel model, Record aggregate, List<FolderTypeFact> implemented, Dictionary<string, List<MarkedElement>> byClass, List<Finding> findings)
    {
        var types = implemented
            .Where(type => type.Kind == "Events" && type.Name.EndsWith("DomainEvent", StringComparison.Ordinal))
            .ToList();

        if (!Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggName)
            || aggName.Length == 0)
        {
            return;
        }

        var module = ModuleKebabOf(aggregate);
        var declared = new List<(Record DomainEvent, string Expected)>();

        foreach (var domainEvent in model.RecordsOfType(RecordTypes.DomainEvent)
            .Where(record => !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(domainEvent.Id, out _, out var home, out var name)
                || home is not { Length: > 0 }
                || name.Length == 0
                || !string.Equals(Naming.Kebab(home), Naming.Kebab(aggName), StringComparison.Ordinal)
                || !RecordModuleMatches(domainEvent, module))
            {
                continue;
            }

            declared.Add((domainEvent, DomainEventsRenderer.TypeNameOf(home, name)));
        }

        var names = types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
        var expectedNames = declared.Select(item => item.Expected).ToHashSet(StringComparer.Ordinal);

        foreach (var item in declared)
        {
            if (names.Contains(item.Expected)
                || model.Code.Elements.Any(element => element.Kind == CodeKind.DomainEvent
                    && string.Equals(element.Class, item.Expected, StringComparison.Ordinal)))
            {
                continue;
            }

            findings.Add(new Finding(
                "domain-event-drift",
                $"Domain event '{item.DomainEvent.Id}' declares its type as '{item.Expected}', but no such type stands in Events/ of aggregate '{aggregate.Id}'.",
                item.DomainEvent.File, item.DomainEvent.Line, SubjectOf(item.DomainEvent)));
        }

        foreach (var type in types)
        {
            if (!expectedNames.Contains(type.Name) && !MarksRecord(model, byClass, type.Name, RecordTypes.DomainEvent))
            {
                findings.Add(new Finding(
                    "domain-event-drift",
                    $"Type '{type.Name}' in Events/ implements a domain event that no declared domain event of aggregate '{aggregate.Id}' names.",
                    type.File, type.Line, SubjectOf(aggregate)));
            }
        }
    }

    /// <summary>Reports each declared rule of one aggregate with no Policy type and each hand-written Policy type no declared rule names.</summary>
    /// <param name="model">The loaded project model that holds every rule record and marked element.</param>
    /// <param name="aggregate">The aggregate record under test.</param>
    /// <param name="root">The aggregate root whose name its policies carry.</param>
    /// <param name="implemented">The types the Domain code implements under the aggregate root.</param>
    /// <param name="byClass">The marked elements by class name.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckAggregatePolicies(ProjectModel model, Record aggregate, ParityRootFact root, List<FolderTypeFact> implemented, Dictionary<string, List<MarkedElement>> byClass, List<Finding> findings)
    {
        var types = implemented
            .Where(type => type.Kind == "Policies" && type.Name.EndsWith("Policy", StringComparison.Ordinal))
            .ToList();

        if (!Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggName)
            || aggName.Length == 0)
        {
            return;
        }

        var module = ModuleKebabOf(aggregate);
        var declared = new List<(Record Rule, string Expected)>();

        foreach (var rule in model.RecordsOfType(RecordTypes.Rule)
            .Where(record => !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(rule.Id, out _, out var home, out var name)
                || home is not { Length: > 0 }
                || name.Length == 0
                || !string.Equals(Naming.Kebab(home), Naming.Kebab(aggName), StringComparison.Ordinal)
                || !RecordModuleMatches(rule, module))
            {
                continue;
            }

            var expected = SyncNaming.AppendSuffixOnce(
                SyncNaming.JoinPascalNames(root.Class, Naming.Pascal(name)),
                "Policy");
            declared.Add((rule, expected));
        }

        var names = types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
        var expectedNames = declared.Select(item => item.Expected).ToHashSet(StringComparer.Ordinal);

        if (types.Count > 0)
        {
            foreach (var item in declared)
            {
                if (names.Contains(item.Expected) || MarksRecord(model, byClass, item.Expected, RecordTypes.Rule))
                {
                    continue;
                }

                findings.Add(new Finding(
                    "domain-policy-drift",
                    $"Rule '{item.Rule.Id}' declares its policy as '{item.Expected}', but no such type stands in Policies/ of aggregate '{aggregate.Id}'.",
                    item.Rule.File, item.Rule.Line, SubjectOf(item.Rule)));
            }
        }

        foreach (var type in types)
        {
            if (!expectedNames.Contains(type.Name) && !MarksRecord(model, byClass, type.Name, RecordTypes.Rule))
            {
                findings.Add(new Finding(
                    "domain-policy-drift",
                    $"Type '{type.Name}' in Policies/ implements a policy that no declared rule of aggregate '{aggregate.Id}' names.",
                    type.File, type.Line, SubjectOf(aggregate)));
            }
        }
    }

    /// <summary>Whether any element of the class marks a written record of the type, so the type stands for a declared record under another name.</summary>
    /// <param name="model">The loaded project model that resolves the marked record.</param>
    /// <param name="byClass">The marked elements by class name.</param>
    /// <param name="className">The type name under test.</param>
    /// <param name="type">The record type the mark must name.</param>
    /// <returns>True when an element of the class marks a written record of the type.</returns>
    private static bool MarksRecord(ProjectModel model, Dictionary<string, List<MarkedElement>> byClass, string className, string type)
    {
        if (!byClass.TryGetValue(className, out var elements))
        {
            return false;
        }

        foreach (var element in elements)
        {
            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows
                    && model.ById.TryGetValue(mark.RecordId, out var record)
                    && record.Type == type)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The kebab-case module of an aggregate record: its declared module, else the module folder its file sits in.</summary>
    /// <param name="aggregate">The aggregate record whose module is wanted.</param>
    /// <returns>The module in kebab case, or null when neither the record nor its path names one.</returns>
    private static string? ModuleKebabOf(Record aggregate) =>
        aggregate.Module is { Length: > 0 } declared
            ? Naming.Kebab(declared)
            : ModuleKebabOfFile(aggregate.File);

    /// <summary>Whether the entry module matches the aggregate module, where an aggregate naming no module matches every module.</summary>
    /// <param name="entryModule">The module the refusal entry declares.</param>
    /// <param name="module">The aggregate module in kebab case, or null.</param>
    /// <returns>True when the modules match or the aggregate names none.</returns>
    private static bool ModuleMatches(string entryModule, string? module) =>
        module is null || string.Equals(Naming.Kebab(entryModule), module, StringComparison.Ordinal);

    /// <summary>Whether a record file sits in the module folder, or in no module folder its path names.</summary>
    /// <param name="record">The record whose file sits under the module.</param>
    /// <param name="module">The aggregate module in kebab case, or null.</param>
    /// <returns>True when the record file module matches or either side names none.</returns>
    private static bool RecordModuleMatches(Record record, string? module)
    {
        var fileModule = ModuleKebabOfFile(record.File);

        return fileModule is null || module is null || string.Equals(fileModule, module, StringComparison.Ordinal);
    }

    /// <summary>The kebab-case module folder a record file sits under, from the modules segment of its path, or null when it names none.</summary>
    /// <param name="file">The absolute record file path.</param>
    /// <returns>The module folder in kebab case, or null.</returns>
    private static string? ModuleKebabOfFile(string file)
    {
        var segments = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (string.Equals(segments[index], "modules", StringComparison.OrdinalIgnoreCase))
            {
                return Naming.Kebab(segments[index + 1]);
            }
        }

        return null;
    }

    /// <summary>
    ///     Reports comment-only-file for every non-generated C# file that declares no type:
    ///     a file holding only comments, whitespace, usings or a namespace shell. The files
    ///     come from the whole consumer root with its configured backend, test and seed
    ///     roots, so a husk under a test root or outside the configured backend roots
    ///     reports too. Assembly-attribute-only and global-using-only files, files named
    ///     for either, and Program.cs declare no type by design and stay out, exactly as
    ///     LS3011 exempts them.
    /// </summary>
    /// <param name="model">The loaded project model that holds the consumer root and its code roots.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void RunCommentOnlyChecks(ProjectModel model, List<Finding> findings)
    {
        if (!model.Config.ReadsCode)
        {
            return;
        }

        foreach (var file in AllCodeFilesOf(model.Config))
        {
            if (GeneratedCode.IsGeneratedFileName(file))
            {
                continue;
            }

            var tree = SyntaxTreeCache.GetOrParse(model, file);

            if (tree is null)
            {
                continue;
            }

            var root = (CompilationUnitSyntax)tree.GetRoot();

            if (root.ContainsDiagnostics
                && tree.GetDiagnostics().Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            {
                continue;
            }

            if (ReviewSources.HasAutoGeneratedMarker(tree.GetText().ToString()))
            {
                continue;
            }

            if (HasTypeDeclaration(root) || IsAssemblyOrGlobalUsingFile(file, root) || HasDisabledCodeTrivia(root))
            {
                continue;
            }

            var relative = Path.GetRelativePath(model.Config.Root, file).Replace('\\', '/');
            findings.Add(new Finding(
                "comment-only-file",
                $"C# file '{relative}' declares no type; delete the empty file or restore its type declaration.",
                file, 1, null));
        }
    }

    /// <summary>Whether the compilation unit contains preprocessor-disabled text (such as a file wrapped in <c>#if DEBUG</c>).</summary>
    /// <param name="root">The parsed compilation unit.</param>
    /// <returns>True when any <c>DisabledTextTrivia</c> stands in the tree; otherwise false.</returns>
    private static bool HasDisabledCodeTrivia(CompilationUnitSyntax root) =>
        root.ContainsDirectives
        && root.DescendantTrivia(descendIntoTrivia: true)
            .Any(trivia => trivia.IsKind(SyntaxKind.DisabledTextTrivia));

    /// <summary>Every C# file under the consumer root and its configured backend, test and seed roots, in ordinal path order.</summary>
    /// <param name="config">The consumer configuration naming the root and code roots.</param>
    /// <returns>Each C# file once, in ordinal path order.</returns>
    private static List<string> AllCodeFilesOf(ConsumerConfig config)
    {
        var files = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var file in SourceTree.Files(config.Root, ".cs"))
        {
            files.Add(file);
        }

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                files.Add(file);
            }
        }

        foreach (var file in config.TestRoots.SelectMany(root => SourceTree.Files(root, ".cs")))
        {
            files.Add(file);
        }

        foreach (var file in config.SeedRoots.SelectMany(root => SourceTree.Files(root, ".cs")))
        {
            files.Add(file);
        }

        return files.ToList();
    }

    /// <summary>Returns true when the compilation unit declares any type; otherwise false.</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when a type or delegate declaration stands anywhere in the file, nested included; otherwise false.</returns>
    private static bool HasTypeDeclaration(CompilationUnitSyntax root) =>
        root.DescendantNodes().Any(node => node is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax);

    /// <summary>Whether the file is exempt from the husk finding: a conventional root file, an assembly-attribute-only file, or a global-using-only file.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <param name="root">The compilation unit of the file.</param>
    /// <returns>True when the file is a Program.cs, AssemblyInfo.cs or GlobalUsings.cs file, carries assembly attributes only, or carries global usings only; otherwise false.</returns>
    private static bool IsAssemblyOrGlobalUsingFile(string file, CompilationUnitSyntax root)
    {
        if (FileClassification.IsExemptGeneratedOrRootFile(file))
        {
            return true;
        }

        var name = Path.GetFileName(file);

        if (string.Equals(name, "AssemblyInfo.cs", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "GlobalUsings.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return IsAssemblyAttributeOnly(root) || IsGlobalUsingOnly(root);
    }

    /// <summary>Returns true when every compilation-unit attribute targets the assembly and at least one stands; otherwise false.</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when the file carries assembly attributes only; otherwise false.</returns>
    private static bool IsAssemblyAttributeOnly(CompilationUnitSyntax root)
    {
        if (root.AttributeLists.Count == 0)
        {
            return false;
        }

        foreach (var list in root.AttributeLists)
        {
            if (list.Target is null
                || !list.Target.Identifier.ValueText.Equals("assembly", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns true when every using directive is global and at least one stands; otherwise false.</summary>
    /// <param name="root">The compilation unit under inspection.</param>
    /// <returns>True when the file carries global using directives only; otherwise false.</returns>
    private static bool IsGlobalUsingOnly(CompilationUnitSyntax root)
    {
        if (root.Usings.Count == 0)
        {
            return false;
        }

        foreach (var usingDirective in root.Usings)
        {
            if (!usingDirective.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>One aggregate root element: its class and the folder its file sits in.</summary>
    /// <param name="Class">The root type name, such as Loan.</param>
    /// <param name="Folder">The folder holding the root file.</param>
    private sealed record ParityRootFact(string Class, string Folder);

    /// <summary>One type found in an aggregate Domain folder.</summary>
    /// <param name="Kind">The folder holding the type: Exceptions, Events or Policies.</param>
    /// <param name="Name">The type name.</param>
    /// <param name="File">The absolute file path of the type declaration.</param>
    /// <param name="Line">The 1-based line of the type name.</param>
    private sealed record FolderTypeFact(string Kind, string Name, string File, int Line);

    /// <summary>One use-case folder with no use case record: its key, display folder, message type, implied record id and path, and the finding site.</summary>
    /// <param name="Key">The implied use case id of the folder.</param>
    /// <param name="Folder">The display folder under its layer.</param>
    /// <param name="MessageType">The command or query message type the handler takes.</param>
    /// <param name="RecordId">The implied use case id.</param>
    /// <param name="RecordPath">The record path the use case would have.</param>
    /// <param name="File">The handler file the finding points at.</param>
    /// <param name="Line">The handler line the finding points at.</param>
    /// <param name="Message">The finding message.</param>
    internal sealed record UnrecordedFolder(
        string Key,
        string Folder,
        string MessageType,
        string RecordId,
        string RecordPath,
        string File,
        int Line,
        string Message);

    /// <summary>One event handler or job host with no record: its code, class, derived record id and the finding site.</summary>
    /// <param name="Code">The finding code: reaction-unrecorded or job-unrecorded.</param>
    /// <param name="File">The trigger file the finding points at.</param>
    /// <param name="Class">The trigger class name.</param>
    /// <param name="Line">The trigger line the finding points at.</param>
    /// <param name="Subject">The derived record id, or null outside the module layout.</param>
    /// <param name="Message">The finding message.</param>
    internal sealed record UnrecordedTrigger(
        string Code,
        string File,
        string Class,
        int Line,
        string? Subject,
        string Message);
}
