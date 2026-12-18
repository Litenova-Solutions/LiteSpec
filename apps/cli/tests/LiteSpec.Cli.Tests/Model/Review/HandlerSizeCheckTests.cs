using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Review;

/// <summary>Proves a handler past its line or complexity budget splits, and any other production class past one hundred lines splits.</summary>
public sealed class HandlerSizeCheckTests
{
    /// <summary>Handler Spanning One Hundred One Lines Reports.</summary>
    [Fact]
    public void HandlerSpanningOneHundredOneLinesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", FieldsHandler("SubmitExpense", "SubmitExpenseHandler", 98));

        var finding = Assert.Single(Run(model));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("SubmitExpenseHandler", finding.Message);
        Assert.Contains("spans 101 lines", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Handler Spanning One Hundred Lines Passes.</summary>
    [Fact]
    public void HandlerSpanningOneHundredLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", FieldsHandler("SubmitExpense", "SubmitExpenseHandler", 97));

        Assert.Empty(Run(model));
    }

    /// <summary>Method Spanning Forty Six Lines Reports.</summary>
    [Fact]
    public void MethodSpanningFortySixLinesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", MethodHandler("SubmitExpense", "SubmitExpenseHandler", 43));

        var finding = Assert.Single(Run(model));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("SubmitExpenseHandler.Handle", finding.Message);
        Assert.Contains("spans 46 lines", finding.Message);
    }

    /// <summary>Method Spanning Forty Five Lines Passes.</summary>
    [Fact]
    public void MethodSpanningFortyFiveLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", MethodHandler("SubmitExpense", "SubmitExpenseHandler", 42));

        Assert.Empty(Run(model));
    }

    /// <summary>Eleven Branch Method Reports.</summary>
    [Fact]
    public void ElevenBranchMethodReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", BranchHandler("SubmitExpense", "SubmitExpenseHandler", 11, false));

        var finding = Assert.Single(Run(model));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("SubmitExpenseHandler.Total", finding.Message);
        Assert.Contains("cognitive complexity 11", finding.Message);
    }

    /// <summary>Ten Branch Method Passes.</summary>
    [Fact]
    public void TenBranchMethodPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", BranchHandler("SubmitExpense", "SubmitExpenseHandler", 10, false));

        Assert.Empty(Run(model));
    }

    /// <summary>Nested Branches Report.</summary>
    [Fact]
    public void NestedBranchesReport()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", NestedHandler("SubmitExpense", "SubmitExpenseHandler"));

        var finding = Assert.Single(Run(model));
        Assert.Contains("cognitive complexity 16", finding.Message);
    }

    /// <summary>Recursion Counts Toward Complexity.</summary>
    [Fact]
    public void RecursionCountsTowardComplexity()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", BranchHandler("SubmitExpense", "SubmitExpenseHandler", 10, true));

        var finding = Assert.Single(Run(model));
        Assert.Equal("S", finding.Tier);
        Assert.Contains("cognitive complexity 11", finding.Message);
    }

    /// <summary>Non Handler Spanning One Hundred One Lines Reports.</summary>
    [Fact]
    public void NonHandlerSpanningOneHundredOneLinesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseTotals.cs",
            FieldsHandler("SubmitExpense", "SubmitExpenseTotals", 98));

        var finding = Assert.Single(Run(model));
        Assert.Equal("class-size-limit", finding.Code);
        Assert.Contains("SubmitExpenseTotals", finding.Message);
        Assert.Contains("spans 101 lines", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Non Handler Spanning One Hundred Lines Passes.</summary>
    [Fact]
    public void NonHandlerSpanningOneHundredLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseTotals.cs",
            FieldsHandler("SubmitExpense", "SubmitExpenseTotals", 97));

        Assert.Empty(Run(model));
    }

    /// <summary>Migration Spanning Four Hundred Lines Passes.</summary>
    [Fact]
    public void MigrationSpanningFourHundredLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Infrastructure", "Persistence"), "AddExpenseIndex.cs",
            MigrationTable("AddExpenseIndex", 397));

        Assert.Empty(Run(model));
    }

    /// <summary>Variant Set Table Spanning Four Hundred Lines Passes.</summary>
    [Fact]
    public void VariantSetTableSpanningFourHundredLinesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Rulebooks", "Library.Travel.Germany"), "GermanyRates.cs",
            FieldsHandler("SubmitExpense", "GermanyRates", 397));

        Assert.Empty(Run(model));
    }

    /// <summary>Generated Handler Passes.</summary>
    [Fact]
    public void GeneratedHandlerPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.g.cs", FieldsHandler("SubmitExpense", "SubmitExpenseHandler", 198));

        Assert.Empty(Run(model));
    }

    /// <summary>Small Handler Passes.</summary>
    [Fact]
    public void SmallHandlerPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseHandler.cs", MethodHandler("SubmitExpense", "SubmitExpenseHandler", 3));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the handler size check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The handler and class size findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        HandlerSizeChecks.Run(model, findings);

        return findings.Where(finding => finding.Code is "handler-size-limit" or "class-size-limit").ToList();
    }

    /// <summary>A model with no records: the check reads backend source only.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the loaded configuration.</returns>
    static ProjectModel ModelWithoutRecords(string root) => new() { Config = ConsumerConfig.Load(root) };

    /// <summary>One handler class holding only fields, spanning three lines more than the field count.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The class name.</param>
    /// <param name="fields">How many field lines the class holds.</param>
    /// <returns>The file text.</returns>
    static string FieldsHandler(string useCase, string name, int fields)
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

    /// <summary>One migration class holding only fields, spanning three lines more than the field count.</summary>
    /// <param name="name">The class name.</param>
    /// <param name="fields">How many field lines the class holds.</param>
    /// <returns>The file text.</returns>
    static string MigrationTable(string name, int fields)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Infrastructure.Persistence;",
            string.Empty,
            "public sealed partial class " + name + " : Migration",
            "{",
        };

        for (var index = 0; index < fields; index++)
        {
            lines.Add("    private int _field" + index + ";");
        }

        lines.Add("}");

        return string.Join("\n", lines);
    }

    /// <summary>One handler class holding one straight-line method, spanning three lines more than the statement count.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The handler class name.</param>
    /// <param name="statements">How many statement lines the method holds.</param>
    /// <returns>The file text.</returns>
    static string MethodHandler(string useCase, string name, int statements)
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

    /// <summary>One handler class holding one method with single-line branches, each scoring one point, and an optional self call scoring one more.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The handler class name.</param>
    /// <param name="branches">How many single-line branches the method holds.</param>
    /// <param name="recurses">Whether the method calls itself.</param>
    /// <returns>The file text.</returns>
    static string BranchHandler(string useCase, string name, int branches, bool recurses)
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

        lines.Add(recurses ? "        return Total(value - 1) + count;" : "        return count;");
        lines.Add("    }");
        lines.Add("}");

        return string.Join("\n", lines);
    }

    /// <summary>One handler class holding ten single-line branches with one branch nesting a loop and a decision, scoring sixteen points.</summary>
    /// <param name="useCase">The use case folder name.</param>
    /// <param name="name">The handler class name.</param>
    /// <returns>The file text.</returns>
    static string NestedHandler(string useCase, string name)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Application.Expenses." + useCase + ";",
            string.Empty,
            "public sealed class " + name,
            "{",
            "    public int Total(int first, int second)",
            "    {",
            "        var count = 0;",
        };

        for (var index = 0; index < 10; index++)
        {
            lines.Add("        if (first == " + index + ") count++;");
        }

        lines.Add("        if (first == 10)");
        lines.Add("        {");
        lines.Add("            foreach (var line in Lines())");
        lines.Add("            {");
        lines.Add("                if (second == 10)");
        lines.Add("                {");
        lines.Add("                    count++;");
        lines.Add("                }");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("        return count;");
        lines.Add("    }");
        lines.Add("}");

        return string.Join("\n", lines);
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
