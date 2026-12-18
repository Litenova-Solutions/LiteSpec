using System.Globalization;
using LiteSpec.Analyzers.Records;
using LiteSpec.Analyzers.Rules.Traceability;
using LiteSpec.Analyzers.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis.CSharp;
using static LiteSpec.Analyzers.Tests.Support.TraceabilityFixtures;

namespace LiteSpec.Analyzers.Tests.Traceability;

/// <summary>Tests severity: blocking findings, live waivers and editorconfig.</summary>
public sealed class SeverityMatrixTests
{
    private const string HandlerWithAttributeMark = """
        using System;

        namespace Claimwick.Spending;

        public interface ICommandHandler<TCommand, TResult>;

        public sealed class SubmitExpenseCommand;

        public sealed class SubmitExpenseCommandResult;

        internal sealed class ImplementsAttribute : Attribute
        {
            public ImplementsAttribute(string id) { }
        }

        [Implements("{|LS5004:{0}:use-case/spending.submit-expense|}")]
        internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
        {
        }
        """;

    /// <summary>A blocking finding reports an error.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A blocking finding reports an error")]
    public Task BlockingFindingReportsError() =>
        Verify.AnalyzerWithRecordsAsync<MarkStyleAnalyzer>(
            [("Shop.Spending/Application/Source.cs", HandlerWithAttributeMark.Replace("{0}", "Error"))],
            [ProjectFile(), UseCase()]);

    /// <summary>An editorconfig lowering turns the error into a warning.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An editorconfig lowering turns the error into a warning")]
    public Task EditorconfigLoweringReportsWarning() =>
        Verify.AnalyzerWithRecordsAsync<MarkStyleAnalyzer>(
            [("Shop.Spending/Application/Source.cs", HandlerWithAttributeMark.Replace("{0}", "Warning"))],
            [ProjectFile(), UseCase()],
            editorconfig: "dotnet_diagnostic.LS5004.severity = warning");

    /// <summary>A waiver covering the file stays silent.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact(DisplayName = "A waiver covering the file stays silent")]
    public Task WaiverCoveringFileStaysSilent() =>
        Verify.AnalyzerWithRecordsAsync<MarkStyleAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                internal sealed class ImplementsAttribute : Attribute
                {
                    public ImplementsAttribute(string id) { }
                }

