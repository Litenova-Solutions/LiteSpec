using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves a thrown aggregate refusal catalog entry with no rule naming it reports refusal-catalog-drift, that a rule naming it, a module-level entry and an unthrown entry do not, and that a suppressed generated file finding names both sanctioned resolutions.</summary>
public sealed class RefusalRuleLinkChecksTests
{
    /// <summary>A thrown aggregate catalog entry no rule declares reports at the catalog entry, so sync cannot generate its exception type.</summary>
    /// <proves>litespec/core/backend-application#return-only-declared-results-and-refusals</proves>
    [Fact]
    public void ThrownAggregateRefusalWithNoRuleReportsCatalogDrift()
    {
        using var temp = TestCli.Temp("checks");
        var model = CatalogModel(temp.Path, aggregate: "loans", thrown: true, rule: null);
        var refusalsFile = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "refusals.yaml");

        var finding = Assert.Single(CatalogDrift(model));

        Assert.Equal("refusal-catalog-drift", finding.Code);
        Assert.Equal(
            "Module 'lending' declares refusal 'lending.copy-not-available', which no rule declares with 'refusal: refusal/lending.copy-not-available', so `litespec sync` cannot generate its generated Domain exception type in the 'loans' aggregate's Exceptions folder.",
            finding.Message);
        Assert.Equal(refusalsFile, finding.Path);
        Assert.Equal(7, finding.Line);
        Assert.Null(finding.Subject);
    }

    /// <summary>A thrown aggregate catalog entry a non-derived rule declares with refusal reports nothing.</summary>
    /// <proves>litespec/core/backend-application#return-only-declared-results-and-refusals</proves>
    [Fact]
    public void ThrownAggregateRefusalWithRuleReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var model = CatalogModel(temp.Path, aggregate: "loans", thrown: true, rule: Rule(false));

        Assert.Empty(CatalogDrift(model));
    }

    /// <summary>A derived rule naming the refusal does not link it: sync renders no shell for a derived rule.</summary>
    /// <proves>litespec/core/backend-application#return-only-declared-results-and-refusals</proves>
    [Fact]
    public void DerivedRuleDoesNotLinkThrownAggregateRefusal()
    {
        using var temp = TestCli.Temp("checks");
        var model = CatalogModel(temp.Path, aggregate: "loans", thrown: true, rule: Rule(derived: true));

        var finding = Assert.Single(CatalogDrift(model));

        Assert.Contains("no rule declares with 'refusal: refusal/lending.copy-not-available'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A thrown module-level catalog entry with no rule reports nothing: sync writes no Domain exception shell for it by design.</summary>
    /// <proves>litespec/core/backend-application#return-only-declared-results-and-refusals</proves>
    [Fact]
    public void ModuleLevelThrownRefusalWithNoRuleReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var model = CatalogModel(temp.Path, aggregate: null, thrown: true, rule: null);

        Assert.Empty(CatalogDrift(model));
    }

    /// <summary>An unthrown aggregate catalog entry with no rule reports only the never-throws drift, not the rule-link drift.</summary>
    /// <proves>litespec/core/backend-application#return-only-declared-results-and-refusals</proves>
    [Fact]
    public void UnthrownAggregateRefusalWithNoRuleReportsOnlyNeverThrows()
    {
        using var temp = TestCli.Temp("checks");
        var model = CatalogModel(temp.Path, aggregate: "loans", thrown: false, rule: null);

        var finding = Assert.Single(CatalogDrift(model));

        Assert.Equal(
            "Module 'lending' declares refusal 'lending.copy-not-available', which its code never throws.",
            finding.Message);
    }

    /// <summary>A non-partial hand-written file suppressing a generated file reports the suppressor, the target and both sanctioned resolutions.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SuppressedGeneratedFileMessageNamesBothResolutions()
    {
        using var temp = ModelFixture.Prepare("small");
        WriteHandCommand(temp.Path);
        AppendMessagesTarget(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        var finding = Assert.Single(
            findings,
            candidate => candidate.Code == "sync-suppressed"
                && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
        Assert.Contains(
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.cs",
            finding.Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "Remove the hand-written file so `litespec sync` writes 'apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/Inputs/BorrowCopyCommand.generated.cs'",
            finding.Message,
            StringComparison.Ordinal);
        Assert.Contains(
            "or move its code into one of the four sanctioned partial hook slots as a partial companion beside its generated file, and run `litespec sync`",
            finding.Message,
            StringComparison.Ordinal);
    }

    /// <summary>Without a hand-written suppressor the generated message reports no sync-suppressed finding.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedFileWithoutSuppressorReportsNoSyncSuppressed()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));

        var findings = new List<Finding>();
        SyncFileChecks.Run(model, findings);

        Assert.DoesNotContain(
            findings,
            candidate => candidate.Code == "sync-suppressed"
                && candidate.Message.Contains("BorrowCopyCommand.generated.cs", StringComparison.Ordinal));
    }

    /// <summary>Runs the refusal declaration check and keeps its catalog drift findings.</summary>
    /// <param name="model">The project model to check.</param>
    /// <returns>The refusal-catalog-drift findings.</returns>
    static List<Finding> CatalogDrift(ProjectModel model)
    {
        var findings = new List<Finding>();
        RefusalDeclarationChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == "refusal-catalog-drift").ToList();
    }

    /// <summary>A model holding one lending catalog entry and, when named, the code throwing it and the rule naming it.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="aggregate">The aggregate folder the catalog entry sits in, or null for a module-level entry.</param>
    /// <param name="thrown">Whether the model code throws the entry code from a declaring literal.</param>
    /// <param name="rule">The rule naming the refusal, when one is added.</param>
    /// <returns>The project model holding the entry.</returns>
    static ProjectModel CatalogModel(string root, string? aggregate, bool thrown, Record? rule)
    {
        var exceptions = Path.Combine(
            root, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "Exceptions");
        Directory.CreateDirectory(exceptions);
        var exceptionFile = Path.Combine(exceptions, "LoanCopyNotAvailableDomainException.cs");
        File.WriteAllText(exceptionFile, """
            internal sealed class LoanCopyNotAvailableDomainException : Exception
            {
                public string Code => "lending.copy-not-available";
            }
            """ + "\n");
        var refusalsFile = aggregate is null
            ? Path.Combine(root, ".litespec", "behavior", "modules", "lending", "refusals.yaml")
            : Path.Combine(
                root, ".litespec", "behavior", "modules", "lending", "aggregates", aggregate, "refusals.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(refusalsFile)!);
        File.WriteAllText(refusalsFile, "type: refusal-set\nsummary: The refusals the loan aggregate raises.\nrefusals:\n- id: refusal/lending.copy-not-available\n  title: Copy Not Available\n  meaning: The copy is not available.\n");

        var model = TestModel.Model(TestModel.Config(root));
        model.RefusalSets.Add(new RefusalEntry(
            "lending", "lending.copy-not-available", "The copy is not available.", refusalsFile, aggregate, 7));

        if (thrown)
        {
            model.Code.Literals.Add(new CodeLiteral(
                "lending.copy-not-available", exceptionFile, 5, "LoanCopyNotAvailableDomainException", true));
        }

        if (rule is not null)
        {
            model.Records.Add(rule);
        }

        return model;
    }

    /// <summary>The rule naming the catalog refusal, written or derived as named.</summary>
    /// <param name="derived">Whether the builder derived the rule.</param>
    /// <returns>The rule record.</returns>
    static Record Rule(bool derived)
    {
        var raw = JsonElement.Parse(
            """{"type": "rule", "id": "rule/loan.has-one-borrower", "title": "Has One Borrower", "refusal": "refusal/lending.copy-not-available"}""");

        return new Record
        {
            Type = RecordTypes.Rule,
            Id = "rule/loan.has-one-borrower",
            Title = "Has One Borrower",
            File = "rule.yaml",
            Line = 1,
            Derived = derived,
            Raw = raw,
        };
    }

    /// <summary>Writes the non-partial hand-written borrow-copy command suppressor and removes its generated counterpart.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void WriteHandCommand(string root)
    {
        var folder = Path.Combine(
            root, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases", "Loans", "BorrowCopy", "Inputs");
        File.WriteAllText(
            Path.Combine(folder, "BorrowCopyCommand.cs"),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);\n");
        File.Delete(Path.Combine(folder, "BorrowCopyCommand.generated.cs"));
    }

    /// <summary>Appends the use-case-messages sync target to the fixture project file.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void AppendMessagesTarget(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n\n");
}
