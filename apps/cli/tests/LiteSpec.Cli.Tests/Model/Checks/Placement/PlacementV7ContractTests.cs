using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks.Placement;

/// <summary>Proves the placement contract rules for port names, typed identifiers, Mcp use case folders, use case part subfolders, frontend screen slices and i18n dictionaries, persistence mappings, read model folders, and test support suffixes.</summary>
public sealed class PlacementV7ContractTests
{
    /// <summary>A port folder with a closed singular role suffix whose generated interface is the folder name with an I prefix reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void PortFolderWithInterfaceNamedForFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Ports", "ReceiptPdfRenderer", "IReceiptPdfRenderer.generated.cs"),
            "namespace Library.Spending.Ports.ReceiptPdfRenderer;\n\npublic interface IReceiptPdfRenderer\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "ReceiptPdfRenderer", "ReceiptPdfRenderer.cs"),
            "namespace Library.Spending.Infrastructure.ReceiptPdfRenderer;\n\ninternal sealed class ReceiptPdfRenderer : Library.Spending.Ports.ReceiptPdfRenderer.IReceiptPdfRenderer\n{\n}\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A port folder whose interface carries a Port suffix reports the interface named for the folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders</proves>
    [Fact]
    public void PortFolderWithPortSuffixInterfaceReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WritePort(temp.Path, "IReceiptPdfPort.cs", "IReceiptPdfPort");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("whose interface is 'IReceiptPdf'.", StringComparison.Ordinal));
    }

    /// <summary>A typed identifier in the Identifiers folder of its Domain aggregate reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner</proves>
    [Fact]
    public void TypedIdentifierInIdentifiersFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Domain", "Expenses", "Identifiers", "ExpenseId.cs"),
            "namespace Library.Spending.Domain.Expenses.Identifiers;\n\npublic readonly record struct ExpenseId(Guid Value) : ITypedId\n{\n}\n");

        Assert.Empty(IdentifierDrift(model));
    }

    /// <summary>A typed identifier in the Values folder of its aggregate reports the Identifiers folder it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner</proves>
    [Fact]
    public void TypedIdentifierInValuesFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Domain", "Expenses", "Values", "ExpenseId.cs"),
            "namespace Library.Spending.Domain.Expenses.Values;\n\npublic readonly record struct ExpenseId(Guid Value) : ITypedId\n{\n}\n");

        Assert.Contains(IdentifierDrift(model), finding => finding.Message.Contains("so it belongs in 'Spending/Domain/Expenses/Identifiers/'.", StringComparison.Ordinal));
    }

    /// <summary>A typed identifier directly in its Domain aggregate folder reports the Identifiers folder it belongs in.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner</proves>
    [Fact]
    public void TypedIdentifierInAggregateFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Domain", "Expenses", "ExpenseId.cs"),
            "namespace Library.Spending.Domain.Expenses;\n\npublic readonly record struct ExpenseId(Guid Value) : ITypedId\n{\n}\n");

        Assert.Contains(IdentifierDrift(model), finding => finding.Message.Contains("so it belongs in 'Spending/Domain/Expenses/Identifiers/'.", StringComparison.Ordinal));
    }

    /// <summary>An Mcp tool in the plural aggregate folder under Mcp reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpToolInAggregateUseCaseFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var file = ModuleFile(temp.Path, "Mcp", "Expenses", "SubmitExpense", "SubmitExpenseMcpTool.cs");
        WriteSource(file, "namespace Library.Spending.Mcp.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.Endpoint, "SubmitExpenseMcpTool", file, "use-case/spending.submit-expense"));

        Assert.Empty(BackendDrift(model));
    }

    /// <summary>An Mcp tool flat in the Mcp folder reports its plural aggregate use case folder.</summary>
    /// <proves>litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder</proves>
    [Fact]
    public void McpToolFlatInMcpFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var file = ModuleFile(temp.Path, "Mcp", "SubmitExpense", "SubmitExpenseMcpTool.cs");
        WriteSource(file, "namespace Library.Spending.Mcp.SubmitExpense;\n\npublic sealed class SubmitExpenseMcpTool\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.Endpoint, "SubmitExpenseMcpTool", file, "use-case/spending.submit-expense"));

        Assert.Contains(BackendDrift(model), finding => finding.Message.Contains("so it belongs in 'Spending/Mcp/Expenses/SubmitExpense/'.", StringComparison.Ordinal));
    }

    /// <summary>A parsed input beside the command in Inputs reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ParsedUseCaseFileInInputsPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteApplicationUseCase(temp.Path, "Inputs", "ParsedSubmitExpense.cs", "ParsedSubmitExpense");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A parsed input in Outputs reports the Outputs contents.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ParsedUseCaseFileInOutputsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteApplicationUseCase(temp.Path, "Outputs", "SubmitExpenseCommandResult.cs", "SubmitExpenseCommandResult");
        WriteSource(
            ModuleFile(temp.Path, "Application", "UseCases", "Expenses", "SubmitExpense", "Outputs", "ParsedSubmitExpense.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Outputs;\n\npublic sealed record ParsedSubmitExpense;\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("sits in 'Outputs/', which holds only 'SubmitExpenseCommandResult.cs' or 'SubmitExpenseQueryResult.cs' with its output sub-parts.", StringComparison.Ordinal));
    }

    /// <summary>A Parts folder in a use case folder reports the explicit part subfolders.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void PartsFolderInUseCaseFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Application", "UseCases", "Expenses", "SubmitExpense", "SubmitExpenseHandler.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseHandler\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Application", "UseCases", "Expenses", "SubmitExpense", "Parts", "SubmitExpensePart.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Parts;\n\npublic sealed record SubmitExpensePart;\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("sits in use case 'SubmitExpense', which holds only 'Inputs/', 'Outputs/' and 'Definitions/'.", StringComparison.Ordinal));
    }

    /// <summary>The module DbContext and an Upgrades folder in Persistence report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DbContextAndUpgradesInPersistencePass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "SpendingDbContext.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingDbContext\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "SpendingStoreConfiguration.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\npublic sealed class SpendingStoreConfiguration\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Upgrades", "20260101_AddExpenseNotes.cs"),
            "namespace Library.Spending.Infrastructure.Persistence.Upgrades;\n\npublic sealed class AddExpenseNotes\n{\n}\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>Scope owner and sweep selection reader files in a Persistence aggregate folder report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ScopeOwnerAndSelectionReaderFilesInPersistenceAggregateFolderPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "EfCoreExpenseScopeOwner.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\ninternal sealed class EfCoreExpenseScopeOwner\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "MartenExpenseScopeOwner.cs"),
            "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\ninternal sealed class MartenExpenseScopeOwner\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "MartenSubmitExpenseSelectionReader.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\ninternal sealed class MartenSubmitExpenseSelectionReader\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "EfCoreExpireExpensesSelectionReader.cs"),
            "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\ninternal sealed class EfCoreExpireExpensesSelectionReader\n{\n}\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>An unknown file in a Persistence aggregate folder reports the scope owner and selection reader files it holds.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnknownFileInPersistenceAggregateFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "ExpenseWidget.cs"),
            "namespace Library.Spending.Infrastructure.Persistence.Expenses;\n\ninternal sealed class ExpenseWidget\n{\n}\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("'(EfCore|Marten)ExpenseScopeOwner(.generated).cs' and '(EfCore|Marten)*SelectionReader(.generated).cs'", StringComparison.Ordinal));
    }

    /// <summary>The generated organizer data eraser, persistence registry, stored type and hierarchy files at the Persistence root report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void OrganizerEraserAndRegistryFilesInPersistencePass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "EfCoreSpendingOrganizerDataEraser.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class EfCoreSpendingOrganizerDataEraser\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "MartenSpendingOrganizerDataEraser.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class MartenSpendingOrganizerDataEraser\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "SpendingPersistenceRegistry.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class SpendingPersistenceRegistry\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "ExpenseStoredType.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class ExpenseStoredType\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "ExpenseHierarchy.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class ExpenseHierarchy\n{\n}\n");
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "ExpenseHierarchyCase.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class ExpenseHierarchyCase\n{\n}\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>An unknown file directly in Persistence reports the generated module eraser the root holds.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnknownFileInPersistenceRootReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "SpendingWidget.generated.cs"),
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class SpendingWidget\n{\n}\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("SpendingWidget.generated.cs", StringComparison.Ordinal) && finding.Message.Contains("the generated module eraser", StringComparison.Ordinal));
    }

    /// <summary>A typed identifier in its Contracts aggregate folder declaring the flat Contracts root namespace reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner</proves>
    [Fact]
    public void TypedIdentifierContractsRootNamespacePasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var file = ModuleFile(temp.Path, "Contracts", "Expenses", "ExpenseId.generated.cs");
        WriteSource(
            file,
            "namespace Library.Spending.Contracts;\n\npublic readonly record struct ExpenseId(Guid Value) : ITypedId\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.TypedIdentifier, "ExpenseId", file, "aggregate/spending.expense"));

        Assert.Empty(BackendDrift(model));
    }

    /// <summary>A typed identifier declaring the flat Contracts root namespace outside Contracts reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner</proves>
    [Fact]
    public void TypedIdentifierContractsNamespaceOutsideContractsReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var file = ModuleFile(temp.Path, "Domain", "Expenses", "Identifiers", "ExpenseId.cs");
        WriteSource(
            file,
            "namespace Library.Spending.Contracts;\n\npublic readonly record struct ExpenseId(Guid Value) : ITypedId\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.TypedIdentifier, "ExpenseId", file, "aggregate/spending.expense"));

        Assert.Contains(BackendDrift(model), finding => finding.Message.Contains("declares namespace 'Library.Spending.Contracts'", StringComparison.Ordinal));
    }

    /// <summary>An organizer data eraser in the Persistence root marking a module aggregate reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void OrganizerEraserBackendPlacementPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var file = ModuleFile(temp.Path, "Infrastructure", "Persistence", "EfCoreSpendingOrganizerDataEraser.generated.cs");
        WriteSource(
            file,
            "namespace Library.Spending.Infrastructure.Persistence;\n\ninternal sealed class EfCoreSpendingOrganizerDataEraser\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.PersistencePart, "EfCoreSpendingOrganizerDataEraser", file, "aggregate/spending.expense"));

        Assert.Empty(BackendDrift(model));
    }

    /// <summary>An organizer data eraser declaring a foreign module namespace reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void OrganizerEraserForeignNamespaceReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var file = ModuleFile(temp.Path, "Infrastructure", "Persistence", "EfCoreSpendingOrganizerDataEraser.generated.cs");
        WriteSource(
            file,
            "namespace Library.Other.Infrastructure.Persistence;\n\ninternal sealed class EfCoreSpendingOrganizerDataEraser\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.PersistencePart, "EfCoreSpendingOrganizerDataEraser", file, "aggregate/spending.expense"));

        Assert.Contains(BackendDrift(model), finding => finding.Message.Contains("declares namespace 'Library.Other.Infrastructure.Persistence'", StringComparison.Ordinal));
    }

    /// <summary>Generated reaction handler files with deduplicated, suffixed and owner-bearing stems in their On fact folder report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void GeneratedReactionHandlerFilesInOnFolderPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("domain-event", "domain-event/expense.expense-submitted", "spending", "aggregates/expenses/domain-events/expense-submitted", """{"title": "Expense Submitted"}""", temp.Path));
        model.Records.Add(Rec("reaction", "reaction/spending.submit-on-expense-submitted", "spending", "reactions/submit-on-expense-submitted", """{"triggeredBy": ["domain-event/expense.expense-submitted"]}""", temp.Path));

        foreach (var className in new[]
        {
            "HandleExpenseSubmittedEventHandler",
            "SubmitOnExpenseSubmittedEventHandler2",
            "NotifyOnExpenseSubmittedOnExpenseEventHandler",
        })
        {
            WriteSource(
                ModuleFile(temp.Path, "Application", "Reactions", "OnExpenseSubmitted", className + ".generated.cs"),
                "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\ninternal sealed partial class " + className + ";\n");
        }

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>Handler files naming no fact in a reaction On fact folder report drift, generated or hand-written.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void UnknownHandlerFilesInReactionFolderReportDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("domain-event", "domain-event/expense.expense-submitted", "spending", "aggregates/expenses/domain-events/expense-submitted", """{"title": "Expense Submitted"}""", temp.Path));
        model.Records.Add(Rec("reaction", "reaction/spending.submit-on-expense-submitted", "spending", "reactions/submit-on-expense-submitted", """{"triggeredBy": ["domain-event/expense.expense-submitted"]}""", temp.Path));
        WriteSource(
            ModuleFile(temp.Path, "Application", "Reactions", "OnExpenseSubmitted", "WidgetEventHandler.generated.cs"),
            "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\ninternal sealed partial class WidgetEventHandler;\n");
        WriteSource(
            ModuleFile(temp.Path, "Application", "Reactions", "OnExpenseSubmitted", "HandleExpenseSubmittedEventHandler.cs"),
            "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\ninternal sealed partial class HandleExpenseSubmittedEventHandler;\n");

        var drift = ClosedDrift(model);

        Assert.Contains(drift, finding => finding.Message.Contains("WidgetEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains(drift, finding => finding.Message.Contains("HandleExpenseSubmittedEventHandler.cs", StringComparison.Ordinal));
    }

    /// <summary>An aggregate root EF Core configuration in the root configuration file reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateConfigurationInRootFilePasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "ExpenseConfiguration.cs"),
            "using Microsoft.EntityFrameworkCore;\nusing Microsoft.EntityFrameworkCore.Metadata.Builders;\n\nnamespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class ExpenseConfiguration : IEntityTypeConfiguration<Expense>\n{\n    public void Configure(EntityTypeBuilder<Expense> builder)\n    {\n    }\n}\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>An aggregate root EF Core configuration under another file name reports the root configuration file.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void AggregateConfigurationUnderAnotherNameReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Infrastructure", "Persistence", "Expenses", "ExpenseItemConfiguration.cs"),
            "using Microsoft.EntityFrameworkCore;\nusing Microsoft.EntityFrameworkCore.Metadata.Builders;\n\nnamespace Library.Spending.Infrastructure.Persistence.Expenses;\n\npublic sealed class ExpenseItemConfiguration : IEntityTypeConfiguration<Expense>\n{\n    public void Configure(EntityTypeBuilder<Expense> builder)\n    {\n    }\n}\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("holds the EF Core configuration of 'Expense' under another name; it belongs in 'ExpenseConfiguration.cs' in 'Persistence/Expenses/'.", StringComparison.Ordinal));
    }

    /// <summary>A screen slice with unprefixed files under lib/screens reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ScreenSliceWithUnprefixedFilesPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);

        foreach (var file in new[] { "commands.ts", "queries.ts", "view.ts", "state.svelte.ts", "prefetch.ts" })
        {
            WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "expense-list", file), "export {};\n");
        }

        WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "expense-list", "totals-cell.svelte"), "<div></div>\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A screen slice file with the screen prefix reports the unprefixed name.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ScreenSliceWithPrefixedFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "expense-list", "expense-list-commands.ts"), "export {};\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("uses the retired prefixed 'expense-list-commands.ts' name; screen slice files sit unprefixed as 'commands.ts', 'queries.ts', 'view.ts', 'state.svelte.ts' and 'prefetch.ts'.", StringComparison.Ordinal));
    }

    /// <summary>A retired lib/domain folder reports the product components home.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DomainFolderUnderLibReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "domain", "expense-row.ts"), "export {};\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("uses the retired 'domain/' home; product components sit in 'lib/components/product/'.", StringComparison.Ordinal));
    }

    /// <summary>Product components under lib/components/product report nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ProductComponentsFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "components", "product", "expense-row", "expense-row.svelte"), "<div></div>\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>Flat locale dictionaries with reader words and a locale split folder report nothing.</summary>
    /// <proves>litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale</proves>
    [Fact]
    public void FlatI18nDictionariesPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "en.ts"), "export const words = {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "nl.ts"), "export const words = {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "reader-words.svelte.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "index.ts"), "export {};\n");
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "en", "common.ts"), "export {};\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A stray file directly in i18n reports the flat dictionary shape.</summary>
    /// <proves>litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale</proves>
    [Fact]
    public void StrayFileInI18nReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "notes.md"), "notes\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("sits directly in 'i18n/', which holds one flat '<locale>.ts' file per locale, 'reader-words.svelte.ts' and 'index.ts', with an optional '<locale>/<area>.ts' split past 200 keys.", StringComparison.Ordinal));
    }

    /// <summary>A folder under i18n that names no locale reports the flat dictionary shape.</summary>
    /// <proves>litespec/packs/svelte/data#keep-dictionaries-in-one-folder-per-locale</proves>
    [Fact]
    public void NonLocaleFolderInI18nReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "app", "i18n", "spending", "common.ts"), "export {};\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("names no locale; the i18n folder holds one flat '<locale>.ts' file per locale, such as 'en.ts', beside 'reader-words.svelte.ts', with an optional '<locale>/' split folder past 200 keys holding one '<area>.ts' file per area.", StringComparison.Ordinal));
    }

    /// <summary>A projection in the plural read model folder the naming helper computes reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void ProjectionInNamingHolderReadModelFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("read-model", "read-model/spending.person", "spending", "", """{"status": "reviewed"}""", temp.Path));
        var file = ModuleFile(temp.Path, "ReadModels", "People", "PersonOnHireProjection.cs");
        WriteSource(file, "namespace Library.Spending.ReadModels.People;\n\npublic sealed class PersonOnHireProjection\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.EventHandler, "PersonOnHireProjection", file, "read-model/spending.person"));

        Assert.Empty(BackendDrift(model));
    }

    /// <summary>A projection in a read model folder another pluralizer computes reports the naming holder folder and the persistence mappings folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder</proves>
    [Fact]
    public void ProjectionInWrongReadModelFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("read-model", "read-model/spending.person", "spending", "", """{"status": "reviewed"}""", temp.Path));
        var file = ModuleFile(temp.Path, "ReadModels", "Persons", "PersonOnHireProjection.cs");
        WriteSource(file, "namespace Library.Spending.ReadModels.Persons;\n\npublic sealed class PersonOnHireProjection\n{\n}\n");
        model.Code.Elements.Add(Marked(CodeKind.EventHandler, "PersonOnHireProjection", file, "read-model/spending.person"));

        Assert.Contains(BackendDrift(model), finding => finding.Message.Contains("so it belongs in 'Spending/ReadModels/People/' or 'Spending/Infrastructure/Persistence/ReadModelMappings/People/'.", StringComparison.Ordinal));
    }

    /// <summary>A FlowSteps support file in its Flows home reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void FlowStepsFileInFlowsHomePasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            TestFile(temp.Path, "Library.AcceptanceTests", "Flows", "BorrowACopy", "BorrowACopyFlowSteps.cs"),
            "namespace Library.AcceptanceTests.Flows.BorrowACopy;\n\npublic sealed class BorrowACopyFlowSteps\n{\n}\n");

        Assert.Empty(TestDrift(model));
    }

    /// <summary>A FlowSteps file outside its Flows home reports no closed test suffix.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void FlowStepsFileOutsideFlowsHomeReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            TestFile(temp.Path, "Library.AcceptanceTests", "Spending", "Expenses", "SubmitExpense", "BorrowACopyFlowSteps.cs"),
            "namespace Library.AcceptanceTests.Spending.Expenses.SubmitExpense;\n\npublic sealed class BorrowACopyFlowSteps\n{\n}\n");

        Assert.Contains(TestDrift(model), finding => finding.Message.Contains("carries no closed test suffix in 'BorrowACopyFlowSteps'; rename it with a closed test role suffix.", StringComparison.Ordinal));
    }

    /// <summary>A notification folder with its generated files, hand-written companions, and the module registry reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NotificationFilesInNotificationFolderPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("notification", "notification/spending.expense-submitted", "spending", "notifications/expense-submitted", """{"summary": "The approver hears of a submitted expense."}""", temp.Path));
        var folder = ModuleFile(temp.Path, "Application", "Notifications", "ExpenseSubmitted");

        foreach (var file in new[]
        {
            "ExpenseSubmittedNotification.generated.cs",
            "ExpenseSubmittedNotificationDeduplicationKey.generated.cs",
            "ExpenseSubmittedNotificationDispatcher.generated.cs",
        })
        {
            WriteSource(Path.Combine(folder, file), "namespace Library.Spending.Application.Notifications.ExpenseSubmitted;\n\npublic sealed partial class Fixture\n{\n}\n");
        }

        WriteSource(
            ModuleFile(temp.Path, "Application", "Notifications", "NotificationRegistry.generated.cs"),
            "namespace Library.Spending.Application.Notifications;\n\npublic static class NotificationRegistry\n{\n}\n");

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A stray file in a notification folder reports the notification files.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void StrayFileInNotificationFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("notification", "notification/spending.expense-submitted", "spending", "notifications/expense-submitted", """{"summary": "The approver hears of a submitted expense."}""", temp.Path));
        WriteSource(
            ModuleFile(temp.Path, "Application", "Notifications", "ExpenseSubmitted", "ExpenseSubmittedNotification.generated.cs"),
            "namespace Library.Spending.Application.Notifications.ExpenseSubmitted;\n\npublic sealed partial record ExpenseSubmittedNotification;\n");
        WriteSource(
            ModuleFile(temp.Path, "Application", "Notifications", "ExpenseSubmitted", "Notes.cs"),
            "namespace Library.Spending.Application.Notifications.ExpenseSubmitted;\n\npublic sealed class Notes\n{\n}\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("sits in notification 'ExpenseSubmitted', which holds only 'ExpenseSubmittedNotification.generated.cs'", StringComparison.Ordinal));
    }

    /// <summary>A notification folder naming no declared notification reports the module notifications.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NotificationFolderNamingNoDeclaredNotificationReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("notification", "notification/spending.expense-submitted", "spending", "notifications/expense-submitted", """{"summary": "The approver hears of a submitted expense."}""", temp.Path));
        WriteSource(
            ModuleFile(temp.Path, "Application", "Notifications", "UnknownNotification", "UnknownNotificationNotification.generated.cs"),
            "namespace Library.Spending.Application.Notifications.UnknownNotification;\n\npublic sealed partial record UnknownNotificationNotification;\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("names no notification of module 'Spending'.", StringComparison.Ordinal));
    }

    /// <summary>A stray file directly in Notifications reports the folders and the registry.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void StrayFileInNotificationsFolderReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Application", "Notifications", "Notes.cs"),
            "namespace Library.Spending.Application.Notifications;\n\npublic sealed class Notes\n{\n}\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("sits directly in Notifications/, which holds only one '{Notification}/' folder per notification and 'NotificationRegistry.generated.cs'.", StringComparison.Ordinal));
    }

    /// <summary>A screen slice with its generated slice files beside the hand-written files reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ScreenSliceWithGeneratedFilesPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);

        foreach (var file in new[] { "commands.ts", "queries.generated.ts", "commands.generated.ts", "prefetch.generated.ts", "forms.generated.svelte.ts" })
        {
            WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "expense-list", file), "export {};\n");
        }

        Assert.Empty(ClosedDrift(model));
    }

    /// <summary>A generated file outside the admitted slice names in a screen folder reports the screen files.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ScreenSliceWithStrayGeneratedFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = FrontendModel(temp.Path);
        WriteSource(FrontendFile(temp.Path, "src", "lib", "screens", "expense-list", "extra.generated.ts"), "export {};\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("sits in screen 'expense-list', which holds only 'commands.ts'", StringComparison.Ordinal));
    }

    /// <summary>Generated port stubs in Support/Ports report nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PortStubsInConfiguredFolderPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = TestStubModel(temp.Path, null);
        WriteSource(TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests", "Support", "Ports", "ReceiptPortStub.generated.cs"),
            "namespace Library.IntegrationTests.Support.Ports;\n\npublic sealed class ReceiptPortStub\n{\n}\n");
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests", "Support", "Ports", "FaultInjectingReceiptPortStub.generated.cs"),
            "namespace Library.IntegrationTests.Support.Ports;\n\npublic sealed class FaultInjectingReceiptPortStub\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>Generated port stubs outside every port stub folder report the stub folders.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PortStubsOutsideStubFoldersReportDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = TestStubModel(temp.Path, "apps/api/tests/Library.IntegrationTests/Spending/PortStubs");
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests", "Spending", "Expenses", "SubmitExpense", "ReceiptPortStub.generated.cs"),
            "namespace Library.IntegrationTests.Spending.Expenses.SubmitExpense;\n\npublic sealed partial class ReceiptPortStub\n{\n}\n");
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests", "Spending", "Expenses", "SubmitExpense", "FaultInjectingReceiptPortStub.generated.cs"),
            "namespace Library.IntegrationTests.Spending.Expenses.SubmitExpense;\n\npublic sealed partial class FaultInjectingReceiptPortStub\n{\n}\n");

        var drift = ClosedTestDrift(model);
        Assert.Contains(drift, finding => finding.Message.Contains("ReceiptPortStub.generated.cs", StringComparison.Ordinal) && finding.Message.Contains("is a generated port stub", StringComparison.Ordinal));
        Assert.Contains(drift, finding => finding.Message.Contains("FaultInjectingReceiptPortStub.generated.cs", StringComparison.Ordinal) && finding.Message.Contains("is a generated port stub", StringComparison.Ordinal));
    }

    /// <summary>A generated port stub in Support/Ports reports nothing without a portStubPath option.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void PortStubInSupportPortsPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = TestStubModel(temp.Path, null);
        WriteSource(TestFile(temp.Path, "Library.IntegrationTests", "Library.IntegrationTests.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests", "Support", "Ports", "ReceiptPortStub.generated.cs"),
            "namespace Library.IntegrationTests.Support.Ports;\n\npublic sealed partial class ReceiptPortStub\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>Generated port stubs in Support/Ports pass the test mirror check.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ConfiguredPortStubFolderPassesTestMirrorCheck()
    {
        using var temp = TestCli.Temp("placement");
        var model = TestStubModel(temp.Path, null);
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests", "Support", "Ports", "ReceiptPortStub.generated.cs"),
            "namespace Library.IntegrationTests.Support.Ports;\n\npublic sealed class ReceiptPortStub\n{\n}\n");

        Assert.Empty(TestDrift(model));
    }

    /// <summary>A bare Tests file in a project outside the closed list reports no closed test suffix, so no project name skips the suffix rule.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void BareTestFileInUnlistedProjectReportsNoClosedSuffix()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            TestFile(temp.Path, "Library.Legacy.Tests", "Spending", "Expenses", "SubmitExpense", "BorrowCopyTests.cs"),
            "namespace Library.Legacy.Tests.Spending.Expenses.SubmitExpense;\n\npublic sealed class BorrowCopyTests\n{\n}\n");

        Assert.Contains(TestDrift(model), finding => finding.Message.Contains("carries no closed test suffix in 'BorrowCopyTests'", StringComparison.Ordinal));
    }

    /// <summary>A bare Tests file in a per-module UnitTests project reports no closed test suffix.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void BareTestFileInUnitTestsProjectReportsNoClosedSuffix()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            TestFile(temp.Path, "Library.Spending.UnitTests", "Expenses", "BorrowCopyTests.cs"),
            "namespace Library.Spending.UnitTests.Expenses;\n\npublic sealed class BorrowCopyTests\n{\n}\n");

        Assert.Contains(TestDrift(model), finding => finding.Message.Contains("carries no closed test suffix in 'BorrowCopyTests'", StringComparison.Ordinal));
    }

    /// <summary>A closed suffix file in a project outside the closed list passes the test placement check, which owns file names and not the project list.</summary>
    /// <proves>litespec/packs/dotnet/testing#use-test-and-support-role-suffixes</proves>
    [Fact]
    public void ClosedSuffixFileInUnlistedProjectPassesTestPlacement()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            TestFile(temp.Path, "Library.Legacy.Tests", "Spending", "Expenses", "SubmitExpense", "SubmitExpenseScenarioTests.cs"),
            "namespace Library.Legacy.Tests.Spending.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseScenarioTests\n{\n}\n");

        Assert.Empty(TestDrift(model));
    }

    /// <summary>Test project folders outside the closed explicit-plane list, under a legacy name and under a retired Domain Tests name, report the closed list.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void UnlistedTestProjectFoldersReportClosedListDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            TestFile(temp.Path, "Library.Legacy.Tests", "Spending", "Expenses", "SubmitExpense", "SubmitExpenseScenarioTests.cs"),
            "namespace Library.Legacy.Tests.Spending.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseScenarioTests\n{\n}\n");
        WriteSource(
            TestFile(temp.Path, "Library.Spending.Domain.Tests", "Expenses", "ExpenseDomainTests.cs"),
            "namespace Library.Spending.Domain.Tests.Expenses;\n\npublic sealed class ExpenseDomainTests\n{\n}\n");

        var drift = ClosedTestDrift(model);
        Assert.Contains(drift, finding => finding.Message.Contains("Folder 'apps/api/tests/Library.Legacy.Tests' is a test project outside the closed test project list", StringComparison.Ordinal));
        Assert.Contains(drift, finding => finding.Message.Contains("Folder 'apps/api/tests/Library.Spending.Domain.Tests' is a test project outside the closed test project list", StringComparison.Ordinal));
    }

    /// <summary>A module with a Domain folder and no per-module UnitTests project reports the missing project.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ModuleWithDomainFolderWithoutUnitTestsProjectReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Domain", "Expenses", "Expense.cs"),
            "namespace Library.Spending.Domain.Expenses;\n\npublic sealed class Expense\n{\n}\n");

        Assert.Contains(ClosedTestDrift(model), finding => finding.Message.Contains("Module 'Spending' has a Domain folder but no 'Library.Spending.UnitTests' test project", StringComparison.Ordinal));
    }

    /// <summary>A module with a Domain folder and its per-module UnitTests project reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ModuleWithDomainFolderAndUnitTestsProjectPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            ModuleFile(temp.Path, "Domain", "Expenses", "Expense.cs"),
            "namespace Library.Spending.Domain.Expenses;\n\npublic sealed class Expense\n{\n}\n");
        WriteSource(TestFile(temp.Path, "Library.Spending.UnitTests", "Library.Spending.UnitTests.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.Spending.UnitTests", "Expenses", "ExpenseDomainTests.cs"),
            "namespace Library.Spending.UnitTests.Expenses;\n\npublic sealed class ExpenseDomainTests\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>A flat ArchitectureTests file at the ArchitectureTests project root reports nothing in either test check.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void ArchitectureTestsProjectWithFlatFilePasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(TestFile(temp.Path, "Library.ArchitectureTests", "Library.ArchitectureTests.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.ArchitectureTests", "LayerBoundaryArchitectureTests.cs"),
            "namespace Library.ArchitectureTests;\n\npublic sealed class LayerBoundaryArchitectureTests\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
        Assert.Empty(TestDrift(model));
    }

    /// <summary>A Kernel UnitTests project with its Domain folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void KernelUnitTestsProjectPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(TestFile(temp.Path, "Library.Kernel.UnitTests", "Library.Kernel.UnitTests.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.Kernel.UnitTests", "Domain", "MoneyDomainTests.cs"),
            "namespace Library.Kernel.UnitTests.Domain;\n\npublic sealed class MoneyDomainTests\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>A rulebook UnitTests project with its jurisdiction folder and Generated folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void RulebookUnitTestsProjectPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel", "Library.Travel.csproj"), "<Project></Project>\n");
        WriteSource(TestFile(temp.Path, "Library.Travel.UnitTests", "Library.Travel.UnitTests.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.Travel.UnitTests", "Travel", "TravelRatesDomainTests.cs"),
            "namespace Library.Travel.UnitTests.Travel;\n\npublic sealed class TravelRatesDomainTests\n{\n}\n");
        WriteSource(
            TestFile(temp.Path, "Library.Travel.UnitTests", "Generated", "TravelCalculationExamples.generated.cs"),
            "namespace Library.Travel.UnitTests.Generated;\n\npublic sealed partial class TravelCalculationExamples\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>Aspire deployment projects under either deploy folder and the ServiceDefaults project under <c>src/</c> report no solution drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DeploymentProjectsUnderDeployFoldersPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            Path.Combine(temp.Path, "deploy", "Library.AppHost", "Library.AppHost.csproj"),
            "<Project></Project>\n");
        WriteSource(
            Path.Combine(temp.Path, "deploy", "Library.ServiceDefaults", "Library.ServiceDefaults.csproj"),
            "<Project></Project>\n");
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "deploy", "Library.AppHost", "Library.AppHost.csproj"),
            "<Project></Project>\n");
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "src", "Library.ServiceDefaults", "Library.ServiceDefaults.csproj"),
            "<Project></Project>\n");

        var drift = ClosedDrift(model);
        Assert.DoesNotContain(drift, finding => finding.Message.Contains("Library.AppHost.csproj", StringComparison.Ordinal));
        Assert.DoesNotContain(drift, finding => finding.Message.Contains("Library.ServiceDefaults.csproj", StringComparison.Ordinal));
    }

    /// <summary>An Aspire deployment project under <c>deploy/</c> that names another product reports the product deployment projects.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void DeploymentProjectForAnotherProductUnderDeployReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            Path.Combine(temp.Path, "deploy", "Other.AppHost", "Other.AppHost.csproj"),
            "<Project></Project>\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("deploy/Other.AppHost/Other.AppHost.csproj", StringComparison.Ordinal) && finding.Message.Contains("names no deployment project of 'Library'", StringComparison.Ordinal));
    }

    /// <summary>Rulebook model and set projects under both <c>Rulebooks/</c> and <c>src/Rulebooks/</c> report no solution drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void RulebookProjectsUnderBothRulebooksRootsPass()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "Rulebooks", "Library.Travel", "Library.Travel.csproj"),
            "<Project></Project>\n");
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "Rulebooks", "Library.Travel.Default", "Library.Travel.Default.csproj"),
            "<Project></Project>\n");
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel", "Library.Travel.csproj"),
            "<Project></Project>\n");
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "src", "Rulebooks", "Library.Travel.Default", "Library.Travel.Default.csproj"),
            "<Project></Project>\n");

        var drift = ClosedDrift(model);
        Assert.DoesNotContain(drift, finding => finding.Message.Contains("Library.Travel.csproj", StringComparison.Ordinal));
        Assert.DoesNotContain(drift, finding => finding.Message.Contains("Library.Travel.Default.csproj", StringComparison.Ordinal));
    }

    /// <summary>A declared module project with no Contracts sibling, and the same module with one, both report no solution drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ModuleProjectWithoutContractsSiblingPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Spending", "Library.Spending.csproj"),
            "<Project></Project>\n");

        Assert.DoesNotContain(ClosedDrift(model), finding => finding.Message.Contains("Library.Spending.csproj", StringComparison.Ordinal));

        WriteSource(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Spending.Contracts", "Library.Spending.Contracts.csproj"),
            "<Project></Project>\n");

        Assert.DoesNotContain(ClosedDrift(model), finding => finding.Message.Contains("Library.Spending.Contracts.csproj", StringComparison.Ordinal));
    }

    /// <summary>An IntegrationTests TestKit project with its Host folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void IntegrationTestKitProjectPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        WriteSource(TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Library.IntegrationTests.TestKit.csproj"), "<Project></Project>\n");
        WriteSource(
            TestFile(temp.Path, "Library.IntegrationTests.TestKit", "Host", "ComposedTestHost.cs"),
            "namespace Library.IntegrationTests.TestKit.Host;\n\npublic sealed class ComposedTestHost\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>A WithheldTests project under the withheld proof folder with its project file and module folder reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/testing#keep-closed-test-folder-sets</proves>
    [Fact]
    public void WithheldTestsProjectInWithheldFolderPasses()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        var project = Path.Combine(temp.Path, ".litespec", "proof", "withheld", "Library.WithheldTests");
        WriteSource(Path.Combine(project, "Library.WithheldTests.csproj"), "<Project></Project>\n");
        WriteSource(
            Path.Combine(project, "Spending", "ExpenseWithheldTests.cs"),
            "namespace Library.WithheldTests.Spending;\n\npublic sealed class ExpenseWithheldTests\n{\n}\n");

        Assert.Empty(ClosedTestDrift(model));
    }

    /// <summary>Runs the closed folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> ClosedDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Runs the backend placement check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> BackendDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        BackendPlacementChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Runs the identifier placement check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> IdentifierDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        IdentifierPlacementChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Runs the test placement check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> TestDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        TestPlacementChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>Runs the closed test folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> ClosedTestDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedTestFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>A model with the single modules project and the spending module, expense aggregate and submit expense use case.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel BackendModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command"}""", root));

        return model;
    }

    /// <summary>A model with the web frontend and the spending module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel FrontendModel(string root)
    {
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"frontends\": [{\"name\": \"web\", \"path\": \"apps/web\", \"platform\": \"svelte\"}], \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));

        return model;
    }

    /// <summary>A model with the spending module and an external-systems sync target naming its port stub folder when one is given.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="portStubPath">The portStubPath option value, or null for no sync target.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel TestStubModel(string root, string? portStubPath)
    {
        var sync = portStubPath is null
            ? ""
            : ", \"sync\": [{\"kind\": \"external-systems\", \"stack\": \"dotnet\", \"path\": \"apps/api/src/Library.Modules/{Module}/Ports\", \"portStubPath\": \"" + portStubPath + "\"}]";
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}" + sync + ", \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"platform\": \"apps/api/src/Library.Platform\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(Rec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(Rec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
        model.Records.Add(Rec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command"}""", root));

        return model;
    }

    /// <summary>Writes one receipt PDF port with the interface file name and type name given, its two signature types in Models, and its adapter folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="fileName">The interface file name.</param>
    /// <param name="typeName">The interface type name.</param>
    static void WritePort(string root, string fileName, string typeName)
    {
        var port = ModuleFile(root, "Ports", "ReceiptPdf");
        WriteSource(
            Path.Combine(port, fileName),
            "namespace Library.Spending.Ports.ReceiptPdf;\n\npublic interface " + typeName + "\n{\n    RenderedReceipt Render(RenderOrder order);\n}\n");
        WriteSource(
            Path.Combine(port, "Models", "RenderOrder.cs"),
            "namespace Library.Spending.Ports.ReceiptPdf.Models;\n\npublic sealed record RenderOrder(Guid ExpenseId);\n");
        WriteSource(
            Path.Combine(port, "Models", "RenderedReceipt.cs"),
            "namespace Library.Spending.Ports.ReceiptPdf.Models;\n\npublic sealed record RenderedReceipt(byte[] Bytes);\n");
        Directory.CreateDirectory(ModuleFile(root, "Infrastructure", "ReceiptPdf"));
    }

    /// <summary>Writes one Application use case folder with its handler, its command in Inputs, and one more file in the part folder given.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="part">The part folder name.</param>
    /// <param name="fileName">The extra file name.</param>
    /// <param name="typeName">The extra type name.</param>
    static void WriteApplicationUseCase(string root, string part, string fileName, string typeName)
    {
        var useCase = ModuleFile(root, "Application", "UseCases", "Expenses", "SubmitExpense");
        WriteSource(
            Path.Combine(useCase, "SubmitExpenseHandler.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseHandler\n{\n}\n");
        WriteSource(
            Path.Combine(useCase, "Inputs", "SubmitExpenseCommand.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand;\n");

        if (!string.Equals(fileName, "SubmitExpenseCommand.cs", StringComparison.Ordinal))
        {
            WriteSource(
                Path.Combine(useCase, part, fileName),
                "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense." + part + ";\n\npublic sealed record " + typeName + ";\n");
        }
    }

    /// <summary>One file under the spending module of the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the spending module.</param>
    /// <returns>The full path to the file.</returns>
    static string ModuleFile(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules", "Spending" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One file under the web frontend.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the frontend root.</param>
    /// <returns>The full path to the file.</returns>
    static string FrontendFile(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "web" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One file under a named test project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="project">The test project folder name.</param>
    /// <param name="segments">The path segments under the test project.</param>
    /// <returns>The full path to the file.</returns>
    static string TestFile(string root, string project, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "tests", project };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>Writes one source file with the text as given.</summary>
    /// <param name="file">The full path of the file to write.</param>
    /// <param name="text">The file contents.</param>
    static void WriteSource(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    /// <summary>One marked element carrying an implements mark.</summary>
    /// <param name="kind">The element kind.</param>
    /// <param name="className">The element class name.</param>
    /// <param name="file">The file the element sits in.</param>
    /// <param name="recordId">The record identifier the mark names.</param>
    /// <returns>The marked element.</returns>
    static MarkedElement Marked(CodeKind kind, string className, string file, string recordId) =>
        new(kind, className, null, file, 3, [new CodeMark(recordId, MarkStyle.Xml, MarkVerb.Implements, file, 1)], InTests: false);

    /// <summary>One record with its module and folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="module">The module name, or empty outside a module.</param>
    /// <param name="under">The folder segments under the module folder, or empty.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <returns>The record.</returns>
    static LiteSpec.Cli.Model.Records.Record Rec(string type, string id, string module, string under, string json, string root)
    {
        using var document = JsonDocument.Parse(json);
        var folder = module.Length == 0 ? "" : $".litespec/behavior/modules/{module}" + (under.Length == 0 ? "" : "/" + under);

        return new LiteSpec.Cli.Model.Records.Record
        {
            Type = type,
            Id = id,
            Folder = folder,
            Module = module.Length == 0 ? null : module,
            Title = id,
            File = Path.Combine(root, ".litespec", "spending.yaml"),
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }

    /// <summary>Generated actor root files inside an Application use-case folder pass placement just like their non-generated counterparts, while misplaced generated message files still drift.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void GeneratedActorRootFilesInApplicationUseCaseFolderPassPlacement()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);

        foreach (var fileName in new[]
        {
            "SubmitExpenseCommandHandler.generated.cs",
            "SubmitExpenseQueryHandler.generated.cs",
            "SubmitExpenseValidator.generated.cs",
            "SubmitExpenseCommandParser.generated.cs",
            "SubmitExpenseQueryParser.generated.cs",
            "SubmitExpenseMappings.generated.cs",
            "SubmitExpenseContext.generated.cs",
            "SubmitExpenseContextLoader.generated.cs",
        })
        {
            WriteSource(
                ModuleFile(temp.Path, "Application", "UseCases", "Expenses", "SubmitExpense", fileName),
                "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\ninternal sealed partial class FixtureActor { }\n");
        }

        Assert.Empty(ClosedDrift(model));

        WriteSource(
            ModuleFile(temp.Path, "Application", "UseCases", "Expenses", "SubmitExpense", "SubmitExpenseCommand.generated.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\ninternal sealed partial record SubmitExpenseCommand;\n");

        Assert.Contains(ClosedDrift(model), finding => finding.Message.Contains("belongs in 'Inputs/'", StringComparison.Ordinal));
    }

    /// <summary>WebApi Requests accepts QueryString part files and Application Reactions OnFact folders accept Mappings files.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void QueryStringPartsInRequestsAndMappingsInReactionsPassPlacement()
    {
        using var temp = TestCli.Temp("placement");
        var model = BackendModel(temp.Path);
        model.Records.Add(Rec("domain-event", "domain-event/expense.expense-submitted", "spending", "aggregates/expenses/domain-events/expense-submitted", """{"title": "Expense Submitted"}""", temp.Path));
        model.Records.Add(Rec("reaction", "reaction/spending.submit-on-expense-submitted", "spending", "reactions/submit-on-expense-submitted", """{"triggeredBy": ["domain-event/expense.expense-submitted"]}""", temp.Path));

        WriteSource(
            ModuleFile(temp.Path, "WebApi", "Expenses", "SubmitExpense", "Requests", "SubmitExpenseQueryString.generated.cs"),
            "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Requests;\n\ninternal sealed partial record SubmitExpenseQueryString;\n");
        WriteSource(
            ModuleFile(temp.Path, "WebApi", "Expenses", "SubmitExpense", "Requests", "SubmitExpenseQueryStringFilterRow.generated.cs"),
            "namespace Library.Spending.WebApi.Expenses.SubmitExpense.Requests;\n\ninternal sealed partial record SubmitExpenseQueryStringFilterRow;\n");
        WriteSource(
            ModuleFile(temp.Path, "Application", "Reactions", "OnExpenseSubmitted", "SubmitOnExpenseSubmittedEventHandler.generated.cs"),
            "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\ninternal sealed partial class SubmitOnExpenseSubmittedEventHandler;\n");
        WriteSource(
            ModuleFile(temp.Path, "Application", "Reactions", "OnExpenseSubmitted", "ExpenseSubmittedMappings.cs"),
            "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\ninternal static class ExpenseSubmittedMappings;\n");

        Assert.Empty(ClosedDrift(model));
    }
}
