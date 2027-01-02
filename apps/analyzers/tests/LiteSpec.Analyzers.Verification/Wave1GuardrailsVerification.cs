using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies Wave 1 updates to LS1006, LS1012, LS1023, LS2090, and LS2108.</summary>
public sealed class Wave1GuardrailsVerification
{
    private const string KernelDomainStub = """
        using System;

        namespace Storefront.Kernel.Domain
        {
            public interface ITypedId { Guid Value { get; } }
            public interface IEntityId<TSelf> : ITypedId, ISpanParsable<TSelf>, IEquatable<TSelf>
                where TSelf : struct, IEntityId<TSelf>
            {
                static abstract TSelf New();
                static abstract TSelf From(Guid value);
            }
            public abstract class DomainException : Exception
            {
                protected DomainException(string message) : base(message) { }
                public abstract string Code { get; }
            }
        }
        """;

    /// <summary>Verifies LS1006 rejects module-root Domain/Exceptions/ and HTTP status flags while allowing Domain/{Aggregate}/Exceptions/ and Kernel/Domain/RuleNotStatedException.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1006_BansModuleRootExceptionsAndHttpStatusFlagsAsync()
    {
        const string rootException = KernelDomainStub + """
            namespace Storefront.Billing.Domain.Exceptions;
            using Storefront.Kernel.Domain;

            internal sealed class InvoiceMissingDomainException : DomainException
            {
                public InvoiceMissingDomainException() : base("Missing") { }
                public override string Code => "billing.missing";
            }
            """;

        const string aggregateException = KernelDomainStub + """
            namespace Storefront.Billing.Domain.Orders.Exceptions;
            using Storefront.Kernel.Domain;

            internal sealed class OrderMissingDomainException : DomainException
            {
                public OrderMissingDomainException() : base("Missing") { }
                public override string Code => "ordering.missing";
            }
            """;

        const string httpFlagException = KernelDomainStub + """
            namespace Storefront.Billing.Domain.Orders.Exceptions;
            using Storefront.Kernel.Domain;

            internal sealed class OrderNotFoundDomainException : DomainException
            {
                public OrderNotFoundDomainException() : base("Missing") { }
                public override string Code => "ordering.not_found";
                public bool IsNotFound => true;
            }
            """;

        const string kernelBaseWithHttpFlag = """
            using System;
            namespace Storefront.Kernel.Domain;
            public abstract class DomainException : Exception
            {
                protected DomainException(string message) : base(message) { }
                public abstract string Code { get; }
                public virtual bool IsUnprocessable => false;
            }
            public sealed class RuleNotStatedException : DomainException
            {
                public RuleNotStatedException() : base("Not stated") { }
                public override string Code => "kernel.rule_not_stated";
            }
            """;

        const string cleanKernelException = """
            using System;
            namespace Storefront.Kernel.Domain;
            public abstract class DomainException : Exception
            {
                protected DomainException(string message) : base(message) { }
                public abstract string Code { get; }
            }
            public sealed class RuleNotStatedException : DomainException
            {
                public RuleNotStatedException() : base("Not stated") { }
                public override string Code => "kernel.rule_not_stated";
            }
            """;

        var rootDiags = await RunAsync(
            rootException,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Exceptions/InvoiceMissingDomainException.cs",
            new DomainExceptionAnalyzer(),
            "Storefront.Billing").ConfigureAwait(false);

        var aggDiags = await RunAsync(
            aggregateException,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Orders/Exceptions/OrderMissingDomainException.cs",
            new DomainExceptionAnalyzer(),
            "Storefront.Billing").ConfigureAwait(false);

        var httpFlagDiags = await RunAsync(
            httpFlagException,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Domain/Orders/Exceptions/OrderNotFoundDomainException.cs",
            new DomainExceptionAnalyzer(),
            "Storefront.Billing").ConfigureAwait(false);

        var kernelHttpDiags = await RunAsync(
            kernelBaseWithHttpFlag,
            "/repo/apps/api/src/Storefront.Kernel/Domain/DomainException.cs",
            new DomainExceptionAnalyzer(),
            "Storefront.Kernel").ConfigureAwait(false);

        var cleanKernelDiags = await RunAsync(
            cleanKernelException,
            "/repo/apps/api/src/Storefront.Kernel/Domain/DomainException.cs",
            new DomainExceptionAnalyzer(),
            "Storefront.Kernel").ConfigureAwait(false);

        Expect.That(rootDiags.Count(d => d.Id == "LS1006")).IsEqualTo(1);
        Expect.That(aggDiags.Count(d => d.Id == "LS1006")).IsEqualTo(0);
        Expect.That(httpFlagDiags.Count(d => d.Id == "LS1006")).IsEqualTo(1);
        Expect.That(kernelHttpDiags.Count(d => d.Id == "LS1006")).IsEqualTo(1);
        Expect.That(cleanKernelDiags.Count(d => d.Id == "LS1006")).IsEqualTo(0);
    }

