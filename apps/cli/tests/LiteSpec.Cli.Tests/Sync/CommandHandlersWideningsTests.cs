using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for the widened command use-case generation: explicit <c>creates</c> creation, closed <c>actArguments</c> and output <c>from</c> transforms, declared <c>calls</c>, <c>storeWhen</c> staging conditions, structured snapshot reads, and producer Contracts dispatch placement.</summary>
public sealed class CommandHandlersWideningsTests
{
    /// <summary>A record declaring <c>creates: aggregate/lending.copy</c> generates a creation handler that calls the copy factory and stages the new aggregate without loading one.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CreatesDeclarationGeneratesCreationHandler()
    {
        using var temp = PrepareCommands();
        PatchFile(
            UseCasePath(temp.Path, "copies", "register-copy"),
            "kind: command\n",
            "kind: command\ncreates: aggregate/lending.copy\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "RegisterCopyCommandHandler.generated.cs");

        Assert.Contains("Copy.RegisterCopy(", handler);
        Assert.Contains(".Store(copy);", handler);
        Assert.DoesNotContain("GetByIdAsync", handler);
        Assert.DoesNotContain("FindByIdAsync", handler);
    }

    /// <summary>A record declaring the object form <c>creates: { aggregate, factory }</c> calls the declared factory method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CreatesObjectFormCallsDeclaredFactory()
    {
        using var temp = PrepareCommands();
        PatchFile(
            UseCasePath(temp.Path, "copies", "register-copy"),
            "kind: command\n",
            "kind: command\ncreates:\n  aggregate: aggregate/lending.copy\n  factory: RegisterCopy\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "RegisterCopyCommandHandler.generated.cs");

        Assert.Contains("Copy.RegisterCopy(", handler);
        Assert.Contains(".Store(copy);", handler);
    }

    /// <summary>A record with <c>customHandler: true</c> and a declared <c>customHandlerReason</c> still generates no handler file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CustomHandlerWithReasonStillSkipsGeneration()
    {
        using var temp = PrepareCommands();
        PatchFile(
            UseCasePath(temp.Path, "copies", "register-copy"),
            "kind: command\n",
            "kind: command\ncustomHandler: true\ncustomHandlerReason: bespoke-policy\n");

        var plan = BuildCommandsPlan(temp.Path);

        Assert.True(NoFile(plan, "RegisterCopyCommandHandler.generated.cs"));
    }

    /// <summary>Declared <c>actArguments</c> transforms resolve onto the act call by parameter name, covering input, literal, and enum sources.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ActArgumentsTransformsResolveOntoActCall()
    {
        using var temp = PrepareCommands();
        PatchExtendOutputs(temp.Path);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "actArguments:\n- name: days\n  from: input.days\ninputs:\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("Extend(command.Days)", handler);
    }

    /// <summary>A <c>literal:</c> act argument transform emits the literal value in the act call.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ActArgumentsLiteralTransformEmitsLiteral()
    {
        using var temp = PrepareCommands();
        PatchExtendOutputs(temp.Path);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "actArguments:\n- name: days\n  from: literal:30\ninputs:\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("Extend(30)", handler);
    }

    /// <summary>An <c>enum:</c> act argument transform emits the qualified enum member in the act call.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ActArgumentsEnumTransformEmitsQualifiedMember()
    {
        using var temp = PrepareCommands();
        PatchExtendOutputs(temp.Path);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "actArguments:\n- name: days\n  from: enum:LoanState.Active\ninputs:\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("Extend(LoanState.Active)", handler);
    }

    /// <summary>Declared output <c>from</c> transforms map the result exactly from the aggregate identity and the command input, with no mappings companion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OutputsFromTransformsMapResultExactly()
    {
        using var temp = PrepareCommands();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "outputs:\n- name: loanId\n  meaning: The extended loan.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n  from: aggregate.Id\n- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\n  from: input.days\ninputs:\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("new ExtendLoanCommandResult(loan.Id, command.Days)", handler);
    }

    /// <summary>A declared <c>calls</c> entry injects its port receiver and emits the awaited invocation after the act and staging.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CallsEntryInjectsReceiverAndAwaitsInvocationAfterAct()
    {
        using var temp = PrepareCommands();
        PatchExtendOutputs(temp.Path);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "calls:\n- port: payment-gateway\n  method: ChargeAsync\n  arguments:\n    amount: input.days\n  resultAs: chargeResult\ninputs:\n");

        var plan = BuildCommandsPlan(temp.Path);
        var handler = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("private readonly IPaymentGateway _paymentGateway;", handler);
        Assert.Contains("IPaymentGateway paymentGateway", handler);
        Assert.Contains("_paymentGateway = paymentGateway;", handler);
        Assert.Contains("var chargeResult = await _paymentGateway.ChargeAsync(command.Days).ConfigureAwait(false);", handler);
        var stageIndex = handler.IndexOf("_loanRepository.Store(loan);", StringComparison.Ordinal);
        var callIndex = handler.IndexOf("ChargeAsync", StringComparison.Ordinal);
        Assert.True(stageIndex >= 0 && callIndex > stageIndex, "the declared call runs after staging by default");
    }

    /// <summary>The rendered handler awaits a before-act call before the act and gates staging on the declared <c>storeWhen</c> outcome condition.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedHandlerHonorsBeforeActCallAndStoreWhenCondition()
    {
        var spec = new CommandHandlersRenderer.HandlerSpec(
            "use-case/lending.extend-loan",
            "Extends the loan.",
            "ExtendLoanCommand",
            "ExtendLoanCommandResult",
            "Library.Lending.Application.UseCases.Loans.ExtendLoan",
            "Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs",
            "Library.Lending.Domain.Loans",
            "Loan",
            "loan",
            "loan",
            "ILoanRepository",
            "_loanRepository",
            "loanRepository",
            "await _loanRepository.GetByIdAsync(command.LoanId, cancellationToken)",
            Creation: false,
            LoadNeedsGuard: false,
            ActArguments: ["command.Days"],
            ActName: "Extend",
            Removal: false,
            Conditional: false,
            ResultExpression: "new ExtendLoanCommandResult(loan.Id, command.Days)",
            ClockType: null,
            ClockField: null,
            ClockUsing: null,
            ActReturnsValue: true,
            OutcomeType: "ExtendLoanOutcome",
            Calls:
            [
                new CommandHandlersRenderer.CallSpec("IPaymentGateway", null, "_paymentGateway", "paymentGateway", "ReserveAsync", ["command.Days"], null, BeforeAct: true),
                new CommandHandlersRenderer.CallSpec("IPaymentGateway", null, "_paymentGateway", "paymentGateway", "ChargeAsync", ["command.Days"], "chargeResult", BeforeAct: false),
            ],
            StoreWhenCondition: "outcome.Changed");

        var text = CommandHandlersRenderer.RenderDotnet(spec);

        Assert.Contains("private readonly IPaymentGateway _paymentGateway;", text);
        Assert.Contains("await _paymentGateway.ReserveAsync(command.Days).ConfigureAwait(false);", text);
        Assert.Contains("var outcome = loan.Extend(command.Days);", text);
        Assert.Contains("if (outcome.Changed)", text);
        Assert.Contains("var chargeResult = await _paymentGateway.ChargeAsync(command.Days).ConfigureAwait(false);", text);
        var reserveIndex = text.IndexOf("ReserveAsync", StringComparison.Ordinal);
        var actIndex = text.IndexOf("loan.Extend(", StringComparison.Ordinal);
        var storeIndex = text.IndexOf("_loanRepository.Store(loan);", StringComparison.Ordinal);
        var chargeIndex = text.IndexOf("ChargeAsync", StringComparison.Ordinal);
        Assert.True(reserveIndex >= 0 && reserveIndex < actIndex, "the before-act call runs before the act");
        Assert.True(storeIndex > actIndex && chargeIndex > storeIndex, "staging follows the act and precedes the after-act call");
    }

    /// <summary>A <c>storeWhen</c> predicate the closed transforms cannot resolve refuses the handler with a shape-gate warning instead of emitting it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnresolvableStoreWhenRefusesHandler()
    {
        using var temp = PrepareCommands();
        PatchExtendOutputs(temp.Path);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "storeWhen: outcome.Changed\ninputs:\n");

        var plan = BuildCommandsPlan(temp.Path);

        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.Contains(plan.Warnings, warning => warning.Contains("storeWhen", StringComparison.Ordinal));
    }

