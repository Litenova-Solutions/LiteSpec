using System.Text.Json.Nodes;
using LiteSpec.Cli.Book;
using LiteSpec.Cli.Book.Lexicon;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Writes a book in-process from a parsed model, through the same writer the command uses.</summary>
static class BookTestBooks
{
    /// <summary>The lexicon of the carried release, loaded once for every book write of the suite.</summary>
    static readonly Lazy<BookLexicon> Lexicon = new(() => BookLexicon.Load(TestCli.Repository));

    /// <summary>Loads a frozen model fixture as a parsed model object.</summary>
    /// <param name="relative">The fixture path with forward-slash segments.</param>
    /// <returns>The parsed model object.</returns>
    public static JsonObject LoadFixture(string relative) =>
        (JsonObject)RecordText.Read(TestCli.Fixture(relative))!;

    /// <summary>Writes the book for a parsed model to the folder, with the carried release's own words.</summary>
    /// <param name="model">The parsed model object that holds the records array.</param>
    /// <param name="root">The consumer root for source links and captures.</param>
    /// <param name="outDir">The folder to write the static site to.</param>
    /// <param name="editor">The editor link template, or null for the default template.</param>
    /// <param name="claims">The record layers the project claims, every layer with LiteSpec's practice by default.</param>
    /// <returns>The console line naming the output folder, the record count, the shard count and the unplaced ids.</returns>
    public static string Write(JsonObject model, string root, string outDir, string? editor = null, LayerClaims? claims = null)
    {
        var links = BookBuild.FillLinks(editor ?? BookBuild.LiveLinks, root, "HEAD");
        var build = BookSiteBuilder.Build(
            BookStores.WithIntentCoverage(model),
            root,
            Lexicon.Value,
            links,
            claims ?? LayerClaims.All,
            "2026-01-01T00:00:00.000Z");
        build.Site.WriteTo(outDir);
        return BookSiteBuilder.Summary(build, outDir);
    }
}
