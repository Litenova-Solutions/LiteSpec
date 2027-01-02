using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies hardened LS2018 (blocking Domain, Kernel, Rulebooks, ITypedId, and IValueObject in WebApi, ModuleApi, and Mcp)
///     and LS2111 (forbidding Domain, Kernel, Rulebooks, ValueObject, closed-code, and TypedId types on carriers and wire DTOs).
/// </summary>
public sealed class CarrierAndWebApiBoundaryVerification
{
    private const string SharedStubs = """
        namespace LiteDomain
        {
            public interface IValueObject { }
            public interface ITypedId { System.Guid Value { get; } }
            public interface IAggregateRoot { }
            public abstract class DomainException : System.Exception
            {
                protected DomainException(string code, string message) : base(message) { Code = code; }
                public string Code { get; }
            }
        }

        namespace LiteBus.Commands.Abstractions
        {
            public interface ICommand<TResult> { }
            public interface ICommandHandler<in TCommand, TResult> { }
        }

        namespace LiteBus.Messaging.Abstractions
        {
            public interface IMessage { }
            public interface IProducesResult<out TResult> : IMessage { }
            public interface IReadOnlyMessage : IMessage { }
        }
        """;

    private const string KernelStubs = """
        namespace Storefront.Kernel.Finance
        {
            using LiteDomain;

            public readonly record struct Money : IValueObject
            {
                public Money(decimal amount, string currency)
                {
                    Amount = amount;
                    Currency = currency;
                }

                public decimal Amount { get; }
                public string Currency { get; }
            }
        }

        namespace Storefront.Kernel.Identities
        {
            using System;
            using LiteDomain;

            public readonly record struct BusinessId : ITypedId
            {
                private BusinessId(Guid value) { Value = value; }
                public Guid Value { get; }
                public static BusinessId From(Guid value) => new(value);
            }
        }
        """;

    private const string RulebookStubs = """
        namespace Storefront.Regulations.Vat
        {
            using LiteDomain;

            public readonly record struct VatBoxCode : IValueObject
            {
                private VatBoxCode(string code) { Code = code; }
                public string Code { get; }
                public static VatBoxCode Parse(string code) => new(code);
            }
        }
        """;