    /// <summary>A snapshot read specification renders its snapshot type on the context and loads it through the owner reader interface, never a repository.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SnapshotReadSpecRendersOwnerReaderLoader()
    {
        var spec = BorrowCopyContextSpec(
            new ContextLoadersRenderer.ContextReadSpec(
                "read-model/lending.order-summary",
                "OrderSummary",
                "OrderSummary",
                "Library.Lending.Contracts.OrderSummaries",
                "OrderSummaryId",
                true,
                "FindByIdAsync",
                null,
                true,
                "snapshot",
                "IOrderSummaryReader"));

        var context = ContextLoadersRenderer.RenderContextDotnet(spec);
        var loader = ContextLoadersRenderer.RenderContextLoaderDotnet(spec);

        Assert.Contains("using Library.Lending.Contracts.OrderSummaries;", context);
        Assert.Contains("public OrderSummary OrderSummary { get; init; }", context);
        Assert.Contains("private readonly IOrderSummaryReader _orderSummaryReader;", loader);
        Assert.Contains("IOrderSummaryReader orderSummaryReader", loader);
        Assert.Contains("_orderSummaryReader = orderSummaryReader;", loader);
        Assert.Contains("_orderSummaryReader.FindByIdAsync(message.OrderSummaryId, cancellationToken)", loader);
        Assert.DoesNotContain("IOrderSummaryRepository", loader);
    }

