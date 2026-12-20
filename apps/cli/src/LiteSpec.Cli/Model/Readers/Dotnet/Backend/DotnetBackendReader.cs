using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     Reads the backend through the parser: every element through the shared mark and kind
///     readers, each record link from the mark the code carries, failure codes from Code
///     members, and comments as text.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
sealed class DotnetBackendReader : IBackendReader
{
    /// <summary>Reads every configured source root, parsing each file once.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The code model.</returns>
    public CodeFacts Read(ConsumerConfig config) => Read(config, onParsed: null);

    /// <summary>
    ///     Reads every configured source root from one parse of each file: the
    ///     kind closure, the helper index and the parallel read all share the
    ///     same cached syntax trees.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <returns>The code model.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Read is the reader entry point that consumers and tests call through a DotnetBackendReader instance; making it static would break those instance calls without changing behaviour.")]
    public CodeFacts Read(ConsumerConfig config, Action<string>? onParsed) =>
        ReadWithProblems(config, onParsed).Code;

    /// <summary>Reads the backend through the backend reader interface, with its problems.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The code model and the reader problems.</returns>
    BackendRead IBackendReader.Read(ConsumerConfig config) => ReadWithProblems(config, onParsed: null);

    /// <summary>Reads every configured source root, with one problem per file that could not be read or parsed.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The code model and the reader problems.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "ReadWithProblems is the reader entry point that consumers and tests call through a DotnetBackendReader instance; making it static would break those instance calls without changing behaviour.")]
    public BackendRead ReadWithProblems(ConsumerConfig config) => ReadWithProblems(config, onParsed: null);

    /// <summary>Reads every configured source root without building a semantic compilation, for sync runs that use syntax and code facts only.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <returns>The code model and the reader problems.</returns>
    public static BackendRead ReadWithoutSemantics(ConsumerConfig config) =>
        ReadWithProblems(config, onParsed: null, onlyModule: null, includeSemantics: false);

    /// <summary>
    ///     Reads only the projects of one module: a parallel worker checks its own slice
    ///     without failing on a sibling edit that left another module unparsable.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="module">The module name the read keeps.</param>
    /// <param name="includeSemantics">Whether to build the Roslyn semantic compilation.</param>
    /// <param name="noSemanticCompile">When true, skips in-process semantic compilation explicitly.</param>
    /// <returns>The code model of the module's projects and the reader problems.</returns>
    public static BackendRead ReadForModule(ConsumerConfig config, string module, bool includeSemantics = true, bool noSemanticCompile = false) =>
        ReadWithProblems(config, onParsed: null, onlyModule: module, includeSemantics: includeSemantics, noSemanticCompile: noSemanticCompile);

    /// <summary>Reads every configured source root, with its problems and a parse callback.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="onParsed">Invoked with each file after it parses, or null for no callback.</param>
    /// <param name="onlyModule">The module the read is limited to, or null for every project.</param>
    /// <param name="includeSemantics">Whether to build the Roslyn semantic compilation.</param>
    /// <param name="noSemanticCompile">When true, skips in-process semantic compilation explicitly.</param>
    /// <returns>The code model and the reader problems.</returns>
    public static BackendRead ReadWithProblems(ConsumerConfig config, Action<string>? onParsed, string? onlyModule = null, bool includeSemantics = true, bool noSemanticCompile = false)
    {
        var model = new CodeFacts();

        var files = new List<string>();
        var portRoots = new List<bool>();

        foreach (var root in SourceRoots.BackendRoots(config))
        {
            if (onlyModule is not null && !ModuleRootKept(config, root, onlyModule))
            {
                continue;
            }

            var portRoot = config.ModulesRoots.Contains(root, StringComparer.OrdinalIgnoreCase);

            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                files.Add(file);
                portRoots.Add(portRoot);
            }
        }

        if (onlyModule is not null)
        {
            // The single modules project holds every module, so its files are kept per file.
            var keptFiles = new List<string>(files.Count);
            var keptPortRoots = new List<bool>(portRoots.Count);

            for (var index = 0; index < files.Count; index++)
            {
                if (ModelOptions.BelongsToModule(config, files[index], onlyModule))
                {
                    keptFiles.Add(files[index]);
                    keptPortRoots.Add(portRoots[index]);
                }
            }

            files = keptFiles;
            portRoots = keptPortRoots;
        }