    /// <summary>Verifies LS1012 requires ISpanParsable and static New()/From(Guid) factories.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1012_RequiresSpanParsableAndFactoriesAsync()
    {
        const string validId = KernelDomainStub + """
            namespace Storefront.Ordering.Contracts.Orders;
            using System;
            using Storefront.Kernel.Domain;

            public readonly record struct OrderId : IEntityId<OrderId>
            {
                private OrderId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static OrderId New() => new(Guid.NewGuid());
                public static OrderId From(Guid value) => value == Guid.Empty ? throw new ArgumentException() : new(value);
                public static OrderId Parse(string s, IFormatProvider? provider) => From(Guid.Parse(s, provider));
                public static bool TryParse(string? s, IFormatProvider? provider, out OrderId result) => TryParse(s.AsSpan(), provider, out result);
                public static OrderId Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => From(Guid.Parse(s, provider));
                public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out OrderId result)
                {
                    if (Guid.TryParse(s, provider, out var g) && g != Guid.Empty) { result = new(g); return true; }
                    result = default;
                    return false;
                }
            }
            """;

        const string onlyIParsable = KernelDomainStub + """
            namespace Storefront.Ordering.Contracts.Orders;
            using System;
            using Storefront.Kernel.Domain;

            public readonly record struct LegacyOrderId : ITypedId, IParsable<LegacyOrderId>
            {
                private LegacyOrderId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static LegacyOrderId New() => new(Guid.NewGuid());
                public static LegacyOrderId From(Guid value) => value == Guid.Empty ? throw new ArgumentException() : new(value);
                public static LegacyOrderId Parse(string s, IFormatProvider? provider) => From(Guid.Parse(s, provider));
                public static bool TryParse(string? s, IFormatProvider? provider, out LegacyOrderId result)
                {
                    result = default;
                    return false;
                }
            }
            """;

        const string missingFromFactory = KernelDomainStub + """
            namespace Storefront.Ordering.Contracts.Orders;
            using System;
            using Storefront.Kernel.Domain;

            public readonly record struct BrokenOrderId : ITypedId, ISpanParsable<BrokenOrderId>
            {
                private BrokenOrderId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static BrokenOrderId New() => new(Guid.Empty);
                public static BrokenOrderId Parse(string s, IFormatProvider? provider) => default;
                public static bool TryParse(string? s, IFormatProvider? provider, out BrokenOrderId result) { result = default; return false; }
                public static BrokenOrderId Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => default;
                public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out BrokenOrderId result) { result = default; return false; }
            }
            """;

        var validDiags = await RunAsync(
            validId,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Contracts/Orders/OrderId.cs",
            new TypedIdentifierAnalyzer(),
            "Storefront.Ordering.Contracts").ConfigureAwait(false);

        var legacyDiags = await RunAsync(
            onlyIParsable,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Contracts/Orders/LegacyOrderId.cs",
            new TypedIdentifierAnalyzer(),
            "Storefront.Ordering.Contracts").ConfigureAwait(false);

        var missingFactoryDiags = await RunAsync(
            missingFromFactory,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering.Contracts/Orders/BrokenOrderId.cs",
            new TypedIdentifierAnalyzer(),
            "Storefront.Ordering.Contracts").ConfigureAwait(false);

        Expect.That(validDiags.Count(d => d.Id == "LS1012")).IsEqualTo(0);
        Expect.That(legacyDiags.Count(d => d.Id == "LS1012")).IsEqualTo(1);
        Expect.That(missingFactoryDiags.Count(d => d.Id == "LS1012")).IsEqualTo(1);

        const string invalidKernelId = KernelDomainStub + """
            namespace Storefront.Kernel.Values;
            using System;
            using Storefront.Kernel.Domain;

            public readonly record struct BusinessId : ITypedId, IParsable<BusinessId>
            {
                private BusinessId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static BusinessId New() => new(Guid.NewGuid());
                public static BusinessId From(Guid value) => value == Guid.Empty ? throw new ArgumentException() : new(value);
                public static BusinessId Parse(string s, IFormatProvider? provider) => From(Guid.Parse(s, provider));
                public static bool TryParse(string? s, IFormatProvider? provider, out BusinessId result)
                {
                    result = default;
                    return false;
                }
            }
            """;

        var kernelDiags = await RunAsync(
            invalidKernelId,
            "/repo/apps/api/src/Storefront.Kernel/Values/BusinessId.cs",
            new TypedIdentifierAnalyzer(),
            "Storefront.Kernel").ConfigureAwait(false);

        Expect.That(kernelDiags.Count(d => d.Id == "LS1012")).IsEqualTo(1);
    }

