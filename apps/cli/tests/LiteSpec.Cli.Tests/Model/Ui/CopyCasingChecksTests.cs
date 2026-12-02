using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Ui;

/// <summary>Tests for <see cref="CopyCasingChecks"/> and <see cref="CopyCasing"/> via <see cref="UiValidator.Validate"/>.</summary>
public sealed class CopyCasingChecksTests
{
    /// <summary>Title-case labels in English pass.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "title-case labels in English pass")]
    public void TitleCaseLabelsPass()
    {
        Assert.True(CopyCasing.Fits("Save Changes", "title-case", "en", [], out var first));
        Assert.Null(first);
        Assert.True(CopyCasing.Fits("Loan List", "title-case", "en", [], out _));
    }

    /// <summary>Title-case lets an English minor word stay lower or be capitalized as a phrasal-verb particle, and reports a lower-case other word.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "title-case keeps an English minor word lower")]
    public void TitleCaseKeepsEnglishMinorWordLower()
    {
        Assert.True(CopyCasing.Fits("Loan and Advance", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("Sign In Again", "title-case", "en", [], out _));
        Assert.False(CopyCasing.Fits("Loan and advance", "title-case", "en", [], out var offending));
        Assert.Equal("advance", offending);
    }

    /// <summary>Title-case misfit reports the offending word.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "title-case misfit reports the offending word")]
    public void TitleCaseMisfitReportsOffendingWord()
    {
        Assert.False(CopyCasing.Fits("Save changes", "title-case", "en", [], out var offending));
        Assert.Equal("changes", offending);
    }

    /// <summary>Sentence-case capitalizes only the first word.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "sentence-case capitalizes only the first word")]
    public void SentenceCaseCapitalizesOnlyFirstWord()
    {
        Assert.True(CopyCasing.Fits("Save changes", "sentence-case", "en", [], out _));
        Assert.False(CopyCasing.Fits("Save Changes", "sentence-case", "en", [], out var offending));
        Assert.Equal("Changes", offending);
    }

    /// <summary>Title-case in Dutch lets a Dutch minor word stay lower and reports a lower-case other word.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "title-case keeps a Dutch minor word lower")]
    public void TitleCaseKeepsDutchMinorWordLower()
    {
        Assert.True(CopyCasing.Fits("Lening en Voorschot", "title-case", "nl", [], out _));
        Assert.False(CopyCasing.Fits("Lening en voorschot", "title-case", "nl", [], out var offending));
        Assert.Equal("voorschot", offending);
    }

    /// <summary>A hyphenated word fits title-case when its first part is capitalized or an acronym, whatever the case of the parts after it.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "title-case judges a hyphenated word by its first part")]
    public void TitleCaseJudgesHyphenatedWordByFirstPart()
    {
        Assert.True(CopyCasing.Fits("Check-In Desk", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("Check-in Desk", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("QR-code Lezen", "title-case", "nl", [], out _));
        Assert.False(CopyCasing.Fits("Late check-in", "title-case", "en", [], out var offending));
        Assert.Equal("check-in", offending);
    }

    /// <summary>A word after a skipped opening acronym keeps its place, so a minor word there is not read as the first word.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "a skipped acronym keeps the place of the words after it")]
    public void SkippedAcronymKeepsWordPlaces()
    {
        Assert.True(CopyCasing.Fits("ISBN and Title Search", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("ISBN- en Titelzoeker", "title-case", "nl", [], out _));
        Assert.True(CopyCasing.Fits("ISBN lookup", "sentence-case", "en", [], out _));
        Assert.False(CopyCasing.Fits("ISBN Lookup", "sentence-case", "en", [], out var offending));
        Assert.Equal("Lookup", offending);
    }

    /// <summary>A mixed-case acronym is kept as stated.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "a stated acronym is kept as stated")]
    public void StatedAcronymIsKept()
    {
        Assert.False(CopyCasing.Fits("Import OpenAPI File", "title-case", "en", [], out var offending));
        Assert.Equal("OpenAPI", offending);
        Assert.True(CopyCasing.Fits("Import OpenAPI File", "title-case", "en", ["OpenAPI"], out _));
    }

    /// <summary>Sentences, long strings, comma phrases, numbers and placeholders are skipped.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "sentences and non-labels are skipped")]
    public void NonLabelsAreSkipped()
    {
        Assert.True(CopyCasing.Fits(string.Empty, "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("Save your changes now.", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("Save, changes", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("12345", "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits(new string('L', 51), "title-case", "en", [], out _));
        Assert.True(CopyCasing.Fits("{count} Items", "title-case", "en", [], out _));
    }

    /// <summary>Casing none fits every value.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "casing none fits every value")]
    public void NoneCasingFitsEveryValue()
    {
        Assert.True(CopyCasing.Fits("save CHANGES now", "none", "en", [], out _));
    }

    /// <summary>Matching title-case dictionaries pass the validator.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "matching title-case dictionaries pass")]
    public void MatchingTitleCaseDictionariesPass()
    {
        using var root = CreateCopyFrontend(["en"], "title-case", null, null, null, null, """
            export const words = {
              button: {
                save: "Save Changes",
              },
              title: {
                home: "Loan List",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "copy-casing-invalid");
    }

    /// <summary>A title-case misfit in a dictionary reports copy-casing-invalid with the key and word.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "title-case misfit reports copy-casing-invalid")]
    public void TitleCaseMisfitReportsFinding()
    {
        using var root = CreateCopyFrontend(["en"], "title-case", null, null, null, null, """
            export const words = {
              button: {
                save: "Save changes",
              },
              title: {
                home: "Loan List",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "copy-casing-invalid");
        Assert.Contains("button.save", finding.Message, StringComparison.Ordinal);
        Assert.Contains("changes", finding.Message, StringComparison.Ordinal);
        Assert.Equal(3, finding.Line);
    }

    /// <summary>Sentence-case dictionaries pass and misfits report.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "sentence-case misfit reports copy-casing-invalid")]
    public void SentenceCaseMisfitReportsFinding()
    {
        using var root = CreateCopyFrontend(["en"], "sentence-case", null, null, null, null, """
            export const words = {
              button: {
                save: "Save Changes",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "copy-casing-invalid");
        Assert.Contains("button.save", finding.Message, StringComparison.Ordinal);
        Assert.Contains("Changes", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Dutch configured with title-case reports copy-casing-locale-invalid and enforces sentence-case on Dutch labels.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "Dutch title-case reports copy-casing-locale-invalid and enforces sentence-case")]
    public void DutchMisfitReportsFinding()
    {
        using var root = CreateCopyFrontend(["nl"], "title-case", null, null, null, null, """
            export const words = {
              button: {
                save: "Lening en Voorschot",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.Contains(report.Problems, problem => problem.Code == "copy-casing-locale-invalid");
        var finding = Assert.Single(report.Problems, problem => problem.Code == "copy-casing-invalid");
        Assert.Contains("Voorschot", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>German sentence-case accepts capitalized nouns.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "German sentence-case accepts capitalized nouns")]
    public void GermanSentenceCaseAcceptsCapitalizedNouns()
    {
        Assert.True(CopyCasing.Fits("Neues Konto anlegen", "sentence-case", "de", [], out _));
        Assert.False(CopyCasing.Fits("neues Konto anlegen", "sentence-case", "de", [], out var offending));
        Assert.Equal("neues", offending);
    }

    /// <summary>A per-role button override reads sentence-case under a title-case base.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "per-role button override reads sentence-case")]
    public void PerRoleButtonOverrideReadsSentenceCase()
    {
        using var root = CreateCopyFrontend(["en"], "title-case", "sentence-case", null, null, null, """
            export const words = {
              button: {
                save: "Save Changes",
              },
              title: {
                home: "Loan List",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "copy-casing-invalid");
        Assert.Contains("button.save", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Keys without a label marker and sentences are not checked.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "keys without a label marker and sentences are not checked")]
    public void NonLabelKeysAndSentencesAreNotChecked()
    {
        using var root = CreateCopyFrontend(["en"], "title-case", null, null, null, null, """
            export const words = {
              loans: {
                empty: "not a label",
              },
              button: {
                hint: "Save your changes now.",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "copy-casing-invalid");
    }

    /// <summary>Casing none reports no copy finding.</summary>
    /// <proves>litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing</proves>
    [Fact(DisplayName = "casing none reports no copy finding")]
    public void NoneCasingReportsNothing()
    {
        using var root = CreateCopyFrontend(["en"], "none", null, null, null, null, """
            export const words = {
              button: {
                save: "save CHANGES now",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code == "copy-casing-invalid");
    }

    /// <summary>Creates a Svelte frontend with a copy policy and one English dictionary.</summary>
    /// <param name="languages">The languages declared on the entry point.</param>
    /// <param name="casing">The base copy casing.</param>
    /// <param name="buttons">The buttons override, or null.</param>
    /// <param name="headings">The headings override, or null.</param>
    /// <param name="tabs">The tabs override, or null.</param>
    /// <param name="breadcrumbs">The breadcrumbs override, or null.</param>
    /// <param name="dictionary">The en.ts dictionary text.</param>
    /// <returns>The temporary consumer folder.</returns>
    static TempFolder CreateCopyFrontend(
        IReadOnlyList<string> languages,
        string casing,
        string? buttons,
        string? headings,
        string? tabs,
        string? breadcrumbs,
        string dictionary)
    {
        var root = TestCli.Temp("ui-copy");
        var copyLines = $"    casing: {casing}\n"
            + (buttons is null ? string.Empty : $"    buttons: {buttons}\n")
            + (headings is null ? string.Empty : $"    headings: {headings}\n")
            + (tabs is null ? string.Empty : $"    tabs: {tabs}\n")
            + (breadcrumbs is null ? string.Empty : $"    breadcrumbs: {breadcrumbs}\n");
        WriteFile(root.Path, ".litespec/project.yaml", $$"""
            schemaVersion: 1
            project:
              name: Library
            size: small
            shape: server
            stacks:
            - dotnet
            - svelte
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            frontends:
            - name: web
              path: apps/web
              platform: svelte
              entryPoint: entry-point/library-app
            ui:
              copy:
            {{copyLines}}    acronyms: [OpenAPI]
            """);
        var languageJson = string.Join(", ", languages.Select(lang => $"\"{lang}\""));
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/entry-point.yaml",
            $$"""{"type":"entry-point","id":"entry-point/library-app","title":"Library App","summary":"Readers browse loans.","kind":"browser","authentication":["session"],"audience":["actor/reader"],"languages":[{{languageJson}}]}""");
        foreach (var language in languages)
        {
            WriteFile(root.Path, $"apps/web/src/lib/app/i18n/{language}.ts", dictionary + "\n");
        }

        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", "<h1>Loans</h1>\n");
        WriteFile(root.Path, "apps/web/tests/routes/every-route.spec.ts", "import { test } from \"@playwright/test\";\ntest(\"loans\", async () => {});\n");
        return root;
    }

    /// <summary>Writes a file under the temporary consumer root.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="relative">The forward-slash relative path.</param>
    /// <param name="content">The file text.</param>
    static void WriteFile(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
