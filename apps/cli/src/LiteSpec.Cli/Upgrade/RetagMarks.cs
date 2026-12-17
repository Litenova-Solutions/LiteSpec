using System.Text;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Upgrade;

/// <summary>
///     The mechanical retagging half of <c>litespec upgrade</c>: parses every consumer C# file with
///     Roslyn syntax (no semantic model), builds a handler index from <c>ICommandHandler</c> and
///     <c>IQueryHandler</c> marks, and performs four surgical upgrades on <c>implements</c> marks:
///     legacy <c>event/</c> and <c>refusal/</c> prefixes become <c>domain-event/</c> and <c>rule/</c>;
///     a bare mark on a supporting kind (a pipeline definition, a validator, a process state, a job
///     part, or a message part) gains its facet; an unmarked pipeline definition or validator gains
///     the facet-qualified mark of the use case its message handler names; and an unmarked
///     <c>IModule</c> entry type gains its <c>module/&lt;id&gt;</c> mark. Every edit replaces only the
///     identifier span a mark already carries, or inserts one whole line, so formatting, indentation
///     and line endings survive. Running the retagging a second time makes no further edits, so the
///     files stay byte-identical. A definition whose message no handler resolves unambiguously is
///     left untouched and reported instead of guessed at.
/// </summary>
/// <follows>litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate</follows>
static class RetagMarks
{
    /// <summary>The outcome of one retagging scan: per-kind counts, the ambiguous items, and the files.</summary>
    /// <param name="RetaggedCount">The bare marks rewritten to carry their facet.</param>
    /// <param name="PopulatedCount">The missing marks inserted on unmarked definitions and validators.</param>
    /// <param name="ModuleMarkedCount">The <c>module/&lt;id&gt;</c> marks inserted on module entry types.</param>
    /// <param name="LegacyPrefixCount">The legacy <c>event/</c> and <c>refusal/</c> prefixes rewritten.</param>
    /// <param name="AmbiguousCount">The types left untouched because their mark could not be resolved.</param>
    /// <param name="AmbiguousItems">One report line per ambiguous type, in path order.</param>
    /// <param name="ChangedFiles">The consumer-relative files changed, or that a dry run would change.</param>
    public sealed record Result(
        int RetaggedCount,
        int PopulatedCount,
        int ModuleMarkedCount,
        int LegacyPrefixCount,
        int AmbiguousCount,
        IReadOnlyList<string> AmbiguousItems,
        IReadOnlyList<string> ChangedFiles)
    {
        /// <summary>Gets the total number of mark edits the scan made or would make.</summary>
        public int TotalChanges => RetaggedCount + PopulatedCount + ModuleMarkedCount + LegacyPrefixCount;
    }

    /// <summary>One base type a declaration names: its simple name and its type argument simple names.</summary>
    /// <param name="SimpleName">The base name without qualification or type arguments.</param>
    /// <param name="TypeArguments">The type argument simple names in written order.</param>
    private sealed record BaseInfo(string SimpleName, IReadOnlyList<string> TypeArguments);

    /// <summary>One handler index entry: a message name, the use case it serves, and where it stands.</summary>
    /// <param name="Message">The message type simple name the handler handles.</param>
    /// <param name="UseCaseId">The bare <c>use-case/...</c> identifier the handler mark names.</param>
    /// <param name="ModuleKey">The module folder key of the handler file, or empty outside a module folder.</param>
    /// <param name="Namespace">The namespace the handler declares in.</param>
    private sealed record HandlerInfo(string Message, string UseCaseId, string ModuleKey, string Namespace);

    /// <summary>One parsed type declaration with the facts the retagging reads from it.</summary>
    /// <param name="Declaration">The type declaration syntax.</param>
    /// <param name="Name">The type simple name.</param>
    /// <param name="Namespace">The namespace the type declares in, or empty.</param>
    /// <param name="ModuleKey">The module folder key of its file, or empty.</param>
    /// <param name="Bases">The base types it names.</param>
    /// <param name="Marks">The <c>implements</c> marks it carries, in source order.</param>
    /// <param name="IsTopLevel">Whether the type is nested inside no other type.</param>
    private sealed record DeclInfo(
        TypeDeclarationSyntax Declaration,
        string Name,
        string Namespace,
        string ModuleKey,
        IReadOnlyList<BaseInfo> Bases,
        IReadOnlyList<Mark> Marks,
        bool IsTopLevel);

    /// <summary>One parsed consumer file: its text, its declarations, and its pending edits.</summary>
    /// <param name="Path">The absolute file path.</param>
    /// <param name="RelativePath">The consumer-relative path with forward slashes.</param>
    /// <param name="Text">The file text as read, without any byte-order mark.</param>
    /// <param name="HasBom">Whether the file begins with a UTF-8 byte-order mark.</param>
    /// <param name="Newline">The line ending the file uses: CRLF when it holds one, LF otherwise.</param>
    /// <param name="AttributeStyle">Whether the file already writes marks as attributes.</param>
    /// <param name="Decls">The type declarations the file holds.</param>
    /// <param name="Edits">The pending text edits, in discovery order.</param>
    private sealed record ParsedFile(
        string Path,
        string RelativePath,
        string Text,
        bool HasBom,
        string Newline,
        bool AttributeStyle,
        IReadOnlyList<DeclInfo> Decls,
        List<TextEdit> Edits);

