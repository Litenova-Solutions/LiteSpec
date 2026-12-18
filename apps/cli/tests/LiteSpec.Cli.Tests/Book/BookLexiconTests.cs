using System.Text.Json.Nodes;
using LiteSpec.Cli.Book.Lexicon;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves the book lexicon reads LiteSpec's own words: link phrases, type questions, layers, fields, glossary, sections and findings, and fails naming the file.</summary>
public sealed class BookLexiconTests
{
    /// <summary>Each link reads in both directions, in the schema's own phrases.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void LinksReadInBothDirections()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var links = lexicon.ToJson()["links"]!.AsArray();
        var solves = links.Single(node => node!.AsObject()["field"]!.GetValue<string>() == "solves")!.AsObject();
        Assert.Equal("solves", solves["forward"]!.GetValue<string>());
        Assert.Equal("is solved by", solves["inverse"]!.GetValue<string>());
        Assert.Equal(
            new List<string> { "flow", "process" },
            solves["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());
    }

    /// <summary>An aggregate transition mover reads as its transitions row, with or without the leading record type.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void TransitionsMovedByResolvesToItsRow()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));

        Assert.True(lexicon.TryPhrase("transitions.movedBy", "aggregate", out var forward, out var inverse));
        Assert.Equal("is moved by", forward);
        Assert.Equal("moves", inverse);

        Assert.True(lexicon.TryPhrase("aggregate.transitions.movedBy", "aggregate", out forward, out inverse));
        Assert.Equal("is moved by", forward);
        Assert.Equal("moves", inverse);
    }

    /// <summary>A nested effects path reads as its own row; a leading record type reads the same; an unknown nested path reads nothing.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void NestedEffectsCallsResolvesToItsRow()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));

        Assert.True(lexicon.TryPhrase("effects.calls", "use-case", out var forward, out var inverse));
        Assert.Equal("calls", forward);
        Assert.Equal("is called by", inverse);

        Assert.True(lexicon.TryPhrase("use-case.effects.sends", "use-case", out forward, out inverse));
        Assert.Equal("sends", forward);
        Assert.Equal("is sent by", inverse);

        Assert.True(lexicon.TryPhrase("use-case.effects.queries", "use-case", out forward, out inverse));
        Assert.Equal("queries", forward);
        Assert.Equal("is queried by", inverse);

        Assert.True(lexicon.TryPhrase("reaction.effects.runs", "reaction", out forward, out inverse));
        Assert.Equal("runs", forward);
        Assert.Equal("is run by", inverse);

        Assert.True(lexicon.TryPhrase("access.grant", "use-case", out forward, out inverse));
        Assert.Equal("is granted through", forward);
        Assert.Equal("grants", inverse);

