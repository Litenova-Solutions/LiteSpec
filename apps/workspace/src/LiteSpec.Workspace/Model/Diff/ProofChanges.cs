using System.Text;
using LiteSpec.Cli.Model.Proof;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Diff;

/// <summary>
///     Finds the proving tests changed since the base without their scenario: a scenario both trees
///     hold, whose own hash has not moved, while the hash of its proving tests has. Each becomes a
///     blocking proof-hash-drift finding on the scenario record. It also finds a scenario whose
///     expectations changed beside implementation code with no Intent or decision record change
///     in the same diff, and reports each one as a scenario-expectation-drift finding.
/// </summary>
/// <follows>litespec/core/agent#protect-proofs-from-implementation-edits</follows>
static class ProofChanges
{
    /// <summary>Finds every scenario whose proving test changed since the base while the scenario did not, and every scenario whose expectations changed beside implementation code with no Intent or decision change.</summary>
    /// <param name="baseModel">The base model, whose proving tests are hashed as they stood at the base.</param>
    /// <param name="headModel">The head model, whose proving tests are hashed as they now stand.</param>
    /// <returns>The proof-hash-drift and scenario-expectation-drift findings, ordered by scenario id.</returns>
    public static IReadOnlyList<Finding> Find(ProjectModel baseModel, ProjectModel headModel)
    {
        var findings = new List<Finding>();
        var implementationChanged = ImplementationChanged(baseModel, headModel);
        var intentChanged = ChangedAny(baseModel, headModel, IsIntentRecord);

        var scenarios = baseModel.Records
            .Where(record => record.Type == RecordTypes.Scenario && !record.Derived)
            .Select(record => record.Id)
            .OrderBy(id => id, StringComparer.Ordinal);

        foreach (var id in scenarios)
        {
            if (!baseModel.ById.TryGetValue(id, out var before)
                || !headModel.ById.TryGetValue(id, out var after)
                || before.Type != RecordTypes.Scenario
                || after.Type != RecordTypes.Scenario
                || before.Derived
                || after.Derived)
            {
                continue;
            }

            // A scenario held still whose proving test changed is reported: the proof moved alone.
            if (RecordSemanticHash.Of(before) == RecordSemanticHash.Of(after))
            {
                var baseProof = ProofHashOf(baseModel, id);

                if (baseProof.Length > 0 && ProofHashOf(headModel, id) != baseProof)
                {
                    findings.Add(new Finding(
                        "proof-hash-drift",
                        $"Proving test of scenario '{id}' changed without the scenario.",
                        after.File,
                        after.Line,
                        id));
                }

                continue;
            }

            // A scenario whose expectations moved beside implementation code, with no Intent or
            // decision record moving with it, reports scenario-expectation-drift.
            if (implementationChanged && !intentChanged)
            {
                findings.Add(new Finding(
                    "scenario-expectation-drift",
                    $"Scenario '{id}' expectations changed with implementation code and no Intent or decision record changed.",
                    after.File,
                    after.Line,
                    id));
            }
        }

        return findings;
    }

    /// <summary>
    ///     The hash of a scenario's proving tests: each test's transitive hash in test name order, so
    ///     weakening a helper the test reaches moves the hash as surely as editing the test method
    ///     itself. A test with no transitive hash falls back to its method hash. A scenario with no
    ///     confirmed proving test hashes as empty.
    /// </summary>
    /// <param name="model">The built project model holding the proves links and tests.</param>
    /// <param name="scenario">The scenario id whose proving tests are hashed.</param>
    /// <returns>The sixteen-hex-character hash, or empty when no test proves the scenario.</returns>
    static string ProofHashOf(ProjectModel model, string scenario)
    {
        var tests = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var link in model.Proves.Where(link => link.Claim == scenario && link.Confirmed))
        {
            foreach (var test in model.Tests.Where(test => test.Name == link.Scenario))
            {
                tests[test.Name] = test.TransitiveHash.Length > 0 ? test.TransitiveHash : test.MethodHash;
            }
        }

        if (tests.Count == 0)
        {
            return string.Empty;
        }

        var hasher = new Sha256();

        foreach (var (name, hash) in tests)
        {
            hasher.Append(Encoding.UTF8.GetBytes(name + "\n" + hash + "\n"));
        }

