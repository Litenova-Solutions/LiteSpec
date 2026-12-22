using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the precision contracts of the use-case messages, pipeline definitions, and domain exceptions renderers: every aggregate refusal emits its sealed exception, hand-written part and dispatch files record suppressed audit entries, an identity input marks its message, a self scope derives the self permission policy, a partial hold definition yields only under bypass, and the audit declaration omits the category and target kind a consumer type does not expose.</summary>
public sealed class MessagesDefsExceptionsPrecisionTests
{
    /// <summary>An aggregate refusal declared only in its refusal set, cited by no rule, still emits its sealed exception in the aggregate Exceptions folder, marked with its refusal identifier.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void AggregateRefusalDeclaredOnlyInRefusalSetEmitsSealedException()
    {
        using var temp = TestCli.Temp("sync-exceptions-refusal-only");
        WriteProject(temp.Path);
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.RefusalSets.Add(new RefusalEntry("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"));

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "domain-exceptions"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("Lending", "Domain", "Loans", "Exceptions", "LoanNotActiveDomainException.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("internal sealed class LoanNotActiveDomainException : DomainException", file.Content);
        Assert.Contains("/// <implements>refusal/lending.loan-not-active</implements>", file.Content);
        Assert.Contains("public override string Code => \"lending.loan-not-active\";", file.Content);
        Assert.Contains("namespace Library.Lending.Domain.Loans.Exceptions;", file.Content);
    }

    /// <summary>A refusal a rule cites keeps the rule mark when its refusal set also declares it: one shell per refusal code, never two.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void RuleCitedRefusalKeepsItsRuleMarkAndEmitsOneShell()
    {
        using var temp = TestCli.Temp("sync-exceptions-refusal-only-rule");
        WriteProject(temp.Path);
        var model = Model(
            temp.Path,
            [RuleRecord(temp.Path, "rule/loan.returned-while-active", """{"refusal": "refusal/lending.loan-not-active"}""")],
            [new RefusalEntry("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans")]);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "domain-exceptions"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("/// <implements>rule/loan.returned-while-active</implements>", file.Content);
        Assert.DoesNotContain("<implements>refusal/lending.loan-not-active</implements>", file.Content, StringComparison.Ordinal);
    }

    /// <summary>A parameterized refusal declared only in its refusal set emits a typed parameterized constructor with one property per declared parameter and no parameterless constructor.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void ParameterizedRefusalDeclaredOnlyInRefusalSetEmitsTypedConstructor()
    {
        using var temp = TestCli.Temp("sync-exceptions-refusal-only-parameterized");
        WriteProject(temp.Path);
        var entry = new RefusalEntry(
            "lending",
            "lending.loan-not-active",
            "The loan {loanId} was refused: {reason}.",
            "refusals.yaml",
            "loans")
        {
            Parameters =
            [
                new RefusalParameter("loanId", "The loan identifier.", Type: "integer"),
                new RefusalParameter("reason", "Why the loan was refused."),
            ],
        };
        var model = Model(temp.Path, [], [entry]);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "domain-exceptions"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.EndsWith("LoanNotActiveDomainException.generated.cs", file.AbsolutePath);
        Assert.Contains("public LoanNotActiveDomainException(int loanId, string reason)", file.Content);
        Assert.Contains(": base(\"The loan \" + loanId + \" was refused: \" + reason + \".\")", file.Content);
        Assert.Contains("this.LoanId = loanId;", file.Content);
        Assert.Contains("this.Reason = reason;", file.Content);
        Assert.Contains("public int LoanId { get; init; }", file.Content);
        Assert.Contains("public string Reason { get; init; }", file.Content);
        Assert.DoesNotContain("public LoanNotActiveDomainException()", file.Content, StringComparison.Ordinal);
    }

    /// <summary>A hand-written part file and a hand-written dispatch file each suppress their generated file and record one suppressed audit entry naming the suppressor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanRecordsSuppressedForHandWrittenPartAndDispatchFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyMessage(temp.Path);
        var record = UseCaseRecord(
            temp.Path,
            "use-case/lending.borrow-copy",
            """{"title": "Borrow copy", "kind": "command", "via": ["module/reporting"], "inputs": [{"name": "copyId", "meaning": "The copy the reader borrows.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "address", "meaning": "The delivery address.", "type": "object", "required": true, "fields": [{"name": "street", "meaning": "The street.", "type": "text", "required": true}]}], "outputs": "none"}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record);

        var baseline = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages"));
        Assert.Empty(baseline.Errors);
        var partFile = Assert.Single(baseline.Files, file => file.AbsolutePath.Contains("Address", StringComparison.Ordinal));
        var dispatchFile = Assert.Single(baseline.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandDispatch.generated.cs", StringComparison.Ordinal));

        var handPartPath = HandWrittenPathOf(partFile.AbsolutePath);
        var handDispatchPath = HandWrittenPathOf(dispatchFile.AbsolutePath);
        Directory.CreateDirectory(Path.GetDirectoryName(handPartPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(handDispatchPath)!);
        File.WriteAllText(handPartPath, "namespace Library.Lending.Contracts.Loans.BorrowCopy.Inputs;\n");
        File.WriteAllText(handDispatchPath, "namespace Library.Lending.Contracts.Loans.BorrowCopy.Inputs;\n");

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath == partFile.AbsolutePath);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath == dispatchFile.AbsolutePath);

        var partEntry = Assert.Single(audit, entry => entry.Status == "suppressed"
            && entry.TargetPath.EndsWith(Path.GetFileName(partFile.AbsolutePath), StringComparison.Ordinal));
        Assert.Equal("use-case-messages", partEntry.Kind);
        Assert.Equal("use-case/lending.borrow-copy", partEntry.RecordId);
        Assert.EndsWith(Path.GetFileName(handPartPath), partEntry.SuppressorPath!.Replace('\\', '/'));

        var dispatchEntry = Assert.Single(audit, entry => entry.Status == "suppressed"
            && entry.TargetPath.EndsWith("BorrowCopyCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Equal("use-case-messages", dispatchEntry.Kind);
        Assert.Equal("use-case/lending.borrow-copy", dispatchEntry.RecordId);
        Assert.EndsWith("BorrowCopyCommandDispatch.cs", dispatchEntry.SuppressorPath!.Replace('\\', '/'));
    }

    /// <summary>A use case whose access names its verified-claim identity input renders the acting-account marker of its kind; a verified-claim input with no stated identity input renders no marker.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanMarksMessageWithActingAccountMarkerFromIdentityInput()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyMessage(temp.Path);
        File.Delete(Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "ExtendLoan", "Inputs", "ExtendLoanCommand.cs"));
        var marked = UseCaseRecord(
            temp.Path,
            "use-case/lending.borrow-copy",
            """{"title": "Borrow copy", "kind": "command", "access": {"grant": "signed-in", "tenant": "own", "scope": "self", "identityInput": "employee"}, "inputs": [{"name": "copyId", "meaning": "The copy the reader borrows.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "employee", "meaning": "The employee the copy is borrowed for.", "type": "id", "identifies": "actor/employee", "required": true, "origin": "verified-claim", "verifiedBy": "entry-point/web"}], "outputs": "none"}""");
        var unmarked = TestModel.Record(
            "use-case",
            "use-case/lending.extend-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "extend-loan", "extend-loan.yaml"),
            """{"title": "Extend loan", "kind": "command", "inputs": [{"name": "loanId", "meaning": "The loan to extend.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller"}, {"name": "employee", "meaning": "The employee acting.", "type": "id", "identifies": "actor/employee", "required": true, "origin": "verified-claim", "verifiedBy": "entry-point/web"}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), marked, unmarked);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages"));

        Assert.Empty(plan.Errors);
        var markedMessage = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.Contains("ICommand<BorrowCopyCommandResult>, IActingAccountCommand", markedMessage.Content);
        Assert.Contains("EmployeeId Employee", markedMessage.Content);
        var unmarkedMessage = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ExtendLoanCommand.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain("IActingAccount", unmarkedMessage.Content, StringComparison.Ordinal);
    }

    /// <summary>A permission grant scoped to the caller by scope self with an identity input derives the self permission policy, as a self permission grant does; without the scope or without the identity input it derives the plain permission policy.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SelfScopeWithIdentityInputDerivesSelfPermissionPolicy()
    {
        var selfScoped = AuthorizationOf("""{"title": "List expenses", "kind": "query", "access": {"grant": "permission/read-expenses", "tenant": "own", "scope": "self", "identityInput": "employee"}, "inputs": [{"name": "employee", "meaning": "The caller.", "type": "id", "identifies": "actor/employee", "origin": "verified-claim"}]}""");
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.SelfPermission(\"read-expenses\"))", selfScoped);

        var selfGrant = AuthorizationOf("""{"title": "List expenses", "kind": "query", "access": {"grant": "self(permission/read-expenses)", "tenant": "own"}, "inputs": [{"name": "employee", "meaning": "The caller.", "type": "id"}]}""");
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.SelfPermission(\"read-expenses\"))", selfGrant);

        var plain = AuthorizationOf("""{"title": "List expenses", "kind": "query", "access": {"grant": "permission/read-expenses", "tenant": "own"}, "inputs": [{"name": "employee", "meaning": "The caller.", "type": "id"}]}""");
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"read-expenses\"))", plain);
        Assert.DoesNotContain("SelfPermission", plain, StringComparison.Ordinal);

        var scopeWithoutIdentity = AuthorizationOf("""{"title": "List expenses", "kind": "query", "access": {"grant": "permission/read-expenses", "tenant": "own", "scope": "self"}, "inputs": [{"name": "employee", "meaning": "The caller.", "type": "id"}]}""");
        Assert.Contains("AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"read-expenses\"))", scopeWithoutIdentity);
        Assert.DoesNotContain("SelfPermission", scopeWithoutIdentity, StringComparison.Ordinal);
    }

    /// <summary>A hand-written partial hold definition suppresses the sealed generated hold definition and records a suppressed audit entry, while suppression bypass renders the hold definition with no suppressed entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialHoldDefinitionSuppressesWithoutBypassAndRendersWithBypass()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = UseCaseRecord(
            temp.Path,
            "use-case/lending.borrow-copy",
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "inputs": [{"name": "copyId", "meaning": "The copy.", "type": "id"}], "consistency": {"mode": "atomic", "guards": ["aggregate/lending.loan"], "holdKey": "{copyId}"}}""");
        var definitions = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Definitions");
        if (Directory.Exists(definitions))
        {
            Directory.Delete(definitions, true);
        }

        Directory.CreateDirectory(definitions);
        File.WriteAllText(
            Path.Combine(definitions, "BorrowCopyCommandHoldDefinition.Custom.cs"),
            """
            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Definitions;

            internal sealed partial class BorrowCopyCommandHoldDefinition
            {
                private static string HoldKeyOf(BorrowCopyCommand command) => $"custom:{command.CopyId}";
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record);
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions", AuditSink: audit));

        Assert.Empty(suppressed.Errors);
        Assert.DoesNotContain(suppressed.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandHoldDefinition.generated.cs", StringComparison.Ordinal));
        var entry = Assert.Single(audit, candidate => candidate.Status == "suppressed"
            && candidate.RecordId == "use-case/lending.borrow-copy"
            && candidate.TargetPath.EndsWith("BorrowCopyCommandHoldDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Equal("partial-type", entry.Trigger);
        Assert.EndsWith("BorrowCopyCommandHoldDefinition.Custom.cs", entry.SuppressorPath!.Replace('\\', '/'));

        var bypassAudit = new List<SyncPlan.SyncAuditEntry>();
        var bypassed = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions", BypassSuppression: true, AuditSink: bypassAudit));

        Assert.Empty(bypassed.Errors);
        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandHoldDefinition.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(bypassAudit, candidate => candidate.Status == "suppressed" && candidate.RecordId == "use-case/lending.borrow-copy");
    }

    /// <summary>An audit declaration whose consumer type exposes no category or target kind member omits both stated values; with no consumer type in the model, the stated category and target kind render as before.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void AuditDefinitionOmitsCategoryAndTargetKindTheConsumerTypeLacks()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = UseCaseRecord(
            temp.Path,
            "use-case/lending.borrow-copy",
            """{"title": "Borrow Copy", "kind": "command", "access": {"grant": "permission/borrow-copy", "tenant": "own"}, "audit": {"category": "monetary-action", "targetKind": "expense"}, "inputs": [{"name": "copyId", "meaning": "The copy.", "type": "id"}]}""");

        var limitedModel = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record);
        limitedModel.SourceTrees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal)
        {
            [Path.Combine(temp.Path, "AuditDeclaration.cs")] = CSharpSyntaxTree.ParseText(
                """
                namespace Library.Platform.Audit;

                /// <summary>The audit declaration a limited consumer exposes.</summary>
                public sealed class AuditDeclaration
                {
                    /// <summary>The audited action.</summary>
                    public string Action { get; init; } = "";
                }
                """,
                cancellationToken: TestContext.Current.CancellationToken),
        };

        var limited = SyncPlan.Build(limitedModel, new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions"));
        Assert.Empty(limited.Errors);
        var limitedAudit = Assert.Single(limited.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandAuditDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("AuditDeclaration.Audited(\"use-case/lending.borrow-copy\")", limitedAudit.Content);
        Assert.DoesNotContain("monetary-action", limitedAudit.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("expense", limitedAudit.Content, StringComparison.Ordinal);

        var fullModel = TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record);
        var full = SyncPlan.Build(fullModel, new SyncPlan.SyncBuildOptions(FilterKind: "pipeline-definitions"));
        Assert.Empty(full.Errors);
        var fullAudit = Assert.Single(full.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandAuditDefinition.generated.cs", StringComparison.Ordinal));
        Assert.Contains("AuditDeclaration.Audited(\"use-case/lending.borrow-copy\", \"monetary-action\", \"expense\")", fullAudit.Content);
    }

    /// <summary>Renders the authorization definition of one list-expenses query record under the spending module namespaces.</summary>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The rendered authorization definition text.</returns>
    private static string AuthorizationOf(string json)
    {
        using var temp = TestCli.Temp("sync-pipeline-self-scope");
        var record = TestModel.Record(
            "use-case",
            "use-case/spending.list-expenses",
            Path.Combine(temp.Path, "list-expenses.yaml"),
            json);
        var text = PipelineDefinitionsRenderer.RenderConcernDotnet(
            record,
            "ListExpensesQuery",
            "Authorization",
            "Library.Spending.Application.UseCases.Module.ListExpenses.Definitions",
            "Library.Spending.Application.UseCases.Module.ListExpenses.Inputs");
        Assert.NotNull(text);
        return text!;
    }

    /// <summary>The hand-written path of one generated file: its path with the generated suffix removed.</summary>
    /// <param name="generatedPath">The absolute generated file path.</param>
    /// <returns>The absolute hand-written file path beside it.</returns>
    private static string HandWrittenPathOf(string generatedPath) =>
        generatedPath.EndsWith(".generated.cs", StringComparison.Ordinal)
            ? generatedPath[..^".generated.cs".Length] + ".cs"
            : generatedPath;

    /// <summary>Deletes the hand-written BorrowCopy command the small fixture holds at the canonical Inputs folder, so the plan renders the generated message instead of suppressing it.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteHandWrittenBorrowCopyMessage(string root) =>
        File.Delete(
            Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs"));

    /// <summary>One use case record of the given identifier under the loans aggregate folder path, holding the JSON fields as written.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="id">The use case identifier.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The use case record.</returns>
    private static Record UseCaseRecord(string root, string id, string json) =>
        TestModel.Record(
            "use-case",
            id,
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
            json);

    /// <summary>The loans aggregate record of the model, at its fixture file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan"}""");

    /// <summary>A rule record with the given JSON fields.</summary>
    /// <param name="root">The folder the record file sits in.</param>
    /// <param name="id">The rule identifier.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The rule record the file reader yields.</returns>
    private static Record RuleRecord(string root, string id, string json) =>
        TestModel.Record("rule", id, Path.Combine(root, "rule.yaml"), json);

    /// <summary>A model holding the records and refusal entries over a config rooted at the folder.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="records">The records.</param>
    /// <param name="entries">The refusal entries.</param>
    /// <returns>The project model.</returns>
    private static ProjectModel Model(string root, IReadOnlyList<Record> records, IReadOnlyList<RefusalEntry> entries)
    {
        var model = TestModel.Model(TestModel.Config(root), [.. records]);
        model.RefusalSets.AddRange(entries);
        return model;
    }

    /// <summary>Writes a minimal v2 project file rooted at the folder.</summary>
    /// <param name="root">The folder the project root.</param>
    private static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Library
              size: small
              shape: server
            stacks:
            - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            selectedExtensions: []
            """);
    }
}

