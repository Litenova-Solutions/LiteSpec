using LiteSpec.Cli.Model.Checks.Review;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model;

/// <summary>Proves the review sources of one configuration are listed and parsed once and shared by every check.</summary>
public sealed class ReviewSourcesCacheTests
{
    /// <summary>Same Configuration Returns The Same Trees Instance.</summary>
    [Fact]
    public void SameConfigurationReturnsTheSameTreesInstance()
    {
        using var temp = TestCli.Temp("review-sources");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "Sample.cs", "public sealed class Sample;\n");
        var config = ConsumerConfig.Load(temp.Path);

        var first = ReviewSources.Trees(config);
        var second = ReviewSources.Trees(config);

        Assert.Single(first);
        Assert.Same(first, second);
    }

    /// <summary>Concurrent Calls On One Configuration Return The Same Trees Instance.</summary>
    [Fact]
    public void ConcurrentCallsOnOneConfigurationReturnTheSameTreesInstance()
    {
        using var temp = TestCli.Temp("review-sources");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "Sample.cs", "public sealed class Sample;\n");
        var config = ConsumerConfig.Load(temp.Path);

        const int threadCount = 8;
        var results = new IReadOnlyList<ReviewSources.ReviewSource>?[threadCount];
        var errors = new Exception?[threadCount];

        using var start = new ManualResetEventSlim(false);
        var threads = new Thread[threadCount];

        for (var index = 0; index < threadCount; index++)
        {
            var slot = index;
            threads[index] = new Thread(() =>
            {
                try
                {
                    start.Wait();
                    results[slot] = ReviewSources.Trees(config);
                }
                catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException or ObjectDisposedException or OperationCanceledException)
                {
                    errors[slot] = exception;
                }
            });
            threads[index].Start();
        }

        start.Set();

        foreach (var thread in threads)
        {
            thread.Join();
        }

        Assert.All(errors, error => Assert.Null(error));
        Assert.NotNull(results[0]);
        Assert.Single(results[0]!);

        foreach (var result in results)
        {
            Assert.Same(results[0], result);
        }
    }

    /// <summary>Distinct Configuration Parses Fresh Trees.</summary>
    [Fact]
    public void DistinctConfigurationParsesFreshTrees()
    {
        using var temp = TestCli.Temp("review-sources");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "Sample.cs", "public sealed class Sample;\n");
        var config = ConsumerConfig.Load(temp.Path);
        var first = ReviewSources.Trees(config);

        WriteSource(temp.Path, "Added.cs", "public sealed class Added;\n");
        var reloaded = ConsumerConfig.Load(temp.Path);
        var fresh = ReviewSources.Trees(reloaded);

        Assert.NotSame(first, fresh);
        Assert.Single(first);
        Assert.Equal(2, fresh.Count);
        Assert.Contains(fresh, source => source.File.EndsWith("Added.cs", StringComparison.Ordinal));
        Assert.Same(first, ReviewSources.Trees(config));
    }

    /// <summary>Backend Files Of One Configuration Are Cached And Returned As A Copy.</summary>
    [Fact]
    public void BackendFilesOfOneConfigurationAreCachedAndReturnedAsACopy()
    {
        using var temp = TestCli.Temp("review-sources");
        WriteProject(temp.Path);
        WriteSource(temp.Path, "Sample.cs", "public sealed class Sample;\n");
        var config = ConsumerConfig.Load(temp.Path);

        var first = ReviewSources.BackendFiles(config);
        first.Clear();

        var second = ReviewSources.BackendFiles(config);

        Assert.Single(second);
        Assert.Contains("Sample.cs", second[0], StringComparison.Ordinal);
    }

    /// <summary>Writes the fixture project with two modules, the Kernel and the Platform.</summary>
    /// <param name="root">The fixture root folder.</param>
    static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            {"stacks": ["dotnet"], "stackConfig": {"dotnet": {
              "modules": ["src/Library.Spending", "src/Library.Reporting"],
              "kernel": "src/Library.Kernel", "platform": "src/Library.Platform"}}}
            """);
    }

    /// <summary>Writes one C# source file under the first module project.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="file">The file name.</param>
    /// <param name="text">The file text.</param>
    static void WriteSource(string root, string file, string text)
    {
        var folder = Path.Combine(root, "src", "Library.Spending", "Application", "Expenses");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text);
    }
}
