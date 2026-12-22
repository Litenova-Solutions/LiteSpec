using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3003, one primary top-level type per file.</summary>
public sealed class FileTypeNameAnalyzerTests
{
    /// <summary>LS3003 accepts a file named after its type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 accepts a file named after its type")]
    public Task AcceptsAFileNamedAfterItsType() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/OrderId.cs", """
                using System;

                namespace Shop.Orders;

                public readonly record struct OrderId(Guid Value);
                """)]);

    /// <summary>LS3003 reports a type that differs from its file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a type that differs from its file")]
    public Task ReportsATypeThatDiffersFromItsFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.cs", """
                namespace Shop.Orders;

                public sealed class {|LS3003:Customer|} { }
                """)]);

    /// <summary>LS3003 reports the second and later types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports the second and later types")]
    public Task ReportsTheSecondAndLaterTypes() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.cs", """
                namespace Shop.Orders
                {
                    public sealed class Order { }

                    public sealed class {|LS3003:AuditEntry|} { }

                    public sealed class {|LS3003:OrderHelper|} { }
                }
                """)]);

    /// <summary>LS3003 reports the first type too when it differs from its file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports the first type too when it differs from its file")]
    public Task ReportsTheFirstTypeTooWhenItDiffersFromItsFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.cs", """
                namespace Shop.Orders;

                public sealed class {|LS3003:Customer|} { }

                public sealed class {|LS3003:AuditEntry|} { }
                """)]);

    /// <summary>LS3003 ignores a file-scoped companion of the primary type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a file-scoped companion of the primary type")]
    public Task IgnoresAFileScopedCompanionOfThePrimaryType() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.cs", """
                namespace Shop.Orders;

                public sealed class Order { }

                file sealed class OrderHelper { }
                """)]);

    /// <summary>LS3003 accepts a partial class in a dotted file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 accepts a partial class in a dotted file")]
    public Task AcceptsAPartialClassInADottedFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.Validation.cs", """
                namespace Shop.Orders;

                public sealed partial class Order
                {
                    public void Validate() { }
                }
                """)]);

    /// <summary>LS3003 accepts partial declarations of one type across files.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 accepts partial declarations of one type across files")]
    public Task AcceptsPartialDeclarationsOfOneTypeAcrossFiles() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [
                ("Shop.Spending/Domain/Order.cs", """
                    namespace Shop.Orders;

                    public sealed partial class Order
                    {
                        public int Id { get; }
                    }
                    """),
                ("Shop.Spending/Domain/Order.Validation.cs", """
                    namespace Shop.Orders;

                    public sealed partial class Order
                    {
                        public void Validate() { }
                    }
                    """),
            ]);

    /// <summary>LS3003 ignores nested types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores nested types")]
    public Task IgnoresNestedTypes() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.cs", """
                namespace Shop.Orders;

                public sealed class Order
                {
                    private sealed class Validator { }
                }
                """)]);

    /// <summary>LS3003 ignores a file with no types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a file with no types")]
    public Task IgnoresAFileWithNoTypes() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Usings.cs", """
                global using System;
                global using System.Threading.Tasks;
                """)]);

    /// <summary>LS3003 ignores generic arity in the type name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores generic arity in the type name")]
    public Task IgnoresGenericArityInTheTypeName() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Cache.cs", """
                namespace Shop.Orders;

                public sealed class Cache<T> { }
                """)]);

    /// <summary>LS3003 reports a delegate that differs from its file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a delegate that differs from its file")]
    public Task ReportsADelegateThatDiffersFromItsFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.cs", """
                namespace Shop.Orders;

                public delegate void {|LS3003:OrderPlaced|}(int orderId);
                """)]);

    /// <summary>LS3003 accepts one matching type per file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 accepts one matching type per file")]
    public Task AcceptsOneMatchingTypePerFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [
                ("Shop.Spending/Domain/Order.cs", """
                    namespace Shop.Orders;

                    public sealed class Order { }
                    """),
                ("Shop.Spending/Domain/Customer.cs", """
                    namespace Shop.Orders;

                    public sealed class Customer { }
                    """),
            ]);

    /// <summary>LS3003 ignores a breach in a file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a breach in a file the layer rules cannot place")]
    public Task IgnoresABreachInAnUnplacedFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Order.cs", """
                namespace Shop.Orders;

                public sealed class Customer { }
                """)], assemblyName: "Shop.Unknown");

    /// <summary>LS3003 accepts nested payload records inside a Domain event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 accepts nested payload records inside a Domain event")]
    public Task AcceptsNestedPayloadRecordsInsideAnEvent() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/OrderPlacedDomainEvent.cs", """
                namespace Shop.Orders;

                public sealed record OrderPlacedDomainEvent(string Note)
                {
                    public sealed record LineKept(string Sku);

                    public sealed record LineFact(int Quantity);
                }
                """)]);

    /// <summary>LS3003 reports a second top-level event beside the primary event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a second top-level event beside the primary event")]
    public Task ReportsASecondTopLevelEventBesideThePrimaryEvent() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/OrderPlacedDomainEvent.cs", """
                namespace Shop.Orders;

