using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Layers.Application;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>Verifies hardened LS2100 private-helper budgets, LS2109 DomainException throws, and LS2110 multi-mutation guards.</summary>
public sealed class CommandHandlerGuardrailsVerification
{
    private const string StubContracts = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace LiteBus.Commands.Abstractions
        {
            public interface ICommand<TResult> { }
            public interface ICommandHandler<TCommand, TResult> where TCommand : ICommand<TResult>
            {
                Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
            }
        }

        namespace LiteDomain
        {
            public interface IAggregateRoot { }
            public interface IValueObject { }
            public abstract class DomainException : Exception
            {
                protected DomainException(string message) : base(message) { }
            }
        }
        """;

    /// <summary>Verifies LS2100 flags private Domain-assembly helpers and hidden loops/branching while allowing pure ToResult mappers.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2100_FlagsPrivateDomainHelpersAndHiddenBranchesButAllowsPureResultMappingAsync()
    {
        const string badDomainHelper = StubContracts + """
            namespace Acme.Businesses.Domain.Businesses
            {
                public sealed record BusinessSettings : LiteDomain.IValueObject
                {
                    public static BusinessSettings Create() => new();
                }
            }

            namespace Acme.Businesses.Application.Businesses.Create
            {
                using System.Threading;
                using System.Threading.Tasks;
                using Acme.Businesses.Domain.Businesses;
                using LiteBus.Commands.Abstractions;

                internal sealed class CreateBusinessCommand : ICommand<CreateBusinessCommandResult> { }
                internal sealed class CreateBusinessCommandResult { public string Name { get; init; } = ""; }

                internal sealed class CreateBusinessCommandHandler
                    : ICommandHandler<CreateBusinessCommand, CreateBusinessCommandResult>
                {
                    public Task<CreateBusinessCommandResult> HandleAsync(CreateBusinessCommand command, CancellationToken cancellationToken = default)
                    {
                        var settings = BuildSettings();
                        return Task.FromResult(ToResult(settings));
                    }

                    private static BusinessSettings BuildSettings() => BusinessSettings.Create();
                    private static CreateBusinessCommandResult ToResult(BusinessSettings settings) => new() { Name = settings.ToString() };
                }
            }
            """;

        const string badHiddenLoop = StubContracts + """
            namespace Acme.Businesses.Application.Businesses.Create
            {
                using System.Threading;
                using System.Threading.Tasks;
                using LiteBus.Commands.Abstractions;

                internal sealed class CreateBusinessCommand : ICommand<int> { public int[] Items { get; init; } = []; }

                internal sealed class CreateBusinessCommandHandler : ICommandHandler<CreateBusinessCommand, int>
                {
                    public Task<int> HandleAsync(CreateBusinessCommand command, CancellationToken cancellationToken = default) =>
                        Task.FromResult(Sum(command.Items));

                    private static int Sum(int[] items)
                    {
                        var total = 0;
                        foreach (var item in items) { total += item; }
                        return total;
                    }
                }
            }
            """;

        const string goodProjection = StubContracts + """
            namespace Acme.Businesses.Domain.Businesses
            {
                public sealed class Business : LiteDomain.IAggregateRoot
                {
                    public string Name { get; init; } = "Acme";
                }
            }

            namespace Acme.Businesses.Application.Businesses.Create
            {
                using System.Threading;
                using System.Threading.Tasks;
                using Acme.Businesses.Domain.Businesses;
                using LiteBus.Commands.Abstractions;

                internal sealed class CreateBusinessCommand : ICommand<CreateBusinessCommandResult> { }
                internal sealed class CreateBusinessCommandResult { public string Name { get; init; } = ""; }

