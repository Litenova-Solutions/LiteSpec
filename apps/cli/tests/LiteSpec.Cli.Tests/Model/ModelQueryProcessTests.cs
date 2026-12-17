using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Links;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves <c>model query</c> on a process id returns the process with its participants and steps.</summary>
public sealed class ModelQueryProcessTests
{
    /// <summary>A process query returns the process with its trigger, participants, steps and completion.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void ProcessQueryReturnsTheProcessWithItsParticipantsAndSteps()
    {
        using var temp = TestCli.Temp("query-process");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(Path.Combine(temp.Path, ".litespec", "project.yaml"), "{}");

        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        model.Records.Add(Rec(
            "process", "process/lending.loan-follow-up", Path.Combine(temp.Path, "loan-follow-up.yaml"),
            """
            {"title": "Loan Follow-Up", "triggeredBy": "domain-event/loan.loan-borrowed", "correlationKey": "loanId",
            "participants": ["module/lending"],
            "steps": [{"id": "place-hold", "runs": "use-case/lending.place-hold"},
                {"id": "extend-loan", "runs": "use-case/lending.extend-loan", "after": ["place-hold"]}],
            "completesWith": {"runs": "use-case/lending.extend-loan"},
            "serves": ["goal/lending.quicker-loans"]}
            """));

        var output = RecordQuery.Query(model, "process/lending.loan-follow-up");

        Assert.NotNull(output);
        using var parsed = JsonDocument.Parse(output);
        var root = parsed.RootElement;
        Assert.Equal("process", root.GetProperty("type").GetString());
        Assert.Equal("process/lending.loan-follow-up", root.GetProperty("id").GetString());
        Assert.Equal("domain-event/loan.loan-borrowed", root.GetProperty("fields").GetProperty("triggeredBy").GetString());
        Assert.Equal("loanId", root.GetProperty("fields").GetProperty("correlationKey").GetString());
        Assert.Equal(
            ["module/lending"],
            root.GetProperty("fields").GetProperty("participants").EnumerateArray().Select(entry => entry.GetString()).ToList());

        var steps = root.GetProperty("fields").GetProperty("steps").EnumerateArray().ToList();
        Assert.Equal(2, steps.Count);
        Assert.Equal("place-hold", steps[0].GetProperty("id").GetString());
        Assert.Equal("use-case/lending.place-hold", steps[0].GetProperty("runs").GetString());
        Assert.Equal("extend-loan", steps[1].GetProperty("id").GetString());
        Assert.Equal(
            ["place-hold"],
            steps[1].GetProperty("after").EnumerateArray().Select(entry => entry.GetString()).ToList());
        Assert.Equal(
            "use-case/lending.extend-loan",
            root.GetProperty("fields").GetProperty("completesWith").GetProperty("runs").GetString());
    }

    /// <summary>Search finds a process by its identifier.</summary>
    /// <proves>litespec/core/agent#select-task-context</proves>
    [Fact]
    public void SearchFindsAProcessByItsIdentifier()
    {
        using var temp = TestCli.Temp("query-process");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(Path.Combine(temp.Path, ".litespec", "project.yaml"), "{}");

        var model = new ProjectModel { Config = ConsumerConfig.Load(temp.Path) };
        model.Records.Add(Rec(
            "process", "process/lending.loan-follow-up", Path.Combine(temp.Path, "loan-follow-up.yaml"),
            """{"title": "Loan Follow-Up", "summary": "When a loan is borrowed, the process places a hold."}"""));

        Assert.Contains(RecordQuery.Search(model, "loan-follow-up"), record => record.Id == "process/lending.loan-follow-up");
    }

    /// <summary>Builds one in-memory record from its JSON body.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="file">The file the record sits in.</param>
    /// <param name="json">The record body.</param>
    /// <returns>The record.</returns>
    static Record Rec(string type, string id, string file, string json)
    {
        using var document = JsonDocument.Parse(json);

        return new Record
        {
            Type = type,
            Id = id,
            Title = id,
            File = file,
            Line = 1,
            Raw = document.RootElement.Clone(),
        };
    }
}
