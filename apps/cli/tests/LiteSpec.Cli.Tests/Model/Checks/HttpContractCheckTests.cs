using LiteSpec.Cli.Model.Checks.Behavior;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the HTTP contract checks for a query use case reached via an api entry point: GET by default, POST only when a caller structured input needs a request body.</summary>
public sealed class HttpContractCheckTests
{
    /// <summary>Query With Object Caller Input Accepts POST.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void QueryWithObjectCallerInputAcceptsPost()
    {
        var findings = HttpFindings(
            "POST",
            """[{"name": "filter", "meaning": "The loan filter.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "status", "meaning": "The loan status.", "type": "text", "required": true}]}]""");

        Assert.DoesNotContain(findings, found => found.Code == "http-contract-missing");
    }

    /// <summary>Query With List Of Object Caller Input Accepts POST.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void QueryWithListOfObjectCallerInputAcceptsPost()
    {
        var findings = HttpFindings(
            "POST",
            """[{"name": "filters", "meaning": "The loan filters.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"type": "object", "fields": [{"name": "status", "meaning": "The loan status.", "type": "text", "required": true}]}}]""");

        Assert.DoesNotContain(findings, found => found.Code == "http-contract-missing");
    }

    /// <summary>Query With List Fields Caller Input Accepts POST.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void QueryWithListFieldsCallerInputAcceptsPost()
    {
        var findings = HttpFindings(
            "POST",
            """[{"name": "filters", "meaning": "The loan filters.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "status", "meaning": "The loan status.", "type": "text", "required": true}]}]""");

        Assert.DoesNotContain(findings, found => found.Code == "http-contract-missing");
    }

    /// <summary>Query With Only Scalar Caller Inputs Rejects POST.</summary>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Fact]
    public void QueryWithOnlyScalarCallerInputsRejectsPost()
    {
        var findings = HttpFindings(
            "POST",
            """[{"name": "status", "meaning": "The loan status.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}]""");

        var finding = Assert.Single(findings, found => found.Code == "http-contract-missing");
        Assert.Equal("use-case/lending.search-loans", finding.Subject);
        Assert.Contains("declares http method 'POST' instead of GET", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Query Method Acceptance Follows The Caller Inputs.</summary>
    /// <param name="inputs">The inputs the use case declares, as a JSON array.</param>
    /// <param name="method">The http method the use case declares.</param>
    /// <param name="accepted">Whether the HTTP contract checks accept the declared method.</param>
    /// <proves>litespec/core/backend-api#bind-route-identity-to-typed-identifiers</proves>
    [Theory]
    [InlineData("""[{"name": "filters", "meaning": "The loan filters.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"fields": [{"name": "status", "meaning": "The loan status.", "type": "text", "required": true}]}}]""", "POST", true)]
    [InlineData("""[{"name": "tags", "meaning": "The loan tags.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"type": "text"}}]""", "POST", false)]
    [InlineData("""[{"name": "filter", "meaning": "The loan filter.", "type": "object", "required": true, "origin": "verified-claim", "classification": "internal", "fields": [{"name": "status", "meaning": "The loan status.", "type": "text", "required": true}]}]""", "POST", false)]
    [InlineData("""[{"name": "filter", "meaning": "The loan filter.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "status", "meaning": "The loan status.", "type": "text", "required": true}]}]""", "PUT", false)]
    [InlineData("""[{"name": "status", "meaning": "The loan status.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}]""", "GET", true)]
    public void QueryMethodAcceptanceFollowsTheCallerInputs(string inputs, string method, bool accepted)
    {
        var findings = HttpFindings(method, inputs);

        if (accepted)
        {
            Assert.DoesNotContain(findings, found => found.Code == "http-contract-missing");
        }
        else
        {
            Assert.Contains(
                findings,
                found => found.Code == "http-contract-missing" && found.Subject == "use-case/lending.search-loans");
        }
    }

    /// <summary>Runs the HTTP contract checks over one query use case reached via an api entry point.</summary>
    /// <param name="method">The http method the use case declares.</param>
    /// <param name="inputs">The inputs the use case declares, as a JSON array.</param>
    /// <returns>The findings the HTTP contract checks report.</returns>
    static List<Finding> HttpFindings(string method, string inputs)
    {
        using var temp = TestCli.Temp("checks");
        var useCase = "{\"kind\":\"query\",\"via\":[\"entry-point/api\"],\"http\":{\"method\":\"" + method + "\",\"route\":\"/api/lending/loans/search\"},\"inputs\":" + inputs + "}";
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("entry-point", "entry-point/api", Path.Combine(temp.Path, "api.yaml"), """{"kind": "api"}"""),
            TestModel.Record("use-case", "use-case/lending.search-loans", Path.Combine(temp.Path, "search.yaml"), useCase));
        var findings = new List<Finding>();
        HttpContractChecks.Run(model, findings);
        return findings;
    }
}
