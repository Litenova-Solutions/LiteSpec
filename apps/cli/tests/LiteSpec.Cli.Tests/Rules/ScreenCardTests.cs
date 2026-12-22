using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> prints the behavioral screen card for a route or a screen.</summary>
public sealed class ScreenCardTests
{
    const string ScreenId = "screen/library-app.loans";
    const string CustomScreenId = "screen/library-app.reading-room";

    static TempFolder Prepare()
    {
        var prepared = ModelFixture.Prepare("small");
        try
        {
            WriteScreen(prepared.Path, "library-app.loans", ScreenYaml);
            WriteScreen(prepared.Path, "library-app.reading-room", CustomScreenYaml);
            return prepared;
        }
        catch
        {
            prepared.Dispose();
            throw;
        }
    }

    static void WriteScreen(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    /// <summary>Rules for a screen prints the screen card: identity, route, archetype, offers, and states.</summary>
    [Fact]
    public void RulesForScreenPrintsRecordArchetypeAndOffers()
    {
        using var prepared = Prepare();
        var result = TestCli.Run("record", "rules", "--root", prepared.Path, ScreenId);

        Assert.Equal(0, result.Status);
        Assert.Contains($"Screen: {ScreenId} - Loans", result.Output, StringComparison.Ordinal);
        Assert.Contains("archetype: list", result.Output, StringComparison.Ordinal);
        Assert.Contains("offers: use-case/lending.list-loans", result.Output, StringComparison.Ordinal);
        Assert.Contains("states: loading", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Rules for a custom archetype screen prints its archetype and job.</summary>
    [Fact]
    public void RulesForCustomScreenPrintsArchetypeAndJob()
    {
        using var prepared = Prepare();
        var result = TestCli.Run("record", "rules", "--root", prepared.Path, CustomScreenId);

        Assert.Equal(0, result.Status);
        Assert.Contains("archetype: custom", result.Output, StringComparison.Ordinal);
        Assert.Contains("offers: use-case/lending.list-loans", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Rules for a screen id with no record prints no screen card.</summary>
    [Fact]
    public void RulesForScreenWithoutRecordPrintsNoScreenCard()
    {
        using var prepared = Prepare();
        var result = TestCli.Run("record", "rules", "--root", prepared.Path, "screen/library-app.ghost");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Screen: screen/library-app.ghost", result.Output, StringComparison.Ordinal);
    }

    const string ScreenYaml = """
        type: screen
        id: screen/library-app.loans
        title: Loans
        route: /loans
        archetype: list
        job: The librarian scans the loans for one copy, opens it, or starts a new loan.
        offers:
        - use-case/lending.list-loans
        states:
        - name: loading
          shows: The rows show as placeholders while the list loads.
        """;

    const string CustomScreenYaml = """
        type: screen
        id: screen/library-app.reading-room
        title: Reading Room
        route: /reading-room
        archetype: custom
        job: The reader chooses a seat on the map and confirms the booking.
        offers:
        - use-case/lending.list-loans
        states:
        - name: loading
          shows: The seat map shows as placeholders while the seats load.
        """;
}
