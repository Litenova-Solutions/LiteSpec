using LiteSpec.Cli.Design;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Design;

/// <summary>
///     Proves the pre-code design gate: each of the sixteen specification-smell checks passes a clean
///     Claimwick or library specification and reports the dirty one, split candidates name the records
///     past a breadth limit, and the sync readiness projection reports the renderable share. The
///     expected codes, limits and levels come from the frozen design-check contract, not from the
///     implementation under test.
/// </summary>
public sealed class DesignCheckTests
{
    /// <summary>The aggregate identifier the cases write their records against.</summary>
    const string LoanId = "aggregate/lending.loan";

    /// <summary>Builds a model from the configuration at the folder and the records.</summary>
    /// <param name="temp">The temporary consumer folder.</param>
    /// <param name="records">The records the model holds.</param>
    /// <returns>The project model holding the records.</returns>
    static LiteSpec.Cli.Model.ProjectModel Model(TempFolder temp, params Record[] records) =>
        TestModel.Model(ConsumerConfig.Load(temp.Path), records);

    /// <summary>Runs the design review without the sync projection.</summary>
    /// <param name="model">The model to review.</param>
    /// <param name="strict">Whether review-level smells block.</param>
    /// <returns>The review outcome.</returns>
    static DesignChecks.Result Review(LiteSpec.Cli.Model.ProjectModel model, bool strict = false) =>
        DesignChecks.Run(model, new DesignChecks.Options(Strict: strict, IncludeSyncReadiness: false));

    /// <summary>Writes one record file path for the record, under the consumer folder.</summary>
    /// <param name="temp">The temporary consumer folder.</param>
    /// <param name="id">The record identifier.</param>
    /// <returns>The record file path.</returns>
    static string FileOf(TempFolder temp, string id) =>
        Path.Combine(temp.Path, ".litespec", id.Replace('/', '-') + ".yaml");

    /// <summary>One aggregate record with the given JSON fields.</summary>
    /// <param name="temp">The temporary consumer folder.</param>
    /// <param name="id">The aggregate identifier.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The aggregate record.</returns>
    static Record Aggregate(TempFolder temp, string id, string json) =>
        TestModel.Record("aggregate", id, FileOf(temp, id), json);

    /// <summary>One command record with the given JSON fields.</summary>
    /// <param name="temp">The temporary consumer folder.</param>
    /// <param name="id">The use-case identifier.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The command record.</returns>
    static Record Command(TempFolder temp, string id, string json) =>
        TestModel.Record("use-case", id, FileOf(temp, id), json);

    /// <summary>Typed data fields with the given names.</summary>
    /// <param name="count">How many fields to write.</param>
    /// <param name="prefix">The shared name prefix, or empty for numbered names.</param>
    /// <returns>The data JSON array text.</returns>
    static string DataFields(int count, string prefix = "") =>
        "[" + string.Join(",", Enumerable.Range(1, count).Select(index =>
            $"{{\"name\":\"{(prefix.Length > 0 ? prefix + "-" + index : "field-" + index)}\",\"meaning\":\"A field.\",\"classification\":\"internal\",\"type\":\"text\"}}")) + "]";

    /// <summary>Flat text inputs with the given names.</summary>
    /// <param name="names">The input names.</param>
    /// <returns>The inputs JSON array text.</returns>
    static string Inputs(params string[] names) =>
        "[" + string.Join(",", names.Select(name =>
            $"{{\"name\":\"{name}\",\"meaning\":\"An input.\",\"type\":\"text\",\"origin\":\"caller\",\"classification\":\"internal\"}}")) + "]";

    /// <summary>An aggregate whose data fields carry types passes the typing check.</summary>
    [Fact(DisplayName = "Typed aggregate data passes")]
    public void TypedDataPasses()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[{\"name\":\"title\",\"meaning\":\"The title.\",\"classification\":\"internal\",\"type\":\"text\"},"
            + "{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"classification\":\"internal\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\"}]}"));

