using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves the parser stage precision rules: an <c>optional: true</c> input is never
///     conversion-failed as required (a blank optional choice, a blank optional typed
///     identifier, the default zero of an optional decimal on a non-nullable source),
///     a server-bound <c>source: session</c> input passes into
///     <c>{UseCase}Parsed</c> unchanged with no conversion failures, list and object
///     pass-through fields emit no per-element loop, and record reading honors
///     <c>optional: true</c> over a stated <c>required: true</c>.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class ParsersRendererPrecisionTests
{
    private const string ParserTestContracts = """
        #pragma warning disable CS1591
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Messaging.Abstractions
        {
            public sealed record ValidationFailure(string ErrorMessage, string? PropertyName = null, string? ErrorCode = null);

            public abstract record ParseResult<TParsed>
            {
                private ParseResult() { }
                public sealed record Valid(TParsed Value) : ParseResult<TParsed>;
                public sealed record Invalid(IReadOnlyList<ValidationFailure> Failures) : ParseResult<TParsed>;
            }

            public static class ParseResult
            {
                public static ParseResult<TParsed>.Valid Valid<TParsed>(TParsed value) => new(value);
                public static ParseResult<TParsed>.Invalid Invalid<TParsed>(IEnumerable<ValidationFailure> failures) =>
                    new(failures as IReadOnlyList<ValidationFailure> ?? failures.ToList());
            }

            public interface IMessageParser { }

            public interface IMessageParser<in TMessage, TParsed> : IMessageParser
                where TMessage : notnull
            {
                Task<ParseResult<TParsed>> ParseAsync(TMessage message, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteBus.Commands.Abstractions
        {
            using LiteBus.Messaging.Abstractions;

            public interface ICommand { }
            public interface ICommand<out TResult> : ICommand { }

            public interface ICommandParser<in TCommand, TParsed> : IMessageParser<TCommand, TParsed>
                where TCommand : ICommand
            {
            }
        }
        """;

    /// <summary>An optional choice input left blank stays valid; only a present value outside the choice set fails.</summary>
    [Fact]
    public void OptionalChoiceFieldAllowsBlankValue()
    {
        var parser = ParsersRenderer.RenderParserDotnet(ChoiceSpec(required: false));

        Assert.Contains(
            "if (!string.IsNullOrWhiteSpace(message.Category) && !AllowedCategoryChoices.Contains(message.Category))",
            parser);
        Assert.DoesNotContain("message.Category is not null", parser);
        Assert.DoesNotContain("A category is required.", parser);
    }

    /// <summary>A required choice input left blank still fails as required.</summary>
    [Fact]
    public void RequiredChoiceFieldStillFailsWhenBlank()
    {
        var parser = ParsersRenderer.RenderParserDotnet(ChoiceSpec(required: true));

        Assert.Contains("if (string.IsNullOrWhiteSpace(message.Category))", parser);
        Assert.Contains("A category is required.", parser);
        Assert.Contains("else if (!AllowedCategoryChoices.Contains(message.Category))", parser);
    }

    /// <summary>A <c>source: session</c> field server binding already typed passes into <c>{UseCase}Parsed</c> with no conversion failure, while the same field from the body keeps its required check.</summary>
    [Fact]
    public void SessionBoundFieldPassesThroughWithoutConversionFailures()
    {
        var sessionParser = ParsersRenderer.RenderParserDotnet(SessionSpec("session"));
        var sessionParsed = ParsersRenderer.RenderParsedDotnet(SessionSpec("session"));

        Assert.Contains("UserAccountId ActingAccountId", sessionParsed);
        Assert.DoesNotContain("ValidationFailure", sessionParser);
        Assert.Contains("message.ActingAccountId", sessionParser);

        var bodyParser = ParsersRenderer.RenderParserDotnet(SessionSpec("body"));

        Assert.Contains("if (message.ActingAccountId == default)", bodyParser);
        Assert.Contains("A acting account id is required.", bodyParser);
    }

    /// <summary>An optional typed identifier read from a raw string stays valid when blank and fails only when a present value does not parse.</summary>
    [Fact]
    public void OptionalTypedIdFromStringAllowsBlank()
    {
        var spec = new ParsersRenderer.ParserSpec(
            "use-case/spending.lookup-expense",
            "Lookup expense",
            "query",
            "LookupExpenseQuery",
            "LookupExpenseParsed",
            "LookupExpenseParser",
            "Claimwick.Spending.Application.UseCases.Expenses.LookupExpense",
            "Claimwick.Spending.Application.UseCases.Expenses.LookupExpense.Inputs",
            [
                new("expenseId", "ExpenseId", "id", "string?", "ExpenseId?", false, "aggregate/spending.expense", [], null, null, true, Optional: true),
            ],
            []);

        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("if (!string.IsNullOrWhiteSpace(message.ExpenseId))", parser);
        Assert.Contains("ExpenseId? expenseId = null;", parser);
        Assert.DoesNotContain("A expense id is required.", parser);
    }

    /// <summary>An optional decimal on a non-nullable source treats the default <c>0</c> as absent: the sign check runs only for a present non-zero value and the absent default passes into <c>{UseCase}Parsed</c> as null.</summary>
    [Fact]
    public void OptionalNonNullableDecimalPositiveTreatsDefaultZeroAsAbsent()
    {
        var spec = DecimalSpec(required: false);
        var parser = ParsersRenderer.RenderParserDotnet(spec);
        var parsed = ParsersRenderer.RenderParsedDotnet(spec);

        Assert.Contains("decimal? Amount", parsed);
        Assert.Contains("if (message.Amount != 0m)", parser);
        Assert.Contains("if (message.Amount <= 0m)", parser);
        Assert.Contains("message.Amount == 0m ? null : message.Amount", parser);
    }

    /// <summary>A required decimal on a non-nullable source keeps its unconditional sign check, so a supplied <c>0</c> still fails <c>sign: positive</c>.</summary>
    [Fact]
    public void RequiredNonNullableDecimalPositiveStillFailsOnZero()
    {
        var parser = ParsersRenderer.RenderParserDotnet(DecimalSpec(required: true));

        Assert.Contains("if (message.Amount <= 0m)", parser);
        Assert.DoesNotContain("message.Amount != 0m", parser);
        Assert.DoesNotContain("message.Amount == 0m ? null", parser);
    }

    /// <summary>The generated parser accepts the absent default <c>0</c> for an optional positive decimal, accepts a present positive value, and refuses a present negative value.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task GeneratedParserOptionalDecimalAcceptsDefaultZeroAndRejectsNegative()
    {
        var spec = DecimalSpec(required: false);

        const string messageSource = """
            #nullable enable
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            internal sealed record SubmitExpenseCommand(decimal Amount) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            ParsersRenderer.RenderParserDotnet(spec));

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parser = Activator.CreateInstance(parserType)!;

        var absentOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, 0m)!);
        Assert.True(absentOutcome.IsValid, string.Join("; ", absentOutcome.Failures));
        Assert.Null(absentOutcome.ParsedValue!.GetType().GetProperty("Amount")!.GetValue(absentOutcome.ParsedValue));

        var presentOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, 12.5m)!);
        Assert.True(presentOutcome.IsValid, string.Join("; ", presentOutcome.Failures));
        Assert.Equal(12.5m, presentOutcome.ParsedValue!.GetType().GetProperty("Amount")!.GetValue(presentOutcome.ParsedValue));

        var negativeOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, -1m)!);
        Assert.False(negativeOutcome.IsValid);
        Assert.Contains(negativeOutcome.Failures, failure => failure.Contains("out-of-range", StringComparison.Ordinal));
    }

    /// <summary>List and object pass-through fields carry into <c>{UseCase}Parsed</c> with no per-element loop and no element checks in the parser.</summary>
    [Fact]
    public void ListAndObjectFieldsEmitNoEmptyLoop()
    {
        var spec = new ParsersRenderer.ParserSpec(
            "use-case/lending.borrow-copy",
            "Borrow copy",
            "command",
            "BorrowCopyCommand",
            "BorrowCopyParsed",
            "BorrowCopyParser",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy",
            "Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs",
            [
                new("lines", "Lines", "list", "IReadOnlyList<BorrowCopyCommandLineRow>", "IReadOnlyList<BorrowCopyCommandLineRow>", true, null, [], null, null, false),
                new("address", "Address", "object", "BorrowCopyCommandAddress?", "BorrowCopyCommandAddress?", false, null, [], null, null, false),
                new("note", "Note", "text", "string?", "string?", false, null, [], null, null, false, Optional: true),
            ],
            []);

        var parsed = ParsersRenderer.RenderParsedDotnet(spec);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("IReadOnlyList<BorrowCopyCommandLineRow> Lines", parsed);
        Assert.Contains("BorrowCopyCommandAddress? Address", parsed);
        Assert.DoesNotContain("for (", parser);
        Assert.DoesNotContain("foreach", parser);
        Assert.DoesNotContain("ValidationFailure", parser);
    }

    /// <summary>Record reading honors <c>optional: true</c> over a stated <c>required: true</c> and carries a <c>source: session</c> identifier into the parsed payload without a conversion failure.</summary>
    [Fact]
    public void RecordReadingRespectsOptionalTrueAndSessionSource()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: parsers
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var expenseAgg = AggregateRecord(temp.Path, "aggregate/spending.expense", "spending");
        var submitExpense = UseCaseRecord(
            temp.Path,
            "use-case/spending.submit-expense",
            "spending",
            """
            {
              "title": "Submit Expense",
              "kind": "command",
              "writes": ["aggregate/spending.expense"],
              "inputs": [
                {"name": "expenseId", "meaning": "The expense.", "type": "id", "identifies": "aggregate/spending.expense", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "category", "meaning": "Expense category.", "type": "choice", "choices": ["travel", "meals"], "required": true, "optional": true, "origin": "caller", "classification": "internal"},
                {"name": "actingAccountId", "meaning": "The signed-in account.", "type": "id", "identifies": "aggregate/spending.expense", "required": true, "source": "session", "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "expenses");

        var model = TestModel.Model(TestModel.Config(temp.Path), expenseAgg, submitExpense);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParsed.generated.cs", StringComparison.Ordinal));
        var parserFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParser.generated.cs", StringComparison.Ordinal));

        Assert.Contains("ExpenseId ExpenseId", parsedFile.Content);
        Assert.Contains("string? Category", parsedFile.Content);
        Assert.Contains("ExpenseId ActingAccountId", parsedFile.Content);
        Assert.Contains(
            "if (!string.IsNullOrWhiteSpace(message.Category) && !AllowedCategoryChoices.Contains(message.Category))",
            parserFile.Content);
        Assert.DoesNotContain("A category is required.", parserFile.Content);
        Assert.DoesNotContain("nameof(message.ActingAccountId)", parserFile.Content);
        Assert.DoesNotContain("message.Category is not null", parserFile.Content);
    }

    /// <summary>The generated parser compiles and accepts a blank optional choice plus a default session value, and still refuses a present value outside the choice set.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task GeneratedParserAcceptsBlankOptionalChoiceAndSessionValue()
    {
        var spec = new ParsersRenderer.ParserSpec(
            "use-case/spending.submit-expense",
            "Submit Expense",
            "command",
            "SubmitExpenseCommand",
            "SubmitExpenseParsed",
            "SubmitExpenseParser",
            "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense",
            "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs",
            [
                new("category", "Category", "choice", "string?", "string?", false, null, ["travel", "meals"], null, null, true, Optional: true),
                new("actingAccountId", "ActingAccountId", "id", "UserAccountId", "UserAccountId", true, null, [], null, null, true, Source: "session"),
            ],
            ["Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs"]);

        const string messageSource = """
            #pragma warning disable CS1591
            #nullable enable
            using System;
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            public readonly record struct UserAccountId(Guid Value)
            {
                public static UserAccountId New() => new(Guid.CreateVersion7());
            }

            internal sealed record SubmitExpenseCommand(string? Category, UserAccountId ActingAccountId) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            ParsersRenderer.RenderParserDotnet(spec));

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var userAccountIdType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.UserAccountId")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parser = Activator.CreateInstance(parserType)!;
        var validAccount = userAccountIdType.GetMethod("New")!.Invoke(null, null)!;
        var defaultAccount = Activator.CreateInstance(userAccountIdType)!;

        var blankOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, "", defaultAccount)!);
        Assert.True(blankOutcome.IsValid, string.Join("; ", blankOutcome.Failures));
        Assert.Equal("", blankOutcome.ParsedValue!.GetType().GetProperty("Category")!.GetValue(blankOutcome.ParsedValue));

        var invalidOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, "crypto", validAccount)!);
        Assert.False(invalidOutcome.IsValid);
        Assert.Contains(invalidOutcome.Failures, failure => failure.Contains("invalid-choice", StringComparison.Ordinal));
    }

    private static ParsersRenderer.ParserSpec ChoiceSpec(bool required) => new(
        "use-case/spending.submit-expense",
        "Submit Expense",
        "command",
        "SubmitExpenseCommand",
        "SubmitExpenseParsed",
        "SubmitExpenseParser",
        "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense",
        "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs",
        [
            new(
                "category",
                "Category",
                "choice",
                required ? "string?" : "string?",
                required ? "string" : "string?",
                required,
                null,
                ["travel", "meals"],
                null,
                null,
                true,
                Optional: !required),
        ],
        []);

    private static ParsersRenderer.ParserSpec DecimalSpec(bool required) => new(
        "use-case/spending.submit-expense",
        "Submit Expense",
        "command",
        "SubmitExpenseCommand",
        "SubmitExpenseParsed",
        "SubmitExpenseParser",
        "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense",
        "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs",
        [
            new(
                "amount",
                "Amount",
                "decimal",
                "decimal",
                required ? "decimal" : "decimal?",
                required,
                null,
                [],
                null,
                "positive",
                true,
                Optional: !required),
        ],
        []);

    private static ParsersRenderer.ParserSpec SessionSpec(string source) => new(
        "use-case/spending.submit-expense",
        "Submit Expense",
        "command",
        "SubmitExpenseCommand",
        "SubmitExpenseParsed",
        "SubmitExpenseParser",
        "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense",
        "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs",
        [
            new("actingAccountId", "ActingAccountId", "id", "UserAccountId", "UserAccountId", true, null, [], null, null, true, Source: source),
        ],
        []);

    private static TempFolder PrepareClaimwickFixture(string syncYaml)
    {
        var temp = ModelFixture.Prepare("small");
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace(
                "apps/api/src/Modules/Library.Lending",
                "apps/api/src/Modules/Claimwick.Spending\n    kernel: apps/api/src/Claimwick.Kernel",
                StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Claimwick.Kernel"));
        File.AppendAllText(projectFile, "\n" + syncYaml.TrimEnd() + "\n");
        return temp;
    }

    private static Record AggregateRecord(string root, string id, string module)
    {
        var leaf = Identifiers.TrySplit(id, out _, out _, out var holder) ? holder : id;
        var folder = Naming.PluralKebab(leaf);
        return new Record
        {
            Type = RecordTypes.Aggregate,
            Id = id,
            Title = id,
            Module = module,
            File = Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", folder, $"{folder}.yaml"),
            Raw = JsonElement.Parse("""{"states": [{"name": "Draft", "meaning": "Draft."}]}"""),
        };
    }

    private static Record UseCaseRecord(string root, string id, string module, string json, string? aggregateFolder = null)
    {
        var rootEl = JsonElement.Parse(json);
        var title = rootEl.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
        var leaf = Identifiers.TrySplit(id, out _, out _, out var holder) ? holder : id;
        var file = aggregateFolder is { Length: > 0 }
            ? Path.Combine(root, ".litespec", "behavior", "modules", module, "aggregates", aggregateFolder, "use-cases", leaf, $"{leaf}.yaml")
            : Path.Combine(root, ".litespec", "behavior", "modules", module, "use-cases", leaf, $"{leaf}.yaml");
        return new Record
        {
            Type = RecordTypes.UseCase,
            Id = id,
            Title = title,
            Module = module,
            File = file,
            Raw = rootEl,
        };
    }

    private static async Task<(bool IsValid, object? ParsedValue, List<string> Failures)> InvokeParseAsync(object parser, object message)
    {
        var method = parser.GetType().GetMethod("ParseAsync")!;
        var task = (Task)method.Invoke(parser, [message, CancellationToken.None])!;
        await task.ConfigureAwait(false);
        var result = task.GetType().GetProperty("Result")!.GetValue(task)!;
        var resultType = result.GetType();

        if (resultType.Name == "Valid")
        {
            return (true, resultType.GetProperty("Value")!.GetValue(result), []);
        }

        var failuresObj = (System.Collections.IEnumerable)resultType.GetProperty("Failures")!.GetValue(result)!;
        var failures = new List<string>();

        foreach (var item in failuresObj)
        {
            var itemType = item!.GetType();
            failures.Add(
                $"{itemType.GetProperty("PropertyName")!.GetValue(item)}|{itemType.GetProperty("ErrorCode")!.GetValue(item)}|{itemType.GetProperty("ErrorMessage")!.GetValue(item)}");
        }

        return (false, null, failures);
    }

    private static Assembly CompileProbe(string name, params string[] sources)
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
            name,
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

        var context = new ProbeContext();
        return context.LoadFromStream(new MemoryStream(stream.ToArray()));
    }

    private sealed class ProbeContext : AssemblyLoadContext
    {
        public ProbeContext()
            : base("ParsersPrecisionProbe", isCollectible: false)
        {
        }

        protected override Assembly? Load(AssemblyName assemblyName) => null;
    }
}
