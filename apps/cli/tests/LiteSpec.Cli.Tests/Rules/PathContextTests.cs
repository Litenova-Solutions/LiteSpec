using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves the artifact a rules target path derives for each settled code kind.</summary>
public sealed class PathContextTests
{
    /// <summary>A command validator file derives the validator artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesValidatorFileDerivesValidatorArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandValidator.cs", "sealed class SendInvoiceCommandValidator;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommandValidator.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: validator", result.Output);
    }

    /// <summary>A repository file derives the repository artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesRepositoryFileDerivesRepositoryArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Domain/Invoicing/InvoiceRepository.cs", "sealed class InvoiceRepository;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Domain/Invoicing/InvoiceRepository.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: domain, artifact: repository", result.Output);
    }

    /// <summary>A public query message in a nested Contracts folder derives the use-case artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesContractsQueryFileDerivesUseCaseArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Contracts/Invoices/ReadInvoice/ReadInvoiceQuery.cs", "sealed record ReadInvoiceQuery;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Contracts/Invoices/ReadInvoice/ReadInvoiceQuery.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: use-case", result.Output);
    }

    /// <summary>A public query message in a sibling Contracts project derives the application concern with the use-case artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesSiblingContractsQueryFileDerivesUseCaseArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Modules/Demo.Billing.Contracts/Invoices/ReadInvoice/ReadInvoiceQuery.cs", "sealed record ReadInvoiceQuery;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Modules/Demo.Billing.Contracts/Invoices/ReadInvoice/ReadInvoiceQuery.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: use-case", result.Output);
    }

    /// <summary>A port file in a module Ports folder derives the ports concern with the port artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesModulePortFileDerivesPortsConcern()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Modules/Demo.Billing/Ports/PayoutBank/IPayoutBank.cs", "interface IPayoutBank;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Modules/Demo.Billing/Ports/PayoutBank/IPayoutBank.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: ports, artifact: port", result.Output);
    }

    /// <summary>A command message file keeps the use-case artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesMessageFileKeepsUseCaseArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommand.cs", "sealed class SendInvoiceCommand;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/SendInvoiceCommand.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: use-case", result.Output);
    }

    /// <summary>A reaction handler in the Application folder of the use case it runs derives the reaction artifact.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void RulesReactionInUseCaseApplicationFolderDerivesReactionArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Application/SendInvoice/NotifyOnInvoiceSentHandler.cs", "sealed class NotifyOnInvoiceSentHandler;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Application/SendInvoice/NotifyOnInvoiceSentHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: reaction", result.Output);
    }

    /// <summary>A reaction handler in a Notifications folder derives the reaction artifact.</summary>
    /// <proves>litespec/workspace/naming#place-each-trigger-with-what-it-runs</proves>
    [Fact]
    public void RulesReactionInNotificationsFolderDerivesReactionArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Application/Notifications/InvoiceSent/NotifyOnInvoiceSentHandler.cs", "sealed class NotifyOnInvoiceSentHandler;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Application/Notifications/InvoiceSent/NotifyOnInvoiceSentHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: reaction", result.Output);
    }

    /// <summary>A job file in a use case Application folder derives the job artifact.</summary>
    /// <proves>litespec/core/backend-application#use-this-use-case-layout</proves>
    [Fact]
    public void RulesJobInUseCaseApplicationFolderDerivesJobArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Application/SendReminders/SendRemindersJob.cs", "sealed class SendRemindersJob;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Application/SendReminders/SendRemindersJob.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: job", result.Output);
    }


    /// <summary>A C# file in a Product.Area project under Rulebooks derives the rulebook-model artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesRulebookModelFileDerivesRulebookModelArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Rulebooks/Demo.Travel/PerDiem/PerDiemRate.cs", "sealed record PerDiemRate;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Rulebooks/Demo.Travel/PerDiem/PerDiemRate.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: rulebook-model", result.Output);
    }

    /// <summary>A C# file in a Product.Area.Variant project whose model exists derives the variant-set artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesVariantSetFileDerivesVariantSetArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Rulebooks/Demo.Travel.Germany/Germany.cs", "sealed class Germany;\n");
        var modelFile = Path.Combine(root.Path, "apps", "api", "src", "Rulebooks", "Demo.Travel", "TravelRules.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(modelFile)!);
        File.WriteAllText(modelFile, "sealed class TravelRules;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Rulebooks/Demo.Travel.Germany/Germany.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("concern: application, artifact: variant-set", result.Output);
    }

    /// <summary>An orchestrator file in an Application Processes folder derives the process artifact.</summary>
    /// <proves>litespec/core/scopes#name-the-artifact-of-every-provision-on-a-page-that-names-one</proves>
    [Fact]
    public void RulesProcessesFileDerivesProcessArtifact()
    {
        using var root = CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Application/Processes/Renewal/RenewalOrchestrator.cs",
            "/// <implements>process/billing.renewal</implements>\nsealed class RenewalOrchestrator;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Application/Processes/Renewal/RenewalOrchestrator.cs");

        Assert.Equal(0, result.Status);
        Assert.Contains("artifact: process", result.Output);
    }

    /// <summary>Copies the rules-basic fixture to a temporary root and adds one file.</summary>
    /// <param name="relative">The added file path, with forward-slash segments.</param>
    /// <param name="contents">The added file contents.</param>
    /// <returns>The temporary consumer root.</returns>
    static TempFolder CopyFixtureWithFile(string relative, string contents)
    {
        var source = TestCli.Fixture("rules-basic");
        var temp = TestCli.Temp("rules-artifact");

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
}
