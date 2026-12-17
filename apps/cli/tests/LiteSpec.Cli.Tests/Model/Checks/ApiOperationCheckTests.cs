using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves a published operation publishes the permissions and refusals its use case record declares.</summary>
public sealed class ApiOperationCheckTests
{
    /// <summary>An operation publishing its use case's permission and refusals reports nothing.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void MatchingPermissionsAndRefusalsPass()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith(MatchingExtensions));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(0, check.Status);
        Assert.DoesNotContain("x-litespec-permissions", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("x-litespec-refusals", check.Output, StringComparison.Ordinal);
    }

    /// <summary>An operation publishing a permission its use case does not declare reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void WrongPermissionReports()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/borrow-copy", "permission/manage-copies"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[openapi-contract-drift]", StringComparison.Ordinal)
            && candidate.Contains("publishes x-litespec-permissions", StringComparison.Ordinal));
        Assert.Contains("use-case/lending.borrow-copy", drift, StringComparison.Ordinal);
        Assert.Contains("permission/manage-copies", drift, StringComparison.Ordinal);
    }

    /// <summary>An operation omitting a refusal its use case declares reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void MissingRefusalReports()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/borrow-copy"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[openapi-contract-drift]", StringComparison.Ordinal)
            && candidate.Contains("publishes x-litespec-refusals", StringComparison.Ordinal));
        Assert.Contains("use-case/lending.borrow-copy", drift, StringComparison.Ordinal);
        Assert.Contains("not-found", drift, StringComparison.Ordinal);
    }

    /// <summary>An operation publishing a refusal status its refusal declaration does not state reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void WrongRefusalStatusReports()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/borrow-copy"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 422, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[openapi-contract-drift]", StringComparison.Ordinal)
            && candidate.Contains("publishes refusal 'lending.copy-not-available' with status 422", StringComparison.Ordinal));
        Assert.Contains("declares status 409", drift, StringComparison.Ordinal);
    }

    /// <summary>An operation publishing permissions without refusals reports the missing extension.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void PermissionsWithoutRefusalsReports()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/borrow-copy"]
            """));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[openapi-contract-drift]", StringComparison.Ordinal)
            && candidate.Contains("carries no x-litespec-refusals", StringComparison.Ordinal));
        Assert.Contains("use-case/lending.borrow-copy", drift, StringComparison.Ordinal);
        Assert.Contains("lending.copy-not-available", drift, StringComparison.Ordinal);
    }

    /// <summary>An operation publishing a refusal category its refusal declaration does not state reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void WrongRefusalCategoryReports()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/borrow-copy"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "precondition" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[openapi-contract-drift]", StringComparison.Ordinal)
            && candidate.Contains("publishes refusal 'lending.copy-not-available' with category 'precondition'", StringComparison.Ordinal));
        Assert.Contains("declares category 'conflict'", drift, StringComparison.Ordinal);
    }

    /// <summary>An operation publishing refusals without permissions reports the missing extension.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void RefusalsWithoutPermissionsReports()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(1, check.Status);
        var drift = check.Output.Split('\n').Single(candidate =>
            candidate.Contains("[openapi-contract-drift]", StringComparison.Ordinal)
            && candidate.Contains("carries no x-litespec-permissions", StringComparison.Ordinal));
        Assert.Contains("use-case/lending.borrow-copy", drift, StringComparison.Ordinal);
        Assert.Contains("permission/borrow-copy", drift, StringComparison.Ordinal);
    }

    /// <summary>An operation matching a self(permission/...) grant reports nothing.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void SelfPermissionGrantMatches()
    {
        using var temp = ModelFixture.Prepare("small");
        SetBorrowCopyGrant(temp.Path, "self(permission/borrow-copy)");
        Write(temp.Path, ContractFile, ContractWith(MatchingExtensions));
        SetContract(temp.Path, ContractFile);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        ApiOperationChecks.Run(model, findings);

        Assert.Empty(findings);
    }

    /// <summary>An operation mismatching a self(permission/...) grant reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void SelfPermissionGrantMismatchReports()
    {
        using var temp = ModelFixture.Prepare("small");
        SetBorrowCopyGrant(temp.Path, "self(permission/borrow-copy)");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/read-loans"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        ApiOperationChecks.Run(model, findings);

        var drift = Assert.Single(findings);
        Assert.Equal("openapi-contract-drift", drift.Code);
        Assert.Contains("permission/borrow-copy", drift.Message, StringComparison.Ordinal);
    }

    /// <summary>An operation matching an in-tenant(permission/...) grant reports nothing.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void InTenantPermissionGrantMatches()
    {
        using var temp = ModelFixture.Prepare("small");
        SetBorrowCopyGrant(temp.Path, "in-tenant(permission/borrow-copy)");
        Write(temp.Path, ContractFile, ContractWith(MatchingExtensions));
        SetContract(temp.Path, ContractFile);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        ApiOperationChecks.Run(model, findings);

        Assert.Empty(findings);
    }

    /// <summary>An operation omitting the permission prefix against an in-tenant(permission/...) grant reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void InTenantPermissionGrantMismatchReports()
    {
        using var temp = ModelFixture.Prepare("small");
        SetBorrowCopyGrant(temp.Path, "in-tenant(permission/borrow-copy)");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["borrow-copy"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        ApiOperationChecks.Run(model, findings);

        var drift = Assert.Single(findings);
        Assert.Equal("openapi-contract-drift", drift.Code);
        Assert.Contains("permission/borrow-copy", drift.Message, StringComparison.Ordinal);
    }

    /// <summary>An operation matching an any(permission/...,permission/...) grant keeps the permission prefix on every item.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void AnyPermissionGrantMatches()
    {
        using var temp = ModelFixture.Prepare("small");
        SetBorrowCopyGrant(temp.Path, "any(permission/read-loans,permission/borrow-copy)");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["permission/read-loans", "permission/borrow-copy"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        ApiOperationChecks.Run(model, findings);

        Assert.Empty(findings);
    }

    /// <summary>An operation publishing a bare permission without its prefix against an any(permission/...,permission/...) grant reports the drift.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void AnyPermissionGrantMismatchReports()
    {
        using var temp = ModelFixture.Prepare("small");
        SetBorrowCopyGrant(temp.Path, "any(permission/read-loans,permission/borrow-copy)");
        Write(temp.Path, ContractFile, ContractWith("""
            ,
            "x-litespec-permissions": ["read-loans", "permission/borrow-copy"],
            "x-litespec-refusals": [
              { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
              { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
              { "code": "not-found", "status": 404, "category": "not-found" }
            ]
            """));
        SetContract(temp.Path, ContractFile);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var findings = new List<Finding>();
        ApiOperationChecks.Run(model, findings);

        var drift = Assert.Single(findings);
        Assert.Equal("openapi-contract-drift", drift.Code);
        Assert.Contains("permission/read-loans", drift.Message, StringComparison.Ordinal);
    }

    /// <summary>An operation publishing neither extension is a hand-written contract and reports nothing.</summary>
    /// <proves>litespec/core/backend-api#name-the-use-case-on-every-published-operation</proves>
    [Fact]
    public void OperationWithoutExtensionsPasses()
    {
        using var temp = ModelFixture.Prepare("small");
        Write(temp.Path, ContractFile, ContractWith(""));
        SetContract(temp.Path, ContractFile);

        var check = TestCli.Run("model", "check", "--root", temp.Path);

        Assert.Equal(0, check.Status);
        Assert.DoesNotContain("x-litespec-permissions", check.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("x-litespec-refusals", check.Output, StringComparison.Ordinal);
    }

    static void SetBorrowCopyGrant(string root, string grant)
    {
        var path = Path.Combine(
            root,
            ".litespec",
            "behavior",
            "modules",
            "lending",
            "aggregates",
            "loans",
            "use-cases",
            "borrow-copy",
            "borrow-copy.yaml");
        var text = File.ReadAllText(path);
        File.WriteAllText(path, text.Replace("grant: permission/borrow-copy", $"grant: {grant}", StringComparison.Ordinal));
    }

    static void SetContract(string root, string relative)
    {
        var projectFile = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(projectFile)!.AsObject();
        project["paths"]!["contract"] = relative;
        File.WriteAllText(projectFile, project.ToJsonString());
    }

    static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    static string ContractWith(string borrowCopyExtensions) => $$"""
        {
          "openapi": "4.0.0",
          "paths": {
            "/api/lending/borrow-copy": {
              "post": {
                "operationId": "BorrowCopy",
                "x-litespec-use-case": "use-case/lending.borrow-copy"{{borrowCopyExtensions}}
              }
            },
            "/api/lending/copies": {
              "post": {
                "operationId": "RegisterCopy",
                "x-litespec-use-case": "use-case/lending.register-copy"
              }
            },
            "/api/lending/copies/{copyId}/retire": {
              "post": {
                "operationId": "RetireCopy",
                "x-litespec-use-case": "use-case/lending.retire-copy"
              }
            },
            "/api/lending/holds": {
              "post": {
                "operationId": "PlaceHold",
                "x-litespec-use-case": "use-case/lending.place-hold"
              }
            },
            "/api/lending/holds/{holdId}/cancel": {
              "post": {
                "operationId": "CancelHold",
                "x-litespec-use-case": "use-case/lending.cancel-hold"
              }
            },
            "/api/lending/loans": {
              "get": {
                "operationId": "ListLoans",
                "x-litespec-use-case": "use-case/lending.list-loans"
              }
            },
            "/api/lending/loans/{loanId}/extend": {
              "post": {
                "operationId": "ExtendLoan",
                "x-litespec-use-case": "use-case/lending.extend-loan"
              }
            },
            "/api/lending/loans/{loanId}/return": {
              "post": {
                "operationId": "ReturnCopy",
                "x-litespec-use-case": "use-case/lending.return-copy"
              }
            }
          }
        }
        """;

    const string MatchingExtensions = """
        ,
        "x-litespec-permissions": ["permission/borrow-copy"],
        "x-litespec-refusals": [
          { "code": "lending.copy-not-available", "status": 409, "category": "conflict" },
          { "code": "authorization.forbidden", "status": 403, "category": "forbidden" },
          { "code": "not-found", "status": 404, "category": "not-found" }
        ]
        """;

    const string ContractFile = "apps/api/openapi/library.json";
}
