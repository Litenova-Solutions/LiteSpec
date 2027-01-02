using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies analyzer support for the external LiteDomain packages and the LS1009 vs LS1012 interaction on ITypedId.New().</summary>
public sealed class LiteDomainCompatibilityVerification
{
    private const string LiteDomainSource = """
        using System;
        using System.Collections.Generic;

        namespace LiteDomain;

        public interface ITypedId { Guid Value { get; } }

        public interface IEntityId<TSelf> : ITypedId, ISpanParsable<TSelf>, IEquatable<TSelf>
            where TSelf : struct, IEntityId<TSelf>
        {
            static abstract TSelf New();
            static abstract TSelf From(Guid value);
        }

        public interface IDomainEvent { }
        public interface IDomainState { }
        public interface IValueObject { }
        public interface IEntity { }
        public interface IEntity<out TId> : IEntity where TId : struct, ITypedId { TId Id { get; } }
        public interface IAggregateRoot : IEntity { IReadOnlyList<IDomainEvent> DomainEvents { get; } }
        public interface IAggregateRoot<out TId> : IAggregateRoot, IEntity<TId> where TId : struct, ITypedId { }

        public abstract class Entity<TId> : IEntity<TId> where TId : struct, ITypedId
        {
            public TId Id { get; protected init; }
        }

        public abstract class AggregateRoot<TId> : Entity<TId>, IAggregateRoot<TId> where TId : struct, ITypedId
        {
            public IReadOnlyList<IDomainEvent> DomainEvents => Array.Empty<IDomainEvent>();
        }

        public abstract class DomainException : Exception
        {
            protected DomainException(string message) : base(message) { }
            public abstract string Code { get; }
        }
        """;

    private const string LiteDomainLitePersistSource = """
        using System;
        using LiteDomain;

        namespace LiteDomain.LitePersist;

        public interface IPersistedEntityId<TSelf> : IEntityId<TSelf>
            where TSelf : struct, IPersistedEntityId<TSelf>
        {
        }
        """;

    private const string LiteDomainLiteBusSource = """
        namespace LiteDomain.LiteBus;

        public sealed class DomainExceptionRefusalClassifier
        {
        }
        """;

    private const string ContractsSource = """
        using System;
        using LiteDomain.LitePersist;

        namespace Storefront.Ordering.Contracts.Orders;

        public readonly record struct OrderId : IPersistedEntityId<OrderId>
        {
            private OrderId(Guid value) { Value = value; }
            public Guid Value { get; }
            public static OrderId New() => new(Guid.CreateVersion7());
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

    /// <summary>Verifies LS1001 allows Domain aggregates using LiteDomain and referencing Contracts typed IDs that implement IPersistedEntityId.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1001_AllowsLiteDomainAndPersistedContractsIdAsync()
    {
        var refs = BuildLiteDomainReferences(out var liteDomainRef, out var litePersistRef, out _, out var contractsRef);
        const string source = """
            namespace Storefront.Ordering.Domain.Orders;
            using LiteDomain;
            using Storefront.Ordering.Contracts.Orders;

            internal sealed class Order : AggregateRoot<OrderId>
            {
                private Order(OrderId id)
                {
                    Id = id;
                }

                public static Order Create(OrderId id) => new(id);
            }
            """;

        var diags = await RunWithReferencesAsync(
            source,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Order.cs",
            [new DomainOuterLayerAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef, litePersistRef, contractsRef]).ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1001")).IsEqualTo(0);
    }

    /// <summary>Verifies LS1001 still rejects direct imports of LiteDomain.LitePersist and LiteDomain.LiteBus inside Domain.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1001_RejectsLiteDomainBridgeNamespacesInDomainAsync()
    {
        var refs = BuildLiteDomainReferences(out var liteDomainRef, out var litePersistRef, out var liteBusRef, out _);
        const string persistImport = """
            namespace Storefront.Ordering.Domain.Orders;
            using LiteDomain.LitePersist;

            internal sealed class BadPersistOrder
            {
            }
            """;

        const string busImport = """
            namespace Storefront.Ordering.Domain.Orders;
            using LiteDomain.LiteBus;

            internal sealed class BadBusOrder
            {
            }
            """;

        var persistDiags = await RunWithReferencesAsync(
            persistImport,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/BadPersistOrder.cs",
            [new DomainOuterLayerAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef, litePersistRef, liteBusRef]).ConfigureAwait(false);

        var busDiags = await RunWithReferencesAsync(
            busImport,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/BadBusOrder.cs",
            [new DomainOuterLayerAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef, litePersistRef, liteBusRef]).ConfigureAwait(false);

        Expect.That(persistDiags.Count(d => d.Id == "LS1001")).IsEqualTo(1);
        Expect.That(busDiags.Count(d => d.Id == "LS1001")).IsEqualTo(1);
    }

    /// <summary>Verifies LS2018 allows Application files to reference LiteDomain types, allows WebApi IFaultRefusalClassifier to reference DomainException, and rejects IAggregateRoot in WebApi endpoints.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2018_AllowsLiteDomainReferencesInApplicationAndWebApiAsync()
    {
        var refs = BuildLiteDomainReferences(out var liteDomainRef, out var litePersistRef, out var liteBusRef, out _);
        const string appSource = """
            namespace Storefront.Ordering.Application.Orders.GetOrder;
            using LiteDomain;

            internal sealed class GetOrderQueryHandler
            {
                public bool IsAggregate(object value) => value is IAggregateRoot;
                public bool IsDomainFault(System.Exception error) => error is DomainException;
            }
            """;

        const string webApiClassifierSource = """
            namespace LiteBus.Messaging.Abstractions
            {
                public readonly struct Refusal { }
                public interface IFaultRefusalClassifier
                {
                    bool TryClassify(System.Exception exception, out Refusal refusal);
                }
            }

