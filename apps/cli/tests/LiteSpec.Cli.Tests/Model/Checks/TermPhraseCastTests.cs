using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves phrases holding cast names or sitting in a wireframe are no recurring phrase, while phrases in product records are still reported.</summary>
public sealed class TermPhraseCastTests
{
    /// <summary>The same phrase repeated in product records is still reported at review level, so the narrowing keeps the check.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void ProductRecordPhraseIsStillReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.WritePhraseActors(fixture.Path, "charter", "The library follows the Public Lending Charter for every loan.");

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.Contains("'Public Lending Charter'", result.Output);
    }

    /// <summary>A phrase holding a code-formatted name in the cast explanation is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CastExplanationCodeNamePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.WriteCast(fixture.Path, TermPhraseSupport.FixtureCast, "The team uses `Marina` for expenses.\n");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The team reviews Marina Archive Review each quarter.
            """);

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Marina Archive Review'", result.Output);
    }

    /// <summary>A phrase holding the name of a cast person is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CastPersonNamePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.WriteCast(fixture.Path, """
            type: cast
            id: cast/fixture
            title: Fixture Cast
            people:
            - type: person
              id: person/marina
              name: Marina
              actor: actor/librarian
              does: Files expenses.
            """);
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The team reviews Marina Archive Review each quarter.
            """);

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Marina Archive Review'", result.Output);
    }

    /// <summary>A phrase holding a two-word cast party name inside a longer phrase is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CastPartyNameInsideLongerPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.WriteCast(fixture.Path, """
            type: cast
            id: cast/fixture
            title: Fixture Cast
            parties:
            - type: party
              id: party/harbor-pine
              name: Harbor Pine
              uses: product
              description: A small consultancy.
            """);
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            The team reviews Harbor Pine Archive each quarter.
            """);

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Harbor Pine Archive'", result.Output);
    }

    /// <summary>A phrase inside a wireframe block is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void WireframePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.ExplainShared(fixture.Path, """
            # Record

            ```wireframe
            page
              header
                heading "Archive Annex"
            ```
            """);

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Archive Annex'", result.Output);
    }

    /// <summary>A real repeated multi-word term with no glossary entry is still reported at review level.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void RepeatedTermIsStillReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        TermPhraseSupport.WritePhraseActors(fixture.Path, "annex", "The team reviews Archive Annex each quarter.");

        var result = TestCli.Run("check", "--review", "--root", fixture.Path, "--format", "json");

        Assert.Contains("term-missing", result.Output);
        Assert.Contains("'Archive Annex'", result.Output);
    }
}
