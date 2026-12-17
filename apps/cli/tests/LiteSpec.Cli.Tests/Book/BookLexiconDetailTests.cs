using System.Text.Json.Nodes;
using static LiteSpec.Cli.Tests.Book.BookLexiconTests;
using LiteSpec.Cli.Book.Lexicon;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves the book lexicon carries fields, glossary, sections and findings from LiteSpec's own words.</summary>
public sealed class BookLexiconDetailTests
{
    /// <summary>Each type carries its label, plural, layer and question; research stays whole in the plural.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void TypesCarryLabelPluralLayerAndQuestion()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var types = lexicon.ToJson()["types"]!.AsObject();

        var useCase = types["use-case"]!.AsObject();
        Assert.Equal("Use case", useCase["label"]!.GetValue<string>());
        Assert.Equal("Use cases", useCase["plural"]!.GetValue<string>());
        Assert.Equal("behavior", useCase["layer"]!.GetValue<string>());
        Assert.Equal("Which use cases exist?", useCase["question"]!.GetValue<string>());

        Assert.Equal("Research", types["research"]!.AsObject()["plural"]!.GetValue<string>());
        Assert.Equal("Flows", types["flow"]!.AsObject()["plural"]!.GetValue<string>());
        Assert.Equal("External systems", types["external-system"]!.AsObject()["plural"]!.GetValue<string>());
    }

    /// <summary>Each layer carries its writers; governance and glossary read beside the four rows with none.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void LayersCarryWriters()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var layers = lexicon.ToJson()["layers"]!.AsObject();

        var intent = layers["intent"]!.AsObject();
        Assert.Equal("Intent", intent["label"]!.GetValue<string>());
        Assert.Equal("agents draft", intent["writes"]!.GetValue<string>());
        Assert.False(intent.ContainsKey("reviews"));

        var governance = layers["governance"]!.AsObject();
        Assert.Equal("Governance", governance["label"]!.GetValue<string>());
        Assert.Equal("", governance["writes"]!.GetValue<string>());
        Assert.False(governance.ContainsKey("reviews"));
        Assert.Equal("Glossary", layers["glossary"]!.AsObject()["label"]!.GetValue<string>());
    }

    /// <summary>Each field reads under its label, with the renamed fields under their new names.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void FieldsLabelByFieldName()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));

        Assert.Equal("Finished when", lexicon.Fields["finishedWhen"]);
        Assert.Equal("Due by", lexicon.Fields["dueBy"]);
        Assert.Equal("Choice", lexicon.Fields["choice"]);
        Assert.Equal("Reopened when", lexicon.Fields["reopenedWhen"]);
        Assert.Equal("Pros", lexicon.Fields["pros"]);
        Assert.Equal("Cons", lexicon.Fields["cons"]);
        Assert.Equal("Excludes", lexicon.Fields["excludes"]);
        Assert.Equal("Users", lexicon.Fields["users"]);
        Assert.Equal("Audience", lexicon.Fields["audience"]);
        Assert.Equal("Requires", lexicon.Fields["requires"]);
        Assert.Equal("Moved by", lexicon.Fields["movedBy"]);
        Assert.Equal("Condition", lexicon.Fields["condition"]);
        Assert.Equal("Read on", lexicon.Fields["readOn"]);
        Assert.Equal("Authority", lexicon.Fields["authority"]);
        Assert.Equal("Conclusion", lexicon.Fields["conclusion"]);
        Assert.Equal("Options", lexicon.Fields["options"]);
        Assert.Equal("Origin", lexicon.Fields["origin"]);
        Assert.Equal("Selection", lexicon.Fields["selection"]);
        Assert.Equal("History", lexicon.Fields["history"]);
        Assert.Equal("Level", lexicon.Fields["level"]);
        Assert.Equal("Source", lexicon.Fields["source"]);
        Assert.Equal("Scope", lexicon.Fields["scope"]);
        Assert.Equal("Reason", lexicon.Fields["reason"]);
        Assert.Equal("Mode", lexicon.Fields["mode"]);
        Assert.Equal("Within", lexicon.Fields["within"]);
        Assert.Equal("Use case", lexicon.Fields["useCase"]);
        Assert.Equal("Operation", lexicon.Fields["operation"]);
        Assert.Equal("Event", lexicon.Fields["event"]);
        Assert.Equal("Retry", lexicon.Fields["retry"]);
        Assert.Equal("Max attempts", lexicon.Fields["maxAttempts"]);
        Assert.Equal("Backoff", lexicon.Fields["backoff"]);
        Assert.Equal("Then", lexicon.Fields["then"]);
        Assert.Equal("Triggered by", lexicon.Fields["triggeredBy"]);
        Assert.Equal("Skipped when", lexicon.Fields["skippedWhen"]);
        Assert.Equal("Runs", lexicon.Fields["runs"]);
        Assert.Equal("Publishes", lexicon.Fields["publishes"]);
        Assert.Equal("Governs", lexicon.Fields["governs"]);
        Assert.Equal("Compensates", lexicon.Fields["compensates"]);
        Assert.Equal("Decided by", lexicon.Fields["decidedBy"]);
        Assert.Equal("Exercises", lexicon.Fields["exercises"]);
        Assert.Equal("Purpose", lexicon.Fields["purpose"]);
        Assert.Equal("Period", lexicon.Fields["period"]);
        Assert.Equal("Type", lexicon.Fields["type"]);
        Assert.Equal("Required", lexicon.Fields["required"]);
        Assert.Equal("Identifies", lexicon.Fields["identifies"]);
        Assert.Equal("Dataschema", lexicon.Fields["dataschema"]);
        Assert.Equal("Amount", lexicon.Fields["amount"]);
        Assert.Equal("Currency", lexicon.Fields["currency"]);
        Assert.Equal("Authentication", lexicon.Fields["authentication"]);
        Assert.Equal("Grant", lexicon.Fields["grant"]);
        Assert.Equal("Granted to", lexicon.Fields["grantedTo"]);
        Assert.Equal("Represents", lexicon.Fields["represents"]);
        Assert.Equal("Vendor", lexicon.Fields["vendor"]);
        Assert.Equal("Configuration path", lexicon.Fields["configurationPath"]);
        Assert.Equal("Tenant", lexicon.Fields["tenant"]);
        Assert.Equal("Initial delay", lexicon.Fields["initialDelay"]);
        Assert.Equal("Max delay", lexicon.Fields["maxDelay"]);
        Assert.Equal("Dead letter", lexicon.Fields["deadLetter"]);
        Assert.Equal("After", lexicon.Fields["after"]);
        Assert.Equal("Action", lexicon.Fields["action"]);
        Assert.Equal("Surfaces in", lexicon.Fields["surfacesIn"]);
        Assert.Equal("Runbook", lexicon.Fields["runbook"]);
        Assert.Equal("Every", lexicon.Fields["every"]);
        Assert.Equal("Cron", lexicon.Fields["cron"]);
        Assert.Equal("Manual", lexicon.Fields["manual"]);
        Assert.Equal("Covers", lexicon.Fields["covers"]);
        Assert.Equal("Expires on", lexicon.Fields["expiresOn"]);
        Assert.Equal("Paths", lexicon.Fields["paths"]);
        Assert.Equal("Applies because", lexicon.Fields["appliesBecause"]);
        Assert.Equal("On exhausted", lexicon.Fields["onExhausted"]);
        Assert.Equal("Term", lexicon.Fields["term"]);
        Assert.Equal("Aliases", lexicon.Fields["aliases"]);
        Assert.Equal("Rejected", lexicon.Fields["rejected"]);
        Assert.Equal("Failure", lexicon.Fields["failure"]);
        Assert.Equal("Cache control", lexicon.Fields["cacheControl"]);
        Assert.Equal("Route", lexicon.Fields["route"]);
        Assert.Equal("Entry point", lexicon.Fields["entryPoint"]);
        Assert.Equal("Offers", lexicon.Fields["offers"]);
        Assert.Equal("Implements", lexicon.Fields["implements"]);
        Assert.Equal("Timeout", lexicon.Fields["timeout"]);
        Assert.Equal("On timeout", lexicon.Fields["onTimeout"]);
        Assert.Equal("Name", lexicon.Fields["name"]);
        Assert.Equal("Label", lexicon.Fields["label"]);
        Assert.Equal("Classification", lexicon.Fields["classification"]);
        Assert.Equal("Effective from", lexicon.Fields["effectiveFrom"]);
        Assert.Equal("Restart", lexicon.Fields["restart"]);
        Assert.Equal("Owner", lexicon.Fields["owner"]);
        Assert.Equal("Fields", lexicon.Fields["fields"]);
        Assert.Equal("Served content", lexicon.Fields["servedContent"]);
        Assert.Equal("Problem type", lexicon.Fields["problemType"]);

        Assert.False(lexicon.Fields.ContainsKey("by"));
        Assert.False(lexicon.Fields.ContainsKey("state"));
        Assert.False(lexicon.Fields.ContainsKey("goal"));
        Assert.False(lexicon.Fields.ContainsKey("decided"));
        Assert.False(lexicon.Fields.ContainsKey("category"));
        Assert.False(lexicon.Fields.ContainsKey("decidedOn"));
        Assert.False(lexicon.Fields.ContainsKey("chosen"));
        Assert.False(lexicon.Fields.ContainsKey("changeWhen"));
        Assert.False(lexicon.Fields.ContainsKey("neverDoes"));
        Assert.False(lexicon.Fields.ContainsKey("floorplan"));
        Assert.False(lexicon.Fields.ContainsKey("aim"));
        Assert.False(lexicon.Fields.ContainsKey("historyLink"));
        Assert.False(lexicon.Fields.ContainsKey("on"));
        Assert.False(lexicon.Fields.ContainsKey("if"));
        Assert.False(lexicon.Fields.ContainsKey("issues"));
        Assert.False(lexicon.Fields.ContainsKey("driver"));
        Assert.False(lexicon.Fields.ContainsKey("automation"));
        Assert.False(lexicon.Fields.ContainsKey("removeWhen"));
        Assert.False(lexicon.Fields.ContainsKey("endsBy"));
        Assert.False(lexicon.Fields.ContainsKey("lifecycle"));
        Assert.False(lexicon.Fields.ContainsKey("plannedFor"));
        Assert.False(lexicon.Fields.ContainsKey("refusedBecause"));
        Assert.False(lexicon.Fields.ContainsKey("questions"));
        Assert.False(lexicon.Fields.ContainsKey("recommendation"));
        Assert.False(lexicon.Fields.ContainsKey("provenance"));
        Assert.False(lexicon.Fields.ContainsKey("decider"));
        Assert.False(lexicon.Fields.ContainsKey("decideBy"));
        Assert.False(lexicon.Fields.ContainsKey("approvedBy"));
        Assert.False(lexicon.Fields.ContainsKey("approvedOn"));
        Assert.False(lexicon.Fields.ContainsKey("approvedHash"));
        Assert.False(lexicon.Fields.ContainsKey("reviewBy"));
        Assert.False(lexicon.Fields.ContainsKey("background"));
        Assert.False(lexicon.Fields.ContainsKey("binds"));
    }

    /// <summary>Each glossary term carries its definition, layer and source; aliases, rejected words and the home line stay out.</summary>
    /// <proves>litespec/core/model#explain-the-book-from-litespec-definitions</proves>
    [Fact]
    public void GlossarySplitsDefinitionLayerAndSource()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var glossary = lexicon.ToJson()["glossary"]!.AsObject();
        Assert.Equal(3, glossary.Count);

        var expense = glossary["expense"]!.AsObject();
        Assert.Equal("Expense", expense["term"]!.GetValue<string>());
        Assert.Equal("One cost a person claims back.", expense["definition"]!.GetValue<string>());
        Assert.DoesNotContain("Home:", expense["definition"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("Intent", expense["layer"]!.GetValue<string>());
        Assert.Equal("plain English", expense["source"]!.GetValue<string>());

        var undo = glossary["undo"]!.AsObject();
        Assert.Equal("The per-step reversal of a process.", undo["definition"]!.GetValue<string>());
        Assert.DoesNotContain("compensation", undo["definition"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.DoesNotContain("rollback", undo["definition"]!.GetValue<string>(), StringComparison.Ordinal);

        var host = glossary["apphost"]!.AsObject();
        Assert.Null(host["layer"]);
        Assert.Equal(".NET Aspire", host["source"]!.GetValue<string>());
    }

    /// <summary>Each named section carries its first paragraph and names its LiteSpec source.</summary>
    /// <proves>litespec/core/model#explain-the-book-from-litespec-definitions</proves>
    [Fact]
    public void SectionsCarryFirstParagraphAndSource()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var sections = lexicon.ToJson()["sections"]!.AsObject();
        Assert.Equal(4, sections.Count);

        var statuses = sections["Completion Stages"]!.AsObject();
        Assert.Equal("Completion is computed from code, tests and passing scenarios.", statuses["text"]!.GetValue<string>());
        Assert.Equal("model.md, Completion Stages", statuses["source"]!.GetValue<string>());

        var levels = sections["Check Levels"]!.AsObject();
        Assert.Equal("Every check has a tier.", levels["text"]!.GetValue<string>());
        Assert.Equal("model.md, Check Levels", levels["source"]!.GetValue<string>());

        var links = sections["Links"]!.AsObject();
        Assert.Equal("A link is a typed reference from one record to another.", links["text"]!.GetValue<string>());
        Assert.Equal("model.md, Links", links["source"]!.GetValue<string>());
    }

    /// <summary>The reach-states paragraph carries the Book section's claimed sentence and names its LiteSpec source.</summary>
    /// <proves>litespec/core/model#explain-the-book-from-litespec-definitions</proves>
    [Fact]
    public void ReachStatesCarryClaimedParagraphAndSource()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var sections = lexicon.ToJson()["sections"]!.AsObject();

        var reach = sections["Reach States"]!.AsObject();
        Assert.Equal(
            "The book leads with completion, and it says `claimed` for a link and `verified` for proof: a `fulfills` link reads as a claim until its scenarios pass.",
            reach["text"]!.GetValue<string>());
        Assert.Equal("model.md, The Book", reach["source"]!.GetValue<string>());
    }

    /// <summary>Each finding code carries its tier and meaning; the reason-code table is not a finding table.</summary>
    /// <proves>litespec/core/model#explain-the-book-from-litespec-definitions</proves>
    [Fact]
    public void FindingsCarryTierAndMeaning()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var findings = lexicon.ToJson()["findings"]!.AsObject();
        Assert.Equal(2, findings.Count);

        var shape = findings["record-invalid"]!.AsObject();
        Assert.Equal("G", shape["tier"]!.GetValue<string>());
        Assert.Equal("A record fails the shape its type requires.", shape["meaning"]!.GetValue<string>());
        Assert.False(findings.ContainsKey("requirement-removed"));
    }

    /// <summary>The finding table reads by column name, so an added Fix column never moves it.</summary>
    /// <proves>litespec/core/model#explain-the-book-from-litespec-definitions</proves>
    [Fact]
    public void FindingsReadByColumnNameWithExtraColumns()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var tools = ToolsPage()
            .Replace("| Code | Level | Meaning |", "| Code | Level | Meaning | Fix |", StringComparison.Ordinal)
            .Replace("|:---|:---|:---|", "|:---|:---|:---|:---|", StringComparison.Ordinal)
            .Replace(
                "| `record-invalid` | G | A record fails the shape its type requires. |",
                "| `record-invalid` | G | A record fails the shape its type requires. | Write the missing shape. |",
                StringComparison.Ordinal)
            .Replace(
                "| `term-clash` | A | Two terms differ only in spelling. |",
                "| `term-clash` | A | Two terms differ only in spelling. | Rename one term. |",
                StringComparison.Ordinal);
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), tools, GlossaryPage()));
        var findings = lexicon.ToJson()["findings"]!.AsObject();
        Assert.Equal(2, findings.Count);

        var shape = findings["record-invalid"]!.AsObject();
        Assert.Equal("G", shape["tier"]!.GetValue<string>());
        Assert.Equal("A record fails the shape its type requires.", shape["meaning"]!.GetValue<string>());
        Assert.False(findings.ContainsKey("requirement-removed"));
    }

    /// <summary>A missing carried page fails, naming the page.</summary>
    /// <proves>litespec/core/model#add-a-missing-fact-to-litespec-before-the-book-shows-it</proves>
    [Fact]
    public void MissingPageFailsNamingTheFile()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var home = WriteHome(temp, ModelPage(), ToolsPage(), null);
        var glossaryFile = Path.Combine(home, "docs", "reference", "glossary.md");
        var exception = Assert.Throws<BookLexiconException>(() => BookLexicon.Load(home));
        Assert.Equal(glossaryFile, exception.File);
    }
}