            namespace Storefront.Ordering.WebApi
            {
                using System;
                using LiteBus.Messaging.Abstractions;
                using LiteDomain;

                internal sealed class OrderingRefusalClassifier : IFaultRefusalClassifier
                {
                    public bool TryClassify(Exception exception, out Refusal refusal)
                    {
                        refusal = default;
                        return exception is DomainException;
                    }
                }
            }
            """;

        const string webApiEndpointLeakSource = """
            namespace Storefront.Ordering.WebApi.Orders.GetOrder;
            using LiteDomain;

            internal sealed class GetOrderEndpoint
            {
                public bool IsAggregate(object value) => value is IAggregateRoot;
            }
            """;

        var appDiags = await RunWithReferencesAsync(
            appSource,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Application/Orders/GetOrder/GetOrderQueryHandler.cs",
            [new LayerDirectionAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef, litePersistRef, liteBusRef]).ConfigureAwait(false);

        var classifierDiags = await RunWithReferencesAsync(
            webApiClassifierSource,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/WebApi/OrderingRefusalClassifier.cs",
            [new LayerDirectionAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef, litePersistRef, liteBusRef]).ConfigureAwait(false);

        var endpointLeakDiags = await RunWithReferencesAsync(
            webApiEndpointLeakSource,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/WebApi/Orders/GetOrder/GetOrderEndpoint.cs",
            [new LayerDirectionAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef, litePersistRef, liteBusRef]).ConfigureAwait(false);

        Expect.That(appDiags.Count(d => d.Id == "LS2018")).IsEqualTo(0);
        Expect.That(classifierDiags.Count(d => d.Id == "LS2018")).IsEqualTo(0);
        Expect.That(endpointLeakDiags.Count(d => d.Id == "LS2018")).IsEqualTo(1);
    }

    /// <summary>Verifies LS1009 exempts Guid.CreateVersion7() inside ITypedId.New() while still flagging it inside ordinary aggregate methods.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1009_ExemptsGuidFactoryInsideTypedIdNewOnlyAsync()
    {
        var refs = BuildLiteDomainReferences(out var liteDomainRef, out _, out _, out _);
        const string kernelTypedId = """
            namespace Storefront.Kernel.Domain.Identities;
            using System;
            using LiteDomain;

            public readonly record struct BusinessId : ITypedId, ISpanParsable<BusinessId>
            {
                private BusinessId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static BusinessId New() => new(Guid.CreateVersion7());
                public static BusinessId From(Guid value) => value == Guid.Empty ? throw new ArgumentException() : new(value);
                public static BusinessId Parse(string s, IFormatProvider? provider) => From(Guid.Parse(s, provider));
                public static bool TryParse(string? s, IFormatProvider? provider, out BusinessId result) => TryParse(s.AsSpan(), provider, out result);
                public static BusinessId Parse(ReadOnlySpan<char> s, IFormatProvider? provider) => From(Guid.Parse(s, provider));
                public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out BusinessId result)
                {
                    if (Guid.TryParse(s, provider, out var g) && g != Guid.Empty) { result = new(g); return true; }
                    result = default;
                    return false;
                }
            }
            """;

        const string aggregateWithGuidCall = """
            namespace Storefront.Ordering.Domain.Orders;
            using System;

            internal sealed class Order
            {
                public Guid GenerateCorrelationId() => Guid.CreateVersion7();
            }
            """;

        var typedIdDiags = await RunWithReferencesAsync(
            kernelTypedId,
            "/repo/apps/api/src/Storefront.Kernel/Domain/Identities/BusinessId.cs",
            [new NondeterministicReadAnalyzer()],
            "Storefront.Kernel",
            [.. refs, liteDomainRef]).ConfigureAwait(false);

        var aggregateDiags = await RunWithReferencesAsync(
            aggregateWithGuidCall,
            "/repo/apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/Order.cs",
            [new NondeterministicReadAnalyzer()],
            "Storefront.Ordering",
            [.. refs, liteDomainRef]).ConfigureAwait(false);

        Expect.That(typedIdDiags.Count(d => d.Id == "LS1009")).IsEqualTo(0);
        Expect.That(aggregateDiags.Count(d => d.Id == "LS1009")).IsEqualTo(1);
    }

    private static MetadataReference[] BaseReferences()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        ];
    }

    private static MetadataReference[] BuildLiteDomainReferences(
        out MetadataReference liteDomainRef,
        out MetadataReference litePersistRef,
        out MetadataReference liteBusRef,
        out MetadataReference contractsRef)
    {
        var baseRefs = BaseReferences();
        liteDomainRef = EmitReference("LiteDomain", LiteDomainSource, baseRefs);
        litePersistRef = EmitReference("LiteDomain.LitePersist", LiteDomainLitePersistSource, [.. baseRefs, liteDomainRef]);
        liteBusRef = EmitReference("LiteDomain.LiteBus", LiteDomainLiteBusSource, [.. baseRefs, liteDomainRef]);
        contractsRef = EmitReference("Storefront.Ordering.Contracts", ContractsSource, [.. baseRefs, liteDomainRef, litePersistRef]);
        return baseRefs;
    }

    private static MetadataReference EmitReference(string assemblyName, string source, MetadataReference[] references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source)],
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

    private static async Task<ImmutableArray<Diagnostic>> RunWithReferencesAsync(
        string source,
        string path,
        ImmutableArray<DiagnosticAnalyzer> analyzers,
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
        var withAnalyzers = compilation.WithAnalyzers(analyzers);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