    /// <summary>A structured snapshot read of another module's read model generates a context and loader reading through that owner's reader.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlanGeneratesSnapshotContextFromStructuredRead()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyHandler(temp.Path);
        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": [{"source": "read-model/catalog.book-summary", "purpose": "snapshot"}], "inputs": [{"name": "bookSummaryId", "meaning": "The book summary.", "type": "id", "required": true, "origin": "caller"}], "outputs": "none"}""");

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record), new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders"));

        Assert.Empty(plan.Errors);
        var context = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContext.generated.cs", StringComparison.Ordinal));
        var loader = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("public BookSummary BookSummary { get; init; }", context.Content);
        Assert.Contains("using Library.Catalog.Contracts.BookSummaries;", context.Content);
        Assert.Contains("IBookSummaryReader", loader.Content);
        Assert.Contains("FindByIdAsync(message.BookSummaryId, cancellationToken)", loader.Content);
        Assert.DoesNotContain("IBookSummaryRepository", loader.Content);
    }

    /// <summary>A structured guard read still loads through the owner repository exactly like a plain string read.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void StructuredGuardReadStillLoadsThroughRepository()
    {
        using var temp = ModelFixture.Prepare("small");
        DeleteHandWrittenBorrowCopyHandler(temp.Path);
        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "writes": ["aggregate/lending.loan"], "reads": [{"source": "aggregate/lending.copy", "purpose": "guard"}], "inputs": [{"name": "copyId", "meaning": "The copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": "none"}""");

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record), new SyncPlan.SyncBuildOptions(FilterKind: "context-loaders"));

        Assert.Empty(plan.Errors);
        var loader = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyContextLoader.generated.cs", StringComparison.Ordinal));
        Assert.Contains("ICopyRepository", loader.Content);
        Assert.Contains("message.CopyId", loader.Content);
        Assert.DoesNotContain("ICopyReader", loader.Content);
    }

    /// <summary>A cross-module command's dispatch factory lands exactly once in the producer sibling Contracts project and never under the consuming module.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CrossModuleDispatchLandsInProducerContractsProjectOnce()
    {
        using var temp = ModelFixture.Prepare("small");
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts"));
        AppendUseCaseMessagesTarget(temp.Path);
        DeleteHandWrittenBorrowCopyMessage(temp.Path);
        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "via": ["module/reporting"], "inputs": [{"name": "copyId", "meaning": "The copy the reader borrows.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The recorded loan.", "type": "id", "identifies": "aggregate/lending.loan"}]}""");

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record), new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages"));

        Assert.Empty(plan.Errors);
        var dispatch = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.EndsWith(
            Path.Combine("Library.Lending.Contracts", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommandDispatch.generated.cs"),
            dispatch.AbsolutePath);
        Assert.Contains("public static class BorrowCopyCommandDispatch", dispatch.Content);
        Assert.All(plan.Files, file => Assert.DoesNotContain("Reporting", file.AbsolutePath));
    }

    /// <summary>A hand-written producer message suppresses the generated message while the producer Contracts dispatch factory still renders exactly once.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HandWrittenMessageStillEmitsProducerDispatch()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendUseCaseMessagesTarget(temp.Path);
        WriteHandWrittenBorrowCopyMessage(temp.Path);
        var record = BorrowCopyRecord(
            temp.Path,
            """{"title": "Borrow copy", "kind": "command", "via": ["module/reporting"], "inputs": [{"name": "copyId", "meaning": "The copy the reader borrows.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The recorded loan.", "type": "id", "identifies": "aggregate/lending.loan"}]}""");

        var plan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), LoanAggregateRecord(temp.Path), record), new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        var dispatch = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandDispatch.generated.cs", StringComparison.Ordinal));
        Assert.Contains(Path.Combine("Library.Lending", "Contracts", "Loans", "BorrowCopy", "Inputs"), dispatch.AbsolutePath);
        Assert.Contains(plan.Files, file => file.AbsolutePath.EndsWith("BorrowCopyCommandResult.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Prepares the small fixture for command-handler plans: every lending command writes its aggregate, hand-written handlers are deleted, custom handler declarations are stripped, and one command-handlers target is appended.</summary>
    /// <returns>The prepared fixture folder; the caller deletes it.</returns>
    private static TempFolder PrepareCommands()
    {
        var temp = ModelFixture.Prepare("small");
        PatchWrite(temp.Path, "copies", "register-copy", "aggregate/lending.copy");
        PatchWrite(temp.Path, "copies", "retire-copy", "aggregate/lending.copy");
        PatchWrite(temp.Path, "loans", "borrow-copy", "aggregate/lending.loan");
        PatchWrite(temp.Path, "loans", "return-copy", "aggregate/lending.loan");
        PatchWrite(temp.Path, "loans", "extend-loan", "aggregate/lending.loan");
        PatchWrite(temp.Path, "holds", "place-hold", "aggregate/lending.hold");
        PatchWrite(temp.Path, "holds", "cancel-hold", "aggregate/lending.hold");

        var useCasesRoot = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases");

        if (Directory.Exists(useCasesRoot))
        {
            foreach (var handHandler in Directory.EnumerateFiles(useCasesRoot, "*CommandHandler.cs", SearchOption.AllDirectories))
            {
                File.Delete(handHandler);
            }
        }

        foreach (var yamlFile in Directory.EnumerateFiles(Path.Combine(temp.Path, ".litespec", "behavior"), "*.yaml", SearchOption.AllDirectories))
        {
            var content = File.ReadAllText(yamlFile);
            if (content.Contains("customHandler: true\n", StringComparison.Ordinal))
            {
                File.WriteAllText(yamlFile, content.Replace("customHandler: true\n", string.Empty, StringComparison.Ordinal));
            }
        }

        SyncCommandTests.AppendGenerate(
            temp.Path,
            "sync:\n- kind: command-handlers\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n");

        return temp;
    }

    /// <summary>Builds the command-handlers sync plan of one prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildCommandsPlan(string root) =>
        SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(root)), new SyncPlan.SyncBuildOptions(FilterKind: "command-handlers"));

    /// <summary>The content of the single generated file with one file name.</summary>
    /// <param name="plan">The rendered sync plan.</param>
    /// <param name="fileName">The exact generated file name.</param>
    /// <returns>The generated file text.</returns>
    private static string GeneratedText(SyncPlan.Plan plan, string fileName)
    {
        var file = Assert.Single(plan.Files, candidate => string.Equals(Path.GetFileName(candidate.AbsolutePath), fileName, StringComparison.Ordinal));

        return file.Content;
    }

    /// <summary>Whether the plan generated no file with one file name.</summary>
    /// <param name="plan">The rendered sync plan.</param>
    /// <param name="fileName">The exact generated file name.</param>
    /// <returns>True when no generated file carries the name.</returns>
    private static bool NoFile(SyncPlan.Plan plan, string fileName) =>
        plan.Files.All(candidate => !string.Equals(Path.GetFileName(candidate.AbsolutePath), fileName, StringComparison.Ordinal));

    /// <summary>Gives extend-loan the loanId and days outputs the mapping tests read.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void PatchExtendOutputs(string root) =>
        PatchFile(
            UseCasePath(root, "loans", "extend-loan"),
            "inputs:\n",
            """
            outputs:
            - name: loanId
              meaning: The extended loan.
              type: id
              identifies: aggregate/lending.loan
              required: true
            - name: days
              meaning: The extended days.
              type: integer
              required: true
            inputs:
            """ + "\n");

    /// <summary>Gives one lending command its writes entry right after its kind line.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="aggregateFolder">The aggregate folder holding the command.</param>
    /// <param name="useCase">The command folder and file stem.</param>
    /// <param name="aggregateId">The aggregate the command writes.</param>
    private static void PatchWrite(string root, string aggregateFolder, string useCase, string aggregateId) =>
        PatchFile(
            UseCasePath(root, aggregateFolder, useCase),
            "kind: command\n",
            $"kind: command\nwrites:\n- {aggregateId}\n");

    /// <summary>The path of one lending use case record in a prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="aggregateFolder">The aggregate folder holding the use case.</param>
    /// <param name="useCase">The use case folder and file stem.</param>
    /// <returns>The record file path.</returns>
    private static string UseCasePath(string root, string aggregateFolder, string useCase) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", aggregateFolder, "use-cases", useCase, $"{useCase}.yaml");

    /// <summary>Replaces the first occurrence of one text in one fixture file, requiring the text to be present.</summary>
    /// <param name="path">The fixture file to patch.</param>
    /// <param name="oldText">The text to replace, first occurrence only.</param>
    /// <param name="newText">The replacement text.</param>
    private static void PatchFile(string path, string oldText, string newText)
    {
        var text = File.ReadAllText(path);
        var index = text.IndexOf(oldText, StringComparison.Ordinal);
        Assert.True(index >= 0, $"patch anchor missing in {path}: {oldText}");

        File.WriteAllText(path, text[..index] + newText + text[(index + oldText.Length)..]);
    }

    /// <summary>Deletes the hand-written BorrowCopy command handler the small fixture holds, so context tests render the generated context.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteHandWrittenBorrowCopyHandler(string root)
    {
        var path = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "BorrowCopyCommandHandler.cs");

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>Appends one use-case-messages sync target to the prepared fixture project declaration.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void AppendUseCaseMessagesTarget(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """

            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}

            """);

    /// <summary>Deletes the hand-written BorrowCopy message the small fixture might hold in its Application inputs folder.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteHandWrittenBorrowCopyMessage(string root)
    {
        var path = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs");

        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>Writes one hand-written BorrowCopy message into its Application inputs folder.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void WriteHandWrittenBorrowCopyMessage(string root)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy", "Inputs");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "BorrowCopyCommand.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed class BorrowCopyCommand\n{\n}\n");
    }

    /// <summary>One borrow-copy context loader specification holding the reads as written.</summary>
    /// <param name="reads">The read specifications of the context.</param>
    /// <returns>The context loader specification.</returns>
    private static ContextLoadersRenderer.ContextLoaderSpec BorrowCopyContextSpec(params ContextLoadersRenderer.ContextReadSpec[] reads) =>
        new(
            "use-case/lending.borrow-copy",
            "Borrow copy",
            "command",
            "BorrowCopyCommand",
            "BorrowCopyContext",
            "BorrowCopyContextLoader",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs",
            reads);

    /// <summary>The loans aggregate record of the model, at its fixture file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregateRecord(string root) =>
        TestModel.Record("aggregate", "aggregate/lending.loan", LoanAggregateFile(root), """{"title": "Loan"}""");

    /// <summary>The file the loans aggregate record sits in.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record file path.</returns>
    private static string LoanAggregateFile(string root) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");

    /// <summary>One borrow-copy use case record under the loans aggregate, holding the JSON fields as written.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The use case record.</returns>
    private static Record BorrowCopyRecord(string root, string json) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.borrow-copy",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"),
            json);
}
