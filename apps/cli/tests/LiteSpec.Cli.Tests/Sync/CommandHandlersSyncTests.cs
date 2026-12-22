using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Tests for the generated sealed command handlers: derivation, clock injection, composite keys, conditional acts, the hand-written custom handler slot, suppression, refusals, and Roslyn compilation.</summary>
public sealed class CommandHandlersSyncTests
{
    /// <summary>Prepares the small fixture with every lending command writing its aggregate, mapped extend-loan outputs, and one command-handlers target.</summary>
    /// <param name="clockAbstraction">Unused legacy parameter; v7 always injects <c>TimeProvider</c>.</param>
    /// <param name="extendOutputs">Whether extend-loan carries the loanId and days outputs.</param>
    /// <param name="notFoundException">Unused legacy parameter; v7 falls back to the default not-found exception.</param>
    /// <returns>The prepared fixture folder; the caller deletes it.</returns>
    private static TempFolder Prepare(string? clockAbstraction = null, bool extendOutputs = true, string? notFoundException = null)
    {
        var temp = ModelFixture.Prepare("small");
        PatchWrites(temp.Path);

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

        if (extendOutputs)
        {
            PatchExtendOutputs(temp.Path);
        }

        var yaml = "sync:\n- kind: command-handlers\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n";

        if (clockAbstraction is not null)
        {
            yaml += $"  clockAbstraction: {clockAbstraction}\n";
        }

        if (notFoundException is not null)
        {
            yaml += $"  notFoundException: {notFoundException}\n";
        }

        SyncCommandTests.AppendGenerate(temp.Path, yaml);

        return temp;
    }

