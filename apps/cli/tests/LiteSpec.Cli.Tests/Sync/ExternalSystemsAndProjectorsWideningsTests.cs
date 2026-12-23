using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the widened external-system rendering of httpClient auth and retry, operation placement, envelope, and onStatus mappings, the fail-loud refusal of an unhandled typed receive operation, and the name-matched keyedBy read-model projector resolution.</summary>
public sealed class ExternalSystemsAndProjectorsWideningsTests
{
    /// <summary>One typed field a direct render carries.</summary>
    /// <param name="name">The field name as written.</param>
    /// <param name="type">The C# type the field renders as.</param>
    /// <returns>The typed field.</returns>
    private static DomainEventsRenderer.DomainEventField Field(string name, string type) => new(name, type);

    /// <summary>One typed send operation with a deduplication key, a typed response, and a reconcile unknown outcome, carrying the stated placement, envelope, and status mappings.</summary>
    /// <param name="placement">The wire placement the operation states.</param>
    /// <param name="envelope">The response envelope property the operation states, or an empty string.</param>
    /// <param name="onStatus">The status mappings the operation states, or null.</param>
    /// <returns>The charge operation.</returns>
    private static ExternalSystemsRenderer.ExternalOperation ChargeOperation(
        string placement = "body",
        string envelope = "",
        IReadOnlyList<ExternalSystemsRenderer.ExternalStatusMapping>? onStatus = null) => new(
        "charge",
        "send",
        "PT30S",
        "reconcile",
        [Field("amount", "decimal"), Field("deduplicationKey", "string")],
        [Field("receiptId", "string")],
        [Field("amount", "decimal"), Field("deduplicationKey", "string")],
        [Field("receiptId", "string")],
        300_000_000,
        Placement: placement,
        Envelope: envelope,
        OnStatus: onStatus);

    /// <summary>One external system holding the stated operation, authentication, and retry settings.</summary>
    /// <param name="operation">The operation the system holds, or null for the plain charge operation.</param>
    /// <param name="auth">The HTTP client authentication the system states, or null.</param>
    /// <param name="retry">The HTTP client retry settings the system states, or null.</param>
    /// <param name="resilience">The HTTP client resilience setting of the system.</param>
    /// <returns>The text-gateway system of the lending module.</returns>
    private static ExternalSystemsRenderer.ExternalSystem TextGateway(
        ExternalSystemsRenderer.ExternalOperation? operation = null,
        ExternalSystemsRenderer.HttpClientAuth? auth = null,
        ExternalSystemsRenderer.HttpClientRetry? retry = null,
        string resilience = "standard") => new(
        "external-system/text-gateway",
        "text-gateway",
        "lending",
        "The text gateway sends overdue notices to readers.",
        operation is null ? [ChargeOperation()] : [operation],
        "TextGateway",
        "TextGateway",
        resilience,
        Auth: auth,
        Retry: retry);

