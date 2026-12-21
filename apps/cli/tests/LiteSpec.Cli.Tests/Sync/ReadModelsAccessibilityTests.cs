using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves a generated read model and the cross-module reader interface that returns it carry matching public accessibility, so the pair compiles without CS0050.</summary>
public sealed class ReadModelsAccessibilityTests
{
    /// <summary>An aggregate-keyed read model renders as a public sealed class in its ReadModels namespace, matching its public Contracts reader interface.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void KeyedReadModelAndItsReaderAreBothPublic()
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
        var reader = new CrossModuleReadersRenderer.CrossModuleReader(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "lending",
            "Loans reimbursed to their readers.",
            "LoanId",
            "Library.Lending.Domain.Loans.Identifiers",
            Fields:
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("amount", "Money"),
            ],
            IndexMethods: [],
            UseEfCore: false,
            DbContextType: null,
            DbContextNamespace: null,
            ReadModelNamespace: "Library.Lending.ReadModels.ReimbursedLoans");
        var iface = CrossModuleReadersRenderer.RenderInterfaceDotnet(
            reader,
            "Library.Lending.Contracts.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains("        LoanId loanId,", text);
        Assert.Contains("    public Money Amount { get; init; }", text);
        Assert.DoesNotContain("internal sealed class ReimbursedLoan", text);
        Assert.DoesNotContain("sealed record ReimbursedLoan", text);
        Assert.Contains("public interface IReimbursedLoanReader", iface);
        Assert.Contains("Task<ReimbursedLoan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken = default);", iface);
    }

    /// <summary>A tuple-keyed read model renders a public composite key struct in its own file and a public sealed class, matching its public reader interface over that key.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TupleKeyedReadModelKeyAndReaderAreBothPublic()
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
        var text = ReadModelsRenderer.RenderDotnet(
            model,
            "Library.Lending.ReadModels.ShelfCounts");
        var keyText = ReadModelsRenderer.RenderKeyDotnet(
            model,
            "Library.Lending.ReadModels.ShelfCounts");
        var reader = new CrossModuleReadersRenderer.CrossModuleReader(
            "read-model/lending.shelf-count",
            "shelf-count",
            "lending",
            "Copies counted per shelf.",
            "ShelfCountKey",
            null,
            Fields:
            [
                new DomainEventsRenderer.DomainEventField("shelfLabel", "string"),
                new DomainEventsRenderer.DomainEventField("copyCount", "int"),
            ],
            IndexMethods: [],
            UseEfCore: false,
            DbContextType: null,
            DbContextNamespace: null,
            ReadModelNamespace: "Library.Lending.ReadModels.ShelfCounts");
        var iface = CrossModuleReadersRenderer.RenderInterfaceDotnet(
            reader,
            "Library.Lending.Contracts.ShelfCounts");

        Assert.Contains("public readonly record struct ShelfCountKey(", keyText);
        Assert.Contains("public sealed class ShelfCount\n{", text);
        Assert.Contains("    public int CopyCount { get; init; }", text);
        Assert.Contains("/// <implements>read-model/lending.shelf-count#key</implements>", keyText);
        Assert.DoesNotContain("record struct ShelfCountKey(", text);
        Assert.DoesNotContain("internal readonly record struct ShelfCountKey(", keyText);
        Assert.DoesNotContain("internal sealed class ShelfCount", text);
        Assert.DoesNotContain("sealed record ShelfCount", text);
        Assert.Contains("public interface IShelfCountReader", iface);
        Assert.Contains("Task<ShelfCount?> FindByIdAsync(ShelfCountKey id, CancellationToken cancellationToken = default);", iface);
    }

    /// <summary>An EF Core class-style keyed read model renders a public sealed class with a public constructor and public ApplyUpdate, matching its public reader interface.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreClassStyleKeyedReadModelIsPublicWithItsReader()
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
                KeyFields: [],
                RequiresVersion: true,
                UseClassStyle: true),
            "Library.Lending.ReadModels.ReimbursedLoans");
        var reader = new CrossModuleReadersRenderer.CrossModuleReader(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "lending",
            "Loans reimbursed to their readers.",
            "LoanId",
            "Library.Lending.Domain.Loans.Identifiers",
            Fields:
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField("amount", "Money"),
            ],
            IndexMethods: [],
            UseEfCore: true,
            DbContextType: "LendingDbContext",
            DbContextNamespace: "Library.Lending.Infrastructure.Persistence",
            ReadModelNamespace: "Library.Lending.ReadModels.ReimbursedLoans");
        var iface = CrossModuleReadersRenderer.RenderInterfaceDotnet(
            reader,
            "Library.Lending.Contracts.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains("    public ReimbursedLoan(", text);
        Assert.Contains("    public void ApplyUpdate(", text);
        Assert.DoesNotContain("internal sealed class ReimbursedLoan", text);
        Assert.Contains("public interface IReimbursedLoanReader", iface);
        Assert.Contains("Task<ReimbursedLoan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken = default);", iface);
    }

    /// <summary>A keyed read model with an object field renders its standalone nested row class public in its own file, matching the public document and its public reader interface.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void KeyedReadModelNestedStandaloneRowIsPublic()
    {
        var model = new ReadModelsRenderer.ReadModel(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "Loans reimbursed to their readers.",
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField(
                    "address",
                    "ReimbursedLoan.Address",
                    null,
                    [
                        new DomainEventsRenderer.DomainEventField("street", "string"),
                    ],
                    "Address",
                    "The address the loan was reimbursed at."),
            ],
            KeyType: "LoanId",
            KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
            KeyFields: []);
        var text = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ReimbursedLoans");
        var nested = Assert.Single(ReadModelsRenderer.NestedRecordsOf(model));
        var nestedText = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested,
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains("        ReimbursedLoanAddress address)", text);
        Assert.Contains("    public ReimbursedLoanAddress Address { get; init; }", text);
        Assert.DoesNotContain("ReimbursedLoan.Address", text);
        Assert.Equal("ReimbursedLoanAddress", nested.StandaloneName);
        Assert.Contains("public sealed class ReimbursedLoanAddress\n{", nestedText);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", nestedText);
        Assert.DoesNotContain("internal sealed class ReimbursedLoanAddress", nestedText);
        Assert.DoesNotContain("sealed record", nestedText);
    }

    /// <summary>An EF Core class-style keyed read model with an object field renders its standalone nested row class public, matching the public sealed class document.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EfCoreClassStyleKeyedReadModelNestedStandaloneRowIsPublic()
    {
        var model = new ReadModelsRenderer.ReadModel(
            "read-model/lending.reimbursed-loan",
            "reimbursed-loan",
            "Loans reimbursed to their readers.",
            [
                new DomainEventsRenderer.DomainEventField("loanId", "LoanId", "aggregate/lending.loan"),
                new DomainEventsRenderer.DomainEventField(
                    "address",
                    "ReimbursedLoan.Address",
                    null,
                    [
                        new DomainEventsRenderer.DomainEventField("street", "string"),
                    ],
                    "Address",
                    "The address the loan was reimbursed at."),
            ],
            KeyType: "LoanId",
            KeyNamespace: "Library.Lending.Domain.Loans.Identifiers",
            KeyFields: [],
            RequiresVersion: true,
            UseClassStyle: true);
        var text = ReadModelsRenderer.RenderDotnet(model, "Library.Lending.ReadModels.ReimbursedLoans");
        var nested = Assert.Single(ReadModelsRenderer.NestedRecordsOf(model));
        var nestedText = ReadModelsRenderer.RenderNestedFieldDotnet(
            model,
            nested,
            "Library.Lending.ReadModels.ReimbursedLoans");

        Assert.Contains("public sealed class ReimbursedLoan\n{", text);
        Assert.Contains("    public ReimbursedLoanAddress Address { get; private set; }", text);
        Assert.DoesNotContain("ReimbursedLoan.Address", text);
        Assert.Contains("public sealed class ReimbursedLoanAddress\n{", nestedText);
        Assert.Contains("/// <implements>read-model/lending.reimbursed-loan#row</implements>", nestedText);
        Assert.DoesNotContain("internal sealed class ReimbursedLoanAddress", nestedText);
        Assert.DoesNotContain("sealed record", nestedText);
    }

    /// <summary>An unkeyed read model renders as an internal sealed class, because no cross-module reader exposes it and no Contracts placement applies.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnkeyedReadModelStaysInternal()
    {
        var text = ReadModelsRenderer.RenderDotnet(
            new ReadModelsRenderer.ReadModel(
                "read-model/lending.shelf-note",
                "shelf-note",
                "Notes left on a shelf.",
                [
                    new DomainEventsRenderer.DomainEventField("amount", "Money"),
                ],
                KeyType: null,
                KeyNamespace: null,
                KeyFields: []),
            "Library.Lending.ReadModels.ShelfNotes");

        Assert.Contains("internal sealed class ShelfNote\n{", text);
        Assert.Contains("    public Money Amount { get; init; }", text);
        Assert.DoesNotContain("public sealed class ShelfNote", text);
        Assert.DoesNotContain("sealed record ShelfNote", text);
    }
}
