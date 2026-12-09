using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Marks;

/// <summary>Proves the record-side traceability findings against the marks fixtures.</summary>
public sealed class CoverageCheckTests
{
    /// <summary>Aggregate Without A Marked Root Reports Aggregate Unimplemented.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void AggregateWithoutAMarkedRootReportsAggregateUnimplemented()
    {
        using var fixture = MarksFixture.Prepare("unimplemented");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "aggregate-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Entity Aggregate Without A Root Still Reports.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void EntityAggregateWithoutARootStillReports()
    {
        using var temp = WriteKindConsumer();
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "aggregate-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>Reaction Without A Marked Handler Reports Reaction Unimplemented.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void ReactionWithoutAMarkedHandlerReportsReactionUnimplemented()
    {
        using var fixture = MarksFixture.Prepare("unimplemented");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "reaction-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("reaction/lending.send-due-notice-on-loan-borrowed", finding.Subject);
    }

    /// <summary>Job Without A Marked Host Reports Job Unimplemented.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void JobWithoutAMarkedHostReportsJobUnimplemented()
    {
        using var fixture = MarksFixture.Prepare("unimplemented");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "job-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("job/lending.nightly-due-scan", finding.Subject);
    }

    /// <summary>System Without A Marked Port Reports External System Unimplemented.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void SystemWithoutAMarkedPortReportsExternalSystemUnimplemented()
    {
        using var fixture = MarksFixture.Prepare("unimplemented");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "external-system-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("external-system/text-gateway", finding.Subject);
    }

    /// <summary>Browser Use Case Without An Endpoint Reports Use Case Unexposed.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void BrowserUseCaseWithoutAnEndpointReportsUseCaseUnexposed()
    {
        using var fixture = MarksFixture.Prepare("exposed");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "use-case-endpoint-missing");

        var finding = Assert.Single(findings);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
        Assert.Contains("entry-point/library-app", finding.Message);
    }

    /// <summary>Browser Use Case Without A Screen Reports Use Case Unreached.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void BrowserUseCaseWithoutAScreenReportsUseCaseUnreached()
    {
        using var fixture = MarksFixture.Prepare("exposed");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "use-case-unreached");

        var finding = Assert.Single(findings);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
        Assert.Contains("entry-point/library-app", finding.Message);
    }

    /// <summary>Pipeline Handler Carrying The Use Case Mark Reports No Endpoint Missing.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void PipelineHandlerCarryingTheUseCaseMarkReportsNoEndpointMissing()
    {
        using var temp = WritePipelineConsumer("Infrastructure/Pipeline");
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "use-case-endpoint-missing");

