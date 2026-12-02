using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Review;

/// <summary>Proves a repository past the method budget moves its analytical and reporting queries to a read model or the read context.</summary>
public sealed class RepositoryBudgetCheckTests
{
    /// <summary>Repository Declaring Thirteen Methods Reports.</summary>
    [Fact]
    public void RepositoryDeclaringThirteenMethodsReports()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Ports", "Expenses"), "IExpenseRepository.cs", RepositoryInterface("IExpenseRepository", 13));

        var finding = Assert.Single(Run(model));
        Assert.Contains("IExpenseRepository", finding.Message);
        Assert.Contains("13", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Repository Declaring Twelve Methods Passes.</summary>
    [Fact]
    public void RepositoryDeclaringTwelveMethodsPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Ports", "Expenses"), "IExpenseRepository.cs", RepositoryInterface("IExpenseRepository", 12));

        Assert.Empty(Run(model));
    }

    /// <summary>Properties Do Not Count Toward The Budget.</summary>
    [Fact]
    public void PropertiesDoNotCountTowardTheBudget()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Ports", "Expenses"), "IExpenseRepository.cs", RepositoryInterface("IExpenseRepository", 12, 3));

        Assert.Empty(Run(model));
    }

    /// <summary>Interface Outside Repositories Passes.</summary>
    [Fact]
    public void InterfaceOutsideRepositoriesPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Ports", "Expenses"), "IExpenseLookup.cs", RepositoryInterface("IExpenseLookup", 13));

        Assert.Empty(Run(model));
    }

    /// <summary>Two Over Budget Repositories Report Twice.</summary>
    [Fact]
    public void TwoOverBudgetRepositoriesReportTwice()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Ports", "Expenses"), "IExpenseRepository.cs", RepositoryInterface("IExpenseRepository", 13));
        WriteSource(temp.Path, Path.Combine("Library.Reporting", "Ports", "Reimbursements"), "IReimbursementRepository.cs", RepositoryInterface("IReimbursementRepository", 14));

        Assert.Equal(2, Run(model).Count);
    }

    /// <summary>Generated Repository Passes.</summary>
    [Fact]
    public void GeneratedRepositoryPasses()
    {
        using var temp = TestCli.Temp("review");
        WriteProject(temp.Path);
        var model = ModelWithoutRecords(temp.Path);
        WriteSource(temp.Path, Path.Combine("Library.Spending", "Ports", "Expenses"), "IExpenseRepository.g.cs", RepositoryInterface("IExpenseRepository", 13));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the repository budget check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The repository budget findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        RepositoryBudgetChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "repository-method-limit").ToList();
    }

    /// <summary>A model with no records: the check reads backend source only.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The project model holding the loaded configuration.</returns>
    static ProjectModel ModelWithoutRecords(string root) => new() { Config = ConsumerConfig.Load(root) };

    /// <summary>One repository interface with the method and property counts.</summary>
    /// <param name="name">The interface name.</param>
    /// <param name="methods">How many methods the interface declares.</param>
    /// <param name="properties">How many properties the interface declares.</param>
    /// <returns>The file text.</returns>
    static string RepositoryInterface(string name, int methods, int properties = 0)
    {
        var lines = new List<string>
        {
            "namespace Library.Spending.Ports.Expenses;",
            string.Empty,
            "public interface " + name,
            "{",
        };

        for (var index = 0; index < methods; index++)
        {
            lines.Add("    Task<Expense> Load" + index + "(Guid id, CancellationToken cancellationToken);");
        }

        for (var index = 0; index < properties; index++)
        {
            lines.Add("    Guid Scope" + index + " { get; }");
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
