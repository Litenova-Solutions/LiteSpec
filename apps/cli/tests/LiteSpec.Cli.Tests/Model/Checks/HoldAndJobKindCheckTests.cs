using LiteSpec.Cli.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves a consistency hold waits a strictly positive duration and a job declares the schedule and dispatch its kind requires.</summary>
public sealed class HoldAndJobKindCheckTests
{
    /// <summary>A zero patience reports hold-duration-invalid.</summary>
    [Fact]
    public void ZeroPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "PT0S"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A zero holdDuration reports hold-duration-invalid.</summary>
    [Fact]
    public void ZeroHoldDurationReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "holdDuration": "P0D"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A negative patience reports hold-duration-invalid.</summary>
    [Fact]
    public void NegativePatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "-PT30S"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A patience that reads as no duration reports hold-duration-invalid.</summary>
    [Fact]
    public void UnreadablePatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "soon"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>Positive patience and holdDuration pass.</summary>
    [Fact]
    public void PositiveHoldPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "PT30S", "holdDuration": "PT5M"}}"""));

        Assert.DoesNotContain("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A consistency with no hold member passes.</summary>
    [Fact]
    public void NoHoldMemberPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record"}}"""));

        Assert.DoesNotContain("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a recurring schedule and one command passes.</summary>
    [Fact]
    public void RecurringCommandValidPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a cron schedule and one command passes.</summary>
    [Fact]
    public void RecurringCommandCronPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"cron": "0 * * * *"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with no schedule reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandNoScheduleReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job that only starts up reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandStartupOnlyReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"at": "startup"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a zero interval reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandZeroIntervalReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT0S"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with no command effect reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandNoEffectReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"sends": "notification/tasks.reminder-due"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job running two commands reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandTwoRunsReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job running a query reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandRunsQueryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.list-todo-items", """{"kind": "query"}"""),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"runs": "use-case/tasks.list-todo-items"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job with schedule constants and two dispatches passes.</summary>
    [Fact]
    public void FanOutWorkerValidPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"cron": "0 * * * *"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job sending only passes.</summary>
    [Fact]
    public void FanOutWorkerSendsOnlyPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"every": "PT15M"}, "effects": [{"sends": "notification/tasks.reminder-due"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job with no schedule reports job-kind-invalid.</summary>
    [Fact]
    public void FanOutWorkerNoScheduleReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job with a single dispatch reports job-kind-invalid.</summary>
    [Fact]
    public void FanOutWorkerSingleDispatchReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"every": "PT1H"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job with a zero interval in seconds reports job-kind-invalid.</summary>
    [Fact]
    public void FanOutWorkerZeroEveryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"every": "PT0S"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job with a zero interval in days reports job-kind-invalid.</summary>
    [Fact]
    public void FanOutWorkerZeroDayEveryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"every": "P0D"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job with a negative interval reports job-kind-invalid.</summary>
    [Fact]
    public void FanOutWorkerNegativeEveryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"every": "-PT15M"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A fan-out-worker job that runs at startup with two dispatches passes.</summary>
    [Fact]
    public void FanOutWorkerStartupOnlyPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Command(temp.Path, "use-case/tasks.complete-todo-item"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "fan-out-worker", "schedule": {"at": "startup"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}, {"runs": "use-case/tasks.complete-todo-item"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A scheduled job with a single dispatch passes the job kind check.</summary>
    [Fact]
    public void ScheduledJobUnaffectedPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "scheduled", "schedule": {"every": "PT1H"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A negative holdDuration reports hold-duration-invalid.</summary>
    [Fact]
    public void NegativeHoldDurationReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "holdDuration": "-PT30S"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>An empty patience reports hold-duration-invalid.</summary>
    [Fact]
    public void EmptyPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": ""}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A patience that is no string and no number reports hold-duration-invalid.</summary>
    [Fact]
    public void NonStringPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": true}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A numeric zero patience reports hold-duration-invalid.</summary>
    [Fact]
    public void NumericZeroPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": 0}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A numeric patience in seconds passes.</summary>
    [Fact]
    public void NumericSecondsPatiencePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": 30}}"""));

        Assert.DoesNotContain("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A patience of whole seconds as text passes.</summary>
    [Fact]
    public void StringSecondsPatiencePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "45"}}"""));

        Assert.DoesNotContain("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A patience stated as a TimeSpan expression passes.</summary>
    [Fact]
    public void TimeSpanExpressionPatiencePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "TimeSpan.FromSeconds(45)"}}"""));

        Assert.DoesNotContain("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A patience in years reports hold-duration-invalid.</summary>
    [Fact]
    public void YearPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "P1Y"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A patience in date months reports hold-duration-invalid.</summary>
    [Fact]
    public void DateMonthPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "P1M"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>An overflowing patience reports hold-duration-invalid.</summary>
    [Fact]
    public void OverflowingPatienceReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.complete-todo-item",
                """{"kind": "command", "consistency": {"mode": "per-record", "patience": "P100000000000000000000D"}}"""));

        Assert.Contains("hold-duration-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a negative interval reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandNegativeEveryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "-PT30S"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a signed zero interval reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandPlusZeroEveryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "+PT0S"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a blank interval reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandWhitespaceEveryReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "   "}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job dispatching through the queries member reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandQueriesMemberReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            UseCase(temp.Path, "use-case/tasks.list-todo-items", """{"kind": "query"}"""),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"queries": "use-case/tasks.list-todo-items"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job running a use case no record holds reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandUnresolvedTargetReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"runs": "use-case/tasks.missing-command"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job running a record that is no use case reports job-kind-invalid.</summary>
    [Fact]
    public void RecurringCommandNonUseCaseTargetReports()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Aggregate(temp.Path, "aggregate/tasks.todo-list"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "PT1H"}, "effects": [{"runs": "aggregate/tasks.todo-list"}]}"""));

        Assert.Contains("job-kind-invalid", TestModel.Codes(model));
    }

    /// <summary>A recurring-command job with a setting reference interval and one command passes.</summary>
    [Fact]
    public void SettingReferenceEveryPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            Command(temp.Path, "use-case/tasks.send-due-reminders"),
            Setting(temp.Path, "setting/reminders.scan-interval"),
            Job(temp.Path, "send-due-reminders",
                """{"kind": "recurring-command", "schedule": {"every": "setting/reminders.scan-interval"}, "effects": [{"runs": "use-case/tasks.send-due-reminders"}]}"""));

        Assert.DoesNotContain("job-kind-invalid", TestModel.Codes(model));
    }

    private static LiteSpec.Cli.Model.Records.Record Command(string root, string id) =>
        UseCase(root, id, """{"kind": "command"}""");

    private static LiteSpec.Cli.Model.Records.Record UseCase(string root, string id, string json) => TestModel.Record(
        "use-case", id, Path.Combine(root, id.Replace('/', '-') + ".yaml"), json);

    private static LiteSpec.Cli.Model.Records.Record Job(string root, string name, string json) => TestModel.Record(
        "job", $"job/tasks.{name}", Path.Combine(root, name + ".yaml"), json);

    private static LiteSpec.Cli.Model.Records.Record Aggregate(string root, string id) => TestModel.Record(
        "aggregate", id, Path.Combine(root, id.Replace('/', '-') + ".yaml"), """{}""");

    private static LiteSpec.Cli.Model.Records.Record Setting(string root, string id) => TestModel.Record(
        "setting", id, Path.Combine(root, id.Replace('/', '-') + ".yaml"), """{"value": {"default": "PT1H"}}""");
}
