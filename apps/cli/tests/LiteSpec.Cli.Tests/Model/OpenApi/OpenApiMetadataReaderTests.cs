using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.OpenApi;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.OpenApi;

/// <summary>Tests for canonical <c>x-litespec-*</c> OpenAPI metadata indexing and workspace API client sync splitting.</summary>
public sealed class OpenApiMetadataReaderTests
{
    /// <summary>OpenApiMetadataReader parses all canonical x-litespec-* operation and schema extensions and caches by ProjectModel.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "OpenApiMetadataReader indexes canonical x-litespec-* operation and schema extensions")]
    public void ReadsCanonicalExtensionsAndCachesPerModel()
    {
        using var temp = ModelFixture.Prepare("small");
        var contractPath = Path.Combine(temp.Path, "apps", "api", "openapi.json");
        Directory.CreateDirectory(Path.GetDirectoryName(contractPath)!);
        File.WriteAllText(contractPath, """
            {
              "openapi": "3.1.0",
              "paths": {
                "/api/expenses/{expenseId}/submit": {
                  "post": {
                    "operationId": "SubmitExpense",
                    "x-litespec-use-case": "use-case/spending.submit-expense",
                    "x-litespec-kind": "command",
                    "x-litespec-permissions": ["permission/spending.submit-expense"],
                    "x-litespec-refusals": [
                      { "code": "spending.receipt-missing", "status": 422, "category": "business" },
                      { "code": "spending.already-submitted", "status": 409, "category": "conflict" }
                    ],
                    "x-litespec-invalidates": ["use-case/spending.list-expenses"]
                  }
                }
              },
              "components": {
                "schemas": {
                  "ExpenseId": {
                    "type": "string",
                    "format": "uuid",
                    "x-litespec-id": "ExpenseId"
                  },
                  "ExpenseStateCode": {
                    "type": "string",
                    "enum": ["draft", "submitted", "approved"],
                    "x-litespec-closed-set": "aggregate/spending.expense#state"
                  },
                  "ExpenseSummary": {
                    "type": "object",
                    "x-litespec-record": "read-model/spending.expense-summary"
                  }
                }
              }
            }
            """);

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var first = OpenApiMetadataReader.ForContract(model, contractPath);
        var second = OpenApiMetadataReader.ForContract(model, contractPath);

        Assert.Same(first, second);
        var op = Assert.Single(first.Operations);
        Assert.Equal("SubmitExpense", op.OperationId);
        Assert.Equal("POST", op.Method);
        Assert.Equal("/api/expenses/{expenseId}/submit", op.Path);
        Assert.Equal("use-case/spending.submit-expense", op.UseCaseId);
        Assert.Equal("command", op.Kind);
        Assert.Equal(["permission/spending.submit-expense"], op.Permissions);
        Assert.Equal(["use-case/spending.list-expenses"], op.Invalidates);
        Assert.Equal(2, op.Refusals.Count);
        Assert.Equal(new OpenApiRefusalMetadata("spending.receipt-missing", 422, "business"), op.Refusals[0]);
        Assert.Equal(new OpenApiRefusalMetadata("spending.already-submitted", 409, "conflict"), op.Refusals[1]);

        Assert.Same(op, first.OperationsByUseCase["use-case/spending.submit-expense"]);
        Assert.Same(op, first.OperationsByOperationId["submitexpense"]);
        Assert.Equal("ExpenseId", first.TypedIdSchemas["ExpenseId"]);
        Assert.Equal("aggregate/spending.expense#state", first.ClosedSetSchemas["ExpenseStateCode"].ClosedSetAnchor);
        Assert.Equal(["draft", "submitted", "approved"], first.ClosedSetSchemas["ExpenseStateCode"].Values);
        Assert.Equal("read-model/spending.expense-summary", first.RecordSchemas["ExpenseSummary"]);
    }

    /// <summary>Multi-frontend workspaces with paths.apiClient emit shared refusals.ts and permissions.ts once and entry-point-scoped capabilities.ts per frontend.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "Multi-frontend workspace splits shared client tables from per-frontend capabilities")]
    public void MultiFrontendWorkspaceSplitsSharedClientTablesFromPerFrontendCapabilities()
    {
        using var temp = ModelFixture.Prepare("small");
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var existing = File.ReadAllText(projectFile);
        var stripped = existing[..existing.IndexOf("frontends:", StringComparison.Ordinal)]
            .Replace("paths:\n", "paths:\n  apiClient: packages/api\n", StringComparison.Ordinal);
        var apiPkg = Path.Combine(temp.Path, "packages", "api");
        Directory.CreateDirectory(apiPkg);
        File.WriteAllText(Path.Combine(apiPkg, "package.json"), """{ "name": "@claimwick/api" }""");

        File.WriteAllText(projectFile, stripped + """
            frontends:
              - name: admin
                platform: svelte
                entryPoint: entry-point/admin-web
                path: apps/admin
                audience: session
                client:
                  generated: packages/api/src/gen
                  contract: apps/api/openapi.json
              - name: portal
                platform: svelte
                entryPoint: entry-point/portal-web
                path: apps/portal
                audience: capability-token
                client:
                  generated: packages/api/src/gen
                  contract: apps/api/openapi.json
            """);

        WriteEntryPointAndScreen(temp.Path, "admin-web", "admin-loans", "/admin/loans", "use-case/lending.read-loans");
        WriteEntryPointAndScreen(temp.Path, "portal-web", "portal-holds", "/portal/holds", "use-case/lending.cancel-hold");

        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var plan = SyncPlan.Build(model);

        Assert.Empty(plan.Errors);
        Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("packages", "api", "src", "litespec", "refusals.ts"), StringComparison.Ordinal));
        Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("packages", "api", "src", "litespec", "permissions.ts"), StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("packages", "api", "src", "litespec", "capabilities.generated.ts"), StringComparison.Ordinal));

        var adminCaps = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("apps", "admin", "src", "lib", "app", "capabilities.generated.ts"), StringComparison.Ordinal));
        Assert.Contains("\"/admin/loans\":", adminCaps.Content);
        Assert.DoesNotContain("\"/portal/holds\":", adminCaps.Content);
        Assert.Contains("from \"@claimwick/api/litespec/permissions\"", adminCaps.Content);

        var portalCaps = Assert.Single(plan.Files, file => file.AbsolutePath.EndsWith(Path.Combine("apps", "portal", "src", "lib", "app", "capabilities.generated.ts"), StringComparison.Ordinal));
        Assert.Contains("\"/portal/holds\":", portalCaps.Content);
        Assert.DoesNotContain("\"/admin/loans\":", portalCaps.Content);
    }

    private static void WriteEntryPointAndScreen(string root, string entryPoint, string screenName, string route, string useCaseId)
    {
        var epDir = Path.Combine(root, ".litespec", "behavior", "entry-points", entryPoint);
        Directory.CreateDirectory(epDir);
        File.WriteAllText(Path.Combine(epDir, "entry-point.yaml"), $"""
            type: entry-point
            id: entry-point/{entryPoint}
            title: {entryPoint}
            kind: browser
            """);

        var screenDir = Path.Combine(epDir, "screens", screenName);
        Directory.CreateDirectory(screenDir);
        File.WriteAllText(Path.Combine(screenDir, $"{screenName}.yaml"), $"""
            type: screen
            id: screen/{entryPoint}.{screenName}
            title: {screenName}
            summary: Screen for {screenName}.
            archetype: list
            route: {route}
            offers:
              - {useCaseId}
            """);
    }
}