    /// <summary>Builds the sync plan of one prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(string root) =>
        SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(root)), new SyncPlan.SyncBuildOptions(FilterKind: "command-handlers"));

    /// <summary>Builds the sync plan of one prepared fixture folder under explicit build options.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="options">The sync build options: bypass suppression and audit sink.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(string root, SyncPlan.SyncBuildOptions options) =>
        SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(root)), options with { FilterKind = options.FilterKind ?? "command-handlers" });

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

    /// <summary>Gives every lending command of the fixture the writes entry its aggregate folder states.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void PatchWrites(string root)
    {
        PatchWrites(root, "copies", "register-copy", "aggregate/lending.copy");
        PatchWrites(root, "copies", "retire-copy", "aggregate/lending.copy");
        PatchWrites(root, "loans", "borrow-copy", "aggregate/lending.loan");
        PatchWrites(root, "loans", "return-copy", "aggregate/lending.loan");
        PatchWrites(root, "loans", "extend-loan", "aggregate/lending.loan");
        PatchWrites(root, "holds", "place-hold", "aggregate/lending.hold");
        PatchWrites(root, "holds", "cancel-hold", "aggregate/lending.hold");
    }

    /// <summary>Gives one lending command its writes entry right after its kind line.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="aggregateFolder">The aggregate folder holding the command.</param>
    /// <param name="useCase">The command folder and file stem.</param>
    /// <param name="aggregateId">The aggregate the command writes.</param>
    private static void PatchWrites(string root, string aggregateFolder, string useCase, string aggregateId) =>
        PatchFile(
            UseCasePath(root, aggregateFolder, useCase),
            "kind: command\n",
            $"kind: command\nwrites:\n- {aggregateId}\n");

    /// <summary>Gives extend-loan the loanId and days outputs the handler mapping tests read.</summary>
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

    /// <summary>The path of one lending use case record in a prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="aggregateFolder">The aggregate folder holding the use case.</param>
    /// <param name="useCase">The use case folder and file stem.</param>
    /// <returns>The record file path.</returns>
    private static string UseCasePath(string root, string aggregateFolder, string useCase) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", aggregateFolder, "use-cases", useCase, $"{useCase}.yaml");

    /// <summary>The path of one lending aggregate record in a prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="aggregateFolder">The aggregate folder.</param>
    /// <returns>The aggregate record file path.</returns>
    private static string AggregatePath(string root, string aggregateFolder) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", aggregateFolder, "aggregate.yaml");

    /// <summary>The module-side folder of one lending use case handler in a prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <returns>The use-case Application folder path.</returns>
    private static string HandlerFolder(string root, string segment, string stem) =>
        Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", segment, stem);

    /// <summary>The Domain folder of one lending aggregate in a prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <returns>The Domain folder path.</returns>
    private static string DomainFolder(string root, string segment) =>
        Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", segment);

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

    /// <summary>Writes one hand-written C# file for a scenario, creating its folder.</summary>
    /// <param name="folder">The folder holding the file.</param>
    /// <param name="fileName">The file name.</param>
    /// <param name="text">The file text.</param>
    private static void WriteCode(string folder, string fileName, string text)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, fileName), text);
    }

    /// <summary>A hand-written result type whose constructors take a different number of arguments than the mapped outputs shape-refuses the handler with a warning and a shape-refused audit entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written result constructor arity mismatch shape-refuses the handler")]
    public void HandWrittenResultArityMismatchShapeRefusesHandler()
    {
        using var temp = Prepare();
        WriteCode(
            Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Outputs"),
            "ExtendLoanCommandResult.cs",
            "namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;\n\npublic sealed record ExtendLoanCommandResult(LoanId LoanId);\n");

        var sink = new List<SyncPlan.SyncAuditEntry>();
        var plan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.Empty(plan.Errors);
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.Contains(
            plan.Warnings,
            warning => warning.Contains("use-case/lending.extend-loan", StringComparison.Ordinal)
                && warning.Contains("ExtendLoanCommandResult", StringComparison.Ordinal)
                && warning.Contains("no accessible constructor", StringComparison.Ordinal));
        Assert.Contains(
            sink,
            entry => string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
                && string.Equals(entry.Status, "shape-refused", StringComparison.Ordinal));
    }

    /// <summary>A nullable loader identity on a hand-written command unwraps through Value so the repository load compiles against a non-nullable identity parameter.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Nullable loader identity unwraps through Value in the load call")]
    public void NullableLoaderIdentityUnwrapsInLoadCall()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "identifies: aggregate/lending.loan\n  required: true\n  origin: caller",
            "identifies: aggregate/lending.loan\n  required: false\n  origin: caller");

        var inputsFolder = Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Inputs");
        File.Delete(Path.Combine(inputsFolder, "ExtendLoanCommand.generated.cs"));
        WriteCode(
            inputsFolder,
            "ExtendLoanCommand.cs",
            "using Library.Lending.Domain.Loans.Identifiers;\n\nnamespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;\n\npublic sealed record ExtendLoanCommand(LoanId? LoanId, int Days);\n");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("GetByIdAsync(command.LoanId.Value, cancellationToken)", text);
    }

    /// <summary>An aggregate declared on disk without the resolved act shape-refuses the handler instead of emitting a call to a missing Domain method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Missing Domain act on a declared aggregate shape-refuses the handler")]
    public void MissingDomainActShapeRefusesHandler()
    {
        using var temp = Prepare();
        WriteCode(
            DomainFolder(temp.Path, "Loans"),
            "Loan.cs",
            "namespace Library.Lending.Domain.Loans;\n\npublic sealed partial class Loan\n{\n    public Guid Id { get; init; }\n}\n");

        var sink = new List<SyncPlan.SyncAuditEntry>();
        var plan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.Empty(plan.Errors);
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.Contains(
            plan.Warnings,
            warning => warning.Contains("use-case/lending.extend-loan", StringComparison.Ordinal)
                && warning.Contains("declares no", StringComparison.Ordinal));
        Assert.Contains(
            sink,
            entry => string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
                && string.Equals(entry.Status, "shape-refused", StringComparison.Ordinal));
    }

    /// <summary>An instance command loads its aggregate, calls the act with the non-loader inputs, stages the store, and maps loanId and days.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Instance command generates a load act store handler with mapped result")]
    public void InstanceCommandGeneratesLoadActStoreHandler()
    {
        using var temp = Prepare();
        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("internal sealed class ExtendLoanCommandHandler : ICommandHandler<ExtendLoanCommand, ExtendLoanCommandResult>", text);
        Assert.Contains("private readonly ILoanRepository _loanRepository;", text);
        Assert.Contains("public ExtendLoanCommandHandler(ILoanRepository loanRepository)", text);
        Assert.Contains("var loan = await _loanRepository.GetByIdAsync(command.LoanId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.Contains("_loanRepository.Store(loan);", text);
        Assert.Contains("return new ExtendLoanCommandResult(loan.Id, command.Days);", text);
        Assert.DoesNotContain("OnAfterAct", text);
        Assert.DoesNotContain("partial void", text);
        Assert.DoesNotContain("ConfigureAudit", text);
        Assert.DoesNotContain("IAuditScope", text);
        Assert.DoesNotContain("LiteBus.Auditing.Abstractions", text);
        Assert.DoesNotContain("partial Task", text);
        Assert.DoesNotContain("BeforeActAsync", text);
        Assert.DoesNotContain("AfterActAsync", text);
        Assert.DoesNotContain("if (loan.ExtendLoan", text);
    }

    /// <summary>A creation command creates through the static factory instead of loading, then stages the store.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Creation command generates a factory handler without a load")]
    public void CreationCommandGeneratesFactoryHandler()
    {
        using var temp = Prepare();
        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "RegisterCopyCommandHandler.generated.cs");

        Assert.Contains("var copy = Copy.RegisterCopy(command.CopyId, command.Shelf);", text);
        Assert.DoesNotContain("GetByIdAsync", text);
        Assert.Contains("_copyRepository.Store(copy);", text);
        Assert.Contains("return new RegisterCopyCommandResult(copy.Id);", text);
    }

    /// <summary>An output naming a typed aggregate data field maps from the loaded aggregate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Output matching typed aggregate data maps from the aggregate")]
    public void OutputMatchingAggregateDataMapsFromAggregate()
    {
        using var temp = Prepare();
        var aggregatePath = AggregatePath(temp.Path, "loans");
        File.AppendAllText(aggregatePath, "data:\n- name: daysRemaining\n  meaning: The days left on the loan.\n  type: integer\n  required: true\n");
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:",
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\n- name: daysRemaining\n  meaning: The days left after the extension.\n  type: integer\n  required: true\ninputs:");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("return new ExtendLoanCommandResult(loan.Id, command.Days, loan.DaysRemaining);", text);
    }

    /// <summary>An explicit empty outputs array emits a parameterless result construction.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Explicit empty outputs emits parameterless result construction")]
    public void ExplicitEmptyOutputsEmitsParameterlessResult()
    {
        using var temp = Prepare(extendOutputs: false);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "inputs:\n",
            "outputs: []\ninputs:\n");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("return new ExtendLoanCommandResult();", text);
        Assert.DoesNotContain("ExtendLoanCommandResult(loan.Id)", text);
    }

    /// <summary>A hand-written parameterless result file emits a parameterless result construction and compiles clean.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written empty result type emits parameterless result construction")]
    public void HandWrittenEmptyResultEmitsParameterlessResult()
    {
        using var temp = Prepare(extendOutputs: false);
        WriteCode(
            Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Outputs"),
            "ExtendLoanCommandResult.cs",
            "namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;\n\npublic sealed record ExtendLoanCommandResult;\n");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("return new ExtendLoanCommandResult();", text);
        var stubsWithEmptyResult = HandlerStubs.Replace(
            "public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);",
            "public sealed record ExtendLoanCommandResult;",
            StringComparison.Ordinal);
        AssertCompilesClean(stubsWithEmptyResult, text);
    }

    /// <summary>Many result fields use the positional construction when no record style is stated, matching the explicit-constructor sealed class the messages renderer generates.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Many result fields use the positional construction when no record style is stated")]
    public void ManyResultFieldsUsePositionalStyleWhenUnset()
    {
        using var temp = Prepare();
        var notes = "";
        var noteOutputs = "";

        for (var index = 1; index <= 6; index++)
        {
            notes += $"- name: note{index}\n  meaning: Note {index}.\n  type: text\n  required: true\n  origin: caller\n  classification: internal\n";
            noteOutputs += $"- name: note{index}\n  meaning: Note {index}.\n  type: text\n  required: true\n";
        }

        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "inputs:\n", noteOutputs + "inputs:\n");
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "idempotency:", notes + "idempotency:");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("return new ExtendLoanCommandResult(loan.Id, command.Days, command.Note1, command.Note2, command.Note3, command.Note4, command.Note5, command.Note6);", text);
        Assert.DoesNotContain("new ExtendLoanCommandResult {", text);
    }

    /// <summary>A two-field result uses the automatic positional style: v7 derives no record-style target option.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Two-field result uses the automatic positional style")]
    public void TwoFieldResultUsesPositionalStyle()
    {
        using var temp = Prepare();

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("return new ExtendLoanCommandResult(loan.Id, command.Days);", text);
    }

    /// <summary>Every command handler injects <c>TimeProvider</c> and passes its UTC timestamp expression to a handledAt act argument.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Command handler injects TimeProvider for a handledAt act argument")]
    public void CommandHandlerInjectsTimeProviderClock()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: handledAt\n  meaning: The instant the extension is handled.\n  type: date-time\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("private readonly TimeProvider _timeProvider;", text);
        Assert.Contains("loan.Extend(command.Days, _timeProvider.GetUtcNow());", text);
        Assert.DoesNotContain("command.HandledAt", text);
    }

    /// <summary>An act returning bool stages the aggregate only inside the act result branch.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Bool act stages the aggregate only when the act reports a change")]
    public void BoolActStagesConditionally()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public bool ExtendLoan(int days) => days > 0;
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("if (loan.ExtendLoan(command.Days))", text);
        Assert.Contains("_loanRepository.Store(loan);", text);
    }

    /// <summary>A composite repository loader binds its leading tenant parameter ahead of the aggregate identity.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Composite tenant key binds ahead of the aggregate identity")]
    public void CompositeTenantKeyBindsAheadOfIdentity()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan> GetByIdAsync(Guid tenantId, LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: tenantId\n  meaning: The tenant owning the loan.\n  type: id\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("var loan = await _loanRepository.GetByIdAsync(command.TenantId, command.LoanId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.DoesNotContain("command.TenantId);", text);
    }

    /// <summary>All composite loader inputs (such as workspace and branch identifiers) are excluded from the domain act arguments.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "All composite loader inputs are excluded from domain act arguments")]
    public void AllCompositeLoaderInputsExcludedFromActArguments()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(Guid workspaceId, Guid branchId, LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: workspaceId\n  meaning: The workspace owning the loan.\n  type: id\n  required: true\n  origin: caller\n  classification: internal\n- name: branchId\n  meaning: The branch owning the loan.\n  type: id\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("var loan = await _loanRepository.FindByIdAsync(command.WorkspaceId, command.BranchId, command.LoanId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.DoesNotContain("command.WorkspaceId);", text);
        Assert.DoesNotContain("command.BranchId);", text);
    }

    /// <summary>A composite loader parameter with no matching command input refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unbound composite loader parameter refuses generation")]
    public void UnboundCompositeParameterRefuses()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan> GetByIdAsync(Guid workspaceId, LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);

        var plan = BuildPlan(temp.Path);

        Assert.Contains(plan.Errors, error => error.Contains("extend-loan", StringComparison.Ordinal) && error.Contains("composite", StringComparison.Ordinal));
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
    }

    /// <summary>A removal verb command stages a removal instead of a store.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Removal command stages a removal instead of a store")]
    public void RemovalCommandStagesRemoval()
    {
        using var temp = Prepare();
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "use-cases", "remove-copy");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "remove-copy.yaml"), """
            type: use-case
            id: use-case/lending.remove-copy
            title: Remove copy
            kind: command
            writes:
            - aggregate/lending.copy
            access:
              grant: permission/manage-copies
              tenant: own
            via:
            - entry-point/library-app
            http:
              method: DELETE
              route: /api/lending/copies/{copyId}
            inputs:
            - name: copyId
              meaning: The copy to remove.
              type: id
              identifies: aggregate/lending.copy
              required: true
              origin: caller
              classification: internal
            idempotency:
              mode: none
              reason: Removing an unknown copy is refused.
            audit:
              exemptBecause: Removal is covered by its aggregate lifecycle.
            steps:
            - statement: The librarian removes the copy.
            results:
            - id: result/remove-copy.removed
              title: Removed
              outcome: success
              meaning: The copy is removed.
            """);
        WriteCode(
            Path.Combine(HandlerFolder(temp.Path, "Copies", "RemoveCopy"), "Inputs"),
            "RemoveCopyCommand.cs",
            "namespace Library.Lending.Application.UseCases.Copies.RemoveCopy.Inputs;\n\npublic sealed record RemoveCopyCommand();\n");

        var text = GeneratedText(BuildPlan(temp.Path), "RemoveCopyCommandHandler.generated.cs");

        Assert.Contains("var copy = await _copyRepository.GetByIdAsync(command.CopyId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("_copyRepository.Remove(copy);", text);
        Assert.DoesNotContain("_copyRepository.Store(copy);", text);
    }

    /// <summary>A stateless aggregate with no transitions creates through the factory when the command loads nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Stateless aggregate falls back to factory creation")]
    public void StatelessAggregateFallsBackToCreation()
    {
        using var temp = Prepare();
        File.WriteAllText(AggregatePath(temp.Path, "copies"), "type: aggregate\nid: aggregate/lending.copy\ntitle: Copy\n");
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "use-cases", "catalog-copy");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "catalog-copy.yaml"), """
            type: use-case
            id: use-case/lending.catalog-copy
            title: Catalog copy
            kind: command
            writes:
            - aggregate/lending.copy
            access:
              grant: permission/manage-copies
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: shelf
              meaning: The home shelf where the copy belongs.
              type: text
              required: true
              origin: caller
              classification: internal
            outputs:
            - name: copyId
              meaning: The catalogued copy.
              type: id
              identifies: aggregate/lending.copy
              required: true
            idempotency:
              mode: none
              reason: Each call catalogues its own copy.
            audit:
              exemptBecause: Cataloguing is covered by its aggregate lifecycle.
            steps:
            - statement: The librarian catalogues the copy.
            results:
            - id: result/catalog-copy.catalogued
              title: Catalogued
              outcome: success
              meaning: The copy is catalogued.
            """);
        WriteCode(
            Path.Combine(HandlerFolder(temp.Path, "Copies", "CatalogCopy"), "Inputs"),
            "CatalogCopyCommand.cs",
            "namespace Library.Lending.Application.UseCases.Copies.CatalogCopy.Inputs;\n\npublic sealed record CatalogCopyCommand(string Shelf);\n");

        File.Delete(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Copies", "Copy.generated.cs"));

        var text = GeneratedText(BuildPlan(temp.Path), "CatalogCopyCommandHandler.generated.cs");

        Assert.Contains("var copy = Copy.CatalogCopy(command.Shelf);", text);
        Assert.DoesNotContain("GetByIdAsync", text);
    }

    /// <summary>An aggregate named with a C# reserved keyword renders its handler local variable escaped and compiles clean.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Aggregate named with a reserved keyword renders an escaped local variable")]
    public void AggregateNamedWithReservedKeywordRendersEscapedLocalVariable()
    {
        using var temp = Prepare();
        var aggregateFolder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "events");
        Directory.CreateDirectory(aggregateFolder);
        File.WriteAllText(Path.Combine(aggregateFolder, "aggregate.yaml"), "type: aggregate\nid: aggregate/lending.event\ntitle: Event\n");
        var folder = Path.Combine(aggregateFolder, "use-cases", "cancel-event");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "cancel-event.yaml"), """
            type: use-case
            id: use-case/lending.cancel-event
            title: Cancel event
            kind: command
            writes:
            - aggregate/lending.event
            access:
              grant: permission/manage-copies
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: eventId
              meaning: The event to cancel.
              type: id
              identifies: aggregate/lending.event
              required: true
              origin: caller
              classification: internal
            outputs:
            - name: eventId
              meaning: The cancelled event.
              type: id
              identifies: aggregate/lending.event
              required: true
            idempotency:
              mode: none
              reason: Cancelling an already cancelled event is refused.
            audit:
              exemptBecause: Cancellation is covered by its aggregate lifecycle.
            steps:
            - statement: The librarian cancels the event.
            results:
            - id: result/cancel-event.cancelled
              title: Cancelled
              outcome: success
              meaning: The event is cancelled.
            """);
        WriteCode(DomainFolder(temp.Path, "Events"), "Event.cs", """
            namespace Library.Lending.Domain.Events;

            internal sealed class Event
            {
                public EventId Id { get; } = default;

                public void Cancel()
                {
                }
            }
            """);
        WriteCode(DomainFolder(temp.Path, "Events"), "IEventRepository.cs", """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Events;

            internal interface IEventRepository
            {
                Task<Event> GetByIdAsync(EventId id, CancellationToken cancellationToken);

                void Store(Event item);
            }
            """);
        WriteCode(
            Path.Combine(HandlerFolder(temp.Path, "Events", "CancelEvent"), "Inputs"),
            "CancelEventCommand.cs",
            """
            using Library.Lending.Domain.Events;

            namespace Library.Lending.Application.UseCases.Events.CancelEvent.Inputs;

            public sealed record CancelEventCommand(EventId EventId);
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "CancelEventCommandHandler.generated.cs");

        Assert.Contains("private readonly IEventRepository _eventRepository;", text);
        Assert.Contains("public CancelEventCommandHandler(IEventRepository eventRepository)", text);
        Assert.Contains("var @event = await _eventRepository.GetByIdAsync(command.EventId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("@event.Cancel();", text);
        Assert.Contains("_eventRepository.Store(@event);", text);
        Assert.Contains("return new CancelEventCommandResult(@event.Id);", text);
        Assert.DoesNotContain("var event =", text);

        const string eventStubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace Library.Lending.Domain.Events
            {
                public readonly record struct EventId(Guid Value);

                public interface IEventRepository
                {
                    Task<Event> GetByIdAsync(EventId id, CancellationToken cancellationToken);

                    void Store(Event item);
                }

                public sealed class Event
                {
                    public EventId Id { get; } = default;

                    public void Cancel()
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Events.CancelEvent.Outputs
            {
                using Library.Lending.Domain.Events;

                public sealed record CancelEventCommandResult(EventId EventId);
            }

            namespace Library.Lending.Application.UseCases.Events.CancelEvent.Inputs
            {
                using Library.Lending.Domain.Events;
                using Library.Lending.Application.UseCases.Events.CancelEvent.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record CancelEventCommand(EventId EventId) : ICommand<CancelEventCommandResult>;
            }
            """;
        AssertCompilesClean(eventStubs, text);
    }

    /// <summary>A hand-written non-partial handler file silently suppresses generation with no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Non-partial hand-written handler silently suppresses generation")]
    public void NonPartialHandlerSuppressesGeneration()
    {
        using var temp = Prepare();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed class ExtendLoanCommandHandler
            {
                public Task<ExtendLoanCommandResult> HandleAsync(object command, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var plan = BuildPlan(temp.Path);

        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.DoesNotContain(plan.Errors, error => error.Contains("extend-loan", StringComparison.Ordinal));
    }

    /// <summary>A partial companion defining HandleAsync silently suppresses generation with no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Partial companion defining HandleAsync silently suppresses generation")]
    public void PartialHandleAsyncSuppressesGeneration()
    {
        using var temp = Prepare();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed partial class ExtendLoanCommandHandler
            {
                public Task<ExtendLoanCommandResult> HandleAsync(ExtendLoanCommand command, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var plan = BuildPlan(temp.Path);

        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.DoesNotContain(plan.Errors, error => error.Contains("extend-loan", StringComparison.Ordinal));
    }

    /// <summary>Any type in the use-case subtree implementing the command handler contract silently suppresses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Subtree handler implementation silently suppresses generation")]
    public void ImplementingTypeSuppressesGeneration()
    {
        using var temp = Prepare();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "CustomExtendLoanHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Commands.Abstractions;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed class CustomExtendLoanHandler : ICommandHandler<ExtendLoanCommand, ExtendLoanCommandResult>
            {
                public Task<ExtendLoanCommandResult> HandleAsync(ExtendLoanCommand command, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var plan = BuildPlan(temp.Path);

        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.DoesNotContain(plan.Errors, error => error.Contains("extend-loan", StringComparison.Ordinal));
    }

    /// <summary>A qualified ICommandHandler implementation in the use-case subtree silently suppresses generation with no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Qualified subtree handler implementation silently suppresses generation")]
    public void QualifiedImplementingTypeSuppressesGeneration()
    {
        using var temp = Prepare();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "CustomExtendLoanHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed class CustomExtendLoanHandler : LiteBus.Commands.Abstractions.ICommandHandler<ExtendLoanCommand, ExtendLoanCommandResult>
            {
                public Task<ExtendLoanCommandResult> HandleAsync(ExtendLoanCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new ExtendLoanCommandResult(command.LoanId, command.Days));
            }
            """);

        var plan = BuildPlan(temp.Path);

        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.DoesNotContain(plan.Errors, error => error.Contains("extend-loan", StringComparison.Ordinal));
    }

    /// <summary>A repository exposing only FindByIdAsync emits a null guard after loading the aggregate.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "FindByIdAsync loader emits a null guard")]
    public void FindByIdAsyncEmitsNullGuard()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("var loan = await _loanRepository.FindByIdAsync(command.LoanId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("if (loan is null)", text);
        Assert.Contains("throw new InvalidOperationException(\"The loan was not found.\");", text);
    }

    /// <summary>When both single-key and tenant-scoped GetByIdAsync overloads exist, tenantId input binds the tenant-scoped overload.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Composite overload is preferred when tenant input is present and falls back cleanly otherwise")]
    public void CompositeOverloadPreferredWhenTenantInputPresent()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken);

                Task<Loan> GetByIdAsync(Guid tenantId, LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);

        var plainText = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");
        Assert.Contains("await _loanRepository.GetByIdAsync(command.LoanId, cancellationToken).ConfigureAwait(false);", plainText);

        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: tenantId\n  meaning: The tenant owning the loan.\n  type: id\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");

        var compositeText = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");
        Assert.Contains("await _loanRepository.GetByIdAsync(command.TenantId, command.LoanId, cancellationToken).ConfigureAwait(false);", compositeText);
        Assert.Contains("loan.Extend(command.Days);", compositeText);
    }

    /// <summary>A Domain aggregate act declaring a timestamp parameter binds <c>TimeProvider</c> even when the command omits that input.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Domain act clock parameter binds TimeProvider")]
    public void DomainActClockParameterBindsClock()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            using System;

            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, DateTimeOffset handledAt)
                {
                }
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("private readonly TimeProvider _timeProvider;", text);
        Assert.Contains("loan.ExtendLoan(command.Days, _timeProvider.GetUtcNow());", text);
    }

    /// <summary>An output matching an aggregate data field name with a different type refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Mismatched aggregate data type refuses generation")]
    public void MismatchedAggregateDataTypeRefuses()
    {
        using var temp = Prepare();
        File.AppendAllText(
            AggregatePath(temp.Path, "loans"),
            "data:\n- name: daysRemaining\n  meaning: Text description.\n  type: text\n  required: true\n");
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:",
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\n- name: daysRemaining\n  meaning: Days remaining as integer.\n  type: integer\n  required: true\ninputs:");

        AssertRefused(BuildPlan(temp.Path), "outside the closed result mapping");
    }

    /// <summary>An output identifying another module's aggregate of the same short name is not mapped to the local aggregate Id.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Cross-module aggregate identity output outside closed mapping refuses")]
    public void CrossModuleIdentifiesOutputRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:",
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\n- name: billingLoanId\n  meaning: Billing loan reference.\n  type: id\n  identifies: aggregate/billing.loan\n  required: true\ninputs:");

        AssertRefused(BuildPlan(temp.Path), "outside the closed result mapping");
    }

    /// <summary>A module-level command without a parent aggregate is silently skipped without errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Module-level command without an aggregate parent skips silently")]
    public void ModuleLevelCommandSkipsSilently()
    {
        using var temp = Prepare();
        var folder = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "use-cases", "reconcile-lending");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "reconcile-lending.yaml"), """
            type: use-case
            id: use-case/lending.reconcile-lending
            title: Reconcile lending
            kind: command
            access:
              grant: permission/manage-copies
              tenant: own
            via:
            - entry-point/library-app
            idempotency:
              mode: none
              reason: Idempotent reconciliation run.
            audit:
              exemptBecause: Internal operational command.
            steps:
            - statement: The librarian reconciles lending state.
            results:
            - id: result/reconcile-lending.done
              title: Done
              outcome: success
              meaning: Reconciliation finished.
            """);

        var plan = BuildPlan(temp.Path);

        Assert.True(NoFile(plan, "ReconcileLendingCommandHandler.generated.cs"));
        Assert.DoesNotContain(plan.Errors, error => error.Contains("reconcile-lending", StringComparison.Ordinal));
    }

    /// <summary>The hand-written custom handler source the custom handler tests share: it owns its constructor with extra dependencies and its <c>HandleAsync</c> implementation.</summary>
    private const string CompanionSource = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using LiteBus.Commands.Abstractions;
        using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
        using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
        using Library.Lending.Domain.Loans;

        namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

        /// <summary>Handles the extend-loan command through the extension mediator and the loan settings store.</summary>
        internal sealed class ExtendLoanCommandHandler : ICommandHandler<ExtendLoanCommand, ExtendLoanCommandResult>
        {
            private readonly ILoanRepository _loanRepository;
            private readonly ILoanExtensionMediator _mediator;
            private readonly ILoanSettingsStore _settingsStore;

            /// <summary>Initializes a new instance of the <see cref="ExtendLoanCommandHandler"/> class.</summary>
            /// <param name="loanRepository">The loan store the handler loads and stages.</param>
            /// <param name="mediator">The mediator resolving the extension days.</param>
            /// <param name="settingsStore">The settings store carrying the maximum extension days.</param>
            public ExtendLoanCommandHandler(ILoanRepository loanRepository, ILoanExtensionMediator mediator, ILoanSettingsStore settingsStore)
            {
                _loanRepository = loanRepository;
                _mediator = mediator;
                _settingsStore = settingsStore;
            }

            /// <summary>Handles the extend-loan command.</summary>
            /// <param name="command">The command to handle.</param>
            /// <param name="cancellationToken">The token to cancel the operation.</param>
            /// <returns>The command result.</returns>
            public async Task<ExtendLoanCommandResult> HandleAsync(ExtendLoanCommand command, CancellationToken cancellationToken)
            {
                ArgumentNullException.ThrowIfNull(command);
                var maximumDays = await _settingsStore.GetMaximumDaysAsync(cancellationToken).ConfigureAwait(false);

                if (command.Days > maximumDays)
                {
                    throw new InvalidOperationException("The extension exceeds the configured maximum days.");
                }

                var loan = await _loanRepository.GetByIdAsync(command.LoanId, cancellationToken).ConfigureAwait(false);
                var days = await _mediator.GetExtensionDaysAsync(command.Days, cancellationToken).ConfigureAwait(false);
                loan.Extend(days);
                _loanRepository.Store(loan);

                return new ExtendLoanCommandResult(loan.Id, command.Days);
            }
        }
        """;

    /// <summary>Gives extend-loan the <c>customHandler: true</c> opt-in so generation emits no handler file and the hand-written handler owns its constructor and <c>HandleAsync</c>.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void PatchCustomHandler(string root) =>
        PatchFile(
            UseCasePath(root, "loans", "extend-loan"),
            "kind: command\n",
            "kind: command\ncustomHandler: true\n");

    /// <summary>With <c>customHandler: true</c> and a hand-written handler injecting extra dependencies, generation emits no handler file and no suppressed audit entry, even under suppression bypass, while a standard sibling command stays sealed generated code.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Custom handler with extra dependencies owns its constructor and HandleAsync without a suppressed finding")]
    public void CustomHandlerWithExtraDependenciesOwnsConstructorAndHandleAsync()
    {
        using var temp = Prepare();
        PatchCustomHandler(temp.Path);
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", CompanionSource);
        var sink = new List<SyncPlan.SyncAuditEntry>();

        var plan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.Empty(plan.Errors);
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.DoesNotContain(sink, entry =>
            string.Equals(entry.Kind, "command-handlers", StringComparison.Ordinal)
            && string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
            && string.Equals(entry.Status, "suppressed", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs")), "hand-written custom handler kept");

        var bypassPlan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(BypassSuppression: true));
        Assert.True(NoFile(bypassPlan, "ExtendLoanCommandHandler.generated.cs"));

        var sibling = GeneratedText(plan, "RegisterCopyCommandHandler.generated.cs");
        Assert.Contains("internal sealed class RegisterCopyCommandHandler", sibling);
        Assert.DoesNotContain("partial class", sibling);
        Assert.DoesNotContain("partial Task", sibling);
    }

    /// <summary>Without <c>customHandler: true</c> a hand-written full handler suppresses generation and records a suppressed audit entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written full handler without customHandler suppresses generation")]
    public void HandWrittenFullHandlerWithoutOptInSuppressesGeneration()
    {
        using var temp = Prepare();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", CompanionSource);
        var sink = new List<SyncPlan.SyncAuditEntry>();

        var plan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.Contains(sink, entry =>
            string.Equals(entry.Kind, "command-handlers", StringComparison.Ordinal)
            && string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
            && string.Equals(entry.Status, "suppressed", StringComparison.Ordinal));
    }

    /// <summary>Asserts one non-blocking Tier A/B shape-gate skip: a warning for extend-loan, empty errors, and no generated handler file.</summary>
    /// <param name="plan">The rendered sync plan.</param>
    /// <param name="fragment">The distinguishing warning fragment.</param>
    private static void AssertTierGateSkipped(SyncPlan.Plan plan, string fragment)
    {
        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Warnings, warning =>
            warning.Contains("use-case/lending.extend-loan", StringComparison.Ordinal)
            && warning.Contains(fragment, StringComparison.Ordinal));
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
    }

    /// <summary>Asserts one refusal: an actionable error for extend-loan and no generated handler file.</summary>
    /// <param name="plan">The rendered sync plan.</param>
    /// <param name="fragment">The distinguishing error fragment.</param>
    private static void AssertRefused(SyncPlan.Plan plan, string fragment)
    {
        Assert.Contains(plan.Errors, error =>
            error.Contains("use-case/lending.extend-loan", StringComparison.Ordinal)
            && error.Contains(fragment, StringComparison.Ordinal));
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
    }

    /// <summary>A command writing another aggregate than the one holding it skips as a non-blocking warning without failing sync.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Writes mismatch skips with warning and zero errors")]
    public void WritesMismatchRefuses()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.copy\naccess:");

        AssertTierGateSkipped(BuildPlan(temp.Path), "writes");
    }

    /// <summary>A command reading another aggregate skips as a non-blocking warning without failing sync.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Non-empty reads skips with warning and zero errors")]
    public void ReadsRefuses()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nreads:\n- aggregate/lending.copy\naccess:");

        AssertTierGateSkipped(BuildPlan(temp.Path), "reads");
    }

    /// <summary>A command reading only the same aggregate it writes generates its handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Self-aggregate reads generates handler")]
    public void SelfAggregateReadsGeneratesHandler()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nreads:\n- aggregate/lending.loan\naccess:");

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("loan.Extend(command.Days);", text);
    }

    /// <summary>A command declaring consistency guards generates its handler because consistency holds run ahead of the handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Consistency guards generate handler")]
    public void ConsistencyGuardsGenerate()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nconsistency:\n  guards:\n  - aggregate/lending.copy\naccess:");

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("loan.Extend(command.Days);", text);
    }

    /// <summary>A command declaring an inline effect refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Inline effect refuses generation")]
    public void InlineEffectRefuses()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\neffects:\n- timing: inline\n  sends: use-case/lending.return-copy\naccess:");

        AssertRefused(BuildPlan(temp.Path), "inline effect");
    }

    /// <summary>A command declaring an inline effect with <c>customHandler: true</c> and a hand-written handler skips generation cleanly with no error and no suppressed audit entry.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Inline effect with customHandler skips generation cleanly")]
    public void InlineEffectWithCustomHandlerSkipsGenerationCleanly()
    {
        using var temp = Prepare();
        PatchCustomHandler(temp.Path);
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", CompanionSource);
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\neffects:\n- timing: inline\n  sends: use-case/lending.return-copy\naccess:");
        var sink = new List<SyncPlan.SyncAuditEntry>();

        var plan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.Empty(plan.Errors);
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.DoesNotContain(sink, entry =>
            string.Equals(entry.Kind, "command-handlers", StringComparison.Ordinal)
            && string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
            && string.Equals(entry.Status, "suppressed", StringComparison.Ordinal));
    }

    /// <summary>A per-slice generated context loader in the use-case folder binds its context to the handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Per-slice generated context loader binds the handler context")]
    public void GeneratedContextLoaderBindsHandlerContext()
    {
        using var temp = Prepare();
        WriteCode(
            HandlerFolder(temp.Path, "Loans", "ExtendLoan"),
            "ExtendLoanContextLoader.generated.cs",
            """
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed record ExtendLoanContext(string Shelf);

            internal sealed class ExtendLoanContextLoader : IMessageContextLoader<ExtendLoanCommand, ExtendLoanContext>
            {
            }
            """);
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, ExtendLoanContext context)
                {
                }
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("private readonly IMessageContext<ExtendLoanContext> _context;", text);
        Assert.Contains("loan.ExtendLoan(command.Days, _context.Value);", text);
    }

    /// <summary>A context loader under Application/Contexts is ignored because v7 binds only per-slice loaders in the use-case folder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Application Contexts loader is ignored")]
    public void ContextsFolderLoaderIsIgnored()
    {
        using var temp = Prepare();
        WriteCode(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Contexts"),
            "ExtendLoanContextLoader.cs",
            """
            namespace Library.Lending.Application.Contexts;

            internal sealed record ExtendLoanContext(string Shelf);

            internal sealed class ExtendLoanContextLoader : ICommandContextLoader<ExtendLoanCommand, ExtendLoanContext>
            {
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain("IMessageContext<ExtendLoanContext>", text);
        Assert.Contains("loan.Extend(command.Days);", text);
    }

    /// <summary>Derived inputs such as pipeline, idempotency, or tenant fields are skipped when building domain act arguments.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Derived inputs are skipped from domain act arguments")]
    public void DerivedInputsAreSkippedFromDomainAct()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: derivedTenantId\n  meaning: The tenant resolved by the pipeline.\n  type: id\n  required: true\n  origin: derived\n  classification: internal\n- name: idempotencyToken\n  meaning: The derived idempotency token.\n  type: text\n  required: true\n  origin: derived\n  classification: internal\nidempotency:");

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.DoesNotContain("DerivedTenantId", text);
        Assert.DoesNotContain("IdempotencyToken", text);
    }

    /// <summary>A row-list input passed to the act refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Row-list act input refuses generation")]
    public void RowListActInputRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: segments\n  meaning: The extension segments.\n  type: list\n  required: true\n  origin: caller\n  items:\n    fields:\n    - name: label\n      meaning: The segment label.\n      type: text\nidempotency:");

        AssertRefused(BuildPlan(temp.Path), "row list");
    }

    /// <summary>An object input passed to the act refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Object act input refuses generation")]
    public void ObjectActInputRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: note\n  meaning: The extension note.\n  type: object\n  required: true\n  origin: caller\n  fields:\n  - name: text\n    meaning: The note text.\n    type: text\nidempotency:");

        AssertRefused(BuildPlan(temp.Path), "object");
    }

    /// <summary>A file input passed to the act refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "File act input refuses generation")]
    public void FileActInputRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: attachment\n  meaning: The extension attachment.\n  type: file\n  required: true\n  origin: caller\nidempotency:");

        AssertRefused(BuildPlan(temp.Path), "file");
    }

    /// <summary>An output outside the closed mapping table refuses generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unmapped output refuses generation")]
    public void UnmappedOutputRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:",
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\n- name: mysteryCount\n  meaning: A count nothing maps.\n  type: integer\n  required: true\ninputs:");

        AssertRefused(BuildPlan(temp.Path), "outside the closed result mapping");
    }

    /// <summary>A hand-written message parser in the use-case subtree injects IParsedMessage and generates the handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written parser injects IParsedMessage and generates handler")]
    public void ParserGenerates()
    {
        using var temp = Prepare();
        var inputsFolder = Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Inputs");
        WriteCode(inputsFolder, "ExtendLoanCommandParser.cs", """
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;

            internal sealed record ExtendLoanParsed;

            internal sealed class ExtendLoanCommandParser : IParsedMessage<ExtendLoanCommand, ExtendLoanParsed>
            {
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("private readonly IParsedMessage<ExtendLoanParsed> _parsed;", text);
        Assert.Contains("loan.Extend(command.Days);", text);
    }

    /// <summary>Two inputs identifying the written aggregate refuse generation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Two loader inputs refuse generation")]
    public void TwoLoadersRefuse()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: otherLoanId\n  meaning: Another loan to compare.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");

        AssertRefused(BuildPlan(temp.Path), "exactly one loader");
    }

    /// <summary>A stateful command with no input identifying the written aggregate skips as a non-blocking warning without failing sync.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Missing loader input skips with warning and zero errors")]
    public void MissingLoaderRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: loanId\n  meaning: The loan the reader extends.\n  type: id\n  identifies: aggregate/lending.loan",
            "- name: loanId\n  meaning: The loan the reader extends.\n  type: id\n  identifies: aggregate/lending.copy");

        AssertTierGateSkipped(BuildPlan(temp.Path), "names no input identifying");
    }

    /// <summary>Running litespec sync and litespec sync --check exits 0 when eligible commands fail Tier A/B shape gates and 0 files would change.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "sync --check exits 0 when shape gates skip without file drift")]
    public void SyncCheckExitsZeroWhenShapeGateSkipsAndZeroFilesDrift()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.copy\naccess:");

        var sync = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(0, sync.Status);

        var check = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(0, check.Status);
        Assert.Contains("0 files would change.", check.Stdout);
    }

    /// <summary>The default not-found exception is thrown in the null guard when the aggregate is missing; no target option overrides it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Default not-found exception is thrown when the aggregate is missing")]
    public void DefaultNotFoundExceptionIsThrownWhenAggregateMissing()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);
        WriteCode(DomainFolder(temp.Path, "Loans"), "UnknownLoanDomainException.cs", """
            using System;

            namespace Library.Shared.Errors;

            internal sealed class UnknownLoanDomainException : Exception
            {
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.DoesNotContain("UnknownLoanDomainException", text);
        Assert.Contains("throw new InvalidOperationException(\"The loan was not found.\");", text);
        Assert.DoesNotContain("IAuditScope", text);
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Shared.Errors
            {
                public sealed class UnknownLoanDomainException : Exception
                {
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void Extend(int days)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days) : ICommand<ExtendLoanCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>An onMissing noop command returns the default result built from the command instead of throwing when the aggregate is missing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "onMissing noop returns the default result when the aggregate is missing")]
    public void OnMissingNoopReturnsDefaultResultWhenAggregateMissing()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "kind: command\n", "kind: command\nonMissing: noop\n");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("if (loan is null)", text);
        Assert.Contains("return new ExtendLoanCommandResult(command.LoanId, command.Days);", text);
        Assert.DoesNotContain("was not found", text);
        Assert.DoesNotContain("throw new", text);
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void Extend(int days)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days) : ICommand<ExtendLoanCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>An input declaring role target selects the primary loaded aggregate when a second identifying input declares role actor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Role target input selects the loaded aggregate among identifying inputs")]
    public void RoleTargetSelectsLoadedAggregateAmongIdentifyingInputs()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: loanId\n  meaning: The loan the reader extends.\n  type: id\n  identifies: aggregate/lending.loan\n",
            "- name: loanId\n  meaning: The loan the reader extends.\n  type: id\n  identifies: aggregate/lending.loan\n  role: target\n");
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: actingAccountId\n  meaning: The account acting on the loan.\n  type: id\n  identifies: aggregate/lending.loan\n  required: true\n  origin: caller\n  classification: internal\n  role: actor\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, LoanId actingAccountId)
                {
                }
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("await _loanRepository.GetByIdAsync(command.LoanId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("loan.ExtendLoan(command.Days, command.ActingAccountId);", text);
        Assert.DoesNotContain("GetByIdAsync(command.ActingAccountId", text);
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void ExtendLoan(int days, LoanId actingAccountId)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days, LoanId ActingAccountId) : ICommand<ExtendLoanCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>A string input binds through FromCode when the aligned Domain act parameter is a closed-set type declaring FromCode.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "String input binds through FromCode for a closed-set act parameter")]
    public void StringInputBindsThroughFromCodeForClosedSetParameter()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: shelfCode\n  meaning: The shelf code for the extension.\n  type: text\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal readonly record struct ShelfCode(string Code)
            {
                public static ShelfCode FromCode(string code) => new(code);
            }

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, ShelfCode shelfCode)
                {
                }
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("loan.ExtendLoan(command.Days, ShelfCode.FromCode(command.ShelfCode));", text);
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public readonly record struct ShelfCode(string Code)
                {
                    public static ShelfCode FromCode(string code) => new(code);
                }

                public interface ILoanRepository
                {
                    Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void ExtendLoan(int days, ShelfCode shelfCode)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days, string ShelfCode) : ICommand<ExtendLoanCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>A string input binds directly when the aligned Domain act parameter is a plain string with no FromCode factory.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "String input binds directly when the act parameter is a plain string")]
    public void StringInputBindsDirectlyWhenActParameterIsString()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: shelfCode\n  meaning: The shelf code for the extension.\n  type: text\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, string shelfCode)
                {
                }
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("loan.ExtendLoan(command.Days, command.ShelfCode);", text);
        Assert.DoesNotContain("FromCode", text);
    }

    /// <summary>A string input binds through Parse when the Domain act parameter is a value type declaring a single-string Parse factory in another namespace, and the handler imports that namespace without injecting an audit scope.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "String input binds through Parse and imports the value type namespace")]
    public void StringInputBindsThroughParseAndImportsValueNamespace()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: shelfCode\n  meaning: The shelf code for the extension.\n  type: text\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Loans"), "ShelfCode.cs", """
            namespace Library.Lending.Domain.Shared;

            internal readonly record struct ShelfCode(string Code)
            {
                public static ShelfCode Parse(string code) => new(code);
            }
            """);
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            using Library.Lending.Domain.Shared;

            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, ShelfCode shelfCode)
                {
                }
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("using Library.Lending.Domain.Shared;", text);
        Assert.Contains("loan.ExtendLoan(command.Days, ShelfCode.Parse(command.ShelfCode));", text);
        Assert.DoesNotContain("FromCode", text);
        Assert.DoesNotContain("IAuditScope", text);
        Assert.DoesNotContain("ConfigureAudit", text);
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace Library.Lending.Domain.Shared
            {
                public readonly record struct ShelfCode(string Code)
                {
                    public static ShelfCode Parse(string code) => new(code);
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                using Library.Lending.Domain.Shared;

                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void ExtendLoan(int days, ShelfCode shelfCode)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days, string ShelfCode) : ICommand<ExtendLoanCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>A hand-written partial handler wrapping a Domain act whose string input has no single-string value factory shape-refuses generation instead of emitting a raw string argument or a placeholder.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unmappable string act argument shape-refuses generation")]
    public void UnmappableStringActArgumentShapeRefuses()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: shelfCode\n  meaning: The shelf code for the extension.\n  type: text\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal readonly record struct ShelfCode(string Code);

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExtendLoan(int days, ShelfCode shelfCode)
                {
                }
            }
            """);
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", """
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed partial class ExtendLoanCommandHandler
            {
            }
            """);
        var sink = new List<SyncPlan.SyncAuditEntry>();

        var plan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.Empty(plan.Errors);
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.All(plan.Files, file => Assert.DoesNotContain("IAuditScope", file.Content));
        Assert.Contains(plan.Warnings, warning =>
            warning.Contains("use-case/lending.extend-loan", StringComparison.Ordinal)
            && warning.Contains("no single-string factory", StringComparison.Ordinal));
        Assert.Contains(sink, entry =>
            string.Equals(entry.Kind, "command-handlers", StringComparison.Ordinal)
            && string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
            && string.Equals(entry.Status, "shape-refused", StringComparison.Ordinal)
            && string.Equals(entry.Trigger, "shape-gate", StringComparison.Ordinal));
    }

    /// <summary>A single read-only guard aggregate is loaded through its repository and verified before the act.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Read-only guard aggregate loads and verifies before the act")]
    public void ReadOnlyGuardLoadsAndVerifiesBeforeAct()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nreads:\n- aggregate/lending.copy\naccess:");
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: copyId\n  meaning: The copy the guard checks.\n  type: id\n  identifies: aggregate/lending.copy\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Copies"), "Copy.cs", """
            namespace Library.Lending.Domain.Copies;

            internal sealed class Copy
            {
                public CopyId Id { get; } = default;

                public void RequireWorkspace(CopyId copyId)
                {
                }
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("private readonly ICopyRepository _copyRepository;", text);
        Assert.Contains("var copy = await _copyRepository.GetByIdAsync(command.CopyId, cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("copy.RequireWorkspace(command.CopyId);", text);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.True(text.IndexOf("copy.RequireWorkspace", StringComparison.Ordinal) < text.IndexOf("loan.Extend", StringComparison.Ordinal));
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void Extend(int days)
                    {
                    }
                }
            }

            namespace Library.Lending.Domain.Copies
            {
                public readonly record struct CopyId(Guid Value);

                public interface ICopyRepository
                {
                    Task<Copy> GetByIdAsync(CopyId id, CancellationToken cancellationToken);

                    void Store(Copy copy);
                }

                public sealed class Copy
                {
                    public CopyId Id { get; } = default;

                    public void RequireWorkspace(CopyId copyId)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Copies;
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days, CopyId CopyId) : ICommand<ExtendLoanCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>A read-only guard aggregate without a Require verification method skips generation as a non-blocking warning.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Read-only guard without a verification method skips with warning and zero errors")]
    public void ReadOnlyGuardWithoutVerificationMethodSkips()
    {
        using var temp = Prepare();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nreads:\n- aggregate/lending.copy\naccess:");
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: copyId\n  meaning: The copy the guard checks.\n  type: id\n  identifies: aggregate/lending.copy\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Copies"), "Copy.cs", """
            namespace Library.Lending.Domain.Copies;

            internal sealed class Copy
            {
                public CopyId Id { get; } = default;
            }
            """);

        AssertTierGateSkipped(BuildPlan(temp.Path), "reads");
    }

    /// <summary>Creates the expire-loans bulk command record, its hand-written command message, and its Loan act in one fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="withListLoader">Whether the loan repository declares the ListAsync list method.</param>
    private static void PrepareExpireLoans(string root, bool withListLoader)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "expire-loans");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "expire-loans.yaml"), """
            type: use-case
            id: use-case/lending.expire-loans
            title: Expire loans
            kind: command
            writes:
            - aggregate/lending.loan
            access:
              grant: permission/manage-loans
              tenant: own
            via:
            - entry-point/library-app
            inputs:
            - name: days
              meaning: The overdue days at which loans expire.
              type: integer
              required: true
              origin: caller
              classification: internal
            outputs: []
            idempotency:
              mode: none
              reason: Expiring swept loans is covered by their lifecycle.
            audit:
              exemptBecause: Expiring loans is covered by its aggregate lifecycle.
            steps:
            - statement: The librarian expires overdue loans.
            results:
            - id: result/expire-loans.expired
              title: Expired
              outcome: success
              meaning: Overdue loans are expired.
            """);
        WriteCode(
            Path.Combine(HandlerFolder(root, "Loans", "ExpireLoans"), "Inputs"),
            "ExpireLoansCommand.cs",
            "namespace Library.Lending.Application.UseCases.Loans.ExpireLoans.Inputs;\n\npublic sealed record ExpireLoansCommand(int Days);\n");
        WriteCode(DomainFolder(root, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void ExpireLoans(int days)
                {
                }
            }
            """);

        if (withListLoader)
        {
            WriteCode(DomainFolder(root, "Loans"), "ILoanRepository.cs", """
                using System.Collections.Generic;
                using System.Threading;
                using System.Threading.Tasks;

                namespace Library.Lending.Domain.Loans;

                internal interface ILoanRepository
                {
                    Task<IReadOnlyList<Loan>> ListAsync(CancellationToken cancellationToken);

                    void Store(Loan loan);
                }
                """);
        }
    }

    /// <summary>A bulk sweep command lists the written aggregate, then acts and stages each item inside one loop.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Bulk sweep command loops the repository list with act and stage")]
    public void BulkSweepLoopsRepositoryListWithActAndStage()
    {
        using var temp = Prepare();
        PrepareExpireLoans(temp.Path, withListLoader: true);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExpireLoansCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("var loans = await _loanRepository.ListAsync(cancellationToken).ConfigureAwait(false);", text);
        Assert.Contains("foreach (var loan in loans)", text);
        Assert.Contains("loan.ExpireLoans(command.Days);", text);
        Assert.Contains("_loanRepository.Store(loan);", text);
        Assert.DoesNotContain("GetByIdAsync", text);
        const string stubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<IReadOnlyList<Loan>> ListAsync(CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public void ExpireLoans(int days)
                    {
                    }
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExpireLoans.Outputs
            {
                public sealed record ExpireLoansCommandResult;
            }

            namespace Library.Lending.Application.UseCases.Loans.ExpireLoans.Inputs
            {
                using Library.Lending.Application.UseCases.Loans.ExpireLoans.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExpireLoansCommand(int Days) : ICommand<ExpireLoansCommandResult>;
            }
            """;
        AssertCompilesClean(stubs, text);
    }

    /// <summary>A bulk sweep command whose repository declares no list method skips as a non-blocking warning without failing sync.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Bulk sweep command without a list loader skips with warning and zero errors")]
    public void BulkSweepWithoutListLoaderSkips()
    {
        using var temp = Prepare();
        PrepareExpireLoans(temp.Path, withListLoader: false);

        var plan = BuildPlan(temp.Path);

        Assert.Empty(plan.Errors);
        Assert.Contains(plan.Warnings, warning =>
            warning.Contains("use-case/lending.expire-loans", StringComparison.Ordinal)
            && warning.Contains("names no input identifying", StringComparison.Ordinal));
        Assert.True(NoFile(plan, "ExpireLoansCommandHandler.generated.cs"));
    }

    /// <summary>An audit level required command does not inject the audit scope without a hand-written companion; declarative auditing handles the command.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Audit level required does not inject the audit scope without a companion")]
    public void AuditLevelRequiredDoesNotInjectScopeWithoutCompanion()
    {
        using var temp = Prepare();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "audit:\n  exemptBecause: Internal state transition covered by its aggregate lifecycle.",
            "audit:\n  level: required\n  target: loanId");

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.DoesNotContain("IAuditScope", text);
        Assert.DoesNotContain("ConfigureAudit", text);
        Assert.DoesNotContain("_auditScope", text);
        Assert.DoesNotContain("LiteBus.Auditing.Abstractions", text);
        AssertCompilesClean(HandlerStubs, text);
    }

    /// <summary>A hand-written handler records a suppressed audit entry by default and emits the generated file under bypass suppression.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Bypass suppression emits the suppressed handler and the audit sink records suppression")]
    public void BypassSuppressionEmitsSuppressedHandlerAndAuditSinkRecordsSuppression()
    {
        using var temp = Prepare();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed class ExtendLoanCommandHandler
            {
                public Task<ExtendLoanCommandResult> HandleAsync(object command, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);
        var sink = new List<SyncPlan.SyncAuditEntry>();

        var suppressedPlan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(AuditSink: sink));

        Assert.True(NoFile(suppressedPlan, "ExtendLoanCommandHandler.generated.cs"));
        Assert.Contains(sink, entry =>
            string.Equals(entry.Kind, "command-handlers", StringComparison.Ordinal)
            && string.Equals(entry.RecordId, "use-case/lending.extend-loan", StringComparison.Ordinal)
            && string.Equals(entry.Status, "suppressed", StringComparison.Ordinal)
            && string.Equals(entry.Trigger, "non-partial-type", StringComparison.Ordinal));

        var bypassPlan = BuildPlan(temp.Path, new SyncPlan.SyncBuildOptions(BypassSuppression: true, AuditSink: sink));
        var text = GeneratedText(bypassPlan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("internal sealed class ExtendLoanCommandHandler", text);
        Assert.DoesNotContain("partial Task", text);
    }

    /// <summary>The stub contracts the generated handler compiles against.</summary>
    private const string HandlerStubs = """
        #pragma warning disable CS1591
        #nullable enable
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Commands.Abstractions
        {
            public interface ICommand<out TResult>;

            public interface ICommandHandler<in TCommand, TResult>
            {
                Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteBus.Auditing.Abstractions
        {
            public interface IAuditScope
            {
                IAuditScope WithTarget(object target);
            }
        }

        namespace LiteBus.Messaging.Abstractions
        {
            public interface IExecutionContext
            {
                DateTimeOffset HandledAt { get; }
            }
        }

        namespace Library.Lending.Domain.Loans
        {
            public readonly record struct LoanId(Guid Value);

            public interface ILoanRepository
            {
                Task<Loan> GetByIdAsync(LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);

                void Remove(Loan loan);
            }

            public sealed class Loan
            {
                public LoanId Id { get; } = default;

                public void Extend(int days)
                {
                }
            }
        }

        namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
        {
            using Library.Lending.Domain.Loans;

            public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
        }

        namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
        {
            using Library.Lending.Domain.Loans;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
            using LiteBus.Commands.Abstractions;

            public sealed record ExtendLoanCommand(LoanId LoanId, int Days) : ICommand<ExtendLoanCommandResult>;
        }
        """;

    /// <summary>The generated handler compiles with zero diagnostics and no CS8795 error when no companion file exists.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Generated handler compiles clean without a companion")]
    public void GeneratedHandlerCompilesWithoutCompanion()
    {
        using var temp = Prepare();
        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        AssertCompilesClean(HandlerStubs, text);
    }

    /// <summary>The hand-written <c>customHandler: true</c> handler with extra constructor dependencies compiles clean on its own because generation emits no shell beside it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Custom handler with extra dependencies compiles clean without a generated shell")]
    public void CustomHandlerWithExtraDependenciesCompilesClean()
    {
        using var temp = Prepare();
        PatchCustomHandler(temp.Path);
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", CompanionSource);

        var plan = BuildPlan(temp.Path);
        Assert.True(NoFile(plan, "ExtendLoanCommandHandler.generated.cs"));

        const string extraStubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan
            {
                public interface ILoanExtensionMediator
                {
                    Task<int> GetExtensionDaysAsync(int days, CancellationToken cancellationToken);
                }

                public interface ILoanSettingsStore
                {
                    Task<int> GetMaximumDaysAsync(CancellationToken cancellationToken);
                }
            }
            """;
        AssertCompilesClean(HandlerStubs, extraStubs, CompanionSource);
    }

    /// <summary>A generated handler using TimeProvider, conditional bool act, and FindByIdAsync compiles clean with zero CS8795 errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "TimeProvider conditional bool FindByIdAsync handler compiles clean")]
    public void TimeProviderConditionalBoolHandlerCompilesClean()
    {
        using var temp = Prepare();
        WriteCode(DomainFolder(temp.Path, "Loans"), "ILoanRepository.cs", """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Library.Lending.Domain.Loans;

            internal interface ILoanRepository
            {
                Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                void Store(Loan loan);
            }
            """);
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            using System;

            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public bool ExtendLoan(int days, DateTimeOffset handledAt) => days > 0;
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");
        const string extraStubs = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using System.Threading;
            using System.Threading.Tasks;

            namespace LiteBus.Commands.Abstractions
            {
                public interface ICommand<out TResult>;

                public interface ICommandHandler<in TCommand, TResult>
                {
                    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
                }
            }

            namespace LiteBus.Auditing.Abstractions
            {
                public interface IAuditScope
                {
                    IAuditScope WithTarget(object target);
                }
            }

            namespace Library.Platform.Messaging
            {
                public interface IHandledClock
                {
                    DateTimeOffset Now { get; }
                }
            }

            namespace Library.Lending.Domain.Loans
            {
                public readonly record struct LoanId(Guid Value);

                public interface ILoanRepository
                {
                    Task<Loan?> FindByIdAsync(LoanId id, CancellationToken cancellationToken);

                    void Store(Loan loan);
                }

                public sealed class Loan
                {
                    public LoanId Id { get; } = default;

                    public bool ExtendLoan(int days, DateTimeOffset handledAt) => days > 0;
                }
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs
            {
                using Library.Lending.Domain.Loans;

                public sealed record ExtendLoanCommandResult(LoanId LoanId, int Days);
            }

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs
            {
                using Library.Lending.Domain.Loans;
                using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
                using LiteBus.Commands.Abstractions;

                public sealed record ExtendLoanCommand(LoanId LoanId, int Days) : ICommand<ExtendLoanCommandResult>;
            }
            """;

        AssertCompilesClean(extraStubs, text);
    }

    /// <summary>When a Contracts Inputs folder exists on disk without Application Inputs, the command handler imports Contracts Inputs and Outputs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DiskContractsInputsFolderImportsContractsInCommandHandler()
    {
        using var temp = Prepare();
        var appInputs = Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Inputs");
        if (Directory.Exists(appInputs))
        {
            Directory.Delete(appInputs, recursive: true);
        }

        var contractsInputs = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Contracts",
            "Loans",
            "ExtendLoan",
            "Inputs");
        Directory.CreateDirectory(contractsInputs);
        File.WriteAllText(
            Path.Combine(contractsInputs, "ExtendLoanCommand.cs"),
            "namespace Library.Lending.Contracts.Loans.ExtendLoan.Inputs;\n\npublic sealed record ExtendLoanCommand();\n");
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            using System;

            namespace Library.Lending.Domain.Loans;

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public bool ExtendLoan(int days, DateTimeOffset handledAt) => days > 0;
            }
            """);

        var text = GeneratedText(BuildPlan(temp.Path), "ExtendLoanCommandHandler.generated.cs");

        Assert.Contains("using Library.Lending.Contracts.Loans.ExtendLoan.Inputs;", text);
        Assert.Contains("using Library.Lending.Contracts.Loans.ExtendLoan.Outputs;", text);
        Assert.DoesNotContain("Application.UseCases.Loans.ExtendLoan.Inputs", text);
        Assert.DoesNotContain("Application.UseCases.Loans.ExtendLoan.Outputs", text);
    }

    /// <summary>Case-insensitive use-case folder matching suppresses duplicate handlers when acronyms differ in casing; a command without a hand-written message still generates because the derived use-case-messages target emits its message.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Case-insensitive folder matching suppresses acronym handlers and derived messages target supplies the message")]
    public void CaseInsensitiveFolderSuppressesAndDerivedMessageGenerates()
    {
        using var temp = Prepare();
        var aggDir = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "whatsapp-connections");
        Directory.CreateDirectory(aggDir);
        File.WriteAllText(
            Path.Combine(aggDir, "aggregate.yaml"),
            """
            type: aggregate
            id: aggregate/lending.whatsapp-connection
            title: WhatsApp Connection
            """);

        var connectDir = Path.Combine(aggDir, "use-cases", "connect-whatsapp");
        Directory.CreateDirectory(connectDir);
        File.WriteAllText(
            Path.Combine(connectDir, "connect-whatsapp.yaml"),
            """
            type: use-case
            id: use-case/lending.connect-whatsapp
            title: Connect WhatsApp
            kind: command
            writes:
            - aggregate/lending.whatsapp-connection
            inputs:
            - name: phoneNumber
              meaning: The phone number.
              type: text
              required: true
              origin: caller
            """);

        var disconnectDir = Path.Combine(aggDir, "use-cases", "disconnect-whatsapp");
        Directory.CreateDirectory(disconnectDir);
        File.WriteAllText(
            Path.Combine(disconnectDir, "disconnect-whatsapp.yaml"),
            """
            type: use-case
            id: use-case/lending.disconnect-whatsapp
            title: Disconnect WhatsApp
            kind: command
            writes:
            - aggregate/lending.whatsapp-connection
            """);

        // Hand-written ConnectWhatsAppCommandHandler in acronym-cased folder suppresses ConnectWhatsappCommandHandler.
        var handFolder = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "WhatsAppConnections",
            "ConnectWhatsApp");
        Directory.CreateDirectory(Path.Combine(handFolder, "Inputs"));
        File.WriteAllText(
            Path.Combine(handFolder, "Inputs", "ConnectWhatsAppCommand.cs"),
            "namespace Library.Lending.Application.UseCases.WhatsAppConnections.ConnectWhatsApp.Inputs;\n\npublic sealed record ConnectWhatsAppCommand(string PhoneNumber);\n");
        File.WriteAllText(
            Path.Combine(handFolder, "ConnectWhatsAppCommandHandler.cs"),
            """
            namespace Library.Lending.Application.UseCases.WhatsAppConnections.ConnectWhatsApp;

            internal sealed class ConnectWhatsAppCommandHandler
            {
            }
            """);

        var plan = BuildPlan(temp.Path);

        Assert.True(NoFile(plan, "ConnectWhatsappCommandHandler.generated.cs"));
        Assert.True(NoFile(plan, "ConnectWhatsAppCommandHandler.generated.cs"));
        Assert.False(NoFile(plan, "DisconnectWhatsappCommandHandler.generated.cs"));
    }

    /// <summary>Compiles the given sources against the trusted platform assemblies and requires zero warnings or errors.</summary>
    /// <param name="sources">The C# sources to compile together.</param>
    private static void AssertCompilesClean(params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            "CommandHandlersProbe",
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();

        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Contains("CS8795", StringComparison.Ordinal));
    }

    /// <summary>A rendered custom command handler opens with the unified header, trims the unused System using, and wraps long declaration lines.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedCustomCommandHandlerHasUnifiedHeaderTrimmedUsingsAndWrappedLongLines()
    {
        var spec = new CommandHandlersRenderer.HandlerSpec(
            "use-case/lending.extend-loan",
            "Extends the loan.",
            "ExtendVeryLongLoanNameCommand",
            "ExtendVeryLongLoanNameCommandResult",
            "Library.Lending.Application.UseCases.Loans.ExtendLoan",
            "Library.Lending.Contracts.Loans.ExtendLoan.Inputs",
            "Library.Lending.Contracts.Loans.ExtendLoan.Outputs",
            "Library.Lending.Domain.Loans",
            "Loan",
            "loan",
            "loan",
            "ILoanRepository",
            "_loanRepository",
            "loanRepository",
            "Loan.Create(command.LoanId)",
            true,
            false,
            [],
            "Extend",
            false,
            false,
            "new ExtendVeryLongLoanNameCommandResult(loan.Id)",
            null,
            null,
            null,
            CustomHandler: true);

        var text = CommandHandlersRenderer.RenderDotnet(spec);
        var lines = text.Split('\n');

        Assert.Equal("// Written by litespec sync from the records. Edit the records, then run litespec sync.", lines[0]);
        Assert.Equal("// <auto-generated/>", lines[1]);
        Assert.Equal("#nullable enable", lines[2]);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.DoesNotContain("using System;", text);
        Assert.Contains("using System.Threading;", text);
        Assert.Contains("    : ICommandHandler<ExtendVeryLongLoanNameCommand, ExtendVeryLongLoanNameCommandResult>", lines);

        foreach (var line in lines)
        {
            Assert.True(line.Length <= 140, $"Line exceeds 140 characters: {line}");
        }
    }
}
