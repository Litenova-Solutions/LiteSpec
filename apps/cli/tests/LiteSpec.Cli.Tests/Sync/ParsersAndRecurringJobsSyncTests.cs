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
///     Proves <c>litespec sync</c> emits <c>parsers</c> (<c>{UseCase}Parsed.generated.cs</c>
///     + <c>{UseCase}Parser.generated.cs</c>) and <c>recurring-jobs</c>
///     (<c>{Job}RecurringRegistration.generated.cs</c> + per-tenant <c>{Job}BatchSource.generated.cs</c>),
///     skips plain-primitive use cases cleanly, honors non-partial suppression with audit reporting,
///     honors <see cref="SyncPlan.SyncBuildOptions.BypassSuppression"/> and
///     <see cref="SyncPlan.SyncBuildOptions.DeletedPaths"/>, and compiles cleanly with zero warnings.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class ParsersAndRecurringJobsSyncTests
{
    private const string SharedTestContracts = """
        #pragma warning disable CS1591
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Messaging.Abstractions
        {
            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
            public sealed class MessageContractAttribute(string name, int version) : Attribute
            {
                public string Name { get; } = name;
                public int Version { get; } = version;
            }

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
                public static ParseResult<TParsed>.Invalid Invalid<TParsed>(string message, string? member = null, string? code = null) =>
                    new([new ValidationFailure(message, member, code)]);
            }

            public interface IMessageParser { }

            public interface IMessageParser<in TMessage, TParsed> : IMessageParser
                where TMessage : notnull
            {
                Task<ParseResult<TParsed>> ParseAsync(TMessage message, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteBus.Commands
        {
            public sealed class CommandModuleBuilder { }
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

        namespace LiteBus.Queries.Abstractions
        {
            using LiteBus.Messaging.Abstractions;

            public interface IQuery { }
            public interface IQuery<out TResult> : IQuery { }

            public interface IQueryParser<in TQuery, TParsed> : IMessageParser<TQuery, TParsed>
                where TQuery : IQuery
            {
            }
        }

        namespace LiteBus.Commands.Recurring
        {
            using LiteBus.Commands;
            using LiteBus.Commands.Abstractions;

            public interface ISchedule { }

            public sealed class RecurringCommandHostOptions
            {
                public bool Enabled { get; set; }
                public TimeSpan Interval { get; set; }
                public ISchedule? Schedule { get; set; }
                public bool RequireLease { get; set; }
                public string? LeaseName { get; set; }
                public TimeSpan ErrorBackoff { get; set; }
            }

            public interface IRecurringTenantSource
            {
                IAsyncEnumerable<string> GetTenantsAsync(CancellationToken cancellationToken);
            }

            public sealed record RecurringCommandBatch<TCommand>
                where TCommand : ICommand
            {
                public required IReadOnlyList<TCommand> Items { get; init; }
                public bool HasMoreWork { get; init; }

                public static RecurringCommandBatch<TCommand> From(IReadOnlyList<TCommand> commands, bool hasMoreWork = false) =>
                    new() { Items = commands, HasMoreWork = hasMoreWork };
            }

            public interface IRecurringCommandBatchSource
            {
            }

            public interface IRecurringCommandBatchSource<TCommand> : IRecurringCommandBatchSource
                where TCommand : ICommand
            {
                Task<RecurringCommandBatch<TCommand>> CreateBatchAsync(CancellationToken cancellationToken = default);
            }

            public static class CommandModuleBuilderRecurringExtensions
            {
                public static readonly List<(Type? SourceOrCommand, RecurringCommandHostOptions Options, Func<object>? Factory)> Recorded = [];

                public static CommandModuleBuilder AddRecurring<TCommand>(
                    this CommandModuleBuilder builder,
                    Func<TCommand> commandFactory,
                    Action<RecurringCommandHostOptions>? configure = null)
                    where TCommand : notnull
                {
                    var options = new RecurringCommandHostOptions();
                    configure?.Invoke(options);
                    Recorded.Add((typeof(TCommand), options, () => commandFactory()));
                    return builder;
                }

                public static CommandModuleBuilder AddRecurringBatch<TSource>(
                    this CommandModuleBuilder builder,
                    Action<RecurringCommandHostOptions>? configure = null)
                    where TSource : class, IRecurringCommandBatchSource
                {
                    var options = new RecurringCommandHostOptions();
                    configure?.Invoke(options);
                    Recorded.Add((typeof(TSource), options, null));
                    return builder;
                }
            }
        }

        namespace LiteBus.Commands.Recurring.Schedules.Cron
        {
            using LiteBus.Commands.Recurring;

            public sealed record StubCronSchedule(string Expression, TimeZoneInfo Zone) : ISchedule;

            public static class CronSchedules
            {
                public static ISchedule FromExpression(string expression, TimeZoneInfo zone) => new StubCronSchedule(expression, zone);
            }
        }

        namespace Claimwick.Kernel.Values
        {
            public interface ITypedId
            {
                Guid Value { get; }
            }

            public readonly record struct Money(decimal Amount, string Currency);
        }
        """;

    [Fact]
    public async Task ParsersGenerateCompileAndExecuteForTypedIdsClosedSetsDatesMonthsDecimalsAndShapes()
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
                {"name": "category", "meaning": "Expense category.", "type": "choice", "choices": ["travel", "meals", "supplies"], "required": true, "origin": "caller", "classification": "internal"},
                {"name": "incurredOn", "meaning": "Date incurred.", "type": "date", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "amount", "meaning": "Claimed amount.", "type": "decimal", "sign": "positive", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "periodMonth", "meaning": "Accounting month.", "type": "text", "shape": "shape/spending.period-month", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "note", "meaning": "Optional note.", "type": "text", "required": false, "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "expenses");
        var plainPing = UseCaseRecord(
            temp.Path,
            "use-case/spending.ping-service",
            "spending",
            """
            {
              "title": "Ping Service",
              "kind": "query",
              "inputs": [
                {"name": "label", "meaning": "Caller label.", "type": "text", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "limit", "meaning": "Max count.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}
              ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), expenseAgg, submitExpense, plainPing);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.Contains("PingService", StringComparison.Ordinal)
            && (file.AbsolutePath.EndsWith("Parser.generated.cs", StringComparison.Ordinal)
                || file.AbsolutePath.EndsWith("Parsed.generated.cs", StringComparison.Ordinal)));

        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParsed.generated.cs", StringComparison.Ordinal));
        var parserFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParser.generated.cs", StringComparison.Ordinal));

        Assert.Contains("Application/UseCases/Expenses/SubmitExpense/SubmitExpenseParsed.generated.cs", parsedFile.AbsolutePath.Replace('\\', '/'));
        Assert.Contains("Application/UseCases/Expenses/SubmitExpense/SubmitExpenseParser.generated.cs", parserFile.AbsolutePath.Replace('\\', '/'));
        Assert.Contains("internal sealed class SubmitExpenseParsed", parsedFile.Content);
        Assert.Contains("/// <implements>use-case/spending.submit-expense#parsed</implements>", parsedFile.Content);
        Assert.DoesNotContain("sealed record", parsedFile.Content, StringComparison.Ordinal);
        Assert.Contains("DateOnly PeriodMonth", parsedFile.Content);
        Assert.Contains("internal sealed class SubmitExpenseParser : ICommandParser<SubmitExpenseCommand, SubmitExpenseParsed>", parserFile.Content);
        Assert.DoesNotContain("ParseAdditional", parserFile.Content);
        Assert.DoesNotContain("partial", parserFile.Content);
        Assert.DoesNotContain("partial", parsedFile.Content);

        var sources = new List<string> { SharedTestContracts, parsedFile.Content, parserFile.Content };
        sources.AddRange(supportFiles
            .Where(file => file.AbsolutePath.EndsWith("ExpenseId.generated.cs", StringComparison.Ordinal)
                || (file.AbsolutePath.Contains("SubmitExpense", StringComparison.Ordinal)
                    && (file.AbsolutePath.EndsWith("Command.generated.cs", StringComparison.Ordinal)
                        || file.AbsolutePath.EndsWith("Result.generated.cs", StringComparison.Ordinal))))
            .Select(file => file.Content));

        var assembly = CompileProbe("ParsersProbe", sources.ToArray());
        var expenseIdType = assembly.GetType("Claimwick.Spending.Domain.Expenses.Identifiers.ExpenseId")!;
        var validId = expenseIdType.GetMethod("New")!.Invoke(null, null)!;
        var emptyId = Activator.CreateInstance(expenseIdType)!;
        var cmdType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs.SubmitExpenseCommand")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.SubmitExpenseParser")!;
        var parser = Activator.CreateInstance(parserType)!;

        // Valid inputs -> ParseResult<SubmitExpenseParsed>.Valid
        var validCmd = Activator.CreateInstance(
            cmdType,
            validId,
            "travel",
            new DateOnly(2026, 4, 15),
            42.50m,
            "2026-04",
            "train ticket")!;
        var validOutcome = await InvokeParseAsync(parser, validCmd);
        Assert.True(validOutcome.IsValid, string.Join("; ", validOutcome.Failures));
        Assert.NotNull(validOutcome.ParsedValue);
        Assert.Equal(
            new DateOnly(2026, 4, 1),
            validOutcome.ParsedValue!.GetType().GetProperty("PeriodMonth")!.GetValue(validOutcome.ParsedValue));

        // Invalid inputs -> ParseResult<SubmitExpenseParsed>.Invalid with field error codes
        var invalidCmd = Activator.CreateInstance(
            cmdType,
            emptyId,
            "crypto",
            default(DateOnly),
            -5m,
            "not-a-month",
            null)!;
        var invalidOutcome = await InvokeParseAsync(parser, invalidCmd);
        Assert.False(invalidOutcome.IsValid);
        Assert.Contains(invalidOutcome.Failures, failure => failure.PropertyName == "ExpenseId" && failure.ErrorCode == "required");
        Assert.Contains(invalidOutcome.Failures, failure => failure.PropertyName == "Category" && failure.ErrorCode == "invalid-choice");
        Assert.Contains(invalidOutcome.Failures, failure => failure.PropertyName == "IncurredOn" && failure.ErrorCode == "required");
        Assert.Contains(invalidOutcome.Failures, failure => failure.PropertyName == "Amount" && failure.ErrorCode == "out-of-range");
        Assert.Contains(invalidOutcome.Failures, failure => failure.PropertyName == "PeriodMonth" && failure.ErrorCode == "invalid-month");
    }

    [Fact]
    public async Task QueryParserConvertsRawStringInputsToTypedValues()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: typed-ids
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: parsers
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var queryFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "UseCases", "Expenses", "LookupExpense", "Inputs");
        Directory.CreateDirectory(queryFolder);
        var rawQuerySource = """
            #nullable enable
            using LiteBus.Queries.Abstractions;

            namespace Claimwick.Spending.Application.UseCases.Expenses.LookupExpense.Inputs;

            internal sealed record LookupExpenseQuery(string ExpenseId, string FromDate, string MinAmount) : IQuery<string>;
            """;
        File.WriteAllText(Path.Combine(queryFolder, "LookupExpenseQuery.cs"), rawQuerySource);

        var expenseAgg = AggregateRecord(temp.Path, "aggregate/spending.expense", "spending");
        var lookupQuery = UseCaseRecord(
            temp.Path,
            "use-case/spending.lookup-expense",
            "spending",
            """
            {
              "title": "Lookup Expense",
              "kind": "query",
              "reads": ["aggregate/spending.expense"],
              "inputs": [
                {"name": "expenseId", "meaning": "Expense identifier.", "type": "id", "identifies": "aggregate/spending.expense", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "fromDate", "meaning": "Start date.", "type": "date", "required": true, "origin": "caller", "classification": "internal"},
                {"name": "minAmount", "meaning": "Minimum amount.", "type": "decimal", "required": true, "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "expenses");

        var model = TestModel.Model(TestModel.Config(temp.Path), expenseAgg, lookupQuery);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();

        Assert.Empty(plan.Errors);
        var parsedFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LookupExpenseParsed.generated.cs", StringComparison.Ordinal));
        var parserFile = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("LookupExpenseParser.generated.cs", StringComparison.Ordinal));
        Assert.Contains("internal sealed class LookupExpenseParser : IQueryParser<LookupExpenseQuery, LookupExpenseParsed>", parserFile.Content);

        var sources = new List<string> { SharedTestContracts, rawQuerySource, parsedFile.Content, parserFile.Content };
        sources.AddRange(supportFiles
            .Where(file => file.AbsolutePath.EndsWith("ExpenseId.generated.cs", StringComparison.Ordinal))
            .Select(file => file.Content));

        var assembly = CompileProbe("QueryParserProbe", sources.ToArray());
        var queryType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.LookupExpense.Inputs.LookupExpenseQuery")!;
        var parserType = assembly.GetType("Claimwick.Spending.Application.UseCases.Expenses.LookupExpense.LookupExpenseParser")!;
        var parser = Activator.CreateInstance(parserType)!;

        var rawGuid = Guid.CreateVersion7();
        var validQuery = Activator.CreateInstance(queryType, rawGuid.ToString(), "2026-03-01", "19.95")!;
        var valid = await InvokeParseAsync(parser, validQuery);
        Assert.True(valid.IsValid, string.Join("; ", valid.Failures));
        Assert.Equal(new DateOnly(2026, 3, 1), valid.ParsedValue!.GetType().GetProperty("FromDate")!.GetValue(valid.ParsedValue));
        Assert.Equal(19.95m, valid.ParsedValue.GetType().GetProperty("MinAmount")!.GetValue(valid.ParsedValue));

        var invalidQuery = Activator.CreateInstance(queryType, "bad-guid", "nope", "abc")!;
        var invalid = await InvokeParseAsync(parser, invalidQuery);
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Failures, failure => failure.PropertyName == "ExpenseId" && failure.ErrorCode == "invalid-id");
        Assert.Contains(invalid.Failures, failure => failure.PropertyName == "FromDate" && failure.ErrorCode == "invalid-date");
        Assert.Contains(invalid.Failures, failure => failure.PropertyName == "MinAmount" && failure.ErrorCode == "invalid-decimal");
    }

    /// <summary>The parsed record imports the Inputs namespace for every nested object and list-row DTO type its fields carry, and both generated types stay sealed and non-partial.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ParsedRecordImportsInputsNamespaceForNestedAndRowTypes()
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
                new("note", "Note", "text", "string?", "string?", false, null, [], null, null, false),
            ],
            []);

        var parsed = ParsersRenderer.RenderParsedDotnet(spec);
        var parser = ParsersRenderer.RenderParserDotnet(spec);

        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;", parsed);
        Assert.Contains("using System.Collections.Generic;", parsed);
        Assert.Contains("internal sealed class BorrowCopyParsed", parsed);
        Assert.Contains("/// <implements>use-case/lending.borrow-copy#parsed</implements>", parsed);
        Assert.DoesNotContain("sealed record", parsed, StringComparison.Ordinal);
        Assert.Contains("IReadOnlyList<BorrowCopyCommandLineRow> Lines", parsed);
        Assert.Contains("BorrowCopyCommandAddress? Address", parsed);
        Assert.DoesNotContain("partial", parsed);
        Assert.Contains("using Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;", parser);
        Assert.Contains("internal sealed class BorrowCopyParser : ICommandParser<BorrowCopyCommand, BorrowCopyParsed>", parser);
        Assert.DoesNotContain("partial", parser);
    }

    [Fact]
    public void ParsersHonorSuppressionAuditBypassAndDeletedPaths()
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

        var useCaseFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "UseCases", "Expenses", "SubmitExpense");
        Directory.CreateDirectory(useCaseFolder);
        var suppressorPath = Path.Combine(useCaseFolder, "SubmitExpenseParser.cs");
        File.WriteAllText(
            suppressorPath,
            """
            using System.Threading;
            using System.Threading.Tasks;
            using LiteBus.Commands.Abstractions;
            using LiteBus.Messaging.Abstractions;
            using Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense.Inputs;

            namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense;

            internal sealed class SubmitExpenseParser : ICommandParser<SubmitExpenseCommand, SubmitExpenseParsed>
            {
                public Task<ParseResult<SubmitExpenseParsed>> ParseAsync(SubmitExpenseCommand message, CancellationToken cancellationToken = default) =>
                    throw new System.NotImplementedException();
            }

            internal sealed record SubmitExpenseParsed(string Category);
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
                {"name": "category", "meaning": "Expense category.", "type": "choice", "choices": ["travel", "meals"], "required": true, "origin": "caller", "classification": "internal"}
              ]
            }
            """,
            "expenses");

        var model = TestModel.Model(TestModel.Config(temp.Path), expenseAgg, submitExpense);

        // 1. Suppressed by non-partial hand-written parser -> audit sink records suppressed entry.
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressedPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers", AuditSink: audit));
        Assert.DoesNotContain(suppressedPlan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParser.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(suppressedPlan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParsed.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Kind == "parsers"
            && entry.Status == "suppressed"
            && entry.RecordId == "use-case/spending.submit-expense"
            && entry.TargetPath.EndsWith("SubmitExpenseParser.generated.cs", StringComparison.Ordinal)
            && entry.SuppressorPath is not null
            && entry.SuppressorPath.EndsWith("SubmitExpenseParser.cs", StringComparison.Ordinal));

        // 2. BypassSuppression emits both files despite hand-written suppressor.
        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers", BypassSuppression: true));
        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParser.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParsed.generated.cs", StringComparison.Ordinal));

        // 3. DeletedPaths causes normal build (BypassSuppression: false) to treat suppressor as removed.
        var deletedPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "parsers", DeletedPaths: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(suppressorPath) }));
        Assert.Contains(deletedPlan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParser.generated.cs", StringComparison.Ordinal));
        Assert.Contains(deletedPlan.Files, file => file.AbsolutePath.EndsWith("SubmitExpenseParsed.generated.cs", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RecurringJobsGenerateCompileAndExecuteForSingleCommandAndPerTenantBatchSource()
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
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var tenantAgg = AggregateRecord(temp.Path, "aggregate/spending.tenant", "spending");
        var closeDraftsCmd = UseCaseRecord(
            temp.Path,
            "use-case/spending.close-stale-drafts",
            "spending",
            """
            {
              "title": "Close Stale Drafts",
              "kind": "command",
              "inputs": []
            }
            """);
        var sendSummaryCmd = UseCaseRecord(
            temp.Path,
            "use-case/spending.send-monthly-summary",
            "spending",
            """
            {
              "title": "Send Monthly Summary",
              "kind": "command",
              "inputs": [
                {"name": "tenantId", "meaning": "Tenant identifier.", "type": "id", "identifies": "aggregate/spending.tenant", "required": true, "origin": "caller", "classification": "internal"}
              ]
            }
            """);

        var singleJob = JobRecord(
            "job/spending.close-stale-drafts",
            "spending",
            """
            {
              "title": "Close Stale Drafts",
              "kind": "scheduled",
              "schedule": { "every": "PT15M" },
              "lease": { "name": "close-stale-drafts", "duration": "PT5M" },
              "onFailure": { "retry": { "mode": "retry", "initialDelay": "PT10S" } },
              "effects": [ { "runs": "use-case/spending.close-stale-drafts" } ]
            }
            """);

        var perTenantJob = JobRecord(
            "job/spending.send-monthly-summaries",
            "spending",
            """
            {
              "title": "Send Monthly Summaries",
              "kind": "scheduled",
              "perTenant": true,
              "batchSize": 2,
              "schedule": { "cron": "0 9 * * *", "timeZone": "Europe/Berlin" },
              "effects": [ { "runs": "use-case/spending.send-monthly-summary" } ]
            }
            """);

        var scopeTenantCadenceJob = JobRecord(
            "job/spending.audit-tenant-ledgers",
            "spending",
            """
            {
              "title": "Audit Tenant Ledgers",
              "kind": "scheduled",
              "scope": "tenant",
              "cadence": "PT30M",
              "effects": [ { "runs": "use-case/spending.send-monthly-summary" } ]
            }
            """);

        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            tenantAgg,
            closeDraftsCmd,
            sendSummaryCmd,
            singleJob,
            perTenantJob,
            scopeTenantCadenceJob);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));
        var supportFiles = plan.Files
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "use-case-messages")).Files)
            .Concat(SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "typed-ids")).Files)
            .ToList();

        Assert.Empty(plan.Errors);

        var singleReg = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("CloseStaleDraftsRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("CloseStaleDraftsBatchSource.generated.cs", StringComparison.Ordinal));
        Assert.Contains("Application/Jobs/CloseStaleDrafts/CloseStaleDraftsRecurringRegistration.generated.cs", singleReg.AbsolutePath.Replace('\\', '/'));
        Assert.Contains("commands.AddRecurring(CreateCommand, ConfigureOptions);", singleReg.Content);
        Assert.Contains("options.Interval = TimeSpan.FromMinutes(15);", singleReg.Content);
        Assert.Contains("options.LeaseName = \"close-stale-drafts\";", singleReg.Content);
        Assert.Contains("options.ErrorBackoff = TimeSpan.FromSeconds(10);", singleReg.Content);

        var summaryReg = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesRecurringRegistration.generated.cs", StringComparison.Ordinal));
        var summaryBatch = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesBatchSource.generated.cs", StringComparison.Ordinal));
        Assert.Contains("commands.AddRecurringBatch<SendMonthlySummariesBatchSource>(ConfigureOptions);", summaryReg.Content);
        Assert.Contains("CronSchedules.FromExpression(\"0 9 * * *\", TimeZoneInfo.FindSystemTimeZoneById(\"Europe/Berlin\"))", summaryReg.Content);
        Assert.Contains("IRecurringCommandBatchSource<SendMonthlySummaryCommand>", summaryBatch.Content);

        var ledgerReg = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("AuditTenantLedgersRecurringRegistration.generated.cs", StringComparison.Ordinal));
        var ledgerBatch = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("AuditTenantLedgersBatchSource.generated.cs", StringComparison.Ordinal));
        Assert.Contains("options.Interval = TimeSpan.FromMinutes(30);", ledgerReg.Content);
        Assert.Contains("IRecurringCommandBatchSource<SendMonthlySummaryCommand>", ledgerBatch.Content);

        var tenantProbe = """
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using System.Threading;
            using LiteBus.Commands.Recurring;

            namespace Claimwick.Spending.Tests;

            internal sealed class TestTenantSource(IReadOnlyList<string> ids) : IRecurringTenantSource
            {
                public async IAsyncEnumerable<string> GetTenantsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
                {
                    foreach (var id in ids)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await System.Threading.Tasks.Task.Yield();
                        yield return id;
                    }
                }
            }
            """;

        var sources = new List<string>
        {
            SharedTestContracts,
            tenantProbe,
            singleReg.Content,
            summaryReg.Content,
            summaryBatch.Content,
            ledgerReg.Content,
            ledgerBatch.Content,
        };
        sources.AddRange(supportFiles
            .Where(file => file.AbsolutePath.EndsWith("TenantId.generated.cs", StringComparison.Ordinal)
                || file.AbsolutePath.EndsWith("CloseStaleDraftsCommand.generated.cs", StringComparison.Ordinal)
                || file.AbsolutePath.EndsWith("CloseStaleDraftsCommandResult.generated.cs", StringComparison.Ordinal)
                || file.AbsolutePath.EndsWith("SendMonthlySummaryCommand.generated.cs", StringComparison.Ordinal)
                || file.AbsolutePath.EndsWith("SendMonthlySummaryCommandResult.generated.cs", StringComparison.Ordinal))
            .Select(file => file.Content));

        var assembly = CompileProbe("RecurringJobsProbe", sources.ToArray());

        // Invoke Register on CommandModuleBuilder
        var builderType = assembly.GetType("LiteBus.Commands.CommandModuleBuilder")!;
        var builder = Activator.CreateInstance(builderType)!;
        assembly.GetType("Claimwick.Spending.Application.Jobs.CloseStaleDrafts.CloseStaleDraftsRecurringRegistration")!
            .GetMethod("Register")!
            .Invoke(null, [builder]);
        assembly.GetType("Claimwick.Spending.Application.Jobs.SendMonthlySummaries.SendMonthlySummariesRecurringRegistration")!
            .GetMethod("Register")!
            .Invoke(null, [builder]);

        var recordedField = assembly.GetType("LiteBus.Commands.Recurring.CommandModuleBuilderRecurringExtensions")!
            .GetField("Recorded")!;
        var recorded = (System.Collections.IList)recordedField.GetValue(null)!;
        Assert.Equal(2, recorded.Count);

        // Execute per-tenant batch source respecting batchSize: 2 across 3 tenants
        var tenantIds = new[]
        {
            Guid.CreateVersion7().ToString(),
            Guid.CreateVersion7().ToString(),
            Guid.CreateVersion7().ToString(),
        };
        var tenantSource = Activator.CreateInstance(assembly.GetType("Claimwick.Spending.Tests.TestTenantSource")!, [tenantIds])!;
        var batchSourceType = assembly.GetType("Claimwick.Spending.Application.Jobs.SendMonthlySummaries.SendMonthlySummariesBatchSource")!;
        var batchSource = Activator.CreateInstance(batchSourceType, tenantSource)!;
        var batchTask = (Task)batchSourceType.GetMethod("CreateBatchAsync")!.Invoke(batchSource, [CancellationToken.None])!;
        await batchTask;
        var batch = batchTask.GetType().GetProperty("Result")!.GetValue(batchTask)!;
        var items = (System.Collections.ICollection)batch.GetType().GetProperty("Items")!.GetValue(batch)!;
        var hasMoreWork = (bool)batch.GetType().GetProperty("HasMoreWork")!.GetValue(batch)!;

        Assert.Equal(2, items.Count);
        Assert.True(hasMoreWork);
    }

    [Fact]
    public void RecurringJobsHonorSuppressionAuditBypassAndDeletedPaths()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var jobFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "Jobs", "SendMonthlySummaries");
        Directory.CreateDirectory(jobFolder);
        var regSuppressor = Path.Combine(jobFolder, "SendMonthlySummariesRecurringRegistration.cs");
        var batchSuppressor = Path.Combine(jobFolder, "SendMonthlySummariesBatchSource.cs");
        File.WriteAllText(
            regSuppressor,
            """
            namespace Claimwick.Spending.Application.Jobs.SendMonthlySummaries;

            internal static class SendMonthlySummariesRecurringRegistration
            {
            }
            """);
        File.WriteAllText(
            batchSuppressor,
            """
            namespace Claimwick.Spending.Application.Jobs.SendMonthlySummaries;

            internal sealed class SendMonthlySummariesBatchSource
            {
            }
            """);

        var sendSummaryCmd = UseCaseRecord(
            temp.Path,
            "use-case/spending.send-monthly-summary",
            "spending",
            """
            {
              "title": "Send Monthly Summary",
              "kind": "command",
              "inputs": []
            }
            """);
        var perTenantJob = JobRecord(
            "job/spending.send-monthly-summaries",
            "spending",
            """
            {
              "title": "Send Monthly Summaries",
              "kind": "scheduled",
              "perTenant": true,
              "schedule": { "every": "PT1H" },
              "effects": [ { "runs": "use-case/spending.send-monthly-summary" } ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), sendSummaryCmd, perTenantJob);

        // 1. Suppressed by non-partial hand-written files -> audit sink records both suppressed entries.
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var suppressedPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs", AuditSink: audit));
        Assert.DoesNotContain(suppressedPlan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(suppressedPlan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesBatchSource.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Kind == "recurring-jobs"
            && entry.Status == "suppressed"
            && entry.RecordId == "job/spending.send-monthly-summaries"
            && entry.TargetPath.EndsWith("SendMonthlySummariesRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Kind == "recurring-jobs"
            && entry.Status == "suppressed"
            && entry.RecordId == "job/spending.send-monthly-summaries"
            && entry.TargetPath.EndsWith("SendMonthlySummariesBatchSource.generated.cs", StringComparison.Ordinal));

        // 2. BypassSuppression emits both files.
        var bypassPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs", BypassSuppression: true));
        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassPlan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesBatchSource.generated.cs", StringComparison.Ordinal));

        // 3. DeletedPaths causes normal build to emit both files.
        var deletedPlan = SyncPlan.Build(
            model,
            new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs", DeletedPaths: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Path.GetFullPath(regSuppressor),
                Path.GetFullPath(batchSuppressor),
            }));
        Assert.Contains(deletedPlan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains(deletedPlan.Files, file => file.AbsolutePath.EndsWith("SendMonthlySummariesBatchSource.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Inputs declaring held: opaque on cross-module type: id fields stay Guid or Guid? in Parsed and Parser without cross-module .Identifiers usings.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Held opaque cross-module id input keeps Guid without Identifiers using in ParsersRenderer")]
    public void HeldOpaqueCrossModuleIdKeepsGuidInParsedAndParserWithoutIdentifiersUsing()
    {
        using var temp = PrepareClaimwickFixture("""
            sync:
              - kind: use-case-messages
                stack: dotnet
                path: apps/api/src/Modules/Claimwick.{Module}
                namespace: Claimwick.{Module}
              - kind: parsers
                stack: dotnet
                path: apps/api/src/Modules/Claimwick.{Module}
                namespace: Claimwick.{Module}
            """);

        var useCase = UseCaseRecord(
            temp.Path,
            "use-case/spending.record-expense",
            "spending",
            """
            {
              "title": "Record Expense",
              "kind": "command",
              "inputs": [
                { "name": "workspaceId", "meaning": "Opaque workspace id.", "type": "id", "identifies": "aggregate/directory.workspace", "held": "opaque", "required": true },
                { "name": "vendorId", "meaning": "Optional opaque vendor id.", "type": "id", "identifies": "aggregate/directory.vendor", "held": "opaque", "required": false },
                { "name": "title", "meaning": "The expense title text.", "type": "text", "required": true, "shape": "non-empty" }
              ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), useCase);
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));

        Assert.Empty(plan.Errors);
        var parsed = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("RecordExpenseParsed.generated.cs", StringComparison.Ordinal));
        Assert.Contains("Guid WorkspaceId { get; init; }", parsed.Content);
        Assert.Contains("Guid? VendorId { get; init; }", parsed.Content);
        Assert.DoesNotContain("WorkspaceId WorkspaceId", parsed.Content);
        Assert.DoesNotContain("VendorId? VendorId", parsed.Content);
        Assert.DoesNotContain(".Identifiers", parsed.Content);

        var parser = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith("RecordExpenseParser.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(".Identifiers", parser.Content);
        Assert.Contains("message.WorkspaceId,", parser.Content);
        Assert.Contains("message.VendorId,", parser.Content);
        Assert.DoesNotContain("WorkspaceId.TryParse", parser.Content);
        Assert.DoesNotContain("VendorId.TryParse", parser.Content);
    }

    /// <summary>A setting input only emits Type.TryFromCode when the C# closed-set type actually exists in source.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "ParsersRenderer verifies a C# closed-set type exists before emitting TryFromCode for setting inputs")]
    public void ParsersRendererVerifiesClosedSetTypeExistsForSettingInputs()
    {
        using var temp = PrepareClaimwickFixture("""
            sync:
              - kind: closed-sets
                stack: dotnet
                path: apps/api/src/Modules/Claimwick.{Module}
                namespace: Claimwick.{Module}.Domain
              - kind: use-case-messages
                stack: dotnet
                path: apps/api/src/Modules/Claimwick.{Module}
                namespace: Claimwick.{Module}
              - kind: parsers
                stack: dotnet
                path: apps/api/src/Modules/Claimwick.{Module}
                namespace: Claimwick.{Module}
            """);

        var setting = new Record
        {
            Type = RecordTypes.Setting,
            Id = "setting/spending.reporting-period",
            Title = "Reporting Period",
            Module = "spending",
            File = Path.Combine(temp.Path, ".litespec", "behavior", "modules", "spending", "settings", "reporting-period.yaml"),
            Raw = JsonElement.Parse("""{"value":{"type":"choice","choices":["monthly","quarterly","yearly"]}}"""),
        };

        var useCase = UseCaseRecord(
            temp.Path,
            "use-case/spending.configure-reporting",
            "spending",
            """
            {
              "title": "Configure Reporting",
              "kind": "command",
              "inputs": [
                { "name": "reportingPeriod", "meaning": "Period cadence.", "type": "choice", "choices": ["monthly", "quarterly", "yearly"], "shape": "setting/spending.reporting-period", "required": true }
              ]
            }
            """);

        // 1. Without C# ReportingPeriod type on disk, ParsersRenderer does NOT reference missing ReportingPeriod.TryFromCode.
        var withoutTypePlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), setting, useCase), new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));
        Assert.Empty(withoutTypePlan.Errors);
        var withoutTypeParser = Assert.Single(withoutTypePlan.Files, file => file.AbsolutePath.EndsWith("ConfigureReportingParser.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain("ReportingPeriod.TryFromCode", withoutTypeParser.Content);
        Assert.Contains("message.ReportingPeriod", withoutTypeParser.Content);

        // 2. Once a ReportingPeriod type exists in Domain C# source, ParsersRenderer emits ReportingPeriod.TryFromCode cleanly.
        var domainDir = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending", "Domain");
        Directory.CreateDirectory(domainDir);
        File.WriteAllText(
            Path.Combine(domainDir, "ReportingPeriod.cs"),
            """
            namespace Claimwick.Spending.Domain.Settings;

            public abstract partial record ReportingPeriod
            {
                public static bool TryFromCode(string? code, out ReportingPeriod? value) { value = null; return false; }
            }
            """);

        var withTypePlan = SyncPlan.Build(TestModel.Model(TestModel.Config(temp.Path), setting, useCase), new SyncPlan.SyncBuildOptions(FilterKind: "parsers"));
        Assert.Empty(withTypePlan.Errors);
        var withTypeParser = Assert.Single(withTypePlan.Files, file => file.AbsolutePath.EndsWith("ConfigureReportingParser.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Claimwick.Spending.Domain.Settings;", withTypeParser.Content);
        Assert.Contains("ReportingPeriod.TryFromCode(", withTypeParser.Content);
    }

    private static TempFolder PrepareClaimwickFixture(string syncYaml)
    {
        var temp = ModelFixture.Prepare("small");
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");

        // The derived targets take the product namespace from the declared kernel root first, then the
        // modules root, so point both at Claimwick for the Claimwick namespaces and suppressor folders
        // these tests hand-write (the fixture otherwise derives Library from its Library.Kernel folder).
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

    private static Record JobRecord(string id, string module, string json)
    {
        var root = JsonElement.Parse(json);
        var title = root.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
        return new Record
        {
            Type = RecordTypes.Job,
            Id = id,
            Title = title,
            Module = module,
            Raw = root,
        };
    }

    private static async Task<(bool IsValid, object? ParsedValue, List<(string? PropertyName, string? ErrorCode, string ErrorMessage)> Failures)> InvokeParseAsync(
        object parser,
        object message)
    {
        var method = parser.GetType().GetMethod("ParseAsync")!;
        var task = (Task)method.Invoke(parser, [message, CancellationToken.None])!;
        await task.ConfigureAwait(false);
        var result = task.GetType().GetProperty("Result")!.GetValue(task)!;
        var resultType = result.GetType();

        if (resultType.Name == "Valid")
        {
            var value = resultType.GetProperty("Value")!.GetValue(result);
            return (true, value, []);
        }

        var failuresObj = (System.Collections.IEnumerable)resultType.GetProperty("Failures")!.GetValue(result)!;
        var failures = new List<(string? PropertyName, string? ErrorCode, string ErrorMessage)>();

        foreach (var item in failuresObj)
        {
            var itemType = item!.GetType();
            failures.Add((
                itemType.GetProperty("PropertyName")!.GetValue(item) as string,
                itemType.GetProperty("ErrorCode")!.GetValue(item) as string,
                itemType.GetProperty("ErrorMessage")!.GetValue(item) as string ?? ""));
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
            : base("ParsersAndRecurringJobsProbe", isCollectible: false)
        {
        }

        protected override Assembly? Load(AssemblyName assemblyName) => null;
    }
}
