using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the term-missing phrase extraction skips sentence breaks, codes, paths, tables, section names, openers, months, currency codes, acronym pairs, cast names and wireframes against the large fixture.</summary>
public sealed class TermPhraseTests
{
    /// <summary>A phrase spanning a sentence stop, a colon or a semicolon is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void SentenceBreakPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
            # Record

            Mara visited Berlin. The archive opens late.
            The rate includes VAT. The receipt shows it.
            The fee is 25 EUR. VAT applies to every receipt.
            filed In January. Sanne approved the refund.
            The ledger closed in January. The audit starts soon.
            Arrivals peak in November. This strains the desk.
            They flew past the US. AI tools tracked the bags.
            Note: The archive opens late.
            Paris; The desk reopens soon.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Berlin The'", result.Output);
        Assert.DoesNotContain("'VAT The'", result.Output);
        Assert.DoesNotContain("'EUR VAT'", result.Output);
        Assert.DoesNotContain("'In January Sanne'", result.Output);
        Assert.DoesNotContain("'January The'", result.Output);
        Assert.DoesNotContain("'November This'", result.Output);
        Assert.DoesNotContain("'US AI'", result.Output);
        Assert.DoesNotContain("'Note The'", result.Output);
        Assert.DoesNotContain("'Paris The'", result.Output);
    }

    /// <summary>A phrase spanning a line break inside a record field is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void LineBreakPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");

        foreach (var name in new[] { "courier-one", "courier-two", "courier-three" })
        {
            TestRecords.Write(
                fixture.Path,
                $".litespec/intent/actors/{name}.yaml",
                $$"""
                {
                  "type": "actor",
                  "id": "actor/{{name}}",
                  "title": "Courier {{name}}",
                  "summary": "Mara visited Berlin\nThe archive opens late.",
                  "kind": "person",
                  "belongsToTeam": false,
                  "holds": ["role/librarian"]
                }
                """);
        }

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Berlin The'", result.Output);
    }

    /// <summary>A duration code split into letters is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void DurationCodeIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
            # Record

            The retry waits PT5S between tries and holds state PT5M, with retention P7Y for reports and P1D for drafts.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'PT S'", result.Output);
        Assert.DoesNotContain("'PT M'", result.Output);
        Assert.DoesNotContain("'P Y'", result.Output);
        Assert.DoesNotContain("'P D'", result.Output);
    }

    /// <summary>A time zone name split at its slash is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void TimeZoneNameIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
            # Record

            The window opens at nine Europe/Amsterdam time.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Europe Amsterdam'", result.Output);
    }

    /// <summary>A Markdown table header row is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void TableHeaderRowIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
            # Record

            | Option | Gives | Costs |
            | --- | --- | --- |
            | Card | Entry | Nothing |
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Option Gives Costs'", result.Output);
    }

    /// <summary>An explanation section name in prose is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void SectionNameIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
            # Record

            The team logs Open Questions each week.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Open Questions'", result.Output);
    }

    /// <summary>A phrase opening with a sentence opener or function word is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void SentenceOpenerPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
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
        ExplainShared(fixture.Path, """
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
        ExplainShared(fixture.Path, """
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
        ExplainShared(fixture.Path, """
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
        ExplainShared(fixture.Path, """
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

    /// <summary>The same phrase repeated in product records is still reported at review level, so the narrowing keeps the check.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void ProductRecordPhraseIsStillReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        WritePhraseActors(fixture.Path, "charter", "The library follows the Public Lending Charter for every loan.");

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.Contains("'Public Lending Charter'", result.Output);
    }

    /// <summary>A phrase holding a code-formatted name in the cast explanation is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CastExplanationCodeNamePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        WriteCast(fixture.Path, FixtureCast, "The team uses `Marina` for expenses.\n");
        ExplainShared(fixture.Path, """
            # Record

            The team reviews Marina Archive Review each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Marina Archive Review'", result.Output);
    }

    /// <summary>A phrase holding the name of a cast person is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CastPersonNamePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        WriteCast(fixture.Path, """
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
        ExplainShared(fixture.Path, """
            # Record

            The team reviews Marina Archive Review each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Marina Archive Review'", result.Output);
    }

    /// <summary>A phrase holding a two-word cast party name inside a longer phrase is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void CastPartyNameInsideLongerPhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        WriteCast(fixture.Path, """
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
        ExplainShared(fixture.Path, """
            # Record

            The team reviews Harbor Pine Archive each quarter.
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Harbor Pine Archive'", result.Output);
    }

    /// <summary>A phrase inside a wireframe block is no recurring phrase.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void WireframePhraseIsNotReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        ExplainShared(fixture.Path, """
            # Record

            ```wireframe
            page
              header
                heading "Archive Annex"
            ```
            """);

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.DoesNotContain("'Archive Annex'", result.Output);
    }

    /// <summary>A real repeated multi-word term with no glossary entry is still reported at review level.</summary>
    /// <proves>litespec/core/intent#define-each-recurring-capitalized-phrase</proves>
    [Fact]
    public void RepeatedTermIsStillReported()
    {
        using var fixture = ModelFixture.Prepare("large");
        WritePhraseActors(fixture.Path, "annex", "The team reviews Archive Annex each quarter.");

        var result = TestCli.Run("model", "review", "--root", fixture.Path, "--format", "json");

        Assert.Contains("term-missing", result.Output);
        Assert.Contains("'Archive Annex'", result.Output);
    }

    /// <summary>Writes three actor records carrying the same summary sentence, so the phrase it names counts as repeated product vocabulary.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="stem">The actor name stem keeping the three records distinct.</param>
    /// <param name="sentence">The summary sentence each record carries.</param>
    static void WritePhraseActors(string root, string stem, string sentence)
    {
        foreach (var name in new[] { $"{stem}-one", $"{stem}-two", $"{stem}-three" })
        {
            TestRecords.Write(
                root,
                $".litespec/intent/actors/{name}.yaml",
                $$"""
                {
                  "type": "actor",
                  "id": "actor/{{name}}",
                  "title": "Assistant {{name}}",
                  "summary": "{{sentence}}",
                  "kind": "person",
                  "belongsToTeam": false,
                  "holds": ["role/librarian"]
                }
                """);
        }
    }

    /// <summary>Writes the same explanation body to the three shared records.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="markdown">The explanation Markdown.</param>
    static void ExplainShared(string root, string markdown)
    {
        TestRecords.Explain(root, ".litespec/intent/actors/librarian/librarian.md", markdown);
        TestRecords.Explain(root, ".litespec/intent/actors/reader/reader.md", markdown);
        TestRecords.Explain(root, ".litespec/intent/problems/overdue-loans-pile-up/overdue-loans-pile-up.md", markdown);
    }

    /// <summary>A cast with no entries, which the cast explanation tests use.</summary>
    const string FixtureCast = """
        type: cast
        id: cast/fixture
        title: Fixture Cast
        """;

    /// <summary>Writes the cast record the term check reads for cast names, and its explanation when one is given.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="yaml">The cast record YAML.</param>
    /// <param name="explanation">The cast explanation Markdown, or null for none.</param>
    static void WriteCast(string root, string yaml, string? explanation = null)
    {
        var path = Path.Combine(root, ".litespec", "cast.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, yaml);

        if (explanation is not null)
        {
            File.WriteAllText(Path.ChangeExtension(path, ".md"), explanation);
        }
    }
}
