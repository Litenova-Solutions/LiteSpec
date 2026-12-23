using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Application;

/// <summary>Tests for LS2091, duplicate cross-module readers and Ports model types.</summary>
public sealed class DuplicateCrossModuleReaderAnalyzerTests
{
    /// <summary>The bridge declaring the shop Loans owner-side contract reader.</summary>
    private const string Bridge = """
        {
          "schemaVersion": 2,
          "modules": ["shop", "inventory"],
          "useCases": [],
          "events": [],
          "reactions": [],
          "generatedTypes": [],
          "sanctionedPartials": [],
          "customHandlers": [],
          "endpoints": [],
          "crossModuleReaders": [
            {
              "readModelId": "read-model/shop.loan",
              "ownerModule": "shop",
              "interfaceType": "ILoanReader",
              "implementationType": "EfCoreLoanReader"
            }
          ],
          "readerRegistrations": []
        }
        """;

    /// <summary>LS2091 reports a consumer-side reader port that duplicates the owner-side contract reader.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 reports a consumer-side reader port duplicating the contract reader")]
    public Task ReportsAConsumerSideReaderPortDuplicatingTheContractReader() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Application/Ports/ILoanReader.cs", """
                    namespace Shop.Inventory.Application.Ports;

                    public interface {|LS2091:ILoanReader|}
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Inventory");

    /// <summary>LS2091 reports a Ports model type whose name collides with the generated contract reader implementation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 reports a Ports type colliding with the generated reader implementation")]
    public Task ReportsAPortsTypeCollidingWithTheGeneratedReaderImplementation() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Application/Ports/EfCoreLoanReader.cs", """
                    namespace Shop.Inventory.Application.Ports;

                    public sealed class {|LS2091:EfCoreLoanReader|}
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Inventory");

    /// <summary>LS2091 reports a Ports model type whose name collides with the generated contract read model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 reports a Ports type colliding with the generated read model")]
    public Task ReportsAPortsTypeCollidingWithTheGeneratedReadModel() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Ports/Loan.cs", """
                    namespace Shop.Inventory.Ports;

                    public sealed record {|LS2091:Loan|}(string Id);
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Inventory");

    /// <summary>LS2091 stays quiet for a Ports reader the bridge never declares.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 stays quiet for a Ports reader the bridge never declares")]
    public Task StaysQuietForAPortsReaderTheBridgeNeverDeclares() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Application/Ports/IStockReader.cs", """
                    namespace Shop.Inventory.Application.Ports;

                    public interface IStockReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Inventory");

    /// <summary>LS2091 stays quiet without a model bridge.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 stays quiet without a model bridge")]
    public Task StaysQuietWithoutAModelBridge() =>
        Verify.AnalyzerAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Application/Ports/ILoanReader.cs", """
                    namespace Shop.Inventory.Application.Ports;

                    public interface ILoanReader
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Inventory");

    /// <summary>LS2091 stays quiet inside a contracts project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 stays quiet inside a contracts project")]
    public Task StaysQuietInsideAContractsProject() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Shop.Contracts/Ports/ILoanReader.cs", """
                    namespace Shop.Shop.Contracts.Ports;

                    public interface ILoanReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Shop.Contracts");

    /// <summary>LS2091 stays quiet for a generated Ports declaration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 stays quiet for a generated Ports declaration")]
    public Task StaysQuietForAGeneratedPortsDeclaration() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Application/Ports/ILoanReader.generated.cs", """
                    namespace Shop.Inventory.Application.Ports;

                    public interface ILoanReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Inventory");

    /// <summary>LS2091 stays quiet in a test project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts</proves>
    [Fact(DisplayName = "LS2091 stays quiet in a test project")]
    public Task StaysQuietInATestProject() =>
        Verify.AnalyzerWithRecordsAsync<DuplicateCrossModuleReaderAnalyzer>(
            [
                ("Shop.Inventory/Application/Ports/ILoanReader.cs", """
                    namespace Shop.Inventory.Application.Ports;

                    public interface ILoanReader
                    {
                    }
                    """),
            ],
            [(".litespec/generated/litespec-model.json", Bridge)],
            assemblyName: "Shop.Inventory.Tests");
}
