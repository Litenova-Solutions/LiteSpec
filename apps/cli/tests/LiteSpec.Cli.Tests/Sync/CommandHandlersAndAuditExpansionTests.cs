using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the in-memory sync audit and adopt options and the expanded command handler generation for held, parsed, contextual, multi-guard, state-code, value-object, outcome and mappings commands.</summary>
public sealed class CommandHandlersAndAuditExpansionTests
{
    /// <summary>The hand-written message file the fixture already carries for the borrow-copy command.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the hand-written command file.</returns>
    private static string HandCommand(string root) => Path.Combine(
        root, "apps", "api", "src", "Modules", "Library.Lending",
        "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs");

    /// <summary>The generated replacement path of the suppressed borrow-copy command message.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the generated command file.</returns>
    private static string GeneratedCommand(string root) => Path.Combine(
        root, "apps", "api", "src", "Modules", "Library.Lending",
        "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.generated.cs");

    /// <summary>The consumer-relative hand-written borrow-copy command path the command prints.</summary>
    private const string HandCommandRelative =
        "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.cs";

    /// <summary>The consumer-relative generated borrow-copy command path the command prints.</summary>
    private const string GeneratedCommandRelative =
        "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.generated.cs";

    /// <summary>Appends the use-case-messages sync target to one prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void AppendMessagesTarget(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n\n");

    /// <summary>Prepares the small fixture with every lending command writing its aggregate, mapped extend-loan outputs, and one command-handlers target.</summary>
    /// <returns>The prepared fixture folder; the caller deletes it.</returns>
    private static TempFolder PrepareHandlers()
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

