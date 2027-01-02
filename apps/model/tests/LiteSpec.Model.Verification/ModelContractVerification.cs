using LiteSpec.CommandLine;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Verification;

/// <summary>Verifies core LiteSpec model layer resolution, naming, identifiers, and Roslyn test-kind recognition.</summary>
public sealed class ModelContractVerification
{
    /// <summary>Verifies that <c>*.Verification</c> assemblies resolve natively to the Test architecture layer.</summary>
    [Test]
    public static void VerificationAssembliesResolveToTestLayer()
    {
        Expect.That(ArchitectureLayerResolver.FromAssemblyName("Storefront.Ordering.Verification")).IsEqualTo(ArchitectureLayer.Test);
        Expect.That(ArchitectureLayerResolver.FromAssemblyName("LiteSpec.Cli.Verification")).IsEqualTo(ArchitectureLayer.Test);
        Expect.That(ArchitectureLayerResolver.FromAssemblyName("Shop.Verification")).IsEqualTo(ArchitectureLayer.Test);
        Expect.That(ArchitectureLayerResolver.FromAssemblyName("Storefront.WebApi")).IsEqualTo(ArchitectureLayer.WebApi);
        Expect.That(ArchitectureLayerResolver.FromAssemblyName("Storefront.Worker")).IsEqualTo(ArchitectureLayer.Worker);
        Expect.That(ArchitectureLayerResolver.FromAssemblyName("Storefront.Ordering")).IsEqualTo(ArchitectureLayer.None);
        Expect.That(ArchitectureLayerResolver.FolderLayer("/repo/apps/api/Modules/Ordering/Storefront.Ordering/Options/OrderingOptions.cs"))
            .IsEqualTo(ArchitectureLayer.Infrastructure);
        Expect.That(ArchitectureLayerResolver.FolderLayer("/repo/apps/api/Modules/Ordering/Storefront.Ordering/ModuleApi/Orders/ReadOrder/ReadOrderOperationHandler.cs"))
            .IsEqualTo(ArchitectureLayer.ModuleApi);
        Expect.That(ArchitectureLayerResolver.Parse("ModuleApi")).IsEqualTo(ArchitectureLayer.ModuleApi);
        Expect.That(ArchitectureLayerResolver.UseCaseOf("/repo/apps/api/Modules/Ordering/Storefront.Ordering/ModuleApi/Orders/ReadOrder/ReadOrderOperationHandler.cs"))
            .IsEqualTo("ReadOrder");
        Expect.That(ArchitectureLayerResolver.RoleLayer("ReadOrderOperationHandler.cs"))
            .IsEqualTo(ArchitectureLayer.ModuleApi);
    }

    /// <summary>Verifies that <see cref="KindReader"/> classifies every LiteVerify attribute kind as <see cref="CodeKind.Test"/>.</summary>
    [Test]
    public static void KindReaderRecognizesAllLiteVerifyAttributes()
    {
        const string source = """
            public sealed class SampleVerification
            {
                [Test] public void PlainTest() { }
                [Case(1)] public void CaseTest(int value) { }
                [Property] public void PropertyTest() { }
                [Simulation] public void SimulationTest() { }
                [Theorem] public void TheoremTest() { }
                public void HelperMethod() { }
            }
            """;

        var tree = CSharpSyntaxTree.ParseText(source);
        var methods = tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>().ToDictionary(m => m.Identifier.ValueText);

        Expect.That(KindReader.KindOf(methods["PlainTest"], KindContext.Empty)).IsEqualTo(CodeKind.Test);
        Expect.That(KindReader.KindOf(methods["CaseTest"], KindContext.Empty)).IsEqualTo(CodeKind.Test);
        Expect.That(KindReader.KindOf(methods["PropertyTest"], KindContext.Empty)).IsEqualTo(CodeKind.Test);
        Expect.That(KindReader.KindOf(methods["SimulationTest"], KindContext.Empty)).IsEqualTo(CodeKind.Test);
        Expect.That(KindReader.KindOf(methods["TheoremTest"], KindContext.Empty)).IsEqualTo(CodeKind.Test);
        Expect.That(KindReader.KindOf(methods["HelperMethod"], KindContext.Empty)).IsNull();
    }

    /// <summary>Verifies identifier splitting and naming conversions.</summary>
    [Test]
    public static void IdentifiersAndNamingRoundTripCleanly()
    {
        var ok = Identifiers.TrySplit("scenario/draft-plan.valid-input-creates-draft", out var type, out var home, out var name);

        Expect.That(ok).IsTrue();
        Expect.That(type).IsEqualTo("scenario");
        Expect.That(home).IsEqualTo("draft-plan");
        Expect.That(name).IsEqualTo("valid-input-creates-draft");
        Expect.That(Naming.Pascal("fee-concession")).IsEqualTo("FeeConcession");
        Expect.That(Naming.Kebab("FeeConcession")).IsEqualTo("fee-concession");
    }

