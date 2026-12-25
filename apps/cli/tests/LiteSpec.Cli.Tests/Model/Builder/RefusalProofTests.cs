using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Builder;

/// <summary>Proves a refusal confirms from its status or its client code through the project's refusal map.</summary>
public sealed class RefusalProofTests
{
    /// <summary>A refusal scenario driven through HttpDriver step and answer classes confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void HttpDriverStepsAndAnswerConfirmRefusalScenario()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/HttpDriverRefusalScenarios.cs", HttpDriverRefusalFile);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A refusal scenario asserting the mapped status alone confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalStatusAloneConfirmsWhenTheTableMapsIt()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/StatusRefusalScenarios.cs", StatusFile);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A refusal scenario asserting a client code the map translates confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalClientCodeConfirmsWhenTheMapTranslatesIt()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/AliasRefusalScenarios.cs", AliasFile);
        WriteRefusals(temp.Path, "{}", """{"COPY_UNAVAILABLE": "lending.copy-not-available"}""");

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A refusal scenario asserting a status the table maps elsewhere does not confirm.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalWrongStatusDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/WrongStatusScenarios.cs", WrongStatusFile);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A refusal scenario asserting a client code the map does not translate does not confirm.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalUnmappedClientCodeDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/UnmappedCodeScenarios.cs", UnmappedFile);
        WriteRefusals(temp.Path, "{}", """{"COPY_UNAVAILABLE": "lending.copy-not-available"}""");

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration fact asserting the mapped status member confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalStatusMemberConfirmsAnIntegrationFact()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/StatusMemberRefusalTests.cs", StatusMemberFile);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration fact asserting a synced refusal-code constant confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalSyncedConstantConfirmsAnIntegrationFact()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/SyncedConstantRefusalTests.cs", SyncedConstantFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration fact asserting a different synced refusal-code constant does not confirm.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void RefusalWrongSyncedConstantDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Strength/WrongSyncedConstantRefusalTests.cs", WrongSyncedConstantFile);

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An integration fact that sends its command through an inherited helper on a Support base class confirms its scenario.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void BaseClassHelperConfirmsScenarioFact()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Lending/Support/LendingSupport.cs", BaseHelperSupportFile);
        Write(temp.Path, "apps/api/tests/Library.Integration.Tests/Lending/Loans/BorrowCopy/BorrowCopyScenarioTests.cs", DerivedScenarioFile);

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An inline refusal scenario dispatching the claimed command and asserting the mapped status confirms.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void InlineRefusalDispatchingClaimedCommandConfirms()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/InlineRefusalScenarios.cs", InlineRefusalFile("BorrowCopyCommand", "Conflict"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An inline refusal scenario asserting a status the table maps elsewhere does not confirm.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void InlineRefusalWithWrongStatusDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", RefusalScenarioJson);
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/InlineWrongStatusScenarios.cs", InlineRefusalFile("BorrowCopyCommand", "Forbidden"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An inline rule fact dispatching the governed command and asserting the mapped status confirms the rule.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void InlineRuleFactDispatchingGovernedCommandConfirms()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/InlineRuleScenarios.cs", InlineRuleFile("BorrowCopyCommand"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.True(ProvesLink(document.RootElement, "rule/loan.has-one-borrower").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>An inline rule fact dispatching a command outside the governed use case does not confirm the rule.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void InlineRuleFactDispatchingAnotherCommandDoesNotConfirm()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, "apps/api/tests/Library.Acceptance.Tests/Strength/InlineOtherRuleScenarios.cs", InlineRuleFile("RegisterCopyCommand"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        using var document = Build(temp.Path);

        Assert.False(ProvesLink(document.RootElement, "rule/loan.has-one-borrower").GetProperty("confirmed").GetBoolean());
    }

    /// <summary>A placeholder probe expecting 404 and a placeholder refusal on a 409 refusal scenario is flagged.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void PlaceholderProbeExpecting404OnConflictRefusalIsFlagged()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", PlaceholderProbeScenarioJson);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.Contains(model.Problems, finding => finding.Code == "placeholder-probe-mismatch"
            && finding.Subject == "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses");
    }

    /// <summary>A probe expecting the declared refusal at its mapped status is not flagged.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeExpectingDeclaredRefusalAtMappedStatusIsNotFlagged()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml", MatchingProbeScenarioJson);
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.DoesNotContain(model.Problems, finding => finding.Code == "placeholder-probe-mismatch"
            && finding.Subject == "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses");
    }

    /// <summary>A probe expecting the declared refusal at a status other than its mapped status is flagged.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeWithCorrectRefusalAndWrongStatusIsFlagged()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml",
            ProbeExpectationJson("scenario/borrow-copy.borrowing-an-unavailable-copy-refuses", "Borrowing an unavailable copy refuses", "result/borrow-copy.copy-unavailable", 404, "lending.copy-not-available"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.Contains(model.Problems, finding => finding.Code == "placeholder-probe-mismatch"
            && finding.Subject == "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses");
    }

    /// <summary>A probe expecting a refusal other than the declared one at its mapped status is flagged.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeWithWrongRefusalAndCorrectStatusIsFlagged()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/refusal-scenario.yaml",
            ProbeExpectationJson("scenario/borrow-copy.borrowing-an-unavailable-copy-refuses", "Borrowing an unavailable copy refuses", "result/borrow-copy.copy-unavailable", 409, "lending.copy-already-returned"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.Contains(model.Problems, finding => finding.Code == "placeholder-probe-mismatch"
            && finding.Subject == "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses");
    }

    /// <summary>A probe expecting a refusal on a success scenario is flagged.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeExpectingRefusalOnSuccessScenarioIsFlagged()
    {
        using var temp = ModelFixture.Prepare("small");
        TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/extend-loan-proof-scenario.yaml",
            ProbeExpectationJson("scenario/extend-loan.extending-an-active-loan-succeeds", "Extending an active loan succeeds", "result/extend-loan.extended", 409, "lending.copy-not-available"));
        WriteRefusals(temp.Path, """{"lending.copy-not-available": 409}""", "{}");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        Assert.Contains(model.Problems, finding => finding.Code == "placeholder-probe-mismatch"
            && finding.Subject == "scenario/extend-loan.extending-an-active-loan-succeeds");
    }

    static string ProbeExpectationJson(string id, string title, string result, int status, string refusal) => $$"""
        {
          "type": "scenario",
          "id": "{{id}}",
          "title": "{{title}}",
          "given": "The library holds the copy.",
          "when": "The reader acts on it.",
          "result": "{{result}}",
          "then": "The library answers.",
          "probe": {
            "request": { "method": "POST", "path": "/api/lending/loans/{loanId}/extend" },
            "expect": { "status": {{status}}, "refusal": "{{refusal}}" }
          }
        }
        """;

    static JsonElement ProvesLink(JsonElement root, string claim)
    {
        foreach (var link in root.GetProperty("links").GetProperty("proves").EnumerateArray())
        {
            if (link.GetProperty("claim").GetString() == claim)
            {
                return link;
            }
        }

        throw new InvalidOperationException($"No proves link claims '{claim}'.");
    }

    static JsonDocument Build(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);

        return JsonDocument.Parse(model.ToJson());
    }

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static void WriteRefusals(string root, string statuses, string aliases)
    {
        var path = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(path)!.AsObject();
        project["refusals"] = JsonNode.Parse($$"""
            {
              "forbidden": "authorization.forbidden",
              "invalidInput": "request.validation-failed",
              "statuses": {{statuses}},
              "aliases": {{aliases}}
            }
            """);

        File.WriteAllText(path, project.ToJsonString());
    }

    const string HttpDriverRefusalFile = """
        namespace Library.Acceptance.Tests.Strength;

        public sealed class BorrowCopyHttpDriver
        {
            public Task a_reader_borrows_the_copy() => Task.CompletedTask;
        }

        public sealed class AnswerHttpDriver
        {
            public Task the_request_is_refused_with_conflict()
            {
                Assert.Equal(409, 409);
                return Task.CompletedTask;
            }
        }

        public sealed class HttpDriverRefusalScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public Task Borrowing_an_unavailable_copy_refuses() => Runner.RunScenarioAsync(
                when => BorrowCopy.a_reader_borrows_the_copy(),
                then => Answer.the_request_is_refused_with_conflict());
        }
        """;

    const string RefusalScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses",
          "title": "Borrowing an unavailable copy refuses",
          "given": "A copy is lent out.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.copy-unavailable",
          "then": "The copy stays shelved."
        }
        """;

    static string InlineRefusalFile(string command, string status) => $$"""
        namespace Library.Acceptance.Tests.Strength;

        public sealed class InlineRefusalScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public Task Borrowing_an_unavailable_copy_refuses() => Scenario.RunAsync(async s =>
            {
                await s.Given(async () => await mediator.SendAsync(new RegisterCopyCommand { CopyId = "copy-1" }));
                await s.When(async () => await mediator.SendAsync(new {{command}} { CopyId = "copy-1" }));
                await s.Then(() => Assert.Equal(HttpStatusCode.{{status}}, outcome.Status));
            });
        }
        """;

    static string InlineRuleFile(string command) => $$"""
        namespace Library.Acceptance.Tests.Strength;

        public sealed class InlineRuleScenarios
        {
            /// <proves>rule/loan.has-one-borrower</proves>
            [Fact]
            public Task Borrowing_with_one_borrower() => Scenario.RunAsync(async s =>
            {
                await s.Given(async () => await mediator.SendAsync(new RegisterCopyCommand { CopyId = "copy-1" }));
                await s.When(async () => await mediator.SendAsync(new {{command}} { CopyId = "copy-1" }));
                await s.Then(() => Assert.Equal(HttpStatusCode.Conflict, outcome.Status));
            });
        }
        """;

    const string PlaceholderProbeScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses",
          "title": "Borrowing an unavailable copy refuses",
          "given": "A copy is lent out.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.copy-unavailable",
          "then": "The copy stays shelved.",
          "probe": {
            "request": { "method": "POST", "path": "/api/lending/borrow-copy" },
            "expect": { "status": 404, "refusal": "00000000-0000-0000-0000-000000000000" }
          }
        }
        """;

    const string MatchingProbeScenarioJson = """
        {
          "type": "scenario",
          "id": "scenario/borrow-copy.borrowing-an-unavailable-copy-refuses",
          "title": "Borrowing an unavailable copy refuses",
          "given": "A copy is lent out.",
          "when": "The reader borrows the copy.",
          "result": "result/borrow-copy.copy-unavailable",
          "then": "The copy stays shelved.",
          "probe": {
            "request": { "method": "POST", "path": "/api/lending/borrow-copy" },
            "expect": { "status": 409, "refusal": "lending.copy-not-available" }
          }
        }
        """;

    const string StatusFile = """
        namespace Library.Acceptance.Tests.Strength;

        public sealed class StatusRefusalScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            public Task Borrowing_an_unavailable_copy_refuses_with_status() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new AnswerSteps().the_request_is_refused_with_STATUS(409));
        }
        """;

    const string AliasFile = """
        namespace Library.Acceptance.Tests.Strength;

        public sealed class AliasRefusalScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            public Task Borrowing_an_unavailable_copy_refuses_with_client_code() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new AnswerSteps().the_refusal_names_CODE("COPY_UNAVAILABLE"));
        }
        """;

    const string WrongStatusFile = """
        namespace Library.Acceptance.Tests.Strength;

        public sealed class WrongStatusScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            public Task Borrowing_an_unavailable_copy_refuses_with_another_status() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new AnswerSteps().the_request_is_refused_with_STATUS(403));
        }
        """;

    const string UnmappedFile = """
        namespace Library.Acceptance.Tests.Strength;

        public sealed class UnmappedCodeScenarios
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            public Task Borrowing_an_unavailable_copy_refuses_with_an_unknown_code() => Runner.RunScenarioAsync(
                given => new RegisterCopySteps().RegisterACopy("copy-1"),
                when => new BorrowCopySteps().BorrowACopy("reader-1", "copy-1"),
                then => new AnswerSteps().the_refusal_names_CODE("SOMETHING_ELSE"));
        }
        """;

    const string StatusMemberFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class StatusMemberRefusalTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public async Task BorrowingAnUnavailableCopyRefusesWithConflict()
            {
                var command = new BorrowCopyCommand { CopyId = "copy-1" };
                var outcome = await gateway.SendAsync(command);
                Assert.Equal(System.Net.HttpStatusCode.Conflict, outcome.Status);
            }
        }
        """;

    const string SyncedConstantFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class SyncedConstantRefusalTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public async Task BorrowingAnUnavailableCopyRefusesWithConstant()
            {
                var command = new BorrowCopyCommand { CopyId = "copy-1" };
                var outcome = await gateway.SendAsync(command);
                Assert.Equal(LendingRefusalCodes.CopyNotAvailable, outcome.Code);
            }
        }
        """;

    const string WrongSyncedConstantFile = """
        namespace Library.Integration.Tests.Strength;

        public sealed class WrongSyncedConstantRefusalTests
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public async Task BorrowingAnUnavailableCopyRefusesWithAnotherConstant()
            {
                var command = new BorrowCopyCommand { CopyId = "copy-1" };
                var outcome = await gateway.SendAsync(command);
                Assert.Equal(LendingRefusalCodes.CopyAlreadyReturned, outcome.Code);
            }
        }
        """;

    const string BaseHelperSupportFile = """
        namespace Library.Integration.Tests.Lending.Support;

        public abstract class LendingSupport
        {
            protected Task<Outcome> BorrowCopyAsync(string copyId) =>
                gateway.SendAsync(new BorrowCopyCommand { CopyId = copyId });
        }
        """;

    const string DerivedScenarioFile = """
        using Library.Integration.Tests.Lending.Support;

        namespace Library.Integration.Tests.Lending.Loans.BorrowCopy;

        public sealed class BorrowCopyScenarioTests : LendingSupport
        {
            /// <proves>scenario/borrow-copy.borrowing-an-unavailable-copy-refuses</proves>
            [Fact]
            public async Task BorrowingAnUnavailableCopyRefusesThroughBaseHelper()
            {
                var outcome = await BorrowCopyAsync("copy-1");
                Assert.Equal(LendingRefusalCodes.CopyNotAvailable, outcome.Code);
            }
        }
        """;
}
