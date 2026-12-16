using System.Globalization;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Generation;

/// <summary>Tests that faceted marks never reach the generated registry, and that LS5011 sits on a mark.</summary>
public sealed class RegistryFacetTests
{
    /// <summary>A handler carrying a faceted mark adds no message entry, grant or marked type id.</summary>
    /// <proves>litespec/packs/dotnet/stack#generate-runtime-values-from-the-records</proves>
    [Fact(DisplayName = "A handler carrying a faceted mark adds no message entry, grant or marked type id")]
    public void FacetedHandlerMarkStaysOutOfTheRegistry()
    {
        var run = GeneratorVerify.Run(
            RecordPages.Sources("""
                namespace Shop.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed record SubmitExpenseCommand(string ExpenseId);

                /// <implements>use-case/spending.submit-expense#inputs</implements>
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, object>
                {
                }
                """),
            RecordPages.Files(
                "xml",
                ("submit-expense.yaml", RecordPages.UseCasePage("use-case/spending.submit-expense", "permission/submit-expense"))));

        Assert.True(run.Sources.TryGetValue("LiteSpecRegistry.g.cs", out var registry), "The registry source is missing.");
        Assert.DoesNotContain("#inputs", registry, StringComparison.Ordinal);
        Assert.DoesNotContain("[typeof(global::Shop.Spending.SubmitExpenseCommand)]", registry, StringComparison.Ordinal);
        Assert.DoesNotContain("[\"use-case/spending.submit-expense\"] = \"permission/submit-expense\"", registry, StringComparison.Ordinal);
        Assert.Contains("private static readonly System.Collections.Generic.IReadOnlyDictionary<System.Type, string> MessageUseCases = new System.Collections.Generic.Dictionary<System.Type, string>();", registry, StringComparison.Ordinal);
        Assert.Contains("public static readonly System.Collections.Generic.IReadOnlyDictionary<string, string> UseCaseGrants = new System.Collections.Generic.Dictionary<string, string>();", registry, StringComparison.Ordinal);
        Assert.Empty(run.ReportedDiagnostics);
        Assert.True(run.CompileErrors.Count == 0, "The generated code does not compile:\n" + string.Join("\n", run.CompileErrors));
    }

    /// <summary>An endpoint carrying a faceted mark adds no operation entry.</summary>
    /// <proves>litespec/packs/dotnet/stack#generate-runtime-values-from-the-records</proves>
    [Fact(DisplayName = "An endpoint carrying a faceted mark adds no operation entry")]
    public void FacetedEndpointMarkAddsNoOperationEntry()
    {
        var run = GeneratorVerify.Run(
            RecordPages.Sources("""
                namespace Shop.Spending;

                public interface IEndpoint;

                /// <implements>use-case/spending.submit-expense#route</implements>
                internal sealed class SubmitExpenseEndpoint : IEndpoint
                {
                }
                """),
            RecordPages.Files(
                "xml",
                ("submit-expense.yaml", RecordPages.UseCasePage("use-case/spending.submit-expense", "permission/submit-expense"))));

        Assert.True(run.Sources.TryGetValue("LiteSpecRegistry.g.cs", out var registry), "The registry source is missing.");
        Assert.DoesNotContain("#route", registry, StringComparison.Ordinal);
        Assert.DoesNotContain("[\"SubmitExpense\"] = \"use-case/spending.submit-expense\"", registry, StringComparison.Ordinal);
        Assert.Empty(run.ReportedDiagnostics);
        Assert.True(run.CompileErrors.Count == 0, "The generated code does not compile:\n" + string.Join("\n", run.CompileErrors));
    }

    /// <summary>Two handlers of one message report LS5011 on the second handler's mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Two handlers of one message report LS5011 on the second handler's mark")]
    public void TwoHandlersReportLS5011AtTheSecondHandlersMark()
    {
        var run = GeneratorVerify.Run(
            RecordPages.Sources("""
                namespace Shop.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed record SubmitExpenseCommand(string ExpenseId);

                /// <implements>use-case/spending.submit-expense</implements>
                internal sealed class FirstCommandHandler : ICommandHandler<SubmitExpenseCommand, object>
                {
                }

                /// <implements>use-case/spending.approve-expense</implements>
                internal sealed class SecondCommandHandler : ICommandHandler<SubmitExpenseCommand, object>
                {
                }
                """),
            RecordPages.Files(
                "xml",
                ("submit-expense.yaml", RecordPages.UseCasePage("use-case/spending.submit-expense", "permission/submit-expense")),
                ("approve-expense.yaml", RecordPages.UseCasePage("use-case/spending.approve-expense", "permission/approve-expense"))));

        var diagnostic = Assert.Single(run.ReportedDiagnostics);
        Assert.Equal("LS5011", diagnostic.Id);
        Assert.Contains("global::Shop.Spending.SubmitExpenseCommand", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.NotNull(diagnostic.Location.SourceTree);
        var text = diagnostic.Location.SourceTree!.GetText(TestContext.Current.CancellationToken).ToString();
        var marked = text.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);
        Assert.Equal("use-case/spending.approve-expense", marked);
    }
}
