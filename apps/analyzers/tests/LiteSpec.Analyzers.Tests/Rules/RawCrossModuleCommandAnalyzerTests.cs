using System.Collections.Immutable;
using System.Globalization;
using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Rules;

/// <summary>Tests for LS2072, raw cross-module command construction.</summary>
public sealed class RawCrossModuleCommandAnalyzerTests
{
    /// <summary>Shared LiteBus command abstraction stubs for test compilations.</summary>
    private const string CommandAbstractions = """
        namespace LiteBus.Commands.Abstractions
        {
            public interface ICommand
            {
            }

            public interface ICommand<TResult>
            {
            }
        }
        """;

    /// <summary>LS2072 reports raw construction of another module's public command in a reaction.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 reports raw construction of another module's command in a reaction")]
    public Task ReportsRawCrossModuleCommandConstructionInReaction() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new {|LS2072:LendBookCommand|}(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 reports target-typed new() construction of another module's command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 reports target-typed new() construction of another module's command")]
    public Task ReportsTargetTypedNewCrossModuleCommandConstruction() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Jobs/LendOverdueBooksJob.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Jobs;

                    internal sealed class LendOverdueBooksJob
                    {
                        internal LendBookCommand Create(string bookId)
                        {
                            LendBookCommand command = {|LS2072:new(bookId)|};
                            return command;
                        }
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 reports raw construction of a command implementing ICommand&lt;T&gt; without a Command suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 reports raw construction of a command implementing ICommand<T>")]
    public Task ReportsRawConstructionOfICommandImplementation() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Processes/BorrowBook/BorrowBookProcess.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Processes.BorrowBook;

                    internal sealed class BorrowBookProcess
                    {
                        internal LendBookRequest Build(string bookId) =>
                            new {|LS2072:LendBookRequest|}(bookId);
                    }
                    """),
                ("LiteBus/ICommand.cs", CommandAbstractions),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookRequest.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookRequest(string BookId) : LiteBus.Commands.Abstractions.ICommand<string>;
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 reports raw construction of a command referenced from another module's Contracts assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 reports raw construction of a command from a referenced Contracts assembly")]
    public Task ReportsRawConstructionFromReferencedContractsAssembly() =>
        Verify.AnalyzerWithMetadataAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new {|LS2072:LendBookCommand|}(bookId);
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "LiteBus.Commands.Abstractions",
                    [("ICommand.cs", CommandAbstractions)]),
                new Verify.ReferencedAssembly(
                    "Claimwick.Books.Contracts",
                    [
                        ("Books/LendBook/LendBookCommand.cs", """
                            using LiteBus.Commands.Abstractions;

                            namespace Claimwick.Books.Contracts.Books.LendBook;

                            public sealed record LendBookCommand(string BookId) : ICommand;
                            """),
                    ],
                    ["LiteBus.Commands.Abstractions"]),
            ],
            assemblyName: "Claimwick.Reading");

    /// <summary>LS2072 reports raw construction in a hand-written non-generated dispatch helper outside the owning module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 reports raw construction in a hand-written non-generated dispatch helper")]
    public Task ReportsRawConstructionInHandWrittenDispatchHelper() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/LendBookDispatch.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions;

                    internal static class LendBookDispatch
                    {
                        internal static LendBookCommand Create(string bookId) =>
                            new {|LS2072:LendBookCommand|}(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 accepts raw construction inside the command's owning module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 accepts raw construction inside the command's owning module")]
    public Task AcceptsConstructionInsideOwningModule() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Books/Application/UseCases/Books/LendBook/LendBookCommandHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Books.Application.UseCases.Books.LendBook;

                    internal sealed class LendBookCommandHandler
                    {
                        internal LendBookCommand Rebuild(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 accepts raw construction inside the owning module when Contracts is a referenced assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 accepts raw construction in the owning module assembly referencing its Contracts")]
    public Task AcceptsConstructionInOwningModuleReferencingItsContracts() =>
        Verify.AnalyzerWithMetadataAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Books/Application/UseCases/Books/LendBook/LendBookCommandHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Books.Application.UseCases.Books.LendBook;

                    internal sealed class LendBookCommandHandler
                    {
                        internal LendBookCommand Rebuild(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Claimwick.Books.Contracts",
                    [
                        ("Books/LendBook/LendBookCommand.cs", """
                            namespace Claimwick.Books.Contracts.Books.LendBook;

                            public sealed record LendBookCommand(string BookId);
                            """),
                    ]),
            ],
            assemblyName: "Claimwick.Books");

    /// <summary>LS2072 exempts generated files and generated static dispatch factory helpers.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 exempts generated files and generated static dispatch factory helpers")]
    public Task ExemptsGeneratedFilesAndDispatchFactories() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/LendBookDispatch.generated.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions;

                    internal static class LendBookDispatch
                    {
                        internal static LendBookCommand Create(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Reading/Application/Reactions/LendBookDispatchExtra.g.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions;

                    internal static class LendBookDispatchExtra
                    {
                        internal static LendBookCommand Create(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Reading/Application/Reactions/AutoGeneratedDispatch.cs", """
                    // <auto-generated/>
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions;

                    internal static class AutoGeneratedDispatch
                    {
                        internal static LendBookCommand Create(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Reading/Application/Reactions/GeneratedCodeAttributeDispatch.cs", """
                    using System.CodeDom.Compiler;
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions;

                    [GeneratedCode("LiteSpec", "7.0.0")]
                    internal static class GeneratedCodeAttributeDispatch
                    {
                        internal static LendBookCommand Create(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 exempts test projects and test layer folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 exempts test projects")]
    public Task ExemptsTestProjects() =>
        Verify.AnalyzerWithMetadataAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Reactions/LendBookHandlerTests.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Tests.Reactions;

                    public sealed class LendBookHandlerTests
                    {
                        public LendBookCommand Build(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Claimwick.Books.Contracts",
                    [
                        ("Books/LendBook/LendBookCommand.cs", """
                            namespace Claimwick.Books.Contracts.Books.LendBook;

                            public sealed record LendBookCommand(string BookId);
                            """),
                    ]),
            ],
            assemblyName: "Claimwick.Reading.Tests");

    /// <summary>LS2072 ignores non-command infrastructure classes whose names end in Command.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 ignores non-command infrastructure classes ending in Command")]
    public Task IgnoresNonCommandInfrastructureClasses() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Infrastructure.Wire;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal ExternalShellCommand Build() =>
                            new ExternalShellCommand();
                    }
                    """),
                ("Claimwick.Modules/Books/Infrastructure/Wire/ExternalShellCommand.cs", """
                    namespace Claimwick.Books.Infrastructure.Wire;

                    public sealed class ExternalShellCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 exempts a generated static dispatch factory helper inside the owning Contracts folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 exempts a generated dispatch factory in Contracts")]
    public Task ExemptsGeneratedDispatchFactoryInContracts() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommandDispatch.generated.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public static class LendBookCommandDispatch
                    {
                        public static LendBookCommand Create(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 exempts a test folder inside a modules compilation.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 exempts a test folder inside a modules compilation")]
    public Task ExemptsTestFolderInModulesCompilation() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Tests/Reactions/LendBookHandlerTests.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Tests.Reactions;

                    internal sealed class LendBookHandlerTests
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 stays silent when Implementation is claimed as own.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/scope#claim-the-record-layers-the-project-uses</proves>
    [Fact(DisplayName = "LS2072 stays silent when Implementation is claimed as own")]
    public Task StaysSilentWhenImplementationIsOwn() =>
        Verify.AnalyzerWithRecordsAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            [
                ("/repo/.litespec/project.yaml", """
                    schemaVersion: 1
                    project:
                      name: Claimwick
                    layers:
                      intent: litespec
                      implementation: own
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 reports raw command construction from a host or Platform caller outside the owning module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 reports raw construction from host or Platform callers")]
    public Task ReportsRawConstructionFromHostAndPlatformCallers() =>
        Verify.AnalyzerWithMetadataAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Platform/Jobs/CrossModuleRunner.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Platform.Jobs;

                    internal sealed class CrossModuleRunner
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new {|LS2072:LendBookCommand|}(bookId);
                    }
                    """),
                ("Claimwick.WebApi/Endpoints/CrossModuleCaller.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.WebApi.Endpoints;

                    internal sealed class CrossModuleCaller
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new {|LS2072:LendBookCommand|}(bookId);
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Claimwick.Books.Contracts",
                    [
                        ("Books/LendBook/LendBookCommand.cs", """
                            namespace Claimwick.Books.Contracts.Books.LendBook;

                            public sealed record LendBookCommand(string BookId);
                            """),
                    ]),
            ],
            assemblyName: "Claimwick.WebApi");

    /// <summary>LS2072 ignores CommandResult, System.Windows.Input.ICommand, and unrelated non-LiteBus ICommand types in Infrastructure, Ports, or Mcp.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 ignores CommandResult, UI ICommand, and non-LiteBus ICommand types outside Contracts and Application")]
    public Task IgnoresResultsUiCommandsAndNonLiteBusLayerCommands() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("System/Windows/Input/ICommand.cs", """
                    using System;

                    namespace System.Windows.Input;

                    public interface ICommand
                    {
                        bool CanExecute(object? parameter);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommandResult.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommandResult(string BookId);
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/RelayAction.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed class RelayAction : System.Windows.Input.ICommand
                    {
                        public bool CanExecute(object? parameter) => true;
                    }
                    """),
                ("Claimwick.Modules/Books/Infrastructure/Wire/ICommand.cs", """
                    namespace Claimwick.Books.Infrastructure.Wire;

                    public interface ICommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Books/Infrastructure/Wire/WireCommand.cs", """
                    namespace Claimwick.Books.Infrastructure.Wire;

                    public sealed class WireCommand : ICommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Books/Ports/Catalog/PortCommand.cs", """
                    namespace Claimwick.Books.Ports.Catalog;

                    public sealed class PortCommand : Claimwick.Books.Infrastructure.Wire.ICommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Books/Mcp/Catalog/McpAction.cs", """
                    namespace Claimwick.Books.Mcp.Catalog;

                    public sealed class McpAction : Claimwick.Books.Infrastructure.Wire.ICommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;
                    using Claimwick.Books.Infrastructure.Wire;
                    using Claimwick.Books.Mcp.Catalog;
                    using Claimwick.Books.Ports.Catalog;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookCommandResult BuildResult(string bookId) =>
                            new LendBookCommandResult(bookId);

                        internal RelayAction BuildUiAction() =>
                            new RelayAction();

                        internal WireCommand BuildWire() =>
                            new WireCommand();

                        internal PortCommand BuildPort() =>
                            new PortCommand();

                        internal McpAction BuildMcp() =>
                            new McpAction();
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 flags module-level commands under Contracts/Module/ outside the owning module and accepts them inside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 handles module-level commands under Contracts/Module")]
    public Task HandlesModuleLevelCommandsUnderContractsModule() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Books/Contracts/Module/RegisterCatalog/RegisterCatalogCommand.cs", """
                    namespace Claimwick.Books.Contracts.Module.RegisterCatalog;

                    public sealed record RegisterCatalogCommand(string Name);
                    """),
                ("Claimwick.Modules/Books/Application/UseCases/Module/RegisterCatalog/RegisterCatalogCommandHandler.cs", """
                    using Claimwick.Books.Contracts.Module.RegisterCatalog;

                    namespace Claimwick.Books.Application.UseCases.Module.RegisterCatalog;

                    internal sealed class RegisterCatalogCommandHandler
                    {
                        internal RegisterCatalogCommand Rebuild(string name) =>
                            new RegisterCatalogCommand(name);
                    }
                    """),
                ("Claimwick.Modules/Reading/Application/Reactions/OnCatalogOpened/RegisterCatalogHandler.cs", """
                    using Claimwick.Books.Contracts.Module.RegisterCatalog;

                    namespace Claimwick.Reading.Application.Reactions.OnCatalogOpened;

                    internal sealed class RegisterCatalogHandler
                    {
                        internal RegisterCatalogCommand Build(string name) =>
                            new {|LS2072:RegisterCatalogCommand|}(name);
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 flags hand-written callers inside another module's Contracts assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 flags hand-written callers inside another module's Contracts assembly")]
    public Task ReportsHandWrittenCallerInOtherModuleContractsAssembly() =>
        Verify.AnalyzerWithMetadataAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Helpers/CrossModuleDispatch.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Contracts.Helpers;

                    public static class CrossModuleDispatch
                    {
                        public static LendBookCommand Create(string bookId) =>
                            new {|LS2072:LendBookCommand|}(bookId);
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Claimwick.Books.Contracts",
                    [
                        ("Books/LendBook/LendBookCommand.cs", """
                            namespace Claimwick.Books.Contracts.Books.LendBook;

                            public sealed record LendBookCommand(string BookId);
                            """),
                    ]),
            ],
            assemblyName: "Claimwick.Reading.Contracts");

    /// <summary>LS2072 exempts lambdas and local functions inside a GeneratedCode-attributed method while flagging lambdas in non-generated methods.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 exempts lambdas and local functions inside GeneratedCode methods")]
    public Task ExemptsLambdasAndLocalFunctionsInsideGeneratedCodeMethod() =>
        Verify.AnalyzerAsync<RawCrossModuleCommandAnalyzer>(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/MixedDispatchHelper.cs", """
                    using System;
                    using System.CodeDom.Compiler;
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions;

                    internal static class MixedDispatchHelper
                    {
                        [GeneratedCode("LiteSpec", "7.0.0")]
                        internal static Func<string, LendBookCommand> GeneratedFactory()
                        {
                            LendBookCommand LocalBuild(string id) => new LendBookCommand(id);
                            return id => LocalBuild(id);
                        }

                        [GeneratedCode("LiteSpec", "7.0.0")]
                        internal static Func<string, LendBookCommand> GeneratedLambda() =>
                            id => new LendBookCommand(id);

                        internal static Func<string, LendBookCommand> HandWrittenLambda() =>
                            id => new {|LS2072:LendBookCommand|}(id);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2072 message names the exact dispatch factory and Contracts project for a command declared in source.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 message names the dispatch factory and Contracts project for a source command")]
    public async Task MessageNamesFactoryAndContractsProjectForSourceCommand()
    {
        var message = await SingleLs2072MessageAsync(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookCommand.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookCommand(string BookId);
                    """),
            ],
            [],
            "Claimwick.Modules");

        Assert.Equal(
            "'LendBookOnBookReservedHandler' constructs cross-module command 'LendBookCommand' of module 'Books' directly; call generated factory 'LendBookCommandDispatch' in 'Claimwick.Books.Contracts' instead",
            message);
    }

    /// <summary>LS2072 message names the dispatch factory and Contracts assembly for a command from a referenced Contracts assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 message names the dispatch factory and Contracts assembly for a referenced command")]
    public async Task MessageNamesFactoryAndContractsAssemblyForReferencedCommand()
    {
        var message = await SingleLs2072MessageAsync(
            [
                ("Claimwick.Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookCommand Build(string bookId) =>
                            new LendBookCommand(bookId);
                    }
                    """),
            ],
            [
                (
                    "Claimwick.Books.Contracts",
                    (IReadOnlyList<(string Path, string Source)>)[
                        ("Books/LendBook/LendBookCommand.cs", """
                            namespace Claimwick.Books.Contracts.Books.LendBook;

                            public sealed record LendBookCommand(string BookId);
                            """),
                    ]),
            ],
            "Claimwick.Reading");

        Assert.Equal(
            "'LendBookOnBookReservedHandler' constructs cross-module command 'LendBookCommand' of module 'Books' directly; call generated factory 'LendBookCommandDispatch' in 'Claimwick.Books.Contracts' instead",
            message);
    }

    /// <summary>LS2072 message names a dispatch factory for a command type without the Command suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases</proves>
    [Fact(DisplayName = "LS2072 message names the dispatch factory for a non-Command-suffix command")]
    public async Task MessageNamesFactoryForNonCommandSuffixCommand()
    {
        var message = await SingleLs2072MessageAsync(
            [
                ("Claimwick.Modules/Reading/Application/Reactions/OnBookReserved/LendBookOnBookReservedHandler.cs", """
                    using Claimwick.Books.Contracts.Books.LendBook;

                    namespace Claimwick.Reading.Application.Reactions.OnBookReserved;

                    internal sealed class LendBookOnBookReservedHandler
                    {
                        internal LendBookRequest Build(string bookId) =>
                            new LendBookRequest(bookId);
                    }
                    """),
                ("LiteBus/ICommand.cs", CommandAbstractions),
                ("Claimwick.Modules/Books/Contracts/Books/LendBook/LendBookRequest.cs", """
                    namespace Claimwick.Books.Contracts.Books.LendBook;

                    public sealed record LendBookRequest(string BookId) : LiteBus.Commands.Abstractions.ICommand<string>;
                    """),
            ],
            [],
            "Claimwick.Modules");

        Assert.Equal(
            "'LendBookOnBookReservedHandler' constructs cross-module command 'LendBookRequest' of module 'Books' directly; call generated factory 'LendBookRequestDispatch' in 'Claimwick.Books.Contracts' instead",
            message);
    }

    /// <summary>Runs LS2072 over the sources with optional referenced assemblies and returns the single LS2072 message.</summary>
    /// <param name="files">The main compilation sources, each with its path and text.</param>
    /// <param name="referencedAssemblies">The referenced assemblies to emit and reference, each with its name and sources.</param>
    /// <param name="assemblyName">The main compilation assembly name.</param>
    /// <returns>The formatted LS2072 diagnostic message.</returns>
    private static async Task<string> SingleLs2072MessageAsync(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<(string AssemblyName, IReadOnlyList<(string Path, string Source)> Files)> referencedAssemblies,
        string assemblyName)
    {
        var references = new List<MetadataReference>();
        var trusted = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;

        foreach (var path in trusted.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            references.Add(MetadataReference.CreateFromFile(path));
        }

        foreach (var (referenceName, referenceFiles) in referencedAssemblies)
        {
            var referenceTrees = referenceFiles
                .Select(file => CSharpSyntaxTree.ParseText(file.Source, path: file.Path))
                .ToList();
            var referenceCompilation = CSharpCompilation.Create(
                referenceName,
                referenceTrees,
                references,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var referenceErrors = referenceCompilation.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .ToList();
            Assert.True(referenceErrors.Count == 0, "The referenced source does not compile:\n" + string.Join("\n", referenceErrors));

            using var stream = new MemoryStream();
            var emit = referenceCompilation.Emit(stream);
            Assert.True(emit.Success, "The referenced source does not emit:\n" + string.Join("\n", emit.Diagnostics));
            references.Add(MetadataReference.CreateFromImage(stream.ToArray()));
        }

        var trees = files
            .Select(file => CSharpSyntaxTree.ParseText(file.Source, path: file.Path))
            .ToList();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        var errors = compilation.GetDiagnostics()
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var diagnostics = await compilation
            .WithAnalyzers(
                [new RawCrossModuleCommandAnalyzer()],
                new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty))
            .GetAnalyzerDiagnosticsAsync(CancellationToken.None);
        var diagnostic = Assert.Single(diagnostics, candidate => candidate.Id == "LS2072");
        return diagnostic.GetMessage(CultureInfo.InvariantCulture);
    }
}