        PatchExtendOutputs(temp.Path);
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "\nsync:\n- kind: command-handlers\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n\n");

        return temp;
    }

    /// <summary>Builds the sync plan of one prepared fixture folder.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(string root) =>
        SyncPlan.Build(ModelBuilder.Build(ConsumerConfig.Load(root)));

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

    /// <summary>The in-memory audit reports the suppressed message and creates no hold files anywhere in the fixture.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "In-memory audit creates zero hold files")]
    public void InMemoryAuditCreatesNoHoldFiles()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--audit",
            "--kind", "use-case-messages", "--module", "lending", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains("suppressed " + GeneratedCommandRelative, result.Stdout);
        Assert.Contains("suppressor=" + HandCommandRelative, result.Stdout);
        Assert.Empty(Directory.EnumerateFiles(temp.Path, "*adopt-hold*", SearchOption.AllDirectories));
        Assert.True(File.Exists(HandCommand(temp.Path)), "audit keeps the hand-written file");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "audit writes nothing");
    }

    /// <summary>Repo-wide adoption without a module adopts the recorded suppressed message across modules.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Repo-wide adopt without a module adopts the recorded message")]
    public void RepoWideAdoptWithoutModuleAdoptsRecordedMessage()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt",
            "--kind", "use-case-messages", "--record", "use-case/lending.borrow-copy");

        Assert.Equal(0, result.Status);
        Assert.Contains($"deleted: {HandCommandRelative}", result.Stdout);
        Assert.Contains($"written: {GeneratedCommandRelative}", result.Stdout);
        Assert.False(File.Exists(HandCommand(temp.Path)), "suppressor deleted");
        Assert.True(File.Exists(GeneratedCommand(temp.Path)), "generated replacement written");
        Assert.Empty(Directory.EnumerateFiles(temp.Path, "*adopt-hold*", SearchOption.AllDirectories));
    }

    /// <summary><c>--skip-refused</c> without <c>--adopt</c> is a usage error and changes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Skip-refused without adopt is a usage error")]
    public void SkipRefusedWithoutAdoptIsUsageError()
    {
        using var temp = PrepareHandlers();

        var result = TestCli.Run("sync", "--root", temp.Path, "--skip-refused", "--kind", "command-handlers");

        Assert.Equal(2, result.Status);
        Assert.Contains("--skip-refused only applies with --adopt.", result.Stderr);
    }

    /// <summary>Adoption with skipped refused slices adopts the clean extend-loan pair beside a refused return-copy sibling.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Skip-refused adopts the clean pair beside a refused sibling")]
    public void SkipRefusedAdoptsCleanPairBesideRefusedSibling()
    {
        using var temp = PrepareHandlers();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed class ExtendLoanCommandHandler
            {
                public Task<ExtendLoanCommandResult> HandleAsync(object command, CancellationToken cancellationToken) =>
                    throw new InvalidOperationException();
            }
            """);
        WriteCode(HandlerFolder(temp.Path, "Loans", "ReturnCopy"), "ReturnCopyCommandHandler.cs", """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ReturnCopy.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ReturnCopy;

            internal sealed class ReturnCopyCommandHandler
            {
                public Task<ReturnCopyCommandResult> HandleAsync(object command, CancellationToken cancellationToken) =>
                    throw new InvalidOperationException();
            }
            """);
        PatchFile(UseCasePath(temp.Path, "loans", "return-copy"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.copy\naccess:");

        var refused = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt", "--kind", "command-handlers", "--module", "lending");
        Assert.Equal(1, refused.Status);
        Assert.Contains("Refusing to adopt", refused.Stderr);
        Assert.True(File.Exists(Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs")), "refusal deletes nothing");

        var adopted = TestCli.Run(
            "sync", "--root", temp.Path, "--adopt", "--skip-refused", "--kind", "command-handlers", "--module", "lending");
        Assert.Equal(0, adopted.Status);
        Assert.Contains("Skipped", adopted.Stdout);
        Assert.Contains("return-copy", adopted.Stdout);
        Assert.False(File.Exists(Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.cs")), "clean suppressor deleted");
        Assert.True(File.Exists(Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanCommandHandler.generated.cs")), "clean replacement written");
        Assert.True(File.Exists(Path.Combine(HandlerFolder(temp.Path, "Loans", "ReturnCopy"), "ReturnCopyCommandHandler.cs")), "refused sibling suppressor kept");
        Assert.Empty(Directory.EnumerateFiles(temp.Path, "*adopt-hold*", SearchOption.AllDirectories));
    }

    /// <summary>A command declaring consistency guards generates its handler because holds run before the handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Consistency-guarded command generates a handler")]
    public void ConsistencyGuardedCommandGeneratesHandler()
    {
        using var temp = PrepareHandlers();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nconsistency:\n  guards:\n  - aggregate/lending.copy\naccess:");

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.DoesNotContain("consistency guards", string.Join("\n", plan.Errors));
    }

    /// <summary>A parsed command injects the parsed message and binds the matching act argument from it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Parsed command binds act arguments from the parsed message")]
    public void ParsedCommandBindsFromParsedMessage()
    {
        using var temp = PrepareHandlers();
        WriteCode(Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Inputs"), "ExtendLoanCommandParser.cs", """
            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;

            internal sealed record ExtendLoanParsed(int Days);

            internal sealed class ExtendLoanCommandParser : ICommandParser<ExtendLoanCommand, ExtendLoanParsed>
            {
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("private readonly IParsedMessage<ExtendLoanParsed> _parsed;", text);
        Assert.Contains("loan.Extend(_parsed.Value.Days);", text);
    }

    /// <summary>A command reading two guard aggregates loads and verifies every guard before the act.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Multi-guard command verifies every read-only guard before the act")]
    public void MultiGuardCommandVerifiesEveryGuard()
    {
        using var temp = PrepareHandlers();
        PatchFile(UseCasePath(temp.Path, "loans", "extend-loan"), "- aggregate/lending.loan\naccess:", "- aggregate/lending.loan\nreads:\n- aggregate/lending.copy\n- aggregate/lending.hold\naccess:");
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: copyId\n  meaning: The copy the guard checks.\n  type: id\n  identifies: aggregate/lending.copy\n  required: true\n  origin: caller\n  classification: internal\n- name: holdId\n  meaning: The hold the guard checks.\n  type: id\n  identifies: aggregate/lending.hold\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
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
        WriteCode(DomainFolder(temp.Path, "Holds"), "Hold.cs", """
            namespace Library.Lending.Domain.Holds;

            internal sealed class Hold
            {
                public HoldId Id { get; } = default;

                public void EnsureReady(HoldId holdId)
                {
                }
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("private readonly ICopyRepository _copyRepository;", text);
        Assert.Contains("private readonly IHoldRepository _holdRepository;", text);
        Assert.Contains("copy.RequireWorkspace(command.CopyId);", text);
        Assert.Contains("hold.EnsureReady(command.HoldId);", text);
        Assert.Contains("loan.Extend(command.Days);", text);
        Assert.True(text.IndexOf("copy.RequireWorkspace", StringComparison.Ordinal) < text.IndexOf("loan.Extend", StringComparison.Ordinal));
        Assert.True(text.IndexOf("hold.EnsureReady", StringComparison.Ordinal) < text.IndexOf("loan.Extend", StringComparison.Ordinal));
    }

    /// <summary>An output named stateCode maps from the loaded aggregate state code.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "State code output maps from the aggregate state")]
    public void StateCodeOutputMapsFromAggregateState()
    {
        using var temp = PrepareHandlers();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\ninputs:",
            "- name: days\n  meaning: The extended days.\n  type: integer\n  required: true\n- name: stateCode\n  meaning: The loan state code after the extension.\n  type: text\n  required: true\ninputs:");

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("return new ExtendLoanCommandResult(loan.Id, command.Days, loan.State.Code);", text);
    }

    /// <summary>A text input binds through Create when the aligned Domain act parameter is a value object declaring it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Text input binds through Create for a value-object parameter")]
    public void TextInputBindsThroughCreateForValueObjectParameter()
    {
        using var temp = PrepareHandlers();
        PatchFile(
            UseCasePath(temp.Path, "loans", "extend-loan"),
            "idempotency:",
            "- name: shelfCode\n  meaning: The shelf code for the extension.\n  type: text\n  required: true\n  origin: caller\n  classification: internal\nidempotency:");
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal readonly record struct ShelfCode(string Code)
            {
                public static ShelfCode Create(string code) => new(code);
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
        Assert.Contains("loan.ExtendLoan(command.Days, ShelfCode.Create(command.ShelfCode));", text);
    }

    /// <summary>A creation factory expecting an identity the command does not supply receives a generated identity.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Creation with an un-supplied identity generates the identity")]
    public void CreationWithUnSuppliedIdentityGeneratesIdentity()
    {
        using var temp = PrepareHandlers();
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
        WriteCode(DomainFolder(temp.Path, "Copies"), "Copy.cs", """
            namespace Library.Lending.Domain.Copies;

            internal readonly record struct CopyId(System.Guid Value)
            {
                public static CopyId New() => new(System.Guid.NewGuid());
            }

            internal sealed class Copy
            {
                public CopyId Id { get; } = default;

                public static Copy CatalogCopy(CopyId id, string shelf) => new Copy();
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "CatalogCopyCommandHandler.generated.cs");

        Assert.DoesNotContain(plan.Errors, error => error.Contains("catalog-copy", StringComparison.Ordinal));
        Assert.Contains("var copy = Copy.CatalogCopy(CopyId.New(), command.Shelf);", text);
        Assert.DoesNotContain("GetByIdAsync", text);
    }

    /// <summary>A command with a context loader injects the message context and passes its value to the act.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Context command passes the message context value to the act")]
    public void ContextCommandPassesMessageContextValue()
    {
        using var temp = PrepareHandlers();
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

    /// <summary>An act returning a value is captured and its properties map the result outputs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Value-returning act maps outputs from the captured outcome")]
    public void ValueReturningActMapsOutputsFromOutcome()
    {
        using var temp = PrepareHandlers();
        WriteCode(DomainFolder(temp.Path, "Loans"), "Loan.cs", """
            namespace Library.Lending.Domain.Loans;

            internal sealed record ExtendLoanOutcome(int Days);

            internal sealed class Loan
            {
                public LoanId Id { get; } = default;

                public ExtendLoanOutcome ExtendLoan(int days) => new ExtendLoanOutcome(days);
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("var outcome = loan.ExtendLoan(command.Days);", text);
        Assert.Contains("return new ExtendLoanCommandResult(loan.Id, outcome.Days);", text);
    }

    /// <summary>A mappings companion defining ToResult builds the handler result through the companion.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Mappings companion builds the result through ToResult")]
    public void MappingsCompanionBuildsResultThroughToResult()
    {
        using var temp = PrepareHandlers();
        WriteCode(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "ExtendLoanMappings.cs", """
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;
            using Library.Lending.Domain.Loans;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal static class ExtendLoanMappings
            {
                public static ExtendLoanCommandResult ToResult(Loan loan, ExtendLoanCommand command) =>
                    new ExtendLoanCommandResult(loan.Id, command.Days);
            }
            """);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("return ExtendLoanMappings.ToResult(loan, command);", text);
    }

    /// <summary>An unrelated context loader in Application/Contexts is ignored, while a matching loader via command interface in the use-case folder binds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Unrelated context loader is ignored and interface-matched use-case loader binds")]
    public void UnrelatedContextLoaderIsIgnoredAndMatchingInterfaceLoaderBinds()
    {
        using var temp = PrepareHandlers();
        WriteCode(
            Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "Contexts"),
            "UnrelatedContextLoader.cs",
            """
            namespace Library.Lending.Application.Contexts;

            internal sealed record UnrelatedContext(string Value);

            internal sealed class UnrelatedContextLoader
            {
                public UnrelatedContext Load() => new("other");
            }
            """);

        var planWithoutMatch = BuildPlan(temp.Path);
        var plainHandler = GeneratedText(planWithoutMatch, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(planWithoutMatch.Errors);
        Assert.DoesNotContain("UnrelatedContext", plainHandler);
        Assert.DoesNotContain("IMessageContext<", plainHandler);

        WriteCode(
            Path.Combine(HandlerFolder(temp.Path, "Loans", "ExtendLoan"), "Inputs"),
            "ExtendLoanCommand.cs",
            """
            using LiteBus.Commands.Abstractions;
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;

            internal interface IExtendableLoanCommand;

            internal sealed partial record ExtendLoanCommand(LoanId LoanId, int Days) : ICommand<ExtendLoanCommandResult>, IExtendableLoanCommand;
            """);
        WriteCode(
            HandlerFolder(temp.Path, "Loans", "ExtendLoan"),
            "ExtendLoanContextLoader.cs",
            """
            using Library.Lending.Application.UseCases.Loans.ExtendLoan.Inputs;

            namespace Library.Lending.Application.UseCases.Loans.ExtendLoan;

            internal sealed record ExtendLoanContext(string Shelf);

            internal sealed class ExtendLoanContextLoader : IMessageContextLoader<IExtendableLoanCommand, ExtendLoanContext>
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

        var planWithMatch = BuildPlan(temp.Path);
        var matchedHandler = GeneratedText(planWithMatch, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(planWithMatch.Errors);
        Assert.Contains("private readonly IMessageContext<ExtendLoanContext> _context;", matchedHandler);
        Assert.Contains("loan.ExtendLoan(command.Days, _context.Value);", matchedHandler);
        Assert.DoesNotContain("UnrelatedContext", matchedHandler);
    }

    /// <summary>A command declaring outputs: none constructs an empty result with no properties.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Command with outputs: none emits empty result construction")]
    public void CommandWithOutputsNoneEmitsEmptyResultConstruction()
    {
        using var temp = PrepareHandlers();
        var useCaseFile = UseCasePath(temp.Path, "loans", "extend-loan");
        var yaml = File.ReadAllText(useCaseFile);
        var outputsIndex = yaml.IndexOf("outputs:\n", StringComparison.Ordinal);
        var inputsIndex = yaml.IndexOf("inputs:\n", StringComparison.Ordinal);
        Assert.True(outputsIndex >= 0 && inputsIndex > outputsIndex);
        File.WriteAllText(useCaseFile, yaml[..outputsIndex] + "outputs: none\n" + yaml[inputsIndex..]);

        var plan = BuildPlan(temp.Path);
        var text = GeneratedText(plan, "ExtendLoanCommandHandler.generated.cs");

        Assert.Empty(plan.Errors);
        Assert.Contains("return new ExtendLoanCommandResult();", text);
        Assert.DoesNotContain("new ExtendLoanCommandResult(loan", text);
        Assert.DoesNotContain("new ExtendLoanCommandResult {", text);
    }
}


