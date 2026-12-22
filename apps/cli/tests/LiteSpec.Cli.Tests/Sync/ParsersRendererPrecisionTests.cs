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

    private const string LibraryParsersSyncYaml = """
        sync:
        - kind: typed-ids
          stack: dotnet
          path: apps/api/src/Modules/Library.{Module}
          namespace: Library.{Module}
        - kind: use-case-messages
          stack: dotnet
          path: apps/api/src/Modules/Library.{Module}
          namespace: Library.{Module}
        - kind: parsers
          stack: dotnet
          path: apps/api/src/Modules/Library.{Module}
          namespace: Library.{Module}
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
        Assert.Contains("An acting account id is required.", bodyParser);
    }

    /// <summary>The parsed payload renders as a sealed class with an explicit constructor, documented properties, and the parsed trace mark of its use case.</summary>
    [Fact]
    public void ParsedRendersAsSealedClassWithTraceMarkAndDocumentedMembers()
    {
        var parsed = ParsersRenderer.RenderParsedDotnet(DecimalSpec(required: true));

        Assert.Contains("internal sealed class SubmitExpenseParsed", parsed);
        Assert.DoesNotContain("sealed record", parsed, StringComparison.Ordinal);
        Assert.Contains("/// <implements>use-case/spending.submit-expense#parsed</implements>", parsed);
        Assert.Contains("public SubmitExpenseParsed(decimal amount)", parsed);
        Assert.Contains("/// <param name=\"amount\">The parsed amount value.</param>", parsed);
        Assert.Contains("/// <summary>The parsed amount value.</summary>", parsed);
        Assert.Contains("public decimal Amount { get; init; }", parsed);
    }

    /// <summary>An authored input meaning propagates to both the parsed constructor parameter and the parsed property summary instead of the composed parsed-value sentence.</summary>
    [Fact]
    public void AuthoredMeaningPropagatesToParsedParamAndPropertySummary()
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
                new("amount", "Amount", "decimal", "decimal", "decimal", true, null, [], null, "positive", true, Meaning: "The amount the claimant spent."),
                new("note", "Note", "text", "string?", "string?", false, null, [], null, null, false, Optional: true),
            ],
            []);

        var parsed = ParsersRenderer.RenderParsedDotnet(spec);

        Assert.Contains("/// <param name=\"amount\">The amount the claimant spent.</param>", parsed);
        Assert.Contains("/// <summary>The amount the claimant spent.</summary>", parsed);
        Assert.DoesNotContain("The parsed amount value.", parsed);
        Assert.Contains("/// <param name=\"note\">The parsed note value.</param>", parsed);
        Assert.Contains("/// <summary>The parsed note value.</summary>", parsed);
    }

    /// <summary>Required failure messages open with the indefinite article the field label sound needs.</summary>
    [Fact]
    public void RequiredMessagesUseArticleMatchingLabelSound()
    {
        var consonantParser = ParsersRenderer.RenderParserDotnet(ChoiceSpec(required: true));

        Assert.Contains("A category is required.", consonantParser);

        var vowelSpec = new ParsersRenderer.ParserSpec(
            "use-case/spending.lookup-expense",
            "Lookup expense",
            "query",
            "LookupExpenseQuery",
            "LookupExpenseParsed",
            "LookupExpenseParser",
            "Claimwick.Spending.Application.UseCases.Expenses.LookupExpense",
            "Claimwick.Spending.Application.UseCases.Expenses.LookupExpense.Inputs",
            [
                new("expenseId", "ExpenseId", "id", "string", "ExpenseId", true, "aggregate/spending.expense", [], null, null, true),
            ],
            []);
        var vowelParser = ParsersRenderer.RenderParserDotnet(vowelSpec);

        Assert.Contains("An expense id is required.", vowelParser);
        Assert.DoesNotContain("A expense id is required.", vowelParser);
    }

    /// <summary>Both generated files open with the unified header and drop framework usings their bodies never use.</summary>
    [Fact]
    public void GeneratedFilesTrimUnusedFrameworkUsingsAndUnifyHeader()
    {
        var spec = SessionSpec("session");
        var parsed = ParsersRenderer.RenderParsedDotnet(spec);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", parsed);
        Assert.Contains("// <auto-generated/>", parsed);
        Assert.Contains("#nullable enable", parsed);
        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", parser);
        Assert.Contains("// <auto-generated/>", parser);
        Assert.Contains("#nullable enable", parser);
        Assert.DoesNotContain("using System.Collections.Generic;", parser);
        Assert.DoesNotContain("using System.Globalization;", parser);

        var decimalSpec = new ParsersRenderer.ParserSpec(
            "use-case/spending.submit-expense",
            "Submit Expense",
            "command",
            "SubmitExpenseCommand",
            "SubmitExpenseParsed",
            "SubmitExpenseParser",
            "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense",
            "Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs",
            [
                new("amount", "Amount", "decimal", "decimal", "decimal", true, null, [], null, "positive", true),
            ],
            ["System", "System.Collections.Generic"]);
        var decimalParsed = ParsersRenderer.RenderParsedDotnet(decimalSpec);

        Assert.DoesNotContain("using System;", decimalParsed);
        Assert.DoesNotContain("using System.Collections.Generic;", decimalParsed);
        Assert.Contains("public decimal Amount { get; init; }", decimalParsed);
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
        Assert.Contains("/// <param name=\"expenseId\">The expense.</param>", parsedFile.Content);
        Assert.Contains("/// <summary>The expense.</summary>", parsedFile.Content);
        Assert.Contains("/// <param name=\"category\">Expense category.</param>", parsedFile.Content);
        Assert.Contains("/// <summary>Expense category.</summary>", parsedFile.Content);
        Assert.Contains("/// <param name=\"actingAccountId\">The signed-in account.</param>", parsedFile.Content);
        Assert.Contains("/// <summary>The signed-in account.</summary>", parsedFile.Content);
        Assert.DoesNotContain("The parsed expense id value.", parsedFile.Content);
        Assert.DoesNotContain("The parsed category value.", parsedFile.Content);
        Assert.DoesNotContain("The parsed acting account id value.", parsedFile.Content);
        Assert.Contains(
            "if (!string.IsNullOrWhiteSpace(message.Category) && !AllowedCategoryChoices.Contains(message.Category))",
            parserFile.Content);
        Assert.DoesNotContain("A category is required.", parserFile.Content);
        Assert.DoesNotContain("nameof(message.ActingAccountId)", parserFile.Content);
        Assert.DoesNotContain("message.Category is not null", parserFile.Content);
    }

    /// <summary>A hand-written message property that already carries a strongly typed identifier keeps that identifier on <c>{UseCase}Parsed</c> with the using namespace of the message file instead of the parent aggregate identifier from <c>identifies</c>, and the generated parser compiles and runs against it.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task HandWrittenTypedIdPropertyIsPreservedInParsedFile()
    {
        using var temp = PrepareLibraryFixture(LibraryParsersSyncYaml);
        var moduleFolder = LibraryModuleFolder(temp.Path);

        const string loanCopyIdSource = """
            #nullable enable
            using System;

            namespace Library.Lending.Domain.Loans.Identifiers;

            /// <summary>Loan copy identifier.</summary>
            /// <param name="Value">Raw GUID value.</param>
            public readonly record struct LoanCopyId(Guid Value)
            {
                /// <summary>Creates a new identifier.</summary>
                /// <returns>The created identifier.</returns>
                public static LoanCopyId New() => new(Guid.CreateVersion7());
            }
            """;

        const string commandSource = """
            #nullable enable
            using Library.Lending.Domain.Loans.Identifiers;
            using LiteBus.Commands.Abstractions;

            namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs;

            internal sealed record PlaceLoanHoldCommand(LoanCopyId Copy) : ICommand;
            """;

        var identifiersFolder = Path.Combine(moduleFolder, "Domain", "Loans", "Identifiers");
        Directory.CreateDirectory(identifiersFolder);
        File.WriteAllText(Path.Combine(identifiersFolder, "LoanCopyId.cs"), loanCopyIdSource);

        var inputsFolder = Path.Combine(moduleFolder, "Application", "UseCases", "Loans", "PlaceLoanHold", "Inputs");
        Directory.CreateDirectory(inputsFolder);
        File.WriteAllText(Path.Combine(inputsFolder, "PlaceLoanHoldCommand.cs"), commandSource);

        var model = PlaceLoanHoldModel(temp.Path);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParsed.generated.cs", StringComparison.Ordinal));
        var parserFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParser.generated.cs", StringComparison.Ordinal));

        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", parsedFile.Content);
        Assert.Contains("LoanCopyId Copy", parsedFile.Content);
        Assert.DoesNotContain("LoanId Copy", parsedFile.Content);

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            loanCopyIdSource,
            commandSource,
            parsedFile.Content,
            parserFile.Content);

        var commandType = assembly.GetType("Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs.PlaceLoanHoldCommand")!;
        var loanCopyIdType = assembly.GetType("Library.Lending.Domain.Loans.Identifiers.LoanCopyId")!;
        var parserType = assembly.GetType("Library.Lending.Application.UseCases.Loans.PlaceLoanHold.PlaceLoanHoldParser")!;
        var parser = Activator.CreateInstance(parserType)!;
        var validCopy = loanCopyIdType.GetMethod("New")!.Invoke(null, null)!;
        var defaultCopy = Activator.CreateInstance(loanCopyIdType)!;

        var validOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, validCopy)!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal(validCopy, validOutcome.ParsedValue!.GetType().GetProperty("Copy")!.GetValue(validOutcome.ParsedValue));

        var defaultOutcome = await InvokeParseAsync(parser, Activator.CreateInstance(commandType, defaultCopy)!);
        Assert.False(defaultOutcome.IsValid);
        Assert.Contains(defaultOutcome.Failures, failure => failure.Contains("required", StringComparison.Ordinal));
    }

    /// <summary>A hand-written parser file that does not declare <c>{UseCase}Parsed</c> suppresses only the generated parser: the generated parsed payload is still emitted and the hand-written parser compiles against it.</summary>
    [Fact]
    public void HandWrittenParserWithoutParsedDeclarationStillEmitsParsedFile()
    {
        using var temp = PrepareLibraryFixture(LibraryParsersSyncYaml);
        var useCaseFolder = Path.Combine(LibraryModuleFolder(temp.Path), "Application", "UseCases", "Loans", "PlaceLoanHold");
        Directory.CreateDirectory(useCaseFolder);

        const string handWrittenParserSource = """
            #nullable enable
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs;
            using LiteBus.Commands.Abstractions;
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold;

            internal sealed class PlaceLoanHoldParser : ICommandParser<PlaceLoanHoldCommand, PlaceLoanHoldParsed>
            {
                public Task<ParseResult<PlaceLoanHoldParsed>> ParseAsync(PlaceLoanHoldCommand message, CancellationToken cancellationToken = default) =>
                    throw new System.NotImplementedException();
            }
            """;
        File.WriteAllText(Path.Combine(useCaseFolder, "PlaceLoanHoldParser.cs"), handWrittenParserSource);

        var model = PlaceLoanHoldModel(temp.Path);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParsed.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParser.generated.cs", StringComparison.Ordinal));
        Assert.Contains("LoanId Copy", parsedFile.Content);

        var loanIdNamespace = parsedFile.Content
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.StartsWith("using ", StringComparison.Ordinal) && line.EndsWith("Identifiers;", StringComparison.Ordinal))
            .Select(line => line["using ".Length..^1])
            .Single();

        var loanIdSource =
            "#nullable enable\nusing System;\n\nnamespace " + loanIdNamespace + ";\n\n" +
            "internal readonly record struct LoanId(Guid Value);\n";
        var commandSource =
            "#nullable enable\nusing " + loanIdNamespace + ";\nusing LiteBus.Commands.Abstractions;\n\n" +
            "namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs;\n\n" +
            "internal sealed record PlaceLoanHoldCommand(LoanId Copy) : ICommand;\n";

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            loanIdSource,
            commandSource,
            parsedFile.Content,
            handWrittenParserSource);

        Assert.NotNull(assembly.GetType("Library.Lending.Application.UseCases.Loans.PlaceLoanHold.PlaceLoanHoldParsed"));
    }

    /// <summary>A hand-written parser file that also declares <c>{UseCase}Parsed</c> suppresses both generated files.</summary>
    [Fact]
    public void HandWrittenParserDeclaringParsedSuppressesBothGeneratedFiles()
    {
        using var temp = PrepareLibraryFixture(LibraryParsersSyncYaml);
        var useCaseFolder = Path.Combine(LibraryModuleFolder(temp.Path), "Application", "UseCases", "Loans", "PlaceLoanHold");
        Directory.CreateDirectory(useCaseFolder);
        File.WriteAllText(
            Path.Combine(useCaseFolder, "PlaceLoanHoldParser.cs"),
            """
            #nullable enable
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs;
            using LiteBus.Commands.Abstractions;
            using LiteBus.Messaging.Abstractions;

            namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold;

            internal sealed class PlaceLoanHoldParser : ICommandParser<PlaceLoanHoldCommand, PlaceLoanHoldParsed>
            {
                public Task<ParseResult<PlaceLoanHoldParsed>> ParseAsync(PlaceLoanHoldCommand message, CancellationToken cancellationToken = default) =>
                    throw new System.NotImplementedException();
            }

            internal sealed record PlaceLoanHoldParsed(LoanId Copy);
            """);

        var model = PlaceLoanHoldModel(temp.Path);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParsed.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParser.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>An opaque identifier input whose hand-written command property carries a strongly typed identifier preserves that identifier's namespace in <c>{UseCase}Parsed.generated.cs</c>.</summary>
    [Fact]
    public void OpaqueIdWithHandWrittenTypedIdPropertyImportsItsNamespaceInParsedFile()
    {
        using var temp = PrepareLibraryFixture(LibraryParsersSyncYaml);
        var moduleFolder = LibraryModuleFolder(temp.Path);
        var contractsFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending.Contracts");

        var idDir = Path.Combine(contractsFolder, "Loans", "Identifiers");
        Directory.CreateDirectory(idDir);
        File.WriteAllText(
            Path.Combine(idDir, "ApprovalTicketId.cs"),
            """
            namespace Library.Lending.Contracts.Loans.Identifiers;

            public readonly record struct ApprovalTicketId(System.Guid Value);
            """);

        var inputsDir = Path.Combine(moduleFolder, "Application", "UseCases", "Loans", "ApproveHold", "Inputs");
        Directory.CreateDirectory(inputsDir);
        File.WriteAllText(
            Path.Combine(inputsDir, "ApproveHoldCommand.cs"),
            """
            using Library.Lending.Contracts.Loans.Identifiers;
            using Library.Lending.Domain.Loans.Identifiers;

            namespace Library.Lending.Application.UseCases.Loans.ApproveHold.Inputs;

            internal sealed record ApproveHoldCommand
            {
                public required LoanId LoanId { get; init; }
                public required ApprovalTicketId TicketId { get; init; }
            }
            """);

        var loanAgg = AggregateRecord(temp.Path, "aggregate/lending.loan", "lending");
        var approveHold = UseCaseRecord(
            temp.Path,
            "use-case/lending.approve-hold",
            "lending",
            """
            {
              "title": "Approve Hold",
              "kind": "command",
              "writes": ["aggregate/lending.loan"],
              "inputs": [
                {"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "ticketId", "meaning": "The approval ticket.", "type": "id", "identifies": "term/approval-ticket", "held": "opaque", "required": true, "origin": "claim", "classification": "internal"}
              ]
            }
            """,
            "loans");

        var model = TestModel.Model(TestModel.Config(temp.Path), loanAgg, approveHold);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("ApproveHoldParsed.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Library.Lending.Contracts.Loans.Identifiers;", parsedFile.Content);
        Assert.Contains("ApprovalTicketId TicketId", parsedFile.Content);
    }

    /// <summary>A hand-written command property typed as a list of a cross-module typed identifier imports the Contracts namespace the command file imports in <c>{UseCase}Parsed.generated.cs</c> and in the generated parser, and both generated files compile against the command.</summary>
    [Fact]
    public void HandWrittenListOfCrossModuleTypedIdImportsContractsNamespaceInParsed()
    {
        using var temp = PrepareLibraryFixture(LibraryParsersSyncYaml);
        var moduleFolder = LibraryModuleFolder(temp.Path);

        const string variantIdSource = """
            #nullable enable
            using System;

            namespace Library.Catalog.Contracts.Products.Identifiers;

            /// <summary>Product variant identifier.</summary>
            /// <param name="Value">Raw GUID value.</param>
            public readonly record struct ProductVariantId(Guid Value);
            """;

        var catalogFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Catalog.Contracts", "Products", "Identifiers");
        Directory.CreateDirectory(catalogFolder);
        File.WriteAllText(Path.Combine(catalogFolder, "ProductVariantId.cs"), variantIdSource);

        const string commandSource = """
            #nullable enable
            using System.Collections.Generic;
            using Library.Catalog.Contracts.Products.Identifiers;
            using LiteBus.Commands.Abstractions;

            namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs;

            internal sealed record PlaceLoanHoldCommand(IReadOnlyList<ProductVariantId> VariantIds, string? Category) : ICommand;
            """;

        var inputsFolder = Path.Combine(moduleFolder, "Application", "UseCases", "Loans", "PlaceLoanHold", "Inputs");
        Directory.CreateDirectory(inputsFolder);
        File.WriteAllText(Path.Combine(inputsFolder, "PlaceLoanHoldCommand.cs"), commandSource);

        var loanAgg = AggregateRecord(temp.Path, "aggregate/lending.loan", "lending");
        var placeLoanHold = UseCaseRecord(
            temp.Path,
            "use-case/lending.place-loan-hold",
            "lending",
            """
            {
              "title": "Place Loan Hold",
              "kind": "command",
              "writes": ["aggregate/lending.loan"],
              "inputs": [
                {"name": "variantIds", "meaning": "The product variants.", "type": "list", "items": {"type": "id", "identifies": "term/product-variant", "held": "opaque"}, "required": true, "origin": "caller", "classification": "internal"},
                {"name": "category", "meaning": "Hold category.", "type": "choice", "choices": ["standard", "priority"], "required": true, "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "loans");

        var model = TestModel.Model(TestModel.Config(temp.Path), loanAgg, placeLoanHold);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParsed.generated.cs", StringComparison.Ordinal));
        var parserFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParser.generated.cs", StringComparison.Ordinal));

        Assert.Contains("using Library.Catalog.Contracts.Products.Identifiers;", parsedFile.Content);
        Assert.Contains("IReadOnlyList<ProductVariantId> VariantIds", parsedFile.Content);
        Assert.Contains("using Library.Catalog.Contracts.Products.Identifiers;", parserFile.Content);

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            variantIdSource,
            commandSource,
            parsedFile.Content,
            parserFile.Content);

        Assert.NotNull(assembly.GetType("Library.Lending.Application.UseCases.Loans.PlaceLoanHold.PlaceLoanHoldParsed"));
    }

    /// <summary>A hand-written command property typed with a custom fee record (a list of fee records and a single fee record) imports the namespace the command file imports for that record in <c>{UseCase}Parsed.generated.cs</c> and in the generated parser, and both generated files compile against the command.</summary>
    [Fact]
    public void HandWrittenListOfCustomDtoImportsCommandUsingNamespaceInParsed()
    {
        using var temp = PrepareLibraryFixture(LibraryParsersSyncYaml);
        var moduleFolder = LibraryModuleFolder(temp.Path);

        const string loanIdSource = """
            #nullable enable
            using System;

            namespace Library.Lending.Domain.Loans.Identifiers;

            /// <summary>Loan identifier.</summary>
            /// <param name="Value">Raw GUID value.</param>
            internal readonly record struct LoanId(Guid Value);
            """;

        const string feeSource = """
            #nullable enable

            namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Outputs;

            /// <summary>A fee charged for a loan hold.</summary>
            /// <param name="Amount">The fee amount.</param>
            /// <param name="Label">The fee label.</param>
            internal sealed record LoanHoldFee(decimal Amount, string Label);
            """;

        var identifiersFolder = Path.Combine(moduleFolder, "Domain", "Loans", "Identifiers");
        Directory.CreateDirectory(identifiersFolder);
        File.WriteAllText(Path.Combine(identifiersFolder, "LoanId.cs"), loanIdSource);

        var outputsFolder = Path.Combine(moduleFolder, "Application", "UseCases", "Loans", "PlaceLoanHold", "Outputs");
        Directory.CreateDirectory(outputsFolder);
        File.WriteAllText(Path.Combine(outputsFolder, "LoanHoldFee.cs"), feeSource);

        const string commandSource = """
            #nullable enable
            using System.Collections.Generic;
            using Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Outputs;
            using Library.Lending.Domain.Loans.Identifiers;
            using LiteBus.Commands.Abstractions;

            namespace Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Inputs;

            internal sealed record PlaceLoanHoldCommand(LoanId Copy, IReadOnlyList<LoanHoldFee> Fees, LoanHoldFee? PrimaryFee) : ICommand;
            """;

        var inputsFolder = Path.Combine(moduleFolder, "Application", "UseCases", "Loans", "PlaceLoanHold", "Inputs");
        Directory.CreateDirectory(inputsFolder);
        File.WriteAllText(Path.Combine(inputsFolder, "PlaceLoanHoldCommand.cs"), commandSource);

        var loanAgg = AggregateRecord(temp.Path, "aggregate/lending.loan", "lending");
        var placeLoanHold = UseCaseRecord(
            temp.Path,
            "use-case/lending.place-loan-hold",
            "lending",
            """
            {
              "title": "Place Loan Hold",
              "kind": "command",
              "writes": ["aggregate/lending.loan"],
              "inputs": [
                {"name": "copy", "meaning": "The copy to hold.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "fees", "meaning": "The hold fees.", "type": "list", "items": {"type": "object", "fields": [{"name": "amount", "meaning": "Fee amount.", "type": "decimal", "required": true, "origin": "caller", "classification": "internal"}, {"name": "label", "meaning": "Fee label.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}]}, "required": true, "origin": "caller", "classification": "internal"},
                {"name": "primaryFee", "meaning": "The primary hold fee.", "type": "object", "required": false, "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "loans");

        var model = TestModel.Model(TestModel.Config(temp.Path), loanAgg, placeLoanHold);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParsed.generated.cs", StringComparison.Ordinal));
        var parserFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("PlaceLoanHoldParser.generated.cs", StringComparison.Ordinal));

        Assert.Contains("using Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Outputs;", parsedFile.Content);
        Assert.Contains("IReadOnlyList<LoanHoldFee> Fees", parsedFile.Content);
        Assert.Contains("LoanHoldFee? PrimaryFee", parsedFile.Content);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.PlaceLoanHold.Outputs;", parserFile.Content);

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            loanIdSource,
            feeSource,
            commandSource,
            parsedFile.Content,
            parserFile.Content);

        Assert.NotNull(assembly.GetType("Library.Lending.Application.UseCases.Loans.PlaceLoanHold.PlaceLoanHoldParsed"));
    }

    /// <summary>A plain pass-through required <c>text</c> field whose command property is already non-nullable <c>string</c> with no shape emits no duplicate required check in the parser, leaving declarative validation codes to the validator stage.</summary>
    [Fact]
    public void PlainPassThroughTextFieldLeavesRequiredValidationToValidator()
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
                new("expenseId", "ExpenseId", "id", "string", "ExpenseId", true, "aggregate/spending.expense", [], null, null, true),
                new("title", "Title", "text", "string", "string", true, null, [], null, null, false),
            ],
            ["Claimwick.Spending.Domain.Expenses.Identifiers"]);

        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.DoesNotContain("A title is required.", parser);
        Assert.DoesNotContain("string.IsNullOrWhiteSpace(message.Title)", parser);
        Assert.Contains("message.Title", parser);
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

    /// <summary>A required date read from a raw string fails blank input as required with the plain article message (no property prefix), fails an unparsable value as invalid-date, and accepts a valid date.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredDateFromStringSourceRejectsBlankAndInvalidDate()
    {
        var spec = DateSpec("date", "string?", "DateOnly", required: true);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("\"A from is required.\"", parser);
        Assert.DoesNotContain("From: A from is required.", parser);

        const string messageSource = """
            #nullable enable
            using System;
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            internal sealed record SubmitExpenseCommand(string? From) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            parser);

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parseParser = Activator.CreateInstance(parserType)!;

        var blankOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, "")!);
        Assert.False(blankOutcome.IsValid);
        Assert.Contains(blankOutcome.Failures, failure => failure.Contains("From|required|A from is required.", StringComparison.Ordinal));

        var invalidOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, "not-a-date")!);
        Assert.False(invalidOutcome.IsValid);
        Assert.Contains(invalidOutcome.Failures, failure => failure.Contains("From|invalid-date|", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, "2026-03-01")!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal(new DateOnly(2026, 3, 1), validOutcome.ParsedValue!.GetType().GetProperty("From")!.GetValue(validOutcome.ParsedValue));
    }

    /// <summary>A required date already typed as <c>DateOnly</c> passes a real date and rejects <c>default(DateOnly)</c> as required: the default is the absent sentinel on a non-nullable source.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredDateFromTypedDateOnlySourceRejectsDefault()
    {
        var spec = DateSpec("date", "DateOnly", "DateOnly", required: true);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("if (message.From == default)", parser);
        Assert.Contains("\"A from is required.\"", parser);

        const string messageSource = """
            #nullable enable
            using System;
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            internal sealed record SubmitExpenseCommand(DateOnly From) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            parser);

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parseParser = Activator.CreateInstance(parserType)!;

        var defaultOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, default(DateOnly))!);
        Assert.False(defaultOutcome.IsValid);
        Assert.Contains(defaultOutcome.Failures, failure => failure.Contains("From|required|A from is required.", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, new DateOnly(2026, 3, 1))!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal(new DateOnly(2026, 3, 1), validOutcome.ParsedValue!.GetType().GetProperty("From")!.GetValue(validOutcome.ParsedValue));
    }

    /// <summary>A required timestamp already typed as <c>DateTimeOffset</c> passes a real instant and rejects <c>default(DateTimeOffset)</c> as required.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredDateTimeFromTypedSourceRejectsDefault()
    {
        var spec = DateSpec("date-time", "DateTimeOffset", "DateTimeOffset", required: true);

        const string messageSource = """
            #nullable enable
            using System;
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            internal sealed record SubmitExpenseCommand(DateTimeOffset At) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            ParsersRenderer.RenderParserDotnet(spec));

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parseParser = Activator.CreateInstance(parserType)!;
        var validInstant = new DateTimeOffset(2026, 3, 1, 10, 30, 0, TimeSpan.Zero);

        var defaultOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, default(DateTimeOffset))!);
        Assert.False(defaultOutcome.IsValid);
        Assert.Contains(defaultOutcome.Failures, failure => failure.Contains("At|required|", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, validInstant)!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal(validInstant, validOutcome.ParsedValue!.GetType().GetProperty("At")!.GetValue(validOutcome.ParsedValue));
    }

    /// <summary>An optional date on a non-nullable typed source treats <c>default(DateOnly)</c> as absent (null) instead of a year-one date, and passes a real date through.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task OptionalDateFromTypedNonNullableSourceTreatsDefaultAsAbsent()
    {
        var spec = DateSpec("date", "DateOnly", "DateOnly?", required: false);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("message.From == default ? null : message.From", parser);

        const string messageSource = """
            #nullable enable
            using System;
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            internal sealed record SubmitExpenseCommand(DateOnly From) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            parser);

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parseParser = Activator.CreateInstance(parserType)!;

        var absentOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, default(DateOnly))!);
        Assert.True(absentOutcome.IsValid, string.Join("; ", absentOutcome.Failures));
        Assert.Null(absentOutcome.ParsedValue!.GetType().GetProperty("From")!.GetValue(absentOutcome.ParsedValue));

        var validOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, new DateOnly(2026, 3, 1))!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal(new DateOnly(2026, 3, 1), validOutcome.ParsedValue!.GetType().GetProperty("From")!.GetValue(validOutcome.ParsedValue));
    }

    /// <summary>A required inline choice read from a string rejects an unknown value as invalid-choice and a blank value as required.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredChoiceFromStringRejectsUnknownValue()
    {
        var spec = ChoiceSpec(required: true);

        const string messageSource = """
            #nullable enable
            using LiteBus.Commands.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            internal sealed record SubmitExpenseCommand(string? Category) : ICommand;
            """;

        var assembly = CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            messageSource,
            ParsersRenderer.RenderParsedDotnet(spec),
            ParsersRenderer.RenderParserDotnet(spec));

        var commandType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parseParser = Activator.CreateInstance(parserType)!;

        var blankOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, "")!);
        Assert.False(blankOutcome.IsValid);
        Assert.Contains(blankOutcome.Failures, failure => failure.Contains("Category|required|A category is required.", StringComparison.Ordinal));

        var unknownOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, "crypto")!);
        Assert.False(unknownOutcome.IsValid);
        Assert.Contains(unknownOutcome.Failures, failure => failure.Contains("Category|invalid-choice|", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(parseParser, Activator.CreateInstance(commandType, "travel")!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
    }

    /// <summary>A required closed-set input read from a string rejects an unknown code as invalid-choice, a blank code as required, and converts a known code through TryFromCode.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredClosedSetFromStringRejectsUnknownValue()
    {
        var spec = ClosedSetSpec("string?", "ExpenseCategory", required: true);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(string? Category) : ICommand;");

        var travelOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), "travel")!);
        Assert.True(travelOutcome.IsValid, string.Join("; ", travelOutcome.Failures));
        Assert.Equal("travel", CategoryCode(travelOutcome.ParsedValue));

        var unknownOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), "crypto")!);
        Assert.False(unknownOutcome.IsValid);
        Assert.Contains(unknownOutcome.Failures, failure => failure.Contains("Category|invalid-choice|", StringComparison.Ordinal));

        var blankOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), "")!);
        Assert.False(blankOutcome.IsValid);
        Assert.Contains(blankOutcome.Failures, failure => failure.Contains("Category|required|A category is required.", StringComparison.Ordinal));
    }

    /// <summary>An optional closed-set input read from a string accepts a blank code as null and rejects an unknown code as invalid-choice.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task OptionalClosedSetFromStringRejectsUnknownValue()
    {
        var spec = ClosedSetSpec("string?", "ExpenseCategory?", required: false);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(string? Category) : ICommand;");

        var blankOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), "")!);
        Assert.True(blankOutcome.IsValid, string.Join("; ", blankOutcome.Failures));
        Assert.Null(blankOutcome.ParsedValue!.GetType().GetProperty("Category")!.GetValue(blankOutcome.ParsedValue));

        var unknownOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), "crypto")!);
        Assert.False(unknownOutcome.IsValid);
        Assert.Contains(unknownOutcome.Failures, failure => failure.Contains("Category|invalid-choice|", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), "meals")!);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal("meals", CategoryCode(validOutcome.ParsedValue));
    }

    /// <summary>A required closed-set input that already carries the closed-set type re-validates its code: a forged instance outside the set fails as invalid-choice and a known case passes.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredClosedSetFromTypedSourceRejectsForgedInstance()
    {
        var spec = ClosedSetSpec("ExpenseCategory", "ExpenseCategory", required: true);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("ExpenseCategory.TryFromCode(message.Category.Code, out _)", parser);
        Assert.Contains("\"invalid-choice\"", parser);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(ExpenseCategory Category) : ICommand;");

        var forgedOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, ForgedCategory(assembly)));
        Assert.False(forgedOutcome.IsValid);
        Assert.Contains(forgedOutcome.Failures, failure => failure.Contains("Category|invalid-choice|", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, TravelCategory(assembly)));
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal("travel", CategoryCode(validOutcome.ParsedValue));
    }

    /// <summary>A required closed-set input on a nullable typed source rejects null as required and re-validates a present forged instance as invalid-choice.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task RequiredClosedSetFromNullableTypedSourceRejectsNullAndForged()
    {
        var spec = ClosedSetSpec("ExpenseCategory?", "ExpenseCategory", required: true);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(ExpenseCategory? Category) : ICommand;");

        var nullOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), [null])!);
        Assert.False(nullOutcome.IsValid);
        Assert.Contains(nullOutcome.Failures, failure => failure.Contains("Category|required|A category is required.", StringComparison.Ordinal));

        var forgedOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, ForgedCategory(assembly)));
        Assert.False(forgedOutcome.IsValid);
        Assert.Contains(forgedOutcome.Failures, failure => failure.Contains("Category|invalid-choice|", StringComparison.Ordinal));
    }

    /// <summary>An optional closed-set input that already carries the closed-set type accepts null as absent, passes a known case, and rejects a forged instance as invalid-choice.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task OptionalClosedSetFromTypedSourceRejectsForgedInstance()
    {
        var spec = ClosedSetSpec("ExpenseCategory?", "ExpenseCategory?", required: false);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("ExpenseCategory.TryFromCode", parser);
        Assert.Contains("\"invalid-choice\"", parser);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(ExpenseCategory? Category) : ICommand;");

        var nullOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), [null])!);
        Assert.True(nullOutcome.IsValid, string.Join("; ", nullOutcome.Failures));
        Assert.Null(nullOutcome.ParsedValue!.GetType().GetProperty("Category")!.GetValue(nullOutcome.ParsedValue));

        var forgedOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, ForgedCategory(assembly)));
        Assert.False(forgedOutcome.IsValid);
        Assert.Contains(forgedOutcome.Failures, failure => failure.Contains("Category|invalid-choice|", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, TravelCategory(assembly)));
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal("travel", CategoryCode(validOutcome.ParsedValue));
    }

    /// <summary>An inline choice whose source already carries a typed closed-set value emits no string choice APIs (which would not compile), passes a known case through, and fails a missing required value on a nullable source.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task InlineChoiceFromTypedSourcePassesThroughWithoutStringApis()
    {
        var spec = TypedInlineChoiceSpec("ExpenseCategory", "ExpenseCategory", required: true);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.DoesNotContain("string.IsNullOrWhiteSpace(message.Category)", parser);
        Assert.DoesNotContain("AllowedCategoryChoices.Contains(message.Category)", parser);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(ExpenseCategory Category) : ICommand;");

        var validOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, TravelCategory(assembly)));
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.Equal("travel", CategoryCode(validOutcome.ParsedValue));

        var nullableSpec = TypedInlineChoiceSpec("ExpenseCategory?", "ExpenseCategory?", required: true);
        var nullableParser = ParsersRenderer.RenderParserDotnet(nullableSpec);

        Assert.Contains("if (message.Category is null)", nullableParser);
        Assert.Contains("\"required\"", nullableParser);
    }

    /// <summary>A bare choice input on a nullable typed source fails null as required instead of emitting a string blank check that would not compile.</summary>
    /// <returns>A task that completes when the assertions finish.</returns>
    [Fact]
    public async Task BareChoiceFromNullableTypedSourceRejectsNullAsRequired()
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
                new("category", "Category", "choice", "ExpenseCategory?", "ExpenseCategory?", true, null, [], null, null, true),
            ],
            ["Claimwick.Spending.Domain.Expenses.Values"]);

        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("if (message.Category is null)", parser);
        Assert.DoesNotContain("string.IsNullOrWhiteSpace(message.Category)", parser);

        var assembly = CompileClosedSetProbe(spec, "internal sealed record SubmitExpenseCommand(ExpenseCategory? Category) : ICommand;");

        var nullOutcome = await InvokeParseAsync(
            ClosedSetParser(assembly), Activator.CreateInstance(ClosedSetCommandType(assembly), [null])!);
        Assert.False(nullOutcome.IsValid);
        Assert.Contains(nullOutcome.Failures, failure => failure.Contains("Category|required|A category is required.", StringComparison.Ordinal));

        var validOutcome = await InvokeParseAsync(ClosedSetParser(assembly), ClosedSetCommand(assembly, TravelCategory(assembly)));
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
    }

    private const string ExpenseCategorySource = """
        #nullable enable

        namespace Claimwick.Spending.Domain.Expenses.Values;

        /// <summary>Expense category closed set.</summary>
        /// <param name="Code">The category code.</param>
        public abstract record ExpenseCategory(string Code)
        {
            /// <summary>The travel category.</summary>
            public static ExpenseCategory Travel => new TravelCategory();

            /// <summary>The meals category.</summary>
            public static ExpenseCategory Meals => new MealsCategory();

            /// <summary>Resolves a code to its category case.</summary>
            /// <param name="code">The category code to resolve.</param>
            /// <param name="value">The resolved category when the code is in the closed set.</param>
            /// <returns>True when the code resolves to a category case; otherwise false.</returns>
            public static bool TryFromCode(string? code, out ExpenseCategory? value)
            {
                switch (code)
                {
                    case "travel":
                        value = Travel;
                        return true;
                    case "meals":
                        value = Meals;
                        return true;
                    default:
                        value = null;
                        return false;
                }
            }

            /// <summary>The travel category case.</summary>
            private sealed record TravelCategory() : ExpenseCategory("travel");

            /// <summary>The meals category case.</summary>
            private sealed record MealsCategory() : ExpenseCategory("meals");
        }

        /// <summary>A forged category outside the closed set.</summary>
        /// <param name="Code">The forged code.</param>
        public sealed record ForgedExpenseCategory(string Code) : ExpenseCategory(Code);
        """;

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

    private static ParsersRenderer.ParserSpec DateSpec(string yamlType, string sourceType, string targetType, bool required) => new(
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
                yamlType == "date-time" ? "at" : "from",
                yamlType == "date-time" ? "At" : "From",
                yamlType,
                sourceType,
                targetType,
                required,
                null,
                [],
                null,
                null,
                true,
                Optional: !required),
        ],
        []);

    private static ParsersRenderer.ParserSpec ClosedSetSpec(string sourceType, string targetType, bool required) => new(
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
                sourceType,
                targetType,
                required,
                null,
                ["travel", "meals"],
                null,
                null,
                true,
                ClosedSetType: "ExpenseCategory",
                ClosedSetNamespace: "Claimwick.Spending.Domain.Expenses.Values",
                Optional: !required),
        ],
        []);

    private static ParsersRenderer.ParserSpec TypedInlineChoiceSpec(string sourceType, string targetType, bool required) => new(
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
                sourceType,
                targetType,
                required,
                null,
                ["travel", "meals"],
                null,
                null,
                true,
                Optional: !required),
        ],
        ["Claimwick.Spending.Domain.Expenses.Values"]);

    private static Assembly CompileClosedSetProbe(ParsersRenderer.ParserSpec spec, string commandRecord) =>
        CompileProbe(
            "ParsersPrecisionProbe",
            ParserTestContracts,
            ExpenseCategorySource,
            "#nullable enable\nusing Claimwick.Spending.Domain.Expenses.Values;\nusing LiteBus.Commands.Abstractions;\n\nnamespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;\n\n" + commandRecord + "\n",
            ParsersRenderer.RenderParsedDotnet(spec),
            ParsersRenderer.RenderParserDotnet(spec));

    private static object ClosedSetParser(Assembly assembly) =>
        Activator.CreateInstance(assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!)!;

    private static Type ClosedSetCommandType(Assembly assembly) =>
        assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;

    private static object ClosedSetCommand(Assembly assembly, object category) =>
        Activator.CreateInstance(ClosedSetCommandType(assembly), category)!;

    private static object ForgedCategory(Assembly assembly) =>
        Activator.CreateInstance(
            assembly.GetType("Claimwick.Spending.Domain.Expenses.Values.ForgedExpenseCategory")!,
            "crypto")!;

    private static object TravelCategory(Assembly assembly) =>
        assembly.GetType("Claimwick.Spending.Domain.Expenses.Values.ExpenseCategory")!
            .GetProperty("Travel")!
            .GetValue(null)!;

    private static string? CategoryCode(object? parsedValue)
    {
        var category = parsedValue!.GetType().GetProperty("Category")!.GetValue(parsedValue);
        return category?.GetType().GetProperty("Code")!.GetValue(category) as string;
    }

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

    private static TempFolder PrepareLibraryFixture(string syncYaml)
    {
        var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "\n" + syncYaml.TrimEnd() + "\n");
        return temp;
    }

    /// <summary>The Library.Lending module folder of one prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute module folder path.</returns>
    private static string LibraryModuleFolder(string root) =>
        Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending");

    /// <summary>Builds the model holding the loan aggregate and the place-loan-hold command whose copy input identifies the loan.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The built model.</returns>
    private static ProjectModel PlaceLoanHoldModel(string root)
    {
        var loanAgg = AggregateRecord(root, "aggregate/lending.loan", "lending");
        var placeLoanHold = UseCaseRecord(
            root,
            "use-case/lending.place-loan-hold",
            "lending",
            """
            {
              "title": "Place Loan Hold",
              "kind": "command",
              "writes": ["aggregate/lending.loan"],
              "inputs": [
                {"name": "copy", "meaning": "The copy to hold.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "loans");

        return TestModel.Model(TestModel.Config(root), loanAgg, placeLoanHold);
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
