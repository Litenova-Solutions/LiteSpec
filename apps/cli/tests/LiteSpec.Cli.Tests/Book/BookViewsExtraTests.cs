using System.Text.Json.Nodes;
using static LiteSpec.Cli.Tests.Book.BookViewsTests;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves the requirement, reaction, flow, search and trace views of the book shards.</summary>
public sealed class BookViewsExtraTests
{
    /// <summary>A requirement detail states its fit criterion and whether it is met.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void RequirementDetailCarriesFitCriterionAndVerification()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var data = Path.Combine(temp.Path, "data");
        var details = ReadRecords(data);
        var measured = details["requirement/self-checkout.max-wait"];
        var fields = Obj(measured, "fields");
        Assert.Equal("p95 desk wait", Str(fields, "measure"));
        Assert.Equal("under 2 minutes", Str(fields, "target"));
        Assert.Equal("2026-12-31", Str(fields, "dueBy"));
        Assert.Equal("k6 desk-wait p(95)<120", Str(fields, "check"));
        var machine = Obj(measured, "machine");
        Assert.False(BoolOf(machine["met"]));
        Assert.Equal(false, machine["measurePassed"]?.GetValue<bool>());
        var kept = Obj(measured, "keptBy");
        Assert.Equal(3, kept.Count);
        Assert.Null(kept["flow"]);

        var manifest = ReadShard(Path.Combine(data, "manifest.js"), "manifest");
        Assert.Equal("2026-10-20", manifest["testRun"]!.AsObject()["date"]!.GetValue<string>());

