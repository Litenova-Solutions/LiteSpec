using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the tightened Application checks: writes judged apart from reads on mutating calls, duplicate logic across two handlers and near-duplicate handler bodies, handler size budgets, closed folder sets at the concept, Startup and Contexts levels, hold key templates against their records, and suppressed sync outputs.</summary>
public sealed class ApplicationTightenedChecksTests
{
    /// <summary>Handler size, helper duplicate, sync-suppressed, generated-partial-unauthorized, and hold-key-drift codes all block at Tier S in the Implementation layer.</summary>
    [Fact]
    public void TightenedFindingCodesCarryTheirTiers()
    {
        Assert.Equal("S", FindingCodes.Of("handler-size-limit").Level);
        Assert.Equal("S", FindingCodes.Of("helper-duplicate").Level);

        var suppressed = FindingCodes.Of("sync-suppressed");
        Assert.Equal("S", suppressed.Level);
        Assert.Equal(RecordLayer.Implementation, suppressed.Layer);

        var unauthorizedPartial = FindingCodes.Of("generated-partial-unauthorized");
        Assert.Equal("S", unauthorizedPartial.Level);
        Assert.Equal(RecordLayer.Implementation, unauthorizedPartial.Layer);

        var holdKey = FindingCodes.Of("hold-key-drift");
        Assert.Equal("S", holdKey.Level);
        Assert.Equal(RecordLayer.Implementation, holdKey.Layer);
    }

    /// <summary>A handler that stores through a reads-only aggregate repository reports write-undeclared.</summary>
    /// <proves>litespec/core/backend-application#write-only-aggregates-the-record-names</proves>
    [Fact]
    public void StoreOnReadsOnlyAggregateReportsWriteUndeclared()
    {
        using var temp = TestCli.Temp("writes");
        WriteProject(temp.Path);
        var file = WriteHandlerFile(temp.Path, """
            namespace Library.Spending.Application.Expenses.SubmitExpense;

            public sealed class SubmitExpenseHandler
            {
                private readonly IPeriodRepository _periodRepository;

                public SubmitExpenseHandler(IPeriodRepository periodRepository)
                {
                    _periodRepository = periodRepository;
                }

                public void Handle()
                {
                    _periodRepository.Store(new object());
                }
            }
            """);
        var model = WriteModel(temp.Path, file);

        var finding = Assert.Single(RunWrites(model));
        Assert.Contains("Store", finding.Message);
        Assert.Contains("IPeriodRepository", finding.Message);
        Assert.Contains("in reads only", finding.Message);
        Assert.Equal("use-case/spending.submit-expense", finding.Subject);
    }

    /// <summary>A handler that stages through a bag property repository of a reads-only aggregate reports write-undeclared.</summary>
    /// <proves>litespec/core/backend-application#write-only-aggregates-the-record-names</proves>
    [Fact]
    public void StageThroughBagPropertyOnReadsOnlyAggregateReportsWriteUndeclared()
    {
        using var temp = TestCli.Temp("writes");
        WriteProject(temp.Path);
        var file = WriteHandlerFile(temp.Path, """
            namespace Library.Spending.Application.Expenses.SubmitExpense;

            public sealed class SubmitExpenseHandler
            {
                private readonly IEntryPostingRepository _entryPostingRepository;

                public IChartOfAccountsRepository ChartOfAccountsRepository => _entryPostingRepository.ChartOfAccountsRepository;

                public SubmitExpenseHandler(IEntryPostingRepository entryPostingRepository)
                {
                    _entryPostingRepository = entryPostingRepository;
                }

                public void Handle()
                {
                    _entryPostingRepository.ChartOfAccountsRepository.Store(new object());
                }
            }
            """);
        var model = WriteModel(temp.Path, file);

        var finding = Assert.Single(RunWrites(model));
        Assert.Contains("ChartOfAccountsRepository", finding.Message);
        Assert.Contains("in reads only", finding.Message);
    }

    /// <summary>A handler that stores and stages through its written aggregate repository reports nothing.</summary>
    /// <proves>litespec/core/backend-application#write-only-aggregates-the-record-names</proves>
    [Fact]
    public void StoreAndStageOnWrittenAggregatePasses()
    {
        using var temp = TestCli.Temp("writes");
        WriteProject(temp.Path);
        var file = WriteHandlerFile(temp.Path, """
            namespace Library.Spending.Application.Expenses.SubmitExpense;

            public sealed class SubmitExpenseHandler
            {
                private readonly IExpenseRepository _expenseRepository;

                public SubmitExpenseHandler(IExpenseRepository expenseRepository)
                {
                    _expenseRepository = expenseRepository;
                }

                public async Task Handle()
                {
                    var expense = new object();
                    _expenseRepository.Store(expense);
                    await _expenseRepository.StageAsync(expense);
                }
            }
            """);
        var model = WriteModel(temp.Path, file);

        Assert.Empty(RunWrites(model));
    }