    /// <summary>Verifies CLI argument parsing splits flags, valued options, and positionals.</summary>
    [Test]
    public static void CliArgsParsesFlagsAndValuedOptions()
    {
        var parsed = CliArgs.Parse(
            ["--check", "--module", "billing", "--format", "json"],
            ["--check"],
            ["--module", "--format"],
            maxPositionals: 0);

        Expect.That(parsed.Error).IsNull();
        Expect.That(parsed.Has("--check")).IsTrue();
        Expect.That(parsed.Value("--module")).IsEqualTo("billing");
        Expect.That(parsed.Json).IsTrue();
    }

    /// <summary>Verifies that <see cref="YamlWriter"/> wraps long prose at 88 columns using folded scalars, separates sections, and round-trips losslessly through <see cref="YamlText.Parse"/>.</summary>
    [Test]
    public static void YamlWriterWrapsLongProseAndRoundTripsIdempotently()
    {
        const string input = """
            type: use-case
            id: use-case/billing.issue-usage-statement
            title: Issue Usage Statement
            summary: Finalizes one organizer's monthly metered usage into an immutable, language-agnostic VAT invoice with a gapless NH-YYYY-NNNNNN number.
            kind: command
            access:
              grant: system
              tenant: own
            results:
            - id: result/issue-usage-statement.issued
              title: Issued
              outcome: success
              meaning: Immutable UsageStatement finalized with gapless invoice number and exact VatBreakdown.
            - id: result/issue-usage-statement.already-issued
              title: Usage Statement Already Issued
              outcome: refusal
              message: "Colon: test # hash and 'quotes' in a long prose sentence with `Refunded: ` and @mentions that wraps cleanly past eighty-eight characters."
            steps:
            - statement: "Each allocation cancels only its cancelable remainder, with the reason `Refunded: ` and the refund reason code."
            """;

        var parsed = YamlText.Parse(input);
        var formatted = YamlWriter.Write(parsed);

        Expect.That(formatted).Contains("summary: >-\n");
        Expect.That(formatted).Contains("\n\naccess:\n");
        Expect.That(formatted).Contains("\n\nresults:\n");
        Expect.That(formatted).Contains("\n\n- id: result/issue-usage-statement.already-issued\n");

        foreach (var line in formatted.Split('\n'))
        {
            Expect.That(line.Length <= YamlWriter.MaxLineWidth).IsTrue();
        }

        var reparsed = YamlText.Parse(formatted);
        var formattedAgain = YamlWriter.Write(reparsed);
        Expect.That(formattedAgain).IsEqualTo(formatted);
        Expect.That(reparsed.ToJson()).IsEqualTo(parsed.ToJson());
    }

    /// <summary>Verifies that <see cref="RuleCatalog"/> indexes Roslyn rules, CLI rules, and CodeFix metadata case-insensitively.</summary>
    [Test]
    public static void RuleCatalogIndexesAllRoslynAndCliRules()
    {
        Expect.That(RuleCatalog.Roslyn.Count >= 90).IsTrue();
        Expect.That(RuleCatalog.Cli.Count >= 300).IsTrue();
        Expect.That(RuleCatalog.All.Count).IsEqualTo(RuleCatalog.Roslyn.Count + RuleCatalog.Cli.Count);

        var ls2104 = RuleCatalog.Find("LS2104");
        Expect.That(ls2104).IsNotNull();
        Expect.That(ls2104!.Engine).IsEqualTo(RuleEngine.Roslyn);
        Expect.That(ls2104.HasCodeFix).IsTrue();
        Expect.That(ls2104.AnalyzerClass).IsEqualTo("ModuleOptionsContractAnalyzer");

        var ls2076 = RuleCatalog.Find("ls2076");
        Expect.That(ls2076).IsNotNull();
        Expect.That(ls2076!.HasCodeFix).IsTrue();

        var ls1011 = RuleCatalog.Find("LS1011");
        Expect.That(ls1011).IsNotNull();
        Expect.That(ls1011!.HasCodeFix).IsTrue();

        var cliRule = RuleCatalog.Find("di-registration-missing");
        Expect.That(cliRule).IsNotNull();
        Expect.That(cliRule!.Engine).IsEqualTo(RuleEngine.Cli);
        Expect.That(cliRule.HasCodeFix).IsFalse();

        Expect.That(RuleCatalog.Find("does-not-exist-rule")).IsNull();
    }
}