                internal sealed class CreateBusinessCommandHandler
                    : ICommandHandler<CreateBusinessCommand, CreateBusinessCommandResult>
                {
                    public Task<CreateBusinessCommandResult> HandleAsync(CreateBusinessCommand command, CancellationToken cancellationToken = default)
                    {
                        var business = new Business();
                        return Task.FromResult(ToResult(business));
                    }

                    private static CreateBusinessCommandResult ToResult(Business business) => new() { Name = business.Name };
                }
            }
            """;

        const string path = "/repo/apps/api/Modules/Businesses/Acme.Businesses/Application/Businesses/Create/CreateBusinessCommandHandler.cs";

        var domainHelperDiags = await RunAsync(badDomainHelper, path, new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);
        var hiddenLoopDiags = await RunAsync(badHiddenLoop, path, new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);
        var goodDiags = await RunAsync(goodProjection, path, new HandlerOrchestrationBudgetAnalyzer()).ConfigureAwait(false);

        Expect.That(domainHelperDiags.Count(d => d.Id == "LS2100")).IsEqualTo(1);
        Expect.That(hiddenLoopDiags.Count(d => d.Id == "LS2100")).IsEqualTo(1);
        Expect.That(goodDiags.Count(d => d.Id == "LS2100")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2109 rejects Domain invariant throws in ICommandHandler while permitting NotFound and AlreadySubmitted guards.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2109_FlagsDomainInvariantThrowsButAllowsLookupAndConflictGuardsAsync()
    {
        const string badSource = StubContracts + """
            namespace Acme.Expenses.Domain.Suppliers.Exceptions
            {
                public sealed class SupplierInvalidNameDomainException : LiteDomain.DomainException
                {
                    public SupplierInvalidNameDomainException() : base("Invalid supplier name.") { }
                }
            }

            namespace Acme.Expenses.Application.Suppliers.Create
            {
                using System.Threading;
                using System.Threading.Tasks;
                using Acme.Expenses.Domain.Suppliers.Exceptions;
                using LiteBus.Commands.Abstractions;

                internal sealed class CreateSupplierCommand : ICommand<int> { public string Name { get; init; } = ""; }

                internal sealed class CreateSupplierCommandHandler : ICommandHandler<CreateSupplierCommand, int>
                {
                    public Task<int> HandleAsync(CreateSupplierCommand command, CancellationToken cancellationToken = default)
                    {
                        if (string.IsNullOrWhiteSpace(command.Name))
                        {
                            throw new SupplierInvalidNameDomainException();
                        }

                        return Task.FromResult(1);
                    }
                }
            }
            """;

        const string goodSource = StubContracts + """
            namespace Acme.Taxes.Domain.VatFilings.Exceptions
            {
                public sealed class VatFilingNotFoundDomainException : LiteDomain.DomainException
                {
                    public VatFilingNotFoundDomainException() : base("Not found.") { }
                }

                public sealed class VatFilingAlreadySubmittedDomainException : LiteDomain.DomainException
                {
                    public VatFilingAlreadySubmittedDomainException() : base("Already submitted.") { }
                }
            }

            namespace Acme.Taxes.Application.VatFilings.Submit
            {
                using System.Threading;
                using System.Threading.Tasks;
                using Acme.Taxes.Domain.VatFilings.Exceptions;
                using LiteBus.Commands.Abstractions;

                internal sealed class SubmitVatCommand : ICommand<int> { public bool Missing { get; init; } public bool Exists { get; init; } }

