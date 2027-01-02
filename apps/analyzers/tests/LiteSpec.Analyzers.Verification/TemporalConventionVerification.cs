using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Style;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies <c>LS1029</c> (<see cref="BareDateTimeAnalyzer" />) and <c>LS3012</c>
///     (<see cref="UtcTimestampSuffixAnalyzer" />) temporal convention analyzers.
/// </summary>
public sealed class TemporalConventionVerification
{
    /// <summary>Verifies LS1029 flags bare <c>DateTime</c>, <c>DateTime?</c>, and <c>IReadOnlyList&lt;DateTime&gt;</c> in Domain and Contracts.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1029_FlagsBareDateTimeInDomainAndContractsAsync()
    {
        const string source = """
            using System;
            using System.Collections.Generic;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class OrderSchedule
            {
                public DateTime PlacedAt { get; init; }
                public DateTime? CancelledAt { get; init; }
                public IReadOnlyList<DateTime> Reminders { get; init; } = [];
            }
            """;

        var domainDiags = await RunAnalyzersAsync(
            [(source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/OrderSchedule.cs")],
            new BareDateTimeAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(domainDiags.Count(d => d.Id == "LS1029")).IsEqualTo(3);

        var contractsFolderDiags = await RunAnalyzersAsync(
            [(source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Contracts/Orders/OrderSchedule.cs")],
            new BareDateTimeAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(contractsFolderDiags.Count(d => d.Id == "LS1029")).IsEqualTo(3);

        var contractsProjectDiags = await RunAnalyzersAsync(
            [(source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Contracts/Orders/OrderSchedule.cs")],
            new BareDateTimeAnalyzer(),
            "Storefront.Ordering.Contracts").ConfigureAwait(false);

        Expect.That(contractsProjectDiags.Count(d => d.Id == "LS1029")).IsEqualTo(3);
    }

    /// <summary>Verifies LS1029 allows <c>DateTimeOffset</c>, <c>DateOnly</c>, <c>TimeOnly</c>, static <c>DateTime</c> helpers, generated files, and non-Contracts Application files.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1029_AllowsSafeTemporalTypesHelpersAndApplicationFilesAsync()
    {
        const string domainSource = """
            using System;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class OrderCalendar
            {
                public DateTimeOffset PlacedAt { get; init; }
                public DateOnly InvoiceDate { get; init; }
                public TimeOnly CutoffTime { get; init; }

                public int DaysIn(int year, int month) => DateTime.DaysInMonth(year, month);
                public bool IsLeap(int year) => DateTime.IsLeapYear(year);
            }
            """;

        const string appSource = """
            using System;

            namespace Storefront.Ordering.Application.Orders.Import;

            internal sealed class LegacyImportRow
            {
                public DateTime ImportedAt { get; init; }
            }
            """;

        const string generatedSource = """
            using System;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class GeneratedSchedule
            {
                public DateTime Stamp { get; init; }
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (domainSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/OrderCalendar.cs"),
                (appSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Application/Orders/Import/LegacyImportRow.cs"),
                (generatedSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/GeneratedSchedule.generated.cs"),
            ],
            new BareDateTimeAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1029")).IsEqualTo(0);
    }

    /// <summary>Verifies LS3012 flags <c>Utc</c> tokens on <c>DateTimeOffset</c> and <c>DateTimeOffset?</c> across production layers.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS3012_FlagsUtcTokensOnDateTimeOffsetAcrossProductionLayersAsync()
    {
        const string domainSource = """
            using System;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class OrderStamp
            {
                private readonly DateTimeOffset _submittedAtUtc;

                public OrderStamp(DateTimeOffset createdAtUtc, DateTimeOffset? nowUtc)
                {
                    CreatedAtUtc = createdAtUtc;
                    _submittedAtUtc = nowUtc ?? createdAtUtc;
                }

                public DateTimeOffset CreatedAtUtc { get; }
                public DateTimeOffset? UtcNow { get; init; }
                public DateTimeOffset SubmittedAtUtc => _submittedAtUtc;
            }
            """;

        const string contractsSource = """
            using System;

            namespace Storefront.Ordering.Contracts.Orders;

            public sealed record OrderCreatedEvent(DateTimeOffset CreatedAtUtc);
            """;

        const string appSource = """
            using System;

            namespace Storefront.Ordering.Application.Orders.PlaceOrder;

            internal sealed class PlaceOrderCommand
            {
                public DateTimeOffset? SubmittedAtUtc { get; init; }
            }
            """;

        const string webApiSource = """
            using System;

            namespace Storefront.Ordering.WebApi.Orders.PlaceOrder;

            public sealed class PlaceOrderRequest
            {
                public DateTimeOffset RequestedAtUtc { get; init; }
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (domainSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/OrderStamp.cs"),
                (contractsSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Contracts/Orders/OrderCreatedEvent.cs"),
                (appSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Application/Orders/PlaceOrder/PlaceOrderCommand.cs"),
                (webApiSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/WebApi/Orders/PlaceOrder/PlaceOrderRequest.cs"),
            ],
            new UtcTimestampSuffixAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        // Domain: _submittedAtUtc field, createdAtUtc param, nowUtc param, CreatedAtUtc prop, UtcNow prop, SubmittedAtUtc prop = 6
        // Contracts: CreatedAtUtc record property = 1 (deduplicated against synthesized record ctor parameter)
        // Application: SubmittedAtUtc prop = 1
        // WebApi: RequestedAtUtc prop = 1
        Expect.That(diags.Count(d => d.Id == "LS3012")).IsEqualTo(9);
    }

    /// <summary>Verifies LS3012 allows clean names, non-<c>DateTimeOffset</c> types, <c>TimeProvider.GetUtcNow()</c>, and test files.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS3012_AllowsCleanNamesNonDateTimeOffsetAndTestsAsync()
    {
        const string prodSource = """
            using System;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class CleanOrderStamp
            {
                public DateTimeOffset CreatedAt { get; init; }
                public DateTimeOffset RegisteredAt { get; init; }
                public DateTimeOffset Timestamp { get; init; }
                public string UtcNote { get; init; } = string.Empty;

                public DateTimeOffset ReadClock(TimeProvider clock) => clock.GetUtcNow();
            }
            """;

        const string testSource = """
            using System;

            namespace Storefront.Ordering.Verification;

            public sealed class OrderTimestampTests
            {
                public DateTimeOffset CreatedAtUtc { get; init; }
            }
            """;

        var prodDiags = await RunAnalyzersAsync(
            [(prodSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/CleanOrderStamp.cs")],
            new UtcTimestampSuffixAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        var testDiags = await RunAnalyzersAsync(
            [(testSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Verification/OrderTimestampTests.cs")],
            new UtcTimestampSuffixAnalyzer(),
            "Storefront.Ordering.Verification").ConfigureAwait(false);

        Expect.That(prodDiags.Count(d => d.Id == "LS3012")).IsEqualTo(0);
        Expect.That(testDiags.Count(d => d.Id == "LS3012")).IsEqualTo(0);
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer analyzer,
        string assemblyName)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            MetadataReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }

    private static MetadataReference[] MetadataReferences()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")),
        ];
    }
}
