using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Verify.Full;

/// <summary>Proves full verification argument parsing: help text, usage errors, and format handling before any stage runs.</summary>
/// <proves>litespec/core/release#report-verification-exactly</proves>
public sealed class FullVerifyUsageTests
{
    /// <summary>--help prints the usage text and exits 0, under both spellings of the command.</summary>
    [Fact]
    public void HelpPrintsUsage()
    {
        var dashed = TestCli.Run(["verify", "--full", "--help"]);
        Assert.Equal(0, dashed.Status);
        Assert.Contains("verify --full", dashed.Stdout, StringComparison.Ordinal);

        var named = TestCli.Run(["verify", "full", "--help"]);
        Assert.Equal(0, named.Status);
        Assert.Contains("verify --full", named.Stdout, StringComparison.Ordinal);
    }

    /// <summary>An unknown option is a usage error.</summary>
    [Fact]
    public void UnknownOptionIsAUsageError()
    {
        var result = TestCli.Run(["verify", "--full", "--bogus"]);
        Assert.Equal(2, result.Status);
    }

    /// <summary>A concurrency that is not a positive number is a usage error.</summary>
    [Fact]
    public void InvalidConcurrencyIsAUsageError()
    {
        using var temp = TestCli.Temp("full-cases");

        Assert.Equal(2, FullVerifyCommandTests.RunFull(temp.Path, "--concurrency", "abc").Status);
        Assert.Equal(2, FullVerifyCommandTests.RunFull(temp.Path, "--concurrency", "0").Status);
        Assert.Equal(2, FullVerifyCommandTests.RunFull(temp.Path, "--concurrency", "-1").Status);
    }

    /// <summary>A format other than json or text is a usage error.</summary>
    [Fact]
    public void UnknownFormatIsAUsageError()
    {
        using var temp = TestCli.Temp("full-cases");
        Assert.Equal(2, FullVerifyCommandTests.RunFull(temp.Path, "--format", "yaml").Status);
    }

    /// <summary>--help beside an invalid format is a usage error, not a help exit.</summary>
    [Fact]
    public void HelpWithInvalidFormatIsAUsageError()
    {
        var result = TestCli.Run(["verify", "--full", "--help", "--format", "yaml"]);

        Assert.Equal(2, result.Status);
        Assert.Contains("Unknown format 'yaml'", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>--help beside a valid format still prints the usage text and exits 0.</summary>
    [Fact]
    public void HelpWithValidFormatPrintsUsage()
    {
        var result = TestCli.Run(["verify", "--full", "--help", "--format", "json"]);

        Assert.Equal(0, result.Status);
        Assert.Contains("verify --full", result.Stdout, StringComparison.Ordinal);
    }

    /// <summary>Under --format json a usage error prints one JSON error object on standard output, with no text usage.</summary>
    [Fact]
    public void UsageErrorUnderJsonFormatIsAJsonErrorObject()
    {
        using var temp = ModelFixture.Prepare("small");

        var unknown = FullVerifyCommandTests.RunFull(temp.Path, "--format", "json", "--bogus");
        Assert.Equal(2, unknown.Status);
        var unknownError = JsonNode.Parse(unknown.Stdout)!.AsObject();
        Assert.Contains("--bogus", unknownError["error"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.DoesNotContain("Usage:", unknown.Stdout, StringComparison.Ordinal);

        var address = FullVerifyCommandTests.RunFull(temp.Path, "--format", "json", "--base-url", "not-a-url");
        Assert.Equal(2, address.Status);
        var addressError = JsonNode.Parse(address.Stdout)!.AsObject();
        Assert.Contains("Base address 'not-a-url'", addressError["error"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.False(File.Exists(FullVerifyCommandTests.ReportPath(temp.Path)));
    }

    /// <summary>A base address that is no HTTP address is a usage error and writes no report.</summary>
    [Fact]
    public void InvalidBaseAddressIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        var result = FullVerifyCommandTests.RunFull(temp.Path, "--base-url", "not-a-url");

        Assert.Equal(2, result.Status);
        Assert.False(File.Exists(FullVerifyCommandTests.ReportPath(temp.Path)));
    }

    /// <summary>A root with no project file is a usage error.</summary>
    [Fact]
    public void MissingProjectIsAUsageError()
    {
        using var temp = TestCli.Temp("full-cases");
        Assert.Equal(2, FullVerifyCommandTests.RunFull(temp.Path).Status);
    }
}