    /// <summary>A bearer authentication renders its credential option property and the registration sends the Bearer Authorization header from it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void BearerAuthRendersOptionPropertyAndRegistrationHeader()
    {
        var system = TextGateway(auth: new ExternalSystemsRenderer.HttpClientAuth("bearer"));

        var options = ExternalSystemsRenderer.RenderAdapterOptionsDotnet(system, "Library.Lending.Infrastructure.TextGateway");
        var registration = ExternalSystemsRenderer.RenderHttpClientRegistrationDotnet(system, "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("public string? BearerToken { get; init; }", options);
        Assert.Contains("using System.Net.Http.Headers;", registration);
        Assert.Contains("httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(\"Bearer\", options.BearerToken);", registration);
    }

    /// <summary>An api-key authentication with a stated header and option property renders that property and sends the credential in the stated header.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ApiKeyAuthRendersStatedHeaderAndOptionProperty()
    {
        var system = TextGateway(auth: new ExternalSystemsRenderer.HttpClientAuth("api-key", Header: "X-Service-Key", OptionProperty: "ServiceKey"));

        var options = ExternalSystemsRenderer.RenderAdapterOptionsDotnet(system, "Library.Lending.Infrastructure.TextGateway");
        var registration = ExternalSystemsRenderer.RenderHttpClientRegistrationDotnet(system, "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("public string? ServiceKey { get; init; }", options);
        Assert.Contains("httpClient.DefaultRequestHeaders.Add(\"X-Service-Key\", options.ServiceKey);", registration);
        Assert.DoesNotContain("AuthenticationHeaderValue", registration);
    }

    /// <summary>A basic authentication renders its credentials option property and the registration sends the Basic Authorization header from it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void BasicAuthRendersOptionPropertyAndRegistrationHeader()
    {
        var system = TextGateway(auth: new ExternalSystemsRenderer.HttpClientAuth("basic"));

        var options = ExternalSystemsRenderer.RenderAdapterOptionsDotnet(system, "Library.Lending.Infrastructure.TextGateway");
        var registration = ExternalSystemsRenderer.RenderHttpClientRegistrationDotnet(system, "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("public string? BasicCredentials { get; init; }", options);
        Assert.Contains("using System.Text;", registration);
        Assert.Contains("httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(\"Basic\", Convert.ToBase64String(Encoding.UTF8.GetBytes(options.BasicCredentials)));", registration);
    }

    /// <summary>A hmac authentication renders its secret option property and the registration sends the credential in the X-Auth header.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HmacAuthRendersOptionPropertyAndRegistrationHeader()
    {
        var system = TextGateway(auth: new ExternalSystemsRenderer.HttpClientAuth("hmac"));

        var options = ExternalSystemsRenderer.RenderAdapterOptionsDotnet(system, "Library.Lending.Infrastructure.TextGateway");
        var registration = ExternalSystemsRenderer.RenderHttpClientRegistrationDotnet(system, "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("public string? AuthSecret { get; init; }", options);
        Assert.Contains("httpClient.DefaultRequestHeaders.Add(\"X-Auth\", options.AuthSecret);", registration);
        Assert.DoesNotContain("AuthenticationHeaderValue", registration);
    }

    /// <summary>Stated retry settings render a configured standard resilience handler with the exact attempts, backoff ticks, and status predicate instead of the plain handler.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RetryRendersConfiguredStandardResilienceHandler()
    {
        var system = TextGateway(retry: new ExternalSystemsRenderer.HttpClientRetry(MaxAttempts: 3, BackoffTicks: 5_000_000, RetryOnStatus: [429, 503]));

        var registration = ExternalSystemsRenderer.RenderHttpClientRegistrationDotnet(system, "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("client.AddStandardResilienceHandler(options =>", registration);
        Assert.Contains("options.Retry.MaxRetryAttempts = 3;", registration);
        Assert.Contains("options.Retry.Delay = TimeSpan.FromTicks(5000000);", registration);
        Assert.Contains("options.Retry.ShouldHandle = new PredicateBuilder<HttpResponseMessage>().HandleResult(response => (int)response.StatusCode == 429 || (int)response.StatusCode == 503);", registration);
        Assert.Contains("using Polly;", registration);
        Assert.DoesNotContain("client.AddStandardResilienceHandler();", registration);
    }

    /// <summary>A query placement renders the request fields in the query string and no JSON body.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlacementQueryRendersQueryStringWireShape()
    {
        var text = ExternalSystemsRenderer.RenderAdapterDotnet(TextGateway(ChargeOperation(placement: "query")), "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("_options.BaseAddress + \"?\" + string.Join(\"&\"", text);
        Assert.Contains("\"amount=\" + Uri.EscapeDataString(Convert.ToString(request.Amount, System.Globalization.CultureInfo.InvariantCulture) ?? \"\")", text);
        Assert.Contains("\"deduplicationKey=\" + Uri.EscapeDataString(Convert.ToString(request.DeduplicationKey, System.Globalization.CultureInfo.InvariantCulture) ?? \"\")", text);
        Assert.DoesNotContain("JsonContent.Create", text);
    }

    /// <summary>A route placement renders the request fields as escaped route path segments.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlacementRouteRendersPathWireShape()
    {
        var text = ExternalSystemsRenderer.RenderAdapterDotnet(TextGateway(ChargeOperation(placement: "route")), "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("_options.BaseAddress.TrimEnd('/') + \"/\" + string.Join(\"/\"", text);
        Assert.Contains("Uri.EscapeDataString(Convert.ToString(request.Amount, System.Globalization.CultureInfo.InvariantCulture) ?? \"\")", text);
        Assert.DoesNotContain("JsonContent.Create", text);
    }

    /// <summary>A header placement renders every request field as a request header and no JSON body.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlacementHeaderRendersHeaderWireShape()
    {
        var text = ExternalSystemsRenderer.RenderAdapterDotnet(TextGateway(ChargeOperation(placement: "header")), "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("message.Headers.Add(\"amount\", Convert.ToString(request.Amount, System.Globalization.CultureInfo.InvariantCulture) ?? \"\");", text);
        Assert.Contains("message.Headers.Add(\"deduplication-key\", Convert.ToString(request.DeduplicationKey, System.Globalization.CultureInfo.InvariantCulture) ?? \"\");", text);
        Assert.DoesNotContain("JsonContent.Create", text);
        Assert.Contains("new HttpRequestMessage(HttpMethod.Post, _options.BaseAddress);", text);
    }

    /// <summary>An envelope renders the adapter reading the response as one JSON element and deserializing the named envelope property.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EnvelopeUnwrapsNamedResponseProperty()
    {
        var text = ExternalSystemsRenderer.RenderAdapterDotnet(TextGateway(ChargeOperation(envelope: "data")), "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(WebJsonOptions, timeout.Token).ConfigureAwait(false);", text);
        Assert.Contains("envelope.TryGetProperty(\"data\", out var payload) ? payload.Deserialize<TextGatewayChargeWireResponse>(WebJsonOptions) : envelope.Deserialize<TextGatewayChargeWireResponse>(WebJsonOptions)", text);
        Assert.DoesNotContain("ReadFromJsonAsync<TextGatewayChargeWireResponse>", text);
    }

    /// <summary>A return-null status mapping returns before the success check and a refusal status mapping throws the adapter exception carrying its status code.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OnStatusReturnNullPrecedesSuccessCheckAndRefusalThrows()
    {
        var operation = ChargeOperation(onStatus:
        [
            new ExternalSystemsRenderer.ExternalStatusMapping(404, "return-null"),
            new ExternalSystemsRenderer.ExternalStatusMapping(409, "refusal/charge-conflict"),
        ]);
        var text = ExternalSystemsRenderer.RenderAdapterDotnet(TextGateway(operation), "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("if ((int)response.StatusCode == 404)", text);
        Assert.Contains("return null;", text);
        Assert.Contains("if ((int)response.StatusCode == 409)", text);
        Assert.Contains("throw new TextGatewayAdapterException(\"The charge operation answered status 409 (refusal/charge-conflict).\", \"charge\")", text);
        Assert.Contains("StatusCode = 409,", text);
        var mappingAt = text.IndexOf("if ((int)response.StatusCode == 404)", StringComparison.Ordinal);
        var ensureAt = text.IndexOf("response.EnsureSuccessStatusCode();", StringComparison.Ordinal);
        Assert.True(mappingAt >= 0 && ensureAt > mappingAt, "the status mappings render before the success check");
    }

    /// <summary>An onStatus mapping naming a declared outcome case returns that case with default field values.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OnStatusOutcomeCaseReturnsDeclaredCase()
    {
        var operation = new ExternalSystemsRenderer.ExternalOperation(
            "charge",
            "send",
            "PT30S",
            "reconcile",
            [Field("amount", "decimal")],
            null,
            [Field("amount", "decimal")],
            [Field("outcome", "string"), Field("receiptId", "string"), Field("reason", "string")],
            300_000_000,
            Outcomes:
            [
                new ExternalSystemsRenderer.OutcomeCase("succeeded", [Field("receiptId", "string")]),
                new ExternalSystemsRenderer.OutcomeCase("declined", [Field("reason", "string")]),
            ],
            OnStatus: [new ExternalSystemsRenderer.ExternalStatusMapping(409, "declined")]);
        var text = ExternalSystemsRenderer.RenderAdapterDotnet(TextGateway(operation), "Library.Lending.Infrastructure.TextGateway");

        Assert.Contains("if ((int)response.StatusCode == 409)", text);
        Assert.Contains("return new TextGatewayChargeDeclinedOutcome(default!);", text);
    }

    /// <summary>Collecting a record stating httpClient auth and retry renders the credential option, the registration header, and the configured retry handler from the record values.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CollectReadsHttpClientAuthAndRetryFromRecord()
    {
        using var temp = TestCli.Temp("sync");
        var record = SystemRecord(SystemJson(
            ChargeJson,
            ", \"httpClient\": {\"auth\": {\"scheme\": \"bearer\"}, \"retry\": {\"maxAttempts\": 2, \"baseDelay\": \"PT1S\", \"retryOnStatus\": [429]}}"));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Empty(errors);
        var options = FileText(files, "TextGatewayAdapterOptions.generated.cs");
        Assert.Contains("public string? BearerToken { get; init; }", options);
        var registration = FileText(files, "TextGatewayHttpClientRegistration.generated.cs");
        Assert.Contains("new AuthenticationHeaderValue(\"Bearer\", options.BearerToken)", registration);
        Assert.Contains("options.Retry.MaxRetryAttempts = 2;", registration);
        Assert.Contains("options.Retry.Delay = TimeSpan.FromTicks(10000000);", registration);
        Assert.Contains("(int)response.StatusCode == 429", registration);
    }

    /// <summary>Collecting a record stating retry backoffMs renders the configured retry delay in exact ticks from the record value.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CollectReadsRetryBackoffMsFromRecord()
    {
        using var temp = TestCli.Temp("sync");
        var record = SystemRecord(SystemJson(
            ChargeJson,
            ", \"httpClient\": {\"retry\": {\"maxAttempts\": 3, \"backoffMs\": 250, \"retryOnStatus\": [503]}}"));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Empty(errors);
        var registration = FileText(files, "TextGatewayHttpClientRegistration.generated.cs");
        Assert.Contains("options.Retry.MaxRetryAttempts = 3;", registration);
        Assert.Contains("options.Retry.Delay = TimeSpan.FromTicks(2500000);", registration);
        Assert.Contains("(int)response.StatusCode == 503", registration);
    }

    /// <summary>Collecting a record stating operation placement, envelope, and onStatus renders the query wire shape, the envelope unwrap, and the return-null status mapping from the record values.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CollectReadsPlacementEnvelopeAndOnStatusFromRecord()
    {
        using var temp = TestCli.Temp("sync");
        var placedCharge = """
            {"name": "charge", "direction": "send", "timeout": "PT30S", "onUnknown": "dedupe-key", "placement": "query", "envelope": "data", "onStatus": {"404": "return-null"},
             "request": [{"name": "amount", "meaning": "The amount.", "classification": "internal", "type": "decimal", "required": true},
                         {"name": "deduplicationKey", "meaning": "The key.", "classification": "internal", "type": "text", "required": true}],
             "response": [{"name": "receiptId", "meaning": "The receipt.", "classification": "internal", "type": "text", "required": true}]}
            """;
        var record = SystemRecord(SystemJson(placedCharge));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Empty(errors);
        var adapter = FileText(files, "TextGatewayAdapter.generated.cs");
        Assert.Contains("_options.BaseAddress + \"?\" + string.Join(\"&\"", adapter);
        Assert.Contains("envelope.TryGetProperty(\"data\", out var payload)", adapter);
        Assert.Contains("if ((int)response.StatusCode == 404)", adapter);
        Assert.Contains("return null;", adapter);
    }

    /// <summary>A typed receive operation with no handler mapping records a sync error naming the record and the operation while its typed send sibling still generates.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnhandledTypedReceiveRecordsSyncErrorInCollect()
    {
        using var temp = TestCli.Temp("sync");
        var record = SystemRecord(SystemJson($"{ChargeJson}, {TypedReceiveJson}"));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Contains(errors, error => error.Contains("external-system/text-gateway", StringComparison.Ordinal)
            && error.Contains("'receive-receipt'", StringComparison.Ordinal)
            && error.Contains("receive operation", StringComparison.Ordinal));
        var port = FileText(files, "ITextGateway.generated.cs");
        Assert.Contains("ChargeAsync(", port);
        Assert.DoesNotContain("ReceiveReceipt", port);
    }

    /// <summary>A prose receive operation with no typed fields keeps the established behavior: it generates nothing and records no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ProseReceiveWithoutTypedFieldsIsIgnoredInCollect()
    {
        using var temp = TestCli.Temp("sync");
        var record = SystemRecord(SystemJson($"{ChargeJson}, {ReceiveJson}"));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Empty(errors);
        Assert.DoesNotContain("ReceiveReceipt", FileText(files, "ITextGateway.generated.cs"));
    }

    /// <summary>A typed receive operation naming a handler mapping is handled outside the port and records no error.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TypedReceiveWithHandlerMappingIsIgnoredInCollect()
    {
        using var temp = TestCli.Temp("sync");
        var handledReceive = """
            {"name": "receive-receipt", "direction": "receive", "timeout": "PT0S", "onUnknown": "retry-safe", "handler": "entry-point/lending.receipt-webhook",
             "request": [{"name": "receiptId", "meaning": "The receipt.", "classification": "internal", "type": "text", "required": true}]}
            """;
        var record = SystemRecord(SystemJson($"{ChargeJson}, {handledReceive}"));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Empty(errors);
        Assert.DoesNotContain("ReceiveReceipt", FileText(files, "ITextGateway.generated.cs"));
    }

    /// <summary>A typed operation stating kind receive with no handler mapping records a sync error naming the record and the operation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnhandledKindReceiveRecordsSyncErrorInCollect()
    {
        using var temp = TestCli.Temp("sync");
        var kindReceive = """
            {"name": "receive-receipt", "kind": "receive", "timeout": "PT0S", "onUnknown": "retry-safe",
             "request": [{"name": "receiptId", "meaning": "The receipt.", "classification": "internal", "type": "text", "required": true}]}
            """;
        var record = SystemRecord(SystemJson($"{ChargeJson}, {kindReceive}"));

        var (files, errors) = Collect(temp.Path, Target(), record);

        Assert.Contains(errors, error => error.Contains("external-system/text-gateway", StringComparison.Ordinal)
            && error.Contains("'receive-receipt'", StringComparison.Ordinal)
            && error.Contains("receive operation", StringComparison.Ordinal));
        Assert.DoesNotContain("ReceiveReceipt", FileText(files, "ITextGateway.generated.cs"));
    }

    /// <summary>Rendering a system carrying a receive operation directly throws naming the record and the operation instead of generating a port method for it.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DirectRenderWithReceiveOperationThrows()
    {
        var operation = new ExternalSystemsRenderer.ExternalOperation(
            "receive-receipt",
            "receive",
            "PT0S",
            "retry-safe",
            [Field("receiptId", "string")],
            null,
            [Field("receiptId", "string")],
            null,
            0);

        var exception = Assert.Throws<InvalidOperationException>(
            () => ExternalSystemsRenderer.RenderPortDotnet(TextGateway(operation), "Library.Lending.Ports.TextGateway"));

        Assert.Contains("external-system/text-gateway", exception.Message, StringComparison.Ordinal);
        Assert.Contains("receive-receipt", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A read model keyed by its aggregate with fields stating no from resolves its mappings by name from the aggregate domain event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NameMatchedAggregateViewProjectorInfersMappingsAndKey()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = LoanReimbursedEvent(temp.Path);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("var id = @event.LoanId;", file.Content);
        Assert.Contains("@event.Amount", file.Content);
        Assert.Contains("ProjectReimbursedLoanOnLoanReimbursedEventHandler", file.Content);
    }

    /// <summary>A read model keyed by a plain field name resolves its key lookup and its field copies by name from the event carrying that field.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PlainFieldKeyedByProjectorResolvesNameMatchedKey()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = LoanReimbursedEvent(temp.Path);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "loanId", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("var id = @event.LoanId;", file.Content);
        Assert.Contains("@event.Amount", file.Content);
    }

    /// <summary>A read model keyed by an object stating its field and declared from source resolves its key from that source event.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ObjectKeyedByWithDeclaredFromResolvesKeySource()
    {
        using var temp = ModelFixture.Prepare("small");
        var domainEvent = LoanReimbursedEvent(temp.Path);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": {"field": "loanId", "from": "domain-event/loan.reimbursed#loanId"}, "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("var id = @event.LoanId;", file.Content);
        Assert.Contains("@event.Amount", file.Content);
    }

    /// <summary>A name-matched aggregate view under PostgreSQL EF Core keeps the idempotent unique-insert race handling on creation.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NameMatchedProjectorPreservesPostgreSqlUniqueInsertRaceHandling()
    {
        using var temp = ModelFixture.Prepare("small");
        DeclarePostgreSqlEfCore(temp.Path);
        var domainEvent = LoanReimbursedEvent(temp.Path);
        var record = TestModel.Record(
            "read-model",
            "read-model/lending.reimbursed-loan",
            Path.Combine(temp.Path, ".litespec", "behavior", "modules", "lending", "read-models", "reimbursed-loan", "reimbursed-loan.yaml"),
            """{"title": "Reimbursed loan", "summary": "Loans reimbursed to their readers.", "keyedBy": "aggregate/lending.loan", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), domainEvent, record);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "read-model-projectors"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("var id = @event.LoanId;", file.Content);
        Assert.Contains("catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: \"23505\" })", file.Content);
        Assert.Contains("EntityState.Detached", file.Content);
    }

    /// <summary>One typed charge operation JSON object with a deduplication key and a typed response.</summary>
    private const string ChargeJson = """
        {"name": "charge", "direction": "send", "timeout": "PT30S", "onUnknown": "dedupe-key",
         "request": [{"name": "amount", "meaning": "The amount.", "classification": "internal", "type": "decimal", "required": true},
                     {"name": "deduplicationKey", "meaning": "The key.", "classification": "internal", "type": "text", "required": true}],
         "response": [{"name": "receiptId", "meaning": "The receipt.", "classification": "internal", "type": "text", "required": true}]}
        """;

    /// <summary>One prose receive operation JSON object with no typed fields.</summary>
    private const string ReceiveJson = """
        {"name": "receive-receipt", "direction": "receive", "timeout": "PT0S", "onUnknown": "retry-safe", "response": "The receipt id."}
        """;

    /// <summary>One typed receive operation JSON object with no handler mapping.</summary>
    private const string TypedReceiveJson = """
        {"name": "receive-receipt", "direction": "receive", "timeout": "PT0S", "onUnknown": "retry-safe",
         "request": [{"name": "receiptId", "meaning": "The receipt.", "classification": "internal", "type": "text", "required": true}]}
        """;

    /// <summary>The convention-derived external-systems target the collect calls render for.</summary>
    /// <returns>The sync target.</returns>
    private static SyncTarget Target() =>
        new("external-systems", "dotnet", "apps/api/src/Modules/Library.{Module}", "Library.{Module}", "marten");

    /// <summary>One external-system record of the identifier, in the module when one is named, with the JSON fields.</summary>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <param name="module">The module name, or null outside every module folder.</param>
    /// <param name="id">The record identifier.</param>
    /// <returns>The external-system record.</returns>
    private static Record SystemRecord(string json, string? module = "lending", string id = "external-system/text-gateway") =>
        new()
        {
            Type = RecordTypes.ExternalSystem,
            Id = id,
            Title = "Text gateway",
            Module = module,
            Raw = JsonElement.Parse(json),
        };

    /// <summary>The JSON object of one text-gateway record holding the operations and extra members.</summary>
    /// <param name="operations">The operation JSON objects, comma-separated.</param>
    /// <param name="extra">Extra JSON members after the operations, with a leading comma when present.</param>
    /// <returns>The record JSON.</returns>
    private static string SystemJson(string operations, string extra = "") =>
        $$"""{"title": "Text gateway", "summary": "The text gateway sends notices.", "operations": [{{operations}}]{{extra}}}""";

    /// <summary>Collects the files and errors of the records under one target.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="target">The sync target.</param>
    /// <param name="records">The records the model holds.</param>
    /// <returns>The rendered files and the sync errors.</returns>
    private static (List<SyncPlan.SyncedFile> Files, List<string> Errors) Collect(string root, SyncTarget target, params Record[] records)
    {
        var files = new List<SyncPlan.SyncedFile>();
        var errors = new List<string>();
        ExternalSystemsRenderer.Collect(TestModel.Model(TestModel.Config(root), records), target, files, errors);

        return (files, errors);
    }

    /// <summary>The text of the one rendered file with the name.</summary>
    /// <param name="files">The rendered files.</param>
    /// <param name="fileName">The file name to find.</param>
    /// <returns>The file text.</returns>
    private static string FileText(List<SyncPlan.SyncedFile> files, string fileName) =>
        Assert.Single(files, file => Path.GetFileName(file.AbsolutePath) == fileName).Content;

    /// <summary>Declares PostgreSQL with EF Core as the fixture .NET persistence choice.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void DeclarePostgreSqlEfCore(string root)
    {
        var file = Path.Combine(root, ".litespec", "project.yaml");
        var text = File.ReadAllText(file);
        const string modules = "    modules: apps/api/src/Modules/Library.Lending\n";

        Assert.Contains(modules, text);
        File.WriteAllText(file, text.Replace(
            modules,
            modules + "    persistence:\n      provider: postgresql\n      orm: efcore\n",
            StringComparison.Ordinal));
    }

    /// <summary>The loan reimbursed domain-event record of the prepared fixture, carrying the loan identity and amount the name-matched views copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The domain-event record.</returns>
    private static Record LoanReimbursedEvent(string root) => TestModel.Record(
        "domain-event",
        "domain-event/loan.reimbursed",
        Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "loan-reimbursed.yaml"),
        """{"title": "Loan reimbursed", "summary": "A loan was reimbursed.", "fields": [{"name": "loanId", "meaning": "The reimbursed loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}, {"name": "amount", "meaning": "The reimbursed amount.", "type": "money", "required": true}]}""");
}
