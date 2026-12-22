using System.Reflection;
using LiteSpec.Cli.Sync;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> renders closed value sets as sealed generated const classes with no hand-written companion and no record hierarchy mode.</summary>
public sealed class ClosedSetsSyncTests
{
    /// <summary>The loan-kind values one closed-set test declares, including a value whose name needs sanitizing.</summary>
    private static readonly ClosedSetsRenderer.ClosedSet LoanKindSet =
        new("rule-table/lending.loan-kind", "loan-kind", ["standard", "reference-only", "48-hour"]);

    /// <summary>A closed set renders its own standalone top-level const class and no record hierarchy.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ConstModeRendersNoRecordHierarchy()
    {
        var text = ClosedSetsRenderer.RenderSetDotnet(LoanKindSet, "Library.Lending.Domain.Values");

        Assert.Contains("// Written by litespec sync from the records. Edit the records, then run litespec sync.", text);
        Assert.Contains("#nullable enable", text);
        Assert.Contains("/// <implements>rule-table/lending.loan-kind#closed-set</implements>", text);
        Assert.Contains("public static class LoanKindClosedSet", text);
        Assert.DoesNotContain("LendingClosedSets", text);
        Assert.Contains("public const string Standard = \"standard\";", text);
        Assert.Contains("public const string _48Hour = \"48-hour\";", text);
        Assert.DoesNotContain("abstract record", text);
        Assert.DoesNotContain("partial record", text);
        Assert.DoesNotContain("TryFromCode", text);
        Assert.DoesNotContain("FromCode", text);
    }

    /// <summary>The const rendering compiles on its own with no companion, and at runtime every const carries its declared value.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ConstModeCompilesAndCarriesValuesAtRuntime()
    {
        var text = ClosedSetsRenderer.RenderSetDotnet(LoanKindSet, "Library.Lending.Domain.Values");

        var assembly = EmitAssembly(text);
        var loanKind = assembly.GetType("Library.Lending.Domain.Values.LoanKindClosedSet", throwOnError: true)!;
        Assert.Equal("standard", loanKind.GetField("Standard")!.GetValue(null));
        Assert.Equal("reference-only", loanKind.GetField("ReferenceOnly")!.GetValue(null));
        Assert.Equal("48-hour", loanKind.GetField("_48Hour")!.GetValue(null));
    }

    /// <summary>An empty closed set renders a nested class with no consts and compiles cleanly.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyClosedSetCompilesCleanly()
    {
        var text = ClosedSetsRenderer.RenderSetDotnet(
            new ClosedSetsRenderer.ClosedSet("rule-table/lending.loan-kind", "loan-kind", []),
            "Library.Lending.Domain.Values");

        Assert.Contains("public static class LoanKind", text);
        Assert.Contains("/// <implements>rule-table/lending.loan-kind#closed-set</implements>", text);
        Assert.DoesNotContain("public const string", text);

        var assembly = EmitAssembly(text);
        var loanKind = assembly.GetType("Library.Lending.Domain.Values.LoanKindClosedSet", throwOnError: true)!;
        Assert.Empty(loanKind.GetFields(BindingFlags.Public | BindingFlags.Static));
    }

    /// <summary>The home rendering still renders nested const classes for callers that render a whole home at once.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void HomeRenderingStillRendersNestedClasses()
    {
        var text = ClosedSetsRenderer.RenderDotnet("lending", [LoanKindSet], "Library.Lending");

        Assert.Contains("#nullable enable", text);
        Assert.Contains("public static class LendingClosedSets", text);
        Assert.Contains("public static class LoanKind", text);
        Assert.Contains("/// <implements>rule-table/lending.loan-kind#closed-set</implements>", text);
    }

    /// <summary>Compiles the given sources against the trusted platform assemblies, requires a clean emit, and loads the emitted assembly.</summary>
    /// <param name="sources">The C# sources to compile together.</param>
    /// <returns>The loaded emitted assembly.</returns>
    private static Assembly EmitAssembly(params string[] sources)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(DocumentationMode.Diagnose);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            "ClosedSetsProbe" + Guid.NewGuid().ToString("N"),
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();

        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));

        return Assembly.Load(stream.ToArray());
    }
}
