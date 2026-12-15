using LiteSpec.Analyzers.CodeFixes;
using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.CodeFixes;

/// <summary>Tests the rename file fix: the file takes its primary type name, and no Fix All is offered.</summary>
public sealed class RenameFileToPrimaryTypeCodeFixTests
{
    /// <summary>Rename file to primary type renames a file named for another type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "Rename file to primary type renames a file named for another type")]
    public Task RenamesAFileNamedForAnotherType() =>
        Verify.CodeFixFilesAsync<FileTypeNameAnalyzer, RenameFileToPrimaryTypeCodeFixProvider>(
            [
                ("Shop.Spending/Domain/OrderFile.cs", """
                    namespace Shop.Orders;

                    public sealed class Order { }
                    """),
            ],
            [
                ("Shop.Spending/Domain/OrderFile.cs", """
                    namespace Shop.Orders;

                    public sealed class Order { }
                    """),
            ],
            "Rename file to 'Order.cs'",
            []);

    /// <summary>Rename file to primary type renames a file holding a delegate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "Rename file to primary type renames a file holding a delegate")]
    public Task RenamesAFileHoldingADelegate() =>
        Verify.CodeFixFilesAsync<FileTypeNameAnalyzer, RenameFileToPrimaryTypeCodeFixProvider>(
            [
                ("Shop.Spending/Domain/NotifierFile.cs", """
                    namespace Shop.Orders;

                    public delegate void OrderNotifier(string note);
                    """),
            ],
            [
                ("Shop.Spending/Domain/NotifierFile.cs", """
                    namespace Shop.Orders;

                    public delegate void OrderNotifier(string note);
                    """),
            ],
            "Rename file to 'OrderNotifier.cs'",
            []);

    /// <summary>Rename file to primary type skips a file-scoped helper to find the primary type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "Rename file to primary type skips a file-scoped helper to find the primary type")]
    public Task SkipsAFileScopedHelperToFindThePrimaryType() =>
        Verify.CodeFixFilesAsync<FileTypeNameAnalyzer, RenameFileToPrimaryTypeCodeFixProvider>(
            [
                ("Shop.Spending/Domain/OrderFile.cs", """
                    namespace Shop.Orders;

                    file sealed class OrderHelper { }

                    public sealed class Order { }
                    """),
            ],
            [
                ("Shop.Spending/Domain/OrderFile.cs", """
                    namespace Shop.Orders;

                    file sealed class OrderHelper { }

                    public sealed class Order { }
                    """),
            ],
            "Rename file to 'Order.cs'",
            []);

    /// <summary>A file named for its primary type reports nothing, so no fix is offered.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "A file named for its primary type reports nothing")]
    public Task IgnoresAFileNamedForItsPrimaryType() =>
        Verify.AnalyzerAsync<FileTypeNameAnalyzer>(
            """
            namespace Shop.Orders;

            public sealed class Order { }
            """, path: "Shop.Spending/Domain/Order.cs");

    /// <summary>Rename file fix offers no Fix All.</summary>
    /// <proves>litespec/packs/dotnet/naming#match-c-files-and-primary-types</proves>
    [Fact(DisplayName = "Rename file fix offers no Fix All")]
    public void OffersNoFixAll()
    {
        Assert.Null(new RenameFileToPrimaryTypeCodeFixProvider().GetFixAllProvider());
    }
}
