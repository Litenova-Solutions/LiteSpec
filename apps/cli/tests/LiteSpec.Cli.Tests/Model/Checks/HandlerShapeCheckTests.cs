using System.Globalization;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the handler shape checks: operation ids, reasonless names, collaborators, loop reads, memory filters and inline effects.</summary>
public sealed class HandlerShapeCheckTests
{
    /// <summary>Two Endpoints With One Operation Id Report.</summary>
    /// <proves>litespec/core/backend-api#declare-stable-operation-metadata-in-the-contract</proves>
    [Fact]
    public void TwoEndpointsWithOneOperationIdReport()
    {
        using var temp = TestCli.Temp("checks");
        var model = DriftModel(temp.Path, "VoidOrderCommand", "VoidOrder", "void-order");
        model.Code.Endpoints.Add(new EndpointOperation("VoidOrder", "use-case/lending.void-order", "POST", "/api/orders/{orderId}/void-again", Path.Combine(temp.Path, "VoidOrderEndpoint.cs")));

        Assert.Contains("operation-id-duplicate", TestModel.Codes(model));
    }

    /// <summary>Reasoned Names Pass.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void ReasonedNamesPass()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Lending", "VoidOrderCommandHandler.cs"),
            "VoidOrderCommandHandler"));

        Assert.DoesNotContain("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Reasonless Folder Reports.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void ReasonlessFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Shared", "VoidOrderCommandHandler.cs"),
            "VoidOrderCommandHandler"));

        Assert.Contains("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Reasonless Type Reports.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void ReasonlessTypeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Lending", "Manager.cs"),
            "Manager"));

        var finding = Checker.Check(model).Findings.Single(finding => finding.Code == "name-reason-missing");

        Assert.Contains("Manager", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Kernel Project Is Exempt.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void KernelProjectIsExempt()
    {
        using var temp = TestCli.Temp("checks");
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec/project.yaml"),
            """{"stackConfig": {"dotnet": {"kernel": "src/App.Kernel"}}}""");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App.Kernel", "Manager.cs"),
            "Manager"));

        Assert.DoesNotContain("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Providers Folder Reports.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void ProvidersFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Providers", "VoidOrderCommandHandler.cs"),
            "VoidOrderCommandHandler"));

        Assert.Contains("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Providers Type Passes.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void ProvidersTypePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Lending", "Providers.cs"),
            "Providers"));

        Assert.DoesNotContain("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Domain Queries Type Reports.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void DomainQueriesTypeReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Domain", "Lending", "ExpenseQueries.cs"),
            "ExpenseQueries"));

        Assert.Contains("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Queries Type Outside Domain Passes.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void QueriesTypeOutsideDomainPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Application", "ExpenseQueries.cs"),
            "ExpenseQueries"));

        Assert.DoesNotContain("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Suffixed Manager Type Passes.</summary>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact]
    public void SuffixedManagerTypePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command",
            Path.Combine(temp.Path, "src", "App", "Lending", "OrderManager.cs"),
            "OrderManager"));

        Assert.DoesNotContain("name-reason-missing", TestModel.Codes(model));
    }

    /// <summary>Injected Collaborators Pass.</summary>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact]
    public void InjectedCollaboratorsPass()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "VoidOrderCommandHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command", file));

        Assert.DoesNotContain("collaborator-repository-invalid", TestModel.Codes(model));
    }

    /// <summary>Collaborator Holding A Repository Reports.</summary>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact]
    public void CollaboratorHoldingARepositoryReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "VoidOrderCommandHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command", file,
            Collaborators: [new CodeCollaborator("OrderEraser", file, 7)]));

        var finding = Checker.Check(model).Findings.Single(finding => finding.Code == "collaborator-repository-invalid");

        Assert.Contains("OrderEraser", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Job Collaborator Holding A Repository Reports.</summary>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact]
    public void JobCollaboratorHoldingARepositoryReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "SweepJob.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Jobs.Add(new CodeJob(
            "SweepJob", file, 3, null, "job/lending.sweep",
            Collaborators: [new CodeCollaborator("OrderEraser", file, 9)]));

        Assert.Contains("collaborator-repository-invalid", TestModel.Codes(model));
    }

    /// <summary>Reads Outside Loops Pass.</summary>
    /// <proves>litespec/core/backend-application#keep-repository-reads-out-of-loops</proves>
    [Fact]
    public void ReadsOutsideLoopsPass()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "VoidOrderCommandHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command", file));

        Assert.DoesNotContain("repository-read-invalid", TestModel.Codes(model));
    }

    /// <summary>Repository Read In A Loop Reports.</summary>
    /// <proves>litespec/core/backend-application#keep-repository-reads-out-of-loops</proves>
    [Fact]
    public void RepositoryReadInALoopReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "VoidOrderCommandHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command", file,
            LoopReads: [new CodeLoopRead("IOrderRepository", "FindByIdAsync", file, 10)]));

        Assert.Contains("repository-read-invalid", TestModel.Codes(model));
    }

    /// <summary>Store Filtered Query Passes.</summary>
    /// <proves>litespec/core/backend-persistence#page-and-filter-collection-queries-in-the-store</proves>
    [Fact]
    public void StoreFilteredQueryPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "ListLoansQueryHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.list-loans", "lending", "list-loans", "ListLoans", "query", file));

        Assert.DoesNotContain("query-filter-invalid", TestModel.Codes(model));
    }

    /// <summary>Query Filter In Memory Reports.</summary>
    /// <proves>litespec/core/backend-persistence#page-and-filter-collection-queries-in-the-store</proves>
    [Fact]
    public void QueryFilterInMemoryReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "ListLoansQueryHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.list-loans", "lending", "list-loans", "ListLoans", "query", file,
            MemoryFilters: [new CodeMemoryFilter(file, 9)]));

        Assert.Contains("query-filter-invalid", TestModel.Codes(model));
    }

    /// <summary>Effects After Commit Pass.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void EffectsAfterCommitPass()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.void-order", Path.Combine(temp.Path, "void.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.voided", "timing": "after-commit"}, {"calls": "external-system/billing#void", "timing": "after-commit"}]}"""));

        Assert.DoesNotContain("effect-timing-invalid", TestModel.Codes(model));
    }

    /// <summary>Inline Send Reports.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void InlineSendReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.void-order", Path.Combine(temp.Path, "void.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.voided", "timing": "inline"}]}"""));

        var finding = Checker.Check(model).Findings.Single(finding => finding.Code == "effect-timing-invalid");

        Assert.Contains("void-order", finding.Message, StringComparison.Ordinal);
        Assert.Contains("notification/lending.voided", finding.Message, StringComparison.Ordinal);
        Assert.EndsWith(" inline.", finding.Message, StringComparison.Ordinal);
    }


    /// <summary>An expiry date fourteen days from today, inside the thirty-day gap span.</summary>
    /// <returns>The live expiry date in year-month-day form.</returns>
    private static string LiveExpiry() => DateTime.UtcNow.Date.AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Waiver Holds An Inline Call On Its Subject.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact]
    public void WaiverHoldsAnInlineCallOnItsSubject()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/spending.reimburse-expense", Path.Combine(temp.Path, "reimburse.yaml"), """{"kind": "command", "effects": [{"calls": "external-system/bank#pay", "timing": "inline"}]}"""),
            TestModel.Record("waiver", "waiver/reimburse-expense-inline-call", Path.Combine(temp.Path, "inline.yaml"), $$"""{"kind": "gap", "waives": ["effect-timing-invalid"], "appliesTo": ["use-case/spending.reimburse-expense"], "reason": "The spender sees the bank's answer at once.", "closedBy": ["use-case/spending.reimburse-expense"], "exitWhen": "The gap closes.", "expiresOn": "{{LiveExpiry()}}"}"""));

        var (findings, known) = Checker.Check(model);

        Assert.DoesNotContain(findings, finding => finding.Code == "effect-timing-invalid");
        Assert.Contains(known, finding => finding.Code == "effect-timing-invalid");
    }

    /// <summary>Inline Call Reports.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void InlineCallReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.void-order", Path.Combine(temp.Path, "void.yaml"), """{"kind": "command", "effects": [{"calls": "external-system/billing#void", "timing": "inline"}]}"""));

        var finding = Checker.Check(model).Findings.Single(finding => finding.Code == "effect-timing-invalid");

        Assert.Contains("void-order", finding.Message, StringComparison.Ordinal);
        Assert.Contains("external-system/billing#void", finding.Message, StringComparison.Ordinal);
        Assert.EndsWith(" inline.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Inline With Compensation Passes.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void InlineWithCompensationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.void-order", Path.Combine(temp.Path, "void.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.voided", "timing": "inline", "compensation": "Queue a correction notice for the voided order."}, {"calls": "external-system/billing#void", "timing": "inline", "compensation": "Reopen the billing record when the void does not commit."}]}"""));

        Assert.DoesNotContain("effect-timing-invalid", TestModel.Codes(model));
        Assert.DoesNotContain("effect-compensation-missing", TestModel.Codes(model));
    }

    /// <summary>Inline Without Compensation Reports Compensation Missing.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void InlineWithoutCompensationReportsCompensationMissing()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.void-order", Path.Combine(temp.Path, "void.yaml"), """{"kind": "command", "effects": [{"sends": "notification/lending.voided", "timing": "inline"}]}"""));

        var finding = Checker.Check(model).Findings.Single(finding => finding.Code == "effect-compensation-missing");

        Assert.Contains("void-order", finding.Message, StringComparison.Ordinal);
        Assert.Contains("notification/lending.voided", finding.Message, StringComparison.Ordinal);
        Assert.EndsWith(" inline with no compensation.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Inline Call Without Compensation Still Reports Timing Invalid.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void InlineCallWithoutCompensationStillReportsTimingInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.void-order", Path.Combine(temp.Path, "void.yaml"), """{"kind": "command", "effects": [{"calls": "external-system/billing#void", "timing": "inline"}]}"""));

        var finding = Checker.Check(model).Findings.Single(finding => finding.Code == "effect-timing-invalid");

        Assert.Contains("external-system/billing#void", finding.Message, StringComparison.Ordinal);
        Assert.EndsWith(" inline.", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Query Inline Send Is Not Reported.</summary>
    /// <proves>litespec/core/backend-application#dispatch-only-declared-effect-edges</proves>
    [Fact]
    public void QueryInlineSendIsNotReported()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "list.yaml"), """{"kind": "query", "effects": [{"sends": "notification/lending.listed", "timing": "inline"}]}"""));

        Assert.DoesNotContain("effect-timing-invalid", TestModel.Codes(model));
    }

    /// <summary>Model Json Serializes The Handler Shape.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void ModelJsonSerializesTheHandlerShape()
    {
        using var temp = TestCli.Temp("checks");
        var file = Path.Combine(temp.Path, "VoidOrderCommandHandler.cs");
        var model = TestModel.Model(TestModel.Config(temp.Path));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command", file,
            "VoidOrderCommandHandler", 3, MessageType: "VoidOrderCommand", DependencyCount: 2,
            AggregateCalls: [new CodeCall("order", "Void", file, 8)],
            Collaborators: [new CodeCollaborator("OrderEraser", file, 7)],
            LoopReads: [new CodeLoopRead("IOrderRepository", "GetAsync", file, 10)],
            MemoryFilters: [new CodeMemoryFilter(file, 9)]));
        model.Code.AggregateMethods.Add(new AggregateMethod(
            "Order", "Void", ["OrderVoidedEvent"], Path.Combine(temp.Path, "Order.cs"), 5));
        model.Code.AuditActions.Add(new CodeAuditAction(
            "VoidOrder", "void-order", Path.Combine(temp.Path, "VoidOrderCommand.cs"), 3));
        model.Code.Endpoints.Add(new EndpointOperation(
            "VoidOrder", "use-case/lending.void-order", "POST", "/api/orders/{orderId}/void",
            Path.Combine(temp.Path, "VoidOrderEndpoint.cs"), 11));

        var json = model.ToJson();

        foreach (var section in new[]
        {
            "aggregateMethods", "auditActions", "endpoints", "aggregateCalls",
            "collaborators", "loopReads", "memoryFilters", "dependencyCount", "messageType",
        })
        {
            Assert.Contains($"\"{section}\"", json);
        }
    }

    static ProjectModel DriftModel(string root, string message, string operation, string action)
    {
        var handlerFile = Path.Combine(root, "VoidOrderCommandHandler.cs");
        var endpointFile = Path.Combine(root, "VoidOrderEndpoint.cs");
        var commandFile = Path.Combine(root, "VoidOrderCommand.cs");
        var model = TestModel.Model(TestModel.Config(root));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.void-order", "lending", "void-order", "VoidOrder", "command", handlerFile,
            MessageType: message));
        model.Code.Endpoints.Add(new EndpointOperation(operation, "use-case/lending.void-order", "", "", endpointFile));
        model.Code.AuditActions.Add(new CodeAuditAction("VoidOrder", action, commandFile, 3));
        return model;
    }
}
