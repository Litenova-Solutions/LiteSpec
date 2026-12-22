using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves a phrase holding a sentence opener, a month, a currency code, an acronym pair or an outside-source name is no recurring phrase.</summary>
public sealed class TermPhraseExcludedTokenTests
{
    /// <summary>A phrase opening with a sentence opener or function word is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void SentenceOpenerPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            When Archive Annex opens the team reviews it.
            Otherwise Archive Annex stays closed.
            With Archive Annex open the queue moves.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'When Archive Annex'", result.Output);
        Assert.DoesNotContain("'Otherwise Archive Annex'", result.Output);
        Assert.DoesNotContain("'With Archive Annex'", result.Output);
    }

    /// <summary>A phrase holding a month name is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void MonthPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The team reviews Archive January Review each quarter.
            The team reviews January Archive Review each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Archive January Review'", result.Output);
        Assert.DoesNotContain("'January Archive Review'", result.Output);
    }

    /// <summary>A phrase holding a currency code is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CurrencyPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The team reviews Archive EUR Review each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Archive EUR Review'", result.Output);
    }

    /// <summary>A phrase holding two all-caps acronyms is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void AcronymPairPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The team reviews US AI Review each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'US AI Review'", result.Output);
    }

    /// <summary>A phrase holding one all-caps acronym names an outside standard, law or code, so it is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void SingleAcronymPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The desk checks Lowest WCAG Contrast each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Lowest WCAG Contrast'", result.Output);
    }

    /// <summary>Research, constraints and decisions quote outside sources by name, so a phrase they repeat is no product term.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void OutsideSourcePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        const string Text = """
            # Record

            The library follows the Public Lending Charter for every loan.
            """;
        TestRecords.Explain(fixture.Path, ".litespec/intent/research/loan-period-benchmarks/loan-period-benchmarks.md", Text);
        TestRecords.Explain(fixture.Path, ".litespec/intent/constraints/library-privacy-law/library-privacy-law.md", Text);
        TestRecords.Explain(fixture.Path, ".litespec/intent/decisions/0001-loan-period/0001-loan-period.md", Text);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Public Lending Charter'", result.Output);
    }
}
