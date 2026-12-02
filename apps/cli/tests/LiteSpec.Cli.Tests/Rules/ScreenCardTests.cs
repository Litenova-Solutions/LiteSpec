using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Rules;

/// <summary>Proves <c>litespec rules</c> prints the screen card for a route or a screen.</summary>
public sealed class ScreenCardTests
{
    /// <summary>A screen on the small fixture's loans query, written into the prepared copy.</summary>
    const string ScreenId = "screen/library-app.loans";

    /// <summary>A custom page type screen on the same fixture, written into the prepared copy.</summary>
    const string CustomScreenId = "screen/library-app.reading-room";

    /// <summary>Copies the small fixture to a fresh temporary folder with both screens added.</summary>
    /// <returns>The temp folder holding the prepared fixture; the caller deletes it.</returns>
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

    /// <summary>Writes one screen record into the prepared fixture copy.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="name">The screen file name without its extension.</param>
    /// <param name="yaml">The screen record text.</param>
    static void WriteScreen(string root, string name, string yaml)
    {
        var folder = Path.Combine(root, ".litespec", "behavior", "entry-points", "library-app", "screens", name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, name + ".yaml"), yaml);
    }

    /// <summary>Rules for a screen prints the screen card: the record, its page type definition and the regions it fills.</summary>
    [Fact]
    public void RulesForScreenPrintsRecordPageTypeAndFilledRegions()
    {
        using var prepared = Prepare();
        var result = TestCli.Run("rules", "--root", prepared.Path, ScreenId);

        Assert.Equal(0, result.Status);
        Assert.Contains($"Screen: {ScreenId} - Loans", result.Output, StringComparison.Ordinal);
        Assert.Contains("Page type ListPage", result.Output, StringComparison.Ordinal);
        Assert.Contains("Which items are there", result.Output, StringComparison.Ordinal);
        Assert.Contains("query (listQuery, required): use-case/lending.list-loans", result.Output, StringComparison.Ordinal);
        Assert.Contains("columns (outputFields", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("- query (", result.Output, StringComparison.Ordinal);
        Assert.Contains("No loans are on record.", result.Output, StringComparison.Ordinal);
    }

    /// <summary>Rules for a custom page type screen prints its local regions and its reason.</summary>
    [Fact]
    public void RulesForCustomScreenPrintsLocalRegionsAndReason()
    {
        using var prepared = Prepare();
        var result = TestCli.Run("rules", "--root", prepared.Path, CustomScreenId);

        Assert.Equal(0, result.Status);
        Assert.Contains("Page type custom (width wide):", result.Output, StringComparison.Ordinal);
        Assert.Contains("no standard page type puts a drawing first", result.Output, StringComparison.Ordinal);
        Assert.Contains("seatMap (drawing, component SeatMap):", result.Output, StringComparison.Ordinal);
        Assert.Contains("basket (outputFields, from use-case/lending.list-loans):", result.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Rules for a screen id with no record yet still lists the screen provisions, so an agent reads them
    ///     before writing the record, and prints no screen card because there is no record to restate.
    /// </summary>
    [Fact]
    public void RulesForScreenWithoutRecordPrintsNoScreenCard()
    {
        using var prepared = Prepare();
        var result = TestCli.Run("rules", "--root", prepared.Path, "screen/library-app.ghost");

        Assert.Equal(0, result.Status);
        Assert.DoesNotContain("Screen: screen/library-app.ghost", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Page type ", result.Output, StringComparison.Ordinal);
    }

    /// <summary>A ListPage screen on the loans query.</summary>
    const string ScreenYaml = """
        type: screen
        id: screen/library-app.loans
        title: Loans
        route: /loans
        job: The librarian scans the loans for one copy, opens it, or starts a new loan.
        offers:
        - use-case/lending.list-loans
        pageType: ListPage
        slots:
          query: use-case/lending.list-loans
          filters:
          - readerId
          columns:
          - field: copy
          - field: reader
          - field: dueDate
            as: date
          empty: No loans are on record.
        states:
        - name: Loading
          shows: The rows show as placeholders while the list loads.
        """;

    /// <summary>A custom page type screen with a local layout.</summary>
    const string CustomScreenYaml = """
        type: screen
        id: screen/library-app.reading-room
        title: Reading Room
        route: /reading-room
        job: The reader chooses a seat on the map and confirms the booking.
        offers:
        - use-case/lending.list-loans
        pageType: custom
        why: Choosing a seat needs the seat map beside the booking summary, and no standard page type puts a drawing first.
        custom:
          width: wide
          regions:
          - name: seatMap
            holds: drawing
            component: SeatMap
          - name: basket
            holds: outputFields
            from: use-case/lending.list-loans
            fields: [copy, reader]
        slots:
          seatMap: The seat map drawing.
          basket:
          - field: copy
          - field: reader
        states:
        - name: Loading
          shows: The seat map shows as placeholders while the seats load.
        """;
}
