using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for audit route parameters resolved from <c>verify.values</c> and <c>verify.valuesFrom</c>.</summary>
[Collection("AuditBrowser")]
public sealed class AuditRoutesValuesTests
{
    /// <summary>An exact verify value key fills the route parameter.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "an exact verify value key fills the route parameter")]
    public void ExactVerifyValueFillsRouteParameter()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}"}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { ["expenseId"] = "verify-1" });

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/verify-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A verify value key in another case or separator style fills the route parameter.</summary>
    /// <param name="key">The verify value key.</param>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Theory(DisplayName = "a verify value key in another case or separator style fills the route parameter")]
    [InlineData("sourceDocumentId")]
    [InlineData("source-document-id")]
    [InlineData("source_document_id")]
    [InlineData("SOURCEDOCUMENTID")]
    public void NormalizedVerifyValueKeyFillsRouteParameter(string key)
    {
        var records = new[]
        {
            Screen("screen/app.document-record", """{"route":"/documents/{sourceDocumentId}"}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { [key] = "verify-1" });

        Assert.Empty(warnings);
        Assert.Equal(["/documents/verify-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A camelCase verify value key fills a kebab-case route parameter.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a camelCase verify value key fills a kebab-case route parameter")]
    public void CamelCaseVerifyValueFillsKebabCaseParameter()
    {
        var records = new[]
        {
            Screen("screen/app.document-record", """{"route":"/documents/{source-document-id}"}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { ["sourceDocumentId"] = "verify-1" });

        Assert.Empty(warnings);
        Assert.Equal(["/documents/verify-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A verify value key holding the stem without the Id suffix fills the route parameter.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a verify value key holding the stem without the Id suffix fills the route parameter")]
    public void StemVerifyValueFillsRouteParameter()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}"}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { ["expense"] = "stem-2" });

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/stem-2"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>The exact verify value key wins over the stem key for an Id parameter.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "the exact verify value key wins over the stem key for an Id parameter")]
    public void ExactVerifyValueWinsOverStemValue()
    {
        var records = new[]
        {
            Screen("screen/app.entry-record", """{"route":"/entries/{entryId}"}"""),
        };
        var verifyValues = new Dictionary<string, string>
        {
            ["entry"] = "stem-1",
            ["entryId"] = "exact-1",
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(records, records, verifyValues);

        Assert.Empty(warnings);
        Assert.Equal(["/entries/exact-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A screen routeParameters value wins over the verify value.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a screen routeParameters value wins over the verify value")]
    public void ScreenRouteParametersWinOverVerifyValues()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}","routeParameters":{"expenseId":"screen-1"}}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { ["expenseId"] = "verify-1" });

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/screen-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A cast page routeParameters value wins over the verify value.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a cast page routeParameters value wins over the verify value")]
    public void CastRouteParametersWinOverVerifyValues()
    {
        var records = new[]
        {
            Screen("screen/app.receipt", """{"route":"/receipts/{receiptId}"}"""),
            TestModel.Record("cast", "cast/app", "cast.yaml", """{"routeParameters":{"receiptId":"cast-1"}}"""),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { ["receiptId"] = "verify-1" });

        Assert.Empty(warnings);
        Assert.Equal(["/receipts/cast-1"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>A verify value wins over the cast entry fallback.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "a verify value wins over the cast entry fallback")]
    public void VerifyValuesWinOverCastEntry()
    {
        var records = new[]
        {
            Screen("screen/app.expense-record", """{"route":"/expenses/{expenseId}"}"""),
            CastEntry("figure", "figure/expense-1"),
        };

        var (routes, warnings) = AuditRoutes.CollectWithWarnings(
            records, records, new Dictionary<string, string> { ["expenseId"] = "verify-9" });

        Assert.Empty(warnings);
        Assert.Equal(["/expenses/verify-9"], routes.Select(route => route.Path).ToArray());
    }

    /// <summary>The audit run with pre-resolved verify values fills the route without running the values command again.</summary>
    /// <proves>litespec/core/ui-verification#run-route-health-on-every-route</proves>
    [Fact(DisplayName = "the audit run with pre-resolved verify values does not run the values command again")]
    public void PreResolvedValuesRunDoesNotInvokeValuesFromAgain()
    {
        using var consumer = TestCli.Temp("audit-values");
        Assert.Equal(0, TestCli.Run("init", "--preset", "records", "--size", "small", "--root", consumer.Path).Status);
        TestRecords.Write(
            consumer.Path,
            ".litespec/behavior/entry-points/library-app/entry-point.yaml",
            """{"type":"entry-point","id":"entry-point/library-app","title":"Library App","summary":"Readers browse loans.","kind":"browser","authentication":["session"],"audience":["actor/reader"],"languages":["nl","en"]}""");
        TestRecords.Write(
            consumer.Path,
            ".litespec/behavior/entry-points/library-app/screens/library-app.loan-detail/library-app.loan-detail.yaml",
            """{"type":"screen","id":"screen/library-app.loan-detail","title":"Loan Detail","summary":"Shows one loan.","route":"/loans/{loanId}","job":"Find an active loan.","offers":[],"leadsTo":[]}""");

        var marker = Path.Combine(consumer.Path, "values-from-ran.txt");
        var script = "require('fs').writeFileSync('values-from-ran.txt','ran');process.stdout.write(JSON.stringify({loanId:'from-values-from'}))";
        var command = $"node -e \"{script}\"";
        var quoted = command.Replace("'", "''", StringComparison.Ordinal);
        var project = Path.Combine(consumer.Path, ".litespec", "project.yaml");
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  valuesFrom: '{quoted}'{Environment.NewLine}");

        IReadOnlyList<AuditRoute>? capturedRoutes = null;
        AuditBrowser.Runner = (options, routes, _, _) =>
        {
            capturedRoutes = routes;
            return Task.FromResult<AuditBrowser.Run?>(new AuditBrowser.Run([], ["loans--light--390.png"]));
        };

        try
        {
            var outDir = Path.Combine(consumer.Path, "ui-audit");
            var status = AuditCommand.Run(
                ["--base-url", "http://localhost:4173", "--root", consumer.Path, "--out", outDir],
                preResolvedValues: new Dictionary<string, string> { ["loanId"] = "pre-resolved-9" });

            Assert.Equal(0, status);
            Assert.False(File.Exists(marker));
            Assert.NotNull(capturedRoutes);
            var paths = capturedRoutes!.Select(route => route.Path).ToArray();
            Assert.Contains("/loans/pre-resolved-9", paths);
            Assert.DoesNotContain("/loans/from-values-from", paths);
        }
        finally
        {
            AuditBrowser.Runner = null;
        }
    }

    /// <summary>Builds one screen record from its JSON fields.</summary>
    /// <param name="id">The screen id.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The screen record the file reader yields.</returns>
    static Record Screen(string id, string json) =>
        TestModel.Record("screen", id, "screen.yaml", json);

    /// <summary>Builds one cast entry record.</summary>
    /// <param name="type">The cast entry type.</param>
    /// <param name="id">The cast entry id.</param>
    /// <returns>The cast entry record the file reader yields.</returns>
    static Record CastEntry(string type, string id) =>
        TestModel.Record(type, id, "cast.yaml", "{}");
}
