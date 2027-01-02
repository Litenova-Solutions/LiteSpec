using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Layers.Rulebooks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies grouped Rulebooks path classification and LS2039 pure-data variant set enforcement.</summary>
public sealed class RulebookGuardrailsVerification
{
    private const string ModelSource = """
        using System;
        using System.Collections.Generic;

        namespace Acme.Regulations;

        public sealed class RateRow
        {
            public required string Code { get; init; }
            public required decimal Rate { get; init; }
            public required DateOnly EffectiveFrom { get; init; }
        }

        public readonly record struct RateCode
        {
            private RateCode(string code) { Code = code; }
            public string Code { get; }
            public static RateCode Parse(string code) => new(code);
        }

        public interface ICountryRuleSet
        {
            IReadOnlyList<RateRow> Rates { get; }
        }
        """;

    [Test]
    public static async Task GroupedVariantSet_RejectsBranchingLogicWithLS2039Async()
    {
        var baseRefs = BaseReferences();
        var modelRef = EmitReference("Acme.Regulations", ModelSource, baseRefs);

        const string source = """
            using System;
            using System.Collections.Generic;
            using Acme.Regulations;

            namespace Acme.Regulations.Netherlands;

            public sealed class NetherlandsRuleSet : ICountryRuleSet
            {
                public IReadOnlyList<RateRow> Rates => [];

                public decimal Resolve(bool reduced)
                {
                    if (reduced)
                    {
                        return 9m;
                    }

                    return 21m;
                }
            }
            """;

        var diagnostics = await RunAsync(
            source,
            "/repo/apps/api/Rulebooks/Regulations/Acme.Regulations.Netherlands/NetherlandsRuleSet.cs",
            "Acme.Regulations.Netherlands",
            [.. baseRefs, modelRef]).ConfigureAwait(false);

        Expect.That(diagnostics.Any(d => d.Id == "LS2039")).IsTrue();
    }

    [Test]
    public static async Task GroupedVariantSet_AllowsPureStaticReadonlyRowsAsync()
    {
        var baseRefs = BaseReferences();
        var modelRef = EmitReference("Acme.Regulations", ModelSource, baseRefs);

        const string source = """
            using System;
            using System.Collections.Generic;
            using Acme.Regulations;

            namespace Acme.Regulations.Netherlands;

            public sealed class NetherlandsRuleSet : ICountryRuleSet
            {
                private static readonly RateCode Standard = RateCode.Parse("nl-standard");

                private static readonly IReadOnlyList<RateRow> Rows =
                [
                    new RateRow
                    {
                        Code = Standard.Code,
                        Rate = 21m,
                        EffectiveFrom = new DateOnly(2026, 1, 1),
                    },
                ];

                public IReadOnlyList<RateRow> Rates => Rows;
            }
            """;

        var diagnostics = await RunAsync(
            source,
            "/repo/apps/api/Rulebooks/Regulations/Acme.Regulations.Netherlands/NetherlandsRuleSet.cs",
            "Acme.Regulations.Netherlands",
            [.. baseRefs, modelRef]).ConfigureAwait(false);

        Expect.That(diagnostics.Any(d => d.Id == "LS2039")).IsFalse();
    }

    private static MetadataReference[] BaseReferences()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(DateOnly).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(IReadOnlyList<>).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        ];
    }

    private static MetadataReference EmitReference(string assemblyName, string source, MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, path: $"/repo/apps/api/Rulebooks/Regulations/{assemblyName}/Model.cs")],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        if (!emit.Success)
        {
            var errors = string.Join(Environment.NewLine, emit.Diagnostics.Select(d => d.ToString()));
            throw new InvalidOperationException($"Failed to emit {assemblyName}:{Environment.NewLine}{errors}");
        }

        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        string path,
        string assemblyName,
        MetadataReference[] references)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var withAnalyzers = compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new VariantSetLogicAnalyzer()));
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
