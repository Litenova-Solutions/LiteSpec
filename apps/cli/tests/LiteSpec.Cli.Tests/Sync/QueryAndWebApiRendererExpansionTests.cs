using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Expansion coverage for the query and WebApi transport renderers: every generated transport type is public, sealed, and non-partial.</summary>
public sealed class QueryAndWebApiRendererExpansionTests
{
    /// <summary>A GET query renders its route and query-string DTOs as public sealed classes with a parameterless binding constructor, FromRoute and FromQuery attributes on their properties, and no partial declaration.</summary>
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

        Assert.Contains("public sealed class ReadLoanRoute\n{", route);
        Assert.Contains("    public ReadLoanRoute()\n", route);
        Assert.Contains("[FromRoute]\n    public LoanId LoanId { get; init; }", route);
        Assert.DoesNotContain("partial", route, StringComparison.Ordinal);
        Assert.Contains("public sealed class ReadLoanQueryString\n{", queryString);
        Assert.Contains("    public ReadLoanQueryString()\n", queryString);
        Assert.Contains("[FromQuery(Name = \"status\")]\n    public string? Status { get; init; }", queryString);
        Assert.DoesNotContain("partial", queryString, StringComparison.Ordinal);
    }

    /// <summary>A POST command renders its request and response DTOs as public sealed classes under the fixed Request and Response names.</summary>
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

        Assert.Contains("public sealed class RegisterCopyRequest\n{", request);
        Assert.Contains("    public string Shelf { get; init; }", request);
        Assert.DoesNotContain("partial", request, StringComparison.Ordinal);
        Assert.Contains("public sealed class RegisterCopyResponse\n{", response);
        Assert.Contains("    public CopyId CopyId { get; init; }", response);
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
