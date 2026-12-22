using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> usage, exit codes, output shape, conventions and waivers.</summary>
public sealed class RulesCommandTests
{
    /// <summary>Help prints the usage text and exits zero.</summary>
    /// <proves>litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set</proves>
    [Fact]
    public void RulesHelpPrintsUsage()
    {
        var result = TestCli.Run("record", "rules", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("Usage:", result.Output);
    }

    /// <summary>No target prints the usage text and exits 2.</summary>
    /// <proves>litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set</proves>
    [Fact]
    public void RulesNoTargetPrintsUsage()
    {
        var result = TestCli.Run("record", "rules", "--root", TestCli.Fixture("rules-basic"));

        Assert.Equal(2, result.Status);
        Assert.Contains("Usage:", result.Output);
    }

    /// <summary>An unknown option is a usage error and exits 2.</summary>
    /// <proves>litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set</proves>
    [Fact]
    public void RulesUnknownOptionExits2()
    {
        var result = TestCli.Run("record", "rules", "--root", TestCli.Fixture("rules-basic"), "--diff", "apps/api/src/Demo/X.cs");

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown option", result.Output);
    }

    /// <summary>A root without a project file exits 2.</summary>
    /// <proves>litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set</proves>
    [Fact]
    public void RulesMissingProjectFileExits2()
    {
        using var temp = TestCli.Temp("rules-no-project");
        var result = TestCli.Run("record", "rules", "--root", temp.Path, "apps/api/src/Demo/X.cs");

        Assert.Equal(2, result.Status);
        Assert.Contains("holds no .litespec/project.yaml", result.Output);
    }

    /// <summary>A target naming no file or record exits 1.</summary>
    /// <proves>litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set</proves>
    [Fact]
    public void RulesUnknownTargetExits1()
    {
        var result = TestCli.Run("record", "rules", "--root", TestCli.Fixture("rules-basic"), "apps/api/src/Demo/NoSuchFile.cs");

        Assert.Equal(1, result.Status);
        Assert.Contains("No file or record", result.Output);
    }

    /// <summary>A handler path lists grouped one-line provisions with their reasons.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesHandlerListsGroupedProvisions()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "Rules for apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs (stack: dotnet, concern: application, artifact: command-handler)",
            result.Output);
        Assert.Contains("Required:", result.Output);
        Assert.DoesNotContain("Concern-wide:", result.Output);
        Assert.Contains("path match (artifact command-handler)", result.Output);
        Assert.Contains("use-case/lending.borrow-copy: ", result.Output);
        Assert.Contains(" provisions about the record; model check checks ", result.Output);
        Assert.Contains("run rules use-case/lending.borrow-copy for the rest", result.Output);
        Assert.DoesNotContain("[record use-case/lending.borrow-copy]", result.Output);
    }

    /// <summary>The default output collapses the checked provisions into one summary line naming the --all flag.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCheckedProvisionsPrintOneSummaryLine()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Checked by a tool:", result.Output);
        Assert.Contains(" checked provisions apply; model check and the analyzers enforce them (litespec rules apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs --all lists them).", result.Output);
        Assert.DoesNotContain("A command handler MUST", result.Output);
    }

    /// <summary>With --all, a checked provision prints as one line with its analyzer ID and without its statement.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesAllPrintsCheckedProvisionsOneLineEach()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("Checked by a tool:", result.Output);
        Assert.Contains("- litespec/packs/dotnet/application#bind-command-handlers-to-load-call-and-stage: checked by `LS2012`, `LS2013`, `LS2014`, `LS2015`, `LS2021`, `LS2065`, `LS2067` [path match (artifact command-handler)]", result.Output);
        Assert.DoesNotContain("A command handler MUST", result.Output);
    }

    /// <summary>With --all, a concern-wide provision prints by identifier only and without its statement; the default output leaves it out.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesLayerWideProvisionsPrintByIdOnly()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("Concern-wide:", result.Output);
        Assert.Contains("- litespec/core/backend-application#organize-application-by-use-case", result.Output);
        Assert.DoesNotContain("Each command or query MUST own one use case folder", result.Output);

        var compact = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, compact.Status);
        Assert.DoesNotContain("Concern-wide:", compact.Output);
        Assert.DoesNotContain("- litespec/core/backend-application#organize-application-by-use-case", compact.Output);
    }

    /// <summary>Full output prints the checked and layer-wide statements that the compact output shortens.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesFullPrintsCheckedAndLayerWideStatements()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs",
            "--full");

        Assert.Equal(0, result.Status);
        Assert.Contains("Each command MUST implement one use case with one success path", result.Output);
        Assert.Contains("Each command or query MUST own one folder named for", result.Output);
    }

    /// <summary>A code path in a project that claims no code returns no provisions and says why.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesIntentAndBehaviorCodePathReturnsNoProvisionsAndSaysWhy()
    {
        using var root = CopyFixtureWithClaim("rules-basic", "intent-and-behavior");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("No provisions apply to a code path: the project claims neither the Implementation nor the Proof layer, so provisions about code do not apply. Query a record id for the provisions about records.", result.Output);
        Assert.DoesNotContain("litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage", result.Output);
        Assert.DoesNotContain("demo/conventions#confirm-large-payouts", result.Output);
    }

    /// <summary>A record identifier in a project that claims intent and behavior returns the provisions about records and no code provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesIntentAndBehaviorRecordIdReturnsRecordsProvisions()
    {
        using var root = CopyFixtureWithClaim("rules-basic", "intent-and-behavior");
        var result = TestCli.Run("record", "rules", "--root", root.Path, "use-case/billing.send-invoice", "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("Rules for use-case/billing.send-invoice (concern: records, artifact: use-case)", result.Output);
        Assert.Contains("- litespec/core/model#connect-every-behavior-record-to-intent:", result.Output);
        Assert.DoesNotContain("- litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage", result.Output);
    }

    /// <summary>A code path in a project that claims its own code and proof returns no provisions about LiteSpec's code.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesOwnCodePathExcludesLiteSpecCodeProvisions()
    {
        using var root = CopyFixtureWithClaim("rules-basic", "own-code-and-proof");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage", result.Output);
        Assert.DoesNotContain("litespec/core/backend-application#implement-one-outcome-path-per-command", result.Output);
    }

    /// <summary>A record identifier lists the provisions that govern the record.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesRecordIdListsProvisions()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run("record", "rules", "--root", root, "use-case/lending.borrow-copy", "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("Rules for use-case/lending.borrow-copy (concern: records, artifact: use-case)", result.Output);
        Assert.Contains("- litespec/core/model#connect-every-behavior-record-to-intent:", result.Output);
        Assert.Contains("record use-case/lending.borrow-copy", result.Output);
    }

    /// <summary>Full output adds the rationale and example under each item.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesFullPrintsRationaleAndExample()
    {
        using var fixture = ModelFixture.Prepare("large");
        var root = fixture.Path;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root,
            "apps/api/src/Modules/Library.Lending/WebApi/Loans/BorrowCopy/BorrowCopyEndpoint.generated.cs",
            "--full");

        Assert.Equal(0, result.Status);
        // --full prints each provision with its Rationale and Example lines; the wording belongs to the pages.
        Assert.Matches(@"(?m)^\s*Rationale: \S", result.Output);
        Assert.Matches(@"(?m)^\s*Example: \S", result.Output);
    }

    /// <summary>A convention whose scope matches the path prints beside the LiteSpec provisions.</summary>
    /// <proves>litespec/core/scopes#record-each-replaced-default</proves>
    [Fact]
    public void RulesConventionAppearsForMatchingPath()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("- demo/conventions#confirm-large-payouts: A payout above 1,000 euros asks for one confirmation step before it runs. [path match (apps/api/src/**)]", result.Output);
        Assert.DoesNotContain("show-a-loading-state-on-every-route", result.Output);
    }

    /// <summary>A live waiver replaces the provision its waives names; an expired one does not.</summary>
    /// <proves>litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver</proves>
    [Fact]
    public void RulesWaiverReplacesCoveredProvision()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "- litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage: [waiver waiver/slow-review-waiver, expires 2030-01-01] The billing handler calls two aggregates until the split ships.",
            result.Output);
        Assert.Contains("- litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case", result.Output);
        Assert.DoesNotContain("old-layout-waiver", result.Output);
    }

    /// <summary>Full output prints the waiver consequences instead of the provision example.</summary>
    /// <proves>litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver</proves>
    [Fact]
    public void RulesFullPrintsWaiverConsequences()
    {
        var result = TestCli.Run(
            "record", "rules",
            "--root", TestCli.Fixture("rules-basic"),
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandHandler.cs",
            "--full");

        Assert.Equal(0, result.Status);
        Assert.Contains("Consequences: The handler loads the invoice and the ledger in one call until the split ships.", result.Output);
    }

    /// <summary>A host program derives its layer from the project name.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesHostProgramUsesProjectName()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Hosts/Demo.WebApi/Program.cs", "sealed class Program;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Hosts/Demo.WebApi/Program.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "Rules for apps/api/src/Hosts/Demo.WebApi/Program.cs (stack: dotnet, concern: web-api)",
            result.Output);
    }

    /// <summary>Copies the rules-basic fixture to a temporary root and adds one file.</summary>
    /// <param name="relative">The added file path, with forward-slash segments.</param>
    /// <param name="contents">The added file contents.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyFixtureWithFile(string relative, string contents)
    {
        var source = TestCli.Fixture("rules-basic");
        var temp = TestCli.Temp("rules-host");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var added = Path.Combine(temp.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(added)!);
        File.WriteAllText(added, contents);
        return temp;
    }

    /// <summary>Copies one fixture to a temporary root with its layer claim replaced.</summary>
    /// <param name="fixture">The fixture name.</param>
    /// <param name="claim">The claim name, as <see cref="LiteSpec.Cli.Tests.Consumer.ConsumerFixture.Claim" /> reads it.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyFixtureWithClaim(string fixture, string claim)
    {
        var source = TestCli.Fixture(fixture);
        var temp = TestCli.Temp("rules-level");

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(temp.Path, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }

        var project = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var declared = RecordText.Read(project)!.AsObject();
        declared["layers"] = LiteSpec.Cli.Tests.Consumer.ConsumerFixture.Claim(claim);
        File.WriteAllText(project, declared.ToJsonString());

        return temp;
    }
}
