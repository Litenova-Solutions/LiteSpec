using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the reaction duplicate checks against hand-built models.</summary>
public sealed class ReactionDuplicateCheckTests
{
    /// <summary>Two concrete handlers for one reaction and event report the duplicate.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void DuplicateHandlersForOneReactionReportDuplicate()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        AddHandler(model, "NotifyOnBorrowedHandler", "Lending.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", []);
        AddHandler(model, "NotifyReaderAgainHandler", "Lending.NotifyReaderAgainHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", []);

        var duplicate = Checker.Check(model).Findings.Single(finding => finding.Code == "reaction-handler-duplicate");

        Assert.Contains("NotifyOnBorrowedHandler", duplicate.Message, StringComparison.Ordinal);
        Assert.Contains("NotifyReaderAgainHandler", duplicate.Message, StringComparison.Ordinal);
        Assert.Equal("reaction/lending.notify-reader-on-borrow", duplicate.Subject);
    }

    /// <summary>A multi-trigger reaction whose handlers take distinct events passes.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void MultiTriggerReactionWithDistinctEventsPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        AddHandler(model, "NotifyOnBorrowedHandler", "Lending.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", []);
        AddHandler(model, "NotifyOnReturnedHandler", "Lending.NotifyOnReturnedHandler", "reaction/lending.notify-reader-on-borrow", "LoanReturnedModuleEvent", []);

        Assert.DoesNotContain("reaction-handler-duplicate", TestModel.Codes(model));
    }

    /// <summary>Two partial declarations of one handler pass.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void PartialDeclarationsOfOneHandlerPass()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        AddHandler(model, "NotifyOnBorrowedHandler", "Lending.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", []);
        AddHandler(model, "NotifyOnBorrowedHandler", "Lending.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", [], line: 21);

        Assert.DoesNotContain("reaction-handler-duplicate", TestModel.Codes(model));
    }

    /// <summary>Distinct reactions handling the same event pass the handler duplicate check.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void DistinctReactionsOnSameEventPassHandlerDuplicate()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        AddHandler(model, "NotifyOnBorrowedHandler", "Lending.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", []);
        AddHandler(model, "RecordBorrowedHandler", "Lending.RecordBorrowedHandler", "reaction/lending.record-borrow", "LoanBorrowedModuleEvent", []);

        Assert.DoesNotContain("reaction-handler-duplicate", TestModel.Codes(model));
    }

    /// <summary>An abstract handler beside a concrete one passes.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void AbstractHandlerBesideConcretePasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        AddHandler(model, "NotifyOnBorrowedBase", "Lending.NotifyOnBorrowedBase", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", [], isAbstract: true);
        AddHandler(model, "NotifyOnBorrowedHandler", "Lending.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent", []);

        Assert.DoesNotContain("reaction-handler-duplicate", TestModel.Codes(model));
    }

    /// <summary>Copied handler shapes under distinct reactions report the dispatch duplicate.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void CopiedHandlerShapeAcrossReactionsReportsDispatchDuplicate()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        var firstFile = Path.Combine(temp.Path, "Alpha", "NotifyOnBorrowedHandler.cs");
        var secondFile = Path.Combine(temp.Path, "Beta", "NotifyOnBorrowedHandler.cs");
        AddHandler(model, "NotifyOnBorrowedHandler", "Alpha.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent",
            [new CodeDispatch("runs", "NotifyOverdueCommand", "", firstFile, 9)], file: firstFile);
        AddHandler(model, "NotifyOnBorrowedHandler", "Beta.NotifyOnBorrowedHandler", "reaction/lending.record-borrow", "LoanBorrowedModuleEvent",
            [new CodeDispatch("runs", "NotifyOverdueCommand", "", secondFile, 9)], file: secondFile);

        var duplicate = Checker.Check(model).Findings.Single(finding => finding.Code == "reaction-dispatch-duplicate");

        Assert.Contains("NotifyOverdueCommand", duplicate.Message, StringComparison.Ordinal);
    }

    /// <summary>The same handler shape dispatching distinct commands passes.</summary>
    /// <proves>litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers</proves>
    [Fact]
    public void SameHandlerShapeWithDistinctCommandsPasses()
    {
        using var temp = TestCli.Temp("checks");
        var model = ModelWithReactions(temp.Path);
        var firstFile = Path.Combine(temp.Path, "Alpha", "NotifyOnBorrowedHandler.cs");
        var secondFile = Path.Combine(temp.Path, "Beta", "NotifyOnBorrowedHandler.cs");
        AddHandler(model, "NotifyOnBorrowedHandler", "Alpha.NotifyOnBorrowedHandler", "reaction/lending.notify-reader-on-borrow", "LoanBorrowedModuleEvent",
            [new CodeDispatch("runs", "NotifyOverdueCommand", "", firstFile, 9)], file: firstFile);
        AddHandler(model, "NotifyOnBorrowedHandler", "Beta.NotifyOnBorrowedHandler", "reaction/lending.record-borrow", "LoanBorrowedModuleEvent",
            [new CodeDispatch("runs", "RecordBorrowedCommand", "", secondFile, 9)], file: secondFile);

        Assert.DoesNotContain("reaction-dispatch-duplicate", TestModel.Codes(model));
    }

    /// <summary>A model with two reactions naming the borrowed module event.</summary>
    /// <param name="root">The consumer root folder holding the record files.</param>
    /// <returns>The project model holding the records.</returns>
    static ProjectModel ModelWithReactions(string root)
    {
        return TestModel.Model(
            TestModel.Config(root),
            TestModel.Record("reaction", "reaction/lending.notify-reader-on-borrow", Path.Combine(root, "notify.yaml"),
                """{"status": "reviewed", "triggeredBy": ["module-event/lending.loan-borrowed", "module-event/lending.loan-returned"], "effects": [{"runs": "use-case/lending.notify-overdue", "timing": "async"}]}"""),
            TestModel.Record("reaction", "reaction/lending.record-borrow", Path.Combine(root, "record.yaml"),
                """{"status": "reviewed", "triggeredBy": ["module-event/lending.loan-borrowed"], "effects": [{"runs": "use-case/lending.notify-overdue", "timing": "async"}]}"""),
            TestModel.Record("module-event", "module-event/lending.loan-borrowed", Path.Combine(root, "borrowed.yaml"),
                """{"status": "reviewed", "meaning": "A copy was lent.", "fields": []}"""),
            TestModel.Record("module-event", "module-event/lending.loan-returned", Path.Combine(root, "returned.yaml"),
                """{"status": "reviewed", "meaning": "A copy was returned.", "fields": []}"""));
    }

    /// <summary>Adds one scanned event handler to the model.</summary>
    /// <param name="model">The project model the handler adds to.</param>
    /// <param name="type">The simple handler class name.</param>
    /// <param name="qualifiedType">The qualified handler class name.</param>
    /// <param name="reactionId">The reaction record the handler carries.</param>
    /// <param name="eventType">The simple subscribed event type name.</param>
    /// <param name="dispatches">The dispatches the handler makes.</param>
    /// <param name="file">The handler file path, or null for the default file.</param>
    /// <param name="line">The handler declaration line.</param>
    /// <param name="isAbstract">Whether the handler is abstract.</param>
    static void AddHandler(
        ProjectModel model,
        string type,
        string qualifiedType,
        string reactionId,
        string eventType,
        IReadOnlyList<CodeDispatch> dispatches,
        string? file = null,
        int line = 5,
        bool isAbstract = false)
    {
        var path = file ?? Path.Combine(Path.GetDirectoryName(model.Records[0].File)!, type + ".cs");
        model.Code.Reactions.Add(new CodeReaction(
            type, path, line, null, reactionId,
            Dispatches: dispatches,
            EventType: eventType,
            QualifiedEventType: "Lending.Events." + eventType,
            HandlerName: qualifiedType,
            IsAbstract: isAbstract));
    }
}
