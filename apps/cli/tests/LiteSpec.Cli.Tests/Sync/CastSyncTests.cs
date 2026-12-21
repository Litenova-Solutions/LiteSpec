using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> emits deterministic, domain-agnostic cast files for .NET and Svelte.</summary>
public sealed class CastSyncTests
{
    /// <summary>Sync emits the sealed generated CastData.generated.cs under #if DEBUG with development-shortcut and no seeds tags, the collect path emits one standalone single-type file per cast record and collection, and cast.generated.ts carries the helpers.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "sync writes deterministic standalone cast files and cast.generated.ts without seeds marks")]
    public void SyncWritesDeterministicCastFilesWithoutSeedsMarks()
    {
        using var temp = ModelFixture.Prepare("small");
        var projectPath = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var projectYaml = File.ReadAllText(projectPath)
            .Replace("- dotnet\n", "- dotnet\n- svelte\n", StringComparison.Ordinal)
            .Replace(
            "frontends: []",
            """
            frontends:
            - name: web
              path: apps/web
              platform: svelte
              ui:
                profile: application-balanced
              client:
                contract: packages/api/openapi.json
                generated: packages/api/src/generated
            """,
            StringComparison.Ordinal);
        File.WriteAllText(projectPath, projectYaml);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "glossary.yaml"),
            """
            type: glossary
            id: glossary/fixture
            title: Fixture Glossary
            terms:
            - term: term/branch-code
              meaning: Code of a library branch.
            - term: term/fine-rate
              meaning: Daily late fine rate.
            """);

        File.WriteAllText(
            Path.Combine(temp.Path, ".litespec", "cast.yaml"),
            """
            type: cast
            id: cast/fixture-library
            title: Fixture Library Cast
            summary: A test library cast.
            today: 2027-01-12
            timeZone: Europe/Amsterdam
            parties:
            - type: party
              id: party/fixture-library
              name: Fixture Library
              uses: product
              description: Main lending library.
              facts:
              - term: term/branch-code
                value: LIB-01
            people:
            - type: person
              id: person/ava-patel
              name: Ava Patel
              actor: actor/reader
              party: party/fixture-library
              email: ava@fixture-library.example
              does: Borrows books.
            occasions:
            - type: occasion
              id: occasion/winter-borrowing
              title: Winter Borrowing
              occursOn: 2027-01-10
              place: Main desk
              involves:
              - person/ava-patel
              - party/fixture-library
              scene: Ava borrows a reference book.
            figures:
            - type: figure
              id: figure/late-fee
              title: Late Fee
              term: term/fine-rate
              value:
                money:
                  amount: '12.50'
                  currency: EUR
            - type: figure
              id: figure/loan-days
              title: Loan Days
              value:
                quantity:
                  amount: '14'
                  unit: days
            - type: figure
              id: figure/discount-rate
              title: Discount Rate
              value:
                percentage: '10.5'
            - type: figure
              id: figure/due-date
              title: Due Date
              value:
                date: '2027-01-26'
            - type: figure
              id: figure/copy-count
              title: Copy Count
              value:
                count: 3
            - type: figure
              id: figure/shelf-label
              title: Shelf Label
              value:
                text: A-12
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(0, result.Status);

        var csPath = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http", "CastData.generated.cs");
        var tsPath = Path.Combine(temp.Path, "apps", "web", "src", "lib", "app", "dev", "cast.generated.ts");
        Assert.True(File.Exists(csPath), "CastData.generated.cs created");
        Assert.True(File.Exists(tsPath), "cast.generated.ts created");

        var cs = File.ReadAllText(csPath);
        Assert.Contains("#if DEBUG", cs, StringComparison.Ordinal);
        Assert.Contains("#endif", cs, StringComparison.Ordinal);
        Assert.Contains("<development-shortcut>", cs, StringComparison.Ordinal);
        Assert.Contains("namespace Library.Platform.Http;", cs, StringComparison.Ordinal);
        Assert.Contains("public static class CastData", cs, StringComparison.Ordinal);
        Assert.Contains("<follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("internal static class CastData", cs, StringComparison.Ordinal);
        Assert.Contains("public const string? Today = \"2027-01-12\";", cs, StringComparison.Ordinal);
        Assert.Contains("public const string? TimeZone = \"Europe/Amsterdam\";", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("sealed record", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("static class Parties", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("static class People", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("static class Occasions", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("static class Figures", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("<seeds>", cs, StringComparison.Ordinal);

        // The collect path emits one standalone file per cast type, each holding exactly its one top-level type and no nested type.
        var modelForCast = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var castRecord = modelForCast.Records.First(record => record.Type == "cast" && !record.Derived);
        var castFolder = Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http");
        var castFiles = CastRenderer.CollectDotnet(castRecord, modelForCast, "Library.Platform.Http", castFolder);
        Assert.Equal(
            new[]
            {
                "CastData.generated.cs",
                "CastFact.generated.cs",
                "CastParty.generated.cs",
                "CastPerson.generated.cs",
                "CastOccasion.generated.cs",
                "CastFigure.generated.cs",
                "CastParties.generated.cs",
                "CastPeople.generated.cs",
                "CastOccasions.generated.cs",
                "CastFigures.generated.cs",
            },
            castFiles.Select(file => Path.GetFileName(file.AbsolutePath)).ToArray());

        string ContentOf(string fileName) =>
            castFiles.Single(file => string.Equals(Path.GetFileName(file.AbsolutePath), fileName, StringComparison.Ordinal)).Content;

        Assert.Contains("public sealed class CastFact\n{", ContentOf("CastFact.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("public string Term { get; init; }", ContentOf("CastFact.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("public string Value { get; init; }", ContentOf("CastFact.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("<follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>", ContentOf("CastFact.generated.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("internal sealed record CastFact", ContentOf("CastFact.generated.cs"), StringComparison.Ordinal);

        var castParty = ContentOf("CastParty.generated.cs");
        Assert.Contains("public sealed class CastParty\n{", castParty, StringComparison.Ordinal);
        Assert.Contains("public IReadOnlyList<CastFact> Facts { get; init; }", castParty, StringComparison.Ordinal);
        Assert.DoesNotContain("internal sealed record CastParty", castParty, StringComparison.Ordinal);
        Assert.Contains("public string? Fact(string termId)", castParty, StringComparison.Ordinal);
        Assert.Contains("public IReadOnlyList<string> FactsOf(string termId)", castParty, StringComparison.Ordinal);
        Assert.Contains("public sealed class CastPerson\n{", ContentOf("CastPerson.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("public string? PartyId { get; init; }", ContentOf("CastPerson.generated.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("internal sealed record", ContentOf("CastPerson.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("public sealed class CastOccasion\n{", ContentOf("CastOccasion.generated.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("internal sealed record", ContentOf("CastOccasion.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("public sealed class CastFigure\n{", ContentOf("CastFigure.generated.cs"), StringComparison.Ordinal);
        Assert.Contains("public decimal? Amount { get; init; }", ContentOf("CastFigure.generated.cs"), StringComparison.Ordinal);
        Assert.DoesNotContain("internal sealed record", ContentOf("CastFigure.generated.cs"), StringComparison.Ordinal);

        var castParties = ContentOf("CastParties.generated.cs");
        Assert.Contains("public static class CastParties", castParties, StringComparison.Ordinal);
        Assert.Contains("public static readonly CastParty FixtureLibrary =", castParties, StringComparison.Ordinal);
        Assert.Contains("new CastFact(\"term/branch-code\", \"LIB-01\")", castParties, StringComparison.Ordinal);

        var castPeople = ContentOf("CastPeople.generated.cs");
        Assert.Contains("public static class CastPeople", castPeople, StringComparison.Ordinal);
        Assert.Contains("public static readonly CastPerson AvaPatel =", castPeople, StringComparison.Ordinal);
        Assert.Contains("\"ava-patel\"", castPeople, StringComparison.Ordinal);
        Assert.Contains("public static readonly IReadOnlyList<CastPerson> All = [AvaPatel];", castPeople, StringComparison.Ordinal);

        var castOccasions = ContentOf("CastOccasions.generated.cs");
        Assert.Contains("public static class CastOccasions", castOccasions, StringComparison.Ordinal);
        Assert.Contains("public static readonly CastOccasion WinterBorrowing =", castOccasions, StringComparison.Ordinal);

        var castFigures = ContentOf("CastFigures.generated.cs");
        Assert.Contains("public static class CastFigures", castFigures, StringComparison.Ordinal);
        Assert.Contains("12.50m", castFigures, StringComparison.Ordinal);
        Assert.Contains("14m", castFigures, StringComparison.Ordinal);
        Assert.Contains("10.5m", castFigures, StringComparison.Ordinal);

        foreach (var castFile in castFiles)
        {
            Assert.Contains("#if DEBUG", castFile.Content, StringComparison.Ordinal);
            Assert.Contains("<development-shortcut>", castFile.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("static class Parties", castFile.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("static class People", castFile.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("static class Occasions", castFile.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("static class Figures", castFile.Content, StringComparison.Ordinal);
            Assert.DoesNotContain("<seeds>", castFile.Content, StringComparison.Ordinal);
        }

        var ts = File.ReadAllText(tsPath);
        Assert.Contains("export const castToday: string | null = \"2027-01-12\";", ts, StringComparison.Ordinal);
        Assert.Contains("export const castTimeZone: string | null = \"Europe/Amsterdam\";", ts, StringComparison.Ordinal);
        Assert.Contains("export const castParties =", ts, StringComparison.Ordinal);
        Assert.Contains("export const castPeople =", ts, StringComparison.Ordinal);
        Assert.Contains("export const castOccasions =", ts, StringComparison.Ordinal);
        Assert.Contains("export const castFigures =", ts, StringComparison.Ordinal);
        Assert.Contains("export function partyFact(", ts, StringComparison.Ordinal);
        Assert.Contains("export function partyFacts(", ts, StringComparison.Ordinal);
        Assert.DoesNotContain("litespec: seeds", ts, StringComparison.Ordinal);

        // Second run is deterministic and --check passes cleanly.
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);

        // Modifying cast.generated.ts triggers sync-drift.
        File.AppendAllText(tsPath, "// drift\n");
        var checkDrift = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, checkDrift.Status);
        Assert.Contains("cast.generated.ts", checkDrift.Stdout, StringComparison.Ordinal);

        // Re-sync restores clean state and placement check accepts apps/web/src/lib/app/dev.
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var placementFindings = Checker.Check(model).Findings.Where(f => f.Code == "code-placement-drift").ToList();
        Assert.DoesNotContain(placementFindings, f => f.Path.Contains("dev", StringComparison.Ordinal));
    }

    /// <summary>A cast figures render with many entries wraps the <c>All</c> list one entry per line, so no generated line runs long.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "cast figures wraps a long All list one entry per line")]
    public void CastFiguresRenderWrapsLongAllList()
    {
        var figures = Enumerable.Range(1, 60)
            .Select(index => new Record
            {
                Type = "figure",
                Id = $"figure/figure-{index:D2}",
                Raw = JsonElement.Parse("""{"title": "Figure", "value": {"money": {"amount": "1.50", "currency": "EUR"}}}"""),
            })
            .ToList();

        var text = CastRenderer.RenderCastFiguresDotnet(figures, "Library.Platform.Http");

        Assert.Contains("public static class CastFigures", text, StringComparison.Ordinal);
        Assert.Contains("public static readonly IReadOnlyList<CastFigure> All =\n    [\n        Figure01,\n        Figure02,", text, StringComparison.Ordinal);
        Assert.Contains("        Figure60,\n    ];", text, StringComparison.Ordinal);
        Assert.All(text.Split('\n'), line => Assert.True(line.Length <= 140, line));
    }

    /// <summary>Sync emits no cast files and does not crash when the project declares no cast record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "sync writes no cast files when the project has no cast record")]
    public void SyncHandlesMissingCastSafely()
    {
        using var temp = ModelFixture.Prepare("small");

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http", "CastData.generated.cs")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http", "CastFact.generated.cs")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http", "CastParty.generated.cs")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http", "CastParties.generated.cs")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Library.Platform", "Http", "CastPeople.generated.cs")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "web", "src", "lib", "app", "dev", "cast.generated.ts")));
    }
}
