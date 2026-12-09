using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Review;

/// <summary>Proves a type past the flat nullable budget groups its optional values instead of carrying a flat state bag.</summary>
public sealed class FlatNullableCheckTests
{
    /// <summary>Type Declaring Five Nullable Properties Reports.</summary>
    [Fact]
    public void TypeDeclaringFiveNullablePropertiesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs", StateClass("SubmitExpenseQuery", 5, 0));

        var finding = Assert.Single(Run(model));
        Assert.Contains("SubmitExpenseQuery", finding.Message);
        Assert.Contains("5", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Type Declaring Four Nullable Properties Passes.</summary>
    [Fact]
    public void TypeDeclaringFourNullablePropertiesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs", StateClass("SubmitExpenseQuery", 4, 0));

        Assert.Empty(Run(model));
    }

    /// <summary>Plain Properties Do Not Count Toward The Budget.</summary>
    [Fact]
    public void PlainPropertiesDoNotCountTowardTheBudget()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs", StateClass("SubmitExpenseQuery", 4, 2));

        Assert.Empty(Run(model));
    }

    /// <summary>Generic Nullable Properties Count Toward The Budget.</summary>
    [Fact]
    public void GenericNullablePropertiesCountTowardTheBudget()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs", GenericStateClass("SubmitExpenseQuery", 5));

        var finding = Assert.Single(Run(model));
        Assert.Contains("SubmitExpenseQuery", finding.Message);
    }

    /// <summary>Inherited Properties Keep Their Own Home.</summary>
    [Fact]
    public void InheritedPropertiesKeepTheirOwnHome()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs",
            StateClass("ExpenseQueryBase", 3, 0) + "\n" + StateClass("SubmitExpenseQuery", 3, 0).Replace("SubmitExpenseQuery", "SubmitExpenseQuery : ExpenseQueryBase"));

        Assert.Empty(Run(model));
    }

    /// <summary>Record Declaring Five Nullable Properties Reports.</summary>
    [Fact]
    public void RecordDeclaringFiveNullablePropertiesReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs",
            StateClass("SubmitExpenseQuery", 5, 0).Replace("public sealed class", "public sealed record"));

        var finding = Assert.Single(Run(model));
        Assert.Contains("SubmitExpenseQuery", finding.Message);
    }

    /// <summary>Record Positional Parameters Do Not Count Toward The Budget.</summary>
    [Fact]
    public void RecordPositionalParametersDoNotCountTowardTheBudget()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.cs",
            "namespace Library.Spending.Application.Expenses.SubmitExpense;\n\npublic sealed record SubmitExpenseQuery(string? First, string? Second, string? Third, string? Fourth, string? Fifth);");

        Assert.Empty(Run(model));
    }

    /// <summary>Interface Nullable Properties Pass.</summary>
    [Fact]
    public void InterfaceNullablePropertiesPass()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "ISubmitExpenseQuery.cs",
            StateClass("ISubmitExpenseQuery", 5, 0).Replace("public sealed class", "public interface").Replace("public string?", "string?"));

        Assert.Empty(Run(model));
    }

    /// <summary>Generated Type Passes.</summary>
    [Fact]
    public void GeneratedTypePasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Application", "Expenses", "SubmitExpense"), "SubmitExpenseQuery.g.cs", StateClass("SubmitExpenseQuery", 5, 0));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the flat nullable check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The flat state bag findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        FlatNullableChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "flat-state-wide").ToList();
    }

    /// <summary>A model with no records: the check reads backend source only.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the loaded configuration.</returns>
    static ProjectModel ModelWithoutRecords(string root) => new() { Config = ConsumerConfig.Load(root) };

    /// <summary>One class with the nullable and plain property counts.</summary>
    /// <param name="name">The class name.</param>
    /// <param name="nullable">How many nullable properties the class declares.</param>
    /// <param name="plain">How many plain properties the class declares.</param>
    /// <returns>The file text.</returns>
    static string StateClass(string name, int nullable, int plain)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Application.Expenses.SubmitExpense;",
            string.Empty,
            "public sealed class " + name,
            "{",
        };

        for (var index = 0; index < nullable; index++)
        {
            lines.Add("    public string? Value" + index + " { get; set; }");
        }

        for (var index = 0; index < plain; index++)
        {
            lines.Add("    public string Plain" + index + " { get; set; }");
        }

        lines.Add("}");

        return string.Join("\n", lines);
    }

    /// <summary>One class with generic nullable properties.</summary>
    /// <param name="name">The class name.</param>
    /// <param name="nullable">How many generic nullable properties the class declares.</param>
    /// <returns>The file text.</returns>
    static string GenericStateClass(string name, int nullable)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Application.Expenses.SubmitExpense;",
            string.Empty,
            "public sealed class " + name,
            "{",
        };

        for (var index = 0; index < nullable; index++)
        {
            lines.Add("    public Nullable<decimal> Amount" + index + " { get; set; }");
        }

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