        Assert.Empty(findings);
    }

    /// <summary>Pipeline Handler Endpoint Needs No Screen Call.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void PipelineHandlerEndpointNeedsNoScreenCall()
    {
        using var temp = WritePipelineConsumer("Infrastructure/Pipeline");
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "use-case-unreached");

        Assert.Empty(findings);
    }

    /// <summary>Companion Use Case Needs No Screen Call.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void CompanionUseCaseNeedsNoScreenCall()
    {
        using var temp = WriteCompanionConsumer("use-case/lending.borrow-copy");
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "use-case-unreached");

        Assert.Empty(findings);
    }

    /// <summary>Unknown Companion Use Case Reports Reference Unknown.</summary>
    /// <proves>litespec/core/model#write-links-on-the-record-that-points</proves>
    [Fact]
    public void UnknownCompanionUseCaseReportsReferenceUnknown()
    {
        using var temp = WriteCompanionConsumer("use-case/lending.ask-the-companion");
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "reference-unknown");

        Assert.Contains(findings, finding => finding.Subject == "entry-point/library-app" && finding.Message.Contains("companion invokes", StringComparison.Ordinal));
    }

    /// <summary>Use Case Mark Outside Pipeline Still Reports Endpoint Missing.</summary>
    /// <proves>litespec/core/model#implement-each-mapped-behavior-record-behind-a-mark</proves>
    [Fact]
    public void UseCaseMarkOutsidePipelineStillReportsEndpointMissing()
    {
        using var temp = WritePipelineConsumer("Infrastructure/Handlers");
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "use-case-endpoint-missing");

        var finding = Assert.Single(findings);
        Assert.Equal("use-case/identity.complete-sign-in", finding.Subject);
    }

    /// <summary>Declared Edge No Code Takes Reports Effect Unimplemented.</summary>
    /// <proves>litespec/core/system#declare-every-edge-between-records</proves>
    [Fact]
    public void DeclaredEdgeNoCodeTakesReportsEffectUnimplemented()
    {
        using var fixture = MarksFixture.Prepare("effects");
        var findings = MarksFixture.WithCode(MarksFixture.Check(fixture.Path), "effect-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
        Assert.Contains("sends notification/lending.loan-due", finding.Message);
    }

    /// <summary>A job host registering its command and a job sending through a resolved mediator report no unimplemented edge.</summary>
    /// <proves>litespec/core/system#declare-every-edge-between-records</proves>
    [Fact]
    public void JobHostsTakingTheirRunsEdgeReportNothing()
    {
        using var temp = WriteJobConsumer();
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "effect-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("job/lending.abandon-sweep", finding.Subject);
    }

    /// <summary>A job running a command whose handler marks the use case reports no unimplemented edge for it.</summary>
    /// <proves>litespec/core/system#declare-every-edge-between-records</proves>
    [Fact]
    public void JobRunningAliasedCommandReportsNothing()
    {
        using var temp = WriteJobConsumer();
        var findings = MarksFixture.WithCode(MarksFixture.Check(temp.Path), "effect-unimplemented");

        var finding = Assert.Single(findings);
        Assert.Equal("job/lending.abandon-sweep", finding.Subject);
    }

    /// <summary>Writes a consumer in the module layout where one job registers its command, one sends it through a resolved mediator, one runs a command named apart from its use case, and one has no host.</summary>
    /// <returns>The temporary folder holding the consumer.</returns>
    static TempFolder WriteJobConsumer()
    {
        var temp = TestCli.Temp("marks");

        try
        {
            Write(temp.Path, ".litespec/project.yaml", """
                {
                  "project": {
                    "name": "Marks Fixture"
                  },
                  "size": "small",
                  "shape": "server",
                  "stacks": [
                    "dotnet"
                  ],
                  "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "litespec", "proof": "litespec"},
                  "reviewedLiteSpecVersion": "7.0.0",
                  "owners": [
                    "lending-team"
                  ],
                  "paths": {
                    "docs": ".litespec",
                    "behaviorDocs": ".litespec/behavior",
                    "glossary": ".litespec/glossary.yaml",
                    "testRoots": [
                      "apps/api/tests"
                    ],
                    "frontends": []
                  },
                  "stackConfig": {
                    "dotnet": {
                      "modules": "apps/api/src/Modules/*",
                      "kernel": "apps/api/src/Library.Kernel",
                      "platform": "apps/api/src/Library.Platform"
                    }
                  },
                  "vocabulary": {
                    "verbs": [
                      "borrow",
                      "renew",
                      "abandon",
                      "lend"
                    ]
                  }
                }
                """);
            Write(temp.Path, ".litespec/glossary.yaml", """
                schemaVersion: 2
                terms: []
                mannered: []
                """);
            foreach (var (useCase, title) in new[] { ("borrow-copy", "Borrow copy"), ("renew-loan", "Renew loan"), ("abandon-loan", "Abandon loan"), ("lend-copy", "Lend copy") })
            {
                TestRecords.Write(temp.Path, $".litespec/behavior/modules/lending/aggregates/loans/{useCase}.yaml", """
                    {
                      "type": "use-case",
                      "id": "use-case/lending.USECASE",
                      "title": "TITLE",
                      "owner": "lending-team",
                      "status": "reviewed",
                      "kind": "command",
                      "results": [
                        {
                          "id": "result/USECASE.done",
                          "title": "Done",
                          "owner": "lending-team",
                          "outcome": "success",
                          "meaning": "The copy is handled."
                        }
                      ]
                    }
                    """.Replace("USECASE", useCase).Replace("TITLE", title));
                TestRecords.Explain(temp.Path, $".litespec/behavior/modules/lending/aggregates/loans/{useCase}.md", $"""
                    # {title}

                    A reader handles a copy.
                    """);
            }

            foreach (var (job, runs) in new[] { ("borrow-sweep", "borrow-copy"), ("renew-sweep", "renew-loan"), ("abandon-sweep", "abandon-loan"), ("lend-sweep", "lend-copy") })
            {
                TestRecords.Write(temp.Path, $".litespec/behavior/modules/lending/jobs/{job}/{job}.yaml", """
                    {
                      "type": "job",
                      "id": "job/lending.JOB",
                      "title": "TITLE",
                      "owner": "lending-team",
                      "status": "reviewed",
                      "kind": "scheduled",
                      "schedule": {"every": "P1D", "timeZone": "UTC"},
                      "selection": "Copies past their due date.",
                      "effects": [{"runs": "use-case/lending.RUNS", "timing": "inline"}],
                      "outcomes": [{"name": "completed", "meaning": "The sweep handled the due copies."}],
                      "onFailure": {"mode": "skip-and-log"}
                    }
                    """.Replace("JOB", job).Replace("TITLE", job).Replace("RUNS", runs));
                TestRecords.Explain(temp.Path, $".litespec/behavior/modules/lending/jobs/{job}/{job}.md", $"""
                    # {job}

                    A sweep handles the due copies.
                    """);
            }

            Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/BorrowCopy/BorrowCopySchedule.cs", """
                namespace Library.Lending.Application.BorrowCopy;

                /// <implements>job/lending.borrow-sweep</implements>
                internal static class BorrowCopySchedule
                {
                    public static void Register(CommandModuleBuilder commands)
                    {
                        commands.AddRecurring(() => new BorrowCopyCommand(Guid.NewGuid()));
                    }
                }
                """);
            Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/RenewLoan/RenewLoanSweepJob.cs", """
                namespace Library.Lending.Application.RenewLoan;

                /// <implements>job/lending.renew-sweep</implements>
                internal sealed class RenewLoanSweepJob : BackgroundService
                {
                    private readonly IServiceScopeFactory scopes;

                    public RenewLoanSweepJob(IServiceScopeFactory scopes)
                    {
                        this.scopes = scopes;
                    }

                    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
                    {
                        using var scope = scopes.CreateScope();
                        var commands = scope.ServiceProvider.GetRequiredService<ICommandMediator>();
                        var renew = new RenewLoanCommand(Guid.NewGuid());
                        await commands.SendAsync(renew, stoppingToken);
                    }
                }
                """);
            Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendCopy/LendCopySchedule.cs", """
                namespace Library.Lending.Application.LendCopy;

                /// <implements>job/lending.lend-sweep</implements>
                internal static class LendCopySchedule
                {
                    public static void Register(CommandModuleBuilder commands)
                    {
                        commands.AddRecurring(() => new LendOverdueCopiesCommand(Guid.NewGuid()));
                    }
                }
                """);
            Write(temp.Path, "apps/api/src/Modules/Library.Lending/Application/LendCopy/LendOverdueCopiesCommandHandler.cs", """
                namespace Library.Lending.Application.LendCopy;

                /// <implements>use-case/lending.lend-copy</implements>
                internal sealed class LendOverdueCopiesCommandHandler : ICommandHandler<LendOverdueCopiesCommand, LendOverdueCopiesResult>
                {
                    public Task<LendOverdueCopiesResult> HandleAsync(LendOverdueCopiesCommand command, CancellationToken cancellationToken)
                    {
                        throw new NotImplementedException();
                    }
                }
                """);
            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    /// <summary>Writes a consumer where a hosted sign-in completes through a ticket handler in the given Infrastructure folder, with no mapped endpoint and no screen.</summary>
    /// <param name="handlerFolder">The Infrastructure folder holding the ticket handler, such as <c>Infrastructure/Pipeline</c>.</param>
    /// <returns>The temporary folder holding the consumer.</returns>
    static TempFolder WritePipelineConsumer(string handlerFolder)
    {
        var temp = TestCli.Temp("marks");

        try
        {
            Write(temp.Path, ".litespec/project.yaml", """
                schemaVersion: 1
                project:
                  name: Marks Fixture
                size: small
                shape: server
                stacks:
                - dotnet
                layers:
                  intent: litespec
                  behavior: litespec
                  implementation: litespec
                  proof: litespec
                reviewedLiteSpecVersion: 7.0.0
                paths:
                  docs: .litespec
                  behaviorDocs: .litespec/behavior
                  glossary: .litespec/glossary.yaml
                  testRoots:
                  - apps/api/tests
                stackConfig:
                  dotnet:
                    modules: apps/api/src/Modules/Library.Identity
                frontends: []
                """);
            Write(temp.Path, ".litespec/glossary.yaml", """
                schemaVersion: 2
                terms: []
                mannered: []
                """);
            TestRecords.Write(temp.Path, ".litespec/behavior/entry-points.yaml", """
                {
                  "type": "entry-point-set",
                  "title": "Entry points",
                  "entryPoints": [
                    {
                      "id": "entry-point/identity-app",
                      "title": "Identity app",
                      "kind": "browser",
                      "authentication": ["session"],
                      "audience": ["actor/reader"]
                    }
                  ]
                }
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/entry-points.md", """
                # Entry points

                The identity app serves each signed-in person.
                """);
            TestRecords.Write(temp.Path, ".litespec/behavior/modules/identity/aggregates/sessions/use-cases/complete-sign-in/complete-sign-in.yaml", """
                {
                  "type": "use-case",
                  "id": "use-case/identity.complete-sign-in",
                  "title": "Complete sign in",
                  "kind": "command",
                  "steps": [
                    {"statement": "The provider redirects the browser to the host callback."},
                    {"statement": "Identity completes the sign in and opens the session."}
                  ],
                  "via": ["entry-point/identity-app"],
                  "results": [
                    {
                      "id": "result/complete-sign-in.signed-in",
                      "title": "Signed in",
                      "outcome": "success",
                      "meaning": "The person is signed in."
                    }
                  ]
                }
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/modules/identity/aggregates/sessions/use-cases/complete-sign-in/complete-sign-in.md", """
                # Complete sign in

                The provider callback completes the hosted sign in.
                """);
            Write(temp.Path, "apps/api/src/Modules/Library.Identity/Application/CompleteSignIn/CompleteSignInCommand.cs", """
                namespace Library.Identity.Application.CompleteSignIn;

                public sealed record CompleteSignInCommand(Guid Subject);

                public sealed record CompleteSignInCommandResult(Guid SessionId);
                """);
            Write(temp.Path, "apps/api/src/Modules/Library.Identity/Application/CompleteSignIn/CompleteSignInCommandHandler.cs", """
                namespace Library.Identity.Application.CompleteSignIn;

                /// <implements>use-case/identity.complete-sign-in</implements>
                public sealed class CompleteSignInCommandHandler
                    : ICommandHandler<CompleteSignInCommand, CompleteSignInCommandResult>
                {
                    public Task<CompleteSignInCommandResult> HandleAsync(CompleteSignInCommand command, CancellationToken cancellationToken)
                    {
                        return Task.FromResult(new CompleteSignInCommandResult(Guid.Empty));
                    }
                }
                """);
            Write(temp.Path, $"apps/api/src/Modules/Library.Identity/{handlerFolder}/CompleteSignInTicketHandler.cs", $$"""
                namespace Library.Identity.{{handlerFolder.Replace("/", ".")}};

                /// <implements>use-case/identity.complete-sign-in</implements>
                public sealed class CompleteSignInTicketHandler : ISignInTicketHandler
                {
                    private readonly ICommandMediator commands;

                    public CompleteSignInTicketHandler(ICommandMediator commands)
                    {
                        this.commands = commands;
                    }

                    public async Task HandleAsync(SignInTicket ticket, CancellationToken cancellationToken)
                    {
                        await commands.SendAsync(new CompleteSignInCommand(ticket.Subject), cancellationToken);
                    }
                }
                """);
            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    /// <summary>Writes a consumer where the browser entry point's companion panel names the given use case identifier, and no screen offers the borrow-copy use case.</summary>
    /// <param name="companionUseCase">The identifier the entry point's companion panel names.</param>
    /// <returns>The temporary folder holding the consumer.</returns>
    static TempFolder WriteCompanionConsumer(string companionUseCase)
    {
        var temp = TestCli.Temp("marks");

        try
        {
            Write(temp.Path, ".litespec/project.yaml", """
                schemaVersion: 1
                project:
                  name: Marks Fixture
                size: small
                shape: server
                stacks:
                - dotnet
                layers:
                  intent: litespec
                  behavior: litespec
                  implementation: litespec
                  proof: litespec
                reviewedLiteSpecVersion: 7.0.0
                paths:
                  docs: .litespec
                  behaviorDocs: .litespec/behavior
                  glossary: .litespec/glossary.yaml
                  testRoots:
                  - apps/api/tests
                stackConfig:
                  dotnet:
                    modules: apps/api/src/Modules/Library.Lending
                frontends: []
                """);
            Write(temp.Path, ".litespec/glossary.yaml", """
                schemaVersion: 2
                terms: []
                mannered: []
                """);
            Write(temp.Path, ".litespec/behavior/entry-points/library-app/entry-point.yaml", $$"""
                type: entry-point
                id: entry-point/library-app
                title: Library app
                kind: browser
                authentication:
                - session
                audience:
                - actor/reader
                companion:
                  title: Assistant
                  useCase: {{companionUseCase}}
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/entry-points/library-app/entry-point.md", """
                # Library app

                The library app serves each signed-in reader, with its companion panel beside every screen.
                """);
            Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.yaml", """
                type: use-case
                id: use-case/lending.borrow-copy
                title: Borrow copy
                kind: command
                via:
                - entry-point/library-app
                steps:
                - statement: The reader sends the copy to borrow.
                - statement: Lending lends the copy and raises the borrowed event.
                results:
                - id: result/borrow-copy.borrowed
                  title: Borrowed
                  outcome: success
                  meaning: The copy is lent.
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.md", """
                # Borrow copy

                A reader borrows a copy.
                """);
            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    /// <summary>Writes a consumer where an aggregate has no root in code.</summary>
    /// <returns>The temporary folder holding the consumer.</returns>
    static TempFolder WriteKindConsumer()
    {
        var temp = TestCli.Temp("marks");

        try
        {
            Write(temp.Path, ".litespec/project.yaml", """
                {
                  "project": {
                    "name": "Marks Fixture"
                  },
                  "size": "small",
                  "shape": "server",
                  "stacks": [
                    "dotnet"
                  ],
                  "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "litespec", "proof": "litespec"},
                  "reviewedLiteSpecVersion": "7.0.0",
                  "owners": [
                    "lending-team"
                  ],
                  "paths": {
                    "docs": ".litespec",
                    "behaviorDocs": ".litespec/behavior",
                    "glossary": ".litespec/glossary.yaml",
                    "testRoots": [
                      "apps/api/tests"
                    ],
                    "frontends": []
                  },
                  "stackConfig": {
                    "dotnet": {
                      "modules": "apps/api/src/Modules/Library.Lending",
                      "webapi": "apps/api/src/Library.WebApi",
                    }
                  }
                }
                """);
            Write(temp.Path, ".litespec/glossary.yaml", """
                schemaVersion: 2
                terms: []
                mannered: []
                """);
            TestRecords.Write(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/aggregate.yaml", """
                {
                  "type": "aggregate",
                  "id": "aggregate/lending.loan",
                  "title": "Loan",
                  "states": [
                    {
                      "name": "Active",
                      "meaning": "The loan is open."
                    }
                  ]
                }
                """);
            TestRecords.Explain(temp.Path, ".litespec/behavior/modules/lending/aggregates/loans/aggregate.md", """
                # Loan

                A loan lends one copy to one reader.
                """);

            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    static void Write(string root, string relative, string text)
    {
        var destination = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, text);
    }
}
