using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Readers.Dotnet.Backend;

/// <summary>
///     Collects the cross-file names kind recognition needs: the aggregate roots,
///     the domain exceptions, the marked ports, the technical classes, and the
///     handler, event handler, job host and domain event contracts. When the project claims
///     Implementation or Proof, an aggregate root is also found by its aggregate mark and
///     its state record, so a project that keeps its own aggregate base still reads.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
static class KindClosure
{
    /// <summary>
    ///     Collects the cross-file names kind recognition needs from the parsed file
    ///     cache. Roots, exceptions and contracts seed from their direct bases and
    ///     close over inheritance: any type whose declared base list names a type
    ///     already known to carry the contract carries it too. Ports are the
    ///     interfaces carrying an external-system mark. Technical classes are the
    ///     top-level classes outside Domain that declare a method, so a partial part
    ///     without a method reads through its name. Collected once per read.
    /// </summary>
    /// <param name="config">The consumer configuration naming the source roots.</param>
    /// <param name="summaries">The parsed file summaries by file path.</param>
    /// <param name="files">The files of the read, in the order the read enumerated its roots.</param>
    /// <param name="portRoots">Whether each file sits in a modules root, aligned with <paramref name="files" />.</param>
    /// <returns>The kind context and the namespace-qualified names of the read.</returns>
    public static (KindContext Context, QualifiedKinds Qualified) Of(
        ConsumerConfig config,
        IReadOnlyDictionary<string, SyntaxTreeCache.FileSummary> summaries,
        IReadOnlyList<string> files,
        IReadOnlyList<bool> portRoots)
    {
        // Each entry reads its summary in parallel into its own slot; the merge
        // below applies the slots in entry order, so candidate order matches
        // the sequential walk exactly.
        var collected = new List<(TypeDeclarationSyntax Declared, string Qualified, bool PortRoot, string File, DeclaredType Candidate)>[files.Count];

        System.Threading.Tasks.Parallel.For(
            0,
            files.Count,
            index =>
            {
                var file = files[index];
                var portRoot = portRoots[index];
                var found = new List<(TypeDeclarationSyntax Declared, string Qualified, bool PortRoot, string File, DeclaredType Candidate)>();

                if (summaries.TryGetValue(file, out var summary))
                {
                    foreach (var declared in summary.TypeDeclarations)
                    {
                        var qualified = DotnetNames.QualifiedNameOf(declared);
                        found.Add((declared, qualified, portRoot, file, new DeclaredType(qualified, DotnetNames.NamespaceOf(declared), file)));
                    }
                }

                collected[index] = found;
            });

        var bySimple = new Dictionary<string, List<DeclaredType>>(StringComparer.Ordinal);
        var declaredTypes = new List<(TypeDeclarationSyntax Declared, string Qualified, bool PortRoot, string File)>();

        foreach (var found in collected)
        {
            foreach (var (declared, qualified, portRoot, file, candidate) in found)
            {
                var simple = declared.Identifier.ValueText;

                if (!bySimple.TryGetValue(simple, out var candidates))
                {
                    candidates = [];
                    bySimple[simple] = candidates;
                }

                candidates.Add(candidate);
                declaredTypes.Add((declared, qualified, portRoot, file));
            }
        }

        var qualifiedKinds = new QualifiedKinds(bySimple);

        // Each declaration's bases, port mark and state shape are read in
        // parallel into its own slot; the merges below apply the slots in
        // declaration order, so base lists keep their order.
        var analyzed = new (
            IReadOnlyList<string> Faces,
            bool IsPort,
            bool IsTechnical,
            bool IsAbstractRecord,
            bool HasAggregateMark,
            string? StateName)[declaredTypes.Count];

        System.Threading.Tasks.Parallel.For(
            0,
            declaredTypes.Count,
            index =>
            {
                var (declared, _, portRoot, file) = declaredTypes[index];
                var isInterface = declared is InterfaceDeclarationSyntax;
                var needsPort = portRoot && isInterface;
                var needsAggregate = config.ReadsCode && !isInterface;
                var marks = needsPort || needsAggregate ? MarksOf(declared) : [];

                // A port is an interface that implements the external system: a
                // follows-only mark names no port, as DeclaredPortMarks reads it.
                var isPort = needsPort
                    && marks.Any(mark =>
                        mark.Verb != MarkVerb.Follows
                        && mark.RecordId.StartsWith("external-system/", StringComparison.Ordinal));
                var hasAggregateMark = needsAggregate
                    && marks.Any(mark =>
                        mark.Verb == MarkVerb.Implements
                        && mark.RecordId.StartsWith("aggregate/", StringComparison.Ordinal));
                string? stateName = null;

                if (config.ReadsCode && !isInterface)
                {
                    var state = declared.Members.OfType<PropertyDeclarationSyntax>()
                        .FirstOrDefault(property => property.Identifier.ValueText == "State");

                    if (state is not null)
                    {
                        stateName = DotnetNames.SimpleName(DotnetNames.SimpleTypeName(state.Type));
                    }
                }

                analyzed[index] = (
                    qualifiedKinds.ResolvedBases(declared),
                    isPort,
                    IsTechnicalCandidate(file, declared),
                    config.ReadsCode
                        && declared is RecordDeclarationSyntax
                        && declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.AbstractKeyword)),
                    hasAggregateMark,
                    stateName);
            });

        for (var index = 0; index < declaredTypes.Count; index++)
        {
            var (_, qualified, _, _) = declaredTypes[index];
            var (faces, isPort, isTechnical, _, _, _) = analyzed[index];

            if (!qualifiedKinds.Bases.TryGetValue(qualified, out var known))
            {
                known = [];
                qualifiedKinds.Bases[qualified] = known;
            }

            foreach (var face in faces)
            {
                if (face.Length > 0 && !known.Contains(face, StringComparer.Ordinal))
                {
                    known.Add(face);
                }
            }

            if (isPort)
            {
                qualifiedKinds.MarkedPorts.Add(qualified);
            }

            if (isTechnical)
            {
                qualifiedKinds.TechnicalClasses.Add(qualified);
            }
        }

        if (config.ReadsCode)
        {
            var stateRecords = new HashSet<string>(StringComparer.Ordinal);
            var stateRecordNames = new HashSet<string>(StringComparer.Ordinal);

            for (var index = 0; index < declaredTypes.Count; index++)
            {
                if (analyzed[index].IsAbstractRecord)
                {
                    var (declared, qualified, _, _) = declaredTypes[index];
                    stateRecords.Add(qualified);
                    stateRecordNames.Add(declared.Identifier.ValueText);
                }
            }

            var marked = new HashSet<string>(StringComparer.Ordinal);
            var stated = new HashSet<string>(StringComparer.Ordinal);

            for (var index = 0; index < declaredTypes.Count; index++)
            {
                var (declared, qualified, _, _) = declaredTypes[index];
                var (_, _, _, _, hasAggregateMark, stateName) = analyzed[index];

                if (hasAggregateMark)
                {
                    marked.Add(qualified);
                }

                if (stateName is not null
                    && (stateRecords.Contains(qualifiedKinds.ResolveName(declared, stateName))
                        || stateRecordNames.Contains(stateName)))
                {
                    stated.Add(qualified);
                }
            }

            foreach (var qualified in marked)
            {
                if (stated.Contains(qualified))
                {
                    qualifiedKinds.MarkedAggregateRoots.Add(qualified);
                }
            }
        }

        qualifiedKinds.Complete();
        qualifiedKinds.AggregateRoots.UnionWith(qualifiedKinds.MarkedAggregateRoots);

        static HashSet<string> SimpleNames(HashSet<string> qualified) =>
            [.. qualified.Select(name => DotnetNames.SimpleName(name))];

        var context = new KindContext(
            SimpleNames(qualifiedKinds.AggregateRoots),
            SimpleNames(qualifiedKinds.DomainExceptions),
            SimpleNames(qualifiedKinds.MarkedPorts),
            SimpleNames(qualifiedKinds.CommandHandlers),
            SimpleNames(qualifiedKinds.QueryHandlers),
            SimpleNames(qualifiedKinds.EventHandlers),
            SimpleNames(qualifiedKinds.JobHosts),
            SimpleNames(qualifiedKinds.DomainEvents),
            SimpleNames(qualifiedKinds.TechnicalClasses),
            validators: SimpleNames(qualifiedKinds.Validators),
            parsers: SimpleNames(qualifiedKinds.Parsers),
            pipelineDefinitions: SimpleNames(qualifiedKinds.PipelineDefinitions),
            mcpTools: SimpleNames(qualifiedKinds.McpTools),
            repositories: SimpleNames(qualifiedKinds.Repositories),
            stateTypes: SimpleNames(qualifiedKinds.StateTypes));

        return (context, qualifiedKinds);
    }

    /// <summary>
    ///     The marks of one declaration, or none when it carries neither an
    ///     attribute list nor a comment in its leading trivia: marks come only
    ///     from those two places, so a declaration with neither reads no marks
    ///     without parsing trivia that holds none.
    /// </summary>
    /// <param name="declared">The type declaration.</param>
    /// <returns>The marks the declaration carries.</returns>
    static IReadOnlyList<Mark> MarksOf(TypeDeclarationSyntax declared)
    {
        if (declared.AttributeLists.Count > 0)
        {
            return MarkReader.Read(declared);
        }

        foreach (var trivia in declared.GetLeadingTrivia())
        {
            if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia
                or SyntaxKind.MultiLineCommentTrivia
                or SyntaxKind.SingleLineDocumentationCommentTrivia
                or SyntaxKind.MultiLineDocumentationCommentTrivia)
            {
                return MarkReader.Read(declared);
            }
        }

        return [];
    }

    /// <summary>
    ///     Whether the declaration names a technical class for the kind context: a
    ///     top-level class declaring an ordinary method, outside generated files,
    ///     generated-code attributes, migrations, and model snapshots.
    /// </summary>
    /// <param name="file">The file declaring the type.</param>
    /// <param name="declared">The type declaration.</param>
    /// <returns>True when the declaration names a technical class for the kind context.</returns>
    public static bool IsTechnicalCandidate(string file, TypeDeclarationSyntax declared)
    {
        if (declared is not ClassDeclarationSyntax
            || declared.Parent is TypeDeclarationSyntax
            || !declared.Members.OfType<MethodDeclarationSyntax>().Any())
        {
            return false;
        }

        if (!GeneratedCode.IsGeneratedFileName(file) && !GeneratedCode.HasGeneratedCodeAttribute(declared) && !GeneratedCode.IsMigration(declared))
        {
            return true;
        }

        return declared.Identifier.ValueText.EndsWith("SettingAccessor", StringComparison.Ordinal)
            && !GeneratedCode.IsMigration(declared)
            && MarksOf(declared).Any(mark =>
                mark.ProvesImplementation
                && mark.RecordId.StartsWith("setting/", StringComparison.Ordinal));
    }
}
