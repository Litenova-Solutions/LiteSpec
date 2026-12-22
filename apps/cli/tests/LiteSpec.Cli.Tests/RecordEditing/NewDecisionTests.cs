using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.RecordEditing;

/// <summary>Tests for <c>litespec record new decision</c> and its number allocation.</summary>
public sealed class NewDecisionTests
{
    /// <summary>Record new decision numbers the first decision 1 in an empty consumer.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "record new decision numbers the first decision 1 in an empty consumer")]
    public void NewDecisionNumbersTheFirstDecisionOne()
    {
        using var consumer = TestCli.Temp("new-decision");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var result = TestCli.Run(
            "record", "new", "decision", "receipt-threshold", "--root", consumer.Path);

        Assert.Equal(0, result.Status);

        var page = Path.Combine(
            consumer.Path, ".litespec", "intent", "decisions", "0001-receipt-threshold", "0001-receipt-threshold.yaml");

        Assert.True(File.Exists(page), $"Expected the decision page at '{page}'.");
        Assert.Contains("decision/0001-receipt-threshold", File.ReadAllText(page));
        Assert.True(
            File.Exists(Path.ChangeExtension(page, ".md")),
            $"Expected the explanation file beside '{page}'.");
    }

    /// <summary>Record new decision writes a product decision with no kind.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "record new decision writes a product decision with no kind")]
    public void NewDecisionWritesAProductDecisionWithNoKind()
    {
        using var consumer = TestCli.Temp("new-decision");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var result = TestCli.Run(
            "record", "new", "decision", "receipt-threshold", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain(
            "kind:",
            File.ReadAllText(Path.Combine(
                consumer.Path, ".litespec", "intent", "decisions", "0001-receipt-threshold", "0001-receipt-threshold.yaml")),
            StringComparison.Ordinal);
    }

    /// <summary>Record new decision takes the next free number after the decisions in use.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "record new decision takes the next free number after the decisions in use")]
    public void NewDecisionTakesTheNextFreeNumber()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run(
            "record", "new", "decision", "hold-notices", "--root", fixture.Path);

        Assert.Equal(0, result.Status);

        var page = Path.Combine(
            fixture.Path, ".litespec", "intent", "decisions", "0002-hold-notices", "0002-hold-notices.yaml");

        Assert.True(File.Exists(page), $"Expected the decision page at '{page}'.");
        Assert.Contains("decision/0002-hold-notices", File.ReadAllText(page));
    }

    /// <summary>Record new decision allocates from one sequence across product and technical decisions.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "record new decision allocates from one sequence across product and technical decisions")]
    public void NewDecisionAllocatesAcrossBothDecisionHomes()
    {
        using var fixture = ModelFixture.Prepare("small");
        TestRecords.Write(fixture.Path, ".litespec/implementation/decisions/0002-notify-hold-ready.yaml", """
            {
              "type": "decision",
              "id": "decision/0002-notify-hold-ready",
              "title": "Notify hold ready"
            }
            """);

        var result = TestCli.Run(
            "record", "new", "decision", "hold-notices", "--root", fixture.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "decision/0003-hold-notices",
            File.ReadAllText(Path.Combine(
                fixture.Path, ".litespec", "intent", "decisions", "0003-hold-notices", "0003-hold-notices.yaml")));
    }

