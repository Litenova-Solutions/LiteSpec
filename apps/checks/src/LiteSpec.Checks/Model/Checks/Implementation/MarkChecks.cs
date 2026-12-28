using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Checks.RecordShape.Schema;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Screens;
using LiteSpec.Cli.Rules;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The mark checks: every element carries the marks its kind takes, each mark names
///     a record of the type its kind takes, each frontend element carries the marks its
///     kind takes, each backend mark sits in its record's module folder, each command
///     handler calls its marked act, each marked act raises its use case's events, each
///     use-case folder, event handler and job host with no record is reported once, and
///     every mapped record is named by a mark. The analyzers own the C# mark style,
///     count, runtime values and partial types, which one compilation shows; this
///     check owns what needs the records.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
/// <follows>litespec/core/system#point-every-technical-class-up-to-its-record-or-choice</follows>
/// <follows>litespec/core/model#match-each-backend-mark-to-its-folder</follows>
/// <follows>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</follows>
internal static class MarkChecks
{
    /// <summary>Runs the mark checks.</summary>
    /// <param name="model">The loaded project model that holds every record and each marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        // Warm the lazy indexes before the parallel sub-checks read them;
        // their builds are not safe to race.
        _ = model.ById;
        _ = model.RecordsByType;

        var unrecorded = UnrecordedCode.Find(model);

        Action<List<Finding>>[] checks =
        [
            local => CheckMarkPresence(model, unrecorded, local),
            local => CheckMarkLinks(model, unrecorded, local),
            local => CheckMarkFolderDrift(model, local),
            local => CheckStrayMarks(model, unrecorded, local),
            local => CheckDecisionsFollowed(model, local),
            local => CheckUseCaseActCalled(model, local),
            local => CheckActEvents(model, local),
            local => CheckRecordsImplemented(model, local),
            local => CheckUseCaseExposed(model, local),
            local => CheckEffectsImplemented(model, local),
            local => CheckUseCaseReached(model, local),
            local => CheckUnrecorded(unrecorded, local),
        ];
        var slots = new List<Finding>[checks.Length];