        Assert.DoesNotContain("aggregate-data-type-missing", Review(model).Findings.Select(finding => finding.Code));
    }

    /// <summary>An aggregate data field without a type, and an id field without identifies, are reported at level G.</summary>
    [Fact(DisplayName = "Untyped aggregate data is reported")]
    public void UntypedDataIsReported()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[{\"name\":\"title\",\"meaning\":\"The title.\",\"classification\":\"internal\"},"
            + "{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"classification\":\"internal\",\"type\":\"id\"}]}"));

        var result = Review(model);
        Assert.Equal(2, result.Findings.Count(finding => finding.Code == "aggregate-data-type-missing"));
        Assert.Equal("G", DesignChecks.EffectiveLevel("aggregate-data-type-missing", model.Config, strict: false));
        Assert.Equal(2, result.BlockingCount);
    }

    /// <summary>Under the project's own implementation practice the data typing smell is review level, not blocking.</summary>
    [Fact(DisplayName = "Untyped data is review level under own implementation")]
    public void UntypedDataIsReviewLevelUnderOwnImplementation()
    {
        using var temp = TestCli.Temp("design");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nlayers:\n  intent: litespec\n  behavior: litespec\n  implementation: own\n");
        var model = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[{\"name\":\"title\",\"meaning\":\"The title.\",\"classification\":\"internal\"}]}"));

        var result = Review(model);
        Assert.Single(result.Findings);
        Assert.Equal("R", DesignChecks.EffectiveLevel("aggregate-data-type-missing", model.Config, strict: false));
        Assert.Equal(0, result.BlockingCount);
    }

    /// <summary>An aggregate at the data field limit passes; one field past it is oversized with a split candidate.</summary>
    [Fact(DisplayName = "Aggregate breadth limit is eighteen data fields")]
    public void AggregateBreadthLimit()
    {
        using var temp = TestCli.Temp("design");
        var atLimit = Model(temp, Aggregate(temp, LoanId, "{\"data\":" + DataFields(18) + "}"));
        Assert.DoesNotContain("aggregate-oversized", Review(atLimit).Findings.Select(finding => finding.Code));

        var over = Model(temp, Aggregate(temp, LoanId, "{\"data\":" + DataFields(19, "shelf") + "}"));
        var result = Review(over);
        var finding = Assert.Single(result.Findings, candidate => candidate.Code == "aggregate-oversized");
        Assert.Contains("19 data fields (limit 18)", finding.Message, StringComparison.Ordinal);
        var split = Assert.Single(result.Candidates, candidate => candidate.Kind == "aggregate-split");
        Assert.Equal(LoanId, split.RecordId);
        Assert.Contains("shelf-1", split.Members);
    }

    /// <summary>Two identity parts and eleven creation transitions each breach the aggregate breadth limit.</summary>
    [Fact(DisplayName = "Identity parts and creation transitions breach breadth")]
    public void IdentityAndCreationBreadth()
    {
        using var temp = TestCli.Temp("design");
        var partsJson = "[" + string.Join(",", Enumerable.Range(1, 2).Select(index =>
            $"{{\"name\":\"part-{index}\",\"identity\":true}}")) + "]";
        var byParts = Model(temp, Aggregate(temp, LoanId, "{\"data\":[],\"parts\":" + partsJson + "}"));
        Assert.Contains(Review(byParts).Findings, finding => finding.Code == "aggregate-oversized"
            && finding.Message.Contains("2 root identity parts (limit 1)", StringComparison.Ordinal));

        var transitionsJson = "[" + string.Join(",", Enumerable.Range(1, 11).Select(index =>
            $"{{\"from\":\"-\",\"to\":\"State{index}\",\"movedBy\":\"use-case/lending.create-{index}\"}}")) + "]";
        var byTransitions = Model(temp, Aggregate(temp, LoanId, "{\"data\":[],\"transitions\":" + transitionsJson + "}"));
        Assert.Contains(Review(byTransitions).Findings, finding => finding.Code == "aggregate-oversized"
            && finding.Message.Contains("11 creation transitions (limit 10)", StringComparison.Ordinal));
    }

    /// <summary>An unreferenced part is orphaned; a part a data field identifies or names is referenced.</summary>
    [Fact(DisplayName = "Orphan aggregate parts are reported")]
    public void OrphanParts()
    {
        using var temp = TestCli.Temp("design");
        var orphan = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[],\"parts\":[{\"name\":\"due-part\"}]}"));
        Assert.Contains(Review(orphan).Findings, finding => finding.Code == "aggregate-part-orphaned"
            && finding.Message.Contains("due-part", StringComparison.Ordinal));

        var identified = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[{\"name\":\"dueId\",\"meaning\":\"The due part.\",\"classification\":\"internal\",\"type\":\"id\",\"identifies\":\"" + LoanId + "#due-part\"}],\"parts\":[{\"name\":\"due-part\"}]}"));
        Assert.DoesNotContain("aggregate-part-orphaned", Review(identified).Findings.Select(finding => finding.Code));

        var named = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[{\"name\":\"due-part\",\"meaning\":\"The due part.\",\"classification\":\"internal\",\"type\":\"text\"}],\"parts\":[{\"name\":\"due-part\"}]}"));
        Assert.DoesNotContain("aggregate-part-orphaned", Review(named).Findings.Select(finding => finding.Code));
    }

    /// <summary>A transition without movedBy, a repeated transition and a writing command without its transition are each incomplete.</summary>
    [Fact(DisplayName = "Incomplete aggregate transitions are reported")]
    public void IncompleteTransitions()
    {
        using var temp = TestCli.Temp("design");
        var missingMover = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[],\"transitions\":[{\"from\":\"Active\",\"to\":\"Returned\",\"guardedBy\":[\"rule/loan.ok\"]}]}"));
        Assert.Contains(Review(missingMover).Findings, finding => finding.Code == "aggregate-transition-incomplete"
            && finding.Message.Contains("omits movedBy", StringComparison.Ordinal));

        var repeated = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[],\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"},{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"}]}"));
        Assert.Contains(Review(repeated).Findings, finding => finding.Code == "aggregate-transition-incomplete"
            && finding.Message.Contains("repeats transition", StringComparison.Ordinal));

        var unwritten = Model(temp,
            Aggregate(temp, LoanId, "{\"data\":[],\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.register-loan\"}]}"),
            Command(temp, "use-case/lending.return-copy", "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\"}"));
        Assert.Contains(Review(unwritten).Findings, finding => finding.Code == "aggregate-transition-incomplete"
            && finding.Message.Contains("use-case/lending.return-copy", StringComparison.Ordinal)
            && finding.Message.Contains("no matching transition", StringComparison.Ordinal));
    }

    /// <summary>A complete lifecycle passes: guarded transitions moved by their writing commands.</summary>
    [Fact(DisplayName = "Complete aggregate transitions pass")]
    public void CompleteTransitionsPass()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp,
            Aggregate(temp, LoanId, "{\"data\":[],\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"},{\"from\":\"Active\",\"to\":\"Returned\",\"movedBy\":\"use-case/lending.return-copy\",\"guardedBy\":[\"rule/loan.is-active\"]}]}"),
            Command(temp, "use-case/lending.borrow-copy", "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\"}"),
            Command(temp, "use-case/lending.return-copy", "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"" + LoanId + "\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));

        var result = Review(model);
        Assert.DoesNotContain("aggregate-transition-incomplete", result.Findings.Select(finding => finding.Code));
        Assert.DoesNotContain("transition-guard-missing", result.Findings.Select(finding => finding.Code));
    }

    /// <summary>A non-creation transition without guardedBy is review level, and blocks only under strict; creation needs no guard.</summary>
    [Fact(DisplayName = "Transition guards are review level unless strict")]
    public void TransitionGuards()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp, Aggregate(temp, LoanId,
            "{\"data\":[],\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"},{\"from\":\"Active\",\"to\":\"Returned\",\"movedBy\":\"use-case/lending.return-copy\"}]}"));

        var relaxed = Review(model);
        var finding = Assert.Single(relaxed.Findings, candidate => candidate.Code == "transition-guard-missing");
        Assert.Contains("Active", finding.Message, StringComparison.Ordinal);
        Assert.Equal("R", DesignChecks.EffectiveLevel(finding.Code, model.Config, strict: false));
        Assert.Equal(0, relaxed.BlockingCount);

        var strict = Review(model, strict: true);
        Assert.Equal("G", DesignChecks.EffectiveLevel(finding.Code, model.Config, strict: true));
        Assert.Equal(1, strict.BlockingCount);
    }

    /// <summary>A command that omits outputs is reported; outputs none and declared outputs pass; a query is not a command.</summary>
    [Fact(DisplayName = "Command outputs must be declared")]
    public void CommandOutputs()
    {
        using var temp = TestCli.Temp("design");
        var omitted = Model(temp, Command(temp, "use-case/lending.return-copy", "{\"kind\":\"command\"}"));
        Assert.Contains(Review(omitted).Findings, finding => finding.Code == "command-output-missing");

        var none = Model(temp, Command(temp, "use-case/lending.return-copy", "{\"kind\":\"command\",\"outputs\":\"none\"}"));
        Assert.DoesNotContain("command-output-missing", Review(none).Findings.Select(finding => finding.Code));

        var declared = Model(temp, Command(temp, "use-case/lending.return-copy",
            "{\"kind\":\"command\",\"outputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\"}]}"));
        Assert.DoesNotContain("command-output-missing", Review(declared).Findings.Select(finding => finding.Code));

        var query = Model(temp, Command(temp, "use-case/lending.list-loans", "{\"kind\":\"query\"}"));
        Assert.DoesNotContain("command-output-missing", Review(query).Findings.Select(finding => finding.Code));
    }

    /// <summary>Thirteen flat inputs and twenty-one computedBy rules breach breadth; object groups and twelve flat inputs pass.</summary>
    [Fact(DisplayName = "Command breadth limits flat inputs and computed rules")]
    public void CommandBreadth()
    {
        using var temp = TestCli.Temp("design");
        var flatNames = Enumerable.Range(1, 13).Select(index => "input" + index).ToArray();
        var wide = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"inputs\":" + Inputs(flatNames) + "}"));
        var wideResult = Review(wide);
        Assert.Contains(wideResult.Findings, finding => finding.Code == "command-inputs-wide"
            && finding.Message.Contains("13 flat top-level inputs (limit 12)", StringComparison.Ordinal));
        var grouping = Assert.Single(wideResult.Candidates, candidate => candidate.Kind == "command-input-grouping");
        Assert.Equal(13, grouping.Members.Count);

        var atLimit = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"inputs\":" + Inputs(flatNames[..12]) + "}"));
        Assert.DoesNotContain("command-inputs-wide", Review(atLimit).Findings.Select(finding => finding.Code));

        var objectInputs = "[" + string.Join(",", Enumerable.Range(1, 13).Select(index =>
            $"{{\"name\":\"group{index}\",\"meaning\":\"A group.\",\"type\":\"object\",\"origin\":\"caller\",\"classification\":\"internal\",\"fields\":[{{\"name\":\"part\",\"type\":\"text\",\"required\":true,\"meaning\":\"A part.\"}}]}}")) + "]";
        var grouped = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"inputs\":" + objectInputs + "}"));
        Assert.DoesNotContain("command-inputs-wide", Review(grouped).Findings.Select(finding => finding.Code));

        var computedIds = "[" + string.Join(",", Enumerable.Range(1, 21).Select(index => $"\"rule/loan.rule-{index}\"")) + "]";
        var computed = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"computedBy\":" + computedIds + "}"));
        Assert.Contains(Review(computed).Findings, finding => finding.Code == "command-inputs-wide"
            && finding.Message.Contains("21 computedBy rules (limit 20)", StringComparison.Ordinal));
    }

    /// <summary>Zero or two unmarked identifying inputs are ambiguous; one, a marked target, or a creation command passes.</summary>
    [Fact(DisplayName = "Command targets must identify one aggregate")]
    public void CommandTargets()
    {
        using var temp = TestCli.Temp("design");
        string Identifying(string name, string role = "") =>
            "{\"name\":\"" + name + "\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"" + LoanId + "\",\"origin\":\"caller\",\"classification\":\"internal\""
            + (role.Length > 0 ? ",\"role\":\"" + role + "\"" : "") + "}";

        var none = Model(temp, Command(temp, "use-case/lending.return-copy",
            "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":" + Inputs("note") + "}"));
        Assert.Contains(Review(none).Findings, finding => finding.Code == "command-target-unresolved"
            && finding.Message.Contains("has 0 identifying inputs", StringComparison.Ordinal));

        var two = Model(temp, Command(temp, "use-case/lending.return-copy",
            "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":[" + Identifying("loanId") + "," + Identifying("copyLoanId") + "]}"));
        Assert.Contains(Review(two).Findings, finding => finding.Code == "command-target-unresolved"
            && finding.Message.Contains("has 2 identifying inputs", StringComparison.Ordinal));

        var marked = Model(temp, Command(temp, "use-case/lending.return-copy",
            "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":[" + Identifying("loanId", "target") + "," + Identifying("copyLoanId") + "]}"));
        Assert.DoesNotContain("command-target-unresolved", Review(marked).Findings.Select(finding => finding.Code));

        var creation = Model(temp,
            Aggregate(temp, LoanId, "{\"data\":[],\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"}]}"),
            Command(temp, "use-case/lending.borrow-copy",
                "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":" + Inputs("note") + "}"));
        Assert.DoesNotContain("command-target-unresolved", Review(creation).Findings.Select(finding => finding.Code));
    }

    /// <summary>Guards without a resolvable input-derived hold key lock globally; a key over a declared input passes.</summary>
    [Fact(DisplayName = "Hold keys must resolve from inputs")]
    public void HoldKeys()
    {
        using var temp = TestCli.Temp("design");
        var unscoped = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"consistency\":{\"mode\":\"atomic\",\"guards\":[\"" + LoanId + "\"]},\"inputs\":[{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        Assert.Contains(Review(unscoped).Findings, finding => finding.Code == "hold-key-unscoped");

        var unknownKey = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"consistency\":{\"mode\":\"atomic\",\"guards\":[\"" + LoanId + "\"],\"holdKey\":\"{unknownId}\"},\"inputs\":[{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        Assert.Contains(Review(unknownKey).Findings, finding => finding.Code == "hold-key-unscoped");

        var scoped = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"consistency\":{\"mode\":\"atomic\",\"guards\":[\"" + LoanId + "\"],\"holdKey\":\"{copyId}\"},\"inputs\":[{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        Assert.DoesNotContain("hold-key-unscoped", Review(scoped).Findings.Select(finding => finding.Code));

        var unguarded = Model(temp, Command(temp, "use-case/lending.borrow-copy", "{\"kind\":\"command\",\"outputs\":\"none\"}"));
        Assert.DoesNotContain("hold-key-unscoped", Review(unguarded).Findings.Select(finding => finding.Code));
    }

    /// <summary>Five inline effects queries breach the design budget at level G; four pass, five async pass.</summary>
    [Fact(DisplayName = "Inline effects queries budget is four")]
    public void InlineQueriesBudget()
    {
        using var temp = TestCli.Temp("design");
        string Effects(int count, string timing) =>
            "[" + string.Join(",", Enumerable.Range(1, count).Select(index =>
                $"{{\"timing\":\"{timing}\",\"queries\":\"use-case/lending.query-{index}\"}}")) + "]";

        var wide = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"effects\":" + Effects(5, "inline") + "}"));
        var wideResult = Review(wide);
        Assert.Contains(wideResult.Findings, finding => finding.Code == "effects-queries-limit"
            && finding.Message.Contains("declares 5 inline effects.queries", StringComparison.Ordinal));
        Assert.Equal("G", DesignChecks.EffectiveLevel("effects-queries-limit", wide.Config, strict: false));

        var atLimit = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"effects\":" + Effects(4, "inline") + "}"));
        Assert.DoesNotContain("effects-queries-limit", Review(atLimit).Findings.Select(finding => finding.Code));

        var asyncWide = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"effects\":" + Effects(5, "async") + "}"));
        Assert.DoesNotContain("effects-queries-limit", Review(asyncWide).Findings.Select(finding => finding.Code));
    }

    /// <summary>A rule statement past six hundred characters is wide at level G in the design gate; at the limit it passes.</summary>
    [Fact(DisplayName = "Rule statements past six hundred characters are wide")]
    public void RuleStatementWidth()
    {
        using var temp = TestCli.Temp("design");
        var wideModel = Model(temp, TestModel.Record("rule", "rule/loan.long-rule", FileOf(temp, "rule/loan.long-rule"),
            "{\"statement\":\"" + new string('a', 601) + "\"}"));
        var wideResult = Review(wideModel);
        Assert.Contains(wideResult.Findings, finding => finding.Code == "rule-statement-wide"
            && finding.Message.Contains("601 characters", StringComparison.Ordinal));
        Assert.Equal("G", DesignChecks.EffectiveLevel("rule-statement-wide", wideModel.Config, strict: false));

        var atLimit = Model(temp, TestModel.Record("rule", "rule/loan.long-rule", FileOf(temp, "rule/loan.long-rule"),
            "{\"statement\":\"" + new string('a', 600) + "\"}"));
        Assert.DoesNotContain("rule-statement-wide", Review(atLimit).Findings.Select(finding => finding.Code));
    }

    /// <summary>An internal module command carrying a file input or an unrelated aggregate smells, and recommends a process.</summary>
    [Fact(DisplayName = "Cross-module payload smells recommend a process")]
    public void CrossModulePayloadSmell()
    {
        using var temp = TestCli.Temp("design");
        var filePayload = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"via\":[\"module/lending\"],\"writes\":[\"" + LoanId + "\"],\"inputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"" + LoanId + "\",\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"coverScan\",\"meaning\":\"The scan.\",\"type\":\"file\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        var fileResult = Review(filePayload);
        var finding = Assert.Single(fileResult.Findings, candidate => candidate.Code == "use-case-payload-foreign");
        Assert.Contains("coverScan", finding.Message, StringComparison.Ordinal);
        Assert.Equal("R", DesignChecks.EffectiveLevel(finding.Code, filePayload.Config, strict: false));
        Assert.Equal("G", DesignChecks.EffectiveLevel(finding.Code, filePayload.Config, strict: true));
        var extraction = Assert.Single(fileResult.Candidates, candidate => candidate.Kind == "process-extraction");
        Assert.Contains("module/lending", extraction.Members);

        var unrelatedPayload = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"via\":[\"module/lending\"],\"writes\":[\"" + LoanId + "\"],\"inputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"" + LoanId + "\",\"origin\":\"caller\",\"classification\":\"internal\"},{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        Assert.Contains(Review(unrelatedPayload).Findings, candidate => candidate.Code == "use-case-payload-foreign"
            && candidate.Message.Contains("copyId", StringComparison.Ordinal));

        var ownPayload = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"via\":[\"module/lending\"],\"writes\":[\"" + LoanId + "\"],\"inputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"" + LoanId + "\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        Assert.DoesNotContain("use-case-payload-foreign", Review(ownPayload).Findings.Select(finding => finding.Code));

        var entryPayload = Model(temp, Command(temp, "use-case/lending.borrow-copy",
            "{\"kind\":\"command\",\"outputs\":\"none\",\"via\":[\"entry-point/library-app\"],\"inputs\":[{\"name\":\"coverScan\",\"meaning\":\"The scan.\",\"type\":\"file\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"));
        Assert.DoesNotContain("use-case-payload-foreign", Review(entryPayload).Findings.Select(finding => finding.Code));
    }

    /// <summary>A circular excludes delegation between features is reported; a one-way exclusion passes.</summary>
    [Fact(DisplayName = "Feature exclusion cycles are reported")]
    public void FeatureExclusionCycles()
    {
        using var temp = TestCli.Temp("design");
        Record Feature(string id, string title, string excludes) =>
            TestModel.Record("feature", id, FileOf(temp, id), "{\"title\":\"" + title + "\",\"excludes\":[\"" + excludes + "\"]}");

        var cyclic = Model(temp,
            Feature("feature/borrowing", "Borrowing", "Borrowing never does Allocations work."),
            Feature("feature/allocations", "Allocations", "Allocations never does Borrowing work."));
        Assert.Contains(Review(cyclic).Findings, finding => finding.Code == "feature-exclusion-invalid"
            && finding.Message.Contains("excludes cycle", StringComparison.Ordinal));

        var oneWay = Model(temp,
            Feature("feature/borrowing", "Borrowing", "Borrowing never does Allocations work."),
            Feature("feature/allocations", "Allocations", "Allocations keeps its own shelves."));
        Assert.DoesNotContain("feature-exclusion-invalid", Review(oneWay).Findings.Select(finding => finding.Code));
    }

    /// <summary>A system actor in intent models technical infrastructure as a business actor; a person actor passes.</summary>
    [Fact(DisplayName = "System actors are reported")]
    public void SystemActors()
    {
        using var temp = TestCli.Temp("design");
        var system = Model(temp, TestModel.Record("actor", "actor/text-gateway", FileOf(temp, "actor/text-gateway"), "{\"kind\":\"system\"}"));
        Assert.Contains(Review(system).Findings, finding => finding.Code == "feature-exclusion-invalid"
            && finding.Message.Contains("actor/text-gateway", StringComparison.Ordinal));

        var person = Model(temp, TestModel.Record("actor", "actor/librarian", FileOf(temp, "actor/librarian"), "{\"kind\":\"person\"}"));
        Assert.DoesNotContain("feature-exclusion-invalid", Review(person).Findings.Select(finding => finding.Code));
    }

    /// <summary>Each custom screen choice needs its own because justification; a generated choice needs none.</summary>
    [Fact(DisplayName = "Custom screens need their because justification")]
    public void ScreenCustomJustification()
    {
        using var temp = TestCli.Temp("design");
        Record Screen(string id, string json) => TestModel.Record("screen", id, FileOf(temp, id), json);

        var unjustified = Model(temp, Screen("screen/library-app.loans",
            "{\"archetype\":\"list\",\"shell\":\"custom\",\"offers\":[],\"states\":[{\"name\":\"error\",\"shows\":\"The error.\"},{\"name\":\"empty\",\"shows\":\"The empty.\"},{\"name\":\"loading\",\"shows\":\"The loading.\"}]}"));
        Assert.Contains(Review(unjustified).Findings, finding => finding.Code == "screen-custom-bare"
            && finding.Message.Contains("shellBecause", StringComparison.Ordinal));

        var customArchetype = Model(temp, Screen("screen/library-app.loans",
            "{\"archetype\":\"custom\",\"forms\":\"custom\",\"offers\":[],\"states\":[{\"name\":\"error\",\"shows\":\"The error.\"},{\"name\":\"empty\",\"shows\":\"The empty.\"},{\"name\":\"loading\",\"shows\":\"The loading.\"}]}"));
        var archetypeFindings = Review(customArchetype).Findings.Where(finding => finding.Code == "screen-custom-bare").ToArray();
        Assert.Equal(2, archetypeFindings.Length);
        Assert.Contains(archetypeFindings, finding => finding.Message.Contains("archetypeBecause", StringComparison.Ordinal));
        Assert.Contains(archetypeFindings, finding => finding.Message.Contains("formsBecause", StringComparison.Ordinal));

        var justified = Model(temp, Screen("screen/library-app.loans",
            "{\"archetype\":\"custom\",\"archetypeBecause\":\"The desk board has no named template.\",\"shell\":\"custom\",\"shellBecause\":\"The board owns its frame.\",\"forms\":\"custom\",\"formsBecause\":\"The board posts scans by hand.\",\"offers\":[],\"states\":[{\"name\":\"error\",\"shows\":\"The error.\"},{\"name\":\"empty\",\"shows\":\"The empty.\"},{\"name\":\"loading\",\"shows\":\"The loading.\"}]}"));
        Assert.DoesNotContain("screen-custom-bare", Review(justified).Findings.Select(finding => finding.Code));
    }

    /// <summary>Six offered use cases or a missing display state makes a screen wide; five with all states pass, and home is exempt.</summary>
    [Fact(DisplayName = "Wide screens offer too much or lack states")]
    public void ScreenOffersWide()
    {
        using var temp = TestCli.Temp("design");
        string States(params string[] names) =>
            "[" + string.Join(",", names.Select(name => $"{{\"name\":\"{name}\",\"shows\":\"The {name}.\"}}")) + "]";
        string Offers(int count) =>
            "[" + string.Join(",", Enumerable.Range(1, count).Select(index => $"\"use-case/lending.action-{index}\"")) + "]";
        Record Screen(string id, string json) => TestModel.Record("screen", id, FileOf(temp, id), json);

        var wideOffers = Model(temp, Screen("screen/library-app.loans",
            "{\"archetype\":\"list\",\"offers\":" + Offers(6) + ",\"states\":" + States("error", "empty", "loading") + "}"));
        Assert.Contains(Review(wideOffers).Findings, finding => finding.Code == "screen-offers-wide"
            && finding.Message.Contains("6 offered use cases (limit 5)", StringComparison.Ordinal));

        var missingStates = Model(temp, Screen("screen/library-app.loan",
            "{\"archetype\":\"detail\",\"offers\":" + Offers(1) + ",\"states\":" + States("loading") + "}"));
        Assert.Contains(Review(missingStates).Findings, finding => finding.Code == "screen-offers-wide"
            && finding.Message.Contains("missing display states [error, empty]", StringComparison.Ordinal));

        var atLimit = Model(temp, Screen("screen/library-app.loans",
            "{\"archetype\":\"list\",\"offers\":" + Offers(5) + ",\"states\":" + States("error", "empty", "loading") + "}"));
        Assert.DoesNotContain("screen-offers-wide", Review(atLimit).Findings.Select(finding => finding.Code));

        var home = Model(temp, Screen("screen/library-app.home",
            "{\"archetype\":\"home\",\"offers\":" + Offers(8) + "}"));
        Assert.DoesNotContain("screen-offers-wide", Review(home).Findings.Select(finding => finding.Code));
    }

    /// <summary>With no configured sync target the projection is fully renderable and reports no blocker.</summary>
    [Fact(DisplayName = "Sync readiness is full with no targets")]
    public void SyncReadinessWithoutTargets()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp, Aggregate(temp, LoanId, "{\"data\":[]}"));
        var result = DesignChecks.Run(model, new DesignChecks.Options(IncludeSyncReadiness: true));

        Assert.DoesNotContain("sync-target-unproduced", result.Findings.Select(finding => finding.Code));
        Assert.Equal(100, result.Readiness.OverallPercent);
        Assert.Equal(0, result.Readiness.Total);
        Assert.Empty(result.Readiness.Kinds);
    }

    /// <summary>An unknown sync target kind cannot render: zero percent for its kind, review level unless strict.</summary>
    [Fact(DisplayName = "Unrenderable sync targets are reported per kind")]
    public void SyncReadinessWithBogusTarget()
    {
        using var temp = TestCli.Temp("design");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nsync:\n- kind: bogus-kind\n  stack: dotnet\n  path: src\n  namespace: Fixture\n");
        var model = Model(temp, Aggregate(temp, LoanId, "{\"data\":[]}"));

        var relaxed = DesignChecks.Run(model, new DesignChecks.Options(IncludeSyncReadiness: true));
        Assert.Contains(relaxed.Findings, finding => finding.Code == "sync-target-unproduced");
        Assert.Equal(0, relaxed.Readiness.OverallPercent);
        var kind = Assert.Single(relaxed.Readiness.Kinds);
        Assert.Equal("bogus-kind", kind.Kind);
        Assert.Equal(0, kind.Percent);
        Assert.Equal(1, kind.Total);
        Assert.Equal("R", DesignChecks.EffectiveLevel("sync-target-unproduced", model.Config, strict: false));

        var strict = DesignChecks.Run(model, new DesignChecks.Options(Strict: true, IncludeSyncReadiness: true));
        Assert.Equal("G", DesignChecks.EffectiveLevel("sync-target-unproduced", model.Config, strict: true));
        Assert.True(strict.BlockingCount > 0);
    }

    /// <summary>A live waiver over the oversized code on the aggregate covers the finding instead of reporting it.</summary>
    [Fact(DisplayName = "Waived breadth findings are covered")]
    public void WaivedFindingsAreCovered()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp,
            Aggregate(temp, LoanId, "{\"data\":" + DataFields(19) + "}"),
            TestModel.Record("waiver", "waiver/huge-loan", FileOf(temp, "waiver/huge-loan"),
                "{\"waives\":[\"aggregate-oversized\"],\"appliesTo\":[\"" + LoanId + "\"]}"));

        var result = Review(model);
        Assert.DoesNotContain("aggregate-oversized", result.Findings.Select(finding => finding.Code));
        Assert.Contains(result.Covered, finding => finding.Code == "aggregate-oversized");
    }

    /// <summary>A clean Claimwick-shaped specification reports no finding and recommends no split.</summary>
    [Fact(DisplayName = "A clean specification passes every check")]
    public void CleanSpecificationPasses()
    {
        using var temp = TestCli.Temp("design");
        var model = Model(temp,
            Aggregate(temp, LoanId,
                "{\"data\":[{\"name\":\"borrower\",\"meaning\":\"The borrower.\",\"classification\":\"personal\",\"type\":\"text\"}],\"transitions\":[{\"from\":\"-\",\"to\":\"Active\",\"movedBy\":\"use-case/lending.borrow-copy\"},{\"from\":\"Active\",\"to\":\"Returned\",\"movedBy\":\"use-case/lending.return-copy\",\"guardedBy\":[\"rule/loan.is-active\"]}]}"),
            Command(temp, "use-case/lending.borrow-copy",
                "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":[{\"name\":\"copyId\",\"meaning\":\"The copy.\",\"type\":\"id\",\"identifies\":\"aggregate/lending.copy\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"),
            Command(temp, "use-case/lending.return-copy",
                "{\"kind\":\"command\",\"writes\":[\"" + LoanId + "\"],\"outputs\":\"none\",\"inputs\":[{\"name\":\"loanId\",\"meaning\":\"The loan.\",\"type\":\"id\",\"identifies\":\"" + LoanId + "\",\"origin\":\"caller\",\"classification\":\"internal\"}]}"),
            TestModel.Record("rule", "rule/loan.is-active", FileOf(temp, "rule/loan.is-active"), "{\"statement\":\"A loan returns only while active.\"}"),
            TestModel.Record("screen", "screen/library-app.loans", FileOf(temp, "screen/library-app.loans"),
                "{\"archetype\":\"list\",\"shell\":\"generated\",\"offers\":[\"use-case/lending.borrow-copy\"],\"states\":[{\"name\":\"error\",\"shows\":\"The error.\"},{\"name\":\"empty\",\"shows\":\"The empty.\"},{\"name\":\"loading\",\"shows\":\"The loading.\"}]}"));

        var result = Review(model);
        Assert.Empty(result.Findings);
        Assert.Empty(result.Candidates);
    }
}