        var (trees, summaries, problems) = SyntaxTreeCache.ParseWithSummaries(config, files, onParsed);
        var semanticsTask = includeSemantics
            ? System.Threading.Tasks.Task.Run(() => BackendSemantics.TryCreateWithReason(config, trees, CliHost.Variable(BackendSemantics.ModeVariable), noSemanticCompile))
            : System.Threading.Tasks.Task.FromResult<(BackendSemantics? Semantics, string? Reason)>((null, null));
        var holdersTask = System.Threading.Tasks.Task.Run(() => RepositoryImplementationReader.RepositoryHoldersOf(summaries, files));
        var constantsTask = System.Threading.Tasks.Task.Run(() => ConstRefusalCodes.Collect(summaries));
        var (context, qualified) = KindClosure.Of(config, summaries, files, portRoots);

        var helpers = CalledMethodIndex.Build(summaries, files, qualified);
        var contexts = MessageContextIndex.Build(trees, summaries, files, helpers, qualified);
        var aggregateRoots = new HashSet<string>(context.AggregateRoots, StringComparer.Ordinal);
        var holders = holdersTask.GetAwaiter().GetResult();
        var constants = constantsTask.GetAwaiter().GetResult();
        var (semantics, unavailableReason) = semanticsTask.GetAwaiter().GetResult();

        var merged = new CodeFacts();
        var gate = new object();

        System.Threading.Tasks.Parallel.ForEach(
            files,
            () => new CodeFacts(),
            (file, _, local) =>
            {
                if (trees.TryGetValue(file, out var tree) && summaries.TryGetValue(file, out var summary))
                {
                    ReadFile(config, file, tree, summary, local, context, qualified, helpers, contexts, aggregateRoots, holders, constants, semantics);
                }

                return local;
            },
            local =>
            {
                lock (gate)
                {
                    merged.Handlers.AddRange(local.Handlers);
                    merged.Reactions.AddRange(local.Reactions);
                    merged.Jobs.AddRange(local.Jobs);
                    merged.Events.AddRange(local.Events);
                    merged.OutboxDecisions.AddRange(local.OutboxDecisions);
                    merged.EventProducers.AddRange(local.EventProducers);
                    merged.StageSubscribedDomainEvents |= local.StageSubscribedDomainEvents;
                    merged.Elements.AddRange(local.Elements);
                    merged.StrayMarks.AddRange(local.StrayMarks);
                    merged.Literals.AddRange(local.Literals);
                    merged.KeyLiterals.UnionWith(local.KeyLiterals);
                    merged.Comments.AddRange(local.Comments);
                    merged.Endpoints.AddRange(local.Endpoints);
                    merged.AggregateMethods.AddRange(local.AggregateMethods);
                    merged.AuditActions.AddRange(local.AuditActions);
                    merged.DomainTypes.AddRange(local.DomainTypes);
                    merged.RepositoryImplementations.AddRange(local.RepositoryImplementations);
                }
            });