        if (model.Code.Elements.Count + model.Records.Count > 64)
        {
            Parallel.For(
                0,
                checks.Length,
                index =>
                {
                    var local = new List<Finding>();
                    checks[index](local);
                    slots[index] = local;
                });
        }
        else
        {
            for (var index = 0; index < checks.Length; index++)
            {
                var local = new List<Finding>();
                checks[index](local);
                slots[index] = local;
            }
        }

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }
    }

    /// <summary>Reports each code element that carries no mark its kind takes, except the ones an unrecorded folder or trigger covers.</summary>
    /// <param name="model">The loaded project model that holds each marked code element.</param>
    /// <param name="unrecorded">The unrecorded folders and triggers whose classes keep no per-class mark finding.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMarkPresence(ProjectModel model, UnrecordedCode unrecorded, List<Finding> findings)
    {
        // Traceability marks are optional in v1; when a codebase or scoped module uses unmarked
        // code throughout, skip mark-missing while still validating any mark that is written.
        if (!model.Code.Elements.Any(element => element.Marks.Count > 0))
        {
            return;
        }

        var genericRefusals = new HashSet<(string File, string? Class)>();

        foreach (var literal in model.Code.Literals)
        {
            if (literal.Declares && SchemaRefusalRules.IsGenericRefusal(literal.Value))
            {
                genericRefusals.Add((literal.File, literal.Class));
            }
        }

        var markedByType = new Dictionary<string, List<MarkedElement>>(StringComparer.Ordinal);

        foreach (var candidate in model.Code.Elements)
        {
            if (candidate.Member is not null)
            {
                continue;
            }

            if (!candidate.Marks.Any(mark => MarkRules.TakesVerb(candidate.Kind, mark.Verb))
                && !IsGenericRefusalFollowing(candidate, genericRefusals))
            {
                continue;
            }

            var key = candidate.QualifiedName ?? candidate.Class;

            if (!markedByType.TryGetValue(key, out var list))
            {
                list = [];
                markedByType[key] = list;
            }

            list.Add(candidate);
        }

        foreach (var element in model.Code.Elements)
        {
            if (unrecorded.Covers(element))
            {
                continue;
            }

            // Test support plumbing (a Support folder, a Steps, Fixture or Harness
            // name) is never a production kind, so it carries no mark obligation.
            if (TestSupportNames.IsExemptTestSupport(element.File, element.Class))
            {
                continue;
            }

            if (!element.Marks.Any(mark => MarkRules.TakesVerb(element.Kind, mark.Verb)) && !IsGenericRefusalFollowing(element, genericRefusals))
            {
                // An optional supporting kind is present only when the record calls
                // for that part, so an unmarked one needs no mark; a marked one is
                // held to its facet by the link check.
                if (IsOptionalSupportingKind(element.Kind))
                {
                    continue;
                }

                if (HasMarkedPartialCompanion(model, element, markedByType))
                {
                    continue;
                }

                findings.Add(new Finding("mark-missing", $"{KindName(element.Kind)} '{DisplayName(element)}' carries no mark.", element.File, element.Line, null));
            }
        }
    }

    /// <summary>
    ///     Whether an unmarked type element is a <c>partial</c> declaration that has another <c>partial</c>
    ///     companion of the same class and namespace in the scanned code that already carries a mark.
    /// </summary>
    /// <param name="model">The loaded project model holding source trees and elements.</param>
    /// <param name="element">The unmarked type element under check.</param>
    /// <param name="markedByType">Marked type elements indexed by qualified (or simple) name.</param>
    /// <returns>True when a marked partial companion exists for the same type.</returns>
    private static bool HasMarkedPartialCompanion(
        ProjectModel model,
        MarkedElement element,
        Dictionary<string, List<MarkedElement>> markedByType)
    {
        if (element.Member is not null)
        {
            return false;
        }

        var key = element.QualifiedName ?? element.Class;

        if (!markedByType.TryGetValue(key, out var companions))
        {
            return false;
        }

        if (!IsPartialDeclaration(model, element))
        {
            return false;
        }

        foreach (var companion in companions)
        {
            if (string.Equals(companion.File, element.File, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (element.QualifiedName is null
                && !string.Equals(Path.GetDirectoryName(companion.File), Path.GetDirectoryName(element.File), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsPartialDeclaration(model, companion))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the scanned type element is declared with the <c>partial</c> modifier in its source file.</summary>
    /// <param name="model">The loaded project model holding cached syntax trees.</param>
    /// <param name="element">The type element to inspect.</param>
    /// <returns>True when a matching <c>partial</c> type declaration exists in the element's source tree.</returns>
    private static bool IsPartialDeclaration(ProjectModel model, MarkedElement element)
    {
        SyntaxTree? tree = null;

        if (model.SourceTrees.TryGetValue(element.File, out var cached))
        {
            tree = cached;
        }
        else if (File.Exists(element.File))
        {
            tree = Placement.ClosedFolderChecks.TreeOf(model, element.File);
        }

        if (tree is null)
        {
            return false;
        }

        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (!string.Equals(declaration.Identifier.ValueText, element.Class, StringComparison.Ordinal))
            {
                continue;
            }

            if (element.QualifiedName is { Length: > 0 } qualified
                && !string.Equals(DotnetNames.QualifiedNameOf(declaration), qualified, StringComparison.Ordinal))
            {
                continue;
            }

            if (declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a rule exception declares a generic refusal (not-found, conflict, and the others LiteSpec derives) and
    ///     names the provision it follows: a generic refusal has no rule record to implement, so its follows mark stands
    ///     in for the rule mark. Any other rule exception still implements its rule.
    /// </summary>
    /// <param name="element">The marked code element.</param>
    /// <param name="genericRefusals">The files and classes declaring a generic refusal.</param>
    /// <returns>True when the element is a generic refusal exception with a follows mark.</returns>
    private static bool IsGenericRefusalFollowing(MarkedElement element, HashSet<(string File, string? Class)> genericRefusals)
    {
        return element.Kind == CodeKind.RuleException
            && element.Marks.Any(mark => mark.Verb == MarkVerb.Follows)
            && genericRefusals.Contains((element.File, element.Class));
    }

    /// <summary>Reports each mark that names no record of the kind it takes or uses the wrong verb, and each frontend element that breaks its kind count, except on the elements an unrecorded folder or trigger covers.</summary>
    /// <param name="model">The loaded project model that holds every record and each marked code element.</param>
    /// <param name="unrecorded">The unrecorded folders and triggers whose classes keep no per-class mark finding.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMarkLinks(ProjectModel model, UnrecordedCode unrecorded, List<Finding> findings)
    {
        var conventions = ConventionFiles.Load(model.Config)
            .Select(entry => entry.Id)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            if (unrecorded.Covers(element))
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows)
                {
                    CheckFollowsMark(model, element, mark, conventions, findings);
                }
                else
                {
                    CheckServesMark(model, element, mark, conventions, findings);
                }
            }

            // A C# element's count is LS5003's, from the compilation; only the
            // frontend kinds no analyzer reads are counted here.
            if (element.Kind is CodeKind.FrontendModule or CodeKind.FrontendRoute or CodeKind.BrowserTest)
            {
                var counted = element.Marks
                    .Where(mark => mark.Verb != MarkVerb.Follows)
                    .Select(mark => mark.RecordId)
                    .ToList();
                var count = MarkRules.CheckCount(element.Kind, counted);

                if (count.Violated)
                {
                    findings.Add(count.Duplicate is not null
                        ? new Finding("mark-count-invalid", $"{KindName(element.Kind)} '{DisplayName(element)}' names '{count.Duplicate}' twice.", element.File, element.Line, null)
                        : new Finding("mark-count-invalid", $"{KindName(element.Kind)} '{DisplayName(element)}' carries {counted.Count} marks, but its kind takes one.", element.File, element.Line, null));
                }
            }
        }
    }

    /// <summary>
    ///     Reports every backend mark naming a use case, reaction, job or aggregate outside
    ///     the module folder it sits in, and every handler or endpoint mark naming a use
    ///     case outside the use-case folder it sits in. A copied handler keeps its old mark;
    ///     the folder already says what the mark should be. A mark naming no record, a
    ///     record of another type, or a record its kind does not take is
    ///     <c>mark-unknown</c>, not drift.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record and each marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckMarkFolderDrift(ProjectModel model, List<Finding> findings)
    {
        var segmentsByFile = new Dictionary<string, string[]?>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            // An aggregate method and a technical class take the mark of the use case
            // that calls them, which may sit in another module: only handlers, endpoints,
            // event handlers, job hosts and roots have a folder that says what they mark.
            if (element.InTests
                || element.Kind is CodeKind.Test or CodeKind.BrowserTest
                    or CodeKind.FrontendModule or CodeKind.FrontendRoute
                    or CodeKind.AggregateMethod or CodeKind.Technical)
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows)
                {
                    continue;
                }

                if (!Identifiers.TrySplit(mark.RecordId, out var prefix, out var home, out var name)
                    || prefix is not ("use-case" or "reaction" or "job" or "aggregate")
                    || home is not { Length: > 0 })
                {
                    continue;
                }

                if (!model.ById.TryGetValue(mark.RecordId, out var record) || record.Type != prefix)
                {
                    continue;
                }

                if (!MarkRules.Accepts(element.Kind, mark.RecordId))
                {
                    continue;
                }

                if (!segmentsByFile.TryGetValue(element.File, out var cached))
                {
                    cached = ModuleSegments(model.Config, element.File);
                    segmentsByFile[element.File] = cached;
                }

                if (cached is not { } segments)
                {
                    continue;
                }

                if (!SameName(segments[0], home))
                {
                    findings.Add(new Finding("mark-folder-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in module folder '{segments[0]}', but marks '{mark.RecordId}'.", mark.File, mark.Line, mark.RecordId));
                    continue;
                }

                if (element.Kind is CodeKind.Handler or CodeKind.Endpoint
                    && prefix == "use-case"
                    && UseCaseFolderOf(segments) is { } folder
                    && !SameName(folder, name))
                {
                    findings.Add(new Finding("mark-folder-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{folder}', but marks '{mark.RecordId}'.", mark.File, mark.Line, mark.RecordId));
                }

                if (mark.Facet is { Length: > 0 } facet
                    && FacetFolderMismatch(segments, facet) is { } wrongFolder)
                {
                    findings.Add(new Finding("mark-folder-drift", $"{KindName(element.Kind)} '{DisplayName(element)}' sits in folder '{wrongFolder}', but marks '{mark.RawId}'.", mark.File, mark.Line, mark.RecordId));
                }
            }
        }
    }

    /// <summary>
    ///     The path segments of the file under its module layout, with the module first and
    ///     the file name last, or null when the file sits outside any module. Layer folders
    ///     state no module segment, so they are left out.
    /// </summary>
    /// <param name="config">The project configuration that holds each module root and the shared kernel path.</param>
    /// <param name="file">The full path of the file whose segments are wanted.</param>
    /// <returns>The path segments with the module first, or null when the file sits outside the module layout.</returns>
    private static string[]? ModuleSegments(ConsumerConfig config, string file) =>
        SourceRoots.ModulePath(config, file);

    /// <summary>
    ///     Whether a read model mark sits on a type inside a module's <c>ReadModels</c> folder
    ///     or a separate <c>{Module}.Contracts/{ReadModel}/</c> folder. A read model is built
    ///     by several types, such as its document, its reader and its projections, and a projection
    ///     implements an event handler, so the folder names the read model's code rather than the kind.
    ///     Several types may carry the same read model mark.
    /// </summary>
    /// <param name="model">The loaded project model that holds the consumer configuration.</param>
    /// <param name="element">The marked code element that carries the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark names a read model and the element sits in a module ReadModels or Contracts read-model folder.</returns>
    /// <follows>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</follows>
    private static bool IsViewMarkInViewsFolder(ProjectModel model, MarkedElement element, CodeMark mark)
    {
        if (!mark.RecordId.StartsWith(RecordTypes.ReadModel + "/", StringComparison.Ordinal))
        {
            return false;
        }

        // The folders above the file name, read from the path as written: a ReadModels folder below
        // another folder is a module's ReadModels folder. The module layout drops layer folders, so
        // the raw path is read rather than the module segments.
        var folders = element.File.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (folders.Length > 2
            && folders[1..^1].Any(folder => string.Equals(folder, "ReadModels", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return IsReadModelMarkInContractsFolder(model, folders, mark, requireKnownRecord: false);
    }

    /// <summary>
    ///     Whether a read-model mark sits on a file placed under a module's separate
    ///     <c>{Module}.Contracts/{ReadModel}/</c> folder, where <c>ReadModelsRenderer</c> and
    ///     <c>CrossModuleReadersRenderer</c> emit read-model contracts and readers.
    /// </summary>
    /// <param name="model">The loaded project model holding the read-model records.</param>
    /// <param name="file">The full path of the marked file.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark names a known read-model record (with no facet or a valid read-model part facet) inside its module Contracts read-model folder.</returns>
    private static bool IsReadModelMarkInContractsFolder(ProjectModel model, string file, CodeMark mark)
    {
        var folders = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return IsReadModelMarkInContractsFolder(model, folders, mark, requireKnownRecord: true);
    }

    /// <summary>
    ///     Whether a read-model mark matches a <c>{Module}.Contracts/{ReadModel}/</c> path layout.
    /// </summary>
    /// <param name="model">The loaded project model holding the read-model records.</param>
    /// <param name="folders">The non-empty path segments of the marked file.</param>
    /// <param name="mark">The mark under test.</param>
    /// <param name="requireKnownRecord">Whether the mark must resolve to a declared read-model record and carry a valid read-model facet.</param>
    /// <returns>True when the file sits under <c>{Module}.Contracts/{ReadModel}/</c> matching the read-model mark.</returns>
    private static bool IsReadModelMarkInContractsFolder(
        ProjectModel model,
        string[] folders,
        CodeMark mark,
        bool requireKnownRecord)
    {
        if (!mark.RecordId.StartsWith(RecordTypes.ReadModel + "/", StringComparison.Ordinal)
            || !Identifiers.TrySplit(mark.RecordId, out _, out var home, out var readModelName)
            || readModelName.Length == 0
            || folders.Length < 3)
        {
            return false;
        }

        string? expectedModule = home;

        if (requireKnownRecord)
        {
            if (!model.ById.TryGetValue(mark.RecordId, out var record)
                || record.Type != RecordTypes.ReadModel)
            {
                return false;
            }

            if (mark.Facet is not null
                && !MarkRules.AcceptsFacet(CodeKind.ReadModelPart, mark.RecordId, mark.Facet))
            {
                return false;
            }

            expectedModule = record.Module ?? home;
        }

        var plural = Naming.PluralPascal(readModelName);

        for (var index = 0; index <= folders.Length - 3; index++)
        {
            var segment = folders[index];

            if (!segment.EndsWith(".Contracts", StringComparison.OrdinalIgnoreCase)
                || segment.Length <= ".Contracts".Length)
            {
                continue;
            }

            var prefix = segment[..^".Contracts".Length];
            var dot = prefix.LastIndexOf('.');
            var contractsModule = dot >= 0 && dot + 1 < prefix.Length ? prefix[(dot + 1)..] : prefix;

            if (expectedModule is { Length: > 0 } && !SameName(contractsModule, expectedModule))
            {
                continue;
            }

            var readModelFolder = folders[index + 1];

            if (SameName(readModelFolder, readModelName) || SameName(readModelFolder, plural))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a mark is the read-model persistence mark of an EF Core
    ///     configuration class: a Configuration class under
    ///     <c>Persistence/ReadModelMappings/</c>, naming a known read-model record
    ///     under the persistence facet, and, when its source tree reads, declaring
    ///     an <c>IEntityTypeConfiguration</c> base. The generated configuration
    ///     file is generated code, so no code kind claims its class and the mark
    ///     arrives as a stray mark; the renderer stamps it, so the check admits
    ///     it here instead of reporting a mark the class takes no mark for.
    /// </summary>
    /// <param name="model">The loaded project model holding the read-model records and the parsed backend trees.</param>
    /// <param name="className">The marked type name.</param>
    /// <param name="member">The marked member name, or null for a type mark.</param>
    /// <param name="file">The full path of the marked file.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is the persistence mark of a read-model EF Core configuration class; otherwise false.</returns>
    private static bool IsReadModelConfigurationMark(ProjectModel model, string className, string? member, string file, CodeMark mark)
    {
        if (member is { Length: > 0 }
            || !className.EndsWith("Configuration", StringComparison.Ordinal)
            || mark.Verb != MarkVerb.Implements
            || !MarkRules.IsReadModelPersistenceMark(mark.RecordId, mark.Facet)
            || !model.ById.TryGetValue(mark.RecordId, out var record)
            || record.Type != RecordTypes.ReadModel)
        {
            return false;
        }

        var folders = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (!folders.Any(folder => string.Equals(folder, "ReadModelMappings", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        SyntaxTree? tree = null;

        if (model.SourceTrees.TryGetValue(file, out var cached))
        {
            tree = cached;
        }
        else if (File.Exists(file))
        {
            tree = Placement.ClosedFolderChecks.TreeOf(model, file);
        }

        if (tree is null)
        {
            return true;
        }

        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (!string.Equals(declaration.Identifier.ValueText, className, StringComparison.Ordinal)
                || declaration.Parent is TypeDeclarationSyntax
                || declaration.BaseList is null)
            {
                continue;
            }

            foreach (var baseType in declaration.BaseList.Types)
            {
                if (SimpleBaseNameOf(baseType.Type).StartsWith("IEntityTypeConfiguration", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a rule exception mark names a refusal the model declares: a bare
    ///     <c>refusal/&lt;module&gt;.&lt;slug&gt;</c> implements mark on a rule exception whose
    ///     code is one of the model's declared refusal set entries. The generated
    ///     domain exception of a declared refusal carries exactly this mark, and a
    ///     refusal names no record the model indexes by id, so the declared entry is
    ///     the link the check validates against.
    /// </summary>
    /// <param name="model">The loaded project model holding the declared refusal sets.</param>
    /// <param name="element">The marked code element carrying the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark names a declared refusal on a rule exception; otherwise false.</returns>
    private static bool IsDeclaredRefusalMark(ProjectModel model, MarkedElement element, CodeMark mark) =>
        element.Kind == CodeKind.RuleException
        && mark.Facet is null
        && mark.RecordId.StartsWith("refusal/", StringComparison.Ordinal)
        && model.RefusalSets.Any(entry => string.Equals("refusal/" + entry.Code, mark.RecordId, StringComparison.Ordinal));

    /// <summary>
    ///     Whether an event handler mark is the projection mark of a read model: a
    ///     <c>read-model/&lt;id&gt;#projection</c> mark on an event handler naming a declared
    ///     read-model record. The generated read-model projector handler implements an
    ///     event handler interface, so no kind claims it as a read-model part, and the
    ///     mark states the read model it projects.
    /// </summary>
    /// <param name="model">The loaded project model holding the read-model records.</param>
    /// <param name="element">The marked code element carrying the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is a read-model projection mark on an event handler; otherwise false.</returns>
    private static bool IsReadModelProjectionOnEventHandler(ProjectModel model, MarkedElement element, CodeMark mark) =>
        element.Kind == CodeKind.EventHandler
        && string.Equals(mark.Facet, "projection", StringComparison.Ordinal)
        && model.ById.TryGetValue(mark.RecordId, out var record)
        && record.Type == RecordTypes.ReadModel;

    /// <summary>
    ///     Whether a persistence part mark is the bare aggregate mark of a scope owner:
    ///     a bare <c>aggregate/&lt;id&gt;</c> mark on a <c>*ScopeOwner</c> persistence part.
    ///     The generated scope owner finds the tenant owning one aggregate, so its bare
    ///     aggregate mark stands in for the persistence facet its kind otherwise takes.
    /// </summary>
    /// <param name="element">The marked code element carrying the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is the bare aggregate mark of a scope owner; otherwise false.</returns>
    private static bool IsScopeOwnerMark(MarkedElement element, CodeMark mark) =>
        element.Kind == CodeKind.PersistencePart
        && mark.Facet is null
        && element.Class.EndsWith("ScopeOwner", StringComparison.Ordinal)
        && mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal);

    /// <summary>
    ///     Whether a persistence part mark is the erasure mark of an organizer data eraser:
    ///     an <c>aggregate/&lt;id&gt;#erasure</c> mark on a <c>*OrganizerDataEraser</c> persistence
    ///     part. The generated eraser deletes one module's aggregates for one organizer
    ///     under its first aggregate's erasure facet.
    /// </summary>
    /// <param name="element">The marked code element carrying the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is the erasure mark of an organizer data eraser; otherwise false.</returns>
    private static bool IsOrganizerEraserMark(MarkedElement element, CodeMark mark) =>
        element.Kind == CodeKind.PersistencePart
        && string.Equals(mark.Facet, "erasure", StringComparison.Ordinal)
        && element.Class.EndsWith("OrganizerDataEraser", StringComparison.Ordinal)
        && mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal);

    /// <summary>
    ///     Whether a persistence part mark is the sweep-selection mark of a selection
    ///     reader: a <c>use-case/&lt;id&gt;#sweep-selection</c> mark on a <c>*SelectionReader</c>
    ///     persistence part. The generated sweep selection reader selects the aggregate
    ///     identities its sweep use case dispatches over.
    /// </summary>
    /// <param name="element">The marked code element carrying the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is the sweep-selection mark of a selection reader; otherwise false.</returns>
    private static bool IsSweepSelectionMark(MarkedElement element, CodeMark mark) =>
        element.Kind == CodeKind.PersistencePart
        && string.Equals(mark.Facet, "sweep-selection", StringComparison.Ordinal)
        && element.Class.EndsWith("SelectionReader", StringComparison.Ordinal)
        && mark.RecordId.StartsWith("use-case/", StringComparison.Ordinal);

    /// <summary>
    ///     Whether a stray mark is the reader mark of a generated read-model reader: a
    ///     <c>read-model/&lt;id&gt;#reader</c> mark on a generated <c>(EfCore|Marten)*Reader</c>
    ///     class under <c>Infrastructure/Readers/</c>, naming a declared read-model record.
    ///     No code kind claims the generated reader implementation, so its mark arrives
    ///     as a stray mark; the renderer stamps it, so the check admits it here instead
    ///     of reporting a mark the class takes no mark for.
    /// </summary>
    /// <param name="model">The loaded project model holding the read-model records.</param>
    /// <param name="stray">The stray mark holder read from the code.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is the reader mark of a generated read-model reader; otherwise false.</returns>
    private static bool IsReadModelReaderMark(ProjectModel model, StrayMark stray, CodeMark mark)
    {
        if (stray.Member is { Length: > 0 }
            || mark.Verb != MarkVerb.Implements
            || !mark.IsGenerated
            || !string.Equals(mark.Facet, "reader", StringComparison.Ordinal)
            || !(stray.Class.StartsWith("EfCore", StringComparison.Ordinal) || stray.Class.StartsWith("Marten", StringComparison.Ordinal))
            || !stray.Class.EndsWith("Reader", StringComparison.Ordinal)
            || !model.ById.TryGetValue(mark.RecordId, out var record)
            || record.Type != RecordTypes.ReadModel)
        {
            return false;
        }

        return stray.File.Replace('\\', '/').Split('/')
            .Any(folder => string.Equals(folder, "Readers", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    ///     Whether a stray mark is the sweep-selection mark of a generated selection port:
    ///     a <c>use-case/&lt;id&gt;#sweep-selection</c> mark on a generated
    ///     <c>*SelectionReader</c> interface under <c>Ports/</c>, naming a declared use-case
    ///     record. No code kind claims the generated sweep port interface, so its mark
    ///     arrives as a stray mark beside its reader implementation's persistence part mark.
    /// </summary>
    /// <param name="model">The loaded project model holding the use-case records.</param>
    /// <param name="stray">The stray mark holder read from the code.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>True when the mark is the sweep-selection mark of a generated selection port; otherwise false.</returns>
    private static bool IsSweepSelectionPortMark(ProjectModel model, StrayMark stray, CodeMark mark)
    {
        if (stray.Member is { Length: > 0 }
            || mark.Verb != MarkVerb.Implements
            || !mark.IsGenerated
            || !string.Equals(mark.Facet, "sweep-selection", StringComparison.Ordinal)
            || !stray.Class.EndsWith("SelectionReader", StringComparison.Ordinal)
            || !model.ById.TryGetValue(mark.RecordId, out var record)
            || record.Type != RecordTypes.UseCase)
        {
            return false;
        }

        return stray.File.Replace('\\', '/').Split('/')
            .Any(folder => string.Equals(folder, "Ports", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The simple name of one base type as written, without qualification or generic arguments.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The simple type name, or an empty string when it has none.</returns>
    private static string SimpleBaseNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        _ => string.Empty,
    };

    /// <summary>
    ///     The use-case folder of a handler or endpoint: the third segment of module,
    ///     aggregate and use case, or the second of a module and its module-level use case.
    ///     Null when the file sits directly in its module folder, where no use-case folder names it.
    /// </summary>
    /// <param name="segments">The file path segments with the module folder first and the file name last.</param>
    /// <returns>The use case folder segment, or null when the file sits directly in its module folder.</returns>
    private static string? UseCaseFolderOf(string[] segments) =>
        segments.Length >= 4 ? segments[2] : segments.Length == 3 ? segments[1] : null;

    /// <summary>Whether a folder name and a record name spell one name: case, hyphens and underscores ignored.</summary>
    /// <param name="folder">The folder name as written on disk.</param>
    /// <param name="name">The record name segment taken from the identifier.</param>
    /// <returns>True when both names agree with case, hyphens and underscores ignored; otherwise false.</returns>
    private static bool SameName(string folder, string name)
    {
        var left = folder.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);
        var right = name.Replace("-", "", StringComparison.Ordinal).Replace("_", "", StringComparison.Ordinal);

        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Checks one <c>implements</c> or <c>proves</c> mark: it names a record of
    ///     the type its kind takes, in the verb its kind takes. A test proves the
    ///     lowest record it verifies: a scenario, a rule, a quality requirement, a
    ///     technical decision, an external system, an integration event, a provision
    ///     of the carried release, or a project convention.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the marked record.</param>
    /// <param name="element">The marked code element that carries the mark.</param>
    /// <param name="mark">The implements or proves mark under test.</param>
    /// <param name="conventions">The identifiers of the loaded project conventions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckServesMark(ProjectModel model, MarkedElement element, CodeMark mark, IReadOnlySet<string> conventions, List<Finding> findings)
    {
        // The readers hand over the bare identifier and the facet apart. A mark
        // assembled by hand may still carry the facet in its identifier text, so
        // it is split here before every record lookup.
        if (Identifiers.TrySplitFacet(mark.RawId, mark.Verb, out var bareId, out var splitFacet)
            && (bareId != mark.RecordId || (mark.Facet is null && splitFacet is not null)))
        {
            mark = mark with { RecordId = bareId, Facet = mark.Facet ?? splitFacet };
        }

        var subject = mark.RecordId.Length > 0 ? mark.RecordId : null;

        if (mark.HasMalformedFacet)
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which carries a malformed facet.", mark.File, mark.Line, subject));
        }
        else if (element.Kind == CodeKind.Test && mark.RecordId.StartsWith("litespec/", StringComparison.Ordinal))
        {
            CheckProvisionMark(model, element, mark, "marks", findings);
        }
        else if (ConventionIds.IsConventionId(mark.RecordId))
        {
            CheckConventionMark(element, mark, "marks", conventions, findings);
        }
        else if (AnchoredFacetOf(element, mark) is { } anchored)
        {
            // An anchored member facet names one declared member of the record the
            // bare identifier names: a port operation, or a process step. The facet
            // is not a type-level facet, so no closed facet vocabulary judges it.
            if (!AnchoredFacetValid(model, anchored, mark))
            {
                findings.Add(new Finding("mark-unknown", anchored == AnchoredMemberFacet.ProcessStep
                    ? $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which names no step its process declares."
                    : $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which names no operation its external system declares.", mark.File, mark.Line, subject));
            }
        }
        else if (IsDeclaredRefusalMark(model, element, mark))
        {
            // A generated domain exception for a declared refusal carries a refusal/ mark,
            // which names a refusal set entry rather than a record the model indexes by id;
            // the declared entry the helper found is its record link, so no finding follows.
        }
        else if (!model.ById.TryGetValue(mark.RecordId, out var record))
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which matches no record.", mark.File, mark.Line, subject));
        }
        else if (!MarkRules.AcceptsFacet(element.Kind, mark.RecordId, null) && !IsViewMarkInViewsFolder(model, element, mark)
            && !IsReadModelProjectionOnEventHandler(model, element, mark) && !IsSweepSelectionMark(element, mark))
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which is a {record.Type} record, not a {ExpectedTypes(element.Kind)} record.", mark.File, mark.Line, subject));
        }
        else if (mark.Facet is not null
            && !MarkRules.AcceptsFacet(element.Kind, mark.RecordId, mark.Facet)
            && !IsReadModelConfigurationMark(model, element.Class, element.Member, element.File, mark)
            && !IsReadModelProjectionOnEventHandler(model, element, mark)
            && !IsOrganizerEraserMark(element, mark)
            && !IsSweepSelectionMark(element, mark))
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which carries facet '#{mark.Facet}', not a facet its kind takes.", mark.File, mark.Line, subject));
        }
        else if (mark.Facet is null && RequiresFacetOnMark(element.Kind) && !IsScopeOwnerMark(element, mark))
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RawId}', which carries no facet, but its kind takes a facet mark.", mark.File, mark.Line, subject));
        }
        else if (element.Kind == CodeKind.Test && record.Type == RecordTypes.Requirement && record.Field(RecordFields.Kind) != "quality")
        {
            var kind = record.Field(RecordFields.Kind);
            var what = kind is { Length: > 0 } ? $"a {kind} requirement" : "a requirement with no kind";

            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RecordId}', which is {what}, not a quality requirement.", mark.File, mark.Line, subject));
        }
        else if (element.Kind == CodeKind.Test && record.Type == RecordTypes.Decision && !UnderImplementationDecisions(model.Config, record.File))
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RecordId}', which is a product decision, not a technical decision.", mark.File, mark.Line, subject));
        }

        if (FrontendModuleMirror.PathMismatch(model, element, mark) is { } expected)
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RecordId}', but its folder mirrors '{expected}'.", mark.File, mark.Line, subject));
        }

        if (subject is not null && mark.Verb != MarkRules.Verb(element.Kind))
        {
            findings.Add(new Finding("mark-unknown", $"{KindName(element.Kind)} '{DisplayName(element)}' marks '{mark.RecordId}' with the {mark.Verb.ToTagName()} verb, but its kind takes {MarkRules.Verb(element.Kind).ToTagName()}.", mark.File, mark.Line, subject));
        }
    }

    /// <summary>
    ///     Checks one <c>follows</c> mark on an element of any kind: it names a
    ///     provision of the carried release on an applied page, a decision, a
    ///     waiver, or a project convention.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the followed record.</param>
    /// <param name="element">The marked code element that carries the mark.</param>
    /// <param name="mark">The follows mark under test.</param>
    /// <param name="conventions">The identifiers of the loaded project conventions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckFollowsMark(ProjectModel model, MarkedElement element, CodeMark mark, IReadOnlySet<string> conventions, List<Finding> findings)
    {
        var name = $"{KindName(element.Kind)} '{DisplayName(element)}'";
        var id = mark.RecordId;

        if (id.StartsWith("litespec/", StringComparison.Ordinal))
        {
            CheckProvisionMark(model, element, mark, "follows", findings);

            return;
        }

        if (id.StartsWith("decision/", StringComparison.Ordinal) || id.StartsWith("waiver/", StringComparison.Ordinal))
        {
            if (!model.ById.TryGetValue(id, out var record) || (record.Type != RecordTypes.Decision && record.Type != RecordTypes.Waiver))
            {
                findings.Add(new Finding("mark-unknown", $"{name} follows '{id}', which matches no decision or waiver.", mark.File, mark.Line, id));
            }

            return;
        }

        if (id.StartsWith("migration/", StringComparison.Ordinal))
        {
            // A migration follows mark links a schema migration to its record; the
            // SQL migration check reads the same marks from SQL comments.
            if (!MarkRules.AcceptsFollows(id))
            {
                findings.Add(new Finding("mark-unknown", $"{name} follows '{id}', which matches no migration.", mark.File, mark.Line, id));
            }

            return;
        }

        if (ConventionIds.IsConventionId(id))
        {
            CheckConventionMark(element, mark, "follows", conventions, findings);

            return;
        }

        var subject = id.Length > 0 ? id : null;

        if (!model.ById.TryGetValue(id, out var other))
        {
            findings.Add(new Finding("mark-unknown", $"{name} follows '{id}', which matches no provision, decision, waiver, or convention.", mark.File, mark.Line, subject));
        }
        else
        {
            findings.Add(new Finding("mark-unknown", $"{name} follows '{id}', which is a {other.Type} record, not a provision, decision, waiver, or convention.", mark.File, mark.Line, subject));
        }
    }

    /// <summary>
    ///     Checks one mark naming a provision: a <c>follows</c> mark on an element
    ///     of any kind, or a <c>proves</c> mark on a test. It names a provision of
    ///     the carried release, on a page the project's stacks and extensions apply,
    ///     which no selected extension replaces.
    /// </summary>
    /// <param name="model">The loaded project model that holds the admitted provisions and the applied pages and provisions.</param>
    /// <param name="element">The marked code element that carries the mark.</param>
    /// <param name="mark">The mark that names the provision.</param>
    /// <param name="verb">The mark verb shown in the finding message.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckProvisionMark(ProjectModel model, MarkedElement element, CodeMark mark, string verb, List<Finding> findings)
    {
        var name = $"{KindName(element.Kind)} '{DisplayName(element)}'";
        var id = mark.RecordId;

        if (!Provisions.IsProvisionId(id) || (model.Provisions.Count > 0 && !model.Provisions.Contains(id)))
        {
            findings.Add(new Finding("mark-unknown", $"{name} {verb} '{id}', which matches no provision of the carried release.", mark.File, mark.Line, id));
        }
        else if (model.AppliedPages.Count > 0
            && Provisions.Parse(id) is { } parsed
            && !model.AppliedPages.Contains("docs/" + parsed.Page + ".md"))
        {
            findings.Add(new Finding("mark-unknown", $"{name} {verb} '{id}', which sits on a page the project's stacks and extensions do not apply.", mark.File, mark.Line, id));
        }
        else if (model.AppliedProvisions.Count > 0
            && Provisions.Parse(id) is { }
            && !model.AppliedProvisions.Contains(id))
        {
            findings.Add(new Finding("mark-unknown", $"{name} {verb} '{id}', which a selected extension replaces.", mark.File, mark.Line, id));
        }
    }

    /// <summary>
    ///     Checks one mark naming a project convention: a <c>follows</c> mark on an
    ///     element of any kind, or a <c>proves</c> mark on a test. It names a
    ///     convention the project loads from its conventions folder.
    /// </summary>
    /// <param name="element">The marked code element that carries the mark.</param>
    /// <param name="mark">The mark that names the convention.</param>
    /// <param name="verb">The mark verb shown in the finding message.</param>
    /// <param name="conventions">The identifiers of the loaded project conventions.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckConventionMark(MarkedElement element, CodeMark mark, string verb, IReadOnlySet<string> conventions, List<Finding> findings)
    {
        var name = $"{KindName(element.Kind)} '{DisplayName(element)}'";
        var id = mark.RecordId;

        if (!conventions.Contains(id))
        {
            findings.Add(new Finding("mark-unknown", $"{name} {verb} '{id}', which matches no convention.", mark.File, mark.Line, id));
        }
        else if (verb != "follows" && element.Kind is not (CodeKind.Test or CodeKind.BrowserTest))
        {
            findings.Add(new Finding("mark-unknown", $"{name} {verb} '{id}', which is a convention, not a {ExpectedTypes(element.Kind)} record.", mark.File, mark.Line, id));
        }
    }

    /// <summary>
    ///     Reports every mark on an element that takes no mark: a reading method, a
    ///     private helper, or an unrecognized class carrying a mark, or a proves mark
    ///     on a method with no test attribute. A <c>follows</c> mark is never stray.
    ///     A stray mark an unrecorded folder or trigger covers stays silent.
    /// </summary>
    /// <param name="model">The loaded project model that holds each stray mark read from the code.</param>
    /// <param name="unrecorded">The unrecorded folders and triggers whose classes keep no per-class mark finding.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStrayMarks(ProjectModel model, UnrecordedCode unrecorded, List<Finding> findings)
    {
        foreach (var stray in model.Code.StrayMarks)
        {
            if (unrecorded.Covers(stray))
            {
                continue;
            }

            foreach (var mark in stray.Marks)
            {
                if (mark.Verb == MarkVerb.Follows)
                {
                    continue;
                }

                // A method of a port, adapter, or process orchestrator anchors one
                // declared member of its record: the facet names the operation or
                // the process step it declares.
                if (AnchoredFacetOf(model, stray, mark) is { } anchored
                    && AnchoredFacetValid(model, anchored, mark))
                {
                    continue;
                }

                if (IsReadModelMarkInContractsFolder(model, stray.File, mark))
                {
                    continue;
                }

                if (IsReadModelConfigurationMark(model, stray.Class, stray.Member, stray.File, mark))
                {
                    continue;
                }

                if (IsReadModelReaderMark(model, stray, mark))
                {
                    continue;
                }

                if (IsSweepSelectionPortMark(model, stray, mark))
                {
                    continue;
                }

                var subject = mark.RecordId.Length > 0 ? mark.RecordId : null;

                findings.Add(new Finding("mark-unknown", $"{StrayName(stray)} takes no mark, but marks '{mark.RawId}'.", mark.File, mark.Line, subject));
            }
        }
    }

    /// <summary>
    ///     Reports every technical decision no code element follows: a decision under
    ///     the project's implementation decisions folder that no <c>follows</c> mark
    ///     names.
    /// </summary>
    /// <param name="model">The loaded project model that holds every decision record and each follows mark.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckDecisionsFollowed(ProjectModel model, List<Finding> findings)
    {
        var followed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            foreach (var mark in element.Marks)
            {
                if (mark.Verb == MarkVerb.Follows && mark.RecordId.Length > 0)
                {
                    followed.Add(mark.RecordId);
                }
            }
        }

        foreach (var stray in model.Code.StrayMarks)
        {
            foreach (var mark in stray.Marks)
            {
                if (mark.Verb == MarkVerb.Follows && mark.RecordId.Length > 0)
                {
                    followed.Add(mark.RecordId);
                }
            }
        }

        foreach (var mark in Readers.Operations.OperationsMarkReader.Read(model.Config))
        {
            if (mark.Id.Length > 0)
            {
                followed.Add(mark.Id);
            }
        }

        foreach (var record in model.RecordsOfType(RecordTypes.Decision))
        {
            if (!UnderImplementationDecisions(model.Config, record.File))
            {
                continue;
            }

            if (!followed.Contains(record.Id))
            {
                findings.Add(new Finding("decision-unimplemented", $"Decision '{record.Id}' is followed by no code element.", record.File, record.Line, SubjectOf(record)));
            }
        }
    }

    /// <summary>Whether the file sits under an implementation decisions folder, at product level or under a module.</summary>
    /// <param name="config">The project configuration that holds each record root.</param>
    /// <param name="file">The full path of the file under test.</param>
    /// <returns>True when the file sits under an implementation decisions folder of a record root; otherwise false.</returns>
    internal static bool UnderImplementationDecisions(ConsumerConfig config, string file)
    {
        var comparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        foreach (var root in config.RecordRoots)
        {
            var folder = Path.Combine(root, "implementation", "decisions") + Path.DirectorySeparatorChar;

            if (file.StartsWith(folder, comparison))
            {
                return true;
            }

            // A technical decision may also sit under one module: implementation/modules/<m>/decisions/.
            var modules = Path.Combine(root, "implementation", "modules") + Path.DirectorySeparatorChar;

            if (file.StartsWith(modules, comparison))
            {
                var rest = file[modules.Length..].Split(Path.DirectorySeparatorChar);

                if (rest.Length >= 3 && string.Equals(rest[1], "decisions", comparison))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Reports each guarded use case whose handler calls no aggregate method marked with the use case, except a use case that a step of the tenant-erasure process runs, whose handler erases through the repository instead.</summary>
    /// <param name="model">The loaded project model that holds each handler and aggregate method.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCaseActCalled(ProjectModel model, List<Finding> findings)
    {
        var roots = model.Code.Elements
            .Where(element => element.Kind == CodeKind.AggregateRoot)
            .Select(element => element.Class)
            .ToHashSet(StringComparer.Ordinal);
        var tenantErasureSteps = Behavior.ProcessStepChecks.TenantErasureSteps(model);
        var actsByCall = new Dictionary<(string Method, string UseCase), List<AggregateMethod>>();

        foreach (var method in model.Code.AggregateMethods)
        {
            foreach (var marked in method.UseCases)
            {
                if (!actsByCall.TryGetValue((method.Method, marked), out var acts))
                {
                    acts = [];
                    actsByCall[(method.Method, marked)] = acts;
                }

                acts.Add(method);
            }
        }

        (Dictionary<string, List<DomainServiceEntry>> ByType, HashSet<string> KnownTypes)? domainServices = null;

        foreach (var handler in model.Code.Handlers)
        {
            if (handler.Kind != "command" || handler.UseCaseId.Length == 0)
            {
                continue;
            }

            if (!model.ById.TryGetValue(handler.UseCaseId, out var useCase) || useCase.Type != RecordTypes.UseCase)
            {
                continue;
            }

            if (tenantErasureSteps.Contains(handler.UseCaseId))
            {
                continue;
            }

            if (!ChangesGuardedAggregate(model, useCase))
            {
                continue;
            }

            var called = (handler.AggregateCalls ?? [])
                .Concat(handler.FactoryCalls ?? [])
                .Any(call => ActCarries(actsByCall, roots, call, handler.UseCaseId));

            if (!called)
            {
                domainServices ??= BuildDomainServiceIndex(model);
                called = HandlerDelegatesToDomainService(model, handler, useCase, actsByCall, roots, domainServices.Value);
            }

            if (!called)
            {
                findings.Add(new Finding("use-case-act-missing", $"Use case '{handler.UseCaseId}' has no handler calling an aggregate method marked with the use case.", handler.File, handler.Line, handler.UseCaseId));
            }
        }
    }

    /// <summary>One Domain Service declaration indexed from the backend trees or Domain types.</summary>
    /// <param name="Declaration">The Domain Service type declaration.</param>
    /// <param name="Tree">The syntax tree declaring the type.</param>
    /// <param name="File">The file path holding the declaration.</param>
    private sealed record DomainServiceEntry(TypeDeclarationSyntax Declaration, SyntaxTree Tree, string File);

    /// <summary>Trivial <see cref="object"/> method names that never count as domain service delegation.</summary>
    private static readonly HashSet<string> TrivialObjectMethods = new(StringComparer.Ordinal)
    {
        "ToString", "Equals", "GetHashCode", "GetType",
    };

    /// <summary>
    ///     Whether the handler invokes a non-trivial method on an injected <c>*DomainService</c>
    ///     or a type under <c>Domain/Services/</c> that calls into a written aggregate or marked act.
    /// </summary>
    /// <param name="model">The loaded project model holding source trees and marked elements.</param>
    /// <param name="handler">The command handler under inspection.</param>
    /// <param name="useCase">The use case record the handler implements.</param>
    /// <param name="actsByCall">The aggregate methods by method name and marked use case.</param>
    /// <param name="roots">The aggregate root class names known to the code scan.</param>
    /// <param name="domainServices">The indexed Domain Service declarations and known service type names.</param>
    /// <returns>True when the handler delegates to a qualifying Domain Service method; otherwise false.</returns>
    private static bool HandlerDelegatesToDomainService(
        ProjectModel model,
        CodeHandler handler,
        Record useCase,
        Dictionary<(string Method, string UseCase), List<AggregateMethod>> actsByCall,
        HashSet<string> roots,
        (Dictionary<string, List<DomainServiceEntry>> ByType, HashSet<string> KnownTypes) domainServices)
    {
        var handlerTrees = HandlerTreesOf(model, handler);

        if (handlerTrees.Count == 0)
        {
            return false;
        }

        var writtenRoots = WrittenAggregateRoots(model, useCase);
        var allRoots = new HashSet<string>(roots, StringComparer.Ordinal);
        allRoots.UnionWith(writtenRoots);
        var visited = new HashSet<(string Class, string Method)>();

        foreach (var (tree, file) in handlerTrees)
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (handler.Class.Length > 0
                    && !string.Equals(declaration.Identifier.ValueText, handler.Class, StringComparison.Ordinal))
                {
                    continue;
                }

                if (ScopeDelegatesToDomainService(
                    declaration,
                    declaration,
                    writtenRoots,
                    allRoots,
                    roots,
                    actsByCall,
                    handler.UseCaseId,
                    domainServices,
                    visited))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether a syntax scope inside a handler or Domain Service invokes a method on an
    ///     injected or static Domain Service that reaches a written aggregate or marked act.
    /// </summary>
    /// <param name="owner">The enclosing type declaration whose constructor parameters and fields resolve receivers.</param>
    /// <param name="scope">The type or method syntax node whose invocations are scanned.</param>
    /// <param name="writtenRoots">The aggregate root class names written by the use case.</param>
    /// <param name="allRoots">The union of known and written aggregate root class names.</param>
    /// <param name="roots">The marked aggregate root class names.</param>
    /// <param name="actsByCall">The aggregate methods by method name and marked use case.</param>
    /// <param name="useCaseId">The use case identifier.</param>
    /// <param name="domainServices">The indexed Domain Service declarations and known service type names.</param>
    /// <param name="visited">Visited <c>(Class, Method)</c> pairs preventing recursion cycles.</param>
    /// <returns>True when any qualifying Domain Service call is found; otherwise false.</returns>
    private static bool ScopeDelegatesToDomainService(
        TypeDeclarationSyntax owner,
        SyntaxNode scope,
        HashSet<string> writtenRoots,
        HashSet<string> allRoots,
        HashSet<string> roots,
        Dictionary<(string Method, string UseCase), List<AggregateMethod>> actsByCall,
        string useCaseId,
        (Dictionary<string, List<DomainServiceEntry>> ByType, HashSet<string> KnownTypes) domainServices,
        HashSet<(string Class, string Method)> visited)
    {
        var receivers = ClassDetailsReader.ReceiverTypes(owner);
        var fields = AggregateCallReader.FieldTypes(owner);

        foreach (var invocation in scope.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (invocation.Expression is not MemberAccessExpressionSyntax member)
            {
                continue;
            }

            var methodName = member.Name.Identifier.ValueText;

            if (methodName.Length == 0 || TrivialObjectMethods.Contains(methodName))
            {
                continue;
            }

            var serviceType = ResolveReceiverType(invocation, member.Expression, receivers, fields);

            if (serviceType is null || !IsDomainServiceType(serviceType, domainServices.KnownTypes))
            {
                continue;
            }

            if (!domainServices.ByType.TryGetValue(serviceType, out var entries) || entries.Count == 0)
            {
                return true;
            }

            var concreteEntries = entries
                .Where(entry => entry.Declaration is not InterfaceDeclarationSyntax)
                .ToList();

            if (concreteEntries.Count == 0)
            {
                return true;
            }

            foreach (var entry in concreteEntries)
            {
                if (DomainServiceMethodTouchesAggregate(
                    entry,
                    methodName,
                    writtenRoots,
                    allRoots,
                    roots,
                    actsByCall,
                    useCaseId,
                    domainServices,
                    visited))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Whether the named method on a Domain Service (including private/internal helper methods
    ///     in the same class or chained Domain Service calls) invokes a method, factory, or
    ///     constructor on a written aggregate, or a marked act of the use case.
    /// </summary>
    /// <param name="entry">The Domain Service entry.</param>
    /// <param name="methodName">The invoked method name on the Domain Service.</param>
    /// <param name="writtenRoots">The aggregate root class names written by the use case.</param>
    /// <param name="allRoots">The union of known and written aggregate root class names.</param>
    /// <param name="roots">The marked aggregate root class names.</param>
    /// <param name="actsByCall">The aggregate methods by method name and marked use case.</param>
    /// <param name="useCaseId">The use case identifier.</param>
    /// <param name="domainServices">The indexed Domain Service declarations and known service type names.</param>
    /// <param name="visited">Visited <c>(Class, Method)</c> pairs preventing recursion cycles.</param>
    /// <returns>True when the Domain Service method reaches a written aggregate or marked act; otherwise false.</returns>
    private static bool DomainServiceMethodTouchesAggregate(
        DomainServiceEntry entry,
        string methodName,
        HashSet<string> writtenRoots,
        HashSet<string> allRoots,
        HashSet<string> roots,
        Dictionary<(string Method, string UseCase), List<AggregateMethod>> actsByCall,
        string useCaseId,
        (Dictionary<string, List<DomainServiceEntry>> ByType, HashSet<string> KnownTypes) domainServices,
        HashSet<(string Class, string Method)> visited)
    {
        var className = entry.Declaration.Identifier.ValueText;

        if (!visited.Add((className, methodName)))
        {
            return false;
        }

        var reachableMethods = ReachableMethodsInClass(entry.Declaration, methodName);
        var lineSpans = reachableMethods
            .Select(method => entry.Tree.GetLineSpan(method.Span))
            .Select(span => (Start: span.StartLinePosition.Line + 1, End: span.EndLinePosition.Line + 1))
            .ToList();

        bool InReachableLines(int line) =>
            lineSpans.Count == 0 || lineSpans.Any(span => line >= span.Start && line <= span.End);

        var writtenCalls = AggregateCallReader.AggregateCallsOf(entry.Declaration, entry.Tree, entry.File, writtenRoots)
            .Concat(AggregateCallReader.FactoryCallsOf(entry.Declaration, entry.Tree, entry.File, writtenRoots));

        if (writtenCalls.Any(call => InReachableLines(call.Line)))
        {
            return true;
        }

        var markedCalls = AggregateCallReader.AggregateCallsOf(entry.Declaration, entry.Tree, entry.File, allRoots)
            .Concat(AggregateCallReader.FactoryCallsOf(entry.Declaration, entry.Tree, entry.File, allRoots));

        if (markedCalls.Any(call => InReachableLines(call.Line) && ActCarries(actsByCall, roots, call, useCaseId)))
        {
            return true;
        }

        IEnumerable<SyntaxNode> scopes = reachableMethods.Count > 0 ? reachableMethods : [entry.Declaration];

        foreach (var scope in scopes)
        {
            foreach (var creation in scope.DescendantNodes().OfType<ObjectCreationExpressionSyntax>())
            {
                var created = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(creation.Type));

                if (writtenRoots.Contains(created))
                {
                    return true;
                }
            }

            if (ScopeDelegatesToDomainService(
                entry.Declaration,
                scope,
                writtenRoots,
                allRoots,
                roots,
                actsByCall,
                useCaseId,
                domainServices,
                visited))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Collects the named methods on a type declaration plus any same-class helper methods they transitively invoke.</summary>
    /// <param name="declaration">The declaring type.</param>
    /// <param name="methodName">The entry method name.</param>
    /// <returns>The reachable method declarations in the type.</returns>
    private static List<MethodDeclarationSyntax> ReachableMethodsInClass(TypeDeclarationSyntax declaration, string methodName)
    {
        var methodsByName = declaration.Members
            .OfType<MethodDeclarationSyntax>()
            .GroupBy(method => method.Identifier.ValueText, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);

        var collected = new List<MethodDeclarationSyntax>();
        var queue = new Queue<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        queue.Enqueue(methodName);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (!seen.Add(current) || !methodsByName.TryGetValue(current, out var methods))
            {
                continue;
            }

            foreach (var method in methods)
            {
                collected.Add(method);

                foreach (var invocation in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
                {
                    var callee = invocation.Expression switch
                    {
                        IdentifierNameSyntax plain => plain.Identifier.ValueText,
                        MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name.Identifier.ValueText,
                        _ => null,
                    };

                    if (callee is not null && methodsByName.ContainsKey(callee))
                    {
                        queue.Enqueue(callee);
                    }
                }
            }
        }

        return collected;
    }

    /// <summary>Resolves the simple type name of an invocation receiver expression, or the identifier itself for static calls.</summary>
    /// <param name="invocation">The enclosing invocation expression.</param>
    /// <param name="expression">The receiver expression before the member dot.</param>
    /// <param name="receivers">Constructor parameter and assigned member types.</param>
    /// <param name="fields">Declared field and property types.</param>
    /// <returns>The resolved simple type name, or null when the receiver shape is unrecognized.</returns>
    private static string? ResolveReceiverType(
        InvocationExpressionSyntax invocation,
        ExpressionSyntax expression,
        Dictionary<string, string> receivers,
        Dictionary<string, string> fields)
    {
        var receiver = expression switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } access => access.Name.Identifier.ValueText,
            _ => null,
        };

        if (receiver is null)
        {
            return null;
        }

        if (receivers.TryGetValue(receiver, out var type)
            || fields.TryGetValue(receiver, out type))
        {
            return DotnetNames.SimpleName(type);
        }

        var local = AggregateCallReader.AggregateLocalType(invocation, receiver, receivers);

        if (local is not null)
        {
            return DotnetNames.SimpleName(local);
        }

        return receiver;
    }

    /// <summary>Whether a simple type name names a Domain Service or a type declared under <c>Domain/Services/</c>.</summary>
    /// <param name="typeName">The simple type name.</param>
    /// <param name="knownTypes">The type names indexed from <c>Domain/Services/</c> and <c>*DomainService</c> files.</param>
    /// <returns>True when the type is a Domain Service; otherwise false.</returns>
    private static bool IsDomainServiceType(string typeName, HashSet<string> knownTypes) =>
        typeName.EndsWith("DomainService", StringComparison.Ordinal) || knownTypes.Contains(typeName);

    /// <summary>Collects the syntax trees holding the handler and any same-folder partial companion parts.</summary>
    /// <param name="model">The loaded project model holding cached syntax trees.</param>
    /// <param name="handler">The handler whose file is read.</param>
    /// <returns>The syntax trees and file paths for the handler.</returns>
    private static List<(SyntaxTree Tree, string File)> HandlerTreesOf(ProjectModel model, CodeHandler handler)
    {
        var trees = new List<(SyntaxTree Tree, string File)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddTree(string file)
        {
            if (file.Length == 0 || !seen.Add(file))
            {
                return;
            }

            if (model.SourceTrees.TryGetValue(file, out var cached))
            {
                trees.Add((cached, file));
            }
            else if (File.Exists(file))
            {
                trees.Add((Placement.ClosedFolderChecks.TreeOf(model, file), file));
            }
        }

        AddTree(handler.File);

        var folder = Path.GetDirectoryName(handler.File);

        if (folder is not null && handler.Class.Length > 0 && Directory.Exists(folder))
        {
            foreach (var candidate in Placement.ClosedFolderChecks.CsFilesUnder(model, folder))
            {
                if (Path.GetFileName(candidate).StartsWith(handler.Class, StringComparison.Ordinal))
                {
                    AddTree(candidate);
                }
            }
        }

        return trees;
    }

    /// <summary>Resolves the aggregate root class names corresponding to a use case's <c>writes</c> identifiers.</summary>
    /// <param name="model">The loaded project model holding marked aggregate root elements.</param>
    /// <param name="useCase">The use case record whose <c>writes</c> are read.</param>
    /// <returns>The aggregate root class names written by the use case.</returns>
    private static HashSet<string> WrittenAggregateRoots(ProjectModel model, Record useCase)
    {
        var writtenIds = useCase.Ids(RecordFields.Writes)
            .Select(Identifiers.BaseId)
            .ToHashSet(StringComparer.Ordinal);
        var roots = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            if (element.Kind != CodeKind.AggregateRoot)
            {
                continue;
            }

            if (element.Marks.Any(mark => writtenIds.Contains(Identifiers.BaseId(mark.RecordId))))
            {
                roots.Add(element.Class);
            }
        }

        foreach (var id in writtenIds)
        {
            if (Identifiers.TrySplit(id, out _, out _, out var name) && name.Length > 0)
            {
                roots.Add(Naming.Pascal(name));
            }
        }

        return roots;
    }

    /// <summary>Builds an index of Domain Service types from <c>Domain/Services/</c> files and <c>*DomainService</c> declarations.</summary>
    /// <param name="model">The loaded project model holding source trees and Domain types.</param>
    /// <returns>The declarations keyed by concrete and implemented interface names, plus all known Domain Service type names.</returns>
    private static (Dictionary<string, List<DomainServiceEntry>> ByType, HashSet<string> KnownTypes) BuildDomainServiceIndex(ProjectModel model)
    {
        var byType = new Dictionary<string, List<DomainServiceEntry>>(StringComparer.Ordinal);
        var known = new HashSet<string>(StringComparer.Ordinal);
        var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void IndexTree(string file, SyntaxTree tree)
        {
            if (!seenFiles.Add(file))
            {
                return;
            }

            var inServicesFolder = IsInDomainServicesFolder(file);

            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                if (GeneratedCode.IsGeneratedFileName(file) || GeneratedCode.HasGeneratedCodeAttribute(declaration))
                {
                    continue;
                }

                var name = declaration.Identifier.ValueText;

                if (!inServicesFolder && !name.EndsWith("DomainService", StringComparison.Ordinal))
                {
                    continue;
                }

                var entry = new DomainServiceEntry(declaration, tree, file);
                AddEntry(name, entry);

                if (declaration.BaseList is not null)
                {
                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        var baseName = DotnetNames.SimpleName(DotnetNames.BaseName(baseType.Type));

                        if (baseName.Length > 0
                            && (inServicesFolder || baseName.EndsWith("DomainService", StringComparison.Ordinal)))
                        {
                            AddEntry(baseName, entry);
                        }
                    }
                }
            }
        }

        void AddEntry(string key, DomainServiceEntry entry)
        {
            known.Add(key);

            if (!byType.TryGetValue(key, out var list))
            {
                list = [];
                byType[key] = list;
            }

            list.Add(entry);
        }

        foreach (var (file, tree) in model.SourceTrees)
        {
            IndexTree(file, tree);
        }

        foreach (var domainType in model.Code.DomainTypes)
        {
            if (!seenFiles.Contains(domainType.File) && File.Exists(domainType.File))
            {
                IndexTree(domainType.File, Placement.ClosedFolderChecks.TreeOf(model, domainType.File));
            }
        }

        return (byType, known);
    }

    /// <summary>Whether a file path sits under a <c>Domain/Services/</c> folder.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>True when the path contains a <c>Domain</c> segment immediately followed by <c>Services</c>; otherwise false.</returns>
    private static bool IsInDomainServicesFolder(string file)
    {
        var segments = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (string.Equals(segments[index], "Domain", StringComparison.OrdinalIgnoreCase)
                && string.Equals(segments[index + 1], "Services", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the use case changes an aggregate: one <c>writes</c> entry.</summary>
    /// <param name="model">The loaded project model.</param>
    /// <param name="useCase">The use case record whose writes field is inspected.</param>
    /// <returns>True when the use case writes an aggregate; otherwise false.</returns>
    private static bool ChangesGuardedAggregate(ProjectModel model, Record useCase) =>
        useCase.Ids(RecordFields.Writes).Count > 0;

    /// <summary>
    ///     Whether an aggregate call reaches the use case's act: the called method name
    ///     on the aggregate it calls carries the use case. A receiver naming an aggregate
    ///     type is a static call on that root; any other receiver is a held root whose
    ///     type the call does not name, so the method match stands on its own.
    /// </summary>
    /// <param name="actsByCall">The aggregate methods by method name and marked use case.</param>
    /// <param name="roots">The aggregate root class names known to the code scan.</param>
    /// <param name="call">The aggregate call made by the handler.</param>
    /// <param name="useCase">The use case identifier the called method must carry.</param>
    /// <returns>True when a method matching the call is marked with the use case; otherwise false.</returns>
    private static bool ActCarries(
        Dictionary<(string Method, string UseCase), List<AggregateMethod>> actsByCall,
        HashSet<string> roots,
        CodeCall call,
        string useCase)
    {
        if (!actsByCall.TryGetValue((call.Method, useCase), out var methods))
        {
            return false;
        }

        foreach (var method in methods)
        {
            if (!roots.Contains(call.Receiver) || method.Aggregate == call.Receiver)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports each event a marked act raises that its use case omits, and each listed event no marked act raises.</summary>
    /// <param name="model">The loaded project model that holds each use case and aggregate method.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckActEvents(ProjectModel model, List<Finding> findings)
    {
        var eventsByClass = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var domainEvent in model.Code.Events)
        {
            if (domainEvent.EventId is not null)
            {
                eventsByClass.TryAdd(domainEvent.Class, domainEvent.EventId);
            }
        }

        var methodsByUseCase = new Dictionary<string, List<AggregateMethod>>(StringComparer.Ordinal);

        foreach (var method in model.Code.AggregateMethods)
        {
            foreach (var markedId in method.UseCases.Distinct(StringComparer.Ordinal))
            {
                if (!methodsByUseCase.TryGetValue(markedId, out var held))
                {
                    held = [];
                    methodsByUseCase[markedId] = held;
                }

                held.Add(method);
            }
        }

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            var marked = methodsByUseCase.GetValueOrDefault(useCase.Id) ?? [];
            var methods = marked
                .Select(method => new ActMethodRaises(RaisedIds(eventsByClass, method)))
                .ToList();

            foreach (var decided in ActEvents.Check(useCase.Ids(RecordFields.Raises), methods))
            {
                var method = marked[decided.Method];

                if (decided.Code == "act-event-undeclared")
                {
                    findings.Add(new Finding("act-event-undeclared", $"Use case '{useCase.Id}' lists no '{decided.EventId}' in raises, but aggregate method '{method.Aggregate}.{method.Method}' marked with the use case raises it.", method.File, method.Line, useCase.Id));
                }
                else
                {
                    findings.Add(new Finding("act-event-unimplemented", $"Use case '{useCase.Id}' lists '{decided.EventId}' in raises, which no method marked with the use case raises.", method.File, method.Line, SubjectOf(useCase)));
                }
            }
        }
    }

    /// <summary>The event ids the method raises: its raised classes resolved through marked events.</summary>
    /// <param name="eventsByClass">The event record identifier of each marked domain event class.</param>
    /// <param name="method">The aggregate method whose raised classes are resolved.</param>
    /// <returns>The raised event identifiers without duplicates, in raise order.</returns>
    private static List<string> RaisedIds(Dictionary<string, string> eventsByClass, AggregateMethod method)
    {
        var ids = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raisedClass in method.Events)
        {
            if (eventsByClass.TryGetValue(raisedClass, out var id) && seen.Add(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    /// <summary>The records in model order: the by-type lists hold each type in model order, so merging several types sorts by position.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="records">The records of the types being merged.</param>
    /// <returns>The records in the order the model holds them.</returns>
    private static List<Record> InModelOrder(ProjectModel model, IEnumerable<Record> records)
    {
        var positions = new Dictionary<Record, int>(ReferenceEqualityComparer.Instance);

        for (var index = 0; index < model.Records.Count; index++)
        {
            positions.TryAdd(model.Records[index], index);
        }

        var merged = records.ToList();
        merged.Sort((left, right) => positions[left].CompareTo(positions[right]));

        return merged;
    }

    /// <summary>Reports each aggregate, reaction, job or external system record that no code element marks.</summary>
    /// <param name="model">The loaded project model that holds every record and each marked code element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckRecordsImplemented(ProjectModel model, List<Finding> findings)
    {
        var marked = new HashSet<(CodeKind Kind, string RecordId)>();

        foreach (var element in model.Code.Elements)
        {
            foreach (var mark in element.Marks)
            {
                if (mark.ProvesImplementation && MarkRules.ProvesImplementation(element.Kind))
                {
                    marked.Add((element.Kind, mark.RecordId));
                }
            }
        }

        var subjects = InModelOrder(
            model,
            model.RecordsOfType(RecordTypes.Aggregate)
                .Concat(model.RecordsOfType(RecordTypes.Reaction))
                .Concat(model.RecordsOfType(RecordTypes.Job))
                .Concat(model.RecordsOfType(RecordTypes.ExternalSystem)));

        foreach (var record in subjects)
        {
            var code = record.Type switch
            {
                RecordTypes.Aggregate => "aggregate-unimplemented",
                RecordTypes.Reaction => "reaction-unimplemented",
                RecordTypes.Job => "job-unimplemented",
                RecordTypes.ExternalSystem => "external-system-unimplemented",
                _ => null,
            };

            if (code is null)
            {
                continue;
            }

            var kind = record.Type switch
            {
                RecordTypes.Aggregate => CodeKind.AggregateRoot,
                RecordTypes.Reaction => CodeKind.EventHandler,
                RecordTypes.Job => CodeKind.Job,
                _ => CodeKind.Port,
            };
            var label = record.Type switch
            {
                RecordTypes.Aggregate => "Aggregate",
                RecordTypes.Reaction => "Reaction",
                RecordTypes.Job => "Job",
                _ => "External system",
            };
            var element = record.Type switch
            {
                RecordTypes.Aggregate => "aggregate root",
                RecordTypes.Reaction => "event handler",
                RecordTypes.Job => "job host",
                _ => "port",
            };

            if (!marked.Contains((kind, record.Id)))
            {
                findings.Add(new Finding(code, $"{label} '{record.Id}' has no {element} carrying its mark.", record.File, record.Line, SubjectOf(record)));
            }
        }
    }

    /// <summary>Reports each browser or API use case that no endpoint element or pipeline handler marks.</summary>
    /// <param name="model">The loaded project model that holds every use case and each endpoint element.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCaseExposed(ProjectModel model, List<Finding> findings)
    {
        // A use case is exposed when an endpoint element carries its mark, or
        // a type under an Infrastructure/Pipeline/ folder does: a pipeline
        // handler with the use case's implements mark serves as its endpoint.
        var exposed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            if (element.Kind != CodeKind.Endpoint && !IsPipelineHandler(element.File))
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.ProvesImplementation)
                {
                    exposed.Add(mark.RecordId);
                }
            }
        }

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            var entry = useCase.Ids(RecordFields.Via).FirstOrDefault(id =>
                model.ById.TryGetValue(id, out var point)
                && point.Type == RecordTypes.EntryPoint
                && point.Field(RecordFields.Kind) is "browser" or "api");

            if (entry is null || exposed.Contains(useCase.Id))
            {
                continue;
            }

            findings.Add(new Finding("use-case-endpoint-missing", $"Use case '{useCase.Id}' is reached through '{entry}', but no endpoint carries its mark.", useCase.File, useCase.Line, SubjectOf(useCase)));
        }
    }

    /// <summary>Whether the file sits under a module <c>Infrastructure/Pipeline/</c> folder: an <c>Infrastructure</c> folder holding a <c>Pipeline</c> folder above the file, at any depth.</summary>
    /// <param name="file">The full path of the file under test.</param>
    /// <returns>True when the file sits under an <c>Infrastructure/Pipeline/</c> folder.</returns>
    private static bool IsPipelineHandler(string file)
    {
        var folders = file.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index + 2 < folders.Length; index++)
        {
            if (string.Equals(folders[index], "Infrastructure", StringComparison.OrdinalIgnoreCase)
                && string.Equals(folders[index + 1], "Pipeline", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports each declared effect edge of a use case, reaction or job that no handler or host dispatch takes.</summary>
    /// <param name="model">The loaded project model that holds every behavior record and each scanned dispatch.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEffectsImplemented(ProjectModel model, List<Finding> findings)
    {
        var handlerDispatches = new Dictionary<string, List<CodeDispatch>>(StringComparer.Ordinal);
        var hostDispatchesByUseCase = new Dictionary<string, List<CodeDispatch>>(StringComparer.Ordinal);
        var hostDispatchesByRecord = new Dictionary<string, List<CodeDispatch>>(StringComparer.Ordinal);

        void Hold(Dictionary<string, List<CodeDispatch>> into, string id, IEnumerable<CodeDispatch> dispatches)
        {
            if (!into.TryGetValue(id, out var held))
            {
                held = [];
                into[id] = held;
            }

            held.AddRange(dispatches);
        }

        foreach (var handler in model.Code.Handlers)
        {
            Hold(handlerDispatches, handler.UseCaseId, handler.Dispatches ?? []);
        }

        foreach (var host in HostRow.All(model))
        {
            if (host.Dispatches is null)
            {
                continue;
            }

            if (host.UseCaseId is not null)
            {
                Hold(hostDispatchesByUseCase, host.UseCaseId, host.Dispatches);
            }

            if (host.RecordId is not null)
            {
                Hold(hostDispatchesByRecord, host.RecordId, host.Dispatches);
            }
        }

        var holders = InModelOrder(
            model,
            model.RecordsOfType(RecordTypes.UseCase)
                .Concat(model.RecordsOfType(RecordTypes.Reaction))
                .Concat(model.RecordsOfType(RecordTypes.Job)));

        foreach (var record in holders)
        {
            var edges = (record.Type == RecordTypes.UseCase ? EffectEdges.UseCaseEdges(record) : EffectEdges.HolderEdges(record))
                .Distinct()
                .ToList();

            if (edges.Count == 0)
            {
                continue;
            }

            var dispatches = new List<CodeDispatch>();

            if (record.Type == RecordTypes.UseCase)
            {
                if (handlerDispatches.TryGetValue(record.Id, out var handled))
                {
                    dispatches.AddRange(handled);
                }

                if (hostDispatchesByUseCase.TryGetValue(record.Id, out var hosted))
                {
                    dispatches.AddRange(hosted);
                }
            }
            else if (hostDispatchesByRecord.TryGetValue(record.Id, out var held))
            {
                dispatches.AddRange(held);
            }

            var label = record.Type switch
            {
                RecordTypes.UseCase => "Use case",
                RecordTypes.Reaction => "Reaction",
                _ => "Job",
            };

            // A dispatch declares only an edge of its own verb, except a calls
            // dispatch, which may declare a sends edge, and a dispatch of any
            // other verb, which EdgeDeclared accepts for every edge. A
            // publishes dispatch declares none.
            var byVerb = new Dictionary<string, List<CodeDispatch>>(StringComparer.Ordinal);
            var otherVerb = new List<CodeDispatch>();

            foreach (var dispatch in dispatches)
            {
                if (dispatch.Verb is "runs" or "queries" or "sends" or "calls")
                {
                    if (!byVerb.TryGetValue(dispatch.Verb, out var sameVerb))
                    {
                        sameVerb = [];
                        byVerb[dispatch.Verb] = sameVerb;
                    }

                    sameVerb.Add(dispatch);
                }
                else if (dispatch.Verb != "publishes")
                {
                    otherVerb.Add(dispatch);
                }
            }

            var holderFiles = HolderFilesOf(model, record);

            bool Declared((string Verb, string Target) edge) =>
                otherVerb.Any(dispatch => EffectEdges.EdgeDeclared(model, [edge], dispatch))
                || (byVerb.TryGetValue(edge.Verb, out var sameVerb) && sameVerb.Any(dispatch => EffectEdges.EdgeDeclared(model, [edge], dispatch)))
                || (edge.Verb == RecordFields.Sends
                    && byVerb.TryGetValue(RecordFields.Calls, out var calls)
                    && calls.Any(dispatch => EffectEdges.EdgeDeclared(model, [edge], dispatch)))
                || HelperEffectDeclared(model, holderFiles, edge)
                || PortOperationEffectDeclared(model, edge, dispatches);

            foreach (var edge in edges)
            {
                if (!Declared(edge))
                {
                    findings.Add(new Finding("effect-unimplemented", $"{label} '{record.Id}' declares '{edge.Verb} {edge.Target}', which no code takes.", record.File, record.Line, SubjectOf(record)));
                }
            }
        }
    }

    /// <summary>The source files of the handlers and hosts that carry one behavior record: its use-case handlers, and the reaction or job hosts naming it.</summary>
    /// <param name="model">The loaded project model that holds every scanned handler and host.</param>
    /// <param name="record">The behavior record whose holder files are wanted.</param>
    /// <returns>The distinct holder files, in handler then host order.</returns>
    private static List<string> HolderFilesOf(ProjectModel model, Record record)
    {
        var files = new List<string>();

        foreach (var handler in model.Code.Handlers.Where(handler => string.Equals(handler.UseCaseId, record.Id, StringComparison.Ordinal)))
        {
            if (handler.File.Length > 0 && !files.Contains(handler.File, StringComparer.Ordinal))
            {
                files.Add(handler.File);
            }
        }

        foreach (var host in HostRow.All(model).Where(host =>
                     string.Equals(host.RecordId, record.Id, StringComparison.Ordinal)
                     || string.Equals(host.UseCaseId, record.Id, StringComparison.Ordinal)))
        {
            if (host.File.Length > 0 && !files.Contains(host.File, StringComparer.Ordinal))
            {
                files.Add(host.File);
            }
        }

        return files;
    }

    /// <summary>
    ///     Whether a declared runs, queries or sends edge is taken through a local
    ///     helper's return type: a private or static helper method in a holder file
    ///     whose declared return type names the edge's message, invoked to build
    ///     the argument of a send or query call, as in
    ///     <c>await _commands.SendAsync(await BuildApproveAsync(...), cancellationToken)</c>.
    ///     The dispatch scan resolves a constructed message but not a helper-built
    ///     one, so the edge reads untaken there; the helper's return type is the
    ///     resolved message type, matched exactly, never by substring.
    /// </summary>
    /// <param name="model">The loaded project model that resolves message names to use-case records.</param>
    /// <param name="files">The holder handler and host files to scan.</param>
    /// <param name="edge">The declared edge under test.</param>
    /// <returns>True when a helper-built message of the edge's target is sent or queried in a holder file; otherwise false.</returns>
    private static bool HelperEffectDeclared(ProjectModel model, List<string> files, (string Verb, string Target) edge)
    {
        if (edge.Verb is not ("runs" or "queries" or "sends"))
        {
            return false;
        }

        foreach (var file in files)
        {
            SyntaxTree? tree = null;

            if (model.SourceTrees.TryGetValue(file, out var cached))
            {
                tree = cached;
            }
            else if (File.Exists(file))
            {
                try
                {
                    tree = Placement.ClosedFolderChecks.TreeOf(model, file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }
            }

            if (tree is null)
            {
                continue;
            }

            var helpers = HelperReturnTypesOf(tree.GetRoot());

            if (helpers.Count == 0)
            {
                continue;
            }

            foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (InvocationNameOf(invocation) is not ("SendAsync" or "QueryAsync" or "Send" or "Query")
                    || invocation.ArgumentList.Arguments.Count == 0)
                {
                    continue;
                }

                foreach (var built in HelperBuiltTypesOf(invocation.ArgumentList.Arguments[0].Expression, invocation, helpers))
                {
                    if (HelperBuiltMatches(model, edge, built))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Every local helper method of one syntax root by name, with the simple message type its declared return type names: private and static methods and local functions, unwrapping <c>Task</c>, <c>ValueTask</c> and nullability.</summary>
    /// <param name="root">The syntax root to read.</param>
    /// <returns>The helper names with their return type names.</returns>
    private static Dictionary<string, HashSet<string>> HelperReturnTypesOf(SyntaxNode root)
    {
        var helpers = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void Hold(string name, TypeSyntax returnType)
        {
            if (ReturnTypeNameOf(returnType) is { Length: > 0 } built)
            {
                if (!helpers.TryGetValue(name, out var held))
                {
                    held = new HashSet<string>(StringComparer.Ordinal);
                    helpers[name] = held;
                }

                held.Add(built);
            }
        }

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (method.Modifiers.Any(modifier =>
                    modifier.IsKind(SyntaxKind.PrivateKeyword)
                    || modifier.IsKind(SyntaxKind.StaticKeyword)
                    || modifier.IsKind(SyntaxKind.ProtectedKeyword)))
            {
                Hold(method.Identifier.ValueText, method.ReturnType);
            }
        }

        foreach (var local in root.DescendantNodes().OfType<LocalFunctionStatementSyntax>())
        {
            Hold(local.Identifier.ValueText, local.ReturnType);
        }

        return helpers;
    }

    /// <summary>The simple type name a helper return type builds: the task argument without nullability, or the type itself.</summary>
    /// <param name="type">The return type as written.</param>
    /// <returns>The simple type name, or an empty string when it has none.</returns>
    private static string ReturnTypeNameOf(TypeSyntax type)
    {
        var inner = type;

        if (inner is NullableTypeSyntax nullable)
        {
            inner = nullable.ElementType;
        }

        if (inner is GenericNameSyntax task
            && task.Identifier.ValueText is ("Task" or "ValueTask")
            && task.TypeArgumentList.Arguments.Count == 1)
        {
            inner = task.TypeArgumentList.Arguments[0];

            if (inner is NullableTypeSyntax element)
            {
                inner = element.ElementType;
            }
        }

        return SimpleBaseNameOf(inner);
    }

    /// <summary>The method name an invocation calls, as written.</summary>
    /// <param name="invocation">The invocation under test.</param>
    /// <returns>The simple method name, or null when the invocation names none.</returns>
    private static string? InvocationNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        _ => null,
    };

    /// <summary>The message types a dispatch argument carries through a helper: the helper's return types when the argument invokes a helper directly, or a local initialized from a helper invocation.</summary>
    /// <param name="expression">The dispatch call argument.</param>
    /// <param name="invocation">The dispatch invocation holding the argument.</param>
    /// <param name="helpers">The local helper return types by helper name.</param>
    /// <returns>The resolved message type names.</returns>
    private static List<string> HelperBuiltTypesOf(ExpressionSyntax expression, InvocationExpressionSyntax invocation, Dictionary<string, HashSet<string>> helpers)
    {
        var built = new List<string>();
        var current = UnwrapAwaitOf(expression);

        if (current is InvocationExpressionSyntax call
            && InvocationNameOf(call) is { } direct
            && helpers.TryGetValue(direct, out var directTypes))
        {
            built.AddRange(directTypes);
            return built;
        }

        if (current is IdentifierNameSyntax variable)
        {
            var scope = invocation.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();

            if (scope is null)
            {
                return built;
            }

            foreach (var declarator in scope.DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                if (string.Equals(declarator.Identifier.ValueText, variable.Identifier.ValueText, StringComparison.Ordinal)
                    && declarator.Initializer?.Value is { } initializer
                    && UnwrapAwaitOf(initializer) is InvocationExpressionSyntax builtByHelper
                    && InvocationNameOf(builtByHelper) is { } helperName
                    && helpers.TryGetValue(helperName, out var types))
                {
                    built.AddRange(types);
                }
            }

            foreach (var assignment in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
                    && assignment.Left is IdentifierNameSyntax target
                    && string.Equals(target.Identifier.ValueText, variable.Identifier.ValueText, StringComparison.Ordinal)
                    && UnwrapAwaitOf(assignment.Right) is InvocationExpressionSyntax assignedByHelper
                    && InvocationNameOf(assignedByHelper) is { } assignedName
                    && helpers.TryGetValue(assignedName, out var assignedTypes))
                {
                    built.AddRange(assignedTypes);
                }
            }
        }

        return built;
    }

    /// <summary>The expression under every await wrapper.</summary>
    /// <param name="expression">The expression to unwrap.</param>
    /// <returns>The innermost expression.</returns>
    private static ExpressionSyntax UnwrapAwaitOf(ExpressionSyntax expression)
    {
        var current = expression;

        while (current is AwaitExpressionSyntax awaited)
        {
            current = awaited.Expression;
        }

        return current;
    }

    /// <summary>Whether one helper-built message type names a declared edge: a runs or queries target by its use-case record name, a sends target by its notification name stem.</summary>
    /// <param name="model">The loaded project model that resolves message names to use-case records.</param>
    /// <param name="edge">The declared edge under test.</param>
    /// <param name="built">The helper-built message type name.</param>
    /// <returns>True when the built type names the edge target; otherwise false.</returns>
    private static bool HelperBuiltMatches(ProjectModel model, (string Verb, string Target) edge, string built)
    {
        if (edge.Verb is "runs" or "queries")
        {
            var stems = new HashSet<string>(StringComparer.Ordinal) { Naming.Kebab(built) };

            foreach (var suffix in new[] { "Command", "Query" })
            {
                if (built.EndsWith(suffix, StringComparison.Ordinal) && built.Length > suffix.Length)
                {
                    stems.Add(Naming.Kebab(built[..^suffix.Length]));
                }
            }

            return stems.Any(stem => model.RecordsByName[stem]
                .Any(record => record.Type == RecordTypes.UseCase
                    && string.Equals(record.Id, edge.Target, StringComparison.Ordinal)));
        }

        var stem = built;

        foreach (var suffix in new[] { "IntegrationEvent", "ModuleEvent", "Notification", "Event", "Message" })
        {
            if (stem.EndsWith(suffix, StringComparison.Ordinal) && stem.Length > suffix.Length)
            {
                stem = stem[..^suffix.Length];
                break;
            }
        }

        var kebab = Naming.Kebab(stem);
        var rest = edge.Target.Contains('/') ? edge.Target[(edge.Target.IndexOf('/') + 1)..] : edge.Target;
        var normalized = rest.Replace('.', '-');
        var last = rest.Contains('.') ? rest[(rest.LastIndexOf('.') + 1)..] : rest;

        return kebab == normalized || kebab == last;
    }

    /// <summary>
    ///     Whether a sends edge is taken by a one-to-one port operation call: the
    ///     notification names its external system in <c>via</c>, that system declares
    ///     exactly one operation, and a calls dispatch names that operation on the
    ///     port the system names. The marked-port path in the edge rules covers a
    ///     marked port; this admits the same mapping when the port carries its
    ///     system's name without a mark, by exact name equality on both sides.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the notification and its external system.</param>
    /// <param name="edge">The declared edge under test.</param>
    /// <param name="dispatches">The holder dispatches already scanned.</param>
    /// <returns>True when a calls dispatch takes the sends edge one-to-one; otherwise false.</returns>
    private static bool PortOperationEffectDeclared(ProjectModel model, (string Verb, string Target) edge, List<CodeDispatch> dispatches)
    {
        if (edge.Verb != RecordFields.Sends
            || !model.ById.TryGetValue(edge.Target, out var notification)
            || notification.Type != RecordTypes.Notification
            || notification.Field(RecordFields.Via) is not { Length: > 0 } systemId
            || !model.ById.TryGetValue(systemId, out var system)
            || system.Type != RecordTypes.ExternalSystem)
        {
            return false;
        }

        var operations = system.Objects(RecordFields.Operations)
            .Select(operation => operation.TryGetProperty(RecordFields.Name, out var name)
                && name.ValueKind == System.Text.Json.JsonValueKind.String
                    ? name.GetString()
                    : null)
            .Where(name => name is { Length: > 0 })
            .Select(name => name!)
            .ToList();

        if (operations.Count != 1)
        {
            return false;
        }

        var systemName = systemId.Contains('/') ? systemId[(systemId.LastIndexOf('/') + 1)..] : systemId;
        var systemSegment = systemName.Contains('.') ? systemName[(systemName.LastIndexOf('.') + 1)..] : systemName;

        foreach (var dispatch in dispatches.Where(dispatch => dispatch.Verb == RecordFields.Calls))
        {
            var method = dispatch.Target;

            if (method.EndsWith("Async", StringComparison.Ordinal) && method.Length > "Async".Length)
            {
                method = method[..^"Async".Length];
            }

            if (!string.Equals(Naming.Kebab(method), operations[0], StringComparison.Ordinal))
            {
                continue;
            }

            var port = dispatch.Detail;

            if (port.Length > 1 && port[0] == 'I' && char.IsUpper(port[1]))
            {
                port = port[1..];
            }

            if (port.EndsWith("Adapter", StringComparison.Ordinal) && port.Length > "Adapter".Length)
            {
                port = port[..^"Adapter".Length];
            }

            if (port.EndsWith("Port", StringComparison.Ordinal) && port.Length > "Port".Length)
            {
                port = port[..^"Port".Length];
            }

            if (string.Equals(Naming.Kebab(port), systemSegment, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports each browser or device use case that no screen calls on a frontend serving its entry point, except a use case a provider callback runs through a pipeline handler.</summary>
    /// <param name="model">The loaded project model that holds every use case, screen and frontend.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckUseCaseReached(ProjectModel model, List<Finding> findings)
    {
        // A use case a provider callback runs needs no screen call: its
        // pipeline handler is its endpoint.
        var pipelineMarked = new HashSet<string>(StringComparer.Ordinal);

        foreach (var element in model.Code.Elements)
        {
            if (!IsPipelineHandler(element.File))
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.ProvesImplementation)
                {
                    pipelineMarked.Add(mark.RecordId);
                }
            }
        }

        var calledByFrontend = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var calledAnywhere = new HashSet<string>(StringComparer.Ordinal);
        var servingByEntry = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var offersByFrontend = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var offersByEntry = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        void Hold<TKey>(Dictionary<TKey, HashSet<string>> into, TKey key, string id)
            where TKey : notnull
        {
            if (!into.TryGetValue(key, out var held))
            {
                held = new HashSet<string>(StringComparer.Ordinal);
                into[key] = held;
            }

            held.Add(id);
        }

        foreach (var screen in model.Screens)
        {
            foreach (var called in screen.UseCases)
            {
                calledAnywhere.Add(called);
                Hold(calledByFrontend, screen.Frontend, called);
            }

            if (screen.ScreenId is { } screenId
                && model.ById.TryGetValue(screenId, out var screenRecord))
            {
                if (FrontendRecords.EntryPointOf(screenRecord) is { } entryOf)
                {
                    Hold(servingByEntry, entryOf, screen.Frontend);
                }

                foreach (var offered in screenRecord.Ids(RecordFields.Offers))
                {
                    Hold(offersByFrontend, screen.Frontend, offered);
                }
            }
        }

        foreach (var screenRecord in ScreenRecords(model))
        {
            if (FrontendRecords.EntryPointOf(screenRecord) is not { } entryOf)
            {
                continue;
            }

            foreach (var offered in screenRecord.Ids(RecordFields.Offers))
            {
                Hold(offersByEntry, entryOf, offered);
            }
        }

        foreach (var useCase in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (pipelineMarked.Contains(useCase.Id))
            {
                continue;
            }

            var entries = useCase.Ids(RecordFields.Via).Where(id =>
                model.ById.TryGetValue(id, out var point)
                && point.Type == RecordTypes.EntryPoint
                && point.Field(RecordFields.Kind) is "browser" or "device").ToList();

            foreach (var entry in entries)
            {
                // A use case the entry point's companion panel invokes needs no
                // screen call: the companion stands beside every screen of the shell.
                if (model.ById.TryGetValue(entry, out var point)
                    && string.Equals(point.CompanionUseCase(), useCase.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                // Per frontend: the frontends serving this entry point are those
                // holding a route for a screen of it. When none is known, the
                // project-wide screen set decides, as before.
                var serving = model.Config.Frontends
                    .Where(frontend => servingByEntry.TryGetValue(entry, out var servingSet) && servingSet.Contains(frontend.Name))
                    .ToList();

                if (serving.Count == 0)
                {
                    var reachedAnywhere = calledAnywhere.Contains(useCase.Id)
                        || (offersByEntry.TryGetValue(entry, out var offeredAnywhere) && offeredAnywhere.Contains(useCase.Id));

                    if (!reachedAnywhere)
                    {
                        findings.Add(new Finding("use-case-unreached", $"Use case '{useCase.Id}' is reached through '{entry}', but no screen calls it.", useCase.File, useCase.Line, SubjectOf(useCase)));
                    }

                    continue;
                }

                foreach (var frontend in serving)
                {
                    var reached = (calledByFrontend.TryGetValue(frontend.Name, out var called) && called.Contains(useCase.Id))
                        || (offersByFrontend.TryGetValue(frontend.Name, out var offered) && offered.Contains(useCase.Id));

                    if (!reached)
                    {
                        findings.Add(new Finding("use-case-unreached", $"Use case '{useCase.Id}' is reached through '{entry}', but no screen calls it.", useCase.File, useCase.Line, SubjectOf(useCase)));
                    }
                }
            }
        }
    }

    /// <summary>Reports each use-case folder, event handler and job host with no record behind one finding each.</summary>
    /// <param name="unrecorded">The unrecorded folders and triggers.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <follows>litespec/core/layers#implement-only-declared-behavior</follows>
    private static void CheckUnrecorded(UnrecordedCode unrecorded, List<Finding> findings)
    {
        foreach (var folder in unrecorded.Folders)
        {
            findings.Add(new Finding("use-case-unrecorded", folder.Message, folder.File, folder.Line, folder.RecordId));
        }

        foreach (var trigger in unrecorded.Triggers)
        {
            findings.Add(new Finding(trigger.Code, trigger.Message, trigger.File, trigger.Line, trigger.Subject));
        }
    }

    /// <summary>The stray element a mark finding names: its method, or its type.</summary>
    /// <param name="stray">The stray mark holder read from a method or a type.</param>
    /// <returns>The method name with its type, or the type name alone when no member is marked.</returns>
    private static string StrayName(StrayMark stray) =>
        stray.Member is { Length: > 0 } member ? $"Method '{stray.Class}.{member}'" : $"Type '{stray.Class}'";

    /// <summary>The record types a mark on the kind may name, in plain words.</summary>
    /// <param name="kind">The scanned code element kind.</param>
    /// <returns>The record types a mark on the kind may name, joined as alternatives.</returns>
    private static string ExpectedTypes(CodeKind kind) =>
        string.Join(" or ", MarkRules.RecordTypes(kind));

    /// <summary>
    ///     Whether the kind is an optional supporting kind: present only when the
    ///     record calls for that part, so an unmarked element of the kind needs no
    ///     mark. A marked one must carry a valid facet, which the link check holds.
    /// </summary>
    /// <param name="kind">The scanned code element kind.</param>
    /// <returns>True when the kind is an optional supporting kind.</returns>
    private static bool IsOptionalSupportingKind(CodeKind kind) =>
        kind is CodeKind.Parser or CodeKind.Mappings or CodeKind.InputPart or CodeKind.OutputPart
            or CodeKind.TransportPart or CodeKind.AggregateState or CodeKind.AggregatePart
            or CodeKind.TypedIdentifier or CodeKind.Repository or CodeKind.PersistencePart
            or CodeKind.ReadModelPart or CodeKind.RuleTableRow or CodeKind.PortPart
            or CodeKind.FrontendPart;

    /// <summary>
    ///     Whether a mark on the kind must carry a facet: every facet-bearing kind
    ///     but the technical class, whose bare marks name whole Behavior records.
    /// </summary>
    /// <param name="kind">The scanned code element kind.</param>
    /// <returns>True when a bare mark on the kind is not enough.</returns>
    private static bool RequiresFacetOnMark(CodeKind kind) =>
        kind != CodeKind.Technical && MarkRules.FacetsOf(kind).Count > 0;

    /// <summary>
    ///     The anchored member facet a mark carries, or null when the mark is
    ///     no anchor. An anchor is an <c>implements</c> mark whose facet
    ///     names one declared member of the record its bare identifier names: an
    ///     <c>external-system/&lt;id&gt;#&lt;operation&gt;</c> mark on a method of a port or
    ///     adapter, or a <c>process/&lt;id&gt;#step-&lt;act&gt;</c> mark on a process
    ///     orchestrator, process part or technical class, at method level or on
    ///     the type itself. The facet names the operation or
    ///     step the element serves, judged against the record's declared members
    ///     rather than any type-level facet vocabulary.
    /// </summary>
    /// <param name="element">The marked code element carrying the mark.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>The anchored facet kind, or null when the mark anchors nothing.</returns>
    private static AnchoredMemberFacet? AnchoredFacetOf(MarkedElement element, CodeMark mark)
    {
        if (mark.Verb != MarkVerb.Implements
            || mark.Facet is not { Length: > 0 } facet)
        {
            return null;
        }

        if (element.Member is { Length: > 0 }
            && element.Kind is CodeKind.Port or CodeKind.Adapter
            && mark.RecordId.StartsWith("external-system/", StringComparison.Ordinal))
        {
            return AnchoredMemberFacet.ExternalOperation;
        }

        if (element.Kind is CodeKind.ProcessOrchestrator or CodeKind.ProcessPart or CodeKind.Technical
            && mark.RecordId.StartsWith("process/", StringComparison.Ordinal)
            && IsStepFacetText(facet))
        {
            return AnchoredMemberFacet.ProcessStep;
        }

        return null;
    }

    /// <summary>
    ///     The anchored member facet a stray method mark carries, or null when the
    ///     mark is no anchor: its facet is present and the type holding the method
    ///     is an element of the kind the anchor belongs to.
    /// </summary>
    /// <param name="model">The loaded project model holding every record and code element.</param>
    /// <param name="stray">The stray mark holder read from a method or a type.</param>
    /// <param name="mark">The mark under test.</param>
    /// <returns>The anchored facet kind, or null when the stray mark anchors nothing.</returns>
    private static AnchoredMemberFacet? AnchoredFacetOf(ProjectModel model, StrayMark stray, CodeMark mark)
    {
        if (mark.Verb != MarkVerb.Implements
            || mark.Facet is not { Length: > 0 } facet
            || stray.Member is not { Length: > 0 })
        {
            return null;
        }

        foreach (var element in model.Code.Elements)
        {
            if (!string.Equals(element.Class, stray.Class, StringComparison.Ordinal))
            {
                continue;
            }

            if (element.Kind is CodeKind.Port or CodeKind.Adapter
                && mark.RecordId.StartsWith("external-system/", StringComparison.Ordinal))
            {
                return AnchoredMemberFacet.ExternalOperation;
            }

            if (element.Kind is CodeKind.ProcessOrchestrator or CodeKind.ProcessPart or CodeKind.Technical
                && mark.RecordId.StartsWith("process/", StringComparison.Ordinal)
                && IsStepFacetText(facet))
            {
                return AnchoredMemberFacet.ProcessStep;
            }
        }

        return null;
    }

    /// <summary>Whether the facet text is a parameterized process step facet: <c>step-&lt;act&gt;</c> with a non-empty act.</summary>
    /// <param name="facet">The facet under test.</param>
    /// <returns>True when the facet names a process step act.</returns>
    private static bool IsStepFacetText(string facet) =>
        facet.StartsWith("step-", StringComparison.Ordinal) && facet.Length > "step-".Length;

    /// <summary>
    ///     Whether the anchored facet names a member the record its bare identifier
    ///     names declares: an operation of the external system, or a step identifier
    ///     of the process.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the marked record.</param>
    /// <param name="anchored">The anchored facet kind.</param>
    /// <param name="mark">The anchor mark under test.</param>
    /// <returns>True when the facet is one of the record's declared members.</returns>
    private static bool AnchoredFacetValid(ProjectModel model, AnchoredMemberFacet anchored, CodeMark mark) =>
        anchored == AnchoredMemberFacet.ProcessStep
            ? ProcessStepValid(model, mark)
            : ExternalOperationValid(model, mark);

    /// <summary>
    ///     Whether the mark's facet names a step the process record the bare
    ///     identifier names declares in its steps: the act after <c>step-</c> is one
    ///     of the declared step identifiers.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the marked record.</param>
    /// <param name="mark">The anchor mark under test.</param>
    /// <returns>True when the facet is one of the process's declared steps.</returns>
    private static bool ProcessStepValid(ProjectModel model, CodeMark mark) =>
        mark.Facet is { } facet
        && IsStepFacetText(facet)
        && model.ById.TryGetValue(mark.RecordId, out var process)
        && process.Type == RecordTypes.Process
        && Behavior.ProcessStepChecks.StepsOf(process)
            .Any(step => string.Equals(step.Id, facet.Substring("step-".Length), StringComparison.Ordinal));

    /// <summary>
    ///     Whether the mark's facet names an operation the external system record
    ///     the bare identifier names declares in its operations.
    /// </summary>
    /// <param name="model">The loaded project model that resolves the marked record.</param>
    /// <param name="mark">The anchor mark under test.</param>
    /// <returns>True when the facet is one of the system's declared operations.</returns>
    private static bool ExternalOperationValid(ProjectModel model, CodeMark mark) =>
        mark.Facet is { } operation
        && model.ById.TryGetValue(mark.RecordId, out var system)
        && system.Type == RecordTypes.ExternalSystem
        && SchemaLinkResolution.OperationNames(system).Contains(operation, StringComparer.Ordinal);

    /// <summary>One anchored member facet: the declared member a method mark names.</summary>
    private enum AnchoredMemberFacet
    {
        /// <summary>An external system operation anchor on a port or adapter method.</summary>
        ExternalOperation,

        /// <summary>A process step anchor on a process orchestrator or part method.</summary>
        ProcessStep,
    }

    /// <summary>
    ///     The facet folder the file sits in when that folder is the wrong sibling
    ///     for the facet: the folder directly above the file is a known facet
    ///     folder (Inputs, Outputs, Requests, Responses, Definitions, Contracts,
    ///     Validators, Parsers, Mappings) that the facet does not belong in. A file
    ///     directly in its use-case folder names no sibling, so it never mismatches.
    /// </summary>
    /// <param name="segments">The file path segments with the module folder first and the file name last.</param>
    /// <param name="facet">The facet the mark carries.</param>
    /// <returns>The wrong sibling folder, or null when the placement is gentle enough.</returns>
    private static string? FacetFolderMismatch(string[] segments, string facet)
    {
        if (segments.Length < 2 || FacetFolders(facet) is not { } allowed)
        {
            return null;
        }

        var parent = segments[^2];

        if (!IsFacetFolder(parent) || allowed.Any(folder => SameName(folder, parent)))
        {
            return null;
        }

        return parent;
    }

    /// <summary>Whether a folder name is one of the known facet subfolders.</summary>
    /// <param name="folder">The folder name as written on disk.</param>
    /// <returns>True when the folder is a known facet subfolder.</returns>
    private static bool IsFacetFolder(string folder) =>
        folder is "Inputs" or "Outputs" or "Contracts" or "Requests" or "Responses"
            or "Definitions" or "Validators" or "Parsers" or "Mappings";

    /// <summary>The subfolders a facet belongs in, or null when the facet names no subfolder rule.</summary>
    /// <param name="facet">The facet the mark carries.</param>
    /// <returns>The allowed subfolder names, or null for a facet with no folder rule.</returns>
    private static string[]? FacetFolders(string facet) => facet switch
    {
        "inputs" => ["Inputs", "Contracts"],
        "outputs" => ["Outputs", "Contracts"],
        "request" or "route" or "query-string" => ["Requests"],
        "response" => ["Responses"],
        "authorization" or "audit" or "tenancy" or "idempotency" or "hold" => ["Definitions"],
        "validation" => ["Validators"],
        "parser" => ["Parsers"],
        "mappings" => ["Mappings"],
        _ => null,
    };
}
