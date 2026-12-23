using LiteSpec.Cli.Model;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves a hand-written query handler companion absorbs a filter input that the generated shape cannot map to a source member, so sync plan building reports a warning and no blocking error for that query.</summary>
public sealed class QueryHandlersPrecisionTests
{
    /// <summary>A list query with <c>customHandler: true</c>, a hand-written partial companion defining <c>ExecuteAsync</c>, and an unmapped <c>minPriority</c> range filter input builds a sync plan with no blocking error and no generated handler file for the query.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Hand-written companion absorbs an unmapped range filter input without blocking sync")]
    public void HandWrittenCompanionAbsorbsUnmappedRangeFilterInput()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendSyncTarget(temp.Path, "relational");
        DeleteFixtureListLoansFolder(temp.Path);

        var folder = UseCaseFolder(temp.Path, "ListLoans");
        Directory.CreateDirectory(folder);
        File.WriteAllText(
            Path.Combine(folder, "ListLoansQueryHandler.cs"),
            """
            using System.Threading;
            using System.Threading.Tasks;
            using Library.Lending.Application.UseCases.Loans.ListLoans.Inputs;
            using Library.Lending.Application.UseCases.Loans.ListLoans.Outputs;

            namespace Library.Lending.Application.UseCases.Loans.ListLoans;

            internal sealed partial class ListLoansQueryHandler
            {
                private partial Task<ListLoansQueryResult> ExecuteAsync(ListLoansQuery query, CancellationToken cancellationToken) =>
                    throw new System.InvalidOperationException();
            }
            """);

