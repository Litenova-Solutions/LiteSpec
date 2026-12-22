using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Threading;
using LiteSpec.Analyzers.Records;
using LiteSpec.Analyzers.Rules.Layers.Application;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Analyzers.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Records;

/// <summary>Tests for the records cache: hits, misses, lazy loads and compilation short-circuits.</summary>
public sealed class CompilationRecordsCacheTests
{
    /// <summary>Loading the same files twice returns the same instance.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Loading the same files twice returns the same instance")]
    public void LoadingTheSameFilesTwiceReturnsTheSameInstance()
    {
        var project = TraceabilityFixtures.ProjectFile();
        var useCase = TraceabilityFixtures.UseCase();
        var files = new List<RecordFile>
        {
            new(project.Path, project.Source),
            new(useCase.Path, useCase.Source),
        };

        var first = CompilationRecords.Load(files);
        var second = CompilationRecords.Load(files);

        Assert.NotNull(first);
        Assert.Same(first, second);
    }

    /// <summary>Changing one file returns fresh records.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Changing one file returns fresh records")]
    public void ChangingOneFileReturnsFreshRecords()
    {
        var project = TraceabilityFixtures.ProjectFile();
        var before = TraceabilityFixtures.UseCase("use-case/spending.cache-probe", "Cache probe");
        var after = TraceabilityFixtures.UseCase("use-case/spending.cache-probe", "Cache probe changed");

        var first = CompilationRecords.Load(
        [
            new RecordFile(project.Path, project.Source),
            new RecordFile(before.Path, before.Source),
        ]);
        var second = CompilationRecords.Load(
        [
            new RecordFile(project.Path, project.Source),
            new RecordFile(after.Path, after.Source),
        ]);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Equal("Cache probe", first!.Index.ById("use-case/spending.cache-probe")?.Field("title"));
        Assert.Equal("Cache probe changed", second!.Index.ById("use-case/spending.cache-probe")?.Field("title"));
    }

