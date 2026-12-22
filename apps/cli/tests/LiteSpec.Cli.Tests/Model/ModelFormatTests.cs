using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves record formatting rewrites record files into canonical form.</summary>
public sealed class ModelFormatTests
{
    /// <summary>Format on a canonical consumer rewrites nothing and exits 0.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void FormatCanonicalConsumerRewritesNothing()
    {
        using var consumer = WriteConsumer();
        var result = RunFormat(consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("0 files rewritten.", result.Output);
    }

    /// <summary>Format rewrites a record file standing outside canonical form.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void FormatRewritesANonCanonicalRecordFile()
    {
        using var consumer = WriteConsumer();
        var path = RecordPath(consumer.Path);
        var canonical = File.ReadAllText(path);
        File.WriteAllText(path, Uncanonically(canonical));

        var result = RunFormat(consumer.Path);

        Assert.Equal(0, result.Status);
        Assert.Contains("brief.yaml", result.Output);
        Assert.Contains("1 files rewritten.", result.Output);
        Assert.Equal(canonical, File.ReadAllText(path));
    }

    /// <summary>Format --check lists the files it would rewrite and exits 1 without writing.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void FormatCheckListsWouldChangeAndWritesNothing()
    {
        using var consumer = WriteConsumer();
        var path = RecordPath(consumer.Path);
        File.WriteAllText(path, Uncanonically(File.ReadAllText(path)));
        var before = File.ReadAllText(path);

        var result = RunFormat(consumer.Path, check: true);

        Assert.Equal(1, result.Status);
        Assert.Contains("brief.yaml", result.Output);
        Assert.Contains("1 files would change.", result.Output);
        Assert.Equal(before, File.ReadAllText(path));
    }

    /// <summary>Format exits 2 and names the record file that does not parse.</summary>
    /// <proves>litespec/core/model#compute-proof-statuses-in-the-builder</proves>
    [Fact]
    public void FormatInvalidFileExits2()
    {
        using var consumer = WriteConsumer();
        File.WriteAllText(
            Path.Combine(consumer.Path, ".litespec", "product", "broken.yaml"),
            "type: product\nid: [unclosed\n");

        var result = RunFormat(consumer.Path);

        Assert.Equal(2, result.Status);
        Assert.Contains("broken.yaml", result.Output);
        Assert.Contains("does not parse.", result.Output);
        Assert.Contains("0 files rewritten.", result.Output);
    }

    /// <summary>Runs record formatting in-process, capturing the exit code and both output streams.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="check">Whether to list the files that would change without writing.</param>
    /// <returns>The exit code and the two output streams of the run.</returns>
    static CliResult RunFormat(string root, bool check = false)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LITESPEC_HOME"] = TestCli.Repository,
            ["CI"] = "",
        };
        using var homeScope = LiteSpecHome.UseOverride(TestCli.Repository);
        var run = new CliRun(TextWriter.Synchronized(output), TextWriter.Synchronized(error), TestCli.Repository, variables);
        string[] args = check ? ["format", "--root", root, "--check"] : ["format", "--root", root];
        var status = CliHost.Run(run, () => LiteSpec.Cli.Model.ModelCommand.Run(args));
        output.Flush();
        error.Flush();
        return new CliResult(status, output.ToString(), error.ToString());
    }

    /// <summary>The record file of the written consumer.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <returns>The record file's full path.</returns>
    static string RecordPath(string root) =>
        Path.Combine(root, ".litespec", "product", "brief.yaml");

    /// <summary>The canonical text with its first two lines swapped: still YAML, outside canonical form.</summary>
    /// <param name="canonical">The canonical record file text.</param>
    /// <returns>The swapped text.</returns>
    static string Uncanonically(string canonical)
    {
        var lines = canonical.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        return string.Join('\n', [lines[1], lines[0], .. lines[2..]]);
    }

    static TempFolder WriteConsumer()
    {
        var temp = TestCli.Temp("model-format");

        try
        {
            File.WriteAllText(
                Path.Combine(temp.Path, ".litespec/project.yaml"),
                """
                {"project": {"name": "Format Fixture"}, "size": "small", "shape": "server",
                  "stacks": ["dotnet"], "layers": {"intent": "litespec", "behavior": "litespec", "implementation": "litespec", "proof": "litespec"}, "reviewedLiteSpecVersion": "7.0.0",
                  "frontends": [], "paths": {"docs": ".litespec", "glossary": ".litespec/glossary.yaml", "testRoots": []}}
                """);
            TestRecords.Write(temp.Path, ".litespec/product/brief.yaml", """
                {
                  "type": "product",
                  "id": "product/library",
                  "title": "Library",
                  "boundary": "The library lends copies and tracks holds.",
                  "addresses": ["actor/reader"]
                }
                """);

            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }
}