        var plan = BuildPlan(TestModel.Model(
            TestModel.Config(temp.Path),
            LoanAggregate(temp.Path),
            ListLoansWithMinPriorityRecord(temp.Path)));

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);
        Assert.Contains(plan.Warnings, warning =>
            warning.Contains("use-case/lending.list-loans", StringComparison.Ordinal)
            && warning.Contains("minPriority", StringComparison.Ordinal)
            && warning.Contains("maps to no member of its source", StringComparison.Ordinal));
    }

    /// <summary>The loans aggregate record every fixture reads, with data fields, a tenant identity field, lifecycle states and a due-date index.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record LoanAggregate(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.loan",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml"),
            """{"title": "Loan", "states": [{"name": "active", "meaning": "The loan is active."}, {"name": "returned", "meaning": "The loan is returned."}], "data": [{"name": "code", "meaning": "The loan code.", "type": "text", "classification": "internal"}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "classification": "internal"}, {"name": "branch", "meaning": "The lending branch.", "type": "text", "classification": "internal"}, {"name": "tenantId", "meaning": "The tenant.", "type": "id", "identifies": "aggregate/lending.tenant", "classification": "internal"}], "indexes": [{"name": "by-due-date", "fields": ["dueDate"]}]}""");

    /// <summary>The ListPaged query record under the loans aggregate with <c>customHandler: true</c> and an optional <c>minPriority</c> integer filter input that names no source member.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The query record.</returns>
    private static Record ListLoansWithMinPriorityRecord(string root) =>
        TestModel.Record(
            "use-case",
            "use-case/lending.list-loans",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "list-loans", "list-loans.yaml"),
            """{"title": "List Loans", "kind": "query", "customHandler": true, "access": {"grant": "permission/read-loans", "tenant": "public"}, "inputs": [{"name": "state", "meaning": "The loan state.", "type": "choice", "choices": ["active", "returned"], "required": false, "origin": "caller", "classification": "internal"}, {"name": "limit", "meaning": "The page limit.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "offset", "meaning": "The row offset.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}, {"name": "minPriority", "meaning": "The minimum priority.", "type": "integer", "required": false, "origin": "caller", "classification": "internal"}], "outputs": {"include": {"rows": {"fields": [{"name": "loans", "meaning": "One row per loan.", "type": "list", "items": {"fields": [{"name": "code", "meaning": "The loan code.", "type": "text", "required": true}, {"name": "dueDate", "meaning": "The due date.", "type": "date", "required": true}], "unique": ["code"]}}], "classification": "internal", "reads": ["aggregate/lending.loan"], "freshness": {"mode": "immediate"}}}}, "paging": {"mode": "pages", "order": "Due date, earliest first.", "offset": "The row offset.", "defaultLimit": 25, "maxLimit": 100}}""");

    /// <summary>Builds the sync plan of one model filtered to query-handlers.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The rendered sync plan.</returns>
    private static SyncPlan.Plan BuildPlan(ProjectModel model) =>
        SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "query-handlers"));

    /// <summary>Sets the derived persistence dialect of the prepared project through <c>stackConfig.dotnet.persistence</c>: legacy dialect names map onto the closed <c>efcore</c> and <c>marten</c> pair.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="dialect">The persistence dialect as written by the caller.</param>
    private static void AppendSyncTarget(string root, string dialect)
    {
        var (orm, provider) = dialect switch
        {
            "marten-standard" or "marten-module-store" or "marten" => ("marten", "postgresql"),
            "hybrid-sqlite" => ("efcore", "sqlite"),
            _ => ("efcore", "postgresql"),
        };
        var path = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(path);

        foreach (var prior in new[]
        {
            "    persistence:\n      provider: postgresql\n      orm: efcore\n",
            "    persistence:\n      provider: sqlite\n      orm: efcore\n",
            "    persistence:\n      provider: postgresql\n      orm: marten\n",
        })
        {
            text = text.Replace(prior, "", StringComparison.Ordinal);
        }

        var anchor = "  dotnet:\n";
        var index = text.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(index >= 0, "project.yaml must declare stackConfig dotnet");
        text = text[..(index + anchor.Length)]
            + $"    persistence:\n      provider: {provider}\n      orm: {orm}\n"
            + text[(index + anchor.Length)..];
        File.WriteAllText(path, text);
    }

    /// <summary>Deletes the small fixture hand-written ListLoans handler folder so generation is not suppressed.</summary>
    /// <param name="root">The prepared fixture root.</param>
    private static void DeleteFixtureListLoansFolder(string root)
    {
        var folder = UseCaseFolder(root, "ListLoans");

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>A rendered context query handler opens with the unified header and wraps long declaration and constructor lines.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedContextQueryHandlerHasUnifiedHeaderAndWrappedLongLines()
    {
        var spec = new QueryHandlersRenderer.ContextQueryHandlerSpec(
            "use-case/lending.read-very-long-loan-name",
            "Reads the very long loan name.",
            "ReadVeryLongLoanNameRecordQuery",
            "ReadVeryLongLoanNameRecordQueryResult",
            "ReadVeryLongLoanNameRecordQueryHandler",
            "Library.Lending.Application.UseCases.Loans.ReadVeryLongLoanName",
            "Library.Lending.Contracts.Loans.ReadVeryLongLoanName.Inputs",
            "Library.Lending.Contracts.Loans.ReadVeryLongLoanName.Outputs",
            "LoanReadContext",
            "Library.Lending.Application.UseCases.Loans.ReadVeryLongLoanName",
            "new ReadVeryLongLoanNameRecordQueryResult(query.LoanId)",
            false,
            ParsedType: "ReadVeryLongLoanNameRecordParsed",
            ParsedNamespace: "Library.Lending.Application.UseCases.Loans.ReadVeryLongLoanName",
            ClockType: "TimeProvider",
            ClockField: "_clock",
            CustomHandler: true);

        var text = QueryHandlersRenderer.RenderContextDotnet(spec);
        var lines = text.Split('\n');

        Assert.Equal("// Written by litespec sync from the records. Edit the records, then run litespec sync.", lines[0]);
        Assert.Equal("// <auto-generated/>", lines[1]);
        Assert.Equal("#nullable enable", lines[2]);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("    : IQueryHandler<ReadVeryLongLoanNameRecordQuery, ReadVeryLongLoanNameRecordQueryResult>", lines);
        Assert.Contains("    public ReadVeryLongLoanNameRecordQueryHandler(", lines);

        foreach (var line in lines)
        {
            Assert.True(line.Length <= 140, $"Line exceeds 140 characters: {line}");
        }
    }

    /// <summary>An eight-field list result row with no declared record style constructs rows positionally, matching the explicit-constructor row class the message renderer emits for the same fields.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Eight-field result row with unset record style constructs positionally")]
    public void EightFieldRowWithUnsetRecordStyleUsesPositionalConstruction()
    {
        var text = QueryHandlersRenderer.RenderDotnet(EightFieldListSpec(recordStyle: null));

        Assert.Contains("new ListEightFieldsQueryResultRow(candidate.FieldOne,", text);
        Assert.Contains("candidate.FieldEight)", text);
        Assert.DoesNotContain("FieldOne =", text);

        var rowClass = UseCaseMessagesRenderer.RenderResultPartDotnet(
            "use-case/catalog.list-eight-fields",
            "ListEightFieldsQueryResultRow",
            "One row per field.",
            EightFieldMessageFields(),
            "Acme.Catalog.Application.UseCases.Items.ListEightFields.Outputs",
            "Acme.{Module}");
        Assert.Contains("public sealed class ListEightFieldsQueryResultRow\n{", rowClass);
        Assert.Contains("public ListEightFieldsQueryResultRow(\n", rowClass);
    }

    /// <summary>An eight-field list result row declared with the init-properties record style constructs rows with an object initializer.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Eight-field result row with init-properties record style constructs with an object initializer")]
    public void EightFieldRowWithInitPropertiesRecordStyleUsesObjectInitializer()
    {
        var text = QueryHandlersRenderer.RenderDotnet(EightFieldListSpec(recordStyle: "init-properties"));

        Assert.Contains("new ListEightFieldsQueryResultRow\n", text);
        Assert.Contains("FieldOne = candidate.FieldOne,", text);
        Assert.Contains("FieldEight = candidate.FieldEight,", text);
        Assert.DoesNotContain("candidate.FieldOne, candidate.FieldTwo", text);
    }

    /// <summary>An EF Core list handler with a list filter short-circuits an empty <c>in</c>-list before the query, returning an empty result without touching the read context.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "EF Core list handler short-circuits an empty in-list before the query")]
    public void EfCoreListHandlerShortCircuitsEmptyInListBeforeQuery()
    {
        var spec = EightFieldListSpec(recordStyle: null) with
        {
            Filters =
            [
                new QueryHandlersRenderer.FilterMap("Branches", "Branch", "string", IsList: true, Required: false, IsState: false, IsTenant: false),
            ],
        };

        var text = QueryHandlersRenderer.RenderDotnet(spec);

        Assert.Contains("if (query.Branches is { Count: 0 })", text);
        Assert.Contains("return new ListEightFieldsQueryResult([]);", text);
        Assert.True(
            text.IndexOf("Count: 0", StringComparison.Ordinal) < text.IndexOf("_readContext.Set<Item>()", StringComparison.Ordinal),
            "The empty in-list short-circuit must precede the EF Core query.");
    }

    /// <summary>The unpaged list query-handler specification whose result rows carry eight scalar fields, under one declared record style.</summary>
    /// <param name="recordStyle">The declared record style, or null when the record states none.</param>
    /// <returns>The query handler specification.</returns>
    private static QueryHandlersRenderer.QueryHandlerSpec EightFieldListSpec(string? recordStyle)
    {
        var outputs = new[]
        {
            ("fieldOne", "FieldOne"), ("fieldTwo", "FieldTwo"), ("fieldThree", "FieldThree"), ("fieldFour", "FieldFour"),
            ("fieldFive", "FieldFive"), ("fieldSix", "FieldSix"), ("fieldSeven", "FieldSeven"), ("fieldEight", "FieldEight"),
        }.Select(pair => new QueryHandlersRenderer.OutputFieldMap(pair.Item1, pair.Item2, "")).ToList();

        return new QueryHandlersRenderer.QueryHandlerSpec(
            RecordId: "use-case/catalog.list-eight-fields",
            Summary: "Lists eight fields.",
            Module: "catalog",
            MessageName: "ListEightFieldsQuery",
            ResultName: "ListEightFieldsQueryResult",
            HandlerName: "ListEightFieldsQueryHandler",
            AppNamespace: "Acme.Catalog.Application.UseCases.Items.ListEightFields",
            InputsNamespace: "Acme.Catalog.Application.UseCases.Items.ListEightFields.Inputs",
            OutputsNamespace: "Acme.Catalog.Application.UseCases.Items.ListEightFields.Outputs",
            Shape: "list-unpaged",
            Dialect: "efcore",
            SourceType: "Item",
            SourceNamespace: "Acme.Catalog.Domain.Items",
            NotFoundException: null,
            NotFoundNamespace: null,
            IdentityMember: new QueryHandlersRenderer.SourceMember("id", "Id", "Guid", IsIdentity: true),
            IdentifyingInputProperty: null,
            Outputs: outputs,
            RowTypeName: "ListEightFieldsQueryResultRow",
            Filters: [],
            IndexedProperties: new HashSet<string>(StringComparer.Ordinal),
            OrderMember: null,
            OrderDescending: false,
            DefaultLimit: 25,
            MaxLimit: 100,
            LimitInputProperty: null,
            LimitInputRequired: false,
            CursorInputProperty: null,
            OffsetInputProperty: null,
            OffsetInputRequired: false,
            PagingStyle: "offset",
            ModulePascal: "Catalog",
            ExtraUsings: [],
            RecordStyle: recordStyle);
    }

    /// <summary>The eight string fields of the eight-field result row.</summary>
    /// <returns>The message fields in record order.</returns>
    private static UseCaseMessagesRenderer.MessageField[] EightFieldMessageFields() =>
    [
        new("fieldOne", "The field one.", "string"),
        new("fieldTwo", "The field two.", "string"),
        new("fieldThree", "The field three.", "string"),
        new("fieldFour", "The field four.", "string"),
        new("fieldFive", "The field five.", "string"),
        new("fieldSix", "The field six.", "string"),
        new("fieldSeven", "The field seven.", "string"),
        new("fieldEight", "The field eight.", "string"),
    ];

    /// <summary>The Application use-case folder of one stem under the loans aggregate.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="stem">The PascalCase stem folder name.</param>
    /// <returns>The absolute use-case folder path.</returns>
    private static string UseCaseFolder(string root, string stem) =>
        Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", stem);
}
