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
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            WriteAnalyzerRulePage(root, "reports at warning severity");
        });
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>The rule page a clean analyzer surface writes for LS1011, stating its category and the given severity clause.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="severityClause">The severity sentence, without its trailing period.</param>
    static void WriteAnalyzerRulePage(string root, string severityClause)
    {
        StandardsFixture.Write(root, "docs/analyzers/rules/ls1011.md",
            $"# LS1011: Public Domain Contract Is Undocumented\n\nLS1011 enforces one provision. Its category is `LiteSpec.Domain`. The rule {severityClause}.\n");
        StandardsFixture.Write(root, "docs/analyzers/rules/README.md", "# Rules\n\n- [LS1011: Public Domain Contract Is Undocumented](ls1011.md): reports an undocumented contract.\n");
    }

    /// <summary>An analyzers tree without its descriptor source drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer descriptor source missing")]
    public void AnalyzerDescriptorSourceMissing()
    {
        var codes = LayerCodes(root => StandardsFixture.Write(root, "apps/analyzers/src/LiteSpec.Analyzers/AnalyzerReleases.Shipped.md", FactoryShipped("Warning")));
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>Declared diagnostics without the rule pages folder drift.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule pages folder missing")]
    public void AnalyzerRulePagesFolderMissing()
    {
        var codes = LayerCodes(root => WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme));
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>A rule page that states no severity drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule page states no severity")]
    public void AnalyzerRulePageWithoutSeverity()
    {
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            WriteAnalyzerRulePage(root, "enforces one provision");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>A misnamed file in the rule pages folder drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule pages folder holds a misnamed file")]
    public void AnalyzerRulePageMisnamedFile()
    {
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            WriteAnalyzerRulePage(root, "reports at warning severity");
            StandardsFixture.Write(root, "docs/analyzers/rules/notes.md", "# Notes\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
    }

    /// <summary>A rule pages index that mentions a rule only in prose drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "analyzer rule pages index lists a rule only in prose")]
    public void AnalyzerRuleIndexProseMentionOnly()
    {
        var codes = LayerCodes(root =>
        {
            WriteAnalyzerSurface(root, "Warning", FactoryAnalyzerReadme);
            StandardsFixture.Write(root, "docs/analyzers/rules/ls1011.md",
                "# LS1011: Public Domain Contract Is Undocumented\n\nLS1011 enforces one provision. Its category is `LiteSpec.Domain`. The rule reports at warning severity.\n");
            StandardsFixture.Write(root, "docs/analyzers/rules/README.md", "# Rules\n\nLS1011 is listed here.\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.AnalyzerMetadataDrift, codes);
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

    static string FactoryBootstrapYaml(bool complete) =>
        complete
            ? "schemaVersion: 2\nstackConfig:\n  dotnet:\n    persistence:\n      provider: postgresql\n      orm: marten\n"
            : "sync:\n- kind: refusal-codes\n  stack: dotnet\n";

    static void WriteBootstrapSurface(string root, bool complete)
    {
        StandardsFixture.WriteBootstrapProject(root);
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
        if (complete)
        {
            StandardsFixture.Write(root,
                "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Claimwick.Health/Application/Security/HealthPermissions.generated.cs",
                "public static class HealthPermissions { }\n");
            StandardsFixture.Write(root,
                "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Claimwick.Health/HealthModule.generated.cs",
                "public sealed partial class HealthModule { }\n");
        }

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

    /// <summary>Bootstrap template with an obsolete sync list, mismatched operation IDs, a stale token, and a duplicated identifier.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap contract drift")]
    public void BootstrapContractDrift()
    {
        var codes = LayerCodes(root => WriteBootstrapSurface(root, complete: false));
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>Bootstrap template that declares the trimmed v7 shape with matching operation IDs.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap contract in agreement")]
    public void BootstrapContractInAgreement()
    {
        var codes = LayerCodes(root => WriteBootstrapSurface(root, complete: true));
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>A bootstrap area that holds one template and loses the other drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap template folder missing")]
    public void BootstrapTemplateFolderMissing()
    {
        var codes = LayerCodes(root => StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/.litespec/project.bootstrap.yaml", FactoryBootstrapYaml(complete: true)));
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>An agent context of sixty lines drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap AGENTS.md holds sixty lines")]
    public void BootstrapAgentsSixtyLines()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/AGENTS.md", AgentsLines(60));
        });
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>An agent context of fifty-nine lines holds.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap AGENTS.md holds fifty-nine lines")]
    public void BootstrapAgentsFiftyNineLines()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/AGENTS.md", AgentsLines(59));
        });
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>Builds an agent context text with the given line count.</summary>
    /// <param name="count">The line count.</param>
    /// <returns>The text.</returns>
    static string AgentsLines(int count) =>
        string.Join("\n", Enumerable.Range(1, count).Select(number => $"Line {number}"));

    /// <summary>A sealed partial generated type holds.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap sealed partial generated type")]
    public void BootstrapSealedPartialGeneratedType()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Sample.Health/Application/Security/HealthPermissions.generated.cs", "public sealed partial class HealthPermissions { }\n");
        });
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>An unsealed partial generated type drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap unsealed partial generated type")]
    public void BootstrapUnsealedPartialGeneratedType()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Sample.Health/Application/Security/HealthPermissions.generated.cs", "public partial class HealthPermissions { }\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>A readonly record struct generated type holds by its kind.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap record struct generated type")]
    public void BootstrapRecordStructGeneratedType()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Sample.Health/Application/Security/HealthPermissions.generated.cs", "public readonly record struct HealthPermissions;\n");
        });
        Assert.DoesNotContain(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>A partial type whose name differs from its Module file stem drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap module hook file declares another type")]
    public void BootstrapModuleStemMismatch()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/api/src/Modules/Sample.Health/HealthModule.generated.cs", "public partial class OtherModule { }\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>A test project that names its packages only in an XML comment drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap test project packages only in a comment")]
    public void BootstrapTestProjectCommentOnlyPackages()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Write(root, "templates/bootstrap/dotnet-svelte/apps/api/tests/Sample.Health.UnitTests/Sample.Health.UnitTests.csproj.template",
                "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <!-- <PackageReference Include=\"xunit.v3\" /> <PackageReference Include=\"AwesomeAssertions\" /> -->\n</Project>\n");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }

    /// <summary>A template without its AGENTS.md drifts.</summary>
    /// <proves>litespec/core/authoring#run-repeatable-authoring-checks</proves>
    [Fact(DisplayName = "bootstrap AGENTS.md missing")]
    public void BootstrapAgentsMissing()
    {
        var codes = LayerCodes(root =>
        {
            WriteBootstrapSurface(root, complete: true);
            StandardsFixture.Delete(root, "templates/bootstrap/dotnet-svelte/AGENTS.md");
        });
        Assert.Contains(MaintainerDiagnostics.Codes.BootstrapContractDrift, codes);
    }
}
