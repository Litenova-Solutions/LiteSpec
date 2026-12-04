using LiteSpec.Cli.Model.Ui;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Ui;

/// <summary>Tests for <see cref="I18nDictionaryChecks"/> via <see cref="UiValidator.Validate"/>.</summary>
public sealed class I18nDictionaryChecksTests
{
    /// <summary>Valid matching locale dictionaries with valid call sites and strict key types produce no i18n findings.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "complete matching dictionaries with valid call sites pass cleanly")]
    public void ValidDictionariesPassCleanly()
    {
        using var root = CreateFrontend(["en", "nl"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
                empty: "No active loans.",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl.ts", """
            export const words = {
              loans: {
                title: "Leningen",
                empty: "Geen actieve leningen.",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/index.ts", """
            import { words } from "./en.ts";
            export type DictionaryKey = "loans.title" | "loans.empty";
            export function t(key: DictionaryKey): string {
              return key === "loans.title" ? words.loans.title : words.loans.empty;
            }
            """);
        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", """
            <script lang="ts">
              import { t, words } from "#lib/app/i18n/index.ts";
            </script>
            <h1>{t("loans.title")}</h1>
            <p>{words.loans.empty}</p>
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code.StartsWith("ui-i18n-", StringComparison.Ordinal));
    }

    /// <summary>Missing locale file for a declared entry-point language reports ui-i18n-locale-missing.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "missing locale dictionary for a declared language reports ui-i18n-locale-missing")]
    public void MissingLocaleReportsFinding()
    {
        using var root = CreateFrontend(["en", "nl"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-locale-missing");
        Assert.Contains("'nl'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Missing translation keys in one locale dictionary report ui-i18n-key-missing.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "missing key across declared locales reports ui-i18n-key-missing")]
    public void MissingKeyParityReportsFinding()
    {
        using var root = CreateFrontend(["en", "nl"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en/common.json", """
            {
              "loans": {
                "title": "Loans",
                "empty": "No active loans."
              }
            }
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl/common.json", """
            {
              "loans": {
                "title": "Leningen"
              }
            }
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-key-missing");
        Assert.Contains("loans.empty", finding.Message, StringComparison.Ordinal);
        Assert.Contains("'nl'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A type operator after a nested object or a value is a type, not a key, so it adds no key to the locale.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "satisfies and as after a value add no translation key")]
    public void TypeOperatorsAfterValuesAddNoKeys()
    {
        using var root = CreateFrontend(["en", "nl"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
                empty: "No active loans.",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl.ts", """
            import type { LoanWords, Text } from "./types.ts";
            export const words = {
              loans: {
                title: "Leningen" satisfies Text,
                empty: "Geen actieve leningen." as Text,
              } satisfies Record<string, LoanWords>,
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code.StartsWith("ui-i18n-key-", StringComparison.Ordinal));
    }

    /// <summary>A key one locale lacks is still reported when the object that should hold it ends in a type operator.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "a missing key beside a satisfies operator still reports ui-i18n-key-missing")]
    public void MissingKeyBesideTypeOperatorReportsFinding()
    {
        using var root = CreateFrontend(["en", "nl"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
                empty: "No active loans.",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl.ts", """
            export const words = {
              loans: {
                title: "Leningen",
              } satisfies Record<string, string>,
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code.StartsWith("ui-i18n-key-", StringComparison.Ordinal));
        Assert.Equal("ui-i18n-key-missing", finding.Code);
        Assert.Contains("loans.empty", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Duplicate keys within a single locale dictionary file report ui-i18n-key-duplicate.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "duplicate keys within a dictionary file report ui-i18n-key-duplicate")]
    public void DuplicateKeyInSingleFileReportsFinding()
    {
        using var root = CreateFrontend(["en"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
                title: "All loans",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-key-duplicate");
        Assert.Contains("loans.title", finding.Message, StringComparison.Ordinal);
        Assert.Equal(4, finding.Line);
    }

    /// <summary>Unknown call-site translation keys report ui-i18n-key-unknown.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "unknown call-site translation key reports ui-i18n-key-unknown")]
    public void UnknownCallSiteKeyReportsFinding()
    {
        using var root = CreateFrontend(["en"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", """
            <script lang="ts">
              import { t, words } from "#lib/app/i18n/en.ts";
            </script>
            <h1>{t("loans.missingTitle")}</h1>
            <p>{words.loans.missingSubtitle}</p>
            """);

        var report = UiValidator.Validate(root.Path);

        var findings = report.Problems.Where(problem => problem.Code == "ui-i18n-key-unknown").ToList();
        Assert.Equal(2, findings.Count);
        Assert.Contains(findings, finding => finding.Message.Contains("loans.missingTitle", StringComparison.Ordinal));
        Assert.Contains(findings, finding => finding.Message.Contains("loans.missingSubtitle", StringComparison.Ordinal));
    }

    /// <summary>A route reading the reader's words checks the keys under <c>words.current</c> against the dictionary, without reporting <c>current</c> itself.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "reader words keys under words.current are checked against the dictionary")]
    public void ReaderWordsKeysUnderCurrentAreChecked()
    {
        using var root = CreateFrontend(["en"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              screens: {
                loans: {
                  title: "Loans",
                },
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", """
            <script lang="ts">
              import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
              const words = readerWords();
              const current = $derived(words.current);
            </script>
            <h1>{words.current.screens.loans.title}</h1>
            <p>{words.current.screens.loans.subtitle}</p>
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-key-unknown");
        Assert.Contains("'screens.loans.subtitle'", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Imports referencing words.ts and helper method calls such as words.text(...) do not report false-positive unknown keys, while language.text and words.text string literals are checked.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "words.ts imports and words.text calls ignore non-key properties while validating text calls")]
    public void WordsImportAndMethodCallsValidateProperly()
    {
        using var root = CreateFrontend(["en"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/routes/loans/+page.svelte", """
            <script lang="ts">
              import { useWords } from "#lib/app/i18n/words.ts";
              import { useLanguage } from "#lib/app/i18n/language.svelte.ts";
              const language = useLanguage();
              const words = useWords({}, {});
              const key = "loans.title";
            </script>
            <h1>{words.text(key)}</h1>
            <p>{words.text("loans.title")}</p>
            <p>{language.text("loans.missingTitle")}</p>
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-key-unknown");
        Assert.Contains("loans.missingTitle", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(report.Problems, p => p.Code == "ui-i18n-key-unknown" && (p.Message.Contains("'ts'", StringComparison.Ordinal) || p.Message.Contains("'text'", StringComparison.Ordinal)));
    }

    /// <summary>Multi-file locale folders whose files export pre-namespaced dotted keys do not prepend the file stem.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "multi-file locale folders keep pre-namespaced dotted keys without stem prefix")]
    public void MultiFileLocaleFolderKeepsNamespacedDottedKeys()
    {
        using var root = CreateFrontend(["en", "nl"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en/frame.ts", """
            export const frameEn = {
              "common.save": "Save",
              "screen.home.title": "Home",
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl/frame.ts", """
            export const frameNl = {
              "common.save": "Opslaan",
              "screen.home.title": "Overzicht",
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/routes/+page.svelte", """
            <script lang="ts">
              import { useLanguage } from "#lib/app/i18n/language.svelte.ts";
              const language = useLanguage();
            </script>
            <h1>{language.text("screen.home.title")}</h1>
            <button>{language.text("common.save")}</button>
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code.StartsWith("ui-i18n-", StringComparison.Ordinal));
    }

    /// <summary>A locale file whose table stays local and leaves the file through an exported alias still supplies its keys, and an absent key still reports.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "a local dictionary table exported through an alias supplies its keys")]
    public void LocalTableExportedThroughAliasSuppliesKeys()
    {
        using var root = CreateFrontend(["en"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en/frame.ts", """
            const frameEn = {
              "screen.home.title": "Home",
            } as const;

            export type FrameKey = keyof typeof frameEn;
            export const words: Record<string, string> = frameEn;
            """);
        WriteFile(root.Path, "apps/web/src/routes/+page.svelte", """
            <script lang="ts">
              import { useLanguage } from "#lib/app/i18n/language.svelte.ts";
              const language = useLanguage();
            </script>
            <h1>{language.text("screen.home.title")}</h1>
            <p>{language.text("screen.home.missing")}</p>
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-key-unknown");
        Assert.Contains("screen.home.missing", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Widened template-literal key types in dictionary helpers report ui-i18n-key-wide.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "widened template key types report ui-i18n-key-wide")]
    public void WidenedKeyTypeReportsFinding()
    {
        using var root = CreateFrontend(["en"]);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/index.ts", """
            export type TranslationKey = `${string}.${string}`;
            export function translate(key: TranslationKey): string {
              return key;
            }
            """);

        var report = UiValidator.Validate(root.Path);

        var finding = Assert.Single(report.Problems, problem => problem.Code == "ui-i18n-key-wide");
        Assert.Contains("`${string}.${string}`", finding.Message, StringComparison.Ordinal);
        Assert.Equal(1, finding.Line);
    }

    /// <summary>A screen metric no locale dictionary holds reports ui-i18n-key-missing for every locale.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "a screen metric missing from every locale dictionary reports ui-i18n-key-missing")]
    public void MissingMetricsKeyReportsFinding()
    {
        using var root = CreateFrontend(["en", "nl"]);
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/screens/library-app.home/library-app.home.yaml",
            """{"type":"screen","id":"screen/library-app.home","title":"Home","summary":"Shows totals.","route":"/","pageType":"HomePage","job":"See totals.","offers":[],"leadsTo":[],"slots":{"metrics":[{"query":"use-case/library.totals","field":"total"}]}}""");
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl.ts", """
            export const words = {
              loans: {
                title: "Leningen",
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        var findings = report.Problems.Where(problem => problem.Code == "ui-i18n-key-missing").ToList();
        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Contains("screens.home.metrics.total", finding.Message, StringComparison.Ordinal));
    }

    /// <summary>Matching locale dictionaries holding every screen metric key report no i18n findings.</summary>
    /// <proves>litespec/packs/svelte/structure#group-the-web-frame-by-capability</proves>
    [Fact(DisplayName = "screen metrics held by every locale dictionary pass cleanly")]
    public void MetricsKeysInEveryLocalePassCleanly()
    {
        using var root = CreateFrontend(["en", "nl"]);
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/screens/library-app.home/library-app.home.yaml",
            """{"type":"screen","id":"screen/library-app.home","title":"Home","summary":"Shows totals.","route":"/","pageType":"HomePage","job":"See totals.","offers":[],"leadsTo":[],"slots":{"metrics":[{"query":"use-case/library.totals","field":"total"}]}}""");
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/en.ts", """
            export const words = {
              loans: {
                title: "Loans",
              },
              screens: {
                home: {
                  metrics: {
                    total: "Total",
                  },
                },
              },
            } as const;
            """);
        WriteFile(root.Path, "apps/web/src/lib/app/i18n/nl.ts", """
            export const words = {
              loans: {
                title: "Leningen",
              },
              screens: {
                home: {
                  metrics: {
                    total: "Totaal",
                  },
                },
              },
            } as const;
            """);

        var report = UiValidator.Validate(root.Path);

        Assert.DoesNotContain(report.Problems, problem => problem.Code.StartsWith("ui-i18n-", StringComparison.Ordinal));
    }

    /// <summary>Creates a minimal valid Svelte frontend fixture with a browser entry point declaring the given languages.</summary>
    /// <param name="languages">The languages declared on the entry point.</param>
    /// <returns>The temporary consumer folder.</returns>
    static TempFolder CreateFrontend(IReadOnlyList<string> languages)
    {
        var root = TestCli.Temp("ui-i18n");
        WriteFile(root.Path, ".litespec/project.yaml", """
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
                profile: application-balanced
            """);
        var languageJson = string.Join(", ", languages.Select(lang => $"\"{lang}\""));
        TestRecords.Write(
            root.Path,
            ".litespec/behavior/entry-points/library-app/entry-point.yaml",
            $$"""{"type":"entry-point","id":"entry-point/library-app","title":"Library App","summary":"Readers browse loans.","kind":"browser","authentication":["session"],"audience":["actor/reader"],"languages":[{{languageJson}}]}""");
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
