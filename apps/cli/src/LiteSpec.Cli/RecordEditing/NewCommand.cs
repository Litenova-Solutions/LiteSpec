using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.RecordEditing;

/// <summary>
///     The <c>litespec new</c> command: scaffolds one record file from the
///     template for its type, with the identifier filled in and reserved, and
///     one document from the template for a document style. A decision takes
///     the next free number from the one decision sequence. A release record
///     takes a version and is generated from the computed completion snapshot,
///     the git history since the previous tag, and the rollback runbooks.
/// </summary>
/// <follows>litespec/core/model#scaffold-pages-and-reserve-identifiers</follows>
/// <follows>litespec/core/release#record-the-release-artifact</follows>
/// <follows>litespec/core/agent#search-the-provisions-before-recording-a-decision</follows>
static class NewCommand
{
    /// <summary>The command's usage text.</summary>
    public const string Usage = """
        Usage: litespec new <type> <id> [--root <path>] [--help]
               litespec new <document-style> <name> [--root <path>]
               litespec new decision <name> [--root <path>]
               litespec new feature <problem>.<name> [--root <path>]
               litespec new requirement <feature>.<name> [--root <path>]
               litespec new requirement <name> [--root <path>]
               litespec new rule <home>.<name> [--root <path>]
               litespec new setting <module>.<name> [--root <path>]
               litespec new domain-event <aggregate>.<name> [--root <path>]
               litespec new process <module>.<name> [--root <path>]
               litespec new result <use-case-id> <name> --outcome success|refusal [--code <code>] [--root <path>]
               litespec new use-case <id> --kind command|query [--root <path>]
               litespec new scenario <use-case-id> <name> --result <result-id> [--root <path>]
               litespec new entry <page-id> <type> <name> [--root <path>]
               litespec new release-record <version> [--root <path>]

        Creates one record file from the template for its type, with every
        required field already filled. It reserves the identifier before any
        prose exists, so two authors working in parallel never mint the same
        identifier twice. <type> is the record type, such as use-case, reaction,
        or decision. <id> is the home.name part of the identifier, such as
        lending.notify-reader; the full identifier is <type>/<id>. The file is
        written at the home its type owns, under behavior/: a reaction under
        modules/<module>/reactions/, a job under modules/<module>/jobs/,
        a notification under modules/<module>/notifications/,
        a read-model under modules/<module>/read-models/,
        a process under modules/<module>/processes/, a decision under the
        decisions folder. A named record is written in its own folder:
        modules/<module>/reactions/<name>/<name>.yaml. A module file is
        modules/<module>/module.yaml; an aggregate file is
        modules/<module>/aggregates/<aggregates>/aggregate.yaml. A use-case file starts
        under modules/<module>/use-cases/<name>/<name>.yaml; move the folder
        under its aggregate's use-cases/ folder once the use case names one. The
        YAML record holds the full specification, and litespec book renders the
        human views from the records. An explanation file beside a record is an
        optional human note. The title is one Title Case title, written to the
        YAML title and, for an article type, to the explanation H1. For an
        article type (research or decision) the command also writes the
        explanation file beside the record, from the template for its type
        (templates/consumer/<type>.md), with the title filled in and the fixed
        sections of the type. For every other type the command writes the record
        only. The command refuses an identifier a record already carries.

        new feature <problem>.<name> writes a feature file of its own in its problem's features/
        folder: intent/problems/<problem>/features/<name>/<name>.yaml. The identifier carries no problem:
        it is feature/<name>. new requirement <feature>.<name> writes a requirement file of its own in its
        feature's requirements/ folder: intent/problems/<problem>/features/<feature>/requirements/<name>/<name>.yaml. The feature record <feature> must
        exist; the command refuses an unknown feature. new requirement <name> writes a product requirement at
        intent/requirements/<name>/<name>.yaml, which cites the constraint, goal or problem it comes from.
        A new requirement writes no explanation file beside its record.

        new rule writes one folder at the home its identifier names: under its aggregate's
        rules/ folder when the home names an aggregate, under its module's rules/ folder when the
        home names a module, and under behavior/rules/ when it names neither. new setting writes
        behavior/modules/<module>/settings/<name>/. new domain-event writes
        behavior/modules/<module>/aggregates/<aggregates>/domain-events/<name>/ under the aggregate
        its home names. Write the aggregate or module record first so the tool can find its folder.

        new decision writes a decision file with the next free number from the
        one decision sequence across the product and technical decisions.
        <name> is the kebab-case name without the number, such as
        receipt-threshold; the full identifier is decision/<number>-<name>.
        Before it writes, it prints the provisions whose statement matches
        the name's words, so a choice the standard already makes is followed
        instead of recorded. The command refuses a name that already carries
        a number.

        new <document-style> writes the .md document from its template: a tutorial
        or how-to under guide/, a command or configuration under tools/, a reference
        under reference/, an index as the README.md of its section folder,
        a glossary under behavior/.
        The title follows <name>. The command refuses a name whose file already exists.

        new result and new scenario append one entry to a use-case file's
        records instead of scaffolding a file. The entry lands in house order,
        successes first, then refusals in precedence order, then scenarios, so a
        new refusal follows the existing refusals and a new scenario lands last;
        the file is written back in canonical form. The entry id is
        result/<use-case>.<name> or scenario/<use-case>.<name> from the use case's
        own name. --code is required for a refusal and carries <module>.<reason>;
        on a success it becomes the first of codes. The command refuses a duplicate
        id and an unknown use case.

        new entry appends one permission entry to its permission file's records
        instead of scaffolding a file. <page-id> is the file's consumer-relative path, because the
        permission file carries no record identifier. The file must be a permission set; the command
        refuses another file. A rule, a setting and a domain event are pages of their own: write them
        with new rule, new setting and new domain-event. A requirement is a page of its own: write it
        with new requirement. The entry id is permission/<name>. The entry lands last with every
        required field filled with its template example value; the file is written back in canonical
        form. The command refuses a duplicate id and an unknown file.

        new release-record <version> writes .litespec/releases/<version>.md from
        templates/consumer/release-record.md, with the identifier release/<version>.
        The source commit is the git HEAD of the consumer; the included flows and
        use cases are the verified records of the computed completion snapshot; the
        Operations section lists the files changed since the previous git tag, the
        migration files among them, and the rollback runbooks. Evidence values the
        release pipeline owns stay marked not recorded for the sign-off to fill.

          --root    The consumer repository to write into. Defaults to the working directory.
          --code    The refusal code, for new result.
          --outcome success or refusal, for new result.
          --result  The scenario's result, for new scenario.
          --help    Print this text and exit.

        Exit codes: 0 written, 1 the release holds no readable template for the type, 2 the identifier is taken, the use case or file is unknown, the type is unknown or does not belong on the file, or an option is invalid.
        """;

