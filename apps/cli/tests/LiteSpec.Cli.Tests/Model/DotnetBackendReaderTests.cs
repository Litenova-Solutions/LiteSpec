using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the backend reader collects refusal codes from Code members only.</summary>
public sealed class DotnetBackendReaderTests
{
    /// <summary>Code Property Literal Is Collected.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void CodePropertyLiteralIsCollected()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans", "Exceptions"), "CopyNotAvailableException.cs", """
            namespace Library.App.Domain.Loans.Exceptions;

            public sealed class CopyNotAvailableException()
                : DomainException("The copy is not available.")
            {
                public override string Code => "lending.copy-not-available";
            }
            """);

        Assert.Contains("lending.copy-not-available", Literals(temp.Path));
    }

    /// <summary>Const Code Field Is Collected.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ConstCodeFieldIsCollected()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Requests"), "BotCheckFailure.cs", """
            namespace Library.App.Domain.Requests;

            public static class BotCheckFailure
            {
                public const string Code = "request.bot-check-failed";
            }
            """);

        Assert.Contains("request.bot-check-failed", Literals(temp.Path));
    }

    /// <summary>Dotted Literals Outside Code Members Are Ignored.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void DottedLiteralsOutsideCodeMembersAreIgnored()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "BorrowCopy"), "BorrowCopyCommandHandler.cs", """
            namespace Library.App.Application.BorrowCopy;

            public sealed class BorrowCopyCommandHandler
            {
                private const string AuditAction = "forms.apply-form-template-to-event";
                private const string Table = "lending.loans";

                public Task Handle(BorrowCopyCommand command)
                {
                    if (command.CopyId == Guid.Empty)
                        Console.WriteLine("lending.copy-not-available");
                    var field = "form.fields";
                    var host = "api.example.com";
                    var sql = "SELECT id FROM lending.loans WHERE id = 1";
                    var file = "borrow-copy.json";
                    return Task.CompletedTask;
                }
            }
            """);

        Assert.Empty(Literals(temp.Path));
    }

    /// <summary>Exception Arguments And Named Codes Declare.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ExceptionArgumentsAndNamedCodesDeclare()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "ReturnCopy"), "ReturnCopyCommandHandler.cs", """
            namespace Library.App.Application.ReturnCopy;

            public sealed class ReturnCopyCommandHandler
            {
                public object Handle(ReturnCopyCommand command)
                {
                    if (command.Late)
                        throw new UseCaseUnprocessableException("lending.return-late", "The copy is late.");
                    if (command.Lost)
                        return new { code = "lending.copy-lost" };
                    return Verdict.Deny("Not yours.", "lending.not-borrower");
                }
            }
            """);

        var literals = Literals(temp.Path);

        Assert.Contains("lending.return-late", literals);
        Assert.Contains("lending.copy-lost", literals);
        Assert.DoesNotContain("lending.not-borrower", literals);
    }

    /// <summary>Every Dotted Literal Counts As Thrown.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void EveryDottedLiteralCountsAsThrown()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "Pipeline"), "Gate.cs", """
            namespace Library.App.Application.Pipeline;

            public sealed class Gate
            {
                public Verdict Check() => Verdict.Deny("Not allowed.", "authorization.forbidden");
            }
            """);

        var all = new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Literals;

        Assert.Contains(all, literal => literal.Value == "authorization.forbidden" && !literal.Declares);
    }

    /// <summary>Plain Label Code Value Is Ignored.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void PlainLabelCodeValueIsIgnored()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Sales"), "MerchantOwnerRole.cs", """
            namespace Library.App.Domain.Sales;

            public sealed record MerchantOwnerRole : MerchantRole
            {
                public override string Code => "owner";
            }
            """);

        Assert.Empty(Literals(temp.Path));
    }

    /// <summary>Repository Implementation Is Read From Infrastructure.</summary>
    /// <proves>litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories</proves>
    [Fact]
    public void RepositoryImplementationIsReadFromInfrastructure()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "ILoanRepository.cs", """
            namespace Library.App.Domain.Loans;

            public interface ILoanRepository
            {
                Loan Load(Guid id);
            }
            """);
        WriteSource(temp.Path, Path.Combine("App", "Infrastructure", "Persistence"), "LoanRepository.cs", """
            namespace Library.App.Infrastructure.Persistence;

            public sealed class LoanRepository : ILoanRepository
            {
                public Loan Load(Guid id) => new Loan();
            }
            """);

        var implementation = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).RepositoryImplementations);

        Assert.Equal("ILoanRepository", implementation.Interface);
        Assert.Equal("LoanRepository", implementation.Class);
    }

    /// <summary>Repository Implementation Outside Infrastructure Is Not Read.</summary>
    /// <proves>litespec/core/backend-persistence#stage-aggregate-writes-through-domain-repositories</proves>
    [Fact]
    public void RepositoryImplementationOutsideInfrastructureIsNotRead()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "ILoanRepository.cs", """
            namespace Library.App.Domain.Loans;

