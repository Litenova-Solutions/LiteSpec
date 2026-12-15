using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> writes one flat read-model document per read-model record.</summary>
public sealed class ReadModelsSyncTests
{
    /// <summary>A read model keyed by an aggregate renders as an internal sealed partial record carrying its declared fields, with no repeated identity parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ReadModelRendersAsAFlatRecordWithItsDeclaredFields()
    {
        var text = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.reimbursed-loan",
                "reimbursed-loan",
                "Loans reimbursed to their readers.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: "LoanId",
                KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
                KeyFields: []),
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", text);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", text);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan</implements>", text);
        Assert.Contains(
            "internal sealed partial record ReimbursedLoan(\n"
            + "    LoanId LoanId,\n"
            + "    Money Amount);\n",
            text);
        Assert.DoesNotContain("record struct ReimbursedLoanKey", text);
        Assert.DoesNotContain('\r', text);
        Assert.EndsWith(");\n", text);
    }

    /// <summary>A read model keyed by a tuple renders its composite key struct before the document record, deterministically.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TupleKeyedReadModelRendersACompositeKeyDeterministically()
    {
        var model = new ReadModelsRenderer.ReadModel(
            "read-model/lending.shelf-count",
            "shelf-count",
            "Copies counted per shelf.",
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
                new DomainEventsRenderer.DomainEventField("copyCount", "int"),
            ],
            KeyType: null,
            KeyNamespace: null,
            KeyFields:
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
            ]);

        var first = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ShelfCounts");
        var second = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ShelfCounts");

        Assert.Equal(first, second);
        Assert.Contains("internal readonly record struct ShelfCountKey(", first);
        Assert.Contains("    string ShelfLabel);", first);
        Assert.Contains("internal sealed partial record ShelfCount(", first);
    }

    /// <summary>The sync plan collects one document file per read-model record under the module ReadModels folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncPlanCollectsOneFilePerReadModel()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: read-models
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model);

        var file = Assert.Single(plan.Files);
        Assert.EndsWith(
            Path.Combine("ReadModels", "ReimbursedLoans", "ReimbursedLoan.generated.cs"),
            file.AbsolutePath);
        Assert.Contains("namespace Library.Lending.ReadModels.ReimbursedLoans;", file.Content);
        Assert.Contains("internal sealed partial record ReimbursedLoan(", file.Content);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan</implements>", file.Content);
    }
}
