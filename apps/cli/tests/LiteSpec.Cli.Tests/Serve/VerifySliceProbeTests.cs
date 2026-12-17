using System.Diagnostics;
using System.Net;
using System.Text;
using System.Net.Sockets;
using static LiteSpec.Cli.Tests.Serve.VerifySliceRunnerTests;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Serve;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Verify.Probes;

namespace LiteSpec.Cli.Tests.Serve;

/// <summary>Proves the live verify-slice probes time out and report collection errors under a timeout.</summary>
public sealed class VerifySliceProbeTests
{
    /// <summary>A probe timeout kills the values command of the probe run instead of letting it finish and write its marker file.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueTimeoutStopsTheValuesFromCommand()
    {
        using var prepared = ModelFixture.Prepare("small");
        AddAnonymousProbe(prepared.Path);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var script = OperatingSystem.IsWindows()
            ? "node -e \"setTimeout(()=>{require('fs').writeFileSync('values-from-marker.txt','done')},1600)\""
            : "sleep 1.6; printf done > values-from-marker.txt";
        var quoted = script.Replace("'", "''", StringComparison.Ordinal);
        AppendProjectYaml(prepared.Path, $"\nverify:\n  baseUrl: {server.BaseUrl}\n  valuesFrom: '{quoted}'\n");
        using var state = OpenState(prepared);
        var lines = new List<string>();
        var isError = false;

        ServeTools.AppendVerifySliceExecution(state, BorrowId, true, lines, ref isError, TimeSpan.FromSeconds(1));
        Thread.Sleep(TimeSpan.FromMilliseconds(750));

        Assert.True(isError);
        Assert.Contains(lines, line => line.StartsWith("- probes: timed out after 1 seconds.", StringComparison.Ordinal));
        Assert.False(
            File.Exists(Path.Combine(prepared.Path, "values-from-marker.txt")),
            "The values command wrote its marker file after the timeout.");
    }

    /// <summary>A probe collection error fails the execution instead of reading as skipped probes.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ExecuteTrueReportsProbeCollectionErrorAsFailed()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendVerifyBaseUrl(prepared.Path, "http://127.0.0.1:1");
        using var state = OpenState(prepared);
        var otherId = state.Model.Records.First(candidate => !candidate.Id.StartsWith("use-case/", StringComparison.Ordinal)).Id;
        var lines = new List<string>();
        var isError = false;

        ServeTools.AppendVerifySliceExecution(state, otherId, true, lines, ref isError, TimeSpan.FromSeconds(5));

        Assert.True(isError);
        Assert.Contains(lines, line => line.StartsWith("- probes: failed (Unknown use case", StringComparison.Ordinal));
    }

    /// <summary>An invalid sync target of another stack neither reports as drift nor fails the slice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteTrueIgnoresInvalidSyncTargetOutsideOwnedPaths()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendProjectYaml(
            prepared.Path,
            "\nsync:\n- kind: use-case-messages\n  stack: svelte\n  path: apps/web/src/lib/litespec\n");
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.False(isError);
        Assert.Contains("- sync drift: none on owned paths.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("does not support stack", text, StringComparison.Ordinal);
    }

    /// <summary>An invalid sync target whose folder holds the slice reports as drift and fails the slice.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ExecuteTrueReportsInvalidSyncTargetOnOwnedPaths()
    {
        using var prepared = ModelFixture.Prepare("small");
        AppendProjectYaml(
            prepared.Path,
            "\nsync:\n- kind: use-case-messages\n  stack: dotnet\n  path: apps/api/src/Modules/Library.{Module}\n");
        using var state = OpenState(prepared);

        var (text, isError) = ServeTools.VerifySliceText(state, BorrowId, true);

        Assert.True(isError);
        Assert.Contains("- sync drift: Sync target 'use-case-messages' for stack 'dotnet' names no namespace.", text, StringComparison.Ordinal);
    }

    /// <summary>Owned paths need the module and aggregate of the slice: a same-named folder of another module or aggregate is not owned.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OwnedPathUsesModuleAndAggregateContext()
    {
        using var prepared = TestCli.Temp("owned-path");
        var ownedFolders = new List<string>
        {
            Path.GetDirectoryName(BorrowFile(prepared.Path))!,
            Path.Combine(prepared.Path, "apps", "api", "src", "Modules", "Library.Lending", "Application", "UseCases", "Loans", "BorrowCopy"),
        };

        Assert.True(IsOwned(prepared.Path, ownedFolders, ".litespec/behavior/modules/lending/aggregates/loans/use-cases/borrow-copy/borrow-copy.yaml", "Loans"));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/BorrowCopyCommandHandler.cs", "Loans"));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Application/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", "Loans"));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/web/src/Library.Lending/Application/BorrowCopy/Hooks.ts", null));
        Assert.True(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Module/BorrowCopy/BorrowCopyHandler.cs", null));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Other/Module/BorrowCopy/BorrowCopyHandler.cs", null));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Other/Application/Loans/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", "Loans"));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/api/src/Modules/Library.Lending/Application/Copies/BorrowCopy/Outputs/BorrowCopyCommandResult.generated.cs", "Loans"));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "docs/BorrowCopy/notes.txt", "Loans"));
        Assert.False(IsOwned(prepared.Path, ownedFolders, "apps/web/src/Library.Lending/Application/BorrowCopy/Hooks.ts", "Loans"));
    }

    /// <summary>Bounded capture keeps at most the stated characters and reports the cut, at and past the cap.</summary>
    /// <returns>The completed test.</returns>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public async Task BoundedCaptureStopsAtTheCharacterCap()
    {
        var exact = await ServeTools.ReadBoundedAsync(new MemoryStream(Encoding.UTF8.GetBytes("12345")), 5);
        var over = await ServeTools.ReadBoundedAsync(new MemoryStream(Encoding.UTF8.GetBytes("1234567890")), 5);
        var empty = await ServeTools.ReadBoundedAsync(new MemoryStream(), 5);

        Assert.Equal("12345", exact.Text);
        Assert.False(exact.Truncated);
        Assert.Equal("12345", over.Text);
        Assert.True(over.Truncated);
        Assert.Equal("", empty.Text);
        Assert.False(empty.Truncated);
    }

    /// <summary>The probe process command resolves to a program and prefix arguments that exist.</summary>
    /// <proves>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</proves>
    [Fact]
    public void ProbeProcessCommandResolvesAnExistingProgram()
    {
        var (fileName, prefix) = ServeTools.ProbeProcessCommand();

        Assert.False(string.IsNullOrWhiteSpace(fileName));
        Assert.All(prefix, argument => Assert.True(File.Exists(argument), $"Prefix argument '{argument}' does not exist."));
    }
}