        Assert.False(lexicon.TryPhrase("except.unknown", "requirement", out _, out _));
    }

    /// <summary>Compensation, freshness, governs and waiver-closure links read in both directions, in the schema's own phrases.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void NewLinksReadInBothDirections()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var links = lexicon.ToJson()["links"]!.AsArray();
        JsonObject Row(string field) =>
            links.Single(node => node!.AsObject()["field"]!.GetValue<string>() == field)!.AsObject();

        var compensates = Row("compensates");
        Assert.Equal("compensates", compensates["forward"]!.GetValue<string>());
        Assert.Equal("is compensated by", compensates["inverse"]!.GetValue<string>());
        Assert.Equal(
            new List<string> { "reaction" },
            compensates["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());

        var decidedBy = Row("freshness.decidedBy");
        Assert.Equal("is decided by", decidedBy["forward"]!.GetValue<string>());
        Assert.Equal("decides", decidedBy["inverse"]!.GetValue<string>());
        Assert.Contains(
            "read-model",
            decidedBy["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());

        var governs = Row("governs");
        Assert.Equal("governs", governs["forward"]!.GetValue<string>());
        Assert.Equal("is governed by", governs["inverse"]!.GetValue<string>());
        Assert.Equal(
            new List<string> { "rule" },
            governs["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());

        var closedBy = Row("closedBy");
        Assert.Equal("is closed by", closedBy["forward"]!.GetValue<string>());
        Assert.Equal("closes", closedBy["inverse"]!.GetValue<string>());
        Assert.Equal(
            new List<string> { "waiver" },
            closedBy["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());

        var grantedTo = Row("grantedTo");
        Assert.Equal("is granted to", grantedTo["forward"]!.GetValue<string>());
        Assert.Equal("grants", grantedTo["inverse"]!.GetValue<string>());
        Assert.Equal(
            new List<string> { "permission" },
            grantedTo["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());

        var represents = Row("represents");
        Assert.Equal("represents", represents["forward"]!.GetValue<string>());
        Assert.Equal("is represented by", represents["inverse"]!.GetValue<string>());
        Assert.Equal(
            new List<string> { "external-system" },
            represents["carriers"]!.AsArray().Select(node => node!.GetValue<string>()).ToList());
    }

    /// <summary>A freshness decider under a named output group reads as its freshness row, with or without the leading record type.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void OutputGroupDecidedByResolvesToItsRow()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));

        Assert.True(lexicon.TryPhrase("outputs.include.orders.freshness.decidedBy", "use-case", out var forward, out var inverse));
        Assert.Equal("is decided by", forward);
        Assert.Equal("decides", inverse);

        Assert.True(lexicon.TryPhrase("use-case.outputs.include.orders.freshness.decidedBy", "use-case", out forward, out inverse));
        Assert.Equal("is decided by", forward);
        Assert.Equal("decides", inverse);

        Assert.True(lexicon.TryPhrase("reaction.compensates", "reaction", out forward, out inverse));
        Assert.Equal("compensates", forward);
        Assert.Equal("is compensated by", inverse);
    }

    /// <summary>The flow actor rows read toward the flow: the flow actor is taken by, a step actor is performed by.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void ActorRowsReadFromTheirFlow()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));

        Assert.True(lexicon.TryPhrase("actor", "flow", out var forward, out var inverse));
        Assert.Equal("is taken by", forward);
        Assert.Equal("takes", inverse);

        Assert.True(lexicon.TryPhrase("steps.actor", "flow", out forward, out inverse));
        Assert.Equal("is performed by", forward);
        Assert.Equal("performs", inverse);
    }

    /// <summary>One serves row merges every carrier: the flow and each record serving its steps.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void ServesRowMergesEveryCarrier()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var serves = lexicon.Links.Where(link => link.Field == "serves").ToList();
        Assert.Single(serves);
        Assert.Equal(
            new List<string> { "flow", "process", "use-case", "reaction", "job", "screen" },
            serves[0].Carriers.ToList());

        Assert.True(lexicon.TryPhrase("serves", "flow", out var forward, out var inverse));
        Assert.Equal("serves", forward);
        Assert.Equal("is served by", inverse);

        Assert.True(lexicon.TryPhrase("serves", "use-case", out forward, out inverse));
        Assert.Equal("serves", forward);
        Assert.Equal("is served by", inverse);
    }

    /// <summary>The terms row widens to every schema page, since any record may use a term.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void TermsRowCoversEveryPage()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var terms = lexicon.Links.Single(link => link.Field == "terms");
        Assert.Equal(
            new List<string>
            {
                "requirement", "rule", "domain-event", "product", "goal", "direction", "constraint",
                "research", "decision", "problem", "feature", "actor", "role", "flow", "process", "scenario", "module",
                "rulebook", "aggregate", "use-case", "result", "reaction", "job",
                "notification", "external-system", "module-event", "integration-event", "read-model",
                "runbook", "waiver", "permission-set", "permission", "entry-point", "entry-point-set",
                "screen", "setting", "rule-table", "refusal-set", "index", "tutorial", "how-to",
                "reference", "command", "configuration", "glossary",
            },
            terms.Carriers.ToList());
    }

    /// <summary>One basedOn row merges every carrier that rests on another record.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void BasedOnRowMergesEveryCarrier()
    {
        using var temp = TestCli.Temp("book-lexicon");
        var lexicon = BookLexicon.Load(WriteHome(temp, ModelPage(), ToolsPage(), GlossaryPage()));
        var basedOn = lexicon.Links.Single(link => link.Field == "basedOn" && link.Forward == "is based on");
        Assert.Equal(
            new List<string> { "requirement", "rule", "constraint", "decision", "feature", "flow", "process", "external-system" },
            basedOn.Carriers.ToList());
        Assert.True(lexicon.TryPhrase("basedOn", "decision", out var forward, out var inverse));
        Assert.Equal("is based on", forward);
        Assert.Equal("is a basis for", inverse);
    }

    internal static string WriteHome(TempFolder temp, string? model, string? tools, string? glossary)
    {
        WriteFile(temp, ["docs", "core", "model.md"], model);
        WriteFile(temp, ["docs", "reference", "finding-codes.md"], tools);
        WriteFile(temp, ["docs", "reference", "glossary.md"], glossary);
        var schema = Path.Combine(temp.Path, "schemas", "record.schema.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(schema)!);
        File.Copy(Path.Combine(TestCli.Repository, "schemas", "record.schema.yaml"), schema);
        return temp.Path;
    }

    internal static void WriteFile(TempFolder temp, string[] segments, string? content)
    {
        if (content is null)
        {
            return;
        }

        var path = temp.Path;
        foreach (var segment in segments)
        {
            path = Path.Combine(path, segment);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    internal static string ModelPage() =>
        """
        # Project Model

        ## Concepts

        ### The Four Record Layers

        Each record layer answers one question.

        | Record layer | Question | Writes | Records |
        |:--|:--|:--|:--|
        | Intent | Why build it? | agents draft | product, goal |
        | Behavior | How does it behave? | agents | module, use-case |
        | Implementation | How is it built? | agents | code only |
        | Proof | How do we know? | the builder | tests |

        Governance records attach to any record layer.

        ### Record Types and Page Styles

        Each type answers one question.

        | Type | Record layer | Question |
        |:--|:--|:--|
        | `product` | intent | What is built? |
        | `goal` | intent | Which outcome is served? |
        | `feature` | intent | What is offered? |
        | `research` | intent | Which facts inform a choice? |
        | `requirement` | intent | What does the product guarantee? |
        | `flow` | intent | Which steps reach one goal? |
        | `use-case` | behavior | Which use cases exist? |
        | `reaction` | behavior | Which work answers an event? |
        | `job` | behavior | Which work runs on a schedule or by hand? |
        | `screen` | behavior | Which page does a person see? |
        | `external-system` | behavior | Which outside system exchanges what? |

        ### Completion Stages

        Completion is computed from code, tests and passing scenarios.

        ### Check Levels

        Every check has a tier.

        ### Links

        A link is a typed reference from one record to another.

        ### The Book

        The book is the model made readable: it renders the in-memory model for people, and judges nothing itself. It lives in the Proof record layer.

        The book leads with completion, and it says `claimed` for a link and `verified` for proof: a `fulfills` link reads as a claim until its scenarios pass.
        """;

    internal static string ToolsPage() =>
        """
        # Model Command

        ## Description

        A change breaks intent in these ways:

        | Code | Meaning |
        |:---|:---|
        | `requirement-removed` | A requirement no longer exists. |

        The finding codes are:

        | Code | Level | Meaning |
        |:---|:---|:---|
        | `record-invalid` | G | A record fails the shape its type requires. |
        | `term-clash` | A | Two terms differ only in spelling. |
        """;

    internal static string GlossaryPage() =>
        """
        # Glossary

        ## Product and Domain Terms

        These terms name the records a specification is written in.

        ### Expense

        One cost a person claims back.

        Home: docs/core/intent.md.

        Layer: Intent.

        Source: plain English.

        ### Undo

        The per-step reversal of a process.

        Layer: Behavior.

        Aliases: compensation.

        Source: LiteSpec.

        Rejected: rollback, which names the mechanism.

        ### AppHost

        The local orchestrator that starts every application together.

        Source: .NET Aspire.
        """;
}
