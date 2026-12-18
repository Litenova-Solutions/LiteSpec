using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Expansion coverage for the query and WebApi transport renderers: every generated transport type is public, sealed, and non-partial.</summary>
public sealed class QueryAndWebApiRendererExpansionTests
{
    /// <summary>A GET query renders its route and query-string records as public sealed records with FromRoute and FromQuery bindings and no partial declaration.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GetQueryRendersSealedRouteAndQueryStringRecords()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.read-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Read Loan", "summary": "Reads one loan.", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans/{loanId}"}, "access": {"grant": "permission/read-loans", "tenant": "own"}, "inputs": [{"name": "loanId", "meaning": "The loan to read.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller"}, {"name": "status", "meaning": "The loan status filter.", "type": "choice", "required": false, "origin": "caller"}], "outputs": {"include": {"rows": {"fields": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}}}}""");

        var route = WebApiTransportRenderer.RenderRouteDotnet(record, "ReadLoan", "Library.Lending.WebApi.Loans.ReadLoan.Requests", "Library.{Module}");
        var queryString = WebApiTransportRenderer.RenderQueryStringDotnet(record, "ReadLoan", "Library.Lending.WebApi.Loans.ReadLoan.Requests", "Library.{Module}");

        Assert.Contains("public sealed record ReadLoanRoute(", route);
        Assert.Contains("[FromRoute] LoanId LoanId", route);
        Assert.DoesNotContain("partial", route, StringComparison.Ordinal);
        Assert.Contains("public sealed record ReadLoanQueryString(", queryString);
        Assert.Contains("[FromQuery(Name = \"status\")] string? Status", queryString);
        Assert.DoesNotContain("partial", queryString, StringComparison.Ordinal);
    }

    /// <summary>A POST command renders its request and response records as public sealed records under the fixed Request and Response names.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PostCommandRendersSealedRequestAndResponseRecords()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.register-copy", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Register Copy", "kind": "command", "http": {"method": "POST", "route": "/api/lending/copies"}, "inputs": [{"name": "shelf", "meaning": "The home shelf where the copy belongs.", "type": "text", "required": true, "origin": "caller"}], "outputs": [{"name": "copyId", "meaning": "The registered copy.", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}""");

        var request = WebApiTransportRenderer.RenderRequestDotnet(record, "RegisterCopy", "Library.Lending.WebApi.Copies.RegisterCopy.Requests", "Library.{Module}");
        var response = WebApiTransportRenderer.RenderResponseDotnet(record, "RegisterCopy", "Library.Lending.WebApi.Copies.RegisterCopy.Responses", "Library.{Module}");

        Assert.Contains("public sealed record RegisterCopyRequest(", request);
        Assert.Contains("    string Shelf);", request);
        Assert.DoesNotContain("partial", request, StringComparison.Ordinal);
        Assert.Contains("public sealed record RegisterCopyResponse(", response);
        Assert.Contains("    CopyId CopyId);", response);
        Assert.DoesNotContain("partial", response, StringComparison.Ordinal);
    }

    /// <summary>The generated endpoint is a public sealed class mapping through Map only, with no partial hooks and no MapEndpoint method.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EndpointRendersSealedWithMapOnly()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case", "use-case/lending.read-loan", Path.Combine(temp.Path, "use-cases.yaml"),
            """{"title": "Read Loan", "summary": "Reads one loan.", "kind": "query", "http": {"method": "GET", "route": "/api/lending/loans/{loanId}"}, "inputs": [{"name": "loanId", "meaning": "The loan to read.", "type": "id", "identifies": "aggregate/lending.loan", "required": true, "origin": "caller"}], "outputs": [{"name": "loanId", "meaning": "The loan.", "type": "id", "identifies": "aggregate/lending.loan", "required": true}]}""");
        var model = TestModel.Model(TestModel.Config(temp.Path), record);

        var endpoint = WebApiTransportRenderer.RenderEndpointDotnet(
            record, "ReadLoan", "Library.Lending.WebApi.Loans.ReadLoan",
            "Library.Lending.Application.UseCases.Loans.ReadLoan.Inputs",
            "Library.Lending.Application.UseCases.Loans.ReadLoan.Outputs",
            "Library.Lending.WebApi.Loans.ReadLoan.Requests",
            "Library.Lending.WebApi.Loans.ReadLoan.Responses",
            "Library.{Module}", model);

        Assert.Contains("public sealed class ReadLoanEndpoint : IEndpoint", endpoint);
        Assert.Contains("public void Map(IEndpointRouteBuilder group)", endpoint);
        Assert.Contains("group.MapGet(\"/api/lending/loans/{loanId:guid}\", HandleAsync)", endpoint);
        Assert.DoesNotContain("MapEndpoint", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("partial", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("OnBeforeSend", endpoint, StringComparison.Ordinal);
        Assert.DoesNotContain("OnAfterResult", endpoint, StringComparison.Ordinal);
    }
}