        model.Handlers.AddRange(merged.Handlers
            .OrderBy(handler => handler.UseCaseId, StringComparer.Ordinal));
        model.Elements.AddRange(ElementKindCorrection.MergeTechnicalPartials(
            ElementKindCorrection.MergeAggregateRootPartials(merged.Elements
                .OrderBy(element => element.File, StringComparer.Ordinal)
                .ThenBy(element => element.Line)
                .ThenBy(element => element.Class, StringComparer.Ordinal)
                .ThenBy(element => element.Member ?? "", StringComparer.Ordinal)
                .ToList(), config), config));
        model.StrayMarks.AddRange(merged.StrayMarks
            .OrderBy(stray => stray.File, StringComparer.Ordinal)
            .ThenBy(stray => stray.Line)
            .ThenBy(stray => stray.Class, StringComparer.Ordinal)
            .ThenBy(stray => stray.Member ?? "", StringComparer.Ordinal));
        model.Reactions.AddRange(merged.Reactions
            .OrderBy(reaction => reaction.File, StringComparer.Ordinal)
            .ThenBy(reaction => reaction.Line)
            .ThenBy(reaction => reaction.Class, StringComparer.Ordinal));
        model.Jobs.AddRange(merged.Jobs
            .OrderBy(job => job.File, StringComparer.Ordinal)
            .ThenBy(job => job.Line)
            .ThenBy(job => job.Class, StringComparer.Ordinal));
        model.Events.AddRange(merged.Events
            .OrderBy(domainEvent => domainEvent.File, StringComparer.Ordinal)
            .ThenBy(domainEvent => domainEvent.Line)
            .ThenBy(domainEvent => domainEvent.Class, StringComparer.Ordinal));
        model.OutboxDecisions.AddRange(merged.OutboxDecisions
            .OrderBy(decision => decision.File, StringComparer.Ordinal)
            .ThenBy(decision => decision.Line)
            .ThenBy(decision => decision.EventType, StringComparer.Ordinal));
        model.StageSubscribedDomainEvents = merged.StageSubscribedDomainEvents;
        model.EventProducers.AddRange(merged.EventProducers
            .OrderBy(producer => producer.File, StringComparer.Ordinal)
            .ThenBy(producer => producer.Line)
            .ThenBy(producer => producer.QualifiedEventType, StringComparer.Ordinal));
        model.Literals.AddRange(merged.Literals
            .OrderBy(literal => literal.File, StringComparer.Ordinal)
            .ThenBy(literal => literal.Line)
            .ThenBy(literal => literal.Value, StringComparer.Ordinal));
        model.KeyLiterals.UnionWith(merged.KeyLiterals);
        model.Comments.AddRange(merged.Comments
            .OrderBy(comment => comment.File, StringComparer.Ordinal)
            .ThenBy(comment => comment.Line));
        model.Endpoints.AddRange(merged.Endpoints
            .OrderBy(endpoint => endpoint.File, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Operation, StringComparer.Ordinal)
            .ThenBy(endpoint => endpoint.Route, StringComparer.Ordinal));
        model.AggregateMethods.AddRange(merged.AggregateMethods
            .OrderBy(method => method.File, StringComparer.Ordinal)
            .ThenBy(method => method.Line)
            .ThenBy(method => method.Aggregate, StringComparer.Ordinal)
            .ThenBy(method => method.Method, StringComparer.Ordinal));
        model.AuditActions.AddRange(merged.AuditActions
            .OrderBy(action => action.File, StringComparer.Ordinal)
            .ThenBy(action => action.Line)
            .ThenBy(action => action.Operation, StringComparer.Ordinal));
        model.DomainTypes.AddRange(DomainTypeReader.MergeDomainPartials(merged.DomainTypes
            .OrderBy(type => type.File, StringComparer.Ordinal)
            .ThenBy(type => type.Line)
            .ThenBy(type => type.Name, StringComparer.Ordinal)
            .ToList()));
        model.RepositoryImplementations.AddRange(merged.RepositoryImplementations
            .OrderBy(entry => entry.File, StringComparer.Ordinal)
            .ThenBy(entry => entry.Line)
            .ThenBy(entry => entry.Interface, StringComparer.Ordinal)
            .ToList());

        problems.Sort((left, right) =>
        {
            var file = string.Compare(left.Path, right.Path, StringComparison.Ordinal);

            return file != 0 ? file : left.Line.CompareTo(right.Line);
        });

