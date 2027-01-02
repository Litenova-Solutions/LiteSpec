using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Style;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies <c>LS3005</c> (<see cref="PrimaryConstructorAnalyzer" />) across classes, structs,
///     records, record structs, verification/test layers, and generated files.
/// </summary>
public sealed class PrimaryConstructorVerification
{
    /// <summary>Verifies LS3005 flags primary constructors on classes, structs, records, and record structs across production layers.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS3005_FlagsPrimaryConstructorsOnAllTypeKindsInProductionAsync()
    {
        const string source = """
            using System;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class PrimaryClass(string name)
            {
                public string Name => name;
            }

            internal readonly struct PrimaryStruct(int count)
            {
                public int Count => count;
            }

            internal sealed record PrimaryRecord(DateTimeOffset ConfirmedAt);

            internal readonly record struct PrimaryRecordStruct(Guid Value);
            """;

        var diags = await RunAnalyzersAsync(
            [(source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/PrimaryTypes.cs")],
            new PrimaryConstructorAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS3005")).IsEqualTo(4);
    }

    /// <summary>Verifies LS3005 flags primary constructors inside Verification and Test projects too.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS3005_FlagsPrimaryConstructorsInVerificationAndTestProjectsAsync()
    {
        const string testSource = """
            using System;

            namespace Storefront.Ordering.Verification;

            public sealed class OrderingDatabaseFixture(string connectionString)
            {
                public string ConnectionString => connectionString;
            }

            internal sealed record TestCaseRow(string Name, decimal Amount);
            """;

        var diags = await RunAnalyzersAsync(
            [(testSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Verification/OrderingDatabaseFixture.cs")],
            new PrimaryConstructorAnalyzer(),
            "Storefront.Ordering.Verification").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS3005")).IsEqualTo(2);
    }

    /// <summary>Verifies LS3005 allows explicit constructors, init-only records, and generated files.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS3005_AllowsExplicitConstructorsInitRecordsAndGeneratedFilesAsync()
    {
        const string productionSource = """
            using System;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class ExplicitClass
            {
                private readonly string _name;

                public ExplicitClass(string name)
                {
                    _name = name;
                }

                public string Name => _name;
            }

            internal readonly struct ExplicitStruct
            {
                public ExplicitStruct(int count)
                {
                    Count = count;
                }

                public int Count { get; }
            }

            internal sealed record ExplicitRecord
            {
                public ExplicitRecord(DateTimeOffset confirmedAt)
                {
                    ConfirmedAt = confirmedAt;
                }

                public DateTimeOffset ConfirmedAt { get; }
            }

            internal sealed record InitOnlyRecord
            {
                public required string Code { get; init; }
            }

            internal readonly record struct ExplicitRecordStruct
            {
                public ExplicitRecordStruct(Guid value)
                {
                    Value = value;
                }

                public Guid Value { get; }
            }
            """;

        const string generatedSource = """
            namespace Storefront.Ordering.Verification;

            internal sealed record GeneratedFixture(string Value);
            """;

        var diags = await RunAnalyzersAsync(
            [
                (productionSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/ExplicitTypes.cs"),
                (generatedSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Verification/GeneratedFixture.generated.cs"),
            ],
            new PrimaryConstructorAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS3005")).IsEqualTo(0);

        var testGeneratedDiags = await RunAnalyzersAsync(
            [
                (generatedSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Verification/GeneratedFixture.generated.cs"),
                (generatedSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Verification/obj/Release/net11.0/TestEntry.g.cs"),
            ],
            new PrimaryConstructorAnalyzer(),
            "Storefront.Ordering.Verification").ConfigureAwait(false);

        Expect.That(testGeneratedDiags.Count(d => d.Id == "LS3005")).IsEqualTo(0);
    }

    /// <summary>Runs the supplied analyzer on synthetic source files.</summary>
    /// <param name="sources">Source text and virtual path pairs.</param>
    /// <param name="analyzer">Analyzer instance to execute.</param>
    /// <param name="assemblyName">Synthetic assembly name.</param>
    /// <returns>Reported diagnostics.</returns>
    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] sources,
        DiagnosticAnalyzer analyzer,
        string assemblyName)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
        var trees = sources
            .Select(s => CSharpSyntaxTree.ParseText(s.Source, parseOptions, s.Path))
            .ToArray();

        var refs = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.Runtime.AssemblyTargetedPatchBandAttribute).Assembly.Location),
        };

        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var sysRuntime = Path.Combine(runtimeDir, "System.Runtime.dll");
        if (File.Exists(sysRuntime))
        {
            refs.Add(MetadataReference.CreateFromFile(sysRuntime));
        }

        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create(analyzer));
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