    /// <summary>Runs the command and returns its exit code.</summary>
    /// <param name="args">The command arguments after the command name, holding the type and identifier or the append form and its options.</param>
    /// <returns>The process exit code: 0 when the file or entry is written, 1 when no template or repository can be read, and 2 on invalid input or a taken identifier.</returns>
    public static int Run(string[] args)
    {
        var parsed = CliArgs.Parse(args, [], ["--root", "--code", "--outcome", "--result", "--kind"], maxPositionals: 4);

        if (parsed.Help)
        {
            CliHost.Out.WriteLine(Usage);
            return 0;
        }

        if (parsed.Error is not null)
        {
            return CommandFailure.UsageError(parsed.Error, Usage, json: false);
        }

        if (parsed.Positionals is [var first, ..] && first is "result" or "scenario")
        {
            return AppendEntry.Run(parsed);
        }

        if (parsed.Positionals is ["entry", ..])
        {
            return AppendListEntry.Run(parsed);
        }

        if (parsed.Positionals is ["release-record", var releaseVersion])
        {
            return RunReleaseRecord(parsed, releaseVersion);
        }

        if (parsed.Positionals is ["release-record"])
        {
            return CommandFailure.UsageError("New release-record needs a version: use litespec new release-record <version>.", Usage, json: false);
        }

        if (parsed.Positionals is not [var type, var id])
        {
            return CommandFailure.UsageError("New needs a type and an id, or a document style and a name.", Usage, json: false);
        }

        foreach (var option in new[] { "--code", "--outcome", "--result" })
        {
            if (parsed.Value(option) is not null)
            {
                CliHost.Error.WriteLine($"Option {option} applies only to new result and new scenario.");
                return 2;
            }
        }

        if (parsed.Value("--kind") is not null && type != RecordTypes.UseCase)
        {
            CliHost.Error.WriteLine("Option --kind applies only to new use-case.");
            return 2;
        }

        if (parsed.Value("--kind") is { } kind && kind is not ("command" or "query"))
        {
            CliHost.Error.WriteLine($"Option --kind takes command or query, not '{kind}'.");
            return 2;
        }

        if (!RecordTypes.All.Contains(type) && !RecordTypes.PageStyles.Contains(type))
        {
            CliHost.Error.WriteLine($"Unknown type '{type}'.");
            return 2;
        }

        if (RecordPages.DocumentStyles.Contains(type))
        {
            return RunDocument(parsed, type, id);
        }

        if (!RecordPages.PageTypes.Contains(type))
        {
            if (RecordPages.EntryHomes.TryGetValue(type, out var home))
            {
                CliHost.Error.WriteLine($"Type '{type}' lives as an entry in {home}; add the entry there instead of scaffolding a file.");
            }
            else
            {
                CliHost.Error.WriteLine($"Type '{type}' is not scaffolded; copy templates/consumer/{type}.yaml to its home.");
            }

            return 2;
        }

        var isDecision = type == "decision";
        string full;
        string? homeName;
        string name;

        if (!isDecision)
        {
            full = $"{type}/{id}";

            if (!Identifiers.TrySplit(full, out var prefix, out homeName, out name) || prefix != type)
            {
                CliHost.Error.WriteLine($"Identifier '{full}' is not a valid {type} identifier.");
                return 2;
            }

            if (type == "feature" && homeName is null)
            {
                return CommandFailure.UsageError("New feature needs a problem: use litespec new feature <problem>.<name>.", Usage, json: false);
            }

            // A feature lives in its problem's folder, but its identifier carries no home:
            // the problem picks the folder and the identifier is feature/<name>.
            // A requirement names its feature (<feature>.<name>); one with no feature is a product requirement.
            var identifierHome = homeName;

            if (type == "feature")
            {
                if (!Identifiers.ValidName(homeName!, false) || Identifiers.AllDigitsName(homeName!))
                {
                    CliHost.Error.WriteLine($"'{homeName}' is not a valid problem name.");
                    return 2;
                }

                full = $"feature/{name}";
                identifierHome = null;
            }

            if (RecordPages.GrammarError(type, identifierHome, name, full) is { } grammar)
            {
                CliHost.Error.WriteLine(grammar);
                return 2;
            }
        }
        else
        {
            if (HasDecisionNumber(id))
            {
                CliHost.Error.WriteLine("New decision takes a name without a number; the tool allocates the next number.");
                return 2;
            }

            if (!Identifiers.ValidName(id, false) || Identifiers.AllDigitsName(id))
            {
                CliHost.Error.WriteLine($"'{id}' is not a valid decision name: use kebab-case without the number.");
                return 2;
            }

            if (id.Split('-', StringSplitOptions.RemoveEmptyEntries).Length > 5)
            {
                CliHost.Error.WriteLine($"Decision name '{id}' is too long: use at most five words; the number is allocated.");
                return 2;
            }

            full = "";
            homeName = null;
            name = "";
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        IReadOnlyList<Record> records;

        try
        {
            records = RecordReader.Read(config).Records;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or AggregateException)
        {
            CliHost.Error.WriteLine($"Failed to read the consumer repository: {exception.Message}");
            return 1;
        }

        if (isDecision)
        {
            name = $"{NextDecisionNumber(records):D4}-{id}";
            full = $"decision/{name}";
            homeName = null;

            if (RecordPages.GrammarError(type, homeName, name, full) is { } composed)
            {
                CliHost.Error.WriteLine(composed);
                return 2;
            }
        }

        var holder = records.FirstOrDefault(record => record.Id == full);

        if (holder is not null)
        {
            CliHost.Error.WriteLine($"Identifier '{full}' is already taken by {PathText.Relative(config.Root, holder.File)}.");
            return 2;
        }

        // A requirement lives in its feature's folder, so the feature record must exist first.
        var requirementFolder = type == RecordTypes.Requirement && homeName is not null ? RecordPages.FeatureFolder(records, homeName) : null;

        if (type == RecordTypes.Requirement && homeName is not null && requirementFolder is null)
        {
            CliHost.Error.WriteLine($"No feature '{homeName}' holds the requirement; write feature/{homeName} first with litespec new feature <problem>.{homeName}.");
            return 2;
        }

        // A use case is a command or a query, and each kind has its own template.
        var templateFile = type == RecordTypes.UseCase
            ? (parsed.Value("--kind") == "query" ? "use-case-query.yaml" : "use-case-command.yaml")
            : $"{type}.yaml";

        if (ReadTemplate(templateFile) is not { } template)
        {
            return 1;
        }

        if (!RecordFile.TryParse(template, out _, out var tree, out var parseError))
        {
            CliHost.Error.WriteLine($"The LiteSpec release holds no readable templates/consumer/{templateFile}: {parseError}");
            return 1;
        }

        if (RecordFile.NodeOf(tree) is not JsonObject node)
        {
            CliHost.Error.WriteLine($"The LiteSpec release holds no readable templates/consumer/{templateFile}.");
            return 1;
        }

        // One title serves the YAML title and the explanation H1, so the two cannot differ. A decision's
        // title leaves out the number the tool allocates.
        var title = RecordTitle(isDecision ? id : name);

        node["id"] = full;

        if (node.ContainsKey("title"))
        {
            node["title"] = title;
        }

        // A product decision states no kind: only a technical decision under
        // implementation/decisions does, so the template's kind placeholder leaves.
        if (isDecision)
        {
            node.Remove("kind");
        }

        // A use case is a command or a query, and the scaffold carries the chosen kind.
        if (type == RecordTypes.UseCase)
        {
            node["kind"] = parsed.Value("--kind") == "query" ? "query" : "command";
        }

        string? explanation = null;

        // An article type gets the explanation template for its own type, with the title filled in, so the
        // record starts with its fixed sections. Every other record type stands alone in its YAML file.
        if (RecordFile.ArticleTypes.Contains(type))
        {
            if (ReadTemplate($"{type}.md") is not { } explanationTemplate)
            {
                return 1;
            }

            explanation = FillTitle(explanationTemplate, title);
        }

        var scopedFolder = ScopedFolder(config, records, type, homeName);

        if (isDecision)
        {
            PrintMatchingProvisions(id);
        }

        // The record file is created with FileMode.CreateNew, so a parallel run that
        // writes the same target first wins and this run reports the identifier as
        // taken instead of overwriting it. A decision first claims its number with
        // an exclusive claim file, so parallel decision runs take distinct numbers
        // even when their names differ; the claim is released once the files stand.
        string? decisionClaim = null;

        for (var attempt = 1; ; attempt++)
        {
            if (isDecision)
            {
                var number = NextDecisionNumber(records) + attempt - 1;

                while (DecisionNumberTaken(config, number)
                    || !TryClaimDecisionNumber(config, number, out decisionClaim))
                {
                    number++;
                }

                name = $"{number:D4}-{id}";
                full = $"decision/{name}";
                node["id"] = full;
            }

            var filled = RecordScaffold.LineFor(templateFile) + "\n" + RecordFile.Write(node);
            var target = scopedFolder is not null
                ? RecordPages.PlaceIn(scopedFolder, name, RecordFiles.Extension)
                : type == RecordTypes.Requirement && homeName is null
                    ? Path.Combine(RecordPages.DocsRoot(config), "intent", "requirements", name, name + RecordFiles.Extension)
                    : requirementFolder is null
                        ? RecordPages.PagePath(config, type, homeName, name)
                        : RecordPages.PlaceIn(requirementFolder, name, RecordFiles.Extension);
            var explanationTarget = explanation is null ? null : RecordFile.ExplanationPathOf(target);

            if (File.Exists(target) || explanationTarget is not null && File.Exists(explanationTarget))
            {
                ReleaseDecisionClaim(decisionClaim);
                decisionClaim = null;

                if (isDecision && attempt < 100)
                {
                    continue;
                }

                var taken = File.Exists(target) ? target : explanationTarget!;
                CliHost.Error.WriteLine($"'{PathText.Relative(config.Root, taken)}' already exists; pick another name.");
                return 2;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                WriteNewFile(target, filled);
            }
            catch (IOException) when (File.Exists(target))
            {
                ReleaseDecisionClaim(decisionClaim);
                decisionClaim = null;

                if (isDecision && attempt < 100)
                {
                    continue;
                }

                CliHost.Error.WriteLine($"Identifier '{full}' is already taken by '{PathText.Relative(config.Root, target)}'.");
                return 2;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                ReleaseDecisionClaim(decisionClaim);
                CliHost.Error.WriteLine($"Failed to write '{PathText.Relative(config.Root, target)}': {exception.Message}");
                return 1;
            }

            if (explanation is not null)
            {
                try
                {
                    WriteNewFile(explanationTarget!, explanation);
                }
                catch (IOException) when (File.Exists(explanationTarget!))
                {
                    DeleteQuietly(target);
                    ReleaseDecisionClaim(decisionClaim);
                    decisionClaim = null;

                    if (isDecision && attempt < 100)
                    {
                        continue;
                    }

                    CliHost.Error.WriteLine($"'{PathText.Relative(config.Root, explanationTarget!)}' already exists; pick another name.");
                    return 2;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    DeleteQuietly(target);
                    ReleaseDecisionClaim(decisionClaim);
                    CliHost.Error.WriteLine($"Failed to write '{PathText.Relative(config.Root, explanationTarget!)}': {exception.Message}");
                    return 1;
                }
            }

            ReleaseDecisionClaim(decisionClaim);
            CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, target)} with {full}.");

            if (explanationTarget is not null)
            {
                CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, explanationTarget)}.");
            }

            return 0;
        }
    }

    /// <summary>
    ///     The folder a scoped record starts in. A domain event sits under the aggregate its home
    ///     names; a rule sits under that aggregate, under its module when the home names one, or
    ///     under behavior/rules/ when the home names neither. Every other type uses the home table.
    /// </summary>
    /// <param name="config">The consumer configuration that holds the documentation roots.</param>
    /// <param name="records">Every record the model read, which finds the aggregate and module folders.</param>
    /// <param name="type">The record type being scaffolded.</param>
    /// <param name="home">The identifier home segment, such as the aggregate or module name.</param>
    /// <returns>The folder that holds the record's own folder, or null when the type has no scoped home.</returns>
    static string? ScopedFolder(ConsumerConfig config, IReadOnlyList<Record> records, string type, string? home)
    {
        if (home is null || type is not (RecordTypes.Rule or RecordTypes.DomainEvent))
        {
            return null;
        }

        var aggregate = records.FirstOrDefault(record =>
            record.Type == RecordTypes.Aggregate
            && !record.Derived
            && Identifiers.TrySplit(record.Id, out _, out _, out var aggregateName)
            && string.Equals(aggregateName, home, StringComparison.Ordinal));

        if (aggregate is not null)
        {
            return Path.Combine(
                Path.GetDirectoryName(aggregate.File)!,
                type == RecordTypes.Rule ? "rules" : "domain-events");
        }

        if (type == RecordTypes.Rule)
        {
            var module = records.Any(record =>
                record.Type == RecordTypes.Module
                && !record.Derived
                && string.Equals(record.Id, $"module/{home}", StringComparison.Ordinal));

            return Path.Combine(config.BehaviorDocs, module ? Path.Combine("modules", home, "rules") : "rules");
        }

        return null;
    }

    /// <summary>Generates one release record for a version from the template, the completion snapshot, and the git history.</summary>
    /// <param name="parsed">The parsed command line, holding the version and the options.</param>
    /// <param name="version">The release version, which becomes the file stem and the identifier name.</param>
    /// <returns>The process exit code: 0 when the record is written, 1 when no template or repository can be read, and 2 on invalid input or an existing file.</returns>
    static int RunReleaseRecord(CliArgs parsed, string version)
    {
        foreach (var option in new[] { "--code", "--outcome", "--result", "--kind" })
        {
            if (parsed.Value(option) is not null)
            {
                CliHost.Error.WriteLine($"Option {option} applies only to new result, new scenario and new use-case.");
                return 2;
            }
        }

        if (!IsReleaseVersion(version))
        {
            CliHost.Error.WriteLine($"'{version}' is not a release version: use digits, letters, dots, hyphens or underscores, such as 1.2.0 or 2026-12-01.");
            return 2;
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        if (ReadTemplate("release-record.md") is not { } template)
        {
            return 1;
        }

        ProjectModel model;

        try
        {
            model = ModelBuilder.Build(config);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or JsonTextException)
        {
            CliHost.Error.WriteLine($"Failed to read the consumer repository: {exception.Message}");
            return 1;
        }

        var filled = FillReleaseRecord(template, version, config, model, ReleaseGitFacts(config.Root, version));
        var target = Path.Combine(RecordPages.DocsRoot(config), "releases", version + ".md");

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            WriteNewFile(target, filled);
        }
        catch (IOException) when (File.Exists(target))
        {
            CliHost.Error.WriteLine($"'{PathText.Relative(config.Root, target)}' already exists; pick another version.");
            return 2;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            CliHost.Error.WriteLine($"Failed to write '{PathText.Relative(config.Root, target)}': {exception.Message}");
            return 1;
        }

        CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, target)} with release/{version}.");
        return 0;
    }

    /// <summary>Whether the value is one release version: file-name characters with no parent link, such as 1.2.0 or 2026-12-01.</summary>
    /// <param name="version">The version from the command line.</param>
    /// <returns>True when the version is a valid release file stem.</returns>
    static bool IsReleaseVersion(string version) =>
        version.Length is > 0 and <= 64
        && !version.StartsWith('-')
        && !version.EndsWith('-')
        && !version.EndsWith('.')
        && !version.Contains("..", StringComparison.Ordinal)
        && version.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_');

    /// <summary>The git facts of one release generation: the source commit, the previous tag, and the files changed since it.</summary>
    /// <param name="root">The consumer root git runs in.</param>
    /// <param name="version">The release version being generated, excluded when it already tags HEAD.</param>
    /// <returns>The HEAD commit or empty, the previous tag or null, and the changed files in name order.</returns>
    static (string Head, string? PreviousTag, IReadOnlyList<string> ChangedFiles) ReleaseGitFacts(string root, string version)
    {
        var headRun = ProcessRunner.Git(root, "rev-parse", "HEAD");
        var head = headRun.Status == 0 ? headRun.Stdout.Trim() : "";
        string? previous = null;
        var tagsRun = ProcessRunner.Git(root, "tag", "--sort=-creatordate");

        if (tagsRun.Status == 0)
        {
            foreach (var tag in tagsRun.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var bare = tag.Length > 1 && tag[0] == 'v' && char.IsAsciiDigit(tag[1]) ? tag[1..] : tag;

                if (string.Equals(tag, version, StringComparison.Ordinal)
                    || string.Equals(bare, version, StringComparison.Ordinal))
                {
                    continue;
                }

                var commitRun = ProcessRunner.Git(root, "rev-parse", $"{tag}^{{commit}}");

                if (commitRun.Status == 0
                    && head.Length > 0
                    && string.Equals(commitRun.Stdout.Trim(), head, StringComparison.Ordinal))
                {
                    continue;
                }

                previous = tag;
                break;
            }
        }

        var changed = new List<string>();
        var range = previous is not null ? $"{previous}..HEAD" : "HEAD";
        var diff = ProcessRunner.Git(root, "diff", "--name-only", range);

        if (diff.Status == 0)
        {
            changed.AddRange(diff.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        changed.Sort(StringComparer.Ordinal);
        return (head, previous, changed);
    }

    /// <summary>Fills the release record template with the computed snapshot, the git facts, and honest not-recorded evidence.</summary>
    /// <param name="template">The release record template text.</param>
    /// <param name="version">The release version.</param>
    /// <param name="config">The consumer configuration holding the selected extensions.</param>
    /// <param name="model">The built project model holding the completion snapshot and the runbooks.</param>
    /// <param name="git">The git facts of the generation.</param>
    /// <returns>The filled release record, with no template placeholder left.</returns>
    static string FillReleaseRecord(
        string template,
        string version,
        ConsumerConfig config,
        ProjectModel model,
        (string Head, string? PreviousTag, IReadOnlyList<string> ChangedFiles) git)
    {
        var flows = VerifiedOf(model, RecordTypes.Flow);
        var useCases = VerifiedOf(model, RecordTypes.UseCase);
        var rollbackRunbooks = RollbackRunbooksOf(model);
        var migrations = git.ChangedFiles
            .Where(file => file.Contains("migration", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var stageCounts = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["unfulfilled"] = 0,
            ["specified"] = 0,
            ["coded"] = 0,
            ["verified"] = 0,
        };

        foreach (var completion in model.Completion.Values)
        {
            stageCounts[completion.Stage] = stageCounts.GetValueOrDefault(completion.Stage) + 1;
        }

        var flowLines = flows.Count > 0
            ? string.Join("\n", flows.Select(id => $"- {id} (verified in the completion snapshot)"))
            : "- None; no verified flow ships in this release.";
        var useCaseLines = useCases.Count > 0
            ? string.Join("\n", useCases.Select(id => $"- {id} (verified in the completion snapshot)"))
            : "- None; no verified use case ships in this release.";
        var extensionLines = config.Extensions.Count > 0
            ? string.Join("\n", config.Extensions.Select(id => $"- {id} extension selected."))
            : "- None selected.";
        var testEvidence = model.TestRun is { } run
            ? $"Read from the latest test run: {run.Passed} passed."
            : "Not recorded; no test run was read by this command.";
        var schemaEvidence = migrations.Count > 0
            ? $"{migrations.Count} migration {(migrations.Count == 1 ? "file" : "files")} changed since the previous tag; see Operations."
            : "No migration file changed since the previous tag.";
        var rollbackEvidence = rollbackRunbooks.Count > 0
            ? $"Rollback runbooks recorded: {string.Join(", ", rollbackRunbooks.Select(runbook => runbook.Id))}."
            : "No rollback runbook is recorded; name one before sign-off.";
        var operations = OperationsText(version, git, stageCounts, migrations, rollbackRunbooks);
        var replacements = new (string Placeholder, string Value)[]
        {
            ("release/2026-12-01", $"release/{version}"),
            ("<source commit>", git.Head.Length > 0 ? git.Head : "not recorded because the consumer root holds no git HEAD"),
            ("<artifact reference>", "not recorded; the releasing pipeline owns the immutable artifact reference"),
            ("- flow/<name> (<the outcome it proves, or remove this line>)", flowLines),
            ("- use-case/<module>.<name> (<the behavior it ships, or remove this line>)", useCaseLines),
            ("- <extension id, or remove this line when no extension applies>", extensionLines),
            ("<the build result with its reference>", "Not recorded by this command; attach the build result before sign-off."),
            ("<the test result with its reference>", testEvidence),
            ("<the contract result with its reference>", "Not recorded by this command; attach the contract result before sign-off."),
            ("<the security result with its reference>", "Not recorded by this command; attach the security result before sign-off."),
            ("<the flow result with its reference>", $"{flows.Count} of {model.Records.Count(record => record.Type == RecordTypes.Flow && !record.Derived)} flows verified in the completion snapshot."),
            ("<the schema result with its reference>", schemaEvidence),
            ("<the backup result with its reference>", "Not recorded by this command; attach the backup result before sign-off."),
            ("<the deployment result with its reference>", "Not recorded by this command; attach the deployment result before sign-off."),
            ("<the readiness result with its reference>", "Not recorded by this command; attach the readiness result before sign-off."),
            ("<the diagnostics result with its reference>", "Not recorded by this command; attach the diagnostics result before sign-off."),
            ("<the smoke-test result with its reference>", "Not recorded by this command; attach the smoke-test result before sign-off."),
            ("<the rollback result with its reference>", rollbackEvidence),
            ("<the operating limits, or none>", "none recorded by this command"),
            ("<the alerts watching this release, or none>", "none recorded by this command"),
            ("<runbook/<name>, or none>", rollbackRunbooks.Count > 0
                ? string.Join(", ", rollbackRunbooks.Select(runbook => runbook.Id))
                : "none"),
            ("<the known operating conditions, or none>", "none recorded by this command"),
            ("<the skipped checks with their reasons, or none>", "none recorded by this command"),
            ("Record anything a reader needs beside the evidence, such as where the deployed artifact runs.", operations),
        };
        var filled = FillTitle(template.Replace("\r\n", "\n", StringComparison.Ordinal), $"Release {version}");

        foreach (var (placeholder, value) in replacements)
        {
            filled = filled.Replace(placeholder, value, StringComparison.Ordinal);
        }

        return WithoutPlaceholders(filled);
    }

    /// <summary>The verified record identifiers of one type in the completion snapshot, in identifier order.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="type">The record type to collect.</param>
    /// <returns>The verified identifiers of the type.</returns>
    static List<string> VerifiedOf(ProjectModel model, string type) =>
        model.Records
            .Where(record => !record.Derived
                && string.Equals(record.Type, type, StringComparison.Ordinal)
                && model.Completion.TryGetValue(record.Id, out var completion)
                && completion.Stage == "verified")
            .Select(record => record.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

    /// <summary>The runbooks a rollback finds: records naming rollback, or stating a recovery.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rollback runbook records in identifier order.</returns>
    static List<Record> RollbackRunbooksOf(ProjectModel model) =>
        model.Records
            .Where(record => !record.Derived
                && string.Equals(record.Type, RecordTypes.Runbook, StringComparison.Ordinal)
                && (record.Id.Contains("rollback", StringComparison.OrdinalIgnoreCase)
                    || record.Title.Contains("rollback", StringComparison.OrdinalIgnoreCase)
                    || record.Field("recovery") is { Length: > 0 }))
            .OrderBy(record => record.Id, StringComparer.Ordinal)
            .ToList();

    /// <summary>The generated Operations block: the completion snapshot, the changed files, the migrations, and the rollback runbooks.</summary>
    /// <param name="version">The release version.</param>
    /// <param name="git">The git facts of the generation.</param>
    /// <param name="stageCounts">The completion snapshot counts by stage.</param>
    /// <param name="migrations">The migration files changed since the previous tag.</param>
    /// <param name="rollbackRunbooks">The rollback runbook records.</param>
    /// <returns>The Operations text replacing the template note.</returns>
    static string OperationsText(
        string version,
        (string Head, string? PreviousTag, IReadOnlyList<string> ChangedFiles) git,
        IReadOnlyDictionary<string, int> stageCounts,
        List<string> migrations,
        List<Record> rollbackRunbooks)
    {
        var lines = new List<string>
        {
            $"Generated by `litespec new release-record {version}` from the completion snapshot and the git history at generation time. Replace each not recorded evidence value with the release pipeline result before sign-off.",
            "",
            "Completion snapshot:",
            "",
            "| Stage | Records |",
            "|:---|---:|",
            $"| Unfulfilled | {stageCounts.GetValueOrDefault("unfulfilled")} |",
            $"| Specified | {stageCounts.GetValueOrDefault("specified")} |",
            $"| Coded | {stageCounts.GetValueOrDefault("coded")} |",
            $"| Verified | {stageCounts.GetValueOrDefault("verified")} |",
            "",
            $"Since the previous tag ({git.PreviousTag ?? "none recorded"}):",
            "",
            $"- Changed files: {git.ChangedFiles.Count}",
        };

        foreach (var file in git.ChangedFiles.Take(100))
        {
            lines.Add($"- {file}");
        }

        if (git.ChangedFiles.Count > 100)
        {
            lines.Add($"- ... and {git.ChangedFiles.Count - 100} more changed files.");
        }

        lines.Add(
            migrations.Count > 0
                ? $"- Migration files changed: {string.Join(", ", migrations)}"
                : "- Migration files changed: none");

        lines.Add("");
        lines.Add("Rollback runbooks:");
        lines.Add("");

        if (rollbackRunbooks.Count == 0)
        {
            lines.Add("- None recorded.");
        }
        else
        {
            foreach (var runbook in rollbackRunbooks)
            {
                lines.Add(runbook.Title.Length > 0 ? $"- {runbook.Id} ({runbook.Title})" : $"- {runbook.Id}");
            }
        }

        return string.Join("\n", lines);
    }

    /// <summary>Replaces any remaining angle-bracket placeholder span with a not-recorded value, so no template placeholder survives.</summary>
    /// <param name="text">The filled record text.</param>
    /// <returns>The text with every remaining placeholder span replaced.</returns>
    static string WithoutPlaceholders(string text)
    {
        var builder = new System.Text.StringBuilder(text);

        while (true)
        {
            var open = builder.ToString().IndexOf('<');

            if (open < 0)
            {
                return builder.ToString();
            }

            var close = builder.ToString().IndexOf('>', open);

            if (close < 0)
            {
                builder.Replace('<', ' ');
                return builder.ToString();
            }

            builder.Remove(open, close - open + 1);
            builder.Insert(open, "not recorded");
        }
    }

    /// <summary>Scaffolds one document from the template for its style, with the title following the name.</summary>
    /// <param name="parsed">The parsed command line, holding the document style, the name and the options.</param>
    /// <param name="style">The document style to scaffold.</param>
    /// <param name="name">The kebab-case name, which becomes the file stem or the section folder.</param>
    /// <returns>The process exit code: 0 when the document is written, 1 when no template or repository can be read, and 2 on invalid input or an existing file.</returns>
    static int RunDocument(CliArgs parsed, string style, string name)
    {
        if (!Identifiers.ValidName(name, false) || Identifiers.AllDigitsName(name))
        {
            CliHost.Error.WriteLine($"'{name}' is not a valid {style} name: use kebab-case.");
            return 2;
        }

        var config = ConsumerRoot.Open(parsed.Value("--root"), json: false, out var openExit);

        if (config is null)
        {
            return openExit;
        }

        var root = config.Root;
        var templateFile = $"{style}.md";

        if (ReadTemplate(templateFile) is not { } template)
        {
            return 1;
        }

        var filled = FillTitle(template, AppendEntry.TitleFrom(name));
        var target = RecordPages.DocumentPath(config, style, name);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            WriteNewFile(target, filled);
        }
        catch (IOException) when (File.Exists(target))
        {
            CliHost.Error.WriteLine($"'{PathText.Relative(config.Root, target)}' already exists; pick another name.");
            return 2;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            CliHost.Error.WriteLine($"Failed to write '{PathText.Relative(config.Root, target)}': {exception.Message}");
            return 1;
        }

        CliHost.Out.WriteLine($"Wrote {PathText.Relative(config.Root, target)}.");
        return 0;
    }

    /// <summary>Whether the release the tool carries holds the template file.</summary>
    /// <param name="file">The template file name under <c>templates/consumer/</c>.</param>
    /// <returns>True when the template file exists in the release; otherwise false.</returns>
    static bool TemplateExists(string file)
    {
        try
        {
            return File.Exists(LiteSpecHome.PathTo($"templates/consumer/{file}"));
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Reads one template from the release the tool carries, reporting an unreadable one.</summary>
    /// <param name="file">The template file name under <c>templates/consumer/</c>.</param>
    /// <returns>The template text, or null after reporting why the release holds no readable template.</returns>
    static string? ReadTemplate(string file)
    {
        try
        {
            var templatePath = LiteSpecHome.PathTo($"templates/consumer/{file}");

            if (!File.Exists(templatePath))
            {
                CliHost.Error.WriteLine($"The LiteSpec release holds no readable templates/consumer/{file}.");
                return null;
            }

            return File.ReadAllText(templatePath);
        }
        catch (InvalidOperationException exception)
        {
            CliHost.Error.WriteLine(exception.Message);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            CliHost.Error.WriteLine($"The LiteSpec release holds no readable templates/consumer/{file}: {exception.Message}");
            return null;
        }
    }

    /// <summary>
    ///     The one title a new record takes: its kebab-case name in Title Case, the first word capitalized and
    ///     the minor words lowercase, as the consumer templates carry it.
    /// </summary>
    /// <param name="name">The kebab-case name of the record, without the decision number.</param>
    /// <returns>The title, with its words separated by spaces.</returns>
    static string RecordTitle(string name)
    {
        var words = name.Split('-', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            return name;
        }

        for (var at = 0; at < words.Length; at++)
        {
            if (at > 0 && MinorTitleWords.Contains(words[at]))
            {
                continue;
            }

            words[at] = char.ToUpperInvariant(words[at][0]) + words[at][1..];
        }

        return string.Join(' ', words);
    }

    /// <summary>The words a Title Case title keeps lowercase unless they open it.</summary>
    static readonly HashSet<string> MinorTitleWords = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "as", "at", "but", "by", "for", "from", "in", "nor",
        "of", "on", "or", "the", "to", "vs", "with",
    };

    /// <summary>Whether the decision name already carries a number: four digits and a hyphen first.</summary>
    /// <param name="name">The name from the command line.</param>
    /// <returns>True when the name opens with four digits and a hyphen; otherwise false.</returns>
    static bool HasDecisionNumber(string name) =>
        name.Length > 5
        && char.IsAsciiDigit(name[0]) && char.IsAsciiDigit(name[1])
        && char.IsAsciiDigit(name[2]) && char.IsAsciiDigit(name[3])
        && name[4] == '-';

    /// <summary>The next free decision number: one past the highest number any decision carries.</summary>
    /// <param name="records">Every record the model read, holding the product and technical decisions.</param>
    /// <returns>One past the highest decision number in use, or 1 when no decision exists.</returns>
    static int NextDecisionNumber(IReadOnlyList<Record> records)
    {
        var max = 0;

        foreach (var record in records)
        {
            if (record.Type != "decision"
                || !Identifiers.TrySplit(record.Id, out var prefix, out _, out var recordName)
                || prefix != "decision")
            {
                continue;
            }

            var dash = recordName.IndexOf('-');

            if (dash > 0
                && int.TryParse(recordName.AsSpan(0, dash), out var number)
                && number > max)
            {
                max = number;
            }
        }

        return max + 1;
    }

    /// <summary>Prints the provisions whose statement matches the decision name's words, in identifier order, before the files are written.</summary>
    /// <param name="name">The kebab-case decision name from the command line, without the number.</param>
    static void PrintMatchingProvisions(string name)
    {
        var words = name.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.ToLowerInvariant())
            .Where(word => word.Length >= 3)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (words.Count == 0)
        {
            return;
        }

        var home = LiteSpecHome.Root;

        if (home is null || !Directory.Exists(Path.Combine(home, "docs")))
        {
            return;
        }

        var matches = Provisions.Collect(home)
            .Where(row => words.Any(word => StatementMatches(row.Statement, word)))
            .ToList();

        if (matches.Count == 0)
        {
            return;
        }

        CliHost.Out.WriteLine($"Provisions matching '{name}':");

        foreach (var row in matches)
        {
            CliHost.Out.WriteLine($"- {row.Id}: {row.Statement}");
        }
    }

    /// <summary>Whether the statement matches the name word: it contains the word or, for a plural word, its singular.</summary>
    /// <param name="statement">The provision statement.</param>
    /// <param name="word">The lowercased name word of at least three letters.</param>
    /// <returns>True when the statement contains the word or its singular; otherwise false.</returns>
    static bool StatementMatches(string statement, string word) =>
        statement.Contains(word, StringComparison.OrdinalIgnoreCase)
        || (word.Length > 3 && word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal)
            && statement.Contains(word[..^1], StringComparison.OrdinalIgnoreCase));

    /// <summary>Writes one new file atomically: the file is created only when no file stands at the path, so a parallel run cannot overwrite the winner.</summary>
    /// <param name="path">The absolute path to create.</param>
    /// <param name="contents">The full file text.</param>
    /// <exception cref="IOException">A file already stands at the path, or the file cannot be written.</exception>
    static void WriteNewFile(string path, string contents)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(stream);
        writer.Write(contents);
    }

    /// <summary>Deletes a file this run just wrote, best effort, so a failed companion file leaves no orphan record.</summary>
    /// <param name="path">The absolute path to delete.</param>
    static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>The folder a new decision is written under.</summary>
    /// <param name="config">The consumer configuration that holds the documentation root.</param>
    /// <returns>The absolute product decisions folder.</returns>
    static string DecisionsFolder(ConsumerConfig config) =>
        Path.Combine(RecordPages.DocsRoot(config), "intent", "decisions");

    /// <summary>Whether a decision already carries the number: a folder or file of either decision home opens with the number prefix. The claim files a parallel run holds open with a dot, so they never match.</summary>
    /// <param name="config">The consumer configuration that holds the documentation root.</param>
    /// <param name="number">The candidate decision number.</param>
    /// <returns>True when either decision home holds an entry for the number.</returns>
    static bool DecisionNumberTaken(ConsumerConfig config, int number)
    {
        var prefix = $"{number:D4}-";
        var docs = RecordPages.DocsRoot(config);

        foreach (var folder in new[]
        {
            Path.Combine(docs, "intent", "decisions"),
            Path.Combine(docs, "implementation", "decisions"),
        })
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            foreach (var entry in Directory.GetFileSystemEntries(folder))
            {
                if (Path.GetFileName(entry).StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Claims one decision number by creating its claim file exclusively; a parallel run that loses the claim takes the next number. A claim a crashed run left behind skips its number for good, which the sequence tolerates as a gap.</summary>
    /// <param name="config">The consumer configuration that holds the documentation root.</param>
    /// <param name="number">The decision number to claim.</param>
    /// <param name="claimPath">The claim file path, set when the claim is taken.</param>
    /// <returns>True when this run holds the claim; otherwise false when a parallel run holds it.</returns>
    /// <exception cref="IOException">The decisions folder cannot be created, or the claim file cannot be written for another reason.</exception>
    static bool TryClaimDecisionNumber(ConsumerConfig config, int number, out string? claimPath)
    {
        Directory.CreateDirectory(DecisionsFolder(config));
        claimPath = Path.Combine(DecisionsFolder(config), $".{number:D4}.lock");

        try
        {
            using var stream = new FileStream(claimPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            return true;
        }
        catch (IOException) when (File.Exists(claimPath) || DecisionNumberTaken(config, number))
        {
            claimPath = null;
            return false;
        }
    }

    /// <summary>Releases a decision number claim once its record and explanation files stand, or when the attempt fails.</summary>
    /// <param name="claimPath">The claim file path, or null when this run holds no claim.</param>
    static void ReleaseDecisionClaim(string? claimPath)
    {
        if (claimPath is not null)
        {
            DeleteQuietly(claimPath);
        }
    }

    /// <summary>Fills the document template's frontmatter title and opening heading with the new title.</summary>
    /// <param name="template">The document template text.</param>
    /// <param name="title">The display title derived from the document name.</param>
    /// <returns>The template with its title line and opening heading carrying the new title.</returns>
    static string FillTitle(string template, string title)
    {
        var lines = template.Split('\n');
        var titleDone = false;
        var headingDone = false;

        for (var index = 0; index < lines.Length; index++)
        {
            var end = lines[index].EndsWith('\r') ? "\r" : "";
            var bare = lines[index].TrimEnd('\r');

            if (!titleDone && bare.StartsWith("title: ", StringComparison.Ordinal))
            {
                lines[index] = $"title: {title}{end}";
                titleDone = true;
            }
            else if (!headingDone && bare.StartsWith("# ", StringComparison.Ordinal))
            {
                lines[index] = $"# {title}{end}";
                headingDone = true;
            }
        }

        return string.Join('\n', lines);
    }
}