            public interface ILoanRepository
            {
                Loan Load(Guid id);
            }
            """);
        WriteSource(temp.Path, Path.Combine("App", "Application", "BorrowCopy"), "LoanRepository.cs", """
            namespace Library.App.Application.BorrowCopy;

            public sealed class LoanRepository : ILoanRepository
            {
                public Loan Load(Guid id) => new Loan();
            }
            """);

        Assert.Empty(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).RepositoryImplementations);
    }

    /// <summary>Domain Attribute Named Implements Is No Mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact]
    public void DomainAttributeNamedImplementsIsNoMark()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "BorrowCopy"), "BorrowCopyCommandHandler.cs", """
            namespace Library.App.Application.BorrowCopy;

            [Spending.Implements("use-case/lending.borrow-copy")]
            public sealed class BorrowCopyCommandHandler : ICommandHandler<BorrowCopyCommand>
            {
            }
            """);

        var element = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Elements);

        Assert.Equal(CodeKind.Handler, element.Kind);
        Assert.Empty(element.Marks);
    }

    static List<string> Literals(string root) =>
        new DotnetBackendReader().Read(ConsumerConfig.Load(root))
            .Literals.Where(literal => literal.Declares).Select(literal => literal.Value).ToList();

    static void WriteProject(string root) =>
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {
              "modules": "src/App",
              "webapi": "src/WebApi"}}}
            """);

    /// <summary>A Code Inside A Message Declares Nothing.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ACodeInsideAMessageDeclaresNothing()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application"), "Startup.cs", """
            namespace Library.App.Application;

            public static class Startup
            {
                public static void Check() =>
                    throw new InvalidOperationException("Set the edge to 10.0.0.7 in appsettings.json.");
            }
            """);

        Assert.Empty(Literals(temp.Path));
    }

    /// <summary>An Event States Its Record Id.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void AnEventStatesItsRecordId()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans", "Events"), "LoanRenewedEvent.cs", """
            namespace Library.App.Domain.Loans.Events;

            /// <implements>domain-event/loan.extended</implements>
            public sealed record LoanRenewedEvent : IDomainEvent
            {
            }
            """);

        var domainEvent = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Events);

        Assert.Equal("domain-event/loan.extended", domainEvent.EventId);
    }

    /// <summary>On Handler With A Tag Links To Its Reaction.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void OnHandlerWithATagLinksToItsReaction()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "OnCopyBorrowed"), "NotifyReaderOnCopyBorrowedHandler.cs", """
            namespace Library.App.Application.OnCopyBorrowed;

            /// <implements>reaction/lending.notify-reader-on-borrow</implements>
            public sealed class NotifyReaderOnCopyBorrowedHandler : IEventHandler<CopyBorrowedEvent>
            {
            }
            """);

        var reaction = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Reactions);

        Assert.Equal("NotifyReaderOnCopyBorrowedHandler", reaction.Class);
        Assert.Equal("reaction/lending.notify-reader-on-borrow", reaction.RecordId);
    }

    /// <summary>On Handler Without A Tag Is Discovered Without A Record.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void OnHandlerWithoutATagIsDiscoveredWithoutARecord()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "OnCopyBorrowed"), "NotifyReaderOnCopyBorrowedHandler.cs", """
            namespace Library.App.Application.OnCopyBorrowed;

            public sealed class NotifyReaderOnCopyBorrowedHandler : IEventHandler<CopyBorrowedEvent>
            {
            }
            """);

        var reaction = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Reactions);

        Assert.Null(reaction.RecordId);
    }

    /// <summary>Reaction With The Handler Shape Is Discovered Without The Suffix.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ReactionWithTheHandlerShapeIsDiscoveredWithoutTheSuffix()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application"), "NotifyOnCopyBorrowedReaction.cs", """
            namespace Library.App.Application;

            public sealed class NotifyOnCopyBorrowedReaction : IDomainEventReaction<CopyBorrowedEvent>
            {
            }
            """);
        WriteSource(temp.Path, Path.Combine("App", "Application"), "SweepReaction.cs", """
            namespace Library.App.Application;

            public sealed class SweepReaction
            {
            }
            """);

        var reaction = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Reactions);

        Assert.Equal("NotifyOnCopyBorrowedReaction", reaction.Class);
    }

    /// <summary>On Handler Outside Its Fact Folder Links Through Its Mark.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void OnHandlerOutsideItsFactFolderLinksThroughItsMark()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "BorrowCopy"), "NotifyReaderOnCopyBorrowedHandler.cs", """
            namespace Library.App.Application.BorrowCopy;

            /// <implements>reaction/lending.notify-reader-on-borrow</implements>
            public sealed class NotifyReaderOnCopyBorrowedHandler : IEventHandler<CopyBorrowedEvent>
            {
            }
            """);

        var reaction = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Reactions);

        Assert.Equal("reaction/lending.notify-reader-on-borrow", reaction.RecordId);
    }

    /// <summary>On Handler Without The Interface Is Not Discovered.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void OnHandlerWithoutTheInterfaceIsNotDiscovered()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "OnCopyBorrowed"), "NotifyReaderOnCopyBorrowedHandler.cs", """
            namespace Library.App.Application.OnCopyBorrowed;

            /// <implements>reaction/lending.notify-reader-on-borrow</implements>
            public sealed class NotifyReaderOnCopyBorrowedHandler
            {
            }
            """);

        Assert.Empty(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Reactions);
    }

    /// <summary>On Handler Is Not Read As A Use Case Handler.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void OnHandlerIsNotReadAsAUseCaseHandler()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application", "OnCopyBorrowed"), "NotifyReaderOnCopyBorrowedHandler.cs", """
            namespace Library.App.Application.OnCopyBorrowed;

            /// <implements>reaction/lending.notify-reader-on-borrow</implements>
            public sealed class NotifyReaderOnCopyBorrowedHandler : IEventHandler<CopyBorrowedEvent>
            {
            }
            """);

        var code = new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path));

        Assert.Single(code.Reactions);
        Assert.Empty(code.Handlers);
    }

    /// <summary>Job Host With A Tag Links To Its Job.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void JobHostWithATagLinksToItsJob()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Application"), "NightlyDueScanJob.cs", """
            namespace Library.App.Application;

            /// <implements>job/lending.nightly-due-scan</implements>
            public sealed class NightlyDueScanJob : BackgroundService
            {
                protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
            }
            """);

        var code = new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path));
        var job = Assert.Single(code.Jobs);

        Assert.Equal("NightlyDueScanJob", job.Class);
        Assert.Equal("job/lending.nightly-due-scan", job.RecordId);
        Assert.Empty(code.Reactions);
    }

    /// <summary>Aggregate Root By Mark And State Record Is Read At Traced.</summary>
    /// <proves>litespec/packs/dotnet/domain#identify-an-aggregate-root-by-its-mark-and-state-record</proves>
    [Fact]
    public void AggregateRootByMarkAndStateRecordIsReadAtTraced()
    {
        using var temp = TestCli.Temp("reader");
        WriteTracedProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "Loan.cs", """
            namespace Library.App.Domain.Loans;

            /// <implements>aggregate/lending.loan</implements>
            public sealed class Loan
            {
                public LoanState State { get; private set; } = new LoanActiveState();

                /// <implements>use-case/lending.borrow-copy</implements>
                public void Borrow()
                {
                    State = new LoanBorrowedState();
                }
            }

            public abstract record LoanState;

            public sealed record LoanActiveState : LoanState;

            public sealed record LoanBorrowedState : LoanState;
            """);

        var code = new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path));
        var element = Assert.Single(code.Elements, found => found.Kind == CodeKind.AggregateRoot);

        Assert.Equal("Loan", element.Class);
        var method = Assert.Single(code.AggregateMethods);
        Assert.Equal("Loan", method.Aggregate);
        Assert.Equal("Borrow", method.Method);
        Assert.Equal("use-case/lending.borrow-copy", Assert.Single(method.UseCases));
    }

    /// <summary>Aggregate With Mark But No State Record Is Not An Aggregate Root At Traced.</summary>
    /// <proves>litespec/packs/dotnet/domain#identify-an-aggregate-root-by-its-mark-and-state-record</proves>
    [Fact]
    public void AggregateWithMarkButNoStateRecordIsNotAnAggregateRootAtTraced()
    {
        using var temp = TestCli.Temp("reader");
        WriteTracedProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "Loan.cs", """
            namespace Library.App.Domain.Loans;

            /// <implements>aggregate/lending.loan</implements>
            public sealed class Loan
            {
                public void Borrow()
                {
                }
            }
            """);

        var code = new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path));

        Assert.DoesNotContain(code.Elements, element => element.Kind == CodeKind.AggregateRoot);
        Assert.Empty(code.AggregateMethods);
    }

    /// <summary>Aggregate With State Record But No Mark Is Not An Aggregate Root At Traced.</summary>
    /// <proves>litespec/packs/dotnet/domain#identify-an-aggregate-root-by-its-mark-and-state-record</proves>
    [Fact]
    public void AggregateWithStateRecordButNoMarkIsNotAnAggregateRootAtTraced()
    {
        using var temp = TestCli.Temp("reader");
        WriteTracedProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "Loan.cs", """
            namespace Library.App.Domain.Loans;

            public sealed class Loan
            {
                public LoanState State { get; private set; } = new LoanActiveState();

                public void Borrow()
                {
                }
            }

            public abstract record LoanState;

            public sealed record LoanActiveState : LoanState;
            """);

        var code = new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path));

        Assert.DoesNotContain(code.Elements, element => element.Kind == CodeKind.AggregateRoot);
    }

    /// <summary>Aggregate Root On Its Own Base By Mark And State Record Is Read At Traced.</summary>
    /// <proves>litespec/packs/dotnet/domain#identify-an-aggregate-root-by-its-mark-and-state-record</proves>
    [Fact]
    public void AggregateRootOnItsOwnBaseByMarkAndStateRecordIsReadAtTraced()
    {
        using var temp = TestCli.Temp("reader");
        WriteTracedProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "Loan.cs", """
            namespace Library.App.Domain.Loans;

            public abstract class ProductAggregate
            {
            }

            /// <implements>aggregate/lending.loan</implements>
            public sealed class Loan : ProductAggregate
            {
                public LoanState State { get; private set; } = new LoanActiveState();

                public void Borrow()
                {
                }
            }

            public abstract record LoanState;

            public sealed record LoanActiveState : LoanState;
            """);

        var element = Assert.Single(new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Elements, found => found.Kind == CodeKind.AggregateRoot);

        Assert.Equal("Loan", element.Class);
    }

    /// <summary>Read With Problems Returns The Trees By Source Path.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ReadWithProblemsReturnsTheTreesBySourcePath()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans", "Exceptions"), "CopyNotAvailableException.cs", """
            namespace Library.App.Domain.Loans.Exceptions;

            public sealed class CopyNotAvailableException()
                : DomainException("The copy is not available.")
            {
                public override string Code => "lending.copy-not-available";
            }
            """);

        var read = new DotnetBackendReader().ReadWithProblems(ConsumerConfig.Load(temp.Path));

        Assert.NotNull(read.Trees);
        Assert.Contains(read.Trees!, pair =>
            pair.Key.EndsWith("CopyNotAvailableException.cs", StringComparison.Ordinal)
            && pair.Value.FilePath == pair.Key);
    }

    /// <summary>Read With Problems Returns Empty Trees When No File Is Read.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void ReadWithProblemsReturnsEmptyTreesWhenNoFileIsRead()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);

        var read = new DotnetBackendReader().ReadWithProblems(ConsumerConfig.Load(temp.Path));

        Assert.NotNull(read.Trees);
        Assert.Empty(read.Trees!);
    }

    /// <summary>Generated Constant From Another File Is Collected.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void GeneratedConstantFromAnotherFileIsCollected()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "LendingCodes.cs", """
            namespace Library.App.Domain.Loans;

            public static class LendingCodes
            {
                public const string CopyNotAvailable = "lending.copy-not-available";
            }
            """);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans", "Exceptions"), "CopyNotAvailableException.cs", """
            namespace Library.App.Domain.Loans.Exceptions;

            public sealed class CopyNotAvailableException()
                : DomainException("The copy is not available.")
            {
                public override string Code => LendingCodes.CopyNotAvailable;
            }
            """);

        Assert.Contains("lending.copy-not-available", Literals(temp.Path));
    }

    /// <summary>Duplicate Constant Takes The Sorted First File Value.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void DuplicateConstantTakesTheSortedFirstFileValue()
    {
        using var temp = TestCli.Temp("reader");
        WriteProject(temp.Path);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "AaaCodes.cs", """
            namespace Library.App.Domain.Loans;

            public static partial class DupCodes
            {
                public const string Code = "lending.first-value";
            }
            """);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans"), "ZzzCodes.cs", """
            namespace Library.App.Domain.Loans;

            public static partial class DupCodes
            {
                public const string Code = "lending.second-value";
            }
            """);
        WriteSource(temp.Path, Path.Combine("App", "Domain", "Loans", "Exceptions"), "DupException.cs", """
            namespace Library.App.Domain.Loans.Exceptions;

            public sealed class DupException()
                : DomainException("The copy is not available.")
            {
                public override string Code => DupCodes.Code;
            }
            """);

        var literals = Literals(temp.Path);

        Assert.Contains("lending.first-value", literals);
        Assert.DoesNotContain("lending.second-value", literals);
    }

    static void WriteTracedProject(string root) =>
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {"stacks": ["dotnet"], "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "own", "proof": "own"}, "stackConfig": {"dotnet": {
              "modules": "src/App",
              "webapi": "src/WebApi"}}}
            """);

    static void WriteSource(string root, string project, string file, string text)
    {
        var folder = Path.Combine(root, "src", project);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text);
    }
}
