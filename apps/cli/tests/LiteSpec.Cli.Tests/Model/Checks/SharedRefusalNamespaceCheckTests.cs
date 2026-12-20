using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the shared refusal namespace: the reader reads the shared kernel catalog, and the namespace check reports a shared.* refusal declared in a module catalog or colliding with a module refusal code.</summary>
public sealed class SharedRefusalNamespaceCheckTests
{
    /// <summary>Shared Refusal Declared In The Shared Catalog Passes.</summary>
    [Fact]
    public void SharedRefusalDeclaredInTheSharedCatalogPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        model.RefusalSets.Add(Entry(
            "shared",
            "shared.money-invalid",
            BehaviorFile(temp.Path, "shared", "refusals.yaml")));

        Assert.DoesNotContain(
            Checker.Check(model).Findings,
            finding => finding.Code == "shared-refusal-invalid");
    }

    /// <summary>Shared Refusal Declared In The Behavior Root Catalog Passes.</summary>
    [Fact]
    public void SharedRefusalDeclaredInTheBehaviorRootCatalogPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        model.RefusalSets.Add(Entry(
            "shared",
            "shared.money-invalid",
            BehaviorFile(temp.Path, "refusals.yaml")));

        Assert.DoesNotContain(
            Checker.Check(model).Findings,
            finding => finding.Code == "shared-refusal-invalid");
    }

    /// <summary>Module Refusal Declared In Its Module Catalog Passes.</summary>
    [Fact]
    public void ModuleRefusalDeclaredInItsModuleCatalogPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        model.RefusalSets.Add(Entry(
            "tasks",
            "tasks.todo-missing",
            BehaviorFile(temp.Path, "modules", "tasks", "refusals.yaml")));

        Assert.DoesNotContain(
            Checker.Check(model).Findings,
            finding => finding.Code == "shared-refusal-invalid");
    }

    /// <summary>Shared Refusal Declared In A Module File Reports Invalid.</summary>
    [Fact]
    public void SharedRefusalDeclaredInAModuleFileReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        var file = BehaviorFile(temp.Path, "modules", "tasks", "refusals.yaml");
        model.RefusalSets.Add(Entry("tasks", "shared.money-invalid", file));

        var finding = Assert.Single(NamespaceFindings(model));

        Assert.Equal(file, finding.Path);
        Assert.Contains("shared.money-invalid", finding.Message, StringComparison.Ordinal);
        Assert.Contains("behavior/shared/refusals.yaml", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Shared Refusal Declared In An Aggregate File Reports Invalid.</summary>
    [Fact]
    public void SharedRefusalDeclaredInAnAggregateFileReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        var file = BehaviorFile(temp.Path, "modules", "tasks", "aggregates", "todos", "refusals.yaml");
        model.RefusalSets.Add(Entry("tasks", "shared.money-invalid", file, "todos"));

        var finding = Assert.Single(NamespaceFindings(model));

        Assert.Equal(file, finding.Path);
        Assert.Contains("shared.money-invalid", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Module Refusal Declared In The Shared Catalog Reports Invalid.</summary>
    [Fact]
    public void ModuleRefusalDeclaredInTheSharedCatalogReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        var file = BehaviorFile(temp.Path, "shared", "refusals.yaml");
        model.RefusalSets.Add(Entry("shared", "tasks.todo-missing", file));

        var finding = Assert.Single(NamespaceFindings(model));

        Assert.Equal(file, finding.Path);
        Assert.Contains("tasks.todo-missing", finding.Message, StringComparison.Ordinal);
        Assert.Contains("shared.*", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Shared Refusal Declared In A Module Catalog Reports Invalid.</summary>
    [Fact]
    public void SharedRefusalDeclaredInAModuleCatalogReportsInvalid()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        var file = BehaviorFile(temp.Path, "modules", "shared", "refusals.yaml");
        model.RefusalSets.Add(Entry("shared", "shared.money-invalid", file));

        var finding = Assert.Single(NamespaceFindings(model));

        Assert.Equal(file, finding.Path);
        Assert.Contains("shared.money-invalid", finding.Message, StringComparison.Ordinal);
        Assert.Contains("cannot own the shared.* namespace", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Shared Refusal Declared In The Catalog And A Module File Reports Collision.</summary>
    [Fact]
    public void SharedRefusalDeclaredInTheCatalogAndAModuleFileReportsCollision()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        var sharedFile = BehaviorFile(temp.Path, "shared", "refusals.yaml");
        var moduleFile = BehaviorFile(temp.Path, "modules", "tasks", "refusals.yaml");
        model.RefusalSets.Add(Entry("shared", "shared.money-invalid", sharedFile));
        model.RefusalSets.Add(Entry("tasks", "shared.money-invalid", moduleFile));

        var findings = new List<LiteSpec.Model.Finding>();
        LiteSpec.Cli.Model.Checks.Behavior.SharedRefusalNamespaceChecks.Run(model, findings);

        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, finding => finding.Message.Contains("more than once", StringComparison.Ordinal));
        Assert.All(
            findings,
            finding => Assert.Equal(moduleFile, finding.Path));
    }

    /// <summary>Shared Refusal Declared In Both Shared Catalogs Reports Collision.</summary>
    [Fact]
    public void SharedRefusalDeclaredInBothSharedCatalogsReportsCollision()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        model.RefusalSets.Add(Entry(
            "shared",
            "shared.money-invalid",
            BehaviorFile(temp.Path, "shared", "refusals.yaml")));
        model.RefusalSets.Add(Entry(
            "shared",
            "shared.money-invalid",
            BehaviorFile(temp.Path, "refusals.yaml")));

        var finding = Assert.Single(NamespaceFindings(model));

        Assert.Contains("more than once", finding.Message, StringComparison.Ordinal);
        Assert.Contains("shared.money-invalid", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Reader Reads A Shared Refusal From The Shared Catalog.</summary>
    [Fact]
    public void ReaderReadsASharedRefusalFromTheSharedCatalog()
    {
        using var temp = TestCli.Temp("checks");
        Project(temp.Path);
        File.WriteAllText(BehaviorFile(temp.Path, "shared", "refusals.yaml"), """
            type: refusal-set
            summary: The shared kernel refusals.
            scope: shared
            refusals:
            - id: refusal/shared.money-invalid
              title: Money Invalid
              meaning: The amount is not a valid amount of money.
              category: invalid-input
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(problems);
        var entry = Assert.Single(entries);
        Assert.Equal("shared", entry.Module);
        Assert.Equal("shared.money-invalid", entry.Code);
    }

    /// <summary>Reader Reads A Shared Refusal From The Behavior Root Catalog.</summary>
    [Fact]
    public void ReaderReadsASharedRefusalFromTheBehaviorRootCatalog()
    {
        using var temp = TestCli.Temp("checks");
        Project(temp.Path);
        File.WriteAllText(BehaviorFile(temp.Path, "refusals.yaml"), """
            type: refusal-set
            summary: The shared kernel refusals.
            refusals:
            - id: refusal/shared.money-invalid
              title: Money Invalid
              meaning: The amount is not a valid amount of money.
              category: invalid-input
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(problems);
        var entry = Assert.Single(entries);
        Assert.Equal("shared", entry.Module);
        Assert.Equal("shared.money-invalid", entry.Code);
    }

    /// <summary>Reader Keeps A Shared Refusal Declared In A Module File For The Namespace Check.</summary>
    [Fact]
    public void ReaderKeepsASharedRefusalDeclaredInAModuleFileForTheNamespaceCheck()
    {
        using var temp = TestCli.Temp("checks");
        var model = Project(temp.Path);
        var file = BehaviorFile(temp.Path, "modules", "tasks", "refusals.yaml");
        File.WriteAllText(file, """
            type: refusal-set
            summary: The refusals the tasks module raises.
            refusals:
            - id: refusal/shared.money-invalid
              title: Money Invalid
              meaning: The amount is not a valid amount of money.
              category: invalid-input
            - id: refusal/tasks.todo-missing
              title: Todo Missing
              meaning: The todo is not there.
              category: not-found
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(problems);
        Assert.Equal(2, entries.Count);
        Assert.Contains(entries, entry => entry.Module == "tasks" && entry.Code == "shared.money-invalid");

        model.RefusalSets.AddRange(entries);
        var finding = Assert.Single(NamespaceFindings(model));
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Reader Rejects A Foreign Home In A Module File.</summary>
    [Fact]
    public void ReaderRejectsAForeignHomeInAModuleFile()
    {
        using var temp = TestCli.Temp("checks");
        Project(temp.Path);
        File.WriteAllText(BehaviorFile(temp.Path, "modules", "tasks", "refusals.yaml"), """
            type: refusal-set
            summary: The refusals the tasks module raises.
            refusals:
            - id: refusal/lending.loan-missing
              title: Loan Missing
              meaning: The loan is not there.
              category: not-found
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(entries);
        var problem = Assert.Single(problems);
        Assert.Equal("record-invalid", problem.Code);
        Assert.Contains("refusal/lending.loan-missing", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>Reader Rejects A Module Code In The Shared Catalog.</summary>
    [Fact]
    public void ReaderRejectsAModuleCodeInTheSharedCatalog()
    {
        using var temp = TestCli.Temp("checks");
        Project(temp.Path);
        File.WriteAllText(BehaviorFile(temp.Path, "shared", "refusals.yaml"), """
            type: refusal-set
            summary: The shared kernel refusals.
            refusals:
            - id: refusal/tasks.todo-missing
              title: Todo Missing
              meaning: The todo is not there.
              category: not-found
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(entries);
        var problem = Assert.Single(problems);
        Assert.Equal("record-invalid", problem.Code);
        Assert.Contains("refusal/shared.", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>Reader Rejects A Module Scope In The Shared Catalog.</summary>
    [Fact]
    public void ReaderRejectsAModuleScopeInTheSharedCatalog()
    {
        using var temp = TestCli.Temp("checks");
        Project(temp.Path);
        File.WriteAllText(BehaviorFile(temp.Path, "shared", "refusals.yaml"), """
            type: refusal-set
            summary: The shared kernel refusals.
            scope: module
            refusals:
            - id: refusal/shared.money-invalid
              title: Money Invalid
              meaning: The amount is not a valid amount of money.
              category: invalid-input
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(entries);
        var problem = Assert.Single(problems);
        Assert.Equal("record-invalid", problem.Code);
        Assert.Contains("scope", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>Reader Rejects A Shared Scope In A Module File.</summary>
    [Fact]
    public void ReaderRejectsASharedScopeInAModuleFile()
    {
        using var temp = TestCli.Temp("checks");
        Project(temp.Path);
        File.WriteAllText(BehaviorFile(temp.Path, "modules", "tasks", "refusals.yaml"), """
            type: refusal-set
            summary: The refusals the tasks module raises.
            scope: shared
            refusals:
            - id: refusal/tasks.todo-missing
              title: Todo Missing
              meaning: The todo is not there.
              category: not-found
            """);

        var (entries, problems) = ReadBehavior(temp.Path);

        Assert.Empty(entries);
        var problem = Assert.Single(problems);
        Assert.Equal("record-invalid", problem.Code);
        Assert.Contains("scope", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>The shared-refusal-invalid findings of a check run over the model.</summary>
    /// <param name="model">The project model holding the refusal sets.</param>
    /// <returns>The shared refusal namespace findings, in report order.</returns>
    static List<Finding> NamespaceFindings(ProjectModel model) =>
        Checker.Check(model).Findings
            .Where(finding => finding.Code == "shared-refusal-invalid")
            .ToList();

    /// <summary>Reads the refusal sets under the consumer root's behavior folder.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <returns>The read entries and the problems the reader reported.</returns>
    static (List<RefusalEntry> Entries, List<Finding> Problems) ReadBehavior(string root)
    {
        var problems = new List<Finding>();
        var entries = RefusalSetReader.Read(TestModel.Config(root), problems);

        return (entries, problems);
    }

    /// <summary>Reads one refusal entry as the reader yields it.</summary>
    /// <param name="module">The module that declares the refusal, or shared for the shared catalog.</param>
    /// <param name="code">The refusal code.</param>
    /// <param name="file">The refusal set file that declares it.</param>
    /// <param name="aggregate">The aggregate folder holding the refusal set, or null for a module-level refusal.</param>
    /// <returns>The refusal entry.</returns>
    static RefusalEntry Entry(string module, string code, string file, string? aggregate = null) =>
        new(module, code, "The refusal meaning.", file, aggregate);

    /// <summary>A model rooted at the folder, with a dotnet declaration naming the modules folder.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <returns>The project model holding no records.</returns>
    static ProjectModel Project(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        Directory.CreateDirectory(Path.Combine(root, "apps", "api", "src", "Library.Modules", "Spending"));
        Directory.CreateDirectory(Path.Combine(root, "apps", "api", "src", "Library.Modules", "Reporting"));
        File.WriteAllText(Path.Combine(root, ".litespec", "project.yaml"), """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {"modules": "apps/api/src/Library.Modules"}}}
            """);

        return TestModel.Model(TestModel.Config(root));
    }

    /// <summary>One refusal file path under the behavior folder, with its folders created.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="segments">The path segments under the behavior folder.</param>
    /// <returns>The full path to the file.</returns>
    static string BehaviorFile(string root, params string[] segments)
    {
        var parts = new List<string> { root, ".litespec", "behavior" };
        parts.AddRange(segments);
        var file = Path.Combine([.. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        return file;
    }
}

