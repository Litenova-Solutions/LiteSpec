using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the WebApi DTO suppression, Marten namespace-collision qualification, and ExternalSystems full suppression audit precision fixes.</summary>
public sealed class WebApiAndMartenPrecisionTests
{
    /// <summary>A document type whose simple name equals its plural folder segment renders its store references global-qualified, so the identifier binds the type and never the enclosing namespace.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenSeriesConfigurationQualifiesCollidingTypeNameWithGlobalNamespace()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.series",
                "lending",
                "Series",
                "Library.Lending.Domain.Series",
                HasIdentity: true,
                "Id",
                Indexes: [new SyncPlan.IndexEntry("label", ["Label"], Unique: false, TenantScoped: true, Order: "", Refusal: "")]),
            "Library.Lending");

        Assert.Contains("namespace Library.Lending.Infrastructure.Persistence.Series;", text);
        Assert.Contains("internal sealed class SeriesStoreConfiguration", text);
        Assert.Contains("options.Schema.For<global::Library.Lending.Domain.Series.Series>()", text);
        Assert.Contains("new Expression<Func<global::Library.Lending.Domain.Series.Series, object>>[] { entity => entity.TenantId, entity => entity.Label }", text);
        Assert.DoesNotContain("For<Series>()", text);
        Assert.DoesNotContain("Func<Series,", text);
    }

    /// <summary>A document type whose name collides with no namespace segment renders its store references unqualified.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenNonCollidingTypeNameStaysUnqualified()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "aggregate/lending.copy",
                "lending",
                "Copy",
                "Library.Lending.Domain.Copies",
                HasIdentity: true,
                "Id",
                Indexes: []),
            "Library.Lending");

        Assert.Contains("options.Schema.For<Copy>()", text);
        Assert.DoesNotContain("global::", text);
    }

    /// <summary>A configuration flagged as a summary projection renders its registration inside the generated projections method even when the type name carries no Summary suffix.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenSummaryProjectionMetadataRendersGeneratedProjectionsMethod()
    {
        var text = MartenConfigurationsRenderer.RenderDotnet(
            new MartenConfigurationsRenderer.MartenConfiguration(
                "read-model/lending.loan-totals",
                "lending",
                "LoanTotals",
                "Library.Lending.ReadModels.LoanTotals",
                HasIdentity: true,
                "Id",
                Indexes: [],
                IsSummaryProjection: true),
            "Library.Lending");

        Assert.Contains("ConfigureGeneratedProjections(options);", text);
        Assert.Contains("internal static void ConfigureGeneratedProjections(StoreOptions options)", text);
        Assert.Contains("options.Schema.For<LoanTotals>()", text);
    }

    /// <summary>A read-model record declaring projection summary collects a store configuration registering through the generated projections method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MartenReadModelProjectionSummaryRecordRendersGeneratedProjections()
    {
        using var temp = ModelFixture.Prepare("small");
        var record = new Record
        {
            Type = RecordTypes.ReadModel,
            Id = "read-model/lending.loan-totals",
            Title = "Loan totals",
            Module = "lending",
            Raw = JsonElement.Parse(
                """{"title": "Loan totals", "projection": "summary", "fields": [{"name": "carrierName", "meaning": "The carrier name.", "type": "text", "required": true}]}"""),
        };
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "marten-configurations"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("internal sealed class LoanTotalsStoreConfiguration", file.Content);
        Assert.Contains("ConfigureGeneratedProjections(options);", file.Content);
        Assert.Contains("internal static void ConfigureGeneratedProjections(StoreOptions options)", file.Content);
    }

    /// <summary>Plain non-partial hand-written request and response DTOs that declare the generated shape report suppressed under audit, the plain hand-written endpoint beside them reports suppressed instead of shape-refused, the check raises sync-suppressed for the DTO suppressor, and a bypass build emits the generated DTOs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void WebApiPlainHandWrittenDtosReportSuppressedAndDoNotSilenceEndpoint()
    {
        using var temp = ModelFixture.Prepare("small");
        var webFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "WebApi", "Copies", "RegisterCopy");
        Directory.CreateDirectory(Path.Combine(webFolder, "Requests"));
        Directory.CreateDirectory(Path.Combine(webFolder, "Responses"));
        File.WriteAllText(
            Path.Combine(webFolder, "RegisterCopyEndpoint.cs"),
            """
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.AspNetCore.Routing;

            namespace Library.Lending.WebApi.Copies.RegisterCopy;

            internal sealed class RegisterCopyEndpoint
            {
                public void Map(IEndpointRouteBuilder group) => group.MapPost("/api/lending/copies", HandleAsync);
                private static IResult HandleAsync() => Results.Ok();
            }
            """);
        File.WriteAllText(
            Path.Combine(webFolder, "Requests", "RegisterCopyRequest.cs"),
            """
            namespace Library.Lending.WebApi.Copies.RegisterCopy.Requests;

            public sealed class RegisterCopyRequest
            {
                public RegisterCopyRequest(string shelf)
                {
                    Shelf = shelf;
                }

                public string Shelf { get; init; }
            }
            """);
        File.WriteAllText(
            Path.Combine(webFolder, "Responses", "RegisterCopyResponse.cs"),
            """
            using Library.Lending.Domain.Copies.Identifiers;

            namespace Library.Lending.WebApi.Copies.RegisterCopy.Responses;

            public sealed class RegisterCopyResponse
            {
                public RegisterCopyResponse(CopyId copyId)
                {
                    CopyId = copyId;
                }

                public CopyId CopyId { get; init; }
            }
            """);
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            CopyAggregateRecord(temp.Path),
            TestModel.Record(
                "use-case",
                "use-case/lending.register-copy",
                CopyUseCaseFile(temp.Path, "register-copy"),
                """{"title": "Register Copy", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "inputs": [{"name": "shelf", "meaning": "The home shelf where the copy belongs.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}"""));

        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = BuildWebApi(model, new SyncPlan.SyncBuildOptions(AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("RegisterCopyRequest.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("RegisterCopyResponse.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith("RegisterCopyEndpoint.generated.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "use-case/lending.register-copy"
            && entry.Trigger == "file-name"
            && entry.TargetPath.EndsWith("RegisterCopyRequest.generated.cs", StringComparison.Ordinal)
            && entry.SuppressorPath is not null
            && entry.SuppressorPath.EndsWith("RegisterCopyRequest.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "use-case/lending.register-copy"
            && entry.Trigger == "file-name"
            && entry.TargetPath.EndsWith("RegisterCopyResponse.generated.cs", StringComparison.Ordinal)
            && entry.SuppressorPath is not null
            && entry.SuppressorPath.EndsWith("RegisterCopyResponse.cs", StringComparison.Ordinal));
        Assert.Contains(audit, entry => entry.Status == "suppressed"
            && entry.RecordId == "use-case/lending.register-copy"
            && entry.Trigger == "file-name"
            && entry.TargetPath.EndsWith("RegisterCopyEndpoint.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(audit, entry => entry.Status == "shape-refused"
            && entry.RecordId == "use-case/lending.register-copy");

        var findings = new List<LiteSpec.Model.Finding>();
        LiteSpec.Cli.Model.Checks.Implementation.SyncFileChecks.Run(model, findings);
        Assert.Contains(findings, finding => finding.Code == "sync-suppressed"
            && finding.Path.EndsWith("RegisterCopyRequest.cs", StringComparison.Ordinal));

        var bypassAudit = new List<SyncPlan.SyncAuditEntry>();
        var bypassed = BuildWebApi(model, new SyncPlan.SyncBuildOptions(BypassSuppression: true, AuditSink: bypassAudit));
        Assert.Empty(bypassed.Errors);
        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("RegisterCopyRequest.generated.cs", StringComparison.Ordinal));
        Assert.Contains(bypassed.Files, file => file.AbsolutePath.EndsWith("RegisterCopyResponse.generated.cs", StringComparison.Ordinal));
        Assert.DoesNotContain(bypassAudit, entry => entry.Status == "shape-refused"
            && entry.RecordId == "use-case/lending.register-copy");
    }

    /// <summary>A hand-written port interface suppressing the port set records a suppressed audit entry for every suppressed sibling file: the port models, the wire models, the adapter options and adapter set, and the port stub, each naming the hand-written port suppressor.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExternalSystemsHandWrittenPortSuppressesSiblingFilesUnderAudit()
    {
        using var temp = TestCli.Temp("sync");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 2\n"
            + "project:\n  name: Library\n"
            + "size: small\nshape: server\nstacks:\n- dotnet\n"
            + "layers:\n  intent: litespec\n  behavior: litespec\n  implementation: litespec\n  proof: litespec\n"
            + "selectedExtensions: []\n");
        var portFolder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Ports", "TextGateway");
        Directory.CreateDirectory(portFolder);
        File.WriteAllText(Path.Combine(portFolder, "ITextGateway.cs"), "namespace Library.Lending.Ports.TextGateway;\n\npublic interface ITextGateway;\n");
        var stubProjectFolder = Path.Combine(temp.Path, "apps", "api", "tests", "Library.Lending.UnitTests");
        Directory.CreateDirectory(stubProjectFolder);
        File.WriteAllText(
            Path.Combine(stubProjectFolder, "Library.Lending.UnitTests.csproj"),
            "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
        var model = TestModel.Model(TestModel.Config(temp.Path), SystemRecord(SystemJson(ChargeJson)));

        var sink = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "external-systems", AuditSink: sink));

        Assert.Empty(plan.Errors);
        Assert.Empty(plan.Files);
        foreach (var targetName in new[]
        {
            "ITextGateway.generated.cs",
            "TextGatewayChargeRequest.generated.cs",
            "TextGatewayChargeResponse.generated.cs",
            "TextGatewayChargeWireRequest.generated.cs",
            "TextGatewayChargeWireResponse.generated.cs",
            "TextGatewayAdapterOptions.generated.cs",
            "TextGatewayAdapterException.generated.cs",
            "TextGatewayHttpClientRegistration.generated.cs",
            "TextGatewayAdapter.generated.cs",
            "TextGatewayPortStub.generated.cs",
        })
        {
            Assert.Contains(sink, entry => entry.Status == "suppressed"
                && entry.RecordId == "external-system/text-gateway"
                && entry.TargetPath.EndsWith(targetName, StringComparison.Ordinal)
                && entry.SuppressorPath is not null
                && entry.SuppressorPath.EndsWith("ITextGateway.cs", StringComparison.Ordinal));
        }
    }

    /// <summary>Builds the sync plan for the webapi-transport kind only, the convention-derived target under test.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="options">Optional build options; the kind filter is always webapi-transport.</param>
    /// <returns>The rendered files and errors.</returns>
    private static SyncPlan.Plan BuildWebApi(LiteSpec.Cli.Model.ProjectModel model, SyncPlan.SyncBuildOptions? options = null) =>
        SyncPlan.Build(model, options is null
            ? new SyncPlan.SyncBuildOptions(FilterKind: "webapi-transport")
            : options with { FilterKind = "webapi-transport" });

    /// <summary>The copies aggregate record of the model, at its fixture file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The aggregate record.</returns>
    private static Record CopyAggregateRecord(string root) =>
        TestModel.Record(
            "aggregate",
            "aggregate/lending.copy",
            Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "aggregate.yaml"),
            """{"title": "Copy"}""");

    /// <summary>The file a copies use case record sits in.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <param name="name">The use case name in kebab-case.</param>
    /// <returns>The use case record file path.</returns>
    private static string CopyUseCaseFile(string root, string name) =>
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "copies", "use-cases", name, name + ".yaml");

    /// <summary>One typed charge operation JSON object with a deduplication key and a typed response.</summary>
    private const string ChargeJson = """
        {"name": "charge", "direction": "send", "timeout": "PT30S", "onUnknown": "dedupe-key",
         "request": [{"name": "amount", "meaning": "The amount.", "classification": "internal", "type": "decimal", "required": true},
                     {"name": "deduplicationKey", "meaning": "The key.", "classification": "internal", "type": "text", "required": true}],
         "response": [{"name": "receiptId", "meaning": "The receipt.", "classification": "internal", "type": "text", "required": true}]}
        """;

    /// <summary>The JSON object of one text-gateway record holding the operations and extra members.</summary>
    /// <param name="operations">The operation JSON objects, comma-separated.</param>
    /// <param name="extra">Extra JSON members after the operations, with a leading comma when present.</param>
    /// <returns>The record JSON.</returns>
    private static string SystemJson(string operations, string extra = "") =>
        $$"""{"title": "Text gateway", "summary": "The text gateway sends notices.", "operations": [{{operations}}]{{extra}}}""";

    /// <summary>One external-system record of the identifier, in the lending module, with the JSON fields.</summary>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The external-system record.</returns>
    private static Record SystemRecord(string json) =>
        new()
        {
            Type = RecordTypes.ExternalSystem,
            Id = "external-system/text-gateway",
            Title = "Text gateway",
            Module = "lending",
            Raw = JsonElement.Parse(json),
        };
}
