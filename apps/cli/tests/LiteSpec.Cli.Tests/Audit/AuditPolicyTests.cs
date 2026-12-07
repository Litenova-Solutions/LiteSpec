using System.Text.Json.Nodes;
using LiteSpec.Cli.Audit;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Audit;

/// <summary>Tests for the UI settings the browser audit passes to the audit script.</summary>
public sealed class AuditPolicyTests
{
    /// <summary>A sensor the project sets off reads off in the policy levels and never blocks.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "sensor set off reads off in levels and never blocks")]
    public void SensorSetOffReadsOffInLevels()
    {
        using var temp = TestCli.Temp("audit-policy-off");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\nui:\n  verification:\n    checks:\n      casingConsistency: off\n");
        var config = ConsumerConfig.Load(temp.Path);
        var policy = AuditPolicy.Build(config);

        Assert.Equal("off", policy["levels"]!["casingConsistency"]!.GetValue<string>());
        Assert.False(AuditCheckResult.IsBlocking(config, "casingConsistency"));
        Assert.True(AuditCheckResult.IsBlocking(config, "headerAnatomy"));
        Assert.True(AuditCheckResult.IsBlocking(config, null));
    }

    /// <summary>The policy carries no drawing vocabulary: destructive tone is fixed by the package, so stated verbs never reach the script.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "policy carries no drawing vocabulary")]
    public void PolicyCarriesNoDrawingVocabulary()
    {
        var policy = Build("ui:\n  actions:\n    destructiveVerbs: [purge]\n    destructiveSelector: '[data-tone]'\n");

        Assert.False(policy.ContainsKey("actions"), "actions");
    }

    /// <summary>Stated copy casing and acronyms reach the policy with null role overrides.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "stated copy casing and acronyms reach the policy")]
    public void StatedCopyReachesPolicy()
    {
        var policy = Build("ui:\n  copy:\n    casing: sentence-case\n    buttons: title-case\n    acronyms: [PDF]\n");

        Assert.Equal("sentence-case", policy["copy"]!["casing"]!.GetValue<string>());
        Assert.Equal("title-case", policy["copy"]!["buttons"]!.GetValue<string>());
        Assert.True(policy["copy"]!.AsObject().ContainsKey("headings"));
        Assert.Null(policy["copy"]!["headings"]);
        Assert.Equal(["PDF"], policy["copy"]!["acronyms"]!.AsArray().Select(node => node!.GetValue<string>()));
    }

    /// <summary>Breadcrumb settings reach the policy, and a drawing setting the package fixes never does, even when the project file states one.</summary>
    /// <proves>litespec/core/ui-verification#read-ui-settings-from-the-project-file</proves>
    [Fact(DisplayName = "breadcrumb settings reach the policy and drawing settings never do")]
    public void BreadcrumbSettingsReachPolicyAndDrawingSettingsNeverDo()
    {
        var policy = Build("ui:\n  breadcrumbs:\n    mode: section-only\n    includeActiveTab: false\n");

        Assert.Equal("section-only", policy["breadcrumbs"]!["mode"]!.GetValue<string>());
        Assert.False(policy["breadcrumbs"]!["includeActiveTab"]!.GetValue<bool>());

        foreach (var drawing in new[] { "preset", "motion", "surfaces", "header", "overlays", "selectors" })
        {
            Assert.False(policy.ContainsKey(drawing), drawing);
        }
    }

    /// <summary>Cast party and person names merge into properNouns intact and audit.js matches multi-word phrases without leaking standalone words.</summary>
    /// <proves>litespec/core/ui-content#use-consistent-copy-casing</proves>
    [Fact(DisplayName = "cast names merge intact into properNouns and phrase-aware casing keeps standalone words strict")]
    public void CastProperNounsMatchPhrasesWithoutSplittingWords()
    {
        using var temp = TestCli.Temp("audit-policy-cast");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\nui:\n  copy:\n    casing: sentence-case\n    properNouns: [Claimwick]\n");
        var config = ConsumerConfig.Load(temp.Path);
        var records = new[]
        {
            TestModel.Record("party", "party/claimwick-finance", "/project/.litespec/cast.yaml", """{"name":"Claimwick Finance","uses":"product","description":"Finance."}"""),
            TestModel.Record("person", "person/ava-patel", "/project/.litespec/cast.yaml", """{"name":"Ava Patel","actor":"actor/employee","does":"Submits."}"""),
        };

        var policy = AuditPolicy.Build(config, records);
        var nouns = policy["copy"]!["properNouns"]!.AsArray().Select(node => node!.GetValue<string>()).ToList();

        Assert.Equal(["Claimwick", "Ava Patel", "Claimwick Finance"], nouns);

        // Execute the embedded audit.js casing check logic against the serialized policy in Node.
        using var stream = typeof(AuditCommand).Assembly.GetManifestResourceStream("LiteSpec.Audit.audit.js")!;
        using var reader = new StreamReader(stream);
        var auditScript = reader.ReadToEnd();

        var startMarker = "// Sensor casingConsistency:";
        var endMarker = "const casingTargets = [];";
        var start = auditScript.IndexOf(startMarker, StringComparison.Ordinal);
        var end = auditScript.IndexOf(endMarker, start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start, "casingConsistency block found in audit.js");
        var snippet = auditScript[start..end];

        var runner = $$"""
            const policy = {{policy.ToJsonString()}};
            const copy = policy.copy || {};
            const copyAcronyms = Array.isArray(copy.acronyms) ? copy.acronyms : [];
            const copyProperNouns = Array.isArray(copy.properNouns) ? copy.properNouns : [];
            const copyLocales = copy.locales && typeof copy.locales === 'object' ? copy.locales : {};
            const sensorOn = () => true;
            const document = { documentElement: { getAttribute: () => 'en' } };
            {{snippet}}
            const results = {
              claimwickFinance: sentenceCaseInvalid('Invoice from Claimwick Finance'),
              avaPatel: sentenceCaseInvalid('Assigned to Ava Patel'),
              openFinanceSettings: sentenceCaseInvalid('Open Finance Settings'),
            };
            process.stdout.write(JSON.stringify(results));
            }
            """;

        var scriptFile = Path.Combine(temp.Path, "check-casing.js");
        File.WriteAllText(scriptFile, runner);
        var run = ProcessRunner.Capture("node", [scriptFile], temp.Path, TimeSpan.FromSeconds(15));

        Assert.Equal(0, run.Status);
        var parsed = JsonNode.Parse(run.Stdout)!.AsObject();
        Assert.False(parsed["claimwickFinance"]!.GetValue<bool>());
        Assert.False(parsed["avaPatel"]!.GetValue<bool>());
        Assert.True(parsed["openFinanceSettings"]!.GetValue<bool>());
    }

    /// <summary>Builds the policy for a consumer declaration holding the given top-level YAML.</summary>
    /// <param name="tail">The YAML appended after a minimal project head.</param>
    /// <returns>The built policy object.</returns>
    static JsonObject Build(string tail)
    {
        using var temp = TestCli.Temp("audit-policy");
        Directory.CreateDirectory(Path.Combine(temp.Path, ".litespec"));
        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            "schemaVersion: 1\nproject:\n  name: Claimwick\nsize: small\nshape: server\n" + tail);

        return AuditPolicy.Build(ConsumerConfig.Load(temp.Path));
    }
}
