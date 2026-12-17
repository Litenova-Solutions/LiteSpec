using LiteSpec.Maintain.Tests.Support;
using LiteSpec.Maintain.Validate;

namespace LiteSpec.Maintain.Tests.Validate;

/// <summary>Factory self-check cases: analyzer metadata, skill surface, and bootstrap contract drift.</summary>
public sealed partial class StandardsValidatorTests
{
    const string FactoryDescriptors =
        """
        /// <summary>Descriptors.</summary>
        /// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
        internal static class Descriptors
        {
            public static readonly DiagnosticDescriptor LS1011 = Create("LS1011", "LiteSpec.Domain", Provision, "Title", "Message", "Description", severity: DiagnosticSeverity.Warning);
        }
        """;

    static string FactoryShipped(string severity) =>
        "## Release 7.0.0\n\n### New Rules\n\nRule ID | Category | Severity | Notes\n--------|----------|----------|-------\n" +
        $"LS1011 | LiteSpec.Domain | {severity} | Descriptors\n";

    const string FactoryAnalyzerReadme =
        "# Analyzers\n\nEach diagnostic is an error by default, except `LS1011` at warning.\n\n" +
        "| Rule | Analyzer class | Layer |\n|:---|:---|:---|\n| `LS1011` | `DomainDocumentationAnalyzer` | Domain |\n";

    static void WriteAnalyzerSurface(string root, string shippedSeverity, string readme)
    {
        StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/Rules/Descriptors.cs", FactoryDescriptors + "\n");
        StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/AnalyzerReleases.Shipped.md", FactoryShipped(shippedSeverity));
        StandardsFixture.Write(root, "apps/analyzers/README.md", readme);
    }

    /// <summary>Analyzer severity that differs between the descriptor and the shipped list.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer metadata severity drift")]
    public void AnalyzerMetadataSeverityDrift()
    {
        var codes = LayerCodes(root => WriteAnalyzerSurface(root, "Error", FactoryAnalyzerReadme));
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>Analyzer metadata that agrees across the descriptor, the shipped list, and the README.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer metadata in agreement")]
    public void AnalyzerMetadataInAgreement()
    {
        var codes = LayerCodes(root => WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme));
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    const string FactoryServeTools =
        """
        /// <summary>Serve tools.</summary>
        /// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
        internal static class ServeTools
        {
            public const int PacketCap = 40000;
            public const int OutputCap = 40000;
            public const string TaskPacketName = "litespec_task_packet";
            public const string CheckName = "litespec_check";
        }
        """;

    static void WriteSkillSurface(string root, string skill)
    {
        StandardsFixture.Write(root, "apps/cli/src/LiteSpec.Cli/Serve/ServeTools.cs", FactoryServeTools + "\n");
        StandardsFixture.Write(root, "templates/skill/litespec/SKILL.md", skill);
        StandardsFixture.Write(root, "templates/skill/litespec/references/commands.md", skill);
    }

    /// <summary>Skill surface that omits a tool, miscounts the tools, and understates the cap.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "skill surface drift")]
    public void SkillSurfaceDrift()
    {
        var codes = LayerCodes(root => WriteSkillSurface(root,
            "# LiteSpec Skill\n\nStart the service and call its four tools: `litespec_task_packet`. Each packet is capped at about 2,500 tokens.\n"));
        Assert.Contains(MaintainerDiagnostics.Codes.SkillSurfaceDrift, codes);
    }

    /// <summary>Skill surface that lists every tool and states the declared cap.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "skill surface in agreement")]
    public void SkillSurfaceInAgreement()
    {
        var codes = LayerCodes(root => WriteSkillSurface(root,
            "# LiteSpec Skill\n\nStart the service and call its two tools: `litespec_task_packet` and `litespec_check`. Each packet is capped at 40,000 characters.\n"));
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.SkillSurfaceDrift, codes);
    }

    static string FactoryBootstrapYaml(bool complete)
    {
        if (!complete)
        {
            return "sync:\n- kind: refusal-codes\n  stack: dotnet\n";
        }

        var kinds = new[]
        {
            "refusal-codes", "permissions", "event-decisions", "closed-sets", "module-wiring",
            "typed-ids", "aggregate-states", "domain-events", "domain-exceptions", "marten-repositories",
            "marten-configurations", "pipeline-definitions", "use-case-messages", "webapi-transport",
            "calculation-examples", "aggregate-transitions", "scenario-harness", "read-models",
            "contract-events", "rule-tables",
        };
        var yaml = "sync:\n- kind: cast\n  stack: dotnet\n- kind: cast\n  stack: svelte\n- kind: svelte-use-case-hooks\n  stack: svelte\n";
        foreach (var kind in kinds)
        {
            yaml += $"- kind: {kind}\n  stack: dotnet\n";
        }

        return yaml;
    }

    static void WriteBootstrapSurface(string root, bool complete)
    {
        StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/.litespec/project.bootstrap.yaml", FactoryBootstrapYaml(complete));
        StandardsFixture.Write(root,
            "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Claimwick.Health/WebApi/HealthChecks/ListCheckIns/ListCheckInsEndpoint.cs",
            complete
                ? "internal sealed class ListCheckInsEndpoint { void Map() => builder.WithName(\"ListCheckIns\"); }\n"
                : "// __EXAMPLE__\ninternal sealed class ListCheckInsEndpoint { void Map() => builder.WithName(\"list-check-ins\"); }\n");
        StandardsFixture.Write(root,
            "templates/bootstrap/dotnet-svelte/packages/api/openapi/openapi.json",
            complete
                ? "{\"paths\":{\"/check-ins\":{\"get\":{\"operationId\":\"ListCheckIns\"}}}}\n"
                : "{\"paths\":{\"/check-ins\":{\"get\":{\"operationId\":\"listCheckIns\"}}}}\n");
        if (!complete)
        {
            StandardsFixture.Write(root,
                "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Claimwick.Health/Domain/HealthChecks/Values/HealthCheckId.cs",
                "internal readonly record struct HealthCheckId;\n");
            StandardsFixture.Write(root,
                "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Claimwick.Health/Domain/HealthChecks/Identifiers/HealthCheckId.generated.cs",
                "internal readonly record struct HealthCheckId;\n");
        }
    }

    /// <summary>Bootstrap template with missing sync targets, mismatched operation IDs, a stale token, and a duplicated identifier.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap contract drift")]
    public void BootstrapContractDrift()
    {
        var codes = LayerCodes(root => WriteBootstrapSurface(root, complete: false));
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>Bootstrap template that declares every required sync target with matching operation IDs.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap contract in agreement")]
    public void BootstrapContractInAgreement()
    {
        var codes = LayerCodes(root => WriteBootstrapSurface(root, complete: true));
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }
}
