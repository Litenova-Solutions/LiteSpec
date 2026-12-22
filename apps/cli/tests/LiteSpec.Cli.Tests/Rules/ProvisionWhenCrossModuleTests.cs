using System.Text.Json;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> evaluates cross-module edges and unmarked paths against the marked record.</summary>
public sealed class ProvisionWhenCrossModuleTests : IClassFixture<ProvisionWhenCrossModuleTests.CrossModuleQueriesFixture>, IClassFixture<ProvisionWhenCrossModuleTests.CrossModulePlainFixture>, IClassFixture<ProvisionWhenCrossModuleTests.CrossModuleCommandsFixture>
{
    /// <summary>The shared fixture whose use case declares a queries edge, prepared once for the class.</summary>
    readonly CrossModuleQueriesFixture queriesFixture;

    /// <summary>The shared fixture whose use case declares no edge, prepared once for the class.</summary>
    readonly CrossModulePlainFixture plainFixture;

    /// <summary>The shared fixture whose use case declares a commands edge, prepared once for the class.</summary>
    readonly CrossModuleCommandsFixture commandsFixture;

    /// <summary>Initializes a new instance of the <see cref="ProvisionWhenCrossModuleTests"/> class with the shared cross-module fixtures.</summary>
    /// <param name="queriesFixture">The fixture whose use case declares a queries edge, prepared once for the class.</param>
    /// <param name="plainFixture">The fixture whose use case declares no edge, prepared once for the class.</param>
    /// <param name="commandsFixture">The fixture whose use case declares a commands edge, prepared once for the class.</param>
    public ProvisionWhenCrossModuleTests(CrossModuleQueriesFixture queriesFixture, CrossModulePlainFixture plainFixture, CrossModuleCommandsFixture commandsFixture)
    {
        this.queriesFixture = queriesFixture;
        this.plainFixture = plainFixture;
        this.commandsFixture = commandsFixture;
    }

    /// <summary>The copied fixture whose use case declares a queries edge, prepared once for the class.</summary>
    public sealed class CrossModuleQueriesFixture : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="CrossModuleQueriesFixture"/> class and copies the fixture with a queries edge.</summary>
        public CrossModuleQueriesFixture() => Folder = ProvisionWhenSupport.CopyCrossModuleFixture(withQueries: true);

        /// <summary>Gets the folder holding the prepared fixture.</summary>
        internal TempFolder Folder { get; }

        /// <summary>Deletes the prepared fixture.</summary>
        public void Dispose() => Folder.Dispose();
    }

    /// <summary>The copied fixture whose use case declares no edge, prepared once for the class.</summary>
    public sealed class CrossModulePlainFixture : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="CrossModulePlainFixture"/> class and copies the fixture with no edge.</summary>
        public CrossModulePlainFixture() => Folder = ProvisionWhenSupport.CopyCrossModuleFixture(withQueries: false);

        /// <summary>Gets the folder holding the prepared fixture.</summary>
        internal TempFolder Folder { get; }

        /// <summary>Deletes the prepared fixture.</summary>
        public void Dispose() => Folder.Dispose();
    }

    /// <summary>The copied fixture whose use case declares a commands edge, prepared once for the class.</summary>
    public sealed class CrossModuleCommandsFixture : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="CrossModuleCommandsFixture"/> class and copies the fixture with a commands edge.</summary>
        public CrossModuleCommandsFixture() => Folder = ProvisionWhenSupport.CopyCrossModuleFixture(withQueries: false, withCommands: true);

        /// <summary>Gets the folder holding the prepared fixture.</summary>
        internal TempFolder Folder { get; }

        /// <summary>Deletes the prepared fixture.</summary>
        public void Dispose() => Folder.Dispose();
    }

    /// <summary>A command whose use case declares a queries edge keeps the cross-module provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCrossModuleCommandKeepsCrossModuleProvisions()
    {
        var root = queriesFixture.Folder;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs",
            "--all");

        Assert.Equal(0, result.Status);
        Assert.Contains("- litespec/core/backend-application#ask-another-module-one-question-through-a-decision-port:", result.Output);
        Assert.Contains("- litespec/core/backend-application#send-cross-module-queries-and-commands-through-the-mediator:", result.Output);
        Assert.Contains("- litespec/core/backend-architecture#read-another-module-only-through-its-contracts:", result.Output);
        Assert.Contains("- litespec/core/backend-architecture#send-commands-and-queries-upstream:", result.Output);
    }

    /// <summary>A command whose use case declares no queries edge omits the cross-module provisions.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesPlainCommandOmitsCrossModuleProvisions()
    {
        var root = plainFixture.Folder;
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-application#ask-another-module-one-question-through-a-decision-port", result.Output);
        Assert.DoesNotContain("litespec/core/backend-application#send-cross-module-queries-and-commands-through-the-mediator", result.Output);
        Assert.DoesNotContain("litespec/core/backend-architecture#read-another-module-only-through-its-contracts", result.Output);
        Assert.DoesNotContain("litespec/core/backend-architecture#send-commands-and-queries-upstream", result.Output);
    }

    /// <summary>A command whose use case declares a commands edge keeps the same cross-module provisions as a queries edge.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesCommandsEdgeCommandKeepsCrossModuleProvisions()
    {
        var commands = commandsFixture.Folder;
        var queries = queriesFixture.Folder;
        var plain = plainFixture.Folder;
        var handler = "apps/api/src/Demo/Billing/Invoicing/ReimburseExpense/ReimburseExpenseCommandHandler.cs";
        var commandsResult = TestCli.Run("record", "rules", "--root", commands.Path, handler);
        var queriesResult = TestCli.Run("record", "rules", "--root", queries.Path, handler);
        var plainResult = TestCli.Run("record", "rules", "--root", plain.Path, handler);

        Assert.Equal(0, commandsResult.Status);
        Assert.Equal(0, queriesResult.Status);
        Assert.Equal(0, plainResult.Status);
        foreach (var provision in new[]
        {
            "litespec/core/backend-architecture#send-commands-and-queries-upstream",
            "litespec/core/backend-application#confirm-downstream-completion-through-an-upstream-command",
        })
        {
            Assert.Contains("- " + provision + ":", commandsResult.Output);
            Assert.Contains("- " + provision + ":", queriesResult.Output);
            Assert.DoesNotContain(provision, plainResult.Output);
        }
    }

    /// <summary>A path marking no record leaves conditional provisions out.</summary>
    /// <proves>litespec/core/agent#load-applicable-provisions-before-editing</proves>
    [Fact]
    public void RulesUnmarkedPathOmitsConditionalProvisions()
    {
        using var root = ProvisionWhenSupport.CopyFixtureWithFile(
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/PlainCommandHandler.cs",
            "namespace Demo.Billing.Invoicing.SendInvoice;\ninternal sealed class PlainCommandHandler;\n");
        var result = TestCli.Run(
            "record", "rules",
            "--root", root.Path,
            "apps/api/src/Demo/Billing/Invoicing/SendInvoice/PlainCommandHandler.cs");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("litespec/core/backend-api#store-every-upload-through-infrastructure", result.Output);
        Assert.DoesNotContain("litespec/core/backend-persistence#assign-document-numbers-from-a-sequence", result.Output);
    }
}
