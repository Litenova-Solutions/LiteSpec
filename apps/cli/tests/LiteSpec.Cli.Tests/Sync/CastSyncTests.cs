using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> emits deterministic, domain-agnostic cast files for .NET and Svelte.</summary>
public sealed class CastSyncTests
{
    /// <summary>Sync emits CastData.cs under #if DEBUG with development-shortcut and no seeds tags, and cast.ts with helpers.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "sync writes deterministic CastData.cs and cast.ts without seeds marks")]
    public void SyncWritesDeterministicCastFilesWithoutSeedsMarks()
    {
        using var temp = ModelFixture.Prepare("small");
        var projectPath = Path.Combine(temp.Path, ".litespec", "project.yaml");
        var projectYaml = File.ReadAllText(projectPath).Replace(
            "frontends: []",
            """
            frontends:
            - name: web
              path: apps/web
              platform: svelte
              ui:
                profile: application-balanced
            """,
            StringComparison.Ordinal);
        File.WriteAllText(
            projectPath,
            projectYaml + """

            sync:
            - kind: cast
              stack: dotnet
              path: deploy/Fixture.AppHost/Development
              namespace: Fixture.AppHost.Development
            - kind: cast
              stack: svelte
              path: apps/web/src/lib/app/dev
            """);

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

        var csPath = Path.Combine(temp.Path, "deploy", "Fixture.AppHost", "Development", "CastData.cs");
        var tsPath = Path.Combine(temp.Path, "apps", "web", "src", "lib", "app", "dev", "cast.ts");
        Assert.True(File.Exists(csPath), "CastData.cs created");
        Assert.True(File.Exists(tsPath), "cast.ts created");
        Assert.False(File.Exists(Path.Combine(temp.Path, "deploy", "Fixture.AppHost", "Development", "CastData.generated.cs")));

        var cs = File.ReadAllText(csPath);
        Assert.Contains("#if DEBUG", cs, StringComparison.Ordinal);
        Assert.Contains("#endif", cs, StringComparison.Ordinal);
        Assert.Contains("<development-shortcut>", cs, StringComparison.Ordinal);
        Assert.Contains("namespace Fixture.AppHost.Development;", cs, StringComparison.Ordinal);
        Assert.Contains("public const string? Today = \"2027-01-12\";", cs, StringComparison.Ordinal);
        Assert.Contains("public const string? TimeZone = \"Europe/Amsterdam\";", cs, StringComparison.Ordinal);
        Assert.Contains("public static readonly CastParty FixtureLibrary =", cs, StringComparison.Ordinal);
        Assert.Contains("new CastFact(\"term/branch-code\", \"LIB-01\")", cs, StringComparison.Ordinal);
        Assert.Contains("public string? Fact(string termId)", cs, StringComparison.Ordinal);
        Assert.Contains("public IReadOnlyList<string> FactsOf(string termId)", cs, StringComparison.Ordinal);
        Assert.Contains("public static readonly CastPerson AvaPatel =", cs, StringComparison.Ordinal);
        Assert.Contains("\"ava-patel\"", cs, StringComparison.Ordinal);
        Assert.Contains("public static readonly IReadOnlyList<CastPerson> All = [AvaPatel];", cs, StringComparison.Ordinal);
        Assert.Contains("public static readonly CastOccasion WinterBorrowing =", cs, StringComparison.Ordinal);
        Assert.Contains("12.50m", cs, StringComparison.Ordinal);
        Assert.Contains("14m", cs, StringComparison.Ordinal);
        Assert.Contains("10.5m", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("<seeds>", cs, StringComparison.Ordinal);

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

        // Modifying cast.ts triggers sync-drift.
        File.AppendAllText(tsPath, "// drift\n");
        var checkDrift = TestCli.Run("sync", "--root", temp.Path, "--check");
        Assert.Equal(1, checkDrift.Status);
        Assert.Contains("cast.ts", checkDrift.Stdout, StringComparison.Ordinal);

        // Re-sync restores clean state and placement check accepts apps/web/src/lib/app/dev.
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        var model = ModelBuilder.Build(ConsumerConfig.Load(temp.Path));
        var placementFindings = Checker.Check(model).Findings.Where(f => f.Code == "code-placement-drift").ToList();
        Assert.DoesNotContain(placementFindings, f => f.Path.Contains("dev", StringComparison.Ordinal));
    }

    /// <summary>Sync emits no cast files and does not crash when the project declares no cast record.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact(DisplayName = "sync writes no cast files when the project has no cast record")]
    public void SyncHandlesMissingCastSafely()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """

            sync:
            - kind: cast
              stack: dotnet
              path: deploy/Fixture.AppHost/Development
              namespace: Fixture.AppHost.Development
            - kind: cast
              stack: svelte
              path: apps/web/src/lib/app/dev
            """);

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);
        Assert.False(File.Exists(Path.Combine(temp.Path, "deploy", "Fixture.AppHost", "Development", "CastData.cs")));
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "web", "src", "lib", "app", "dev", "cast.ts")));
    }
}