                public sealed record OrderPlacedDomainEvent(string Note) { }

                public sealed record {|LS3003:OrderLineKept|}(string Sku) { }
                """)]);

    /// <summary>LS3003 ignores EF Core timestamped migration files under Migrations.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores EF Core timestamped migration files under Migrations")]
    public Task IgnoresEfCoreTimestampedMigrationFilesUnderMigrations() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Platform/Persistence/Migrations/20261115090000_InitialCreate.cs", """
                namespace Shop.Platform.Persistence.Migrations;

                public partial class InitialCreate { }
                """)], assemblyName: "Shop.Platform");

    /// <summary>LS3003 accepts a generated sync file whose stem matches its one primary type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 accepts a generated sync file whose stem matches its one primary type")]
    public Task AcceptsAGeneratedSyncFileWhoseStemMatchesItsType() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Order { }
                """)]);

    /// <summary>LS3003 reports a second top-level type in a generated sync file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a second top-level type in a generated sync file")]
    public Task ReportsASecondTopLevelTypeInAGeneratedSyncFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Order { }

                public sealed class {|LS3003:AuditEntry|} { }
                """)]);

    /// <summary>LS3003 reports a generated sync file whose primary type differs from its stem.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a generated sync file whose primary type differs from its stem")]
    public Task ReportsAGeneratedSyncFileWhoseTypeDiffersFromItsStem() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class {|LS3003:Customer|} { }
                """)]);

    /// <summary>LS3003 ignores a file ending in the compiler generated ending.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a file ending in the compiler generated ending")]
    public Task IgnoresAFileEndingInTheCompilerGeneratedEnding() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.g.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Customer { }
                """)]);

    /// <summary>LS3003 ignores a file outside the generated sync ending that carries an auto-generated header with multiple top-level types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a file outside the generated sync ending that carries an auto-generated header with multiple top-level types")]
    public Task IgnoresANonGeneratedSyncFileCarryingAnAutoGeneratedHeader() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Infrastructure/Generated/ClientContract.cs", """
                // <auto-generated>
                namespace Shop.Spending.Infrastructure.Generated;

                public sealed class LibraryLoan { }

                public sealed class LibraryBorrower { }
                """)]);

    /// <summary>LS3003 reports a second top-level type in a generated sync file carrying an auto-generated header.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a second top-level type in a generated sync file carrying an auto-generated header")]
    public Task ReportsASecondTopLevelTypeInAGeneratedSyncFileWithAnAutoGeneratedHeader() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Invoice.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Invoice { }

                public sealed class {|LS3003:InvoiceLine|} { }
                """)]);

    /// <summary>LS3003 reports a generated sync handler file at the project root by its role suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a generated sync handler file at the project root by its role suffix")]
    public Task ReportsAGeneratedSyncHandlerFileAtTheProjectRoot() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("PlaceOrderCommandHandler.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class {|LS3003:Customer|} { }
                """)]);

    /// <summary>LS3003 ignores a generated sync file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a generated sync file the layer rules cannot place")]
    public Task IgnoresAGeneratedSyncFileTheLayerRulesCannotPlace() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Customer { }
                """)], assemblyName: "Shop.Unknown");

    /// <summary>LS3003 reports a nested type inside a generated sync file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a nested type inside a generated sync file")]
    public Task ReportsANestedTypeInsideAGeneratedSyncFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Order
                {
                    private sealed class {|LS3003:Validator|} { }
                }
                """)]);

    /// <summary>LS3003 reports a nested payload record inside a generated sync domain event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports a nested payload record inside a generated sync domain event")]
    public Task ReportsANestedPayloadRecordInsideAGeneratedSyncDomainEvent() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/OrderPlacedDomainEvent.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed record OrderPlacedDomainEvent(string Note)
                {
                    public sealed record {|LS3003:LineKept|}(string Sku);
                }
                """)]);

    /// <summary>LS3003 reports every nested type kind inside a generated sync file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 reports every nested type kind inside a generated sync file")]
    public Task ReportsEveryNestedTypeKindInsideAGeneratedSyncFile() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Shop.Spending/Domain/Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Order
                {
                    public enum {|LS3003:OrderState|} { Open }

                    public interface {|LS3003:IOrderLine|} { }

                    public readonly struct {|LS3003:OrderKey|} { }

                    public sealed class {|LS3003:Outer|}
                    {
                        public sealed class {|LS3003:Inner|} { }
                    }
                }
                """)]);

    /// <summary>LS3003 ignores a nested type inside a generated sync file the layer rules cannot place.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "LS3003 ignores a nested type inside a generated sync file the layer rules cannot place")]
    public Task IgnoresANestedTypeInsideAGeneratedSyncFileTheLayerRulesCannotPlace() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            [("Order.generated.cs", """
                // <auto-generated/>
                namespace Shop.Orders;

                public sealed class Order
                {
                    private sealed class Validator { }
                }
                """)], assemblyName: "Shop.Unknown");

}