        return Convert.ToHexString(hasher.Finish()).ToLowerInvariant()[..16];
    }

    /// <summary>
    ///     Whether implementation code changed between the two models: a backend source file differs,
    ///     the code facts the backend read differs, or a written Behavior or Implementation record
    ///     other than a scenario differs. The scenario whose expectations moved never counts itself.
    /// </summary>
    /// <param name="baseModel">The base model.</param>
    /// <param name="headModel">The head model.</param>
    /// <returns>True when any implementation-side fact of the head differs from the base.</returns>
    static bool ImplementationChanged(ProjectModel baseModel, ProjectModel headModel) =>
        SourceChanged(baseModel, headModel)
        || CodeFactsChanged(baseModel, headModel)
        || ChangedAny(baseModel, headModel, record =>
            record.Type != RecordTypes.Scenario && IsImplementationRecord(record));

    /// <summary>Whether a record is a written Behavior or Implementation record by its layer.</summary>
    /// <param name="record">The record to test.</param>
    /// <returns>True when the record's layer is Behavior or Implementation.</returns>
    static bool IsImplementationRecord(Record record) =>
        RecordTypes.LayerByType.TryGetValue(record.Type, out var layer)
        && layer is "behavior" or "implementation";

    /// <summary>Whether a record is an Intent record whose change excuses a scenario expectation change: a requirement, a constraint, a decision or the product.</summary>
    /// <param name="record">The record to test.</param>
    /// <returns>True when the record is a requirement, a constraint, a decision or the product.</returns>
    static bool IsIntentRecord(Record record) =>
        record.Type is RecordTypes.Requirement or RecordTypes.Constraint or RecordTypes.Decision or RecordTypes.Product;

    /// <summary>Whether any written record the predicate selects was added, removed or semantically changed between the two models.</summary>
    /// <param name="baseModel">The base model.</param>
    /// <param name="headModel">The head model.</param>
    /// <param name="include">Selects the records to compare; derived records never count.</param>
    /// <returns>True when a selected record differs between the models.</returns>
    static bool ChangedAny(ProjectModel baseModel, ProjectModel headModel, Func<Record, bool> include)
    {
        var before = Indexed(baseModel, include);
        var after = Indexed(headModel, include);

        foreach (var (id, record) in before)
        {
            if (!after.TryGetValue(id, out var headRecord)
                || RecordSemanticHash.Of(record) != RecordSemanticHash.Of(headRecord))
            {
                return true;
            }
        }

        return after.Keys.Any(id => !before.ContainsKey(id));
    }

    /// <summary>The selected written records of a model, by id.</summary>
    /// <param name="model">The model to index.</param>
    /// <param name="include">Selects the records to index; derived records never count.</param>
    /// <returns>The selected records by id.</returns>
    static Dictionary<string, Record> Indexed(ProjectModel model, Func<Record, bool> include)
    {
        var indexed = new Dictionary<string, Record>(StringComparer.Ordinal);

        foreach (var record in model.ById.Values)
        {
            if (!record.Derived && include(record))
            {
                indexed[record.Id] = record;
            }
        }

        return indexed;
    }

    /// <summary>Whether a backend source file was added, removed or changed between the two models, compared by path relative to each model's root.</summary>
    /// <param name="baseModel">The base model.</param>
    /// <param name="headModel">The head model.</param>
    /// <returns>True when the two models' backend source files differ.</returns>
    static bool SourceChanged(ProjectModel baseModel, ProjectModel headModel)
    {
        var before = SourceHashes(baseModel);
        var after = SourceHashes(headModel);

        if (before.Count != after.Count)
        {
            return true;
        }

        foreach (var (file, hash) in before)
        {
            if (!after.TryGetValue(file, out var headHash) || headHash != hash)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The hash of each backend source file's text, keyed by path relative to the model root, with line endings normalised.</summary>
    /// <param name="model">The model whose backend source trees are hashed.</param>
    /// <returns>The sixteen-hex-character hash of each source file, by relative path.</returns>
    static Dictionary<string, string> SourceHashes(ProjectModel model)
    {
        var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees)
        {
            var text = tree.GetText().ToString()
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n');
            var hash = Sha256.Hash(Encoding.UTF8.GetBytes(text));

            hashes[RelativePath(model, file)] = Convert.ToHexString(hash).ToLowerInvariant()[..16];
        }

        return hashes;
    }

    /// <summary>Whether the code facts the backend read differ between the two models, apart from line numbers and the roots the models were built from.</summary>
    /// <param name="baseModel">The base model.</param>
    /// <param name="headModel">The head model.</param>
    /// <returns>True when the two models' code facts differ.</returns>
    static bool CodeFactsChanged(ProjectModel baseModel, ProjectModel headModel) =>
        !string.Equals(CodeFingerprint(baseModel), CodeFingerprint(headModel), StringComparison.Ordinal);

    /// <summary>A fingerprint of a model's code facts: marked elements, refusal literals and handlers, sorted, with file paths relative to the model root.</summary>
    /// <param name="model">The model whose code facts are fingerprinted.</param>
    /// <returns>The sorted fact lines joined by a newline.</returns>
    static string CodeFingerprint(ProjectModel model)
    {
        var lines = new List<string>();

        foreach (var element in model.Code.Elements)
        {
            var marks = string.Join(",", element.Marks.Select(mark => $"{mark.RecordId}:{mark.Style}:{mark.Verb}"));
            lines.Add($"element:{element.Kind}:{element.Class}:{element.Member}:{RelativePath(model, element.File)}:{element.InTests}:{element.RuntimeValue}:{marks}");
        }

        foreach (var literal in model.Code.Literals)
        {
            lines.Add($"literal:{literal.Value}:{literal.Class}:{literal.Declares}:{RelativePath(model, literal.File)}");
        }

        foreach (var handler in model.Code.Handlers)
        {
            lines.Add($"handler:{handler.Module}:{handler.UseCaseId}:{handler.Name}:{handler.Operation}:{handler.Kind}:{handler.MessageType}:{handler.Class}");
        }

        lines.Sort(StringComparer.Ordinal);

        return string.Join("\n", lines);
    }

    /// <summary>The path of a file relative to the root the model was built from, so a base built in a temporary folder compares equal to the head built in the working tree.</summary>
    /// <param name="model">The model the file was read under.</param>
    /// <param name="file">The absolute file path, or empty.</param>
    /// <returns>The relative path, or empty when the file path is empty.</returns>
    static string RelativePath(ProjectModel model, string file) =>
        file.Length == 0 ? file : Path.GetRelativePath(model.Config.Root, file);
}
