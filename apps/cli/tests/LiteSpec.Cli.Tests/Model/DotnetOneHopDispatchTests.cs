using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves a receiver passed to a helper attributes the helper's dispatches one hop deep.</summary>
public sealed class DotnetOneHopDispatchTests
{
    /// <summary>Helper Taking The Mediator Attributes Its Dispatch To The Handler.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void HelperTakingTheMediatorAttributesItsDispatchToTheHandler()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), MediatorHandler);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "LoanFanout.cs"), MediatorHelper);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");
        var dispatch = Assert.Single(handler.Dispatches!);

        Assert.Equal("runs", dispatch.Verb);
        Assert.Equal("PurgeLoansCommand", dispatch.Target);
        Assert.Equal("LoanFanout.RetryAsync", dispatch.Via);
        Assert.EndsWith("BorrowCopyCommandHandler.cs", dispatch.File);
    }

    /// <summary>Helper Taking A Publisher Attributes Only The Passed Receiver.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void HelperTakingAPublisherAttributesOnlyThePassedReceiver()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "OnLoanBorrowed", "PublishEventOnLoanBorrowedHandler.cs"), PublisherReaction);
        WriteApp(temp.Path, Path.Combine("Application", "OnLoanBorrowed", "LoanEventRelay.cs"), PublisherHelper);

        var reaction = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Reactions,
            found => found.Class == "PublishEventOnLoanBorrowedHandler");
        var dispatch = Assert.Single(reaction.Dispatches!);

        Assert.Equal("publishes", dispatch.Verb);
        Assert.Equal("LoanBorrowedEvent", dispatch.Target);
        Assert.Equal("LoanEventRelay.RelayAsync", dispatch.Via);
    }

    /// <summary>Helper Called Without A Receiver Attributes Nothing.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void HelperCalledWithoutAReceiverAttributesNothing()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), SilentHandler);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "LoanFanout.cs"), MediatorHelper);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");

        Assert.Empty(handler.Dispatches!);
    }

    /// <summary>Helper Dispatch Through An Unpassed Receiver Is Not Attributed.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void HelperDispatchThroughAnUnpassedReceiverIsNotAttributed()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), MediatorOnlyHandler);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "LoanFanout.cs"), TwoReceiverHelper);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");
        var dispatch = Assert.Single(handler.Dispatches!);

        Assert.Equal("runs", dispatch.Verb);
        Assert.Equal("PurgeLoansCommand", dispatch.Target);
    }

    /// <summary>Attribution Traces Transitive Multi-Hop Dispatches, Cycle-Safe.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void AttributionTracesTransitiveMultiHopDispatches()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), ChainedHandler);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "FirstHop.cs"), FirstHop);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "SecondHop.cs"), SecondHop);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");
        var dispatches = handler.Dispatches!;

        Assert.Equal(2, dispatches.Count);
        Assert.Contains(dispatches, dispatch => dispatch.Target == "PurgeLoansCommand" && dispatch.Via == "FirstHop.RunAsync");
        Assert.Contains(dispatches, dispatch => dispatch.Target == "RetireCopyCommand" && dispatch.Via == "SecondHop.RunAsync");
    }

    /// <summary>Two-Hop Helper Chain Attributes The Leaf Dispatch When The Middle Helper Dispatches Nothing.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void TwoHopHelperChainAttributesLeafDispatch()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), MiddleChainHandler);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "MiddleHop.cs"), MiddleHop);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "LeafHop.cs"), LeafHop);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");
        var dispatch = Assert.Single(handler.Dispatches!);

        Assert.Equal("runs", dispatch.Verb);
        Assert.Equal("PurgeLoansCommand", dispatch.Target);
        Assert.Equal("LeafHop.RunAsync", dispatch.Via);
    }

    /// <summary>Instance Helper Through A Held Interface Attributes Its Send.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void InstanceHelperThroughAHeldInterfaceAttributesItsSend()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), InstanceHandler);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "LoanFanout.cs"), InstanceHelper);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");
        var dispatch = Assert.Single(handler.Dispatches!);

        Assert.Equal("sends", dispatch.Verb);
        Assert.Equal("MemberInvitedNotification", dispatch.Target);
        Assert.Equal("LoanFanout.NotifyAsync", dispatch.Via);
    }

    /// <summary>Send Of A Message Built From A Rendered Template Names The Template.</summary>
    /// <proves>litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader</proves>
    [Fact]
    public void SendOfAMessageBuiltFromARenderedTemplateNamesTheTemplate()
    {
        using var temp = TestCli.Temp("onehop");
        WriteProject(temp.Path);
        WriteApp(temp.Path, Path.Combine("Application", "BorrowCopy", "BorrowCopyCommandHandler.cs"), RenderingHandler);

        var handler = Assert.Single(
            new DotnetBackendReader().Read(ConsumerConfig.Load(temp.Path)).Handlers,
            found => found.UseCaseId == "use-case/lending.borrow-copy");
        var dispatch = Assert.Single(handler.Dispatches!);

        Assert.Equal("sends", dispatch.Verb);
        Assert.Equal("loan-borrowed-notice", dispatch.Target);
        Assert.Equal("template", dispatch.Detail);
    }

    static void WriteProject(string root) =>
        File.WriteAllText(
            Path.Combine(root, ".litespec/project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {
              "modules": "src/App",
              "webapi": "src/WebApi"}}}
            """);

    static void WriteApp(string root, string relative, string text)
    {
        var path = Path.Combine(root, "src", "App", relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    const string RenderingHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(IOrderMessenger messenger, ITemplateRenderer templates) : ICommandHandler<BorrowCopyCommand>
        {
            public async Task Handle(BorrowCopyCommand command, CancellationToken cancellationToken)
            {
                var rendered = templates.Render("loan-borrowed-notice", command.CopyId);
                await messenger.SendAsync(new OutboundMessage { Body = rendered.Body }, cancellationToken);
            }
        }
        """;

    const string MediatorHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(ICommandMediator commands) : ICommandHandler<BorrowCopyCommand>
        {
            public Task Handle(BorrowCopyCommand command, CancellationToken cancellationToken)
            {
                return LoanFanout.RetryAsync(command.CopyId, commands, cancellationToken);
            }
        }
        """;

    const string MediatorHelper = """
        namespace Library.App.Application.BorrowCopy;

        internal static class LoanFanout
        {
            public static async Task RetryAsync(Guid copyId, ICommandMediator commands, CancellationToken cancellationToken)
            {
                await commands.SendAsync(new PurgeLoansCommand(), cancellationToken);
            }
        }
        """;

    const string PublisherReaction = """
        namespace Library.App.Application.OnLoanBorrowed;

        public sealed class PublishEventOnLoanBorrowedHandler(IEventPublisher events) : IEventHandler<LoanBorrowedEvent>
        {
            public Task HandleAsync(LoanBorrowedEvent message, IOrderMessenger messenger)
            {
                return LoanEventRelay.RelayAsync(message, events);
            }
        }
        """;

    const string PublisherHelper = """
        namespace Library.App.Application.OnLoanBorrowed;

        internal static class LoanEventRelay
        {
            public static async Task RelayAsync(LoanBorrowedEvent message, IEventPublisher events, IOrderMessenger messenger)
            {
                await events.PublishAsync(new LoanBorrowedEvent());
                await messenger.SendAsync(new MemberInvitedNotification());
            }
        }
        """;

    const string SilentHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(ICommandMediator commands) : ICommandHandler<BorrowCopyCommand>
        {
            public Task Handle(BorrowCopyCommand command)
            {
                return LoanFanout.RetryAsync(command.CopyId);
            }
        }
        """;

    const string MediatorOnlyHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(ICommandMediator commands) : ICommandHandler<BorrowCopyCommand>
        {
            public Task Handle(BorrowCopyCommand command)
            {
                return LoanFanout.RetryAsync(command.CopyId, commands);
            }
        }
        """;

    const string TwoReceiverHelper = """
        namespace Library.App.Application.BorrowCopy;

        internal static class LoanFanout
        {
            public static async Task RetryAsync(Guid copyId, ICommandMediator commands, IEventPublisher events)
            {
                await commands.SendAsync(new PurgeLoansCommand());
                await events.PublishAsync(new LoanBorrowedEvent());
            }
        }
        """;

    const string ChainedHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(ICommandMediator commands) : ICommandHandler<BorrowCopyCommand>
        {
            public Task Handle(BorrowCopyCommand command)
            {
                return FirstHop.RunAsync(command.CopyId, commands);
            }
        }
        """;

    const string FirstHop = """
        namespace Library.App.Application.BorrowCopy;

        internal static class FirstHop
        {
            public static async Task RunAsync(Guid copyId, ICommandMediator commands)
            {
                await commands.SendAsync(new PurgeLoansCommand());
                await SecondHop.RunAsync(copyId, commands);
            }
        }
        """;

    const string SecondHop = """
        namespace Library.App.Application.BorrowCopy;

        internal static class SecondHop
        {
            public static async Task RunAsync(Guid copyId, ICommandMediator commands)
            {
                await commands.SendAsync(new RetireCopyCommand());
                await FirstHop.RunAsync(copyId, commands);
            }
        }
        """;

    const string MiddleChainHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(ICommandMediator commands) : ICommandHandler<BorrowCopyCommand>
        {
            public Task Handle(BorrowCopyCommand command, CancellationToken cancellationToken)
            {
                return MiddleHop.RunAsync(commands);
            }
        }
        """;

    const string MiddleHop = """
        namespace Library.App.Application.BorrowCopy;

        internal static class MiddleHop
        {
            public static Task RunAsync(ICommandMediator commands)
            {
                return LeafHop.RunAsync(commands);
            }
        }
        """;

    const string LeafHop = """
        namespace Library.App.Application.BorrowCopy;

        internal static class LeafHop
        {
            public static async Task RunAsync(ICommandMediator commands)
            {
                await commands.SendAsync(new PurgeLoansCommand());
            }
        }
        """;

    const string InstanceHandler = """
        namespace Library.App.Application.BorrowCopy;

        /// <implements>use-case/lending.borrow-copy</implements>
        public sealed class BorrowCopyCommandHandler(IOrderMessenger messenger, ILoanFanout fanout) : ICommandHandler<BorrowCopyCommand>
        {
            public Task Handle(BorrowCopyCommand command)
            {
                return fanout.NotifyAsync(command.CopyId, messenger);
            }
        }
        """;

    const string InstanceHelper = """
        namespace Library.App.Application.BorrowCopy;

        public interface ILoanFanout
        {
            Task NotifyAsync(Guid copyId, IOrderMessenger messenger);
        }

        internal sealed class LoanFanout : ILoanFanout
        {
            public async Task NotifyAsync(Guid copyId, IOrderMessenger messenger)
            {
                await messenger.SendAsync(new MemberInvitedNotification());
            }
        }
        """;
}