    /// <summary>Record new decision refuses a name that already carries a number.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "record new decision refuses a name that already carries a number")]
    public void NewDecisionRefusesANameWithANumber()
    {
        using var fixture = ModelFixture.Prepare("small");

        var result = TestCli.Run(
            "record", "new", "decision", "0005-hold-notices", "--root", fixture.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("takes a name without a number", result.Output);
        Assert.False(File.Exists(Path.Combine(
            fixture.Path, ".litespec", "intent", "decisions", "0005-hold-notices", "0005-hold-notices.yaml")));
    }

    public static TheoryData<string> RejectedNames() => new()
    {
        { "Bad_Name" },
        { "123" },
        { "a-b-c-d-e-f" },
    };

    /// <summary>Record new decision refuses an invalid name and writes nothing.</summary>
    /// <param name="name">One rejected decision name from the theory data.</param>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Theory(DisplayName = "record new decision refuses an invalid name and writes nothing")]
    [MemberData(nameof(RejectedNames))]
    public void NewDecisionRefusesAnInvalidName(string name)
    {
        using var fixture = ModelFixture.Prepare("small");
        var decisions = Path.Combine(fixture.Path, ".litespec", "intent", "decisions");
        var before = Directory.Exists(decisions)
            ? Directory.GetFiles(decisions).Order(StringComparer.Ordinal).ToArray()
            : [];

        var result = TestCli.Run(
            "record", "new", "decision", name, "--root", fixture.Path);

        Assert.Equal(2, result.Status);
        var after = Directory.Exists(decisions)
            ? Directory.GetFiles(decisions).Order(StringComparer.Ordinal).ToArray()
            : [];
        Assert.Equal(before, after);
    }

    /// <summary>Record new help documents the decision form.</summary>
    /// <proves>litespec/core/model#scaffold-pages-and-reserve-identifiers</proves>
    [Fact(DisplayName = "record new help documents the decision form")]
    public void HelpDocumentsDecisionForm()
    {
        var result = TestCli.Run("record", "new", "--help");

        Assert.Equal(0, result.Status);
        Assert.Contains("new decision <name>", result.Stdout);
    }

    /// <summary>Record new decision prints the provisions matching the name's words before it writes.</summary>
    /// <proves>litespec/core/agent#search-the-provisions-before-recording-a-decision</proves>
    [Fact(DisplayName = "record new decision prints the provisions matching the name's words before it writes")]
    public void NewDecisionPrintsMatchingProvisionsBeforeWriting()
    {
        using var consumer = TestCli.Temp("new-decision");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var result = TestCli.Run(
            "record", "new", "decision", "render-receipts", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("Provisions matching 'render-receipts':", result.Stdout, StringComparison.Ordinal);
        Assert.Contains(
            "- litespec/packs/svelte/rendering#show-route-failure-on-the-error-surface:",
            result.Stdout,
            StringComparison.Ordinal);
        Assert.True(
            result.Stdout.IndexOf("Provisions matching", StringComparison.Ordinal)
                < result.Stdout.IndexOf("Wrote ", StringComparison.Ordinal),
            "Expected the matching provisions to print before the written files.");
        Assert.True(File.Exists(Path.Combine(
            consumer.Path, ".litespec", "intent", "decisions", "0001-render-receipts", "0001-render-receipts.yaml")));
    }

    /// <summary>Record new decision prints nothing when no provision statement matches the name.</summary>
    /// <proves>litespec/core/agent#search-the-provisions-before-recording-a-decision</proves>
    [Fact(DisplayName = "record new decision prints nothing when no provision statement matches the name")]
    public void NewDecisionPrintsNothingWhenNoProvisionMatches()
    {
        using var consumer = TestCli.Temp("new-decision");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var result = TestCli.Run(
            "record", "new", "decision", "wombat-quokka-quarry", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Provisions matching", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(
            consumer.Path, ".litespec", "intent", "decisions", "0001-wombat-quokka-quarry", "0001-wombat-quokka-quarry.yaml")));
    }

    /// <summary>Record new decision matches a plural name word against the singular in a statement.</summary>
    /// <proves>litespec/core/agent#search-the-provisions-before-recording-a-decision</proves>
    [Fact(DisplayName = "record new decision matches a plural name word against the singular in a statement")]
    public void NewDecisionMatchesPluralNameWordsAgainstSingularStatements()
    {
        using var consumer = TestCli.Temp("new-decision");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var result = TestCli.Run(
            "record", "new", "decision", "wombat-commands", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains(
            "- litespec/core/audit#audit-only-selected-commands:",
            result.Stdout,
            StringComparison.Ordinal);
    }

    /// <summary>Record new decision skips name words shorter than three letters when matching provisions.</summary>
    /// <proves>litespec/core/agent#search-the-provisions-before-recording-a-decision</proves>
    [Fact(DisplayName = "record new decision skips name words shorter than three letters when matching provisions")]
    public void NewDecisionSkipsShortNameWordsWhenMatching()
    {
        using var consumer = TestCli.Temp("new-decision");
        File.WriteAllText(Path.Combine(consumer.Path, ".litespec/project.yaml"), "{}");

        var result = TestCli.Run(
            "record", "new", "decision", "up-it", "--root", consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Provisions matching", result.Stdout, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(
            consumer.Path, ".litespec", "intent", "decisions", "0001-up-it", "0001-up-it.yaml")));
    }
}