        var fulfilled = details["requirement/self-checkout.copy-shelf-home"];
        Assert.True(BoolOf(Obj(fulfilled, "machine")["met"]));
    }

    /// <summary>A reaction detail carries its triggers, what it sends and what it fulfills; a notification carries its audience and channels.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ReactionAndNotificationDetailsCarryTriggerAndAudience()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var reactionId = details.Keys.First(id =>
            Str(details[id], "type") == "reaction"
            && HasEdge(Arr(details[id], "out"), "domain-event/loan.loan-due", "reaction.triggeredBy"));
        var reaction = details[reactionId];
        Assert.True(HasEdge(Arr(reaction, "out"), "domain-event/loan.loan-due", "reaction.triggeredBy"));
        Assert.True(HasEdge(Arr(reaction, "out"), "notification/lending.due-reminder", "reaction.effects.sends"));
        Assert.True(HasEdge(Arr(reaction, "out"), "requirement/self-checkout.max-wait", "reaction.fulfills"));

        var notification = details["notification/lending.due-reminder"];
        var fields = Obj(notification, "fields");
        Assert.Equal(new[] { "email" }, Arr(fields, "channels").Select(node => node!.GetValue<string>()).ToList());
        Assert.True(HasString(Arr(fields, "audience"), "actor/member"));
        Assert.True(HasEdge(Arr(notification, "in"), reactionId, "reaction.effects.sends"));
    }

    /// <summary>A scheduled job detail carries its kind, schedule and run fields.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ScheduledJobDetailCarriesScheduleFields()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var scheduled = details.Keys.First(id =>
            Str(details[id], "type") == "job"
            && Obj(details[id], "fields")["schedule"] is not null);
        var fields = Obj(details[scheduled], "fields");
        Assert.Equal("scheduled", Str(fields, "kind"));
        var schedule = Obj(fields, "schedule");
        Assert.True(schedule["every"] is not null || schedule["cron"] is not null);
        Assert.Equal("runbook/overdue-notice", Str(fields, "runbook"));
    }

    /// <summary>A flow detail carries its chapter: steps, serving, promises and outcomes.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void FlowDetailCarriesItsChapter()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var flow = details["flow/borrowing"];
        var fields = Obj(flow, "fields");
        Assert.Null(fields["aim"]);
        Assert.Equal("actor/member", Str(fields, "actor"));
        Assert.Equal("The member leaves the desk with the copy before closing.", Str(fields, "finishedWhen"));
        var steps = Arr(fields, "steps");
        Assert.Equal(2, steps.Count);
        Assert.Equal("The member borrows a copy before closing.", Str(steps[0]!.AsObject(), "statement"));
        Assert.Equal("The desk renews the loan.", Str(steps[1]!.AsObject(), "failure"));

        var servers = Obj(flow, "stepServers");
        Assert.True(HasString(servers["step/borrowing.borrow-copy"] as JsonArray ?? new JsonArray(), "use-case/lending.borrow-copy"));
        Assert.Empty(servers["step/borrowing.return-copy"] as JsonArray ?? new JsonArray());
        Assert.Empty(Obj(flow, "stepScreens")["step/borrowing.borrow-copy"] as JsonArray ?? new JsonArray());
        Assert.Empty(Arr(flow, "exercised"));

        Assert.True(HasEdge(Arr(flow, "out"), "actor/member", "flow.actor"));
        Assert.True(HasEdge(Arr(details["step/borrowing.borrow-copy"], "in"), "use-case/lending.borrow-copy", "use-case.serves"));
    }

    /// <summary>A setting detail carries its meaning and default; a use-case detail carries its access grant and what it serves.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void SettingAndUseCaseDetailsCarryMeaningAccessAndServes()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var setting = details["setting/lending.max-active-loans"];
        Assert.Equal("Active loans per member.", Str(Obj(setting, "fields"), "meaning"));
        Assert.Equal(5, Obj(setting, "fields")["default"]?.GetValue<int>());

        var useCase = details["use-case/lending.borrow-copy"];
        var access = Obj(Obj(useCase, "fields"), "access");
        Assert.Equal("permission/borrow-copy", Str(access, "grant"));
        Assert.Equal("own", Str(access, "tenant"));
        Assert.True(HasString(Arr(Obj(useCase, "fields"), "serves"), "step/borrowing.borrow-copy"));
        Assert.True(HasString(Arr(Obj(useCase, "fields"), "via"), "entry-point/library-app"));
        var keys = Arr(useCase, "out").OfType<JsonObject>().Select(edge => Str(edge, "key")).ToList();
        Assert.Contains("use-case.serves", keys);
        Assert.Contains("use-case.fulfills", keys);
        Assert.Contains("use-case.raises", keys);
        Assert.Contains("use-case.via", keys);
        Assert.Contains("use-case.access.grant", keys);
        Assert.True(HasEdge(Arr(details["step/borrowing.borrow-copy"], "in"), "use-case/lending.borrow-copy", "use-case.serves"));
    }

    /// <summary>The search shards cover statements, summaries and explanation heads for every record.</summary>
    /// <proves>litespec/core/model#organize-the-book-by-the-record-layers</proves>
    [Fact]
    public void SearchShardsCoverStatementsAndExplanationHeads()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var data = Path.Combine(temp.Path, "data");
        var rows = ReadSearchRows(data);
        var manifest = ReadShard(Path.Combine(data, "manifest.js"), "manifest");
        var total = manifest["totals"]!.AsObject().Sum(pair => pair.Value!.GetValue<int>());
        Assert.Equal(total, rows.Count);
        Assert.Equal(
            rows.Select(row => row[0]).OrderBy(id => id, StringComparer.Ordinal).ToList(),
            rows.Select(row => row[0]).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList());

        var wait = rows.Single(row => row[0] == "requirement/self-checkout.max-wait");
        Assert.Equal("Max Wait", wait[1]);
        Assert.Equal("requirement", wait[2]);
        Assert.Equal("A member waits less than two minutes at the desk.", wait[3]);
        Assert.Equal("One copy lent to one member.", rows.Single(row => row[0] == "aggregate/lending.loan")[3]);
        Assert.Equal("", rows.Single(row => row[0] == "flow/borrowing")[3]);
        Assert.Contains(
            "Members scan and go",
            rows.Single(row => row[0] == "feature/self-checkout")[3],
            StringComparison.Ordinal);
        Assert.Equal("", rows.Single(row => row[0] == "scenario/borrow-copy.borrowing-an-available-copy-succeeds")[3]);
    }

    /// <summary>Details carry no status, owner, decider, decide-by date, effective status or held-by list.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void DetailsCarryNoStatusOwnerDeciderOrHeldBy()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        foreach (var pair in details)
        {
            Assert.Null(pair.Value["status"]);
            Assert.Null(pair.Value["owner"]);
            Assert.Null(pair.Value["decider"]);
            Assert.Null(pair.Value["decideBy"]);
            Assert.Null(pair.Value["effective"]);
            Assert.Null(pair.Value["heldBy"]);
            Assert.Null(pair.Value["approval"]);
        }
    }

    /// <summary>Implementation and proof rail sections read from computed code, tests, expectations and lacks.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ImplementationAndProofRailSections()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var borrow = details["use-case/lending.borrow-copy"];
        Assert.True(BoolOf(Obj(borrow, "expect")["impl"]));
        Assert.True(BoolOf(Obj(borrow, "expect")["proof"]));
        var impl = Arr(borrow, "impl");
        Assert.Single(impl);
        Assert.Equal("handler", Str(impl[0]!.AsObject(), "kind"));
        Assert.Equal("src/Application/Lending/BorrowCopyHandler.cs", Str(impl[0]!.AsObject(), "path"));
        Assert.Null(impl[0]!.AsObject()["line"]);
        Assert.True(HasString(Arr(borrow, "lacks"), "scenarios not tested"));

        var returned = details["use-case/lending.return-copy"];
        Assert.False(BoolOf(Obj(returned, "expect")["impl"]));
        Assert.Empty(Arr(returned, "impl"));
        Assert.True(HasString(Arr(returned, "lacks"), "scenarios not tested"));

        var passing = details["scenario/borrow-copy.borrowing-an-available-copy-succeeds"];
        var tests = Arr(passing, "tests");
        Assert.Single(tests);
        Assert.Equal("Borrowing An Available Copy Succeeds", Str(tests[0]!.AsObject(), "name"));
        Assert.Equal("tests/BorrowTests.cs", Str(tests[0]!.AsObject(), "path"));
        Assert.Equal(41, tests[0]!.AsObject()["line"]?.GetValue<int>());
        Assert.True(BoolOf(tests[0]!.AsObject()["confirmed"]));
        Assert.Empty(Arr(passing, "lacks"));

        Assert.Empty(Arr(details["scenario/borrow-copy.borrowing-a-loaned-copy-is-refused"], "tests"));
        Assert.True(HasString(Arr(details["aggregate/lending.loan"], "lacks"), "not coded"));
    }

    /// <summary>The explanation splits into its intro and its sections, and each section lists by its heading.</summary>
    /// <proves>litespec/core/model#explain-the-book-from-litespec-definitions</proves>
    [Fact]
    public void ExplanationSectionsListByHeading()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var goal = Obj(details["goal/faster-borrowing"], "sections");
        Assert.Equal("", Str(goal, "intro"));
        var why = goal["list"]!.AsArray();
        Assert.Single(why);
        Assert.Equal("Target", Str(why[0]!.AsObject(), "h"));
        Assert.Contains("Short waits bring members back.", Str(why[0]!.AsObject(), "html") ?? "", StringComparison.Ordinal);

        var useCase = Obj(details["use-case/lending.borrow-copy"], "sections");
        Assert.Equal("", Str(useCase, "intro"));
        Assert.Equal(
            new[] { "Example", "Notes" },
            useCase["list"]!.AsArray().Select(node => Str(node!.AsObject(), "h")).ToList());
    }

    /// <summary>Numbered reference lists read linked records with their statement, meaning or summary.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void NumberedReferenceListsReadFromFieldsAndEdges()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        Assert.True(HasEdge(Arr(details["feature/self-checkout"], "out"), "goal/faster-borrowing", "feature.advances"));
        Assert.Equal(
            "A member waits less than two minutes at the desk.",
            Str(Obj(details["requirement/self-checkout.max-wait"], "fields"), "statement"));
        Assert.Equal(
            "The copy stays unavailable and the member is told it is on loan.",
            Str(Obj(details["result/borrow-copy.copy-unavailable"], "fields"), "meaning"));
        Assert.Equal(
            "One copy lent to one member.",
            Str(Obj(details["aggregate/lending.loan"], "fields"), "summary"));
        Assert.Equal(
            "refusal/lending.copy-not-available",
            Str(Obj(details["result/borrow-copy.copy-unavailable"], "fields"), "refusal"));
    }

    /// <summary>A refusal result carries the meaning joined from its module's refusal set and the problem type from the project's base.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void RefusalResultCarriesJoinedMeaningAndProblemType()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var fields = Obj(details["result/borrow-copy.copy-unavailable"], "fields");
        Assert.Equal(
            "The copy stays unavailable and the member is told it is on loan.",
            Str(fields, "meaning"));
        Assert.Equal(
            "https://library.example/problems/copy-not-available",
            Str(fields, "problemType"));
        Assert.Equal("This copy is on loan to another member.", Str(fields, "message"));
        Assert.Equal("refusal/lending.copy-not-available", Str(fields, "refusal"));
    }

    /// <summary>A module event carries the field names it selects from the domain event it translates.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ModuleEventCarriesItsSelectedFields()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var fields = Obj(details["module-event/lending.loan-borrowed"], "fields");
        Assert.Equal(
            new[] { "copyId", "memberId" },
            Arr(fields, "fields").Select(node => node!.GetValue<string>()).ToList());
        Assert.True(HasEdge(
            Arr(details["module-event/lending.loan-borrowed"], "out"),
            "domain-event/loan.loan-borrowed",
            "module-event.translates"));
    }

    /// <summary>A screen and a served content entry fulfill the late-fee requirement: fulfilling edges both ways and kept-by counts per type.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ScreenAndServedContentFulfillTheLateFeeRequirement()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        Assert.True(HasEdge(
            Arr(details["screen/library-app.search"], "out"),
            "requirement/self-checkout.late-fee",
            "screen.fulfills"));
        Assert.True(HasEdge(
            Arr(details["entry-point/library-app"], "out"),
            "requirement/self-checkout.late-fee",
            "entry-point.servedContent.fulfills"));
        Assert.True(HasEdge(
            Arr(details["requirement/self-checkout.late-fee"], "in"),
            "screen/library-app.search",
            "screen.fulfills"));
        Assert.True(HasEdge(
            Arr(details["requirement/self-checkout.late-fee"], "in"),
            "entry-point/library-app",
            "entry-point.servedContent.fulfills"));

        var kept = Obj(details["requirement/self-checkout.late-fee"], "keptBy");
        Assert.Equal(1, kept["rule"]?.GetValue<int>());
        Assert.Equal(1, kept["screen"]?.GetValue<int>());
        Assert.Equal(1, kept["entry-point"]?.GetValue<int>());
    }

    /// <summary>Trace bands walk goal to behavior through incoming advances, citing requirements, kept-by counts and fulfilling edges.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void TraceBandsReadFromEdgesAndKeptBy()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        Assert.True(HasEdge(Arr(details["goal/faster-borrowing"], "in"), "feature/self-checkout", "feature.advances"));
        foreach (var id in new[]
        {
            "requirement/self-checkout.max-wait",
            "requirement/self-checkout.copy-shelf-home",
            "requirement/self-checkout.late-fee",
        })
        {
            Assert.True(HasEdge(Arr(details["feature/self-checkout"], "in"), id, "requirement.basedOn"));
        }

        var kept = Obj(details["requirement/self-checkout.max-wait"], "keptBy");
        Assert.Equal(1, kept["use-case"]?.GetValue<int>());
        Assert.Equal(1, kept["reaction"]?.GetValue<int>());
        Assert.Equal(1, kept["notification"]?.GetValue<int>());
        var fulfilling = Arr(details["requirement/self-checkout.max-wait"], "in")
            .OfType<JsonObject>()
            .Where(edge => (Str(edge, "key") ?? "").EndsWith("fulfills", StringComparison.Ordinal))
            .Select(edge => Str(edge, "id"))
            .ToList();
        Assert.Equal(3, fulfilling.Count);
        Assert.True(HasEdge(Arr(details["step/borrowing.borrow-copy"], "in"), "use-case/lending.borrow-copy", "use-case.serves"));
    }
}