    /// <summary>One surgical text edit: replace a span with new text, or insert at a span of length zero.</summary>
    /// <param name="Start">The offset where the span starts.</param>
    /// <param name="Length">The span length replaced; zero for an insertion.</param>
    /// <param name="Replacement">The replacement text.</param>
    private sealed record TextEdit(int Start, int Length, string Replacement);

    /// <summary>Reads the record identifier line of a record file.</summary>
    private static readonly Regex RecordIdLine = new(
        @"^\s*id:\s*[""']?([^\s""'#]+)[""']?\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    /// <summary>Scans one consumer for pending mark retagging and, when <paramref name="write" /> is true, applies it.</summary>
    /// <param name="config">The consumer configuration holding the roots and the declared mark style.</param>
    /// <param name="write">True to write changed files; false for a dry run that only reports.</param>
    /// <returns>The retagging outcome: per-kind counts, the ambiguous items, and the changed files.</returns>
    /// <exception cref="IOException">A changed file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write a changed file.</exception>
    public static Result Run(ConsumerConfig config, bool write)
    {
        var codeRoots = new List<string>();

        foreach (var root in config.ModulesRoots
            .Concat(config.WebApiRoots)
            .Concat(config.WorkerRoots)
            .Concat([config.KernelRoot, config.PlatformRoot]))
        {
            if (root.Length > 0 && Directory.Exists(root) && !codeRoots.Contains(root, StringComparer.Ordinal))
            {
                codeRoots.Add(root);
            }
        }

        if (codeRoots.Count == 0)
        {
            codeRoots.Add(config.Root);
        }

        var recordRoots = config.RecordRoots.Count > 0
            ? config.RecordRoots
            : [Path.Combine(config.Root, ConsumerRoot.FolderName)];

        return RunCore(config.Root, recordRoots, codeRoots, write, config.Marks);
    }

    /// <summary>Scans the consumer at one root for pending mark retagging and, when <paramref name="write" /> is true, applies it.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="write">True to write changed files; false for a dry run that only reports.</param>
    /// <returns>The retagging outcome: per-kind counts, the ambiguous items, and the changed files.</returns>
    /// <exception cref="IOException">A changed file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write a changed file.</exception>
    public static Result Run(string root, bool write) =>
        RunCore(
            root,
            [Path.Combine(root, ConsumerRoot.FolderName)],
            [root],
            write,
            MarkStyle.Xml);

    /// <summary>Scans every consumer C# file under the code roots and retags its marks.</summary>
    /// <param name="root">The consumer repository root, for relative report paths.</param>
    /// <param name="recordRoots">The folders holding record files, for the record identifier index.</param>
    /// <param name="codeRoots">The folders holding consumer C# files.</param>
    /// <param name="write">True to write changed files; false for a dry run that only reports.</param>
    /// <param name="styleHint">The declared mark style, used where a file shows none.</param>
    /// <returns>The retagging outcome.</returns>
    /// <exception cref="IOException">A changed file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write a changed file.</exception>
    private static Result RunCore(
        string root, IReadOnlyList<string> recordRoots, IReadOnlyList<string> codeRoots, bool write, MarkStyle styleHint)
    {
        var recordIds = RecordIdsOf(recordRoots);
        var moduleIds = recordIds
            .Where(id => id.StartsWith("module/", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        var files = new List<ParsedFile>();

        foreach (var file in CodeFilesOf(codeRoots))
        {
            var parsed = ParseFile(root, file, styleHint);

            if (parsed is not null)
            {
                files.Add(parsed);
            }
        }

        var handlers = HandlerIndexOf(files);
        var retagged = 0;
        var populated = 0;
        var moduleMarked = 0;
        var legacyFixed = 0;
        var ambiguous = new List<string>();
        var changedFiles = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            foreach (var decl in file.Decls)
            {
                var outcome = ProcessDeclaration(
                    file, decl, handlers, recordIds, moduleIds, out var markAmbiguous);
                retagged += outcome.Retagged;
                legacyFixed += outcome.LegacyFixed;
                populated += outcome.Populated;
                moduleMarked += outcome.ModuleMarked;

                if (markAmbiguous is not null)
                {
                    ambiguous.Add(markAmbiguous);
                }
            }

            if (file.Edits.Count > 0)
            {
                changedFiles.Add(file.RelativePath);
            }
        }

        if (write)
        {
            foreach (var file in files)
            {
                WriteFile(file);
            }
        }

        return new Result(
            retagged,
            populated,
            moduleMarked,
            legacyFixed,
            ambiguous.Count,
            ambiguous,
            [.. changedFiles]);
    }

    /// <summary>The per-declaration outcome of one retagging pass over a type.</summary>
    /// <param name="Retagged">The bare marks rewritten to carry their facet.</param>
    /// <param name="LegacyFixed">The legacy prefixes rewritten.</param>
    /// <param name="Populated">The missing mark inserted, 1 when inserted.</param>
    /// <param name="ModuleMarked">The module mark inserted, 1 when inserted.</param>
    private sealed record DeclOutcome(int Retagged, int LegacyFixed, int Populated, int ModuleMarked);

    /// <summary>Retags the marks of one declaration and populates its mark when it carries none.</summary>
    /// <param name="file">The parsed file holding the declaration.</param>
    /// <param name="decl">The declaration facts.</param>
    /// <param name="handlers">The handler index by message simple name.</param>
    /// <param name="recordIds">Every record identifier the consumer records.</param>
    /// <param name="moduleIds">Every <c>module/...</c> record identifier.</param>
    /// <param name="ambiguous">The report line when the declaration was left ambiguous, else null.</param>
    /// <returns>The counts this declaration contributed.</returns>
    private static DeclOutcome ProcessDeclaration(
        ParsedFile file,
        DeclInfo decl,
        IReadOnlyDictionary<string, IReadOnlyList<HandlerInfo>> handlers,
        HashSet<string> recordIds,
        HashSet<string> moduleIds,
        out string? ambiguous)
    {
        ambiguous = null;
        var retagged = 0;
        var legacyFixed = 0;

        foreach (var mark in decl.Marks)
        {
            if (mark.Verb != MarkVerb.Implements || mark.RawId.Length == 0 || mark.HasMalformedFacet)
            {
                continue;
            }

            var baseId = mark.RecordId;
            var legacy = LegacyBaseOf(baseId, recordIds);
            var facet = mark.Facet;

            if (facet is null && !mark.HasMalformedFacet)
            {
                facet = FacetForRetag(file, decl, legacy);
            }

            var rewritten = facet is null ? legacy : legacy + "#" + facet;

            if (string.Equals(rewritten, mark.RawId, StringComparison.Ordinal))
            {
                continue;
            }

            file.Edits.Add(new TextEdit(mark.Span.Start, mark.Span.Length, rewritten));

            if (!string.Equals(legacy, baseId, StringComparison.Ordinal))
            {
                legacyFixed++;
            }

            if (facet is not null && mark.Facet is null)
            {
                retagged++;
            }
        }

        var populated = 0;
        var moduleMarked = 0;

        if (decl.Marks.Count == 0)
        {
            (populated, moduleMarked, ambiguous) = PopulateMark(file, decl, handlers, moduleIds);
        }

        return new DeclOutcome(retagged, legacyFixed, populated, moduleMarked);
    }

    /// <summary>Inserts the missing mark of one unmarked definition, validator, or module entry type.</summary>
    /// <param name="file">The parsed file holding the declaration.</param>
    /// <param name="decl">The declaration facts.</param>
    /// <param name="handlers">The handler index by message simple name.</param>
    /// <param name="moduleIds">Every <c>module/...</c> record identifier.</param>
    /// <returns>The populated and module-marked flags, and the ambiguous report line when left untouched.</returns>
    private static (int Populated, int ModuleMarked, string? Ambiguous) PopulateMark(
        ParsedFile file,
        DeclInfo decl,
        IReadOnlyDictionary<string, IReadOnlyList<HandlerInfo>> handlers,
        HashSet<string> moduleIds)
    {
        var segments = SegmentsOf(file.RelativePath);

        if (IsModuleEntry(file, decl))
        {
            var moduleId = ResolveModuleId(file, decl, moduleIds);

            if (moduleId is null)
            {
                return (0, 0, $"{file.RelativePath}: {decl.Name} awaits a module mark; no module record matched it.");
            }

            InsertMark(file, decl, moduleId);
            return (0, 1, null);
        }

        if (!FacetFromBases(decl, out var facet, out var message) || facet is null)
        {
            return (0, 0, null);
        }

        if (facet == "validation" && segments.Any(segment => SegmentIs(segment, "Ports")))
        {
            return (0, 0, null);
        }

        if (message is null)
        {
            return (0, 0, $"{file.RelativePath}: {decl.Name} awaits a #{facet} mark; its message type is unreadable.");
        }

        var useCaseId = ResolveUseCase(message, decl, handlers);

        if (useCaseId is null)
        {
            return (0, 0, $"{file.RelativePath}: {decl.Name} awaits a #{facet} mark for '{message}'; no unambiguous handler names its use case.");
        }

        InsertMark(file, decl, useCaseId + "#" + facet);
        return (1, 0, null);
    }

    /// <summary>Whether the declaration is a top-level <c>IModule</c> entry type outside hosts and the platform.</summary>
    /// <param name="file">The parsed file holding the declaration.</param>
    /// <param name="decl">The declaration facts.</param>
    /// <returns>True when the declaration is a module entry type the retagging may mark.</returns>
    private static bool IsModuleEntry(ParsedFile file, DeclInfo decl)
    {
        if (!decl.IsTopLevel
            || decl.Declaration is not ClassDeclarationSyntax
            || decl.Bases.All(baseInfo => baseInfo.SimpleName != "IModule"))
        {
            return false;
        }

        return SegmentsOf(file.RelativePath).All(segment =>
            !SegmentIs(segment, "Hosts") && !SegmentIs(segment, "Platform")
            && !segment.EndsWith(".Hosts", StringComparison.OrdinalIgnoreCase)
            && !segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Resolves the use case a message belongs to, preferring a handler in the same module.</summary>
    /// <param name="message">The message type simple name.</param>
    /// <param name="decl">The definition declaration awaiting its mark.</param>
    /// <param name="handlers">The handler index by message simple name.</param>
    /// <returns>The bare use case identifier, or null when no handler resolves it unambiguously.</returns>
    private static string? ResolveUseCase(
        string message, DeclInfo decl, IReadOnlyDictionary<string, IReadOnlyList<HandlerInfo>> handlers)
    {
        if (!handlers.TryGetValue(message, out var candidates) || candidates.Count == 0)
        {
            return null;
        }

        var distinct = candidates.Select(candidate => candidate.UseCaseId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (distinct.Count == 1)
        {
            return distinct[0];
        }

        if (decl.ModuleKey.Length > 0)
        {
            var sameModule = candidates
                .Where(candidate => string.Equals(candidate.ModuleKey, decl.ModuleKey, StringComparison.Ordinal))
                .Select(candidate => candidate.UseCaseId)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (sameModule.Count == 1)
            {
                return sameModule[0];
            }
        }

        var best = -1;

        foreach (var candidate in candidates)
        {
            best = Math.Max(best, CommonPrefixLength(candidate.Namespace, decl.Namespace));
        }

        if (best < 0)
        {
            return null;
        }

        var closest = candidates
            .Where(candidate => CommonPrefixLength(candidate.Namespace, decl.Namespace) == best)
            .Select(candidate => candidate.UseCaseId)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return closest.Count == 1 ? closest[0] : null;
    }

    /// <summary>Counts the leading dotted segments two namespaces share.</summary>
    /// <param name="left">The first namespace.</param>
    /// <param name="right">The second namespace.</param>
    /// <returns>The shared leading segment count.</returns>
    private static int CommonPrefixLength(string left, string right)
    {
        var leftParts = left.Split('.');
        var rightParts = right.Split('.');
        var count = 0;

        while (count < leftParts.Length && count < rightParts.Length
            && string.Equals(leftParts[count], rightParts[count], StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>Resolves the module record identifier for one module entry type.</summary>
    /// <param name="file">The parsed file holding the entry type.</param>
    /// <param name="decl">The declaration facts.</param>
    /// <param name="moduleIds">Every <c>module/...</c> record identifier.</param>
    /// <returns>The module identifier, or null when several module records match none of its names.</returns>
    private static string? ResolveModuleId(ParsedFile file, DeclInfo decl, HashSet<string> moduleIds)
    {
        var candidates = new List<string>();

        var segments = SegmentsOf(file.RelativePath);

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (SegmentIs(segments[index], "Modules"))
            {
                AddCandidate(candidates, TailOf(segments[index + 1]));
                break;
            }
        }

        if (decl.Namespace.Length > 0)
        {
            var parts = decl.Namespace.Split('.');
            AddCandidate(candidates, TailOf(parts[parts.Length - 1]));
            AddCandidate(candidates, TailOf(parts[0]));
        }

        var typeName = decl.Name;

        if (typeName.EndsWith("Module", StringComparison.Ordinal) && typeName.Length > "Module".Length)
        {
            AddCandidate(candidates, typeName[..^"Module".Length]);
        }

        foreach (var candidate in candidates)
        {
            var id = "module/" + candidate;

            if (moduleIds.Contains(id))
            {
                return id;
            }
        }

        if (moduleIds.Count == 1)
        {
            foreach (var id in moduleIds)
            {
                return id;
            }
        }

        return moduleIds.Count == 0 && candidates.Count > 0 ? "module/" + candidates[0] : null;
    }

    /// <summary>Adds one kebab-form candidate name, ignoring empty and repeated values.</summary>
    /// <param name="candidates">The candidate list being built.</param>
    /// <param name="name">The candidate name as written.</param>
    private static void AddCandidate(List<string> candidates, string name)
    {
        var kebab = Naming.Kebab(name);

        if (kebab.Length > 0 && !candidates.Contains(kebab, StringComparer.Ordinal))
        {
            candidates.Add(kebab);
        }
    }

    /// <summary>The tail of a dotted folder or namespace segment: the part after its last dot.</summary>
    /// <param name="segment">The segment as written.</param>
    /// <returns>The part after the last dot, or the segment itself.</returns>
    private static string TailOf(string segment)
    {
        var dot = segment.LastIndexOf('.');
        return dot >= 0 ? segment[(dot + 1)..] : segment;
    }

    /// <summary>The facet a bare mark on this declaration must carry, or null when it stays bare.</summary>
    /// <param name="file">The parsed file holding the declaration.</param>
    /// <param name="decl">The declaration facts.</param>
    /// <param name="baseId">The mark identifier with any legacy prefix already rewritten.</param>
    /// <returns>The facet without its number sign, or null.</returns>
    private static string? FacetForRetag(ParsedFile file, DeclInfo decl, string baseId)
    {
        if (decl.Bases.Any(b => b.SimpleName is "ICommandHandler" or "IQueryHandler" or "IEventHandler" or "IEndpoint"))
        {
            return null;
        }

        var segments = SegmentsOf(file.RelativePath);

        if (FacetFromBases(decl, out var facet, out _) && facet is not null)
        {
            if (facet == "validation" && segments.Any(segment => SegmentIs(segment, "Ports")))
            {
                return null;
            }

            return baseId.StartsWith("use-case/", StringComparison.Ordinal) ? facet : null;
        }

        if (decl.Name.EndsWith("ProcessState", StringComparison.Ordinal)
            && segments.Any(segment => SegmentIs(segment, "Processes"))
            && baseId.StartsWith("process/", StringComparison.Ordinal))
        {
            return "state";
        }

        if (decl.Name.EndsWith("Selection", StringComparison.Ordinal)
            && segments.Any(segment => SegmentIs(segment, "Jobs"))
            && baseId.StartsWith("job/", StringComparison.Ordinal))
        {
            return "selection";
        }

        if (decl.Name.EndsWith("Schedule", StringComparison.Ordinal)
            && segments.Any(segment => SegmentIs(segment, "Jobs"))
            && baseId.StartsWith("job/", StringComparison.Ordinal))
        {
            return "schedule";
        }

        if (baseId.StartsWith("aggregate/", StringComparison.Ordinal))
        {
            if (decl.Name.EndsWith("Repository", StringComparison.Ordinal)
                || segments.Any(segment => SegmentIs(segment, "Repositories")))
            {
                return "repository";
            }

            if (segments.Any(segment => SegmentIs(segment, "Identifiers"))
                || (decl.Declaration is RecordDeclarationSyntax rec
                    && rec.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword)
                    && decl.Name.EndsWith("Id", StringComparison.Ordinal)))
            {
                return "identifier";
            }

            if (segments.Any(segment => SegmentIs(segment, "States"))
                || decl.Name.EndsWith("State", StringComparison.Ordinal))
            {
                return "state";
            }

            if (segments.Any(segment => SegmentIs(segment, "Entities")))
            {
                return "entity";
            }

            if (segments.Any(segment => SegmentIs(segment, "Values")))
            {
                return "value";
            }

            if (segments.Any(segment => SegmentIs(segment, "Persistence"))
                && !segments.Any(segment => SegmentIs(segment, "ReadModels") || SegmentIs(segment, "ReadModelMappings")
                    || SegmentIs(segment, "Platform") || segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)
                    || SegmentIs(segment, "Hosts")))
            {
                return "persistence";
            }

            return null;
        }

        if (baseId.StartsWith("read-model/", StringComparison.Ordinal))
        {
            if (decl.Name.EndsWith("Projection", StringComparison.Ordinal))
            {
                return "projection";
            }

            if (decl.Name.EndsWith("Reader", StringComparison.Ordinal))
            {
                return "reader";
            }

            if (decl.Name.EndsWith("Key", StringComparison.Ordinal))
            {
                return "key";
            }

            if (decl.Name.EndsWith("Configuration", StringComparison.Ordinal)
                || decl.Bases.Any(b => b.SimpleName == "IEntityTypeConfiguration"))
            {
                return "persistence";
            }

            return null;
        }

        if (baseId.StartsWith("external-system/", StringComparison.Ordinal)
            && segments.Any(segment => SegmentIs(segment, "Ports"))
            && decl.Declaration is not InterfaceDeclarationSyntax)
        {
            if (decl.Name.EndsWith("Options", StringComparison.Ordinal))
            {
                return "options";
            }

            if (decl.Name.EndsWith("Exception", StringComparison.Ordinal))
            {
                return "exception";
            }

            return "model";
        }

        if ((baseId.StartsWith("rule-table/", StringComparison.Ordinal)
                || baseId.StartsWith("rulebook/", StringComparison.Ordinal))
            && decl.Name.EndsWith("TableRow", StringComparison.Ordinal))
        {
            return "row";
        }

        if (!baseId.StartsWith("use-case/", StringComparison.Ordinal))
        {
            return null;
        }

        if (decl.Name.EndsWith("Validator", StringComparison.Ordinal)
            && !segments.Any(segment => SegmentIs(segment, "Ports")))
        {
            return "validation";
        }

        if (segments.Any(segment => SegmentIs(segment, "Inputs")))
        {
            return "inputs";
        }

        if (segments.Any(segment => SegmentIs(segment, "Outputs")))
        {
            return "outputs";
        }

        if (decl.Name.EndsWith("Parser", StringComparison.Ordinal)
            && !segments.Any(segment => SegmentIs(segment, "Domain")))
        {
            return "parser";
        }

        if ((decl.Name.EndsWith("Mappings", StringComparison.Ordinal)
                || decl.Name.EndsWith("Mapper", StringComparison.Ordinal))
            && !segments.Any(segment => SegmentIs(segment, "Domain")))
        {
            return "mappings";
        }

        if (segments.Any(segment => SegmentIs(segment, "Requests")))
        {
            return "request";
        }

        if (segments.Any(segment => SegmentIs(segment, "Responses")))
        {
            return "response";
        }

        return null;
    }

    /// <summary>The facet a declaration's base interfaces state, with the message type they name.</summary>
    /// <param name="decl">The declaration facts.</param>
    /// <param name="facet">The facet without its number sign, or null when no base states one.</param>
    /// <param name="message">The message type simple name the facet base names, or null.</param>
    /// <returns>True when a base interface states a facet.</returns>
    private static bool FacetFromBases(DeclInfo decl, out string? facet, out string? message)
    {
        facet = null;
        message = null;

        foreach (var baseInfo in decl.Bases)
        {
            switch (baseInfo.SimpleName)
            {
                case "IAuthorizationDefinition":
                    facet = "authorization";
                    break;
                case "IMessageDefinition":

                    // A message definition states its concern in its second type argument.
                    if (baseInfo.TypeArguments.Count >= 2
                        && baseInfo.TypeArguments[1] is "RequiredAuthorization" or "RequiredSelf")
                    {
                        facet = "authorization";
                    }

                    break;
                case "IAuditDefinition":
                case "IAuditTargetDefinition":
                    facet = "audit";
                    break;
                case "ITenancyDefinition":
                    facet = "tenancy";
                    break;
                case "IIdempotencyDefinition":
                    facet = "idempotency";
                    break;
                case "IHoldDefinition":
                    facet = "hold";
                    break;
                case "IValidator":
                case "IMessageValidator":
                case "ICommandValidator":
                case "IQueryValidator":
                    facet = "validation";
                    break;
                default:
                    continue;
            }

            if (facet is not null)
            {
                message = baseInfo.TypeArguments.Count > 0 && baseInfo.TypeArguments[0].Length > 0
                    ? baseInfo.TypeArguments[0]
                    : null;
                return true;
            }
        }

        return false;
    }

    /// <summary>Rewrites a legacy mark prefix to its carried form when the rewrite is warranted.</summary>
    /// <param name="baseId">The bare mark identifier.</param>
    /// <param name="recordIds">Every record identifier the consumer records.</param>
    /// <returns>The identifier with its prefix rewritten, or the input unchanged.</returns>
    private static string LegacyBaseOf(string baseId, HashSet<string> recordIds)
    {
        if (baseId.StartsWith("event/", StringComparison.Ordinal))
        {
            var rest = baseId["event/".Length..];
            var candidate = "domain-event/" + rest;

            return recordIds.Contains(candidate) || recordIds.Count == 0 || rest.Contains('.', StringComparison.Ordinal)
                ? candidate
                : baseId;
        }

        if (baseId.StartsWith("refusal/", StringComparison.Ordinal))
        {
            var rest = baseId["refusal/".Length..];
            var candidate = "rule/" + rest;

            return recordIds.Contains(candidate) || recordIds.Count == 0 ? candidate : baseId;
        }

        return baseId;
    }

    /// <summary>Builds the handler index: message simple name to the handlers that serve it.</summary>
    /// <param name="files">The parsed consumer files.</param>
    /// <returns>The index, keyed by message simple name.</returns>
    private static Dictionary<string, IReadOnlyList<HandlerInfo>> HandlerIndexOf(IReadOnlyList<ParsedFile> files)
    {
        var index = new Dictionary<string, List<HandlerInfo>>(StringComparer.Ordinal);

        foreach (var file in files)
        {
            foreach (var decl in file.Decls)
            {
                foreach (var baseInfo in decl.Bases)
                {
                    if (baseInfo.SimpleName is not ("ICommandHandler" or "IQueryHandler")
                        || baseInfo.TypeArguments.Count == 0)
                    {
                        continue;
                    }

                    var message = baseInfo.TypeArguments[0];

                    foreach (var mark in decl.Marks)
                    {
                        if (mark.Verb != MarkVerb.Implements
                            || !mark.RecordId.StartsWith("use-case/", StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (!index.TryGetValue(message, out var entries))
                        {
                            entries = [];
                            index[message] = entries;
                        }

                        entries.Add(new HandlerInfo(message, mark.RecordId, decl.ModuleKey, decl.Namespace));
                    }
                }
            }
        }

        return index.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<HandlerInfo>)pair.Value,
            StringComparer.Ordinal);
    }

    /// <summary>Inserts one mark line for a declaration, matching the file's mark style and line endings.</summary>
    /// <param name="file">The parsed file holding the declaration.</param>
    /// <param name="decl">The declaration facts.</param>
    /// <param name="markText">The full mark identifier, facet included.</param>
    private static void InsertMark(ParsedFile file, DeclInfo decl, string markText)
    {
        var declaration = decl.Declaration;
        var text = file.Text;

        if (!file.AttributeStyle)
        {
            var triviaStart = declaration.FullSpan.Start;
            var triviaEnd = declaration.Span.Start;
            var summaryAt = triviaEnd > triviaStart
                ? text.LastIndexOf(
                    "</summary>",
                    triviaEnd - 1,
                    triviaEnd - triviaStart,
                    StringComparison.Ordinal)
                : -1;

            if (summaryAt >= triviaStart)
            {
                var insertAt = summaryAt + "</summary>".Length;
                var indent = LeadingWhitespaceOfLine(text, summaryAt);
                file.Edits.Add(new TextEdit(
                    insertAt, 0, file.Newline + indent + "/// <implements>" + markText + "</implements>"));
                return;
            }
        }

        var effectiveStart = declaration.AttributeLists.Count > 0
            ? declaration.AttributeLists[0].Span.Start
            : declaration.Span.Start;
        var lineStart = LineStartOf(text, effectiveStart);
        var lineIndent = LeadingWhitespaceOfLine(text, effectiveStart);
        var line = file.AttributeStyle
            ? lineIndent + "[Implements(\"" + markText + "\")]"
            : lineIndent + "/// <implements>" + markText + "</implements>";
        file.Edits.Add(new TextEdit(lineStart, 0, line + file.Newline));
    }

    /// <summary>Parses one consumer C# file into its declarations and marks, or null when unreadable.</summary>
    /// <param name="root">The consumer repository root.</param>
    /// <param name="path">The absolute file path.</param>
    /// <param name="styleHint">The declared mark style, used where the file shows none.</param>
    /// <returns>The parsed file, or null when the file cannot be read.</returns>
    private static ParsedFile? ParseFile(string root, string path, MarkStyle styleHint)
    {
        string text;

        try
        {
            text = SourceTree.Read(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var hasBom = false;

        try
        {
            var bytes = File.ReadAllBytes(path);
            hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var relative = PathText.Relative(root, path);
        var moduleKey = ModuleKeyOf(relative);
        var tree = CSharpSyntaxTree.ParseText(
            text,
            new CSharpParseOptions(LanguageVersion.Preview, Microsoft.CodeAnalysis.DocumentationMode.Parse),
            path);
        var compilation = tree.GetCompilationUnitRoot();
        var decls = new List<DeclInfo>();

        foreach (var declared in compilation.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (HasGeneratedCodeAttribute(declared))
            {
                continue;
            }

            var marks = MarkReader.Read(declared)
                .Where(mark => mark.Verb == MarkVerb.Implements)
                .ToList();
            decls.Add(new DeclInfo(
                declared,
                declared.Identifier.ValueText,
                NamespaceOf(declared),
                moduleKey,
                BasesOf(declared),
                marks,
                declared.Parent is not TypeDeclarationSyntax));
        }

        var attributeStyle = styleHint == MarkStyle.Attribute
            || decls.Any(decl => decl.Marks.Any(mark => mark.Style == MarkStyle.Attribute));

        return new ParsedFile(
            path,
            relative,
            text,
            hasBom,
            text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n",
            attributeStyle,
            decls,
            []);
    }

    /// <summary>Whether a declaration carries a generated-code attribute and so stands outside the retagging.</summary>
    /// <param name="declared">The type declaration.</param>
    /// <returns>True when a <c>GeneratedCode</c> attribute marks the declaration.</returns>
    private static bool HasGeneratedCodeAttribute(TypeDeclarationSyntax declared) =>
        declared.AttributeLists
            .SelectMany(list => list.Attributes)
            .Any(attribute => SimpleNameOf(attribute.Name) == "GeneratedCode");

    /// <summary>Applies a file's pending edits back to front, so earlier offsets stay valid.</summary>
    /// <param name="file">The parsed file with its edits.</param>
    /// <exception cref="IOException">The file fails to write due to an I/O error.</exception>
    /// <exception cref="UnauthorizedAccessException">The process lacks permission to write the file.</exception>
    private static void WriteFile(ParsedFile file)
    {
        if (file.Edits.Count == 0)
        {
            return;
        }

        var text = file.Text;

        foreach (var edit in file.Edits.OrderByDescending(item => item.Start))
        {
            text = text[..edit.Start] + edit.Replacement + text[(edit.Start + edit.Length)..];
        }

        if (!string.Equals(text, file.Text, StringComparison.Ordinal))
        {
            File.WriteAllText(
                file.Path,
                text,
                file.HasBom ? new UTF8Encoding(encoderShouldEmitUTF8Identifier: true) : new UTF8Encoding(false));
        }
    }

    /// <summary>Every consumer C# file under the code roots, in path order, without generated or migration files.</summary>
    /// <param name="codeRoots">The folders holding consumer C# files.</param>
    /// <returns>The absolute C# file paths in ordinal order, without duplicates.</returns>
    private static List<string> CodeFilesOf(IReadOnlyList<string> codeRoots)
    {
        var files = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var codeRoot in codeRoots)
        {
            foreach (var file in SourceTree.Files(codeRoot, ".cs"))
            {
                if (!IsSkippedFile(file))
                {
                    files.Add(file);
                }
            }
        }

        return [.. files];
    }

    /// <summary>Whether a file is generated output or a migration the retagging never touches.</summary>
    /// <param name="file">The absolute file path.</param>
    /// <returns>True for generated files and files under a <c>Migrations</c> folder.</returns>
    private static bool IsSkippedFile(string file)
    {
        var name = Path.GetFileName(file);

        if (name.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var folder = Path.GetDirectoryName(file);

        while (folder is not null)
        {
            if (string.Equals(Path.GetFileName(folder), "Migrations", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return false;
    }

    /// <summary>Every record identifier the consumer records under its record roots.</summary>
    /// <param name="recordRoots">The folders holding record files.</param>
    /// <returns>The record identifiers as written.</returns>
    private static HashSet<string> RecordIdsOf(IReadOnlyList<string> recordRoots)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);

        foreach (var recordRoot in recordRoots)
        {
            foreach (var file in SourceTree.Files(recordRoot, RecordFiles.Extension))
            {
                string text;

                try
                {
                    text = SourceTree.Read(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (Match match in RecordIdLine.Matches(text))
                {
                    ids.Add(match.Groups[1].Value);
                }
            }
        }

        return ids;
    }

    /// <summary>The module folder key of a relative path: the folder after the modules folder, or empty.</summary>
    /// <param name="relativePath">The consumer-relative path with forward slashes.</param>
    /// <returns>The module folder name as written, or empty outside a modules folder.</returns>
    private static string ModuleKeyOf(string relativePath)
    {
        var segments = SegmentsOf(relativePath);

        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (SegmentIs(segments[index], "Modules"))
            {
                return segments[index + 1];
            }
        }

        return "";
    }

    /// <summary>The path segments of a forward-slash relative path.</summary>
    /// <param name="relativePath">The consumer-relative path.</param>
    /// <returns>The segments in order.</returns>
    private static string[] SegmentsOf(string relativePath) =>
        relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Whether one path segment names a folder, without regard to case.</summary>
    /// <param name="segment">The segment as written.</param>
    /// <param name="name">The folder name to match.</param>
    /// <returns>True when the segment matches.</returns>
    private static bool SegmentIs(string segment, string name) =>
        string.Equals(segment, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>The namespace a declaration stands in, or empty in the global namespace.</summary>
    /// <param name="declared">The type declaration.</param>
    /// <returns>The dotted namespace name.</returns>
    private static string NamespaceOf(TypeDeclarationSyntax declared)
    {
        for (var node = declared.Parent; node is not null; node = node.Parent)
        {
            if (node is BaseNamespaceDeclarationSyntax space)
            {
                return space.Name.ToString();
            }
        }

        return "";
    }

    /// <summary>The base types a declaration names, with their type argument simple names.</summary>
    /// <param name="declared">The type declaration.</param>
    /// <returns>The base types in written order.</returns>
    private static List<BaseInfo> BasesOf(TypeDeclarationSyntax declared)
    {
        if (declared.BaseList is null)
        {
            return [];
        }

        var bases = new List<BaseInfo>();

        foreach (var baseType in declared.BaseList.Types)
        {
            var arguments = baseType.Type is GenericNameSyntax generic
                ? generic.TypeArgumentList.Arguments.Select(SimpleNameOf).ToList()
                : [];
            bases.Add(new BaseInfo(SimpleNameOf(baseType.Type), arguments));
        }

        return bases;
    }

    /// <summary>The simple name of a type syntax: unqualified, without type arguments or nullability.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic.Identifier.ValueText,
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleNameOf(alias.Name),
        NullableTypeSyntax nullable => SimpleNameOf(nullable.ElementType),
        _ => type.ToString(),
    };

    /// <summary>The simple name of an attribute name syntax.</summary>
    /// <param name="name">The attribute name syntax.</param>
    /// <returns>The simple name.</returns>
    private static string SimpleNameOf(NameSyntax name) => name switch
    {
        IdentifierNameSyntax plain => plain.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleNameOf(alias.Name),
        _ => name.ToString(),
    };

    /// <summary>The offset where the line holding a position begins.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="position">The offset inside the line.</param>
    /// <returns>The line start offset.</returns>
    private static int LineStartOf(string text, int position)
    {
        var at = text.LastIndexOf('\n', Math.Max(0, position - 1));
        return at + 1;
    }

    /// <summary>The leading whitespace of the line holding a position.</summary>
    /// <param name="text">The file text.</param>
    /// <param name="position">The offset inside the line.</param>
    /// <returns>The spaces and tabs before the line content.</returns>
    private static string LeadingWhitespaceOfLine(string text, int position)
    {
        var start = LineStartOf(text, position);
        var end = start;

        while (end < text.Length && (text[end] == ' ' || text[end] == '\t'))
        {
            end++;
        }

        return text[start..end];
    }
}
