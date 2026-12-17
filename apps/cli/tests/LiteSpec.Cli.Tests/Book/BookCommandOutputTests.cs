using System.Text.Json.Nodes;
using static LiteSpec.Cli.Tests.Book.BookCommandTests;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Book;

/// <summary>Proves <c>litespec book</c> reports unwritable output and broken carried pages in a fixture consumer.</summary>
public sealed class BookCommandOutputTests
{
    /// <summary>
    ///     The consumer root defaults to the consumer found from the working directory. The book has no
    ///     default output folder: without --out it serves live, so every run here names --out.
    /// </summary>
    /// <proves>litespec/core/model#point-every-book-entry-to-its-source</proves>
    [Fact]
    public void RootDefaultsToTheConsumerFoundFromTheWorkingDirectory()
    {
        using var consumer = ModelFixture.Prepare("small");

        // No --root: the consumer is found by walking up from the working directory.
        // The filled template carries the found root, so the manifest shows it.
        using var temp = TestCli.Temp("book");
        var result = TestCli.Run(
            ["book", "--out", Path.Combine(temp.Path, "cwd-out"), "--links", "link:{root}|{path}:{line}"],
            workingDirectory: Path.Combine(consumer.Path, ".litespec", "behavior"));
        Assert.Equal(0, result.Status);

        // The operating system hands the CLI its working directory resolved, so on macOS a consumer under
        // /var arrives as /private/var. The reported root is the consumer folder when it carries the
        // consumer's own folder name and holds its project file, in either form.
        var manifest = ReadShard(Path.Combine(temp.Path, "cwd-out", "data", "manifest.js"), "manifest");
        var template = manifest["links"]!.GetValue<string>();
        Assert.StartsWith("link:", template, StringComparison.Ordinal);
        var found = template["link:".Length..template.IndexOf('|')];
        Assert.Equal(Path.GetFileName(Path.GetFullPath(consumer.Path)), Path.GetFileName(found));
        Assert.True(File.Exists(Path.Combine(found, ".litespec", "project.yaml")), $"The reported root '{found}' holds no project file.");
    }

    /// <summary>A root without a project file exits 2 and names the missing file, the usage error for a root that is not a consumer.</summary>
    /// <proves>litespec/core/model#organize-the-book-by-the-record-layers</proves>
    [Fact]
    public void BookWithoutProjectFileExits2()
    {
        using var temp = TestCli.Temp("book");
        var result = TestCli.Run("book", "--root", temp.Path);
        Assert.Equal(2, result.Status);
        Assert.Contains(".litespec/project.yaml", result.Output);
    }

    /// <summary>An unwritable output exits 1 and names the output folder.</summary>
    /// <proves>litespec/core/model#organize-the-book-by-the-record-layers</proves>
    [Fact]
    public void UnwritableOutputExits1()
    {
        using var consumer = ModelFixture.Prepare("small");
        using var temp = TestCli.Temp("book");
        var blocker = Path.Combine(temp.Path, "blocker");
        File.WriteAllText(blocker, "not a folder");
        var result = TestCli.Run("book", "--root", consumer.Path, "--out", blocker);
        Assert.Equal(1, result.Status);
        Assert.Contains(blocker, result.Output, StringComparison.Ordinal);
    }

    /// <summary>A carried LiteSpec page that lost its shape exits 2 and names the file.</summary>
    /// <proves>litespec/core/model#add-a-missing-fact-to-litespec-before-the-book-shows-it</proves>
    [Fact]
    public void BrokenCarriedPageExits2NamingTheFile()
    {
        using var consumer = ModelFixture.Prepare("small");
        using var temp = TestCli.Temp("book");
        using var home = TestCli.Temp("book-home");
        File.WriteAllText(Path.Combine(home.Path, "litespec.manifest.yaml"), """{"version":"7.0.0"}""");
        var result = TestCli.Run(
            ["book", "--root", consumer.Path, "--out", temp.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });
        Assert.Equal(2, result.Status);
        Assert.Contains("model.md", result.Output, StringComparison.Ordinal);
    }

    /// <summary>A missing carried LiteSpec release exits 2, like every other command.</summary>
    /// <proves>litespec/core/model#add-a-missing-fact-to-litespec-before-the-book-shows-it</proves>
    [Fact]
    public void MissingCarriedReleaseExits2()
    {
        using var consumer = ModelFixture.Prepare("small");
        using var temp = TestCli.Temp("book");
        using var home = TestCli.Temp("book-no-home");
        var result = TestCli.Run(
            ["book", "--root", consumer.Path, "--out", temp.Path],
            environment: new Dictionary<string, string> { ["LITESPEC_HOME"] = home.Path });
        Assert.Equal(2, result.Status);
        Assert.Contains("Cannot find the carried LiteSpec release", result.Output, StringComparison.Ordinal);
    }

    /// <summary>A --links template without {line}, or without {path}, is a usage error with exit 2.</summary>
    /// <proves>litespec/core/model#point-every-book-entry-to-its-source</proves>
    [Fact]
    public void LinksTemplateNeedsPathAndLine()
    {
        using var consumer = ModelFixture.Prepare("small");
        using var temp = TestCli.Temp("book-links");

        var noLine = TestCli.Run(
            "book", "--root", consumer.Path, "--out", temp.Path,
            "--links", "editor://open/{path}");
        Assert.Equal(2, noLine.Status);
        Assert.Contains("Option --links needs a template with {path} and {line}", noLine.Output, StringComparison.Ordinal);

        var noPath = TestCli.Run(
            "book", "--root", consumer.Path, "--out", temp.Path,
            "--links", "editor://open?line={line}");
        Assert.Equal(2, noPath.Status);
        Assert.Contains("Option --links needs a template with {path} and {line}", noPath.Output, StringComparison.Ordinal);
    }
}
