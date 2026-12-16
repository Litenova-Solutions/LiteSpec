using System.Reflection;
using System.Text;
using LiteSpec.Analyzers.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Generation;

/// <summary>Tests for compile-time <c>LiteSpecHostOperations</c> metadata and <c>DomainEventTranslations</c>.</summary>
public sealed class RegistryWriterTests
{
    /// <summary>A WebApi host receives compile-time OperationUseCases, OperationKinds, OperationPermissions, OperationRefusals, OperationInvalidates, and DomainEventTranslations without host-local endpoints.</summary>
    /// <proves>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</proves>
    [Fact(DisplayName = "WebApi host emits full LiteSpecHostOperations metadata from project records")]
    public void WebApiHostEmitsCompleteHostOperationsMetadata()
    {
        var sources = RecordPages.Sources("""
            namespace Claimwick.WebApi;

            internal static class Program;
            """);
        var files = RecordPages.Files(
            "xml",
            ("refusals.yaml", """
                type: refusal-set
                summary: Spending refusals.
                refusals:
                  - id: refusal/spending.receipt-missing
                    title: Receipt Missing
                    meaning: No receipt was attached to the expense.
                    category: business
                    status: 422
                  - id: refusal/spending.already-submitted
                    title: Already Submitted
                    meaning: The expense is already submitted.
                    category: conflict
                    status: 409
                """),
            ("submit-expense.yaml", """
                type: use-case
                id: use-case/spending.submit-expense
                title: Submit Expense
                kind: command
                access:
                  grant: self(permission/spending.submit-expense)
                writes:
                  - aggregate/spending.expense
                conflicts:
                  subject: expense state
                  winner: first-write
                  refusal: refusal/spending.already-submitted
                results:
                  - id: result/submit-expense.submitted
                    title: Submitted
                    outcome: success
                    meaning: The expense was submitted.
                  - id: result/submit-expense.receipt-missing
                    title: Receipt Missing
                    outcome: refusal
                    refusal: refusal/spending.receipt-missing
                """),
            ("list-expenses.yaml", """
                type: use-case
                id: use-case/spending.list-expenses
                title: List Expenses
                kind: query
                access:
                  grant: permission/spending.view-expenses
                reads:
                  - aggregate/spending.expense
                """),
            ("expense-submitted-module.yaml", """
                type: module-event
                id: module-event/spending.expense-submitted
                title: Expense Submitted
                translates: domain-event/expense.submitted
                """),
            ("expense-submitted-integration.yaml", """
                type: integration-event
                id: integration-event/expense-submitted
                title: Expense Submitted Integration
                direction: send
                translates: domain-event/expense.submitted
                """));

        var run = GeneratorVerify.Run(sources, files, assemblyName: "Claimwick.WebApi");

        Assert.False(run.Sources.ContainsKey("LiteSpecRegistry.g.cs"), "A host generates no LiteSpecRegistry.");
        Assert.True(run.Sources.TryGetValue("LiteSpecHostOperations.g.cs", out var generated), "LiteSpecHostOperations.g.cs is missing.");
        Assert.Empty(run.ReportedDiagnostics);
        Assert.True(run.CompileErrors.Count == 0, "The generated code does not compile:\n" + string.Join("\n", run.CompileErrors));

        var assembly = Emit(sources, run, "Claimwick.WebApi");
        var hostOps = assembly.GetType("LiteSpec.LiteSpecHostOperations");
        Assert.NotNull(hostOps);

        var useCaseOf = hostOps.GetMethod("UseCaseOfOperation", BindingFlags.Public | BindingFlags.Static)!;
        Assert.Equal("use-case/spending.submit-expense", useCaseOf.Invoke(null, ["SubmitExpense"]));
        Assert.Equal("use-case/spending.list-expenses", useCaseOf.Invoke(null, ["ListExpenses"]));

        var kindOf = hostOps.GetMethod("KindOfOperation", BindingFlags.Public | BindingFlags.Static)!;
        Assert.Equal("command", kindOf.Invoke(null, ["SubmitExpense"]));
        Assert.Equal("query", kindOf.Invoke(null, ["ListExpenses"]));

        var permsOf = hostOps.GetMethod("PermissionsOfOperation", BindingFlags.Public | BindingFlags.Static)!;
        Assert.Equal(["permission/spending.submit-expense"], (string[])permsOf.Invoke(null, ["SubmitExpense"])!);
        Assert.Equal(["permission/spending.view-expenses"], (string[])permsOf.Invoke(null, ["ListExpenses"])!);

        var invalidatesOf = hostOps.GetMethod("InvalidatesOfOperation", BindingFlags.Public | BindingFlags.Static)!;
        Assert.Equal(["use-case/spending.list-expenses"], (string[])invalidatesOf.Invoke(null, ["SubmitExpense"])!);
        Assert.Empty((string[])invalidatesOf.Invoke(null, ["ListExpenses"])!);

        var refusalsOf = hostOps.GetMethod("RefusalsOfOperation", BindingFlags.Public | BindingFlags.Static)!;
        var refusals = (Array)refusalsOf.Invoke(null, ["SubmitExpense"])!;
        Assert.Equal(2, refusals.Length);

        var refusalType = hostOps.GetNestedType("OperationRefusal", BindingFlags.Public)!;
        var codeProp = refusalType.GetProperty("Code")!;
        var statusProp = refusalType.GetProperty("Status")!;
        var categoryProp = refusalType.GetProperty("Category")!;

        Assert.Equal("spending.already-submitted", codeProp.GetValue(refusals.GetValue(0)));
        Assert.Equal(409, statusProp.GetValue(refusals.GetValue(0)));
        Assert.Equal("conflict", categoryProp.GetValue(refusals.GetValue(0)));

        Assert.Equal("spending.receipt-missing", codeProp.GetValue(refusals.GetValue(1)));
        Assert.Equal(422, statusProp.GetValue(refusals.GetValue(1)));
        Assert.Equal("business", categoryProp.GetValue(refusals.GetValue(1)));

        var translationsOf = hostOps.GetMethod("TranslationsOfDomainEvent", BindingFlags.Public | BindingFlags.Static)!;
        Assert.Equal(
            ["integration-event/expense-submitted", "module-event/spending.expense-submitted"],
            (string[])translationsOf.Invoke(null, ["domain-event/expense.submitted"])!);
    }

