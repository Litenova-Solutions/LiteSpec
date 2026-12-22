using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Tests.Model.Checks;
using Record = LiteSpec.Cli.Model.Records.Record;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Review;

/// <summary>Proves a use case past the inline queries budget moves its reads to a local read model or screen composition.</summary>
public sealed class EffectsQueriesBudgetCheckTests
{
    /// <summary>Use Case Declaring Four Queries Reports.</summary>
    [Fact]
    public void UseCaseDeclaringFourQueriesReports()
    {
        using var temp = TestCli.Temp("review");
        var model = TestModel.Model(TestModel.Config(temp.Path), UseCase(temp.Path, "use-case/spending.submit-expense", 4, 0));

        var finding = Assert.Single(Run(model));
        Assert.Contains("use-case/spending.submit-expense", finding.Message);
        Assert.Contains("4", finding.Message);
        Assert.Equal("use-case/spending.submit-expense", finding.Subject);
    }

    /// <summary>Use Case Declaring Three Queries Passes.</summary>
    [Fact]
    public void UseCaseDeclaringThreeQueriesPasses()
    {
        using var temp = TestCli.Temp("review");
        var model = TestModel.Model(TestModel.Config(temp.Path), UseCase(temp.Path, "use-case/spending.submit-expense", 3, 0));

        Assert.Empty(Run(model));
    }

    /// <summary>Sends Do Not Count Toward The Budget.</summary>
    [Fact]
    public void SendsDoNotCountTowardTheBudget()
    {
        using var temp = TestCli.Temp("review");
        var model = TestModel.Model(TestModel.Config(temp.Path), UseCase(temp.Path, "use-case/spending.submit-expense", 3, 2));

        Assert.Empty(Run(model));
    }

    /// <summary>Reaction Declaring Four Queries Passes.</summary>
    [Fact]
    public void ReactionDeclaringFourQueriesPasses()
    {
        using var temp = TestCli.Temp("review");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record(
                "reaction",
                "reaction/spending.notify-finance",
                Path.Combine(temp.Path, "reaction.yaml"),
                """{"effects": [{"queries": "use-case/reporting.expense-lines"}, {"queries": "use-case/reporting.expense-lines"}, {"queries": "use-case/reporting.expense-lines"}, {"queries": "use-case/reporting.expense-lines"}]}"""));

        Assert.Empty(Run(model));
    }

    /// <summary>Runs the effects queries budget check and keeps its findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The effects queries budget findings.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        EffectsQueriesBudgetChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "effects-queries-limit").ToList();
    }

    /// <summary>One command use case with the query and send counts.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="id">The use case identifier.</param>
    /// <param name="queries">How many queries edges the use case declares.</param>
    /// <param name="sends">How many sends edges the use case declares.</param>
    /// <returns>The use case record.</returns>
    static Record UseCase(string root, string id, int queries, int sends)
    {
        var edges = new List<string>();

        for (var index = 0; index < queries; index++)
        {
            edges.Add("""{"queries": "use-case/reporting.expense-lines"}""");
        }

        for (var index = 0; index < sends; index++)
        {
            edges.Add("""{"sends": "notification/spending.receipt-ready"}""");
        }

        return TestModel.Record(
            "use-case",
            id,
            Path.Combine(root, "case.yaml"),
            """{"kind": "command", "effects": [""" + string.Join(", ", edges) + "]}");
    }
}