                [Implements("use-case/spending.submit-expense")]
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase(), Waiver(["mark-style-invalid"], paths: ["Shop.Spending/Application/Source.cs"], expiresOn: GapExpiry())]);

    /// <summary>A lasting waiver, with no expiry date, covers the file and stays silent.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact(DisplayName = "A lasting waiver covering the file stays silent")]
    public Task LastingWaiverCoveringFileStaysSilent() =>
        Verify.AnalyzerWithRecordsAsync<MarkStyleAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                internal sealed class ImplementsAttribute : Attribute
                {
                    public ImplementsAttribute(string id) { }
                }

                [Implements("use-case/spending.submit-expense")]
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase(), Waiver(["mark-style-invalid"], paths: ["Shop.Spending/Application/Source.cs"], expiresOn: null)]);

    /// <summary>A waiver covering the subject stays silent.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact(DisplayName = "A waiver covering the subject stays silent")]
    public Task ExceptionCoveringSubjectStaysSilent() =>
        Verify.AnalyzerWithRecordsAsync<MarkStyleAnalyzer>(
            [("Shop.Spending/Application/Source.cs", """
                using System;

                namespace Claimwick.Spending;

                public interface ICommandHandler<TCommand, TResult>;

                public sealed class SubmitExpenseCommand;

                public sealed class SubmitExpenseCommandResult;

                internal sealed class ImplementsAttribute : Attribute
                {
                    public ImplementsAttribute(string id) { }
                }

                [Implements("use-case/spending.submit-expense")]
                internal sealed class SubmitExpenseCommandHandler : ICommandHandler<SubmitExpenseCommand, SubmitExpenseCommandResult>
                {
                }
                """)],
            [ProjectFile(), UseCase(), Waiver(["mark-style-invalid"], subjects: ["use-case/spending.submit-expense"], expiresOn: GapExpiry())]);

    /// <summary>An expired waiver covers nothing.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/agent#apply-guidance-precedence</proves>
    [Fact(DisplayName = "An expired waiver covers nothing")]
    public Task ExpiredWaiverCoversNothing() =>
        Verify.AnalyzerWithRecordsAsync<MarkStyleAnalyzer>(
            [("Shop.Spending/Application/Source.cs", HandlerWithAttributeMark.Replace("{0}", "Error"))],
            [ProjectFile(), UseCase(), Waiver(["mark-style-invalid"], subjects: ["use-case/spending.submit-expense"], expiresOn: "2000-01-01")]);

    /// <summary>The traceability context is shared per compilation.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "The traceability context is shared per compilation")]
    public void ContextIsSharedPerCompilation()
    {
        var records = RecordsWith([ProjectFile(), UseCase()]);
        var compilation = CSharpCompilation.Create("Shop.Application");

        var first = TraceabilityContext.GetOrCreate(compilation, records);
        var second = TraceabilityContext.GetOrCreate(compilation, records);

        Assert.Same(first, second);
        Assert.True(TraceabilityContext.TryGet(compilation, out var cached));
        Assert.Same(first, cached);
    }

    /// <summary>The hoisted covered sets match the records.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "The hoisted covered sets match the records")]
    public void HoistedCoveredSetsMatchRecords()
    {
        var records = RecordsWith(
        [
            ProjectFile(),
            UseCase(),
            Waiver(["mark-missing"], paths: ["Source.cs"], id: "waiver/marks-deferred", expiresOn: null),
            Waiver(["mark-style-invalid"], subjects: ["use-case/spending.submit-expense"], id: "waiver/marks-styled", expiresOn: GapExpiry()),
            Waiver(["mark-missing"], paths: ["Old.cs"], id: "waiver/old-marks", expiresOn: "2000-01-01"),
            Waiver(["mark-missing"], paths: ["src/**"], id: "waiver/glob-marks", expiresOn: GapExpiry()),
            Waiver(["mark-missing", "mark-style-invalid"], subjects: ["use-case/spending.submit-expense"], id: "waiver/two-codes", expiresOn: GapExpiry()),
            Waiver(["mark-folder-drift"], subjects: ["use-case/spending.submit-expense"], id: "waiver/folder-drift", expiresOn: null),
            Waiver(["mark-missing"], paths: ["Year.cs"], id: "waiver/year-marks", expiresOn: "2099-01-01"),
        ]);
        var compilation = CSharpCompilation.Create("Shop.Application");
        var context = TraceabilityContext.GetOrCreate(compilation, records);

        var byFile = new Finding("mark-missing", "Missing.", "Source.cs", 1, null);
        var byGap = new Finding("mark-style-invalid", "Mixed.", "Other.cs", 1, "use-case/spending.submit-expense");
        var open = new Finding("mark-missing", "Missing.", "Other.cs", 1, "use-case/spending.submit-expense");
        var expired = new Finding("mark-missing", "Missing.", "Old.cs", 1, null);
        var globbed = new Finding("mark-missing", "Missing.", "src/Source.cs", 1, null);
        var placementLasting = new Finding("mark-folder-drift", "Drifted.", "Other.cs", 1, "use-case/spending.submit-expense");
        var yearGap = new Finding("mark-missing", "Missing.", "Year.cs", 1, null);
        var invalid = new Finding("waiver-invalid", "Invalid.", "Source.cs", 1, "use-case/spending.submit-expense");

        Assert.True(context.IsKnown(byFile));
        Assert.True(context.IsKnown(byGap));
        Assert.False(context.IsKnown(open));
        Assert.False(context.IsKnown(expired));
        Assert.False(context.IsKnown(globbed));
        Assert.False(context.IsKnown(placementLasting));
        Assert.False(context.IsKnown(yearGap));
        Assert.False(context.IsKnown(invalid));
        Assert.Equal(records.IsKnown(byFile), context.IsKnown(byFile));
        Assert.Equal(records.IsKnown(byGap), context.IsKnown(byGap));
        Assert.Equal(records.IsKnown(open), context.IsKnown(open));
        Assert.Equal(records.IsKnown(expired), context.IsKnown(expired));
        Assert.Equal(records.IsKnown(globbed), context.IsKnown(globbed));
        Assert.Equal(records.IsKnown(placementLasting), context.IsKnown(placementLasting));
        Assert.Equal(records.IsKnown(yearGap), context.IsKnown(yearGap));
        Assert.Equal(records.IsKnown(invalid), context.IsKnown(invalid));
    }

    /// <summary>The expiry date of a live gap waiver fixture: ten days from today, inside the thirty-day span.</summary>
    /// <returns>The expiry date text.</returns>
    private static string GapExpiry() =>
        DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static CompilationRecords RecordsWith(IReadOnlyList<(string Path, string Source)> files)
    {
        var records = new List<RecordFile>();

        foreach (var file in files)
        {
            records.Add(new RecordFile(file.Path, file.Source));
        }

        var loaded = CompilationRecords.Load(records);

        Assert.NotNull(loaded);

        return loaded!;
    }
}