    /// <summary>Verifies LS2018 rejects compiled Rulebooks, Kernel VOs, and TypedIds in WebApi, ModuleApi, and Mcp.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2018_RejectsRulebooksKernelAndTypedIdsInWebApiAndMcpAsync()
    {
        var refs = BuildSharedReferences(out var sharedRef, out var kernelRef, out var rulebookRef);

        const string webApiLeak = """
            namespace Storefront.Taxes.WebApi.VatFilings.GetVatReturn;
            using Storefront.Kernel.Finance;
            using Storefront.Kernel.Identities;
            using Storefront.Regulations.Vat;

            internal sealed class GetVatReturnEndpoint
            {
                public VatBoxCode Box => VatBoxCode.Parse("1a");
                public BusinessId Id => BusinessId.From(System.Guid.Empty);
                public Money Total => new(10m, "EUR");
            }
            """;

        const string mcpLeak = """
            namespace Storefront.WebApi.Mcp;
            using Storefront.Regulations.Vat;

            internal sealed class McpServerEndpoint
            {
                public VatBoxCode Box => VatBoxCode.Parse("1a");
            }
            """;

        var webApiDiags = await RunAnalyzersAsync(
            [(webApiLeak, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/WebApi/VatFilings/GetVatReturn/GetVatReturnEndpoint.cs")],
            [new LayerDirectionAnalyzer()],
            "Storefront.Taxes",
            [.. refs, sharedRef, kernelRef, rulebookRef]).ConfigureAwait(false);

        var mcpDiags = await RunAnalyzersAsync(
            [(mcpLeak, "/repo/apps/api/Hosts/Storefront.WebApi/Mcp/McpServerEndpoint.cs")],
            [new LayerDirectionAnalyzer()],
            "Storefront.WebApi",
            [.. refs, sharedRef, kernelRef, rulebookRef]).ConfigureAwait(false);

        Expect.That(webApiDiags.Count(d => d.Id == "LS2018") >= 3).IsTrue();
        Expect.That(mcpDiags.Any(d => d.Id == "LS2018")).IsTrue();
    }

    /// <summary>Verifies LS2111 flags Domain, Kernel, Rulebooks, ValueObject, and TypedId properties on Commands, Results, Operations, and WebApi DTOs.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2111_FlagsDomainKernelRulebooksAndTypedIdsOnCarriersAndWireDtosAsync()
    {
        var refs = BuildSharedReferences(out var sharedRef, out var kernelRef, out var rulebookRef);

        const string domainNumber = """
            namespace Storefront.Taxes.Domain.VatFilings;
            using LiteDomain;

            internal readonly record struct VatFilingPeriod : IValueObject
            {
                public VatFilingPeriod(int year) { Year = year; }
                public int Year { get; }
            }
            """;

        const string leakyCommand = """
            namespace Storefront.Taxes.Application.VatFilings.SubmitVat;
            using System.Collections.Generic;
            using LiteBus.Commands.Abstractions;
            using Storefront.Kernel.Finance;
            using Storefront.Kernel.Identities;
            using Storefront.Regulations.Vat;
            using Storefront.Taxes.Domain.VatFilings;

            internal sealed class SubmitVatCommand : ICommand<SubmitVatCommandResult>
            {
                public required BusinessId BusinessId { get; init; }
                public required VatFilingPeriod Period { get; init; }
                public required Money? Total { get; init; }
                public required IReadOnlyList<VatBoxCode> Boxes { get; init; }
            }

            internal sealed class SubmitVatCommandResult
            {
                public required BusinessId BusinessId { get; init; }
            }
            """;

        const string leakyWebApiDto = """
            namespace Storefront.Taxes.WebApi.VatFilings;
            using Storefront.Kernel.Finance;
            using Storefront.Regulations.Vat;

            public sealed class VatBoxLineDto
            {
                public required VatBoxCode Box { get; init; }
                public required Money Amount { get; init; }
            }
            """;

        const string leakyContractsOperation = """
            namespace Storefront.Taxes.Contracts.VatFilings.SubmitVat;
            using LiteBus.Messaging.Abstractions;
            using Storefront.Kernel.Identities;

            public sealed class SubmitVatOperation : IProducesResult<SubmitVatOperationResult>
            {
                public required BusinessId BusinessId { get; init; }
            }

            public sealed class SubmitVatOperationResult
            {
                public required BusinessId BusinessId { get; init; }
            }
            """;

        var moduleDiags = await RunAnalyzersAsync(
            [
                (domainNumber, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Domain/VatFilings/VatFilingPeriod.cs"),
                (leakyCommand, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Application/VatFilings/SubmitVat/SubmitVatCommand.cs"),
                (leakyWebApiDto, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/WebApi/VatFilings/VatBoxLineDto.cs"),
            ],
            [new CarrierDomainLeakAnalyzer()],
            "Storefront.Taxes",
            [.. refs, sharedRef, kernelRef, rulebookRef]).ConfigureAwait(false);

        var contractsDiags = await RunAnalyzersAsync(
            [
                (leakyContractsOperation, "/repo/apps/api/Modules/Taxes/Storefront.Taxes.Contracts/VatFilings/SubmitVat/SubmitVatOperation.cs"),
            ],
            [new CarrierDomainLeakAnalyzer()],
            "Storefront.Taxes.Contracts",
            [.. refs, sharedRef, kernelRef, rulebookRef]).ConfigureAwait(false);

        Expect.That(moduleDiags.Count(d => d.Id == "LS2111")).IsEqualTo(7);
        Expect.That(contractsDiags.Count(d => d.Id == "LS2111")).IsEqualTo(2);
    }

    /// <summary>Verifies LS2111 passes cleanly on primitive carriers, plain wire DTOs, Handlers, and TypedId definitions themselves.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2111_AllowsPrimitiveCarriersHandlersAndTypedIdDefinitionsAsync()
    {
        var refs = BuildSharedReferences(out var sharedRef, out var kernelRef, out var rulebookRef);

        const string cleanCommand = """
            namespace Storefront.Taxes.Application.VatFilings.SubmitVat;
            using System;
            using System.Collections.Generic;
            using LiteBus.Commands.Abstractions;

            internal sealed class SubmitVatCommand : ICommand<SubmitVatCommandResult>
            {
                public required Guid BusinessId { get; init; }
                public required int Year { get; init; }
                public required decimal? TotalAmount { get; init; }
                public required IReadOnlyList<string> BoxCodes { get; init; }
            }

            internal sealed class SubmitVatCommandResult
            {
                public required Guid BusinessId { get; init; }
                public required DateTimeOffset SubmittedAt { get; init; }
            }
            """;

        const string cleanHandler = """
            namespace Storefront.Taxes.Application.VatFilings.SubmitVat;
            using LiteBus.Commands.Abstractions;
            using Storefront.Kernel.Identities;

            internal sealed class SubmitVatCommandHandler : ICommandHandler<SubmitVatCommand, SubmitVatCommandResult>
            {
                public BusinessId LastHandled { get; set; }
            }
            """;

        const string cleanWebApiDto = """
            namespace Storefront.Taxes.WebApi.VatFilings;
            using System;

            public sealed class MoneyDto
            {
                public required decimal Amount { get; init; }
                public required string Currency { get; init; }
            }

            public sealed class VatBoxLineDto
            {
                public required string Box { get; init; }
                public required MoneyDto Amount { get; init; }
            }
            """;

        const string typedIdDefinition = """
            namespace Storefront.Taxes.Contracts.VatFilings;
            using System;
            using LiteDomain;

            public readonly record struct VatFilingId : ITypedId
            {
                private VatFilingId(Guid value) { Value = value; }
                public Guid Value { get; }
            }
            """;

        var moduleDiags = await RunAnalyzersAsync(
            [
                (cleanCommand, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Application/VatFilings/SubmitVat/SubmitVatCommand.cs"),
                (cleanHandler, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/Application/VatFilings/SubmitVat/SubmitVatCommandHandler.cs"),
                (cleanWebApiDto, "/repo/apps/api/Modules/Taxes/Storefront.Taxes/WebApi/VatFilings/VatBoxLineDto.cs"),
            ],
            [new CarrierDomainLeakAnalyzer()],
            "Storefront.Taxes",
            [.. refs, sharedRef, kernelRef, rulebookRef]).ConfigureAwait(false);

        var contractsDiags = await RunAnalyzersAsync(
            [
                (typedIdDefinition, "/repo/apps/api/Modules/Taxes/Storefront.Taxes.Contracts/VatFilings/VatFilingId.cs"),
            ],
            [new CarrierDomainLeakAnalyzer()],
            "Storefront.Taxes.Contracts",
            [.. refs, sharedRef, kernelRef, rulebookRef]).ConfigureAwait(false);

        Expect.That(moduleDiags.Count(d => d.Id == "LS2111")).IsEqualTo(0);
        Expect.That(contractsDiags.Count(d => d.Id == "LS2111")).IsEqualTo(0);
    }

    private static MetadataReference[] BuildSharedReferences(
        out MetadataReference sharedRef,
        out MetadataReference kernelRef,
        out MetadataReference rulebookRef)
    {
        var baseRefs = MetadataReferences();
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);

        var sharedComp = CSharpCompilation.Create(
            "LiteDomain",
            [CSharpSyntaxTree.ParseText(SharedStubs, path: "/repo/packages/LiteDomain/Stubs.cs")],
            baseRefs,
            options);
        sharedRef = sharedComp.ToMetadataReference();

        var kernelComp = CSharpCompilation.Create(
            "Storefront.Kernel",
            [CSharpSyntaxTree.ParseText(KernelStubs, path: "/repo/apps/api/Storefront.Kernel/Kernel.cs")],
            [.. baseRefs, sharedRef],
            options);
        kernelRef = kernelComp.ToMetadataReference();

        var rulebookComp = CSharpCompilation.Create(
            "Storefront.Regulations",
            [CSharpSyntaxTree.ParseText(RulebookStubs, path: "/repo/apps/api/Rulebooks/Regulations/Storefront.Regulations/Vat/VatBoxCode.cs")],
            [.. baseRefs, sharedRef, kernelRef],
            options);
        rulebookRef = rulebookComp.ToMetadataReference();

        return baseRefs;
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer[] analyzers,
        string assemblyName,
        MetadataReference[] references)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers([.. analyzers]);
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