    /// <summary>Worker and Mcp host assemblies also receive LiteSpecHostOperations with DomainEventTranslations.</summary>
    /// <param name="assemblyName">The host assembly name under test.</param>
    /// <proves>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</proves>
    [Theory(DisplayName = "Worker and Mcp host assemblies receive LiteSpecHostOperations")]
    [InlineData("Claimwick.Worker")]
    [InlineData("Claimwick.Mcp")]
    public void WorkerAndMcpHostsEmitHostOperations(string assemblyName)
    {
        var sources = RecordPages.Sources($"namespace {assemblyName}; internal static class HostEntry;");
        var files = RecordPages.Files(
            "xml",
            ("expense-submitted-module.yaml", """
                type: module-event
                id: module-event/spending.expense-submitted
                title: Expense Submitted
                translates: domain-event/expense.submitted
                """));

        var run = GeneratorVerify.Run(sources, files, assemblyName: assemblyName);

        Assert.True(run.Sources.TryGetValue("LiteSpecHostOperations.g.cs", out var generated), "LiteSpecHostOperations.g.cs is missing.");
        Assert.Contains("[\"domain-event/expense.submitted\"] = new string[] { \"module-event/spending.expense-submitted\" },", generated, StringComparison.Ordinal);
        Assert.True(run.CompileErrors.Count == 0, "The generated code does not compile:\n" + string.Join("\n", run.CompileErrors));
    }

    /// <summary>A module assembly exposes DomainEventTranslations on LiteSpecRegistry.</summary>
    /// <proves>litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records</proves>
    [Fact(DisplayName = "Module assembly exposes DomainEventTranslations on LiteSpecRegistry")]
    public void ModuleAssemblyEmitsDomainEventTranslations()
    {
        var sources = RecordPages.Sources("namespace Claimwick.Spending; internal sealed class Placeholder;");
        var files = RecordPages.Files(
            "xml",
            ("expense-submitted-module.yaml", """
                type: module-event
                id: module-event/spending.expense-submitted
                title: Expense Submitted
                translates: domain-event/expense.submitted
                """));

        var run = GeneratorVerify.Run(sources, files, assemblyName: "Claimwick.Spending");

        Assert.True(run.Sources.TryGetValue("LiteSpecRegistry.g.cs", out var registry), "LiteSpecRegistry.g.cs is missing.");
        Assert.Contains("[\"domain-event/expense.submitted\"] = new string[] { \"module-event/spending.expense-submitted\" },", registry, StringComparison.Ordinal);
        Assert.True(run.CompileErrors.Count == 0, "The generated code does not compile:\n" + string.Join("\n", run.CompileErrors));
    }

    private static Assembly Emit(
        IReadOnlyList<(string Path, string Source)> sources, GeneratorRun run, string assemblyName)
    {
        var compilation = GeneratorVerify.CreateCompilation(sources, assemblyName);
        var trees = new List<SyntaxTree>();

        foreach (var generated in run.Sources)
        {
            trees.Add(CSharpSyntaxTree.ParseText(
                SourceText.From(generated.Value, Encoding.UTF8),
                new CSharpParseOptions(LanguageVersion.Latest),
                generated.Key));
        }

        using var stream = new MemoryStream();
        var emitted = compilation.AddSyntaxTrees(trees).Emit(stream);
        Assert.True(emitted.Success, "The generated code does not emit:\n" + string.Join("\n", emitted.Diagnostics));

        return Assembly.Load(stream.ToArray());
    }
}