    /// <summary>Verifies LS1023 bans Domain/Services/ and *DomainService while allowing stateless *Policy types under Domain/{Aggregate}/.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1023_BansDomainServicesFolderAndSuffixAsync()
    {
        const string inServicesFolder = "namespace Storefront.Invoicing.Domain.Services; internal sealed class InvoicePricing { }";
        const string bannedSuffix = "namespace Storefront.Invoicing.Domain.Invoices; internal sealed class InvoicePricingDomainService { }";
        const string allowedPolicy = "namespace Storefront.Invoicing.Domain.Invoices; internal sealed class InvoicePricingPolicy { }";

        var folderDiags = await RunAsync(
            inServicesFolder,
            "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Services/InvoicePricing.cs",
            new DomainServiceAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        var suffixDiags = await RunAsync(
            bannedSuffix,
            "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/InvoicePricingDomainService.cs",
            new DomainServiceAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        var policyDiags = await RunAsync(
            allowedPolicy,
            "/repo/apps/api/Modules/Invoicing/Storefront.Invoicing/Domain/Invoices/InvoicePricingPolicy.cs",
            new DomainServiceAnalyzer(),
            "Storefront.Invoicing").ConfigureAwait(false);

        Expect.That(folderDiags.Count(d => d.Id == "LS1023")).IsEqualTo(1);
        Expect.That(suffixDiags.Count(d => d.Id == "LS1023")).IsEqualTo(1);
        Expect.That(policyDiags.Count(d => d.Id == "LS1023")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2090 catches SQLite raw storage types and literals outside sanctioned Persistence folders.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2090_FlagsSqliteRawStorageOutsidePersistenceAsync()
    {
        const string source = """
            namespace Microsoft.Data.Sqlite
            {
                public sealed class SqliteConnection { }
                public sealed class SqliteCommand { }
            }
            namespace Storefront.Billing.Application.Health
            {
                using Microsoft.Data.Sqlite;
                internal sealed class CheckDbQueryHandler
                {
                    public void Check()
                    {
                        var conn = new SqliteConnection();
                        var cmd = new SqliteCommand();
                        var sql = "SELECT name FROM sqlite_master";
                        var pragma = "PRAGMA journal_mode=WAL";
                    }
                }
            }
            """;

        var badDiags = await RunAsync(
            source,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Application/Health/CheckDbQueryHandler.cs",
            new RawStorageAccessAnalyzer(),
            "Storefront.Billing").ConfigureAwait(false);

        var goodDiags = await RunAsync(
            source,
            "/repo/apps/api/Modules/Billing/Storefront.Billing/Infrastructure/Persistence/Health/CheckDbQueryHandler.cs",
            new RawStorageAccessAnalyzer(),
            "Storefront.Billing").ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2090")).IsEqualTo(4);
        Expect.That(goodDiags.Count(d => d.Id == "LS2090")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2108 flags inline string literals in LitePersist maps and allows constant-backed maps.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2108_FlagsInlineStringsInPersistenceMapsAndAllowsConstantsAsync()
    {
        const string stubs = """
            namespace LitePersist.Abstractions.Documents
            {
                public interface IDocumentMap<T> { void Configure(DocumentBuilder<T> builder); }
                public sealed class DocumentBuilder<T>
                {
                    public DocumentBuilder<T> ToTable(string table, string schema = "") => this;
                    public DocumentBuilder<T> Column(string name) => this;
                    public DocumentBuilder<T> Index(string name) => this;
                    public DocumentBuilder<T> UniqueIndex(string name) => this;
                    public DocumentBuilder<T> HasConstraintName(string name) => this;
                }
            }
            namespace Storefront.Ordering.Domain.Orders { internal sealed class Order { } }
            """;

        const string badMap = stubs + """
            namespace Storefront.Ordering.Infrastructure.Persistence.Orders;
            using LitePersist.Abstractions.Documents;
            using Storefront.Ordering.Domain.Orders;

            internal sealed class OrderDocumentMap : IDocumentMap<Order>
            {
                public void Configure(DocumentBuilder<Order> builder)
                {
                    var suffix = "state";
                    builder.ToTable("orders", schema: "ordering")
                        .Column($"col_{suffix}")
                        .Index("ix_orders_state");
                }
            }
            """;

        const string goodMap = stubs + """
            namespace Storefront.Ordering.Infrastructure.Persistence.Orders;
            using LitePersist.Abstractions.Documents;
            using Storefront.Ordering.Domain.Orders;

            internal static class OrderingSchema
            {
                public const string SchemaName = "ordering";
                public const string OrdersTable = "orders";
                public const string StateColumn = "state_code";
                public static readonly string StateIndex = "ix_orders_state";
            }

            internal sealed class OrderDocumentMap : IDocumentMap<Order>
            {
                public void Configure(DocumentBuilder<Order> builder)
                {
                    builder.ToTable(OrderingSchema.OrdersTable, schema: OrderingSchema.SchemaName)
                        .Column(OrderingSchema.StateColumn)
                        .Index(OrderingSchema.StateIndex);
                }
            }
            """;

        var badDiags = await RunAsync(
            badMap,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Infrastructure/Persistence/Orders/OrderDocumentMap.cs",
            new PersistenceMapConstantsAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        var goodDiags = await RunAsync(
            goodMap,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Infrastructure/Persistence/Orders/OrderDocumentMap.cs",
            new PersistenceMapConstantsAnalyzer(),
            "Storefront.Ordering").ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2108")).IsEqualTo(4);
        Expect.That(goodDiags.Count(d => d.Id == "LS2108")).IsEqualTo(0);
    }

    /// <summary>Verifies LS1040 and LS2103 allow a module-shared *PersistenceSchema class at Infrastructure/Persistence/.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task PersistenceSchemaAtModulePersistenceRootPassesLS1040AndLS2103Async()
    {
        const string schemaSource = """
            namespace Storefront.Ordering.Infrastructure.Persistence;
            internal static class OrderingPersistenceSchema
            {
                public const string SchemaName = "ordering";
            }
            """;

        var tree = CSharpSyntaxTree.ParseText(
            schemaSource,
            path: "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Infrastructure/Persistence/OrderingPersistenceSchema.cs");
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };
        var compilation = CSharpCompilation.Create(
            "Storefront.Ordering",
            [tree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var withAnalyzers = compilation.WithAnalyzers([
            new AggregateFolderNamingAnalyzer(),
            new LiteSpec.Analyzers.Rules.Layers.Architecture.RetiredBucketFolderAnalyzer(),
        ]);
        var diags = await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1040" || d.Id == "LS2103")).IsEqualTo(0);
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        string path,
        DiagnosticAnalyzer analyzer,
        string assemblyName)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [tree],
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
