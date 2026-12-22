using LiteSpec.Cli.Tests.Support;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Verify.Probes;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Verify.Adversarial;
using LiteSpec.Cli.Verify.Probes;

namespace LiteSpec.Cli.Tests.Verify.Adversarial;

/// <summary>Proves the adversarial command parses its options and guards its run.</summary>
public sealed class AdversarialCommandTests
{
    /// <summary>--help prints the usage text and exits 0.</summary>
    [Fact]
    public void HelpPrintsUsage()
    {
        var result = TestCli.Run(["verify", "--adversarial", "--help"]);
        var status = result.Status;
        var output = result.Stdout;

        Assert.Equal(0, status);
        Assert.Contains("adversarial", output, StringComparison.Ordinal);
    }

    /// <summary>An unknown option is a usage error.</summary>
    [Fact]
    public void UnknownOptionIsAUsageError()
    {
        var result = TestCli.Run(["verify", "--adversarial", "--bogus"]);
        var status = result.Status;
        var output = result.Stdout;

        Assert.Equal(2, status);
    }

    /// <summary>An unknown use case is a usage error reported before anything is sent.</summary>
    [Fact]
    public void UnknownUseCaseIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.adversarial-unknown-use-case", null, "GET", "/api/loans", null, 200);

        var hits = 0;
        using var server = TestProbeServer.Start((request, body) => { hits++; return (200, """{"state":"lent"}"""); });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl, "use-case/lending.unknown");

        Assert.Equal(2, result.Status);
        Assert.Equal(0, hits);
    }

    /// <summary>A probe naming no cast person is a usage error reported before anything is sent.</summary>
    [Fact]
    public void UnknownCastPersonIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.adversarial-unknown-person", "person/unknown", "GET", "/api/loans", null, 200);

        var hits = 0;
        using var server = TestProbeServer.Start((request, body) => { hits++; return (200, """{"state":"lent"}"""); });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(2, result.Status);
        Assert.Equal(0, hits);
        Assert.Contains("person/unknown", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>Collecting 0 adversarial cases exits 1 by default and passes with --allow-empty.</summary>
    [Fact]
    public void ZeroProbesExitsOneUnlessAllowEmpty()
    {
        using var temp = ModelFixture.Prepare("small");

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var none = TestCli.Run(["verify", "--adversarial", "--root", temp.Path, "--base-url", server.BaseUrl]);

        Assert.Equal(1, none.Status);
        Assert.Contains("0 probes", none.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);

        var allowed = TestCli.Run(["verify", "--adversarial", "--root", temp.Path, "--base-url", server.BaseUrl, "--allow-empty"]);

        Assert.Equal(0, allowed.Status);
        Assert.Empty(server.Paths);
    }

    /// <summary>No base address is a usage error reported before anything is sent.</summary>
    [Fact]
    public void MissingBaseAddressIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.adversarial-no-base-url", null, "GET", "/api/loans", null, 200);

        var result = TestCli.Run(["verify", "--adversarial", "--root", temp.Path]);
        var status = result.Status;
        var output = result.Stdout;

        Assert.Equal(2, status);
    }

    /// <summary>A values command that fails reports one unreachable finding naming verify.valuesFrom and sends nothing.</summary>
    [Fact]
    public void FailingValuesCommandReportsUnreachableWithoutSending()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.exit(3)"));
        AdversarialFixture.AddProbe(temp.Path, "borrow-copy", "scenario/borrow-copy.adversarial-values-failure", "person/ava", "GET", "/api/loans", null, 200);

        using var server = TestProbeServer.Start((request, body) => (200, """{"state":"lent"}"""));
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(1, result.Status);
        Assert.Equal(1, CountOccurrences(result.Stdout, "[probe-unreachable]"));
        Assert.Contains("verify.valuesFrom", result.Stdout, StringComparison.Ordinal);
        Assert.DoesNotContain("could not sign", result.Stdout, StringComparison.Ordinal);
        Assert.Empty(server.Paths);
        Assert.Equal(["probe-unreachable"], AdversarialFixture.ReportCodes(temp.Path));
    }

    /// <summary>An unknown cast person on a probe step is a usage error reported before anything is sent.</summary>
    [Fact]
    public void MultiStepProbeWithUnknownStepPersonIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddScenario(temp.Path, """
            - id: scenario/borrow-copy.adversarial-unknown-step-person
              title: Added Multi Step Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ava
                steps:
                - request:
                    method: GET
                    path: /api/loans
                  expect:
                    status: 200
                - as: person/ghost
                  request:
                    method: GET
                    path: /api/loans
                  expect:
                    status: 200
            """);

        var hits = 0;
        using var server = TestProbeServer.Start((request, body) => { hits++; return (200, """{"state":"lent"}"""); });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(2, result.Status);
        Assert.Equal(0, hits);
        Assert.Contains("person/ghost", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>An unknown cast person declared at probe level beside steps that override it is a usage error reported before anything is sent.</summary>
    [Fact]
    public void MultiStepProbeWithUnknownProbeLevelPersonIsAUsageError()
    {
        using var temp = ModelFixture.Prepare("small");
        AdversarialFixture.AddCast(temp.Path);
        AddScenario(temp.Path, """
            - id: scenario/borrow-copy.adversarial-unknown-probe-person
              title: Added Multi Step Probe
              given: A reader holds a copy.
              when: The reader borrows the copy.
              then: The copy is lent.
              result: result/borrow-copy.borrowed
              probe:
                as: person/ghost-probe
                steps:
                - as: person/ava
                  request:
                    method: GET
                    path: /api/loans
                  expect:
                    status: 200
                - as: person/ava
                  request:
                    method: GET
                    path: /api/loans
                  expect:
                    status: 200
            """);

        var hits = 0;
        using var server = TestProbeServer.Start((request, body) => { hits++; return (200, """{"state":"lent"}"""); });
        var result = AdversarialFixture.RunAdversarial(temp.Path, server.BaseUrl);

        Assert.Equal(2, result.Status);
        Assert.Equal(0, hits);
        Assert.Contains("person/ghost-probe", result.Stderr, StringComparison.Ordinal);
    }

    /// <summary>One configuration resolves its values independently per base address.</summary>
    [Fact]
    public void ValuesResolvePerBaseAddress()
    {
        using var temp = ModelFixture.Prepare("small");
        AddValuesBlock(temp.Path, "    loan: l1", ValuesCommand("process.stdout.write(JSON.stringify({port: new URL(process.env.LITESPEC_BASE_URL).port}))"));
        var config = ConsumerConfig.Load(temp.Path);

        var first = VerifyValues.Of(config, "http://127.0.0.1:1111");
        var second = VerifyValues.Of(config, "http://127.0.0.1:2222");
        var firstAgain = VerifyValues.Of(config, "http://127.0.0.1:1111");

        Assert.Equal("1111", first["port"]);
        Assert.Equal("2222", second["port"]);
        Assert.Equal("1111", firstAgain["port"]);
    }

    /// <summary>Counts the occurrences of one value in a text.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="value">The value to count.</param>
    /// <returns>The occurrence count.</returns>
    static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        int found;

        while ((found = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index = found + value.Length;
        }

        return count;
    }

    /// <summary>Adds one scenario entry to the borrow-copy use case.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="entry">The scenario entry lines.</param>
    static void AddScenario(string root, string entry)
    {
        var page = AdversarialFixture.UseCaseFile(root, "borrow-copy");
        var existing = File.ReadAllText(page);
        var hasScenarios = existing.Contains("\nscenarios:", StringComparison.Ordinal)
            || existing.StartsWith("scenarios:", StringComparison.Ordinal);
        var prefix = hasScenarios ? Environment.NewLine : $"{Environment.NewLine}scenarios:{Environment.NewLine}";
        File.AppendAllText(page, prefix + entry + Environment.NewLine);
    }

    /// <summary>Adds the verify block with fixed values and a values command.</summary>
    /// <param name="root">The fixture root.</param>
    /// <param name="values">The fixed value lines, indented under values.</param>
    /// <param name="command">The values command.</param>
    static void AddValuesBlock(string root, string values, string command)
    {
        var project = Path.Combine(root, ".litespec", "project.yaml");
        var quoted = command.Replace("'", "''", StringComparison.Ordinal);
        File.AppendAllText(project, $"{Environment.NewLine}verify:{Environment.NewLine}  values:{Environment.NewLine}{values}{Environment.NewLine}  valuesFrom: '{quoted}'{Environment.NewLine}");
    }

    /// <summary>A node command line that runs the script, quoted for both the Windows shell and sh.</summary>
    /// <param name="script">The JavaScript to run.</param>
    /// <returns>The command line.</returns>
    static string ValuesCommand(string script) => $"node -e \"{script}\"";
}
