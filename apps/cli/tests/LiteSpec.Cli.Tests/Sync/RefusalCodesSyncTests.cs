using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the refusal codes renderer writes meanings and localized per-use-case refusal dictionaries.</summary>
public sealed class RefusalCodesSyncTests
{
    /// <summary>TypeScript output keeps refusals and RefusalCode verbatim and emits Record&lt;RefusalCode, string&gt; meanings.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TypeScriptEmitsRefusalMeaningsRecordAlongsideCodes()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "loans"),
        };

        var text = RefusalCodesRenderer.RenderTypeScript(entries);

        Assert.Contains("export const refusals = [\n  \"lending.copy-not-available\",\n  \"lending.loan-not-active\",\n] as const;", text);
        Assert.Contains("export type RefusalCode = (typeof refusals)[number];", text);
        Assert.Contains(
            "export const refusalMeanings: Record<RefusalCode, string> = {\n"
            + "  \"lending.copy-not-available\": \"The copy is on loan.\",\n"
            + "  \"lending.loan-not-active\": \"The loan is already returned.\",\n"
            + "};",
            text);
        Assert.DoesNotContain("useCaseRefusals", text);
    }

    /// <summary>Empty refusal entries emit an empty meanings map without invalid TypeScript syntax.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyRefusalsEmitEmptyMeaningsRecord()
    {
        var text = RefusalCodesRenderer.RenderTypeScript([]);

        Assert.Contains("export const refusals = [\n] as const;", text);
        Assert.Contains("export type RefusalCode = (typeof refusals)[number];", text);
        Assert.Contains("export const refusalMeanings: Record<RefusalCode, string> = {};", text);
    }

    /// <summary>Per-use-case refusal dictionaries emit en messages from results[].message and compile-checked key maps for secondary locales.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PerUseCaseDictionariesEmitDefaultMessagesAndCompileCheckedSecondaryLocales()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.copy-not-available", "The copy is on loan.", "refusals.yaml", "loans"),
            new("lending", "lending.loan-limit-reached", "The reader reached the loan limit.", "refusals.yaml", "loans"),
        };
        var useCases = new List<RefusalCodesRenderer.UseCaseRefusalDictionary>
        {
            new(
                "use-case/lending.borrow-copy",
                [
                    new(
                        "lending.copy-not-available",
                        "This copy is already lent out.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["nl"] = "Dit exemplaar is al uitgeleend.",
                        }),
                    new("lending.loan-limit-reached", null),
                ]),
        };

        var text = RefusalCodesRenderer.RenderTypeScript(
            entries,
            useCases,
            defaultLocale: "en",
            secondaryLocales: ["nl", "de"]);

        Assert.Contains("export type BorrowCopyRefusalCode = \"lending.copy-not-available\" | \"lending.loan-limit-reached\";", text);
        Assert.Contains("export type BorrowCopyRefusalMessages = Record<BorrowCopyRefusalCode, string>;", text);
        Assert.Contains(
            "export const borrowCopyRefusals = {\n"
            + "  \"en\": {\n"
            + "    \"lending.copy-not-available\": \"This copy is already lent out.\",\n"
            + "    \"lending.loan-limit-reached\": \"The reader reached the loan limit.\",\n"
            + "  },\n"
            + "  \"de\": {\n"
            + "    \"lending.copy-not-available\": \"\",\n"
            + "    \"lending.loan-limit-reached\": \"\",\n"
            + "  },\n"
            + "  \"nl\": {\n"
            + "    \"lending.copy-not-available\": \"Dit exemplaar is al uitgeleend.\",\n"
            + "    \"lending.loan-limit-reached\": \"\",\n"
            + "  },\n"
            + "} as const satisfies Record<\"en\" | \"de\" | \"nl\", BorrowCopyRefusalMessages>;",
            text);
        Assert.Contains(
            "export const useCaseRefusals = {\n"
            + "  \"use-case/lending.borrow-copy\": borrowCopyRefusals,\n"
            + "} as const;",
            text);
    }

    /// <summary>A use case with empty results emits never and empty locale dictionaries, and colliding stem names deduplicate uniquely.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyResultsAndCollidingUseCaseStemsStayValidTypeScript()
    {
        var entries = new List<RefusalEntry>
        {
            new("spending", "spending.already-approved", "The expense is already approved.", "refusals.yaml", "expenses"),
        };
        var useCases = new List<RefusalCodesRenderer.UseCaseRefusalDictionary>
        {
            new("use-case/billing.approve", [new("spending.already-approved", "Already approved.")]),
            new("use-case/spending.approve", []),
        };

        var text = RefusalCodesRenderer.RenderTypeScript(entries, useCases);

        Assert.Contains("export type ApproveRefusalCode = \"spending.already-approved\";", text);
        Assert.Contains("export const approveRefusals = {", text);
        Assert.Contains("export type Approve2RefusalCode = never;", text);
        Assert.Contains("export const approve2Refusals = {\n  \"en\": {},\n} as const satisfies Record<\"en\", Approve2RefusalMessages>;", text);
    }

    /// <summary>Duplicate refusal entries deduplicate cleanly, use-case stems named use-case do not collide with useCaseRefusals, and padded locale keys trim consistently.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void DuplicateEntriesUseCaseStemAndPaddedLocalesAreHandledCleanly()
    {
        var entries = new List<RefusalEntry>
        {
            new("spending", "spending.already-approved", "The expense is already approved.", "refusals.yaml", "expenses"),
            new("spending", "spending.already-approved", "Duplicate meaning.", "other.yaml", "expenses"),
        };
        var useCases = new List<RefusalCodesRenderer.UseCaseRefusalDictionary>
        {
            new(
                "use-case/spending.use-case",
                [
                    new(
                        "spending.already-approved",
                        "Already approved.",
                        new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            [" nl "] = "Al goedgekeurd.",
                        }),
                ]),
        };

        var text = RefusalCodesRenderer.RenderTypeScript(entries, useCases);

        Assert.Equal(1, text.Split("\"spending.already-approved\": \"The expense is already approved.\",").Length - 1);
        Assert.Contains("export const useCase2Refusals = {", text);
        Assert.Contains("\"nl\": {\n    \"spending.already-approved\": \"Al goedgekeurd.\",\n  },", text);
        Assert.Contains("\"use-case/spending.use-case\": useCase2Refusals,", text);
    }

    /// <summary>Refusal codes render as C# with the unified header, nullable directive, and module wiring and follows marks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RefusalCodesRenderDotnetWithUnifiedHeaderAndTraceMarks()
    {
        var entries = new List<RefusalEntry>
        {
            new("lending", "lending.loan-not-active", "The loan is already returned.", "refusals.yaml", "loans"),
        };

        var text = RefusalCodesRenderer.RenderDotnet("lending", entries, "Library.Lending");

        Assert.StartsWith(
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n"
            + "// <auto-generated/>\n"
            + "#nullable enable\n"
            + "\n"
            + "namespace Library.Lending;",
            text);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("/// <implements>module/lending#wiring</implements>", text);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);
        Assert.Contains("public static class LendingRefusalCodes", text);
    }

    /// <summary>Permissions render as C# with the unified header, nullable directive, and module wiring and follows marks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PermissionsRenderDotnetWithUnifiedHeaderAndTraceMarks()
    {
        using var temp = TestCli.Temp("sync");
        var read = TestModel.Record(
            "permission", "permission/borrow-copy", Path.Combine(temp.Path, "permissions.yaml"),
            """{"meaning": "Borrow an available copy.", "grantedTo": ["role/reader"]}""");

        var text = PermissionsRenderer.RenderDotnet("lending", [read], "Library.Lending");

        Assert.StartsWith(
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n"
            + "// <auto-generated/>\n"
            + "#nullable enable\n"
            + "\n"
            + "namespace Library.Lending;",
            text);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("/// <implements>module/lending#wiring</implements>", text);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);
        Assert.Contains("public static class LendingPermissions", text);
    }

    /// <summary>Event decisions render as C# with the unified header, nullable directive, and module wiring and follows marks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EventDecisionsRenderDotnetWithUnifiedHeaderAndTraceMarks()
    {
        var events = new List<EventDecisionsRenderer.EventDecision>
        {
            new("domain-event/loan.loan-borrowed", "loan", "loan-borrowed", DomainEventOutcome.Ignored),
        };

        var text = EventDecisionsRenderer.RenderDotnet("lending", events, "Library.Lending");

        Assert.StartsWith(
            "// Written by litespec sync from the records. Edit the records, then run litespec sync.\n"
            + "// <auto-generated/>\n"
            + "#nullable enable\n"
            + "\n"
            + "namespace Library.Lending;",
            text);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("/// <implements>module/lending#wiring</implements>", text);
        Assert.Contains("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", text);
        Assert.Contains("public static class LendingEventDecisions", text);
    }
}