                internal sealed class SubmitVatCommandHandler : ICommandHandler<SubmitVatCommand, int>
                {
                    public Task<int> HandleAsync(SubmitVatCommand command, CancellationToken cancellationToken = default)
                    {
                        if (command.Missing)
                        {
                            throw new VatFilingNotFoundDomainException();
                        }

                        if (command.Exists)
                        {
                            throw new VatFilingAlreadySubmittedDomainException();
                        }

                        return Task.FromResult(1);
                    }
                }
            }
            """;

        var badDiags = await RunAsync(
            badSource,
            "/repo/apps/api/Modules/Expenses/Acme.Expenses/Application/Suppliers/Create/CreateSupplierCommandHandler.cs",
            new CommandHandlerDomainExceptionAnalyzer()).ConfigureAwait(false);

        var goodDiags = await RunAsync(
            goodSource,
            "/repo/apps/api/Modules/Taxes/Acme.Taxes/Application/VatFilings/Submit/SubmitVatCommandHandler.cs",
            new CommandHandlerDomainExceptionAnalyzer()).ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2109")).IsEqualTo(1);
        Expect.That(goodDiags.Count(d => d.Id == "LS2109")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2110 flags calling two distinct mutating methods on one aggregate while allowing atomic, guard, and multi-instance calls.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2110_FlagsMultipleDistinctMutationsOnSameAggregateButAllowsAtomicAndMultiInstanceCallsAsync()
    {
        const string badSource = StubContracts + """
            namespace Acme.Businesses.Domain.Businesses
            {
                public sealed class Business : LiteDomain.IAggregateRoot
                {
                    public void UpdateIdentity(string name) { }
                    public void UpdateTaxProfile(string regime) { }
                }
            }

            namespace Acme.Businesses.Application.Businesses.Update
            {
                using System.Threading;
                using System.Threading.Tasks;
                using Acme.Businesses.Domain.Businesses;
                using LiteBus.Commands.Abstractions;

                internal sealed class UpdateBusinessCommand : ICommand<int> { }

                internal sealed class UpdateBusinessCommandHandler : ICommandHandler<UpdateBusinessCommand, int>
                {
                    public Task<int> HandleAsync(UpdateBusinessCommand command, CancellationToken cancellationToken = default)
                    {
                        var business = new Business();
                        business.UpdateIdentity("Acme");
                        business.UpdateTaxProfile("kor");
                        return Task.FromResult(1);
                    }
                }
            }
            """;

        const string goodSource = StubContracts + """
            namespace Acme.Businesses.Domain.Businesses
            {
                public sealed class Business : LiteDomain.IAggregateRoot
                {
                    public void EnsureActive() { }
                    public void UpdateProfile(string name) { }
                    public void TransferOut() { }
                    public void TransferIn() { }
                }
            }

            namespace Acme.Businesses.Application.Businesses.Update
            {
                using System.Threading;
                using System.Threading.Tasks;
                using Acme.Businesses.Domain.Businesses;
                using LiteBus.Commands.Abstractions;

                internal sealed class UpdateBusinessCommand : ICommand<int> { }

                internal sealed class UpdateBusinessCommandHandler : ICommandHandler<UpdateBusinessCommand, int>
                {
                    public Task<int> HandleAsync(UpdateBusinessCommand command, CancellationToken cancellationToken = default)
                    {
                        var business = new Business();
                        business.EnsureActive();
                        business.UpdateProfile("Acme");

                        var source = new Business();
                        var target = new Business();
                        source.TransferOut();
                        target.TransferIn();
                        return Task.FromResult(1);
                    }
                }
            }
            """;

        const string path = "/repo/apps/api/Modules/Businesses/Acme.Businesses/Application/Businesses/Update/UpdateBusinessCommandHandler.cs";

        var badDiags = await RunAsync(badSource, path, new CommandHandlerMultipleAggregateMutationsAnalyzer()).ConfigureAwait(false);
        var goodDiags = await RunAsync(goodSource, path, new CommandHandlerMultipleAggregateMutationsAnalyzer()).ConfigureAwait(false);

        Expect.That(badDiags.Count(d => d.Id == "LS2110")).IsEqualTo(1);
        Expect.That(goodDiags.Count(d => d.Id == "LS2110")).IsEqualTo(0);
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAsync(
        string source,
        string path,
        DiagnosticAnalyzer analyzer)
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        MetadataReference[] refs =
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        ];

        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var compilation = CSharpCompilation.Create(
            "Acme.Module",
            [tree],
            refs,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create(analyzer));
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }
}
