using System.Text;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Architecture;

/// <summary>Tests for LS2078: the outer-layer SRP budget for Infrastructure, ReadModels, WebApi and Mcp classes.</summary>
public sealed class OuterLayerSrpBudgetAnalyzerTests
{
    /// <summary>LS2078 reports an Infrastructure repository class one method past the 20 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a repository past the 20 method budget")]
    public Task ReportsARepositoryPastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpenseRepository", 21, markType: true),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 accepts an Infrastructure repository class exactly at the 20 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 accepts a repository at the 20 method budget")]
    public Task AcceptsARepositoryAtTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpenseRepository", 20, markType: false),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports an Infrastructure adapter class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a port adapter past the method budget")]
    public Task ReportsAnAdapterPastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ReceiptPdfRenderer", 13, markType: true),
            path: "Claimwick.Spending/Infrastructure/ReceiptPdf/ReceiptPdfRenderer.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports a read-model reader class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a read-model reader past the method budget")]
    public Task ReportsAReadModelReaderPastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpenseSummaryReader", 13, markType: true),
            path: "Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummaryReader.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports a WebApi endpoint class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports an endpoint past the method budget")]
    public Task ReportsAnEndpointPastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("SubmitExpenseEndpoint", 13, markType: true),
            path: "Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports an Mcp tool class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports an Mcp tool past the method budget")]
    public Task ReportsAnMcpToolPastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("SubmitExpenseMcpTool", 13, markType: true),
            path: "Claimwick.Spending/Mcp/Expenses/SubmitExpenseMcpTool.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports an outer-layer class one executable line past the 250 line budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a class past the executable line budget")]
    public Task ReportsAClassPastTheExecutableLineBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithStatements("ExpenseRepository", 244, markType: true),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 accepts an outer-layer class exactly at the 250 executable line budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 accepts a class at the executable line budget")]
    public Task AcceptsAClassAtTheExecutableLineBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithStatements("ExpenseRepository", 243, markType: false),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 sums methods across partial declarations of one repository class and reports past the 20 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 sums repository methods across partial declarations past the 20 method budget")]
    public Task ReportsMethodsSummedAcrossPartials() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepositoryPart1.cs", ClassWithMethods("ExpenseRepository", 11, markType: true)),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepositoryPart2.cs", PartialClassWithMethods("ExpenseRepository", 10, firstMethod: 12)),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 accepts partial declarations of one repository class exactly at the 20 method budget together.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 accepts repository partial declarations at the 20 method budget together")]
    public Task AcceptsRepositoryPartialsAtTheMethodBudgetTogether() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepositoryPart1.cs", ClassWithMethods("ExpenseRepository", 10, markType: false)),
                ("Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepositoryPart2.cs", PartialClassWithMethods("ExpenseRepository", 10, firstMethod: 11)),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 does not count constructors or properties toward the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 does not count constructors or properties as methods")]
    public Task AcceptsConstructorsAndPropertiesOutsideTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithConstructorAndProperties(),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a Domain class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a Domain class")]
    public Task IgnoresADomainClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpensePolicy", 13, markType: false),
            path: "Claimwick.Spending/Domain/Expenses/Policies/ExpensePolicy.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores an Application class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores an Application class")]
    public Task IgnoresAnApplicationClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("SubmitExpenseCommandHandler", 13, markType: false),
            path: "Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a Ports class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a Ports class")]
    public Task IgnoresAPortsClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ReceiptPdfRendererPort", 13, markType: false),
            path: "Claimwick.Spending/Ports/ReceiptPdf/ReceiptPdfRendererPort.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a generated outer-layer class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a generated class")]
    public Task IgnoresAGeneratedClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ReceiptPdfRenderer", 13, markType: false),
            path: "Claimwick.Spending/Infrastructure/ReceiptPdf/ReceiptPdfRenderer.generated.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores an outer-layer class in a dot-g file past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a class in a dot-g file")]
    public Task IgnoresADotGClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ReceiptPdfRenderer", 13, markType: false),
            path: "Claimwick.Spending/Infrastructure/ReceiptPdf/ReceiptPdfRenderer.g.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores an outer-layer class with an auto-generated header past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a class with an auto-generated header")]
    public Task IgnoresAnAutoGeneratedHeaderClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            AutoGeneratedClassWithMethods("ReceiptPdfRenderer", 13),
            path: "Claimwick.Spending/Infrastructure/ReceiptPdf/ReceiptPdfRenderer.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a nested class past the method budget inside a small outer class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a nested class")]
    public Task IgnoresANestedClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            OuterWithNestedClass(),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports a record class past the method budget in an outer layer when it is no data carrier.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a record class past the method budget")]
    public Task ReportsARecordClassPastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            RecordWithMethods("ExpenseSummary", 13, markType: true),
            path: "Claimwick.Spending/ReadModels/ExpenseSummaries/ExpenseSummary.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a sealed class data carrier in a Models folder past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a sealed class data carrier in a Models folder")]
    public Task IgnoresASealedClassDataCarrierInAModelsFolder() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpenseSummaryRow", 13, markType: false),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/Models/ExpenseSummaryRow.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a record data carrier in a Models folder past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a record data carrier in a Models folder")]
    public Task IgnoresARecordDataCarrierInAModelsFolder() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            RecordWithMethods("ExpenseSummaryRow", 13, markType: false),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/Models/ExpenseSummaryRow.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a sealed class aggregate part outside the data carrier folders past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a sealed class aggregate part outside the data carrier folders")]
    public Task IgnoresASealedClassAggregatePartOutsideTheDataCarrierFolders() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpenseLine", 13, markType: false),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/Entities/ExpenseLine.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 accepts a repository interface exactly at the 20 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 accepts a repository interface at the 20 method budget")]
    public Task AcceptsARepositoryInterfaceAtTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            InterfaceWithMethods("IExpenseRepository", 20, markType: false),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/IExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports a repository interface one method past the 20 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a repository interface past the 20 method budget")]
    public Task ReportsARepositoryInterfacePastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            InterfaceWithMethods("IExpenseRepository", 21, markType: true),
            path: "Claimwick.Spending/Infrastructure/Persistence/Expenses/IExpenseRepository.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 reports a non-repository interface one method past the 12 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 reports a non-repository interface past the 12 method budget")]
    public Task ReportsANonRepositoryInterfacePastTheMethodBudget() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            InterfaceWithMethods("IReceiptPdfRenderer", 13, markType: true),
            path: "Claimwick.Spending/Infrastructure/ReceiptPdf/IReceiptPdfRenderer.cs",
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2078 ignores a test project class past the method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#bound-handlers-to-thin-orchestration-budgets</proves>
    [Fact(DisplayName = "LS2078 ignores a test project class")]
    public Task IgnoresATestProjectClass() =>
        Verify.AnalyzerAsync<OuterLayerSrpBudgetAnalyzer>(
            ClassWithMethods("ExpenseRepository", 13, markType: false),
            path: "Claimwick.Spending.Tests/Infrastructure/Expenses/ExpenseRepository.cs",
            assemblyName: "Claimwick.Spending.Tests");

    /// <summary>Builds one internal sealed class with the given count of one-line methods.</summary>
    /// <param name="className">The class name to declare.</param>
    /// <param name="methods">The count of methods on the class.</param>
    /// <param name="markType">Whether the class name carries the LS2078 span mark.</param>
    /// <returns>The source text.</returns>
    private static string ClassWithMethods(string className, int methods, bool markType)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed partial class " + MarkedName(className, markType));
        source.AppendLine("{");
        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one partial internal sealed class, with no base type, with the given count of one-line methods.</summary>
    /// <param name="className">The class name to declare.</param>
    /// <param name="methods">The count of methods on the class part.</param>
    /// <param name="firstMethod">The number of the first appended method.</param>
    /// <returns>The source text.</returns>
    private static string PartialClassWithMethods(string className, int methods, int firstMethod = 1)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed partial class " + className);
        source.AppendLine("{");
        AppendMethods(source, methods, firstMethod: firstMethod);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one internal sealed class whose single method holds the given statement lines.</summary>
    /// <param name="className">The class name to declare.</param>
    /// <param name="statementLines">The increment statement lines inside the single method.</param>
    /// <param name="markType">Whether the class name carries the LS2078 span mark.</param>
    /// <returns>The source text; a declaration with N statement lines holds N plus 7 non-blank lines.</returns>
    private static string ClassWithStatements(string className, int statementLines, bool markType)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed class " + MarkedName(className, markType));
        source.AppendLine("{");
        source.AppendLine("    private void Act()");
        source.AppendLine("    {");
        source.AppendLine("        var total = 0;");
        for (var index = 0; index < statementLines; index++)
        {
            source.AppendLine("        total += 1;");
        }

        source.AppendLine("    }");
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one class with a constructor, three properties and twelve methods.</summary>
    /// <returns>The source text.</returns>
    private static string ClassWithConstructorAndProperties()
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed class ExpenseRepository");
        source.AppendLine("{");
        source.AppendLine("    public ExpenseRepository()");
        source.AppendLine("    {");
        source.AppendLine("    }");
        source.AppendLine();
        source.AppendLine("    public string First { get; } = string.Empty;");
        source.AppendLine();
        source.AppendLine("    public string Second { get; } = string.Empty;");
        source.AppendLine();
        source.AppendLine("    public string Third { get; } = string.Empty;");
        AppendMethods(source, 12);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one outer class holding a nested class with thirteen methods.</summary>
    /// <returns>The source text.</returns>
    private static string OuterWithNestedClass()
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed class ExpenseRepository");
        source.AppendLine("{");
        source.AppendLine("    internal sealed class Inner");
        source.AppendLine("    {");
        AppendMethods(source, 13, indent: "        ");
        source.AppendLine("    }");
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one record with the given count of one-line methods.</summary>
    /// <param name="recordName">The record name to declare.</param>
    /// <param name="methods">The count of methods on the record.</param>
    /// <param name="markType">Whether the record name carries the LS2078 span mark.</param>
    /// <returns>The source text.</returns>
    private static string RecordWithMethods(string recordName, int methods, bool markType)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed record " + MarkedName(recordName, markType));
        source.AppendLine("{");
        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one interface with the given count of method signatures.</summary>
    /// <param name="interfaceName">The interface name to declare.</param>
    /// <param name="methods">The count of method signatures on the interface.</param>
    /// <param name="markType">Whether the interface name carries the LS2078 span mark.</param>
    /// <returns>The source text.</returns>
    private static string InterfaceWithMethods(string interfaceName, int methods, bool markType)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal interface " + MarkedName(interfaceName, markType));
        source.AppendLine("{");
        for (var index = 1; index <= methods; index++)
        {
            source.AppendLine("    void Act" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "();");
        }

        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one internal sealed class opening with an auto-generated header, with the given count of one-line methods.</summary>
    /// <param name="className">The class name to declare.</param>
    /// <param name="methods">The count of methods on the class.</param>
    /// <returns>The source text.</returns>
    private static string AutoGeneratedClassWithMethods(string className, int methods)
    {
        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("namespace Claimwick.Spending;");
        source.AppendLine();
        source.AppendLine("internal sealed class " + className);
        source.AppendLine("{");
        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Appends the given count of one-line methods to one class body.</summary>
    /// <param name="source">The source text under construction.</param>
    /// <param name="methods">The count of methods to append.</param>
    /// <param name="indent">The indentation of each appended method line.</param>
    /// <param name="firstMethod">The number of the first appended method.</param>
    private static void AppendMethods(StringBuilder source, int methods, string indent = "    ", int firstMethod = 1)
    {
        for (var index = 0; index < methods; index++)
        {
            var number = firstMethod + index;
            source.AppendLine(indent + "public void Act" + number.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "() { }");
        }
    }

    /// <summary>Returns the class name, marked for the expected diagnostic when asked.</summary>
    /// <param name="className">The class name to declare.</param>
    /// <param name="markType">Whether the class name carries the LS2078 span mark.</param>
    /// <returns>The class name text.</returns>
    private static string MarkedName(string className, bool markType) =>
        markType ? "{|LS2078:" + className + "|}" : className;
}
