using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves the book shards carry the readable specification: bodies, lifecycles, sentences, traces and views.</summary>
public sealed class BookViewsTests
{
    /// <summary>Every record type renders: each type is counted, sharded, searchable and placed once in the outline.</summary>
    /// <proves>litespec/core/model#organize-the-book-by-the-record-layers</proves>
    [Fact]
    public void EveryRecordTypeRendersInShardsSearchAndOutline()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);

        var data = Path.Combine(temp.Path, "data");
        var manifest = ReadShard(Path.Combine(data, "manifest.js"), "manifest");
        var totals = manifest["totals"]!.AsObject();
        foreach (var type in RecordTypes.All)
        {
            Assert.True((totals[type]?.GetValue<int>() ?? 0) > 0, $"No {type} record reached the book.");
        }

        var details = ReadRecords(data);
        Assert.Equal(
            details.Keys.OrderBy(id => id, StringComparer.Ordinal).ToList(),
            manifest["shardOf"]!.AsObject().Select(pair => pair.Key).OrderBy(id => id, StringComparer.Ordinal).ToList());
        foreach (var pair in details)
        {
            Assert.Equal(pair.Key.Split('/')[0], Str(pair.Value, "type"));
            Assert.True((Str(pair.Value, "title") ?? "").Length > 0);
            Assert.NotNull(pair.Value["fields"]);
            Assert.NotNull(pair.Value["src"]);
            Assert.NotNull(pair.Value["out"]);
            Assert.NotNull(pair.Value["in"]);
        }

        var searchIds = ReadSearchIds(data);
        var tops = ReadOutlineTops(data, manifest);
        var ancestors = AncestorsOf(tops);
        var unplaced = manifest["unplaced"]!.AsArray().Select(node => node!.GetValue<string>()).ToList();
        Assert.Empty(unplaced);
        foreach (var id in details.Keys)
        {
            Assert.Contains(id, searchIds);
            if (id == "product/library")
            {
                Assert.False(ancestors.ContainsKey(id), $"{id} holds an outline node.");
            }
            else if (unplaced.Contains(id))
            {
                Assert.False(ancestors.ContainsKey(id), $"{id} is unplaced but holds an outline node.");
            }
            else
            {
                Assert.True(ancestors.ContainsKey(id), $"{id} is missing from the outline.");
            }
        }

        // The product holds no outline node, so the outline holds every other detail.
        Assert.Equal(details.Count - unplaced.Count - 1, ancestors.Count);

        // Each detail parent agrees with the outline nesting: under its parent record,
        // or at the top of its own layer when the product parents it. An unplaced
        // record has no node at all, and neither does the product.
        foreach (var pair in details)
        {
            var parent = Str(pair.Value, "parent");
            if (parent is null)
            {
                if (pair.Key == "product/library")
                {
                    Assert.False(ancestors.ContainsKey(pair.Key), $"{pair.Key} holds an outline node.");
                }
                else
                {
                    Assert.True(unplaced.Contains(pair.Key), $"{pair.Key} has no parent but is not unplaced.");
                    Assert.False(ancestors.ContainsKey(pair.Key), $"{pair.Key} is unplaced but holds an outline node.");
                }
            }
            else if (parent == "product/library" && TopsItsLayer(Str(pair.Value, "type")))
            {
                Assert.Null(ancestors[pair.Key]);
            }
            else if (string.Equals(Str(pair.Value, "type"), "scenario", StringComparison.Ordinal) && ResultOf(pair.Value) is { } shown)
            {
                // A use-case scenario groups under the result it shows, not under its use case.
                Assert.Equal(shown, ancestors[pair.Key]);
            }
            else
            {
                Assert.Equal(parent, ancestors[pair.Key]);
            }
        }

        // Spot placements across the parent rules.
        Assert.Equal("problem/slow-desk-queues", Str(details["feature/self-checkout"], "parent"));
        Assert.Equal("feature/self-checkout", Str(details["requirement/self-checkout.max-wait"], "parent"));
        Assert.Equal("aggregate/lending.loan", Str(details["use-case/lending.borrow-copy"], "parent"));
        Assert.Equal("aggregate/lending.loan", Str(details["use-case/lending.return-copy"], "parent"));
        Assert.Equal("use-case/lending.borrow-copy", Str(details["result/borrow-copy.borrowed"], "parent"));
        Assert.Equal("use-case/lending.borrow-copy", Str(details["scenario/borrow-copy.borrowing-an-available-copy-succeeds"], "parent"));
        Assert.Equal("aggregate/lending.loan", Str(details["rule/loan.one-loan-per-copy"], "parent"));
        Assert.Equal("aggregate/lending.loan", Str(details["domain-event/loan.loan-due"], "parent"));
        var reactions = details.Keys.Where(id => Str(details[id], "type") == "reaction").ToList();
        Assert.NotEmpty(reactions);
        foreach (var reactionId in reactions)
        {
            Assert.Equal("module/lending", Str(details[reactionId], "parent"));
        }
        var jobs = details.Keys.Where(id => Str(details[id], "type") == "job").ToList();
        Assert.NotEmpty(jobs);
        foreach (var jobId in jobs)
        {
            Assert.Equal("module/lending", Str(details[jobId], "parent"));
        }
        Assert.Equal("entry-point/library-app", Str(details["screen/library-app.search"], "parent"));
        Assert.Equal("aggregate/lending.loan", Str(details["integration-event/loan-borrowed"], "parent"));
        Assert.Equal("product/library", Str(details["flow/borrowing"], "parent"));

        // Group nodes carry their layer and type; record nodes carry their records shard.
        // Each intent record type groups under its own plural label.
        var flows = FindNode(tops, "intent/flow");
        Assert.Equal("group", Str(flows, "kind"));
        Assert.Equal("Flows", Str(flows, "label"));
        var roles = FindNode(tops, "intent/role");
        Assert.Equal("group", Str(roles, "kind"));
        Assert.Equal("Roles", Str(roles, "label"));
        foreach (var top in tops)
        {
            foreach (var node in RecordsUnder(top))
            {
                var shard = Str(node, "shard");
                Assert.True(shard is { Length: > 0 }, $"{Str(node, "id")} names no shard.");
                Assert.True(File.Exists(Path.Combine(data, shard + ".js")), $"Shard {shard} is missing.");
            }
        }
    }

    /// <summary>The outline nests code, test and finding leaves under their subjects, with no leaf under an unplaced record.</summary>
    /// <proves>litespec/core/model#organize-the-book-by-the-record-layers</proves>
    [Fact]
    public void OutlineNestsCodeTestAndFindingLeavesUnderTheirSubjects()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTruthTests.ModelWithEmbeddedFindings(), temp.Path, temp.Path);

        var data = Path.Combine(temp.Path, "data");
        var tops = ReadOutlineTops(data, ReadShard(Path.Combine(data, "manifest.js"), "manifest"));
        var parents = ParentsOf(tops);

        var code = FindNode(tops, "code/src/Application/Lending/BorrowCopyHandler.cs");
        Assert.Equal("code", Str(code, "kind"));
        Assert.Equal("code", Str(code, "type"));
        Assert.Equal("BorrowCopyHandler.cs", Str(code, "label"));
        Assert.Equal("use-case/lending.borrow-copy", parents["code/src/Application/Lending/BorrowCopyHandler.cs"]);

        var test = FindNode(tops, "test/Library.Tests.BorrowTests.Borrowing_An_Available_Copy_Succeeds");
        Assert.Equal("test", Str(test, "kind"));
        Assert.Equal("scenario/borrow-copy.borrowing-an-available-copy-succeeds", parents["test/Library.Tests.BorrowTests.Borrowing_An_Available_Copy_Succeeds"]);

        var finding = FindNode(tops, "use-case/lending.return-copy#finding-1");
        Assert.Equal("finding", Str(finding, "kind"));
        Assert.Equal("use-case/lending.return-copy", parents["use-case/lending.return-copy#finding-1"]);

        var known = FindNode(tops, "flow/borrowing#finding-1");
        Assert.Equal("finding", Str(known, "kind"));
        Assert.Equal("flow/borrowing", parents["flow/borrowing#finding-1"]);
    }

    /// <summary>A record detail renders its explanation as text: headings, spans, lists, tables, code and quotes.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void RecordExplanationRendersAsEscapedHtmlWithSections()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var loan = ReadRecords(Path.Combine(temp.Path, "data"))["aggregate/lending.loan"];
        var html = BodyOf(loan);
        Assert.Contains("<strong>one copy</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<em>one member</em>", html, StringComparison.Ordinal);
        Assert.Contains("<code>three weeks</code>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://example.com/lending\">lending guide</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"https://example.com/desks\">https://example.com/desks</a>", html, StringComparison.Ordinal);
        Assert.Contains("<th>Week</th>", html, StringComparison.Ordinal);
        Assert.Contains("<td class=\"num\">120</td>", html, StringComparison.Ordinal);
        Assert.Contains("<pre class=\"codeblock\"><code>scan member, scan copy, print slip</code></pre>", html, StringComparison.Ordinal);
        Assert.Contains("<blockquote>", html, StringComparison.Ordinal);
        Assert.Contains("<hr>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"#use-case/lending.borrow-copy\"", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#use-case/lending.borrow-copy\" title=\"use-case/lending.borrow-copy\">Borrow Copy</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Borrow Copyuse-case/lending.borrow-copy", html, StringComparison.Ordinal);
        Assert.DoesNotContain("## Bounds", html, StringComparison.Ordinal);

        var sections = Obj(loan, "sections");
        Assert.Equal("", Str(sections, "intro"));
        var list = sections["list"]!.AsArray();
        Assert.Single(list);
        Assert.Equal("Bounds", Str(list[0]!.AsObject(), "h"));
        Assert.Contains("one copy", Str(list[0]!.AsObject(), "html") ?? "", StringComparison.Ordinal);
    }

    /// <summary>An explanation can never inject markup: angle brackets escape inside code spans.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void RecordExplanationEscapesMarkup()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var html = BodyOf(ReadRecords(Path.Combine(temp.Path, "data"))["runbook/overdue-notice"]);
        Assert.Contains("<code>&lt;code&gt;LOAN-1&lt;/code&gt;</code>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<code>LOAN-1</code>", html, StringComparison.Ordinal);
    }

    /// <summary>No shard falls back to raw JSON: no object dumps and no raw JSON blocks anywhere.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void NoShardHoldsRawJsonOrObjectDumps()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        foreach (var shard in Directory.GetFiles(Path.Combine(temp.Path, "data"), "*.js"))
        {
            var text = File.ReadAllText(shard);
            Assert.DoesNotContain("[object Object]", text, StringComparison.Ordinal);
            Assert.DoesNotContain("<pre class=\"json\">", text, StringComparison.Ordinal);
        }
    }

    /// <summary>An aggregate detail carries its lifecycle fields and its reachable states.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void AggregateDetailCarriesLifecycleFieldsAndReachableStates()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var loan = ReadRecords(Path.Combine(temp.Path, "data"))["aggregate/lending.loan"];
        var fields = Obj(loan, "fields");
        Assert.Equal(3, Arr(fields, "states").Count);
        Assert.Equal(2, Arr(fields, "transitions").Count);
        Assert.Equal(3, Arr(fields, "data").Count);
        Assert.Equal(
            new[] { "OnLoan", "OnShelf" },
            Arr(loan, "reachable").Select(node => node!.GetValue<string>()).ToList());
    }

    /// <summary>A scenario detail carries its Given, When and Then sentences with examples and proof.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void ScenarioDetailCarriesSentencesExamplesAndProof()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var passing = details["scenario/borrow-copy.borrowing-an-available-copy-succeeds"];
        var fields = Obj(passing, "fields");
        Assert.Equal("A copy sits available on its shelf.", Str(fields, "given"));
        Assert.Equal("The member borrows the copy.", Str(fields, "when"));
        Assert.Equal("The loan is active.", Str(fields, "then"));
        Assert.Equal("result/borrow-copy.borrowed", Str(fields, "result"));
        Assert.Equal(2, Arr(fields, "examples").Count);
        var proof = Obj(passing, "proof");
        Assert.Equal("passing", Str(proof, "state"));
        Assert.Equal(1, proof["tests"]?.GetValue<int>());
        var test = Obj(proof, "test");
        Assert.Equal("Borrowing An Available Copy Succeeds", Str(test, "name"));
        Assert.Equal("tests/BorrowTests.cs", Str(test, "path"));
        Assert.Equal(41, test["line"]?.GetValue<int>());
        Assert.Empty(Arr(passing, "lacks"));

        var refused = details["scenario/borrow-copy.borrowing-a-loaned-copy-is-refused"];
        Assert.Equal("unproved", Str(Obj(refused, "proof"), "state"));
        Assert.True(HasString(Arr(refused, "lacks"), "not tested"));
    }

    /// <summary>A scenario traces to its goal through edges: result, use case, rules, requirement, feature and goal.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void ScenarioTracesToItsGoalThroughEdges()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        Assert.True(HasEdge(
            Arr(details["scenario/borrow-copy.borrowing-an-available-copy-succeeds"], "out"),
            "result/borrow-copy.borrowed",
            "scenario.result"));
        Assert.True(HasEdge(
            Arr(details["result/borrow-copy.borrowed"], "in"),
            "scenario/borrow-copy.borrowing-an-available-copy-succeeds",
            "scenario.result"));
        Assert.True(HasEdge(
            Arr(details["use-case/lending.borrow-copy"], "out"),
            "requirement/self-checkout.max-wait",
            "use-case.fulfills"));
        Assert.True(HasEdge(
            Arr(details["rule/loan.one-loan-per-copy"], "out"),
            "use-case/lending.borrow-copy",
            "rule.governs"));
        Assert.True(HasEdge(
            Arr(details["rule/loan.late-fee"], "out"),
            "use-case/lending.borrow-copy",
            "rule.governs"));
        Assert.True(HasEdge(
            Arr(details["requirement/self-checkout.max-wait"], "out"),
            "feature/self-checkout",
            "requirement.basedOn"));
        Assert.True(HasEdge(
            Arr(details["feature/self-checkout"], "out"),
            "goal/faster-borrowing",
            "feature.advances"));
        Assert.True(HasEdge(
            Arr(details["goal/faster-borrowing"], "in"),
            "feature/self-checkout",
            "feature.advances"));
    }

    /// <summary>A page's entries are its children in the outline, not links: the page's results field adds no edge.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void PageEntriesAreChildrenNotLinks()
    {
        using var temp = TestCli.Temp("book-views");
        var model = BookTestBooks.LoadFixture("Book/review.json");
        var useCase = model["records"]!.AsArray().OfType<JsonObject>().Single(record => Str(record, "id") == "use-case/lending.borrow-copy");
        Obj(useCase, "fields")["results"] = new JsonArray(new JsonObject { ["id"] = "result/borrow-copy.borrowed" });
        BookTestBooks.Write(model, temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        Assert.DoesNotContain(
            Arr(details["use-case/lending.borrow-copy"], "out").OfType<JsonObject>(),
            edge => (Str(edge, "key") ?? "").StartsWith("use-case.results", StringComparison.Ordinal));
        Assert.DoesNotContain(
            Arr(details["result/borrow-copy.borrowed"], "in").OfType<JsonObject>(),
            edge => (Str(edge, "key") ?? "").StartsWith("use-case.results", StringComparison.Ordinal));
    }

    /// <summary>Every edge key resolves to a Links table phrase in the lexicon, in both directions.</summary>
    /// <proves>litespec/core/model#name-book-labels-with-litespec-terms</proves>
    [Fact]
    public void ConnectionSentencesResolveFromLexiconPhrases()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var data = Path.Combine(temp.Path, "data");
        var details = ReadRecords(data);
        var links = ReadShard(Path.Combine(data, "lexicon.js"), "lexicon")["links"]!.AsArray();

        Assert.Equal(("serves", "is served by"), Phrases(links, "serves", "use-case"));
        Assert.Equal(("serves", "is served by"), Phrases(links, "serves", "flow"));
        Assert.Equal(("advances", "is advanced by"), Phrases(links, "advances", "feature"));
        Assert.Equal(("is based on", "is a basis for"), Phrases(links, "basedOn", "requirement"));
        Assert.Equal(("solves", "is solved by"), Phrases(links, "solves", "flow"));
        Assert.Equal(("fulfills", "is fulfilled by"), Phrases(links, "fulfills", "use-case"));
        Assert.Equal(("is taken by", "takes"), Phrases(links, "actor", "flow"));
        Assert.Equal(("is triggered by", "triggers"), Phrases(links, "triggeredBy", "reaction"));

        // Each edge key below joins to its row by the field after the carrier prefix.
        // A nested key joins when a row names the key or its longest dotted prefix.
        var eventReaction = details.Keys.First(id =>
            Str(details[id], "type") == "reaction"
            && HasEdge(Arr(details[id], "out"), "domain-event/loan.loan-due", "reaction.triggeredBy"));
        Assert.True(HasEdge(Arr(details["use-case/lending.borrow-copy"], "out"), "step/borrowing.borrow-copy", "use-case.serves"));
        Assert.True(HasEdge(Arr(details["feature/self-checkout"], "out"), "goal/faster-borrowing", "feature.advances"));
        Assert.True(HasEdge(Arr(details["requirement/self-checkout.max-wait"], "out"), "feature/self-checkout", "requirement.basedOn"));
        Assert.True(HasEdge(Arr(details["rule/loan.one-loan-per-copy"], "out"), "use-case/lending.borrow-copy", "rule.governs"));
        Assert.True(HasEdge(Arr(details["decision/self-checkout-kiosk"], "out"), "research/member-survey", "decision.basedOn"));
        Assert.True(HasEdge(Arr(details[eventReaction], "out"), "domain-event/loan.loan-due", "reaction.triggeredBy"));
        Assert.True(HasEdge(Arr(details["flow/borrowing"], "out"), "actor/member", "flow.actor"));
        foreach (var (key, carrier) in new[]
        {
            ("use-case.serves", "use-case"),
            ("feature.advances", "feature"),
            ("requirement.basedOn", "requirement"),
            ("rule.governs", "rule"),
            ("decision.basedOn", "decision"),
            ("reaction.triggeredBy", "reaction"),
            ("flow.actor", "flow"),
        })
        {
            var bare = key[(carrier.Length + 1)..];
            var row = links.OfType<JsonObject>().FirstOrDefault(link =>
                (Str(link, "field") == bare || (Str(link, "field") is { Length: > 0 } field && bare.StartsWith(field + ".", StringComparison.Ordinal)))
                && link["carriers"]!.AsArray().Any(node => node!.GetValue<string>() == carrier));
            Assert.True(row is not null, $"No lexicon row joins edge key {key}.");
            Assert.True((Str(row, "forward") ?? "").Length > 0);
            Assert.True((Str(row, "inverse") ?? "").Length > 0);
        }
    }

    /// <summary>A goal traces through features and requirements to the met state; a goal no feature serves has no incoming advances.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void GoalTraceReachesMetRequirements()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        Assert.True(HasEdge(
            Arr(details["goal/faster-borrowing"], "in"), "feature/self-checkout", "feature.advances"));
        foreach (var id in new[]
        {
            "requirement/self-checkout.max-wait",
            "requirement/self-checkout.copy-shelf-home",
            "requirement/self-checkout.late-fee",
        })
        {
            Assert.True(HasEdge(Arr(details["feature/self-checkout"], "in"), id, "requirement.basedOn"));
        }

        Assert.True(BoolOf(Obj(details["requirement/self-checkout.copy-shelf-home"], "machine")["met"]));
        Assert.False(BoolOf(Obj(details["requirement/self-checkout.max-wait"], "machine")["met"]));

        var quiet = Arr(details["goal/quiet-study"], "in").OfType<JsonObject>().ToList();
        Assert.DoesNotContain(quiet, edge => Str(edge, "key") == "feature.advances");
    }

    /// <summary>Findings sit on their records, open and known apart, with the waiver waives and expiry.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void FindingsSitOnTheirRecordsWithWaiverExpiry()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTruthTests.ModelWithEmbeddedFindings(), temp.Path, temp.Path);
        var data = Path.Combine(temp.Path, "data");

        var details = ReadRecords(data);
        var open = Arr(details["use-case/lending.return-copy"], "findings");
        Assert.Single(open);
        Assert.Equal("use-case-unimplemented", Str(open[0]!.AsObject(), "code"));
        Assert.False(BoolOf(open[0]!.AsObject()["covered"]));
        var known = Arr(details["flow/borrowing"], "findings");
        Assert.Single(known);
        Assert.True(BoolOf(known[0]!.AsObject()["covered"]));

        var waiver = details.Values.First(detail => Str(detail, "type") == "waiver");
        Assert.True(Arr(Obj(waiver, "fields"), "waives").Count > 0);
        Assert.True((Str(Obj(waiver, "fields"), "expiresOn") ?? "").Length > 0);
    }

    /// <summary>A rule detail states its kind, what it governs and refuses, and its proof.</summary>
    /// <proves>litespec/core/model#show-only-computed-judgments-in-the-book</proves>
    [Fact]
    public void RuleDetailCarriesKindGovernsAndRefusal()
    {
        using var temp = TestCli.Temp("book-views");
        BookTestBooks.Write(BookTestBooks.LoadFixture("Book/review.json"), temp.Path, temp.Path);
        var details = ReadRecords(Path.Combine(temp.Path, "data"));
        var invariant = details["rule/loan.one-loan-per-copy"];
        Assert.Equal("invariant", Str(Obj(invariant, "fields"), "kind"));
        Assert.Equal("unproved", Str(Obj(invariant, "proof"), "state"));
        Assert.True(HasEdge(Arr(invariant, "out"), "use-case/lending.borrow-copy", "rule.governs"));
        Assert.True(HasEdge(Arr(invariant, "out"), "requirement/self-checkout.copy-shelf-home", "rule.fulfills"));
        Assert.True(HasEdge(Arr(invariant, "out"), "result/borrow-copy.copy-unavailable", "rule.refusal"));

        var calculation = details["rule/loan.late-fee"];
        Assert.Equal("calculation", Str(Obj(calculation, "fields"), "kind"));
        Assert.Equal("unproved", Str(Obj(calculation, "proof"), "state"));
        Assert.True(HasEdge(Arr(calculation, "out"), "use-case/lending.borrow-copy", "rule.governs"));

        var governed = Arr(details["use-case/lending.borrow-copy"], "in").OfType<JsonObject>().ToList();
        Assert.Contains(governed, edge => Str(edge, "id") == "rule/loan.one-loan-per-copy" && Str(edge, "key") == "rule.governs");
        Assert.Contains(governed, edge => Str(edge, "id") == "rule/loan.late-fee" && Str(edge, "key") == "rule.governs");
        var examples = Arr(Obj(details["scenario/borrow-copy.borrowing-an-available-copy-succeeds"], "fields"), "examples");
        Assert.Equal(2, examples.Count);
    }

    /// <summary>Whether a product-parented type tops its own layer instead of nesting under the product.</summary>
    /// <param name="type">The record type to classify, or null when the node has no type.</param>
    /// <returns>True when the type starts its own outline layer. A feature naming solved problems nests under each problem instead.</returns>
    internal static bool TopsItsLayer(string? type) =>
        type is "module" or "rulebook" or "role" or "entry-point" or "external-system" or "runbook"
            or "waiver" or "term" or "goal" or "direction" or "problem" or "feature"
            or "requirement" or "constraint" or "decision" or "research" or "flow"
            or "actor" or "rule" or "cast";

    /// <summary>The result a scenario shows, from its outgoing result edge, or null when it shows none.</summary>
    /// <param name="detail">The scenario detail whose outgoing edges are read.</param>
    /// <returns>The shown result identifier, or null when the detail holds no result edge.</returns>
    internal static string? ResultOf(JsonObject detail)
    {
        foreach (var edge in detail["out"] as JsonArray ?? new JsonArray())
        {
            if (edge is JsonObject link && Str(link, "key") == "scenario.result")
            {
                return Str(link, "id");
            }
        }

        return null;
    }

    /// <summary>The forward and inverse phrases of one link row for one carrier type.</summary>
    /// <param name="links">The lexicon link rows to search.</param>
    /// <param name="field">The link field whose phrases are read.</param>
    /// <param name="carrier">The carrier type whose row is read.</param>
    /// <returns>The forward and inverse phrases, each null when the row omits it.</returns>
    internal static (string? Forward, string? Inverse) Phrases(JsonArray links, string field, string carrier)
    {
        var row = links.OfType<JsonObject>().First(link =>
            Str(link, "field") == field
            && link["carriers"]!.AsArray().Any(node => node!.GetValue<string>() == carrier));
        return (Str(row, "forward"), Str(row, "inverse"));
    }

    internal static JsonObject ReadShard(string path, string key)
    {
        var text = File.ReadAllText(path);
        var prefix = $"BookData.put(\"{key}\", ";
        Assert.StartsWith(prefix, text, StringComparison.Ordinal);
        Assert.EndsWith(");\n", text, StringComparison.Ordinal);
        return JsonNode.Parse(text[prefix.Length..^3])!.AsObject();
    }

    internal static JsonArray ReadShardArray(string path, string key)
    {
        var text = File.ReadAllText(path);
        var prefix = $"BookData.put(\"{key}\", ";
        Assert.StartsWith(prefix, text, StringComparison.Ordinal);
        Assert.EndsWith(");\n", text, StringComparison.Ordinal);
        return JsonNode.Parse(text[prefix.Length..^3])!.AsArray();
    }

    internal static Dictionary<string, JsonObject> ReadRecords(string dataDir)
    {
        var details = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var file in Directory.GetFiles(dataDir, "records-*.js").OrderBy(path => path, StringComparer.Ordinal))
        {
            var shard = ReadShard(file, Path.GetFileNameWithoutExtension(file));
            foreach (var pair in shard)
            {
                details[pair.Key] = pair.Value!.AsObject();
            }
        }

        return details;
    }

    internal static List<string> ReadSearchIds(string dataDir) =>
        ReadSearchRows(dataDir).Select(row => row[0]).ToList();

    internal static List<string[]> ReadSearchRows(string dataDir)
    {
        var rows = new List<string[]>();
        foreach (var file in Directory.GetFiles(dataDir, "search-*.js").OrderBy(path => path, StringComparer.Ordinal))
        {
            foreach (var row in ReadShardArray(file, Path.GetFileNameWithoutExtension(file)).OfType<JsonArray>())
            {
                rows.Add(row.Select(cell => cell!.GetValue<string>()).ToArray());
            }
        }

        return rows;
    }

    internal static List<JsonObject> ReadOutlineTops(string dataDir, JsonObject manifest)
    {
        var tops = new List<JsonObject>();
        foreach (var layer in manifest["layers"]!.AsArray().OfType<JsonObject>())
        {
            foreach (var key in layer["outline"]!.AsArray().Select(node => node!.GetValue<string>()))
            {
                tops.AddRange(ReadShardArray(Path.Combine(dataDir, key + ".js"), key).OfType<JsonObject>());
            }
        }

        return tops;
    }

    /// <summary>The nearest enclosing record ancestor per record id, walking through groups.</summary>
    /// <param name="tops">The outline top nodes to walk.</param>
    /// <returns>The nearest record ancestor id per node id, null for top nodes.</returns>
    internal static Dictionary<string, string?> AncestorsOf(List<JsonObject> tops)
    {
        var ancestors = new Dictionary<string, string?>(StringComparer.Ordinal);
        void Walk(JsonObject node, string? ancestor)
        {
            var id = Str(node, "id") ?? "";
            var next = Str(node, "kind") == "record" ? id : ancestor;
            if (Str(node, "kind") == "record")
            {
                Assert.False(ancestors.ContainsKey(id), $"{id} is placed twice in the outline.");
                ancestors[id] = ancestor;
            }

            foreach (var child in node["children"]!.AsArray().OfType<JsonObject>())
            {
                Walk(child, next);
            }
        }

        foreach (var top in tops)
        {
            Walk(top, null);
        }

        return ancestors;
    }

    internal static JsonObject FindNode(List<JsonObject> tops, string id)
    {
        var found = TryFindNode(tops, id);
        Assert.True(found is not null, $"No outline node for {id}.");
        return found!;
    }

    internal static JsonObject? TryFindNode(List<JsonObject> tops, string id)
    {
        JsonObject? found = null;
        void Walk(JsonObject node)
        {
            if (Str(node, "id") == id)
            {
                found = node;
            }

            foreach (var child in node["children"]!.AsArray().OfType<JsonObject>())
            {
                Walk(child);
            }
        }

        foreach (var top in tops)
        {
            Walk(top);
        }

        return found;
    }

    /// <summary>The exact outline parent per node id, for every kind of node.</summary>
    /// <param name="tops">The outline top nodes to walk.</param>
    /// <returns>The parent node id per node id, null for top nodes.</returns>
    internal static Dictionary<string, string?> ParentsOf(List<JsonObject> tops)
    {
        var parents = new Dictionary<string, string?>(StringComparer.Ordinal);
        void Walk(JsonObject node, string? parent)
        {
            parents[Str(node, "id") ?? ""] = parent;
            foreach (var child in node["children"]!.AsArray().OfType<JsonObject>())
            {
                Walk(child, Str(node, "id"));
            }
        }

        foreach (var top in tops)
        {
            Walk(top, null);
        }

        return parents;
    }

    internal static List<JsonObject> RecordsUnder(JsonObject node)
    {
        var records = new List<JsonObject>();
        void Walk(JsonObject current)
        {
            if (Str(current, "kind") == "record")
            {
                records.Add(current);
            }

            foreach (var child in current["children"]!.AsArray().OfType<JsonObject>())
            {
                Walk(child);
            }
        }

        Walk(node);
        return records;
    }

    /// <summary>The explanation HTML of a record detail: its intro and each section body, in order.</summary>
    /// <param name="detail">The record detail that holds the sections.</param>
    /// <returns>The intro HTML followed by each section body.</returns>
    internal static string BodyOf(JsonObject? detail)
    {
        var sections = detail?["sections"] as JsonObject;
        var bodies = (sections?["list"] as JsonArray ?? new JsonArray()).Select(item => Str(item as JsonObject, "html") ?? "");
        return (Str(sections, "intro") ?? "") + string.Concat(bodies);
    }

    internal static string? Str(JsonObject? obj, string name) =>
        obj?[name] is JsonValue scalar && scalar.TryGetValue<string>(out var text) ? text : null;

    internal static bool BoolOf(JsonNode? node) =>
        node is JsonValue scalar && scalar.TryGetValue<bool>(out var flag) && flag;

    internal static JsonObject Obj(JsonObject obj, string name) => obj[name] as JsonObject ?? new JsonObject();

    internal static JsonArray Arr(JsonObject obj, string name) => obj[name] as JsonArray ?? new JsonArray();

    internal static bool HasString(JsonArray list, string value)
    {
        foreach (var item in list)
        {
            if (item is JsonValue scalar && scalar.TryGetValue<string>(out var text) && text == value)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasEdge(JsonArray edges, string id, string key)
    {
        foreach (var edge in edges.OfType<JsonObject>())
        {
            if (Str(edge, "id") == id && Str(edge, "key") == key)
            {
                return true;
            }
        }

        return false;
    }
}
