using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the WebApi transport renderer keeps server-bound inputs off client DTOs, binds query collections as arrays, and never writes a default value on a DTO or endpoint parameter.</summary>
public sealed class WebApiTransportRendererTests
{
    /// <summary>A POST command request excludes every session, clock and system sourced input, including the claim-bound acting account, while the endpoint binds those values from the session, the clock and a minted identity.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PostRequestExcludesServerBoundSourcesAndEndpointBindsThem()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "inputs": [{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}, {"name": "tags", "meaning": "The list tags.", "type": "list", "required": false, "origin": "caller", "items": {"type": "text"}}, {"name": "actingAccountId", "meaning": "The acting account.", "type": "id", "identifies": "actor/account", "required": true, "origin": "caller", "source": "session"}, {"name": "workspaceId", "meaning": "The verified workspace.", "type": "id", "identifies": "aggregate/lending.workspace", "required": true, "origin": "verified-claim", "source": "session"}, {"name": "startsAt", "meaning": "When the list starts.", "type": "date-time", "required": true, "origin": "caller", "source": "clock"}, {"name": "batchId", "meaning": "The system batch.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "source": "system"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}""");

        var request = WebApiTransportRenderer.RenderRequestDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Requests", "Library.{Module}");
        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Inputs",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Outputs",
            "Library.Lending.WebApi.Module.CreateTodoList.Requests",
            "Library.Lending.WebApi.Module.CreateTodoList.Responses",
            "Library.{Module}");

        Assert.Contains("public sealed class CreateTodoListRequest\n{", request);
        Assert.Contains("    public string Title { get; init; }", request);
        Assert.Contains("    public IReadOnlyList<string>? Tags { get; init; }", request);
        Assert.DoesNotContain("public sealed record", request, StringComparison.Ordinal);
        Assert.DoesNotContain("ActingAccountId", request, StringComparison.Ordinal);
        Assert.DoesNotContain("WorkspaceId", request, StringComparison.Ordinal);
        Assert.DoesNotContain("StartsAt", request, StringComparison.Ordinal);
        Assert.DoesNotContain("BatchId", request, StringComparison.Ordinal);

        Assert.Contains("VerifiedSession session", endpoint);
        Assert.Contains("TimeProvider timeProvider", endpoint);
        Assert.Contains("session.ActingAccountId", endpoint);
        Assert.Contains("session.WorkspaceId", endpoint);
        Assert.Contains("timeProvider.GetUtcNow()", endpoint);
        Assert.Contains("CopyId.New()", endpoint);
        Assert.DoesNotContain("request.ActingAccountId", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("request.StartsAt", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("request.BatchId", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("{batchId", endpoint, StringComparison.Ordinal);
    }

    /// <summary>A GET query string excludes every server-bound input, including a system sourced input, and renders its collection properties as arrays at the top level and inside its part records, so Minimal API query binding on the AsParameters record succeeds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GetQueryStringExcludesServerBoundSourcesAndEmitsArrays()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}, {"name": "tags", "meaning": "The loan tags.", "type": "list", "required": false, "origin": "caller", "items": {"type": "text"}}, {"name": "bookIds", "meaning": "The listed books.", "type": "list", "required": true, "origin": "caller", "items": {"type": "id", "identifies": "aggregate/lending.book"}}, {"name": "actingAccountId", "meaning": "The acting account.", "type": "id", "identifies": "actor/account", "required": true, "origin": "caller", "source": "session"}, {"name": "asOf", "meaning": "The moment to list as of.", "type": "date-time", "required": true, "origin": "caller", "source": "clock"}, {"name": "batchId", "meaning": "The system batch.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "source": "system"}, {"name": "filter", "meaning": "The loan filter.", "type": "object", "required": false, "origin": "caller", "fields": [{"name": "tags", "meaning": "The filter tags.", "type": "list", "required": false, "origin": "caller", "items": {"type": "text"}}, {"name": "bookIds", "meaning": "The filter books.", "type": "list", "required": true, "origin": "caller", "items": {"type": "id", "identifies": "aggregate/lending.book"}}]}, {"name": "lines", "meaning": "The loan lines.", "type": "list", "required": false, "origin": "caller", "items": {"fields": [{"name": "loanIds", "meaning": "The line loans.", "type": "list", "required": true, "origin": "caller", "items": {"type": "id", "identifies": "aggregate/lending.loan"}}, {"name": "note", "meaning": "The line note.", "type": "text", "required": false, "origin": "caller"}]}}, {"name": "tagGroups", "meaning": "The tag groups.", "type": "list", "required": false, "origin": "caller", "items": {"type": "list", "required": false, "origin": "caller", "items": {"type": "text"}}}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");

        var queryString = WebApiTransportRenderer.RenderQueryStringDotnet(
            record, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans.Requests", "Library.{Module}");
        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Inputs",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Outputs",
            "Library.Lending.WebApi.Loans.ListLoans.Requests",
            "Library.Lending.WebApi.Loans.ListLoans.Responses",
            "Library.{Module}");

        Assert.Contains("[FromQuery(Name = \"status\")]\n    public string? Status { get; init; }", queryString);
        Assert.Contains("[FromQuery(Name = \"tags\")]\n    public string[]? Tags { get; init; }", queryString);
        Assert.Contains("[FromQuery(Name = \"bookIds\")]\n    public BookId[] BookIds { get; init; }", queryString);
        Assert.Contains("[FromQuery(Name = \"filter\")]\n    public ListLoansQueryStringFilter? Filter { get; init; }", queryString);
        Assert.Contains("[FromQuery(Name = \"lines\")]\n    public ListLoansQueryStringLineRow[]? Lines { get; init; }", queryString);
        Assert.Contains("[FromQuery(Name = \"tagGroups\")]\n    public string[][]? TagGroups { get; init; }", queryString);
        Assert.Contains("    public ListLoansQueryString()\n", queryString);
        Assert.DoesNotContain("IReadOnlyList", queryString, StringComparison.Ordinal);
        Assert.DoesNotContain("using System.Collections.Generic;", queryString, StringComparison.Ordinal);
        Assert.DoesNotContain("ActingAccountId", queryString, StringComparison.Ordinal);
        Assert.DoesNotContain("AsOf", queryString, StringComparison.Ordinal);
        Assert.DoesNotContain("BatchId", queryString, StringComparison.Ordinal);

        Assert.Contains("[AsParameters] ListLoansQueryString query", endpoint);
        Assert.Contains("session.ActingAccountId", endpoint);
        Assert.Contains("timeProvider.GetUtcNow()", endpoint);
        Assert.Contains("CopyId.New()", endpoint);
        Assert.DoesNotContain("query.ActingAccountId", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("query.AsOf", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("query.BatchId", endpoint, StringComparison.Ordinal);
    }

    /// <summary>An explicit route placeholder that matches a session, clock or system sourced input creates no route binding: the route DTO stays empty of that input, no route parameter stands on the endpoint signature, and the endpoint binds the value from the session, the clock or a minted identity ahead of any route value.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ServerBoundRoutePlaceholderIsExcludedFromRouteDtoAndBoundServerSide()
    {
        using var temp = TestCli.Temp("sync");
        var command = TestModel.Record(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies/{batchId}/{actingAccountId}"}, "inputs": [{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}, {"name": "batchId", "meaning": "The system batch.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller", "source": "system"}, {"name": "actingAccountId", "meaning": "The acting account.", "type": "id", "identifies": "actor/account", "required": true, "origin": "caller", "source": "session"}, {"name": "startsAt", "meaning": "When the list starts.", "type": "date-time", "required": true, "origin": "caller", "source": "clock"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}""");
        var query = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans/{actingAccountId}"}, "inputs": [{"name": "actingAccountId", "meaning": "The acting account.", "type": "id", "identifies": "actor/account", "required": true, "origin": "caller", "source": "session"}, {"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");

        var commandRoute = WebApiTransportRenderer.RenderRouteDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Requests", "Library.{Module}");
        var commandRequest = WebApiTransportRenderer.RenderRequestDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Requests", "Library.{Module}");
        var commandEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Inputs",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Outputs",
            "Library.Lending.WebApi.Module.CreateTodoList.Requests",
            "Library.Lending.WebApi.Module.CreateTodoList.Responses",
            "Library.{Module}");
        var queryRoute = WebApiTransportRenderer.RenderRouteDotnet(
            query, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans.Requests", "Library.{Module}");
        var queryEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            query, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Inputs",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Outputs",
            "Library.Lending.WebApi.Loans.ListLoans.Requests",
            "Library.Lending.WebApi.Loans.ListLoans.Responses",
            "Library.{Module}");

        Assert.Contains("public sealed class CreateTodoListRoute\n{", commandRoute);
        Assert.Contains("    public CreateTodoListRoute()\n", commandRoute);
        Assert.DoesNotContain("public sealed record", commandRoute, StringComparison.Ordinal);
        Assert.DoesNotContain("BatchId", commandRoute, StringComparison.Ordinal);
        Assert.DoesNotContain("ActingAccountId", commandRoute, StringComparison.Ordinal);
        Assert.Contains("    public string Title { get; init; }", commandRequest);
        Assert.DoesNotContain("BatchId", commandRequest, StringComparison.Ordinal);
        Assert.DoesNotContain("ActingAccountId", commandRequest, StringComparison.Ordinal);
        Assert.DoesNotContain("StartsAt", commandRequest, StringComparison.Ordinal);

        Assert.Contains("session.ActingAccountId", commandEndpoint);
        Assert.Contains("timeProvider.GetUtcNow()", commandEndpoint);
        Assert.Contains("CopyId.New()", commandEndpoint);
        Assert.DoesNotContain("CopyId batchId", commandEndpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("route.BatchId", commandEndpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("route.ActingAccountId", commandEndpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("request.BatchId", commandEndpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("[AsParameters]", commandEndpoint, StringComparison.Ordinal);

        Assert.Contains("public sealed class ListLoansRoute\n{", queryRoute);
        Assert.DoesNotContain("public sealed record", queryRoute, StringComparison.Ordinal);
        Assert.DoesNotContain("ActingAccountId", queryRoute, StringComparison.Ordinal);
        Assert.Contains("[AsParameters] ListLoansQueryString query", queryEndpoint);
        Assert.Contains("session.ActingAccountId", queryEndpoint);
        Assert.DoesNotContain("[AsParameters] ListLoansRoute route", queryEndpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("route.ActingAccountId", queryEndpoint, StringComparison.Ordinal);
    }

    /// <summary>Optional struct inputs render as nullable parameters with no default value on the request, the query string and the endpoint signature, so build-time OpenAPI generation cannot throw on a non-nullable struct default.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalStructParametersCarryNoDefaultValue()
    {
        using var temp = TestCli.Temp("sync");
        var inputs = """[{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}, {"name": "pageSize", "meaning": "The page size.", "type": "integer", "required": false, "origin": "caller"}, {"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": false, "origin": "caller"}, {"name": "dueDate", "meaning": "The due day.", "type": "date", "required": false, "origin": "caller"}, {"name": "urgent", "meaning": "Whether the request is urgent.", "type": "boolean", "required": true, "origin": "caller"}]""";
        var command = TestModel.Record(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "inputs": """ + inputs + """, "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}""");
        var query = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "inputs": """ + inputs + """, "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");

        var request = WebApiTransportRenderer.RenderRequestDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Requests", "Library.{Module}");
        var queryString = WebApiTransportRenderer.RenderQueryStringDotnet(
            query, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans.Requests", "Library.{Module}");
        var commandEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Inputs",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Outputs",
            "Library.Lending.WebApi.Module.CreateTodoList.Requests",
            "Library.Lending.WebApi.Module.CreateTodoList.Responses",
            "Library.{Module}");
        var queryEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            query, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Inputs",
            "Library.Lending.Application.UseCases.Loans.ListLoans.Outputs",
            "Library.Lending.WebApi.Loans.ListLoans.Requests",
            "Library.Lending.WebApi.Loans.ListLoans.Responses",
            "Library.{Module}");

        Assert.Contains("    public int? PageSize { get; init; }", request);
        Assert.Contains("    public LoanId? LoanId { get; init; }", request);
        Assert.Contains("    public DateOnly? DueDate { get; init; }", request);
        Assert.Contains("    public bool Urgent { get; init; }", request);
        Assert.Contains("    public int? PageSize { get; init; }", queryString);

        foreach (var text in new[] { request, queryString, commandEndpoint, queryEndpoint })
        {
            Assert.DoesNotContain("= default", text, StringComparison.Ordinal);
        }
    }

    /// <summary>A query-string part record renders every collection field as an array, including collections inside a nested part record and a collection of collections, so no read-only list type stands on any part of the AsParameters query binding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void QueryStringPartRecordEmitsArraysForCollectionFields()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "inputs": [{"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");
        var lineFields = new[]
        {
            new WebApiTransportRenderer.TransportField("loanIds", "The line loans.", "IReadOnlyList<LoanId>", "aggregate/lending.loan"),
            new WebApiTransportRenderer.TransportField("quantities", "The line quantities.", "IReadOnlyList<int>?"),
        };
        var fields = new[]
        {
            new WebApiTransportRenderer.TransportField("tags", "The filter tags.", "IReadOnlyList<string>?"),
            new WebApiTransportRenderer.TransportField("bookIds", "The filter books.", "IReadOnlyList<BookId>", "aggregate/lending.book"),
            new WebApiTransportRenderer.TransportField("matrix", "The tag groups.", "IReadOnlyList<IReadOnlyList<string>>?"),
            new WebApiTransportRenderer.TransportField("lines", "The loan lines.", "IReadOnlyList<ListLoansQueryStringLine>", null, "ListLoansQueryStringLine", lineFields),
        };

        var part = WebApiTransportRenderer.RenderPartDotnet(
            record, "ListLoansQueryStringFilter", fields,
            "Library.Lending.WebApi.Loans.ListLoans.Requests", "Library.{Module}", "The loan filter.", "query-string");
        var linePart = WebApiTransportRenderer.RenderPartDotnet(
            record, "ListLoansQueryStringLine", lineFields,
            "Library.Lending.WebApi.Loans.ListLoans.Requests", "Library.{Module}", "The loan lines.", "query-string");

        Assert.Contains("    public string[]? Tags { get; init; }", part);
        Assert.Contains("    public BookId[] BookIds { get; init; }", part);
        Assert.Contains("    public string[][]? Matrix { get; init; }", part);
        Assert.Contains("    public ListLoansQueryStringLine[] Lines { get; init; }", part);
        Assert.DoesNotContain("IReadOnlyList", part, StringComparison.Ordinal);
        Assert.DoesNotContain("using System.Collections.Generic;", part, StringComparison.Ordinal);
        Assert.Contains("    public LoanId[] LoanIds { get; init; }", linePart);
        Assert.Contains("    public int[]? Quantities { get; init; }", linePart);
        Assert.DoesNotContain("IReadOnlyList", linePart, StringComparison.Ordinal);
        Assert.DoesNotContain("using System.Collections.Generic;", linePart, StringComparison.Ordinal);
    }

    /// <summary>Route and response DTOs and an endpoint route parameter render struct typed values with no default value: a POST endpoint carries its route identity as an individual parameter, a GET endpoint carries its route record with AsParameters, and neither signature nor DTO writes a default clause build-time OpenAPI generation rejects.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RouteAndResponseDtosCarryNoDefaultValueOnStructParameters()
    {
        using var temp = TestCli.Temp("sync");
        var command = TestModel.Record(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies/{copyId}"}, "inputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true, "origin": "caller"}, {"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}, {"name": "pageSize", "meaning": "The page size.", "type": "integer", "required": false, "origin": "caller"}, {"name": "dueDate", "meaning": "The due day.", "type": "date", "required": false, "origin": "caller"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}""");
        var query = TestModel.Record(
            "use-case", "use-case/lending.get-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Get Loan", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans/{loanId}"}, "inputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller"}, {"name": "status", "meaning": "The loan status filter.", "type": "text", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");

        var request = WebApiTransportRenderer.RenderRequestDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Requests", "Library.{Module}");
        var commandRoute = WebApiTransportRenderer.RenderRouteDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Requests", "Library.{Module}");
        var commandResponse = WebApiTransportRenderer.RenderResponseDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Responses", "Library.{Module}");
        var commandEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            command, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Inputs",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Outputs",
            "Library.Lending.WebApi.Module.CreateTodoList.Requests",
            "Library.Lending.WebApi.Module.CreateTodoList.Responses",
            "Library.{Module}");
        var queryRoute = WebApiTransportRenderer.RenderRouteDotnet(
            query, "GetLoan", "Library.Lending.WebApi.Loans.GetLoan.Requests", "Library.{Module}");
        var queryResponse = WebApiTransportRenderer.RenderResponseDotnet(
            query, "GetLoan", "Library.Lending.WebApi.Loans.GetLoan.Responses", "Library.{Module}");
        var queryEndpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            query, "GetLoan", "Library.Lending.WebApi.Loans.GetLoan",
            "Library.Lending.Application.UseCases.Loans.GetLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.GetLoan.Outputs",
            "Library.Lending.WebApi.Loans.GetLoan.Requests",
            "Library.Lending.WebApi.Loans.GetLoan.Responses",
            "Library.{Module}");

        Assert.Contains("    public int? PageSize { get; init; }", request);
        Assert.Contains("    public DateOnly? DueDate { get; init; }", request);
        Assert.DoesNotContain("CopyId", request, StringComparison.Ordinal);
        Assert.Contains("[FromRoute]\n    public CopyId CopyId { get; init; }", commandRoute);
        Assert.Contains("    public CopyId CopyId { get; init; }", commandResponse);
        Assert.Contains("CopyId copyId", commandEndpoint);
        Assert.Contains("[FromRoute]\n    public LoanId LoanId { get; init; }", queryRoute);
        Assert.Contains("    public LoanId LoanId { get; init; }", queryResponse);
        Assert.Contains("[AsParameters] GetLoanRoute route", queryEndpoint);

        foreach (var text in new[] { request, commandRoute, commandResponse, commandEndpoint, queryRoute, queryResponse, queryEndpoint })
        {
            Assert.DoesNotContain("= default", text, StringComparison.Ordinal);
        }
    }

    /// <summary>A response with more fields than the positional cap still renders as a sealed class whose explicit constructor the endpoint calls positionally in the same order, never with an object initializer that has no parameterless constructor to bind to.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ResponseWithManyFieldsIsConstructedPositionallyMatchingGeneratedRecord()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "inputs": [{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "first", "meaning": "The first value.", "type": "text", "required": true}, {"name": "second", "meaning": "The second value.", "type": "text", "required": true}, {"name": "third", "meaning": "The third value.", "type": "text", "required": true}, {"name": "fourth", "meaning": "The fourth value.", "type": "text", "required": true}, {"name": "fifth", "meaning": "The fifth value.", "type": "text", "required": true}, {"name": "sixth", "meaning": "The sixth value.", "type": "text", "required": true}, {"name": "seventh", "meaning": "The seventh value.", "type": "text", "required": true}, {"name": "eighth", "meaning": "The eighth value.", "type": "text", "required": true}]}""");

        var response = WebApiTransportRenderer.RenderResponseDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList.Responses", "Library.{Module}");
        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Inputs",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Outputs",
            "Library.Lending.WebApi.Module.CreateTodoList.Requests",
            "Library.Lending.WebApi.Module.CreateTodoList.Responses",
            "Library.{Module}");

        Assert.Contains("public sealed class CreateTodoListResponse\n{", response);
        Assert.Contains("    public string First { get; init; }", response);
        Assert.Contains("    public string Eighth { get; init; }", response);
        Assert.DoesNotContain("public sealed record", response, StringComparison.Ordinal);
        Assert.Contains("new CreateTodoListResponse(result.First, result.Second, result.Third, result.Fourth, result.Fifth, result.Sixth, result.Seventh, result.Eighth)", endpoint);
        Assert.DoesNotContain("new CreateTodoListResponse {", endpoint, StringComparison.Ordinal);
    }

    /// <summary>The endpoint contract holds only the method, route pattern and success status: the granted permission and the declared refusal stay out of the contract file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EndpointContractHoldsOnlyMethodPatternAndSuccessStatus()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Records(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "access": {"grant": "permission/manage-copies", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}], "results": [{"outcome": "refusal", "meaning": "The copy is already registered.", "refusal": "refusal/lending.copy-already-registered"}]}""")[0];

        var contract = WebApiTransportRenderer.RenderEndpointContractDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList");

        Assert.Contains("namespace Library.Lending.WebApi.Module.CreateTodoList;", contract);
        Assert.Contains("public static class CreateTodoListEndpointContract", contract);
        Assert.Contains("/// <implements>use-case/lending.create-todo-list#contract</implements>", contract);
        Assert.Contains("// <auto-generated/>", contract);
        Assert.DoesNotContain("// <auto-generated />", contract, StringComparison.Ordinal);
        Assert.Contains("public const string Method = \"POST\";", contract);
        Assert.Contains("public const string Pattern = \"/api/lending/copies\";", contract);
        Assert.Contains("public const int SuccessStatus = 201;", contract);
        Assert.DoesNotContain("permission/manage-copies", contract, StringComparison.Ordinal);
        Assert.DoesNotContain("lending.copy-already-registered", contract, StringComparison.Ordinal);
        Assert.DoesNotContain("Permissions", contract, StringComparison.Ordinal);
        Assert.DoesNotContain("RefusalCodes", contract, StringComparison.Ordinal);
    }

    /// <summary>Permissions and refusal codes render as standalone sibling types of the contract, and render nothing when the use case declares neither.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PermissionsAndRefusalCodesRenderStandaloneAndAbsentWhenUndeclared()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Records(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "access": {"grant": "permission/manage-copies", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}], "results": [{"outcome": "refusal", "meaning": "The copy is already registered.", "refusal": "refusal/lending.copy-already-registered"}]}""")[0];
        var model = TestModel.Model(TestModel.Config(temp.Path), record);
        var bare = TestModel.Record(
            "use-case", "use-case/lending.list-loans", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "List Loans", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans"}, "inputs": [{"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");
        var bareModel = TestModel.Model(TestModel.Config(temp.Path), bare);

        var permissions = WebApiTransportRenderer.RenderPermissionsDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList");
        var refusalCodes = WebApiTransportRenderer.RenderRefusalCodesDotnet(
            model, record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList");

        Assert.NotNull(permissions);
        Assert.Contains("namespace Library.Lending.WebApi.Module.CreateTodoList;", permissions!);
        Assert.Contains("public static class CreateTodoListPermissions", permissions!);
        Assert.Contains("public const string ManageCopies = \"permission/manage-copies\";", permissions!);
        Assert.Contains("/// <implements>use-case/lending.create-todo-list#permissions</implements>", permissions!);
        Assert.NotNull(refusalCodes);
        Assert.Contains("public static class CreateTodoListRefusalCodes", refusalCodes!);
        Assert.Contains("public const string CopyAlreadyRegistered = \"lending.copy-already-registered\";", refusalCodes!);
        Assert.Contains("/// <implements>use-case/lending.create-todo-list#refusals</implements>", refusalCodes!);
        Assert.Null(WebApiTransportRenderer.RenderPermissionsDotnet(bare, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans"));
        Assert.Null(WebApiTransportRenderer.RenderRefusalCodesDotnet(bareModel, bare, "ListLoans", "Library.Lending.WebApi.Loans.ListLoans"));
    }

    /// <summary>One refusal code renders as one standalone refusal-fields type in the module namespace, holding the code and the request fields of its declaring operations, with no aggregate or nested type.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefusalFieldsRenderOneStandaloneTypePerCode()
    {
        var content = WebApiTransportRenderer.RenderRefusalFieldsDotnet(
            "Library.Lending", "lending.not-found", "NotFoundRefusalFields", ["Status"]);

        Assert.Contains("namespace Library.Lending;", content);
        Assert.Contains("public static class NotFoundRefusalFields", content);
        Assert.Contains("public const string Code = \"lending.not-found\";", content);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", content);
        Assert.Contains("// <auto-generated/>", content);
        Assert.Contains("public static readonly string[] Fields = [\"Status\"];", content);
        Assert.DoesNotContain("LendingRefusalFields", content, StringComparison.Ordinal);
        Assert.Equal(1, content.Split("public static class").Length - 1);
    }

    /// <summary>A list output named rows renders its row part type with the Row suffix stated once, never RowRow.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ListOutputNamedRowsRendersRowSuffixOnce()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.read-trial-balance", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Read Trial Balance", "kind": "command", "http": {"method": "POST", "route": "/api/lending/trial-balances"}, "inputs": [{"name": "title", "meaning": "The balance title.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "rows", "meaning": "The balance rows.", "type": "list", "required": true, "items": {"fields": [{"name": "accountId", "meaning": "The account.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}, {"name": "balance", "meaning": "The balance.", "type": "decimal", "required": true}]}}]}""");

        var response = WebApiTransportRenderer.RenderResponseDotnet(
            record, "ReadTrialBalance", "Library.Lending.WebApi.Module.ReadTrialBalance.Responses", "Library.{Module}");

        Assert.Contains("public IReadOnlyList<ReadTrialBalanceResponseRow> Rows { get; init; }", response);
        Assert.DoesNotContain("RowRow", response, StringComparison.Ordinal);
    }

    /// <summary>An endpoint registration chain whose metadata call exceeds 140 characters wraps one metadata argument per line instead of standing on one long line.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EndpointRegistrationChainWrapsLongMetadataCall()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Records(
            "use-case", "use-case/lending.create-todo-list", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Create Todo List", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "access": {"grant": "permission/manage-copies", "tenant": "own"}, "inputs": [{"name": "title", "meaning": "The list title.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}], "results": [{"outcome": "refusal", "meaning": "The copy is already registered.", "refusal": "refusal/lending.copy-already-registered"}]}""")[0];

        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "CreateTodoList", "Library.Lending.WebApi.Module.CreateTodoList",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Inputs",
            "Library.Lending.Application.UseCases.Module.CreateTodoList.Outputs",
            "Library.Lending.WebApi.Module.CreateTodoList.Requests",
            "Library.Lending.WebApi.Module.CreateTodoList.Responses",
            "Library.{Module}");

        Assert.Contains(".WithMetadata(new LiteSpecEndpointMetadata(\n                \"use-case/lending.create-todo-list\",", endpoint);
        Assert.DoesNotContain(".WithMetadata(new LiteSpecEndpointMetadata(\"use-case/lending.create-todo-list\"", endpoint, StringComparison.Ordinal);
    }
}
