using System.Collections.Immutable;
using System.Text.RegularExpressions;
using LiteSpec.Analyzers.Rules.Domain;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies <c>LS1013</c>, <c>LS1016</c>, <c>LS1030</c>, <c>LS1031</c>, <c>LS1032</c>,
///     <c>LS1033</c>, and <c>LS1034</c> Domain guardrail analyzers.
/// </summary>
public sealed class DomainGuardrailsVerification
{
    private const string SharedKernelStub = """
        using System;

        namespace Storefront.Kernel;

        public interface IEntity { }
        public interface IValueObject { }
        public interface IDomainState { string Code { get; } }
        public interface IClosedCode { string Code { get; } }
        public abstract class AggregateRoot<TId> : IEntity where TId : struct { public TId Id { get; protected set; } }
        public abstract class Entity<TId> : IEntity where TId : struct { public TId Id { get; protected set; } }
        public readonly record struct OrderId(Guid Value);
        public readonly record struct LineId(Guid Value);
        """;

    /// <summary>Verifies LS1013 checks switches over closed domain unions in Application and flags non-throwing discard arms.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1013_WidenedAndRejectsNonThrowingDiscardArmsAsync()
    {
        const string stateSource = """
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders.States;

            internal abstract record OrderState : IDomainState
            {
                public abstract string Code { get; }
            }

            internal sealed record OrderDraftState : OrderState
            {
                public override string Code => "draft";
            }

            internal sealed record OrderConfirmedState : OrderState
            {
                public override string Code => "confirmed";
            }
            """;

        const string appBadSource = """
            using System;
            using System.Diagnostics;
            using Storefront.Ordering.Domain.Orders.States;

            namespace Storefront.Ordering.Application.Orders.GetOrder;

            internal sealed class OrderLabelMapper
            {
                public string MapFallback(OrderState state) => state switch
                {
                    OrderDraftState => "draft",
                    OrderConfirmedState => "confirmed",
                    _ => "unknown",
                };

                public string MapMissing(OrderState state) => state switch
                {
                    OrderDraftState => "draft",
                    _ => throw new UnreachableException(),
                };

                public string? MapStatementFallback(OrderState state)
                {
                    switch (state)
                    {
                        case OrderDraftState:
                            return "draft";
                        case OrderConfirmedState:
                            return "confirmed";
                        default:
                            return null;
                    }
                }
            }
            """;

        const string appGoodSource = """
            using System.Diagnostics;
            using Storefront.Ordering.Domain.Orders.States;

            namespace Storefront.Ordering.Application.Orders.GetOrder;

            internal sealed class GoodOrderLabelMapper
            {
                public string MapExhaustive(OrderState state) => state switch
                {
                    OrderDraftState => "draft",
                    OrderConfirmedState => "confirmed",
                    _ => throw new UnreachableException(),
                };

                public string MapPrimitive(string raw) => raw switch
                {
                    "a" => "A",
                    _ => "other",
                };

                public string MapStatementThrowing(OrderState state)
                {
                    switch (state)
                    {
                        case OrderDraftState:
                            return "draft";
                        case OrderConfirmedState:
                            return "confirmed";
                        default:
                            throw new UnreachableException();
                    }
                }

                public string MapNoDiscard(OrderState state) => state switch
                {
                    OrderDraftState => "draft",
                    OrderConfirmedState => "confirmed",
                };
            }
            """;

        var badDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (stateSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/States/OrderState.cs"),
                (appBadSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Application/Orders/GetOrder/OrderLabelMapper.cs"),
            ],
            new ExhaustiveSwitchAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS1013")).IsEqualTo(3);

        var goodDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (stateSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/States/OrderState.cs"),
                (appGoodSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Application/Orders/GetOrder/GoodOrderLabelMapper.cs"),
            ],
            new ExhaustiveSwitchAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(goodDiags.Count(d => d.Id == "LS1013")).IsEqualTo(0);
    }

    /// <summary>Verifies LS1016 flags IValueObject properties holding AggregateRoot or IEntity directly or in collections.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1016_FlagsValueObjectHoldingEntityOrRootAsync()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class Order : AggregateRoot<OrderId> { }
            internal sealed class OrderLine : Entity<LineId> { }
            internal sealed class CustomEntity : IEntity { }

            internal sealed record BadSummary : IValueObject
            {
                public Order Root { get; init; } = new();
                public IReadOnlyList<Order> Roots { get; init; } = [];
                public ImmutableArray<OrderLine> Lines { get; init; } = [];
                public CustomEntity Item { get; init; } = new();
            }

            internal sealed record GoodSummary : IValueObject
            {
                public OrderId OrderId { get; init; }
                public IReadOnlyList<LineId> LineIds { get; init; } = [];
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Summary.cs"),
            ],
            new AggregateReferenceAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1016")).IsEqualTo(4);
    }

    /// <summary>Verifies LS1030 flags nullable properties on Domain model types and ignores non-nullable, static, override, explicit interface, and generated members.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1030_FlagsNullablePropertiesInDomainAsync()
    {
        const string badSource = """
            using System;
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal interface INullableContract { string? Optional { get; } }

            internal sealed class Order : AggregateRoot<OrderId>
            {
                public DateTimeOffset? CancelledAt { get; private set; }
                public string? Note { get; private set; }
                public static string? StaticNote { get; }
                public string CleanNote { get; private set; } = string.Empty;
            }

            internal sealed record OrderMeta : IValueObject, INullableContract
            {
                public int? RetryCount { get; init; }
                string? INullableContract.Optional => null;
            }

            internal abstract record OrderState : IDomainState
            {
                public abstract string Code { get; }
                public string? Reason { get; init; }
            }

            internal sealed record OrderChild : Entity<LineId>
            {
                public decimal? Discount { get; init; }
            }
            """;

        const string generatedSource = """
            using System;
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed record GeneratedVo : IValueObject
            {
                public DateTimeOffset? Stamp { get; init; }
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (badSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Order.cs"),
                (generatedSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/GeneratedVo.generated.cs"),
            ],
            new DomainNullablePropertyAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        // Order.CancelledAt, Order.Note, OrderMeta.RetryCount, OrderState.Reason, OrderChild.Discount = 5
        Expect.That(diags.Count(d => d.Id == "LS1030")).IsEqualTo(5);
    }

    /// <summary>Verifies LS1031 flags IValueObject records with unoverridden collections or non-record classes without Equals(object?).</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1031_FlagsBrokenValueObjectRecordEqualityAsync()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Linq;
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed class PlainClass
            {
                public string Value { get; init; } = string.Empty;
            }

            internal sealed class EqualClass
            {
                public string Value { get; init; } = string.Empty;
                public override bool Equals(object? obj) => obj is EqualClass other && other.Value == Value;
                public override int GetHashCode() => Value.GetHashCode(StringComparison.Ordinal);
            }

            internal sealed record BadCollections : IValueObject
            {
                public IReadOnlyList<string> Tags { get; init; } = [];
                public ImmutableArray<int> Counts { get; init; } = [];
                public string[] Codes { get; init; } = [];
                public PlainClass Plain { get; init; } = new();
                public EqualClass Equal { get; init; } = new();
                public string Name { get; init; } = string.Empty;
                public IReadOnlyList<string> ComputedTags => Tags;
            }

            internal sealed record GoodCollections : IValueObject
            {
                public IReadOnlyList<string> Tags { get; init; } = [];
                public bool Equals(GoodCollections? other) => other is not null && Tags.SequenceEqual(other.Tags);
                public override int GetHashCode() => Tags.Aggregate(0, (h, t) => HashCode.Combine(h, t));
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Collections.cs"),
            ],
            new ValueObjectEqualityAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        // Tags, Counts, Codes, Plain = 4
        Expect.That(diags.Count(d => d.Id == "LS1031")).IsEqualTo(4);
    }

    /// <summary>Verifies LS1032 flags raw string checks on closed-code .Code properties outside the closed type itself.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1032_FlagsClosedCodeStringChecksOutsideOwnerAsync()
    {
        const string source = """
            using System;
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal readonly record struct PaymentMethod : IClosedCode
            {
                private PaymentMethod(string code) { Code = code; }
                public string Code { get; }

                public static PaymentMethod FromCode(string raw)
                {
                    var pm = new PaymentMethod(raw);
                    if (pm.Code == "card" || pm.Code.StartsWith("sepa", StringComparison.Ordinal))
                    {
                        return pm;
                    }

                    return pm;
                }
            }

            internal sealed class OrderPolicy
            {
                public bool Check(PaymentMethod method) =>
                    method.Code.Contains("card")
                    || method.Code.StartsWith("sepa")
                    || method.Code.EndsWith("_eu")
                    || method.Code == "ideal"
                    || "cash" != method.Code;
            }
            """;

        const string appSource = """
            using Storefront.Ordering.Domain.Orders;

            namespace Storefront.Ordering.Application.Orders.PlaceOrder;

            internal sealed class PlaceOrderCheck
            {
                public bool IsCard(PaymentMethod method) => method.Code == "card";
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/PaymentMethod.cs"),
                (appSource, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Application/Orders/PlaceOrder/PlaceOrderCheck.cs"),
            ],
            new ClosedCodeStringCheckAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        // Domain OrderPolicy: 5; Application PlaceOrderCheck: 1; PaymentMethod.FromCode: 0
        Expect.That(diags.Count(d => d.Id == "LS1032")).IsEqualTo(6);
    }

    /// <summary>Verifies LS1033 warns on format-invariant raw string properties and Regex inside AggregateRoot.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1033_WarnsOnPrimitiveObsessionAndRegexInRootAsync()
    {
        const string source = """
            using System.Text.RegularExpressions;
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed partial class Order : AggregateRoot<OrderId>
            {
                public string SupplierIban { get; private set; } = string.Empty;
                public string BuyerEmailAddress { get; private set; } = string.Empty;
                public string Sha256Hex { get; private set; } = string.Empty;
                public string ContentType { get; private set; } = string.Empty;
                public string DisplayLabel { get; private set; } = string.Empty;

                [GeneratedRegex("^NL")]
                private static partial Regex PrefixRegex();

                public bool Check(string value) => new Regex("^[A-Z]+$").IsMatch(value) || Regex.IsMatch(value, "a");
            }

            internal readonly record struct IbanValue : IValueObject
            {
                public string Value { get; init; }
                public bool IsValid() => Regex.IsMatch(Value, "^NL");
            }

            internal readonly record struct CurrencyCodeValue : IClosedCode
            {
                public string Code { get; init; }
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Order.cs"),
            ],
            new DomainPrimitiveObsessionAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        // 4 string properties + GeneratedRegex + new Regex + Regex.IsMatch = 7 warnings
        Expect.That(diags.Count(d => d.Id == "LS1033" && d.Severity == DiagnosticSeverity.Warning)).IsEqualTo(7);
    }

    /// <summary>Verifies LS1034 warns on value objects with 2+ stored bools and entities/roots with 3+ stored bools, ignoring computed getters.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1034_WarnsOnBooleanPropertyTrapsAsync()
    {
        const string source = """
            using Storefront.Kernel;

            namespace Storefront.Ordering.Domain.Orders;

            internal sealed record BadFlags : IValueObject
            {
                public bool IsGiftWrapped { get; init; }
                public bool RequiresSignature { get; init; }
            }

            internal sealed record GoodVo : IValueObject
            {
                public bool IsActive { get; init; }
                public bool IsInactive => !IsActive;
                public bool CanEdit => IsActive;
            }

            internal sealed class BadOrder : AggregateRoot<OrderId>
            {
                public bool IsPaid { get; private set; }
                public bool IsShipped { get; private set; }
                public bool IsArchived { get; private set; }
            }

            internal sealed class GoodOrder : AggregateRoot<OrderId>
            {
                public bool IsPaid { get; private set; }
                public bool IsShipped { get; private set; }
                public bool IsComplete => IsPaid && IsShipped;
                public bool IsOpen => !IsComplete;
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (source, "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Flags.cs"),
            ],
            new DomainBooleanPropertyTrapAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1034" && d.Severity == DiagnosticSeverity.Warning)).IsEqualTo(2);
    }

    /// <summary>Verifies LS1035 flags all four concept-folder organization violations and allows valid recursive layouts.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1035_EnforcesRecursiveConceptFoldersAsync()
    {
        const string receiptRoot = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts;

            internal sealed class Receipt : AggregateRoot<OrderId>
            {
                public ReceiptFileMetadata File { get; private set; } = new();
                public ReceiptDate ExtractedDate { get; private set; } = new ReceiptDateMissing();
            }
            """;

        const string fileMetadata = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts;

            internal sealed record ReceiptFileMetadata : IValueObject
            {
                public ReceiptMediaType MediaType { get; init; } = new();
            }
            """;

        const string mediaType = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts;

            internal sealed record ReceiptMediaType : IValueObject
            {
                public string Value { get; init; } = string.Empty;
            }
            """;

        const string polyUnion = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts;

            internal abstract record ReceiptDate : IValueObject { }
            internal sealed record ReceiptDateMissing : ReceiptDate { }
            """;

        const string singleFileConcept = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Notes;

            internal sealed record ReceiptNote : IValueObject
            {
                public string Text { get; init; } = string.Empty;
            }
            """;

        const string mixedUnionOne = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Extraction;

            internal abstract record ReceiptExtractedDate : IValueObject { }
            internal sealed record ReceiptExtractedDateMissing : ReceiptExtractedDate { }
            """;

        const string mixedUnionTwo = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Extraction;

            internal abstract record ReceiptExtractedSupplier : IValueObject { }
            internal sealed record ReceiptExtractedSupplierMissing : ReceiptExtractedSupplier { }
            """;

        const string fixedEvents = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Events;

            internal sealed class ReceiptUploadedDomainEvent { }
            """;

        var badDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (receiptRoot, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Receipt.cs"),
                (fileMetadata, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/ReceiptFileMetadata.cs"),
                (mediaType, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/ReceiptMediaType.cs"),
                (polyUnion, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/ReceiptDate.cs"),
                (singleFileConcept, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Notes/ReceiptNote.cs"),
                (mixedUnionOne, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Extraction/ReceiptExtractedDate.cs"),
                (mixedUnionTwo, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Extraction/ReceiptExtractedSupplier.cs"),
                (fixedEvents, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Events/ReceiptUploadedDomainEvent.cs"),
            ],
            new DomainConceptFolderAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        // (a) Notes/ReceiptNote, (b) Receipts/ReceiptDate, (c) Extraction/ReceiptExtractedSupplier, (d) Receipts/ReceiptMediaType = 4
        Expect.That(badDiags.Count(d => d.Id == "LS1035" && d.Severity == DiagnosticSeverity.Error)).IsEqualTo(4);

        const string goodRoot = """
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain.Receipts.File;
            using Storefront.Bookkeeping.Domain.Receipts.Date;

            namespace Storefront.Bookkeeping.Domain.Receipts;

            internal sealed class Receipt : AggregateRoot<OrderId>
            {
                public ReceiptFileMetadata File { get; private set; } = new();
                public ReceiptDate ExtractedDate { get; private set; } = new ReceiptDateMissing();
            }
            """;

        const string goodFileMeta = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.File;

            internal sealed record ReceiptFileMetadata : IValueObject
            {
                public ReceiptMediaType MediaType { get; init; } = new();
            }
            """;

        const string goodMedia = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.File;

            internal sealed record ReceiptMediaType : IValueObject
            {
                public string Value { get; init; } = string.Empty;
            }
            """;

        const string goodDateBase = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Date;

            internal abstract record ReceiptDate : IValueObject { }
            """;

        const string goodDateMissing = """
            namespace Storefront.Bookkeeping.Domain.Receipts.Date;

            internal sealed record ReceiptDateMissing : ReceiptDate { }
            """;

        const string goodParentWithSubfolder = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Extraction;

            internal sealed record ReceiptExtraction : IValueObject { }
            """;

        const string goodNestedDateBase = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Receipts.Extraction.Date;

            internal abstract record ReceiptExtractedDate : IValueObject { }
            """;

        const string goodNestedDateMissing = """
            namespace Storefront.Bookkeeping.Domain.Receipts.Extraction.Date;

            internal sealed record ReceiptExtractedDateMissing : ReceiptExtractedDate { }
            """;

        var goodDiags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Contracts.cs"),
                (goodRoot, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Receipt.cs"),
                (goodFileMeta, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/File/ReceiptFileMetadata.cs"),
                (goodMedia, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/File/ReceiptMediaType.cs"),
                (goodDateBase, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Date/ReceiptDate.cs"),
                (goodDateMissing, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Date/ReceiptDateMissing.cs"),
                (goodParentWithSubfolder, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Extraction/ReceiptExtraction.cs"),
                (goodNestedDateBase, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Extraction/Date/ReceiptExtractedDate.cs"),
                (goodNestedDateMissing, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Extraction/Date/ReceiptExtractedDateMissing.cs"),
                (fixedEvents, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Receipts/Events/ReceiptUploadedDomainEvent.cs"),
            ],
            new DomainConceptFolderAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(goodDiags.Count(d => d.Id == "LS1035")).IsEqualTo(0);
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
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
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
            MetadataReference.CreateFromFile(typeof(Regex).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ImmutableArray).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.Immutable.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Diagnostics.Process.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Text.RegularExpressions.dll")),
        ];
    }
}