        return new BackendRead(model, problems, semantics, unavailableReason, trees);
    }

    /// <summary>
    ///     Whether the backend root holds the module's projects: a per-module project names
    ///     the module, and the single modules project holds every module, so its files are
    ///     kept per file. Any other root holds shared or host code, which a module read skips.
    /// </summary>
    /// <param name="config">The consumer configuration naming the module roots.</param>
    /// <param name="root">The backend root.</param>
    /// <param name="module">The module name the read keeps.</param>
    /// <returns>True when the root holds the module's files.</returns>
    static bool ModuleRootKept(ConsumerConfig config, string root, string module)
    {
        if (!config.ModulesRoots.Contains(root, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return SourceRoots.IsSingleModulesProject(root)
            || (SourceRoots.ModuleNameOf(root) is { } name && ModelOptions.ModuleMatches(name, module));
    }

    /// <summary>Reads one file into the model: its elements, aggregate methods, audit actions, domain types, repository implementations, literals, and comments.</summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="file">The file.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="summary">The summary of the parsed file.</param>
    /// <param name="model">The code model the file adds to.</param>
    /// <param name="context">The cross-file names the host collected.</param>
    /// <param name="qualified">The namespace-qualified names of this read.</param>
    /// <param name="helpers">The helper index of this read.</param>
    /// <param name="contexts">The message-context index of this read.</param>
    /// <param name="aggregateRoots">The simple names of known aggregate roots.</param>
    /// <param name="holders">The classes whose constructor takes a repository.</param>
    /// <param name="constants">The constant string value by declaring type and member.</param>
    /// <param name="semantics">The read semantics, or null when the syntax-only path runs.</param>
    private static void ReadFile(
        ConsumerConfig config,
        string file,
        SyntaxTree tree,
        SyntaxTreeCache.FileSummary summary,
        CodeFacts model,
        KindContext context,
        QualifiedKinds qualified,
        Dictionary<string, List<CalledMethod>> helpers,
        MessageContextIndex contexts,
        HashSet<string> aggregateRoots,
        HashSet<string> holders,
        IReadOnlyDictionary<string, string> constants,
        BackendSemantics? semantics)
    {
        var root = summary.Root;
        var classes = summary.BaseTypes;
        var types = summary.TypesBySpan;
        var methods = summary.MethodsBySpan;
        var constantCandidates = summary.ConstantCandidates;

        var project = SourceRoots.ProjectOf(config, file);
        var layer = SourceRoots.LayerOf(config, file);
        var readElements = MarkedElementReader.Read(tree, context, project, layer);
        var elements = ElementKindCorrection.CorrectElements(readElements, types, methods, qualified, project, layer);

        ElementReader.ReadElements(file, tree, elements, types, methods, model, helpers, aggregateRoots, holders, qualified, constants, semantics, contexts);
        OutboxDecisionReader.ReadOutboxDecisions(file, tree, model);
        EventProducerReader.ReadEventProducers(file, tree, model, semantics);
        AggregateMethodReader.ReadAggregateMethods(file, tree, elements, types, model);
        AuditActionReader.ReadAuditActions(file, tree, classes, model);
        DomainTypeReader.ReadDomainTypes(config, file, tree, model);
        RepositoryImplementationReader.ReadRepositoryImplementations(config, file, tree, summary, model);

        // A file with no quote and no comment opener holds no string literal
        // token and no comment trivia, so its tokens need no walk.
        if (summary.HasStringLiteral || summary.HasComment)
        {
            foreach (var token in root.DescendantTokens())
            {
                if (summary.HasStringLiteral && RefusalLiterals.LiteralText(token) is { } literal)
                {
                    // A refusal code needs its dot and a key literal never holds one, so
                    // the dot decides which pattern can match before either regex runs.
                    var hasDot = literal.Contains('.');

                    if (!hasDot && RefusalLiterals.KeyLiteralShape.IsMatch(literal))
                    {
                        model.KeyLiterals.Add(literal);
                    }

                    if (hasDot)
                    {
                        // Every dotted literal is evidence that a recorded code is thrown, but only
                        // a literal in a declaring position states a code of its own. Elsewhere a
                        // dotted string is an audit name, a field key, a host or a file name.
                        var declares = RefusalLiterals.Declares(token);

                        foreach (System.Text.RegularExpressions.Match match in Identifiers.RefusalCode().Matches(literal))
                        {
                            model.Literals.Add(new CodeLiteral(
                                match.Value,
                                file,
                                tree.GetLineSpan(token.Span).StartLinePosition.Line + 1,
                                RefusalLiterals.EnclosingClass(token),
                                declares && match.Value == literal));
                        }
                    }
                }

                if (summary.HasComment)
                {
                    AddComments(token.LeadingTrivia, tree, file, model);
                    AddComments(token.TrailingTrivia, tree, file, model);
                }
            }
        }

        // A declaring position holding a generated constant declares the value the
        // constant names, the same as a typed literal: without this the exception
        // reads as carrying nothing and the model falls back to its rule's code.
        var lazyModel = new BackendSemantics.LazySemanticModel(semantics, tree);

        foreach (var expression in constantCandidates)
        {
            if (!RefusalLiterals.Declares(expression))
            {
                continue;
            }

            var enclosing = RefusalLiterals.EnclosingClass(expression);
            var code = ConstRefusalCodes.Resolve(expression, enclosing, constants)
                ?? (lazyModel.Model is { } semanticModel ? ConstRefusalCodes.ResolveSemantic(semanticModel, expression) : null);

            if (code is not null)
            {
                model.Literals.Add(new CodeLiteral(
                    code,
                    file,
                    tree.GetLineSpan(expression.Span).StartLinePosition.Line + 1,
                    enclosing,
                    true));
            }
        }
    }

    /// <summary>Adds every comment trivia of one token side to the model, in trivia order.</summary>
    /// <param name="triviaList">The leading or trailing trivia of a token.</param>
    /// <param name="tree">The parsed syntax tree.</param>
    /// <param name="file">The file.</param>
    /// <param name="model">The code model the comments add to.</param>
    private static void AddComments(Microsoft.CodeAnalysis.SyntaxTriviaList triviaList, SyntaxTree tree, string file, CodeFacts model)
    {
        foreach (var trivia in triviaList)
        {
            if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia
                or SyntaxKind.MultiLineCommentTrivia
                or SyntaxKind.SingleLineDocumentationCommentTrivia
                or SyntaxKind.MultiLineDocumentationCommentTrivia)
            {
                var span = tree.GetLineSpan(trivia.Span);

                model.Comments.Add(new CodeComment(
                    trivia.ToString(), file, span.StartLinePosition.Line + 1));
            }
        }
    }
}
