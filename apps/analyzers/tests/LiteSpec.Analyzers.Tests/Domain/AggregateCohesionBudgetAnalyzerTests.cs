using System.Text;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1028: the aggregate root cohesion budget across partial declarations.</summary>
public sealed class AggregateCohesionBudgetAnalyzerTests
{
    /// <summary>LS1028 reports an aggregate root one executable line past the 500 line budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 reports an aggregate root past the executable line budget")]
    public Task ReportsAnAggregatePastTheExecutableLineBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithStatements(493, markType: true),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 accepts an aggregate root exactly at the 500 executable line budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 accepts an aggregate root at the executable line budget")]
    public Task AcceptsAnAggregateAtTheExecutableLineBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithStatements(492, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 sums executable lines across partial declarations and reports the root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 sums executable lines across partial declarations")]
    public Task ReportsLinesSummedAcrossPartials() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/ExpensePart1.cs", AggregateWithStatements(260, markType: true)),
                ("Shop.Spending/Domain/Expenses/ExpensePart2.cs", PartialWithStatements(260, markType: false)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 accepts an aggregate root whose partial declarations stay inside the line budget together.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 accepts partial declarations inside the line budget together")]
    public Task AcceptsPartialsInsideTheLineBudgetTogether() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/ExpensePart1.cs", AggregateWithStatements(200, markType: false)),
                ("Shop.Spending/Domain/Expenses/ExpensePart2.cs", PartialWithStatements(200, markType: false)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 reports an aggregate root one public method past the 25 method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 reports an aggregate root past the public method budget")]
    public Task ReportsAnAggregatePastThePublicMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMethods(26, markType: true),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 accepts an aggregate root exactly at the 25 public method budget, ignoring inherited members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 accepts an aggregate root at the public method budget")]
    public Task AcceptsAnAggregateAtThePublicMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMethods(25, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 sums public methods across partial declarations and reports the root.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 sums public methods across partial declarations")]
    public Task ReportsMethodsSummedAcrossPartials() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/ExpensePart1.cs", AggregateWithMethods(13, markType: true)),
                ("Shop.Spending/Domain/Expenses/ExpensePart2.cs", PartialWithMethods(13, markType: false, firstMethod: 14)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 does not count constructors, properties and events toward the public method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 does not count constructors, properties and events as public methods")]
    public Task AcceptsConstructorsPropertiesAndEventsOutsideTheMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMemberKinds(25, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 reports a root one public method past the budget beside a constructor, property and event.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 reports an aggregate past the public method budget beside constructors, properties and events")]
    public Task ReportsAnAggregatePastTheMethodBudgetBesideMemberKinds() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMemberKinds(26, markType: true),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 accepts a stored document root with many auto-properties and few public methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 accepts a stored document root with many auto-properties and few public methods")]
    public Task AcceptsAStoredDocumentWithManyAutoProperties() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithDataProperties(40, methods: 3, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 accepts a stored document root at the public method budget beside many auto-properties.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 accepts a stored document root at the public method budget beside many auto-properties")]
    public Task AcceptsAStoredDocumentAtTheMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithDataProperties(30, methods: 25, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 reports a stored document root one public method past the budget beside many auto-properties.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 reports a stored document root past the public method budget beside many auto-properties")]
    public Task ReportsAStoredDocumentPastTheMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithDataProperties(30, methods: 26, markType: true),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 does not count expression-bodied data getters toward the public method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 does not count expression-bodied data getters as public methods")]
    public Task AcceptsDataGettersOutsideTheMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithDataGetters(30, methods: 3, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 does not count public fields toward the public method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 does not count public fields toward the public method budget")]
    public Task AcceptsPublicFieldsOutsideTheMethodBudget() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithFields(30),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 ignores a generated partial declaration past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores a generated partial declaration")]
    public Task IgnoresAGeneratedPartialDeclaration() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/Expense.cs", AggregateWithMethods(3, markType: false)),
                ("Shop.Spending/Domain/Expenses/Expense.generated.cs", PartialWithMethods(30, markType: false, firstMethod: 4)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 ignores a partial declaration carrying a GeneratedCode attribute past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores a GeneratedCode partial declaration")]
    public Task IgnoresAGeneratedCodePartialDeclaration() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/Expense.cs", AggregateWithMethods(3, markType: false)),
                ("Shop.Spending/Domain/Expenses/ExpenseStamped.cs", GeneratedCodePartialWithMethods(30, firstMethod: 4)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 ignores a dot-g partial declaration past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores a dot-g partial declaration")]
    public Task IgnoresADotGPartialDeclaration() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/Expense.cs", AggregateWithMethods(3, markType: false)),
                ("Shop.Spending/Domain/Expenses/Expense.g.cs", PartialWithMethods(30, markType: false, firstMethod: 4)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 ignores a partial declaration with an auto-generated header past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores an auto-generated header partial declaration")]
    public Task IgnoresAnAutoGeneratedHeaderPartialDeclaration() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            [
                ("Shop.Spending/Domain/Expenses/Expense.cs", AggregateWithMethods(3, markType: false)),
                ("Shop.Spending/Domain/Expenses/ExpenseStamped.cs", AutoGeneratedPartialWithMethods(30, firstMethod: 4)),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1028 ignores a fully generated aggregate root in a dot-g file past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores a fully generated aggregate root in a dot-g file")]
    public Task IgnoresAFullyGeneratedDotGAggregate() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMethods(30, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.g.cs");

    /// <summary>LS1028 ignores a fully generated aggregate root past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores a fully generated aggregate root")]
    public Task IgnoresAFullyGeneratedAggregate() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMethods(30, markType: false),
            path: "Shop.Spending/Domain/Expenses/Expense.generated.cs");

    /// <summary>LS1028 ignores a non-aggregate type past both budgets.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores a non-aggregate type")]
    public Task IgnoresANonAggregateType() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            PlainClassWithMethods(26),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");

    /// <summary>LS1028 ignores an aggregate root declared outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores an aggregate root outside Domain")]
    public Task IgnoresAnAggregateOutsideDomain() =>
        Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            AggregateWithMethods(26, markType: false),
            path: "Shop.Spending/Application/Expenses/Expense.cs");

    /// <summary>LS1028 ignores an abstract aggregate base past the public method budget.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action</proves>
    [Fact(DisplayName = "LS1028 ignores an abstract aggregate base")]
    public Task IgnoresAnAbstractAggregateBase()
    {
        var source = new StringBuilder();
        source.AppendLine("using System;");
        source.AppendLine();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public abstract class AggregateRoot<TId>");
        source.AppendLine("{");
        source.AppendLine("    protected AggregateRoot(TId id) { Id = id; }");
        source.AppendLine("    public TId Id { get; }");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine("public readonly record struct ExpenseId(Guid Value);");
        source.AppendLine();
        source.AppendLine("public abstract class Expense : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    protected Expense(ExpenseId id) : base(id) { }");
        for (var index = 1; index <= 26; index++)
        {
            source.AppendLine("    public abstract void Act" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "();");
        }

        source.AppendLine("}");
        return Verify.AnalyzerAsync<AggregateCohesionBudgetAnalyzer>(
            source.ToString(),
            path: "Shop.Spending/Domain/Expenses/Expense.cs");
    }

    /// <summary>Builds one aggregate root file whose class body holds the given statement lines.</summary>
    /// <param name="statementLines">The increment statement lines inside the single act method.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text; a declaration with N statement lines holds N plus 8 non-blank lines.</returns>
    private static string AggregateWithStatements(int statementLines, bool markType)
    {
        var source = AggregateStub();
        source.AppendLine("public sealed partial class " + MarkedName(markType) + " : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    private Expense(ExpenseId id) : base(id) { }");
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

    /// <summary>Builds one partial aggregate root file, with no base type, whose class body holds the given statement lines.</summary>
    /// <param name="statementLines">The increment statement lines inside the single act method.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text; a declaration with N statement lines holds N plus 7 non-blank lines.</returns>
    private static string PartialWithStatements(int statementLines, bool markType)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public sealed partial class " + MarkedName(markType));
        source.AppendLine("{");
        source.AppendLine("    private void ActSecond()");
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

    /// <summary>Builds one aggregate root file with the given count of public methods.</summary>
    /// <param name="methods">The count of public methods on the root.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text.</returns>
    private static string AggregateWithMethods(int methods, bool markType)
    {
        var source = AggregateStub();
        source.AppendLine("public sealed partial class " + MarkedName(markType) + " : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    private Expense(ExpenseId id) : base(id) { }");
        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one partial aggregate root file, with no base type, with the given count of public methods.</summary>
    /// <param name="methods">The count of public methods on the root part.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <param name="firstMethod">The number of the first appended method.</param>
    /// <returns>The source text.</returns>
    private static string PartialWithMethods(int methods, bool markType, int firstMethod = 1)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public sealed partial class " + MarkedName(markType));
        source.AppendLine("{");
        AppendMethods(source, methods, firstMethod);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one partial aggregate root file carrying a GeneratedCode attribute, with the given count of public methods.</summary>
    /// <param name="methods">The count of public methods on the root part.</param>
    /// <param name="firstMethod">The number of the first appended method.</param>
    /// <returns>The source text.</returns>
    private static string GeneratedCodePartialWithMethods(int methods, int firstMethod = 1)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("[System.CodeDom.Compiler.GeneratedCode(\"LiteSpec\", \"7.0.0\")]");
        source.AppendLine("public sealed partial class Expense");
        source.AppendLine("{");
        AppendMethods(source, methods, firstMethod);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one aggregate root file with a public constructor, property and event plus the given count of public methods.</summary>
    /// <param name="ordinaryMethods">The count of public ordinary methods on the root.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text; the constructor, property and event add no public methods.</returns>
    private static string AggregateWithMemberKinds(int ordinaryMethods, bool markType)
    {
        var source = AggregateStub();
        source.AppendLine("public sealed partial class " + MarkedName(markType) + " : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    public Expense(ExpenseId id) : base(id) { }");
        source.AppendLine("    public string Code { get; } = string.Empty;");
        source.AppendLine("    public event System.EventHandler? Changed;");
        AppendMethods(source, ordinaryMethods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one stored document aggregate root file with the given count of auto-properties and public methods.</summary>
    /// <param name="properties">The count of public auto-properties on the root.</param>
    /// <param name="methods">The count of public methods on the root.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text.</returns>
    private static string AggregateWithDataProperties(int properties, int methods, bool markType)
    {
        var source = AggregateStub();
        source.AppendLine("public sealed partial class " + MarkedName(markType) + " : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    private Expense(ExpenseId id) : base(id) { }");
        for (var index = 1; index <= properties; index++)
        {
            source.AppendLine("    public string Data" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + " { get; set; } = string.Empty;");
        }

        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one aggregate root file with the given count of expression-bodied data getters and public methods.</summary>
    /// <param name="getters">The count of public expression-bodied data getters on the root.</param>
    /// <param name="methods">The count of public methods on the root.</param>
    /// <param name="markType">Whether the class name carries the LS1028 span mark.</param>
    /// <returns>The source text.</returns>
    private static string AggregateWithDataGetters(int getters, int methods, bool markType)
    {
        var source = AggregateStub();
        source.AppendLine("public sealed partial class " + MarkedName(markType) + " : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    private Expense(ExpenseId id) : base(id) { }");
        for (var index = 1; index <= getters; index++)
        {
            var suffix = index.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            source.AppendLine("    private readonly string _data" + suffix + " = string.Empty;");
            source.AppendLine("    public string Data" + suffix + " => _data" + suffix + ";");
        }

        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one partial aggregate root file opening with an auto-generated header, with the given count of public methods.</summary>
    /// <param name="methods">The count of public methods on the root part.</param>
    /// <param name="firstMethod">The number of the first appended method.</param>
    /// <returns>The source text.</returns>
    private static string AutoGeneratedPartialWithMethods(int methods, int firstMethod = 1)
    {
        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public sealed partial class Expense");
        source.AppendLine("{");
        AppendMethods(source, methods, firstMethod);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one aggregate root file with the given count of public fields.</summary>
    /// <param name="fields">The count of public fields on the root.</param>
    /// <returns>The source text.</returns>
    private static string AggregateWithFields(int fields)
    {
        var source = AggregateStub();
        source.AppendLine("public sealed partial class Expense : AggregateRoot<ExpenseId>");
        source.AppendLine("{");
        source.AppendLine("    private Expense(ExpenseId id) : base(id) { }");
        for (var index = 1; index <= fields; index++)
        {
            source.AppendLine("    public int Field" + index.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ";");
        }

        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds one non-aggregate class file with the given count of public methods.</summary>
    /// <param name="methods">The count of public methods on the class.</param>
    /// <returns>The source text.</returns>
    private static string PlainClassWithMethods(int methods)
    {
        var source = new StringBuilder();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public sealed class Expense");
        source.AppendLine("{");
        AppendMethods(source, methods);
        source.AppendLine("}");
        return source.ToString();
    }

    /// <summary>Builds the shared aggregate root stub text every aggregate source declares beside the root.</summary>
    /// <returns>The stub source text.</returns>
    private static StringBuilder AggregateStub()
    {
        var source = new StringBuilder();
        source.AppendLine("using System;");
        source.AppendLine();
        source.AppendLine("namespace Shop.Spending.Domain.Expenses;");
        source.AppendLine();
        source.AppendLine("public abstract class AggregateRoot<TId>");
        source.AppendLine("{");
        source.AppendLine("    protected AggregateRoot(TId id) { Id = id; }");
        source.AppendLine("    public TId Id { get; }");
        source.AppendLine("}");
        source.AppendLine();
        source.AppendLine("public readonly record struct ExpenseId(Guid Value);");
        source.AppendLine();
        return source;
    }

    /// <summary>Appends the given count of one-line public methods to one class body.</summary>
    /// <param name="source">The source text under construction.</param>
    /// <param name="methods">The count of public methods to append.</param>
    /// <param name="firstMethod">The number of the first appended method.</param>
    private static void AppendMethods(StringBuilder source, int methods, int firstMethod = 1)
    {
        for (var index = 0; index < methods; index++)
        {
            var number = firstMethod + index;
            source.AppendLine("    public void Act" + number.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "() { }");
        }
    }

    /// <summary>Returns the aggregate root name, marked for the expected diagnostic when asked.</summary>
    /// <param name="markType">Whether the name carries the LS1028 span mark.</param>
    /// <returns>The class name text.</returns>
    private static string MarkedName(bool markType) => markType ? "{|LS1028:Expense|}" : "Expense";
}