    /// <summary>A handler that takes a reads-only aggregate repository and only reads through it reports nothing.</summary>
    /// <proves>litespec/core/backend-application#write-only-aggregates-the-record-names</proves>
    [Fact]
    public void ReadingThroughTakenReadsOnlyAggregatePasses()
    {
        using var temp = TestCli.Temp("writes");
        WriteProject(temp.Path);
        var file = WriteHandlerFile(temp.Path, """
            namespace Library.Spending.Application.Expenses.SubmitExpense;

            public sealed class SubmitExpenseHandler
            {
                private readonly IPeriodRepository _periodRepository;

                public SubmitExpenseHandler(IPeriodRepository periodRepository)
                {
                    _periodRepository = periodRepository;
                }

                public void Handle()
                {
                    _periodRepository.GetById(1);
                }
            }
            """);
        var taken = new List<CodeRepository> { new("IPeriodRepository", file, 3) };
        var model = WriteModel(temp.Path, file, taken);

        Assert.Empty(RunWrites(model));
    }

    /// <summary>Runs the write check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The write-undeclared findings.</returns>
    static List<Finding> RunWrites(ProjectModel model)
    {
        var findings = new List<Finding>();
        WriteChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "write-undeclared").ToList();
    }

    /// <summary>A model whose submit-expense use case writes the expense aggregate and reads the period and chart of accounts aggregates, with one handler at the file.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="handlerFile">The handler file path.</param>
    /// <param name="taken">The repositories the handler takes, or null for none.</param>
    /// <returns>The project model holding the records and the handler.</returns>
    static ProjectModel WriteModel(string root, string handlerFile, IReadOnlyList<CodeRepository>? taken = null)
    {
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(TestModel.Record("aggregate", "aggregate/spending.expense", Path.Combine(root, "expense.yaml"), """{"title": "Expense"}"""));
        model.Records.Add(TestModel.Record("aggregate", "aggregate/spending.period", Path.Combine(root, "period.yaml"), """{"title": "Period"}"""));
        model.Records.Add(TestModel.Record("aggregate", "aggregate/spending.chart-of-accounts", Path.Combine(root, "chart-of-accounts.yaml"), """{"title": "Chart Of Accounts"}"""));
        model.Records.Add(TestModel.Record(
            "use-case",
            "use-case/spending.submit-expense",
            Path.Combine(root, "submit-expense.yaml"),
            """{"title": "Submit Expense", "kind": "command", "writes": ["aggregate/spending.expense"], "reads": ["aggregate/spending.period", "aggregate/spending.chart-of-accounts"]}"""));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/spending.submit-expense",
            "spending",
            "SubmitExpenseHandler",
            "",
            "command",
            handlerFile,
            Class: "SubmitExpenseHandler",
            Line: 1,
            Repositories: taken));

        return model;
    }

    /// <summary>Writes the submit-expense handler file under the spending module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="text">The file text.</param>
    /// <returns>The absolute path of the written file.</returns>
    static string WriteHandlerFile(string root, string text)
    {
        var folder = Path.Combine(root, "src", "Library.Spending", "Application", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "SubmitExpenseHandler.cs");
        File.WriteAllText(file, text);

        return file;
    }

    /// <summary>The same private helper shape under different names in two handlers of one module reports helper-duplicate.</summary>
    /// <proves>litespec/core/domain-model#keep-one-home-for-each-rule-calculation-and-projection</proves>
    [Fact]
    public void RenamedPrivateHelperInTwoHandlersReports()
    {
        using var temp = TestCli.Temp("duplicates");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", HelperHandlerClass("SubmitExpense", "SubmitExpense", "CappedAverage"));
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "ApproveExpense"), "ApproveExpenseHandler.cs", HelperHandlerClass("ApproveExpense", "ApproveExpense", "CappedTotal"));

        var finding = Assert.Single(RunHelpers(model));
        Assert.Contains("CappedAverage", finding.Message);
        Assert.Contains("CappedTotal", finding.Message);
        Assert.Contains("2 handlers", finding.Message);
    }

    /// <summary>Two handler bodies that differ only in renamed members and types report near-duplicate logic.</summary>
    /// <proves>litespec/core/domain-model#keep-one-home-for-each-rule-calculation-and-projection</proves>
    [Fact]
    public void NearDuplicateHandlerBodiesReportLogicDuplicate()
    {
        using var temp = TestCli.Temp("duplicates");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", NearDuplicateHandler("SubmitExpense", "SubmitExpense"));
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "ApproveExpense"), "ApproveExpenseHandler.cs", NearDuplicateHandler("ApproveExpense", "ApprovePeriod"));

        var finding = Assert.Single(RunLogic(model));
        Assert.Contains("Near-duplicate", finding.Message);
        Assert.Contains("SubmitExpenseHandler.Handle", finding.Message);
        Assert.Contains("ApprovePeriodHandler.Handle", finding.Message);
    }

    /// <summary>Two handler bodies with different literals and steps report nothing.</summary>
    /// <proves>litespec/core/domain-model#keep-one-home-for-each-rule-calculation-and-projection</proves>
    [Fact]
    public void DissimilarHandlerBodiesPass()
    {
        using var temp = TestCli.Temp("duplicates");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", NearDuplicateHandler("SubmitExpense", "SubmitExpense"));
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "ApproveExpense"), "ApproveExpenseHandler.cs",
            NearDuplicateHandler("ApproveExpense", "ApprovePeriod").Replace("0.2m", "0.5m").Replace("500m", "900m").Replace("\"expense\"", "\"period\""));

        Assert.Empty(RunLogic(model));
    }

    /// <summary>Runs the duplicate logic check and keeps its logic findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The logic-duplicate findings.</returns>
    static List<Finding> RunLogic(ProjectModel model)
    {
        var findings = new List<Finding>();
        DuplicateLogicChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "logic-duplicate").ToList();
    }

    /// <summary>Runs the duplicate logic check and keeps its helper findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The helper-duplicate findings.</returns>
    static List<Finding> RunHelpers(ProjectModel model)
    {
        var findings = new List<Finding>();
        DuplicateLogicChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "helper-duplicate").ToList();
    }

    /// <summary>One handler class with a private helper of seven statements under the given name.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The handler name stem.</param>
    /// <param name="helper">The private helper name.</param>
    /// <returns>The file text.</returns>
    static string HelperHandlerClass(string useCase, string name, string helper) =>
        """
        namespace Library.Spending.Application.Expenses.USECASE;

        public sealed class NAMEHandler
        {
            public decimal TotalFor(IReadOnlyList<ExpenseLine> lines, decimal rate)
            {
                return HELPER(lines, rate);
            }

            private decimal HELPER(IReadOnlyList<ExpenseLine> lines, decimal rate)
            {
                var total = 0m;
                var count = 0;
                foreach (var line in lines)
                {
                    total += line.Amount;
                    count++;
                }
                var average = count == 0 ? 0m : total / count;
                var allowance = average * rate;
                var capped = Math.Min(allowance, 500m);
                return capped;
            }
        }
        """.Replace("USECASE", useCase).Replace("NAME", name).Replace("HELPER", helper);

    /// <summary>One handler class whose handle method holds eleven statements over repository and command parameters, with expense or period names throughout.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="stem">The expense or period stem the names carry.</param>
    /// <returns>The file text.</returns>
    static string NearDuplicateHandler(string useCase, string stem) =>
        """
        namespace Library.Spending.Application.Expenses.USECASE;

        public sealed class STEMHandler
        {
            public void Handle(ISTEMRepository repo, STEMCommand command)
            {
                var loaded = repo.GetById(command.STEMId);
                var total = loaded.MEMBER;
                var tax = total * 0.2m;
                var capped = Math.Min(tax, 500m);
                var note = "expense";
                var ready = capped > 0m;
                var label = ready ? note : "none";
                repo.Store(loaded);
                repo.Audit(label);
                repo.Advance(capped);
                var done = label.Length;
            }
        }
        """.Replace("USECASE", useCase)
        .Replace("STEM", stem)
        .Replace("MEMBER", stem == "SubmitExpense" ? "Total" : "Amount");

    /// <summary>Handler Spanning One Hundred One Lines Reports.</summary>
    [Fact]
    public void HandlerSpanningOneHundredOneLinesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", FieldsClass("SubmitExpense", "SubmitExpenseHandler", 98));

        var finding = Assert.Single(RunSizes(model));
        Assert.Contains("SubmitExpenseHandler", finding.Message);
        Assert.Contains("spans 101 lines", finding.Message);
    }

    /// <summary>Handler Spanning One Hundred Lines Passes.</summary>
    [Fact]
    public void HandlerSpanningOneHundredLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", FieldsClass("SubmitExpense", "SubmitExpenseHandler", 97));

        Assert.Empty(RunSizes(model));
    }

    /// <summary>Method Spanning Forty Six Lines Reports.</summary>
    [Fact]
    public void MethodSpanningFortySixLinesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", MethodClass("SubmitExpense", "SubmitExpenseHandler", 43));

        var finding = Assert.Single(RunSizes(model));
        Assert.Contains("SubmitExpenseHandler.Handle", finding.Message);
        Assert.Contains("spans 46 lines", finding.Message);
    }

    /// <summary>Eleven Branch Method Reports.</summary>
    [Fact]
    public void ElevenBranchMethodReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", BranchClass("SubmitExpense", "SubmitExpenseHandler", 11));

        var finding = Assert.Single(RunSizes(model));
        Assert.Contains("SubmitExpenseHandler.Total", finding.Message);
        Assert.Contains("cognitive complexity 11", finding.Message);
    }

    /// <summary>A mappings method spanning forty six lines in Application reports.</summary>
    [Fact]
    public void MappingsMethodSpanningFortySixLinesInApplicationReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseMappings.cs", MethodClass("SubmitExpense", "SubmitExpenseMappings", 43));

        var finding = Assert.Single(RunSizes(model));
        Assert.Equal("handler-size-limit", finding.Code);
        Assert.Contains("SubmitExpenseMappings.Handle", finding.Message);
        Assert.Contains("spans 46 lines", finding.Message);
    }

    /// <summary>A mappings method spanning forty six lines outside Application passes.</summary>
    [Fact]
    public void MappingsMethodSpanningFortySixLinesOutsideApplicationPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Domain", "Expenses"), "ExpenseMappings.cs", MethodClass("Expenses", "ExpenseMappings", 43));

        Assert.Empty(RunSizes(model));
    }

    /// <summary>A context loader method of complexity eleven in Application reports.</summary>
    [Fact]
    public void ContextLoaderComplexityInApplicationReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Contexts"), "ExpenseContextLoader.cs", BranchClass("Contexts", "ExpenseContextLoader", 11));

        var finding = Assert.Single(RunSizes(model));
        Assert.Contains("ExpenseContextLoader.Total", finding.Message);
        Assert.Contains("cognitive complexity 11", finding.Message);
    }

    /// <summary>Runs the handler size check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The handler and class size findings.</returns>
    static List<Finding> RunSizes(ProjectModel model)
    {
        var findings = new List<Finding>();
        HandlerSizeChecks.Run(model, findings);

        return findings.Where(finding => finding.Code is "handler-size-limit" or "class-size-limit").ToList();
    }

    /// <summary>One class holding only fields, spanning three lines more than the field count.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The class name.</param>
    /// <param name="fields">How many field lines the class holds.</param>
    /// <returns>The file text.</returns>
    static string FieldsClass(string useCase, string name, int fields)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Application.Expenses." + useCase + ";",
            string.Empty,
            "public sealed class " + name,
            "{",
        };

        for (var index = 0; index < fields; index++)
        {
            lines.Add("    private int _field" + index + ";");
        }

        lines.Add("}");

        return string.Join("\n", lines);
    }

    /// <summary>One class holding one straight-line method, spanning three lines more than the statement count.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The class name.</param>
    /// <param name="statements">How many statement lines the method holds.</param>
    /// <returns>The file text.</returns>
    static string MethodClass(string useCase, string name, int statements)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Application.Expenses." + useCase + ";",
            string.Empty,
            "public sealed class " + name,
            "{",
            "    public void Handle()",
            "    {",
        };

        for (var index = 0; index < statements; index++)
        {
            lines.Add("        var value" + index + " = " + index + ";");
        }

        lines.Add("    }");
        lines.Add("}");

        return string.Join("\n", lines);
    }

    /// <summary>One class holding one method with single-line branches, each scoring one point.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The class name.</param>
    /// <param name="branches">How many single-line branches the method holds.</param>
    /// <returns>The file text.</returns>
    static string BranchClass(string useCase, string name, int branches)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Application.Expenses." + useCase + ";",
            string.Empty,
            "public sealed class " + name,
            "{",
            "    public int Total(int value)",
            "    {",
            "        var count = 0;",
        };

        for (var index = 0; index < branches; index++)
        {
            lines.Add("        if (value == " + index + ") count++;");
        }

        lines.Add("        return count;");
        lines.Add("    }");
        lines.Add("}");

        return string.Join("\n", lines);
    }

    /// <summary>An Application Contexts folder holding context and context loader files reports drift on the Contexts folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ContextsFolderWithContextFilesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var contexts = ModuleFolder(temp.Path, "Application", "Contexts");
        Directory.CreateDirectory(contexts);
        File.WriteAllText(Path.Combine(contexts, "ExpenseContext.cs"), "namespace Library.Spending.Application.Contexts;\n\npublic sealed class ExpenseContext\n{\n}\n");
        File.WriteAllText(Path.Combine(contexts, "ExpenseContextLoader.cs"), "namespace Library.Spending.Application.Contexts;\n\npublic sealed class ExpenseContextLoader\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(contexts, finding.Path);
        Assert.Contains("holds only UseCases/", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An Application Contexts folder holding a foreign file reports drift on the Contexts folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ContextsFolderWithForeignFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var contexts = ModuleFolder(temp.Path, "Application", "Contexts");
        Directory.CreateDirectory(contexts);
        var file = Path.Combine(contexts, "ExpenseTotals.cs");
        File.WriteAllText(file, "namespace Library.Spending.Application.Contexts;\n\npublic sealed class ExpenseTotals\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(contexts, finding.Path);
        Assert.Contains("Application/Contexts", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An Application Contexts concept subfolder holding context and context loader files reports drift on the Contexts folder.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void ContextsConceptSubfolderWithContextFilesReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var contexts = ModuleFolder(temp.Path, "Application", "Contexts");
        var concept = ModuleFolder(temp.Path, "Application", "Contexts", "Expenses");
        Directory.CreateDirectory(concept);
        File.WriteAllText(Path.Combine(concept, "ExpenseContext.cs"), "namespace Library.Spending.Application.Contexts.Expenses;\n\npublic sealed class ExpenseContext\n{\n}\n");
        File.WriteAllText(Path.Combine(concept, "ExpenseContextLoader.cs"), "namespace Library.Spending.Application.Contexts.Expenses;\n\npublic sealed class ExpenseContextLoader\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(contexts, finding.Path);
    }

    /// <summary>A file in an Inputs concept subfolder that names no input of the use case reports drift.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ConceptSubfolderForeignFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var inputs = InputsWithConceptFolder(temp.Path);
        var file = Path.Combine(inputs, "Details", "OtherRow.cs");
        File.WriteAllText(file, "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.Details;\n\npublic sealed record OtherRow(Guid ExpenseId);\n");

        var finding = Assert.Single(RunClosed(model), found => found.Path == file);
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("sits in 'Inputs/'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A file in an Inputs concept subfolder that names an input of the use case reports nothing.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void ConceptSubfolderUseCaseFileReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var inputs = InputsWithConceptFolder(temp.Path);
        File.WriteAllText(
            Path.Combine(inputs, "Details", "SubmitExpenseCommandDetails.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.Details;\n\npublic sealed record SubmitExpenseCommandDetails(Guid ExpenseId);\n");

        Assert.Empty(RunClosed(model));
    }

    /// <summary>A Startup folder holding a startup validator reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void StartupFolderWithValidatorReportsNothing()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var startup = ModuleFolder(temp.Path, "Application", "Startup");
        Directory.CreateDirectory(startup);
        File.WriteAllText(Path.Combine(startup, "SpendingStartupValidator.cs"), "namespace Library.Spending.Application.Startup;\n\npublic sealed class SpendingStartupValidator\n{\n}\n");
        File.WriteAllText(Path.Combine(startup, "SpendingOptionsValidator.cs"), "namespace Library.Spending.Application.Startup;\n\npublic sealed class SpendingOptionsValidator\n{\n}\n");

        Assert.Empty(RunClosed(model));
    }

    /// <summary>A Startup folder holding a file outside its validators, checks, initializers and generated files reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void StartupFolderWithForeignFileReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var startup = ModuleFolder(temp.Path, "Application", "Startup");
        Directory.CreateDirectory(startup);
        var file = Path.Combine(startup, "SpendingTotals.cs");
        File.WriteAllText(file, "namespace Library.Spending.Application.Startup;\n\npublic sealed class SpendingTotals\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Equal(file, finding.Path);
        Assert.Contains("Startup/", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A reaction fact folder of a module that declares no reaction reports drift.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void ReactionFolderWithoutDeclaredReactionReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var reactions = ModuleFolder(temp.Path, "Application", "Reactions", "OnExpenseSubmitted");
        Directory.CreateDirectory(reactions);
        File.WriteAllText(
            Path.Combine(reactions, "SendReceiptOnExpenseSubmittedEventHandler.cs"),
            "namespace Library.Spending.Application.Reactions.OnExpenseSubmitted;\n\npublic sealed class SendReceiptOnExpenseSubmittedEventHandler\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names no fact a reaction of module 'Spending' reacts to", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A job folder of a module that declares no job reports drift.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void JobFolderWithoutDeclaredJobReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var jobs = ModuleFolder(temp.Path, "Application", "Jobs", "CloseExpensePeriod");
        Directory.CreateDirectory(jobs);
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodJob.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodJob\n{\n}\n");
        File.WriteAllText(Path.Combine(jobs, "CloseExpensePeriodSchedule.cs"), "namespace Library.Spending.Application.Jobs.CloseExpensePeriod;\n\npublic sealed class CloseExpensePeriodSchedule\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names no job of module 'Spending'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A notification folder of a module that declares no notification reports drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level</proves>
    [Fact]
    public void NotificationFolderWithoutDeclaredNotificationReportsDrift()
    {
        using var temp = TestCli.Temp("placement");
        var model = SpendingModel(temp.Path);
        var notifications = ModuleFolder(temp.Path, "Application", "Notifications", "ExpenseSubmittedNotice");
        Directory.CreateDirectory(notifications);
        File.WriteAllText(
            Path.Combine(notifications, "ExpenseSubmittedNoticeNotification.generated.cs"),
            "namespace Library.Spending.Application.Notifications.ExpenseSubmittedNotice;\n\npublic sealed class ExpenseSubmittedNoticeNotification\n{\n}\n");

        var finding = Assert.Single(RunClosed(model));
        Assert.Equal("code-placement-drift", finding.Code);
        Assert.Contains("names no notification of module 'Spending'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Runs the closed folder check and keeps the code placement findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The code placement findings.</returns>
    static List<Finding> RunClosed(ProjectModel model)
    {
        var findings = new List<Finding>();
        ClosedFolderChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "code-placement-drift").ToList();
    }

    /// <summary>A model with the single modules project and the declared spending module, expense aggregate and submit expense use case.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SpendingModel(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            "{\"owners\": [\"spending-team\"], \"marks\": \"xml\", \"paths\": {\"testRoots\": [\"apps/api/tests\"]}, \"stackConfig\": {\"dotnet\": {\"modules\": \"apps/api/src/Library.Modules\", \"kernel\": \"apps/api/src/Library.Kernel\", \"webapi\": \"apps/api/src/Library.WebApi\"}}}");
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(FolderRec("module", "module/spending", "spending", "", """{"summary": "Spending tracks employee expenses."}""", root));
        model.Records.Add(FolderRec("aggregate", "aggregate/spending.expense", "spending", "aggregates/expenses", """{"summary": "An employee expense."}""", root));
        model.Records.Add(FolderRec("use-case", "use-case/spending.submit-expense", "spending", "aggregates/expenses/use-cases/submit-expense", """{"kind": "command"}""", root));

        return model;
    }

    /// <summary>The Inputs folder of the submit expense use case with eleven direct input files and one empty concept subfolder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The absolute Inputs folder.</returns>
    static string InputsWithConceptFolder(string root)
    {
        var useCase = ModuleFolder(root, "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCase);
        File.WriteAllText(
            Path.Combine(useCase, "SubmitExpenseCommandHandler.cs"),
            "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense;\n\npublic sealed class SubmitExpenseCommandHandler\n{\n}\n");
        var inputs = Path.Combine(useCase, "Inputs");
        Directory.CreateDirectory(inputs);

        for (var index = 0; index <= 10; index++)
        {
            File.WriteAllText(
                Path.Combine(inputs, "SubmitExpenseCommand" + index + ".cs"),
                "namespace Library.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\npublic sealed record SubmitExpenseCommand" + index + "(Guid ExpenseId);\n");
        }

        Directory.CreateDirectory(Path.Combine(inputs, "Details"));

        return inputs;
    }

    /// <summary>One folder under the spending module of the single modules project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="segments">The path segments under the spending module.</param>
    /// <returns>The full path to the folder.</returns>
    static string ModuleFolder(string root, params string[] segments)
    {
        var parts = new List<string> { root, "apps", "api", "src", "Library.Modules", "Spending" };
        parts.AddRange(segments);

        return Path.Combine([.. parts]);
    }

    /// <summary>One record with its module and folder.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record id.</param>
    /// <param name="module">The module name, or empty outside a module.</param>
    /// <param name="under">The folder segments under the module folder, or empty.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <param name="root">The fixture root folder the record file sits under.</param>
    /// <returns>The record.</returns>
    static Record FolderRec(string type, string id, string module, string under, string json, string root)
    {
        using var document = JsonDocument.Parse(json);
        var folder = module.Length == 0 ? "" : $".litespec/behavior/modules/{module}" + (under.Length == 0 ? "" : "/" + under);

        return new Record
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

    /// <summary>A hand-written hold definition whose key template differs from consistency.holdKey reports hold-key-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void MismatchedHoldKeyTemplateReportsHoldKeyDrift()
    {
        using var temp = TestCli.Temp("definitions");
        WriteProject(temp.Path);
        var folder = DefinitionFolder(temp.Path, out var handlerFile);
        var model = DefinitionModel(temp.Path, HoldRecordJson("{periodCode}"), handlerFile);
        WriteDefinition(folder, "ClosePeriodCommandHoldDefinition.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed class ClosePeriodCommandHoldDefinition
            {
                private static string HoldKeyOf(ClosePeriodCommand command) => $"other:{command.OtherCode}";
            }
            """);

        var finding = Assert.Single(RunDefinitions(model, "hold-key-drift"));
        Assert.Contains("ClosePeriodCommandHoldDefinition", finding.Message);
        Assert.Contains("other:{OtherCode}", finding.Message);
        Assert.Contains("{periodCode}", finding.Message);
        Assert.Equal("use-case/spending.close-period", finding.Subject);
    }

    /// <summary>A hand-written hold definition whose key reads the stated input reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void MatchingHoldKeyTemplatePasses()
    {
        using var temp = TestCli.Temp("definitions");
        WriteProject(temp.Path);
        var folder = DefinitionFolder(temp.Path, out var handlerFile);
        var model = DefinitionModel(temp.Path, HoldRecordJson("{periodCode}"), handlerFile);
        WriteDefinition(folder, "ClosePeriodCommandHoldDefinition.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed class ClosePeriodCommandHoldDefinition
            {
                private static string HoldKeyOf(ClosePeriodCommand command) => command.PeriodCode.ToString();
            }
            """);

        Assert.Empty(RunDefinitions(model, "hold-key-drift"));
    }

    /// <summary>A hold key stated as a command member placeholder matches the same member read in code.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void CommandMemberHoldKeyTemplatePasses()
    {
        using var temp = TestCli.Temp("definitions");
        WriteProject(temp.Path);
        var folder = DefinitionFolder(temp.Path, out var handlerFile);
        var model = DefinitionModel(temp.Path, HoldRecordJson("{command.periodCode}"), handlerFile);
        WriteDefinition(folder, "ClosePeriodCommandHoldDefinition.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed class ClosePeriodCommandHoldDefinition
            {
                private static string HoldKeyOf(ClosePeriodCommand command) => command.PeriodCode.ToString();
            }
            """);

        Assert.Empty(RunDefinitions(model, "hold-key-drift"));
    }

    /// <summary>A non-partial Definitions file beside its generated sibling of the same stem reports definition-drift.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void NonPartialDefinitionsFileBesideGeneratedSiblingReports()
    {
        using var temp = TestCli.Temp("definitions");
        WriteProject(temp.Path);
        var folder = DefinitionFolder(temp.Path, out var handlerFile);
        var model = DefinitionModel(temp.Path, """{"title": "Close Period", "kind": "command"}""", handlerFile);
        WriteDefinition(folder, "ClosePeriodCommandAuditDefinition.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed class ClosePeriodCommandAuditDefinition
            {
            }
            """);
        WriteDefinition(folder, "ClosePeriodCommandAuditDefinition.generated.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed class ClosePeriodCommandAuditDefinition
            {
            }
            """);

        var finding = Assert.Single(RunDefinitions(model, "definition-drift"));
        Assert.Contains("non-partial duplicate", finding.Message);
        Assert.Contains("ClosePeriodCommandAuditDefinition.cs", finding.Message);
        Assert.Contains("ClosePeriodCommandAuditDefinition.generated.cs", finding.Message);
    }

    /// <summary>A partial Definitions file beside its generated sibling of the same stem reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message</proves>
    [Fact]
    public void PartialDefinitionsFileBesideGeneratedSiblingPasses()
    {
        using var temp = TestCli.Temp("definitions");
        WriteProject(temp.Path);
        var folder = DefinitionFolder(temp.Path, out var handlerFile);
        var model = DefinitionModel(temp.Path, """{"title": "Close Period", "kind": "command"}""", handlerFile);
        WriteDefinition(folder, "ClosePeriodCommandAuditDefinition.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed partial class ClosePeriodCommandAuditDefinition
            {
            }
            """);
        WriteDefinition(folder, "ClosePeriodCommandAuditDefinition.generated.cs", """
            namespace Library.Spending.Application.Periods.ClosePeriod.Definitions;

            internal sealed partial class ClosePeriodCommandAuditDefinition
            {
            }
            """);

        Assert.Empty(RunDefinitions(model, "definition-drift"));
    }

    /// <summary>A non-partial hand-written handler that suppresses its generated handler reports sync-suppressed and leaves the file untouched.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonPartialSuppressorReportsSyncSuppressedAndLeavesDiskUntouched()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatch(temp.Path);
        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        var suppressor = Path.Combine(handlerDir, "NoteBorrowOnLoanBorrowedEventHandler.cs");
        const string text = "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class NoteBorrowOnLoanBorrowedEventHandler { }\n";
        File.WriteAllText(suppressor, text);
        var model = SyncModel(temp.Path);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "sync-suppressed"
                && candidate.Message.Contains("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", StringComparison.Ordinal));
        Assert.Contains("NoteBorrowOnLoanBorrowedEventHandler.cs", finding.Message);
        Assert.Contains("NoteBorrowOnLoanBorrowedEventHandler.generated.cs", finding.Message);
        Assert.Equal(text, File.ReadAllText(suppressor));
    }

    /// <summary>A partial hand-written reaction handler companion beside a sealed generated reaction handler reports generated-partial-unauthorized.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialCompanionReportsNoSyncSuppressed()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatch(temp.Path);
        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        File.WriteAllText(
            Path.Combine(handlerDir, "NoteBorrowOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed partial class NoteBorrowOnLoanBorrowedEventHandler { }\n");
        var model = SyncModel(temp.Path);

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Code == "sync-suppressed");
        Assert.Contains(findings, candidate => candidate.Code == "generated-partial-unauthorized");
    }

    /// <summary>When OnlyModule scopes the model, SyncFileChecks skips other modules.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncFileChecksScopesToOnlyModuleWhenSet()
    {
        using var temp = ModelFixture.Prepare("small");
        EnableReactionDispatch(temp.Path);
        var handlerDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Reactions", "OnLoanBorrowed");
        Directory.CreateDirectory(handlerDir);
        File.WriteAllText(
            Path.Combine(handlerDir, "NoteBorrowOnLoanBorrowedEventHandler.cs"),
            "namespace Library.Lending.Application.Reactions.OnLoanBorrowed;\ninternal sealed class NoteBorrowOnLoanBorrowedEventHandler { }\n");

        var scopedModel = ModelBuilder.Build(ConsumerConfig.Load(temp.Path), onlyModule: "reporting");
        var findings = new List<Finding>();
        SyncFileChecks.Run(scopedModel, findings);

        Assert.DoesNotContain(findings, candidate => candidate.Path.Contains("Library.Lending", StringComparison.Ordinal));
    }

    /// <summary>Runs the definition check and keeps the findings of one code.</summary>
    /// <param name="model">The project model to check.</param>
    /// <param name="code">The finding code to keep.</param>
    /// <returns>The findings of the code.</returns>
    static List<Finding> RunDefinitions(ProjectModel model, string code)
    {
        var findings = new List<Finding>();
        DefinitionChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == code).ToList();
    }

    /// <summary>The close-period use case record JSON holding the given hold key template.</summary>
    /// <param name="holdKey">The consistency.holdKey template as written.</param>
    /// <returns>The record JSON.</returns>
    static string HoldRecordJson(string holdKey) =>
        "{\"title\": \"Close Period\", \"kind\": \"command\", \"inputs\": [{\"name\": \"periodCode\", \"meaning\": \"The period code.\", \"type\": \"string\"}], \"consistency\": {\"mode\": \"atomic\", \"guards\": [\"aggregate/spending.period\"], \"holdKey\": \"" + holdKey + "\"}}";

    /// <summary>A model with the close-period use case record and its handler at the file.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="recordJson">The use case record fields as JSON.</param>
    /// <param name="handlerFile">The handler file path.</param>
    /// <returns>The project model holding the record and the handler.</returns>
    static ProjectModel DefinitionModel(string root, string recordJson, string handlerFile)
    {
        var model = new ProjectModel { Config = ConsumerConfig.Load(root) };
        model.Records.Add(TestModel.Record("use-case", "use-case/spending.close-period", Path.Combine(root, "close-period.yaml"), recordJson));
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/spending.close-period",
            "spending",
            "ClosePeriodHandler",
            "",
            "command",
            handlerFile,
            Class: "ClosePeriodHandler",
            Line: 1,
            MessageType: "ClosePeriodCommand"));

        return model;
    }

    /// <summary>The close-period use case folder with its handler file written, and the handler file path.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="handlerFile">The handler file path written.</param>
    /// <returns>The absolute use case folder.</returns>
    static string DefinitionFolder(string root, out string handlerFile)
    {
        var folder = Path.Combine(root, "src", "Library.Spending", "Application", "Periods", "ClosePeriod");
        Directory.CreateDirectory(folder);
        handlerFile = Path.Combine(folder, "ClosePeriodHandler.cs");
        File.WriteAllText(
            handlerFile,
            "namespace Library.Spending.Application.Periods.ClosePeriod;\n\npublic sealed class ClosePeriodHandler\n{\n}\n");

        return folder;
    }

    /// <summary>Writes one Definitions file under the close-period use case folder.</summary>
    /// <param name="folder">The use case folder.</param>
    /// <param name="file">The Definitions file name.</param>
    /// <param name="text">The file text.</param>
    static void WriteDefinition(string folder, string file, string text)
    {
        var definitions = Path.Combine(folder, "Definitions");
        Directory.CreateDirectory(definitions);
        File.WriteAllText(Path.Combine(definitions, file), text);
    }

    /// <summary>Enables the reaction-dispatch sync target on the prepared fixture, clearing its seeded domain events first.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void EnableReactionDispatch(string root)
    {
        var fixtureEvents = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Events");

        if (Directory.Exists(fixtureEvents))
        {
            Directory.Delete(fixtureEvents, recursive: true);
        }

        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: reaction-dispatch\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n");
    }

    /// <summary>The sync model of the prepared fixture: the loans aggregate, the loan-borrowed event and the note-borrow reaction.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel SyncModel(string root)
    {
        var loan = TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan"}""");
        var borrowed = TestModel.Record(
            "domain-event",
            "domain-event/loan.loan-borrowed",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"),
            """
            {
              "title": "Loan Borrowed",
              "fields": [
                {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true}
              ]
            }
            """);
        var reaction = TestModel.Record(
            "reaction",
            "reaction/lending.note-borrow",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "reactions", "note-borrow", "note-borrow.yaml"),
            """
            {
              "title": "Note Borrow",
              "triggeredBy": ["domain-event/loan.loan-borrowed"],
              "effects": [{"sends": "notification/lending.notice"}]
            }
            """);

        return TestModel.Model(TestModel.Config(root), loan, borrowed, reaction);
    }

    /// <summary>Writes the fixture project with two modules, the Kernel and the Platform.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {
              "modules": ["src/Library.Spending", "src/Library.Reporting"],
              "kernel": "src/Library.Kernel", "platform": "src/Library.Platform"}}}
            """);
    }

    /// <summary>Writes one C# source file under a module project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="project">The project folder path under the source root.</param>
    /// <param name="file">The file name.</param>
    /// <param name="text">The file text.</param>
    static void WriteSource(string root, string project, string file, string text) =>
        WriteFile(root, Path.Combine("src", project), file, text);

    /// <summary>Writes one C# source file under a folder relative to the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="folder">The folder path relative to the fixture root.</param>
    /// <param name="file">The file name.</param>
    /// <param name="text">The file text.</param>
    static void WriteFile(string root, string folder, string file, string text)
    {
        var absolute = Path.Combine(root, folder);
        Directory.CreateDirectory(absolute);
        File.WriteAllText(Path.Combine(absolute, file), text);
    }
}
