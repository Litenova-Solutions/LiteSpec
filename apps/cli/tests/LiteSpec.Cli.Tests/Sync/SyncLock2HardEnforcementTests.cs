using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves Lock 2 in <c>litespec sync</c>: <c>--check</c> fails on unauthorized hand-written suppressors, passes on sanctioned companions and declared custom handlers, and every filtered check or write still verifies or refreshes the model bridge.</summary>
public sealed class SyncLock2HardEnforcementTests
{
    /// <summary>The hand-written message file path for the borrow-copy command in the prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the hand-written command file.</returns>
    static string HandCommand(string root) => Path.Combine(
        root, "apps", "api", "src", "Modules", "Library.Lending",
        "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.cs");

    /// <summary>The generated replacement path of the borrow-copy command message.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the generated command file.</returns>
    static string GeneratedCommand(string root) => Path.Combine(
        root, "apps", "api", "src", "Modules", "Library.Lending",
        "Application", "UseCases", "Loans", "BorrowCopy", "Inputs", "BorrowCopyCommand.generated.cs");

    /// <summary>The absolute path of the model bridge in the prepared fixture.</summary>
    /// <param name="root">The prepared fixture root.</param>
    /// <returns>The absolute path to the model bridge file.</returns>
    static string BridgePath(string root) => Path.Combine(
        root, ".litespec", "generated", "litespec-model.json");

    /// <summary>Restores the hand-written borrow-copy command suppressor and removes its generated counterpart.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void RestoreHandWrittenBorrowCopyMessage(string root)
    {
        File.WriteAllText(
            HandCommand(root),
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\npublic sealed record BorrowCopyCommand(Guid CopyId, Guid ReaderId);\n");
        File.Delete(GeneratedCommand(root));
    }

    /// <summary>Appends the use-case-messages sync target to the fixture project.</summary>
    /// <param name="root">The prepared fixture root.</param>
    static void AppendMessagesTarget(string root) =>
        File.AppendAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n  namespace: Library.{Module}\n\n");

    /// <summary>Sync --check fails and names the suppressor, the suppressed generated file, and the record when a hand-written message file suppresses its generated replacement outside a sanctioned slot.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCheckFailsOnUnauthorizedSuppressor()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreHandWrittenBorrowCopyMessage(temp.Path);
        AppendMessagesTarget(temp.Path);

        var result = TestCli.Run("sync", "--root", temp.Path, "--check");

        Assert.Equal(1, result.Status);
        Assert.Contains("BorrowCopyCommand.cs", result.Output, StringComparison.Ordinal);
        Assert.Contains("BorrowCopyCommand.generated.cs", result.Output, StringComparison.Ordinal);
        Assert.Contains("use-case/lending.borrow-copy", result.Output, StringComparison.Ordinal);
        Assert.True(File.Exists(HandCommand(temp.Path)), "check mode deletes nothing");
        Assert.False(File.Exists(GeneratedCommand(temp.Path)), "check mode writes nothing");
    }

    /// <summary>Sync --check exits 0 when a hand-written partial companion stands beside its generated file.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCheckPassesWithSanctionedPartialCompanion()
    {
        using var temp = ModelFixture.Prepare("small");
        AppendMessagesTarget(temp.Path);
        var companion = Path.Combine(
            Path.GetDirectoryName(HandCommand(temp.Path))!, "BorrowCopyCommand.Note.cs");
        File.WriteAllText(
            companion,
            "namespace Library.Lending.Application.UseCases.Loans.BorrowCopy.Inputs;\n\n"
            + "partial record BorrowCopyCommand\n{\n    /// <summary>The note a reader adds when borrowing.</summary>\n    public string? Note { get; init; }\n}\n");

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var result = TestCli.Run("sync", "--root", temp.Path, "--check");

        Assert.Equal(0, result.Status);
        Assert.True(File.Exists(companion), "partial companion survives sync --check");
    }

    /// <summary>Sync --check exits 0 when the hand-written handler belongs to a use case declared customHandler: true.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncCheckPassesWithCustomHandler()
    {
        using var temp = ModelFixture.Prepare("small");
        var useCasesRoot = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Library.Lending",
            "Application", "UseCases");

        foreach (var handHandler in Directory.EnumerateFiles(useCasesRoot, "*Handler.cs", SearchOption.AllDirectories))
        {
            if (!handHandler.EndsWith("BorrowCopyCommandHandler.cs", StringComparison.Ordinal))
            {
                File.Delete(handHandler);
            }
        }

        var borrowCopy = Path.Combine(
            temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates",
            "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        File.AppendAllText(
            borrowCopy,
            "\ncustomHandler: true\ncustomHandlerReason: bespoke-policy\n");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: command-handlers
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--kind", "command-handlers").Status);

        var result = TestCli.Run("sync", "--root", temp.Path, "--kind", "command-handlers", "--check");

        Assert.Equal(0, result.Status);
    }

    /// <summary>Sync with a module filter and --check fails when the model bridge is stale, and writes nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncModuleCheckDetectsStaleBridge()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            - kind: permissions
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);

        var bridge = BridgePath(temp.Path);
        File.WriteAllText(bridge, "{}\n");

        var result = TestCli.Run("sync", "--root", temp.Path, "--module", "lending", "--check");

        Assert.Equal(1, result.Status);
        Assert.Contains("litespec-model.json", result.Stdout, StringComparison.Ordinal);
        Assert.Equal("{}\n", File.ReadAllText(bridge));
    }

    /// <summary>Sync with a module filter updates the model bridge when its rendered content differs from disk.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncModuleWriteUpdatesBridge()
    {
        using var temp = ModelFixture.Prepare("small");
        SyncCommandTests.AppendGenerate(temp.Path, """
            sync:
            - kind: refusal-codes
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);
        var bridge = BridgePath(temp.Path);
        File.WriteAllText(bridge, "{}\n");

        var result = TestCli.Run("sync", "--root", temp.Path, "--module", "lending");

        Assert.Equal(0, result.Status);
        var content = File.ReadAllText(bridge);
        Assert.NotEqual("{}\n", content);
        Assert.Contains("\"schemaVersion\": 2", content, StringComparison.Ordinal);
        var expected = ModelBridgeRenderer.RenderJson(ModelBuilder.Build(ConsumerConfig.Load(temp.Path)));
        Assert.Equal(expected, content);
    }
}