    /// <summary>Loading the same analyzer options twice returns the same instance without reading any file text again.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Loading the same analyzer options twice returns the same instance without reading text again")]
    public void LoadingTheSameOptionsTwiceReturnsTheSameInstanceWithoutReadingAgain()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase());
        var options = OptionsFor(additional);

        var first = CompilationRecords.Load(options, CancellationToken.None);
        var reads = additional.Sum(file => file.Reads);
        var second = CompilationRecords.Load(options, CancellationToken.None);

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.True(reads > 0, "The first load must read the file texts.");
        Assert.Equal(reads, additional.Sum(file => file.Reads));
    }

    /// <summary>Loading equal analyzer options under a new instance returns the same records and reads the texts again.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Loading equal analyzer options under a new instance returns the same records")]
    public void LoadingEqualOptionsUnderANewInstanceReturnsTheSameRecords()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase());

        var first = CompilationRecords.Load(OptionsFor(additional), CancellationToken.None);
        var reads = additional.Sum(file => file.Reads);
        var second = CompilationRecords.Load(OptionsFor(additional), CancellationToken.None);

        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.True(additional.Sum(file => file.Reads) > reads, "A new options instance must read the file texts again.");
    }

    /// <summary>Changing one file under new analyzer options returns fresh records.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Changing one file under new analyzer options returns fresh records")]
    public void ChangingOneOptionsFileReturnsFreshRecords()
    {
        var project = TraceabilityFixtures.ProjectFile();
        var before = TraceabilityFixtures.UseCase("use-case/spending.options-cache-probe", "Options probe");
        var after = TraceabilityFixtures.UseCase("use-case/spending.options-cache-probe", "Options probe changed");

        var first = CompilationRecords.Load(OptionsFor(AdditionalFiles(project, before)), CancellationToken.None);
        var second = CompilationRecords.Load(OptionsFor(AdditionalFiles(project, after)), CancellationToken.None);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
        Assert.Equal("Options probe", first!.Index.ById("use-case/spending.options-cache-probe")?.Field("title"));
        Assert.Equal("Options probe changed", second!.Index.ById("use-case/spending.options-cache-probe")?.Field("title"));
    }

    /// <summary>Analyzer options with no project file stay silent on both loads, and the second reads no text.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Analyzer options with no project file stay silent without reading text again")]
    public void OptionsWithNoProjectFileStaySilentWithoutReadingAgain()
    {
        var additional = AdditionalFiles(TraceabilityFixtures.UseCase());
        var options = OptionsFor(additional);

        var first = CompilationRecords.Load(options, CancellationToken.None);
        var reads = additional.Sum(file => file.Reads);
        var second = CompilationRecords.Load(options, CancellationToken.None);

        Assert.Null(first);
        Assert.Null(second);
        Assert.True(reads > 0, "The first load must read the record file text.");
        Assert.Equal(reads, additional.Sum(file => file.Reads));
    }

    /// <summary>Loading the same analyzer options concurrently returns the same instance to every caller and reads each text once.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Loading the same analyzer options concurrently returns the same instance to every caller")]
    public void LoadingTheSameOptionsConcurrentlyReturnsTheSameInstance()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase());
        var options = OptionsFor(additional);
        var results = new CompilationRecords?[8];

        Parallel.For(0, results.Length, index => results[index] = CompilationRecords.Load(options, CancellationToken.None));

        Assert.NotNull(results[0]);
        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Equal(additional.Count, additional.Sum(file => file.Reads));
    }

    /// <summary>Loading already loaded analyzer options with a cancelled token throws.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Loading loaded analyzer options with a cancelled token throws")]
    public void LoadingLoadedOptionsWithACancelledTokenThrows()
    {
        var options = OptionsFor(AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase()));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.NotNull(CompilationRecords.Load(options, CancellationToken.None));
        Assert.ThrowsAny<OperationCanceledException>(() => CompilationRecords.Load(options, cancelled.Token));
    }

    /// <summary>A handler with no loop write loads no records.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "A handler with no loop write loads no records")]
    public Task HandlerWithNoLoopWriteLoadsNoRecords()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase());

        return AssertNoRecordsReadAsync<HandlerLoopWriteAnalyzer>(
            """
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
            }

            public interface IObjectCache
            {
                void Store(Loan loan);
            }

            public sealed record WarmLoanCacheCommand(int Count);

            internal sealed class WarmLoanCacheCommandHandler(IObjectCache cache)
            {
                public void Handle(WarmLoanCacheCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        cache.Store(loan);
                    }
                }
            }
            """,
            additional);
    }

    /// <summary>A handler with a loop write loads the records.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "A handler with a loop write loads the records")]
    public async Task HandlerWithLoopWriteLoadsRecords()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase());

        var diagnostics = await RunAnalyzerAsync<HandlerLoopWriteAnalyzer>(
            """
            using System;
            using System.Collections.Generic;

            namespace Shop.Loans;

            public sealed class Loan
            {
                public void Expire(DateTime now) { }
            }

            public interface ILoanRepository
            {
                void Store(Loan loan);
            }

            public sealed record ExpireLoansCommand(DateTime Now);

            internal sealed class ExpireLoansCommandHandler(ILoanRepository loanRepository)
            {
                public void Handle(ExpireLoansCommand command, List<Loan> loans)
                {
                    foreach (var loan in loans)
                    {
                        loan.Expire(command.Now);
                        loanRepository.Store(loan);
                    }
                }
            }
            """,
            additional);

        Assert.Equal(["LS2015"], diagnostics.Select(diagnostic => diagnostic.Id).ToList());
        Assert.True(RecordReads(additional) > 0, "The loop write must load the records.");
    }

    /// <summary>A compilation with no marks loads no records.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A compilation with no marks loads no records")]
    public Task CompilationWithNoMarksLoadsNoRecords()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase());

        return AssertNoRecordsReadAsync<MarkCountAnalyzer>(
            """
            namespace Shop.Orders;

            public sealed class Order
            {
                public void Place() { }
            }

            public sealed class Ledger
            {
                public void Post(Order order)
                {
                    order.Place();
                }
            }
            """,
            additional);
    }

    /// <summary>A compilation with marks loads the records.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A compilation with marks loads the records")]
    public async Task CompilationWithMarksLoadsRecords()
    {
        var additional = AdditionalFiles(
            TraceabilityFixtures.ProjectFile(),
            TraceabilityFixtures.UseCase(),
            TraceabilityFixtures.UseCase("use-case/spending.approve-expense", "Approve expense"));

        var diagnostics = await RunAnalyzerAsync<MarkCountAnalyzer>(
            """
            using System;

            namespace Claimwick.Spending;

            public interface ICommandHandler<TCommand, TResult>;

            public sealed class SubmitExpenseCommand;

            public sealed class SubmitExpenseCommandResult;

            /// <implements>use-case/spending.submit-expense</implements>
            /// <implements>use-case/spending.approve-expense</implements>
            internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
            {
            }
            """,
            additional);

        Assert.Equal(["LS5003"], diagnostics.Select(diagnostic => diagnostic.Id).ToList());
        Assert.True(RecordReads(additional) > 0, "The marked compilation must load the records.");
    }

    /// <summary>Runs the analyzer and asserts it reports nothing and reads no record-file text. The claim gate reads the project file, which is not a record, so the project file stays outside the count.</summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <param name="additional">The additional files counting each text read.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    private static async Task AssertNoRecordsReadAsync<TAnalyzer>(string source, IReadOnlyList<CountingAdditionalText> additional)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        var diagnostics = await RunAnalyzerAsync<TAnalyzer>(source, additional);

        Assert.Empty(diagnostics);
        Assert.Equal(0, RecordReads(additional));
    }

    /// <summary>Runs one analyzer over one source with the counting additional files in reach.</summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <param name="additional">The additional files counting each text read.</param>
    /// <returns>The diagnostics the analyzer reports.</returns>
    private static async Task<IReadOnlyList<Diagnostic>> RunAnalyzerAsync<TAnalyzer>(string source, IReadOnlyList<CountingAdditionalText> additional)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        var tree = CSharpSyntaxTree.ParseText(
            SourceText.From(source, Encoding.UTF8),
            new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse),
            "Shop.Spending/Application/Source.cs");
        var compilation = CSharpCompilation.Create(
            "Shop.Spending",
            [tree],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var options = new AnalyzerOptions(
            additional.Select(file => (AdditionalText)file).ToImmutableArray(),
            new EmptyOptionsProvider());
        return await compilation
            .WithAnalyzers([new TAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Wraps the project file and record pages in additional files counting each text read.</summary>
    /// <param name="files">The additional files, each with its path and text.</param>
    /// <returns>The counting additional files.</returns>
    private static IReadOnlyList<CountingAdditionalText> AdditionalFiles(params IReadOnlyList<(string Path, string Source)> files) =>
        files.Select(file => new CountingAdditionalText(file.Path, file.Source)).ToList();

    /// <summary>Builds the analyzer options carrying the additional files.</summary>
    /// <param name="additional">The additional files counting each text read.</param>
    /// <returns>The analyzer options.</returns>
    private static AnalyzerOptions OptionsFor(IReadOnlyList<CountingAdditionalText> additional) =>
        new AnalyzerOptions(
            additional.Select(file => (AdditionalText)file).ToImmutableArray(),
            new EmptyOptionsProvider());

    /// <summary>Reads the record-file text reads across the additional files, excluding the project file the claim gate reads.</summary>
    /// <param name="additional">The additional files counting each text read.</param>
    /// <returns>The total record-file text reads.</returns>
    private static int RecordReads(IReadOnlyList<CountingAdditionalText> additional) =>
        additional.Where(file => !ProjectPaths.IsProjectFile(file.Path)).Sum(file => file.Reads);

    /// <summary>The running .NET assemblies the test compilation reads.</summary>
    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    /// <summary>The running .NET's own assemblies, enough to compile any BCL-only test source.</summary>
    /// <returns>The metadata references of the running .NET assemblies.</returns>
    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. paths
            .Where(path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.", StringComparison.Ordinal) || name is "System.dll" or "netstandard.dll" or "mscorlib.dll"))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }

    /// <summary>An additional file counting each text read, so a test observes whether the analyzer loads records.</summary>
    private sealed class CountingAdditionalText : AdditionalText
    {
        /// <summary>The file text the host hands out.</summary>
        private readonly SourceText text;

        /// <summary>The text reads so far.</summary>
        private int reads;

        /// <summary>Initializes a new instance of the <see cref="CountingAdditionalText"/> class.</summary>
        /// <param name="path">The file path, as the host reports it.</param>
        /// <param name="source">The file text.</param>
        public CountingAdditionalText(string path, string source)
        {
            Path = path;
            text = SourceText.From(source, Encoding.UTF8);
        }

        /// <summary>Gets the file path, as the host reports it.</summary>
        public override string Path { get; }

        /// <summary>Gets the text reads so far.</summary>
        public int Reads => reads;

        /// <summary>Returns the file text, counting the read.</summary>
        /// <param name="cancellationToken">The analysis cancellation token.</param>
        /// <returns>The file text.</returns>
        public override SourceText? GetText(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref reads);
            return text;
        }
    }

    /// <summary>Analyzer options with no build properties set, so every unset property reads as its default.</summary>
    private sealed class EmptyOptionsProvider : AnalyzerConfigOptionsProvider
    {
        /// <summary>Gets the global options with no build properties set.</summary>
        public override AnalyzerConfigOptions GlobalOptions { get; } = new EmptyOptions();

        /// <summary>Returns the global options for the tree.</summary>
        /// <param name="tree">The syntax tree the options apply to.</param>
        /// <returns>The global options.</returns>
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        /// <summary>Returns the global options for the additional file.</summary>
        /// <param name="textFile">The additional file the options apply to.</param>
        /// <returns>The global options.</returns>
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        /// <summary>Analyzer options with no build properties set.</summary>
        private sealed class EmptyOptions : AnalyzerConfigOptions
        {
            /// <summary>Reads one build property, always unset.</summary>
            /// <param name="key">The property key.</param>
            /// <param name="value">The property value, or empty when unset.</param>
            /// <returns>False, since no property is set.</returns>
            public override bool TryGetValue(string key, out string value)
            {
                value = string.Empty;
                return false;
            }
        }
    }
}
