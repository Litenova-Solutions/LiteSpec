using System.Linq;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Tests.Roslyn;

/// <summary>Tests for recognizing each new code kind from symbols, mirroring the syntax tests.</summary>
public sealed class KindReaderNewKindsSymbolTests
{
    /// <summary>Every typed definition contract beside a message is a pipeline definition from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Every typed definition contract beside a message is a pipeline definition from its symbol")]
    public void PipelineDefinitionsAreRecognizedFromSymbols()
    {
        foreach (var contract in new[]
        {
            "IAuthorizationDefinition<SubmitExpenseCommand>",
            "IAuditDefinition<SubmitExpenseCommand>",
            "IAuditTargetDefinition<SubmitExpenseCommand>",
            "ITenancyDefinition<SubmitExpenseCommand>",
            "IIdempotencyDefinition<SubmitExpenseCommand>",
            "IHoldDefinition<SubmitExpenseCommand>",
            "IMessageDefinition<SubmitExpenseCommand, RequiredAuthorization>",
            "IMessageDefinition<SubmitExpenseCommand, RequiredSelf>",
        })
        {
            var contractName = contract.Split('<')[0];
            var code = contract.Contains(',')
                ? $$"""
                    public interface {{contractName}}<TMessage, TRequirement>;
                    public sealed class SubmitExpenseCommand;
                    public sealed class RequiredAuthorization;
                    public sealed class RequiredSelf;
                    public sealed class SubmitExpenseCommandDefinition : {{contract}};
                    """
                : $$"""
                    public interface {{contractName}}<TMessage>;
                    public sealed class SubmitExpenseCommand;
                    public sealed class SubmitExpenseCommandDefinition : {{contract}};
                    """;
            var symbol = SymbolOf(code, "SubmitExpenseCommandDefinition");

            Assert.Equal(CodeKind.PipelineDefinition, KindReader.KindOf(symbol, KindContext.Empty, "Shop.Application"));
        }
    }

    /// <summary>A raw one-argument message definition takes no kind from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A raw one-argument message definition takes no kind from its symbol")]
    public void RawMessageDefinitionTakesNoKindFromSymbol()
    {
        var symbol = SymbolOf("""
            public interface IMessageDefinition<TMessage>;

            public sealed class SubmitExpenseCommand;

            public sealed class SubmitExpenseCommandDefinition : IMessageDefinition<SubmitExpenseCommand>
            {
                public void Declare()
                {
                }
            }
            """, "SubmitExpenseCommandDefinition");

        Assert.Null(KindReader.KindOf(symbol, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>Aggregate roots named like requests or definitions stay aggregate roots from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Aggregate roots named like requests stay aggregate roots from their symbols")]
    public void AggregateRootNamesBeatSuffixKindsFromSymbols()
    {
        foreach (var name in new[] { "SignInRequest", "ErasureRequest", "FormResponse", "BundleDefinition" })
        {
            var symbol = SymbolOf($$"""
                public abstract class AggregateRoot<TState>;

                public sealed class {{name}}State;

                public sealed class {{name}} : AggregateRoot<{{name}}State>;
                """, name);

            Assert.Equal(CodeKind.AggregateRoot, KindReader.KindOf(symbol, KindContext.Empty, "Shop.Domain"));
        }
    }

    /// <summary>A class implementing a validator contract is a validator from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A class implementing a validator contract is a validator from its symbol")]
    public void ValidatorsAreRecognizedFromSymbols()
    {
        var validator = SymbolOf("""
            public interface IValidator<TRequest>;

            public sealed class SubmitExpenseCommand;

            public sealed class SubmitExpenseValidator : IValidator<SubmitExpenseCommand>;
            """, "SubmitExpenseValidator");
        var options = SymbolOf("""
            public interface IValidateOptions<TOptions>;

            public sealed class ExpenseOptions;

            public sealed class ExpenseOptionsValidator : IValidateOptions<ExpenseOptions>
            {
                public void Validate()
                {
                }
            }
            """, "ExpenseOptionsValidator");
        var portValidator = SymbolOf("""
            namespace Shop.Application.Ports.Oidc
            {
                public interface IValidator<TRequest>;

                public sealed class OidcToken;

                public sealed class OidcTokenValidator : IValidator<OidcToken>
                {
                    public void Validate()
                    {
                    }
                }
            }
            """, "OidcTokenValidator");

        Assert.Equal(CodeKind.Validator, KindReader.KindOf(validator, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(options, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(portValidator, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A marked token validator interface under Ports stays a port from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A marked token validator interface stays a port from its symbol")]
    public void PortValidatorInterfaceStaysPortFromSymbol()
    {
        var symbol = SymbolOf("""
            namespace Shop.Application.Ports.Oidc
            {
                /// <implements>external-system/oidc-provider</implements>
                public interface IOidcTokenValidator;
            }
            """, "IOidcTokenValidator");

        Assert.Equal(CodeKind.Port, KindReader.KindOf(symbol, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A parser and mappings types in use-case folders are parser and mappings from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A parser and mappings types are parser and mappings from their symbols")]
    public void ParserAndMappingsAreRecognizedFromSymbols()
    {
        var parser = SymbolOf("""
            namespace Shop.Application.UseCases.SubmitExpense
            {
                public sealed class SubmitExpenseParser;
            }
            """, "SubmitExpenseParser");
        var mappings = SymbolOf("""
            namespace Shop.Application.UseCases.SubmitExpense
            {
                public sealed class SubmitExpenseMappings;
            }
            """, "SubmitExpenseMappings");
        var apiMappings = SymbolOf("""
            namespace Shop.WebApi.SubmitExpense
            {
                public sealed class SubmitExpenseApiMappings;
            }
            """, "SubmitExpenseApiMappings");

        Assert.Equal(CodeKind.Parser, KindReader.KindOf(parser, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Mappings, KindReader.KindOf(mappings, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Mappings, KindReader.KindOf(apiMappings, KindContext.Empty, "Shop.WebApi"));
    }

    /// <summary>Messages and results outside the web folders are input and output parts from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Messages and results are input and output parts from their symbols")]
    public void InputAndOutputPartsAreRecognizedFromSymbols()
    {
        var input = SymbolOf("""
            namespace Shop.Application.UseCases.SubmitExpense.Inputs
            {
                public sealed record SubmitExpenseAddressInput(string Street);
            }
            """, "SubmitExpenseAddressInput");
        var contractCommand = SymbolOf("""
            namespace Shop.Contracts.Expenses.SubmitExpense
            {
                public sealed record SubmitExpenseCommand(string Reference);
            }
            """, "SubmitExpenseCommand");
        var output = SymbolOf("""
            namespace Shop.Application.UseCases.SubmitExpense.Outputs
            {
                public sealed record SubmitExpenseCommandResult(string Reference);
            }
            """, "SubmitExpenseCommandResult");
        var unknownCommand = SymbolOf("""
            public sealed record SubmitExpenseCommand(string Reference);
            """, "SubmitExpenseCommand");

        Assert.Equal(CodeKind.InputPart, KindReader.KindOf(input, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.InputPart, KindReader.KindOf(contractCommand, KindContext.Empty));
        Assert.Equal(CodeKind.OutputPart, KindReader.KindOf(output, KindContext.Empty, "Shop.Application"));
        Assert.Null(KindReader.KindOf(unknownCommand, KindContext.Empty));
    }

    /// <summary>Web response models are transport parts from their symbols; WorkspaceRoute and domain types never are.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Web response models are transport parts from their symbols")]
    public void TransportPartsAreRecognizedFromSymbols()
    {
        var response = SymbolOf("""
            namespace Shop.WebApi.SubmitExpense.Responses
            {
                public sealed record SubmitExpenseResponse(string Reference);
            }
            """, "SubmitExpenseResponse");
        var workspaceRoute = SymbolOf("""
            namespace Shop.WebApi.Routing
            {
                public sealed class WorkspaceRoute
                {
                    public void Map()
                    {
                    }
                }
            }
            """, "WorkspaceRoute");
        var domainRequest = SymbolOf("""
            namespace Shop.Domain.Expenses
            {
                public sealed record ExpenseRequest(string Reference);
            }
            """, "ExpenseRequest");

        Assert.Equal(CodeKind.TransportPart, KindReader.KindOf(response, KindContext.Empty, "Shop.WebApi"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(workspaceRoute, KindContext.Empty, "Shop.WebApi"));
        Assert.Null(KindReader.KindOf(domainRequest, KindContext.Empty, "Shop.Domain"));
    }

    /// <summary>An MCP tool class is an MCP tool from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An MCP tool class is an MCP tool from its symbol")]
    public void McpToolsAreRecognizedFromSymbols()
    {
        var tool = SymbolOf("""
            public interface IMcpTool;

            public sealed class BorrowCopyMcpTool : IMcpTool;
            """, "BorrowCopyMcpTool");
        var placedTool = SymbolOf("""
            namespace Library.Mcp.Lending.BorrowCopy
            {
                public sealed class BorrowCopyTool
                {
                    public void Execute()
                    {
                    }
                }
            }
            """, "BorrowCopyTool");

        Assert.Equal(CodeKind.McpTool, KindReader.KindOf(tool, KindContext.Empty));
        Assert.Equal(CodeKind.McpTool, KindReader.KindOf(placedTool, KindContext.Empty, "Library.Lending", "Mcp"));
    }

    /// <summary>Module and integration event types are contract events from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Module and integration event types are contract events from their symbols")]
    public void ContractEventsAreRecognizedFromSymbols()
    {
        var moduleEvent = SymbolOf("""
            public interface IModuleEvent;

            public sealed record ExpenseSubmittedModuleEvent : IModuleEvent;
            """, "ExpenseSubmittedModuleEvent");
        var integrationEvent = SymbolOf("""
            public interface IIntegrationEvent;

            public sealed record ExpenseSubmittedIntegrationEvent : IIntegrationEvent;
            """, "ExpenseSubmittedIntegrationEvent");

        Assert.Equal(CodeKind.ContractEvent, KindReader.KindOf(moduleEvent, KindContext.Empty));
        Assert.Equal(CodeKind.ContractEvent, KindReader.KindOf(integrationEvent, KindContext.Empty));
    }

    /// <summary>A read-model document and its parts are read-model kinds from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A read-model document and its parts are read-model kinds from their symbols")]
    public void ReadModelKindsAreRecognizedFromSymbols()
    {
        var document = SymbolOf("""
            namespace Shop.ReadModels.Expenses
            {
                public sealed record ExpenseReadModel(string Reference);
            }
            """, "ExpenseReadModel");
        var key = SymbolOf("""
            namespace Shop.ReadModels.Expenses
            {
                public sealed record ExpenseReadModelKey(string Reference);
            }
            """, "ExpenseReadModelKey");
        var reader = SymbolOf("""
            namespace Shop.ReadModels.Expenses
            {
                public interface IExpenseReader;
            }
            """, "IExpenseReader");

        Assert.Equal(CodeKind.ReadModelDocument, KindReader.KindOf(document, KindContext.Empty));
        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(key, KindContext.Empty));
        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(reader, KindContext.Empty));
    }

    /// <summary>A projection is a read-model part from its symbol even when it handles the fact; a host bridge stays technical.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A projection preempts the event handler from its symbol")]
    public void ProjectionPreemptsEventHandlerFromSymbol()
    {
        var projection = SymbolOf("""
            namespace Shop.ReadModels.Expenses
            {
                public interface IEventHandler<TFact>;

                public sealed class ExpenseSubmittedEvent;

                public sealed class ExpenseSubmittedProjection : IEventHandler<ExpenseSubmittedEvent>;
            }
            """, "ExpenseSubmittedProjection");
        var bridge = SymbolAtPath("Hosts/Api/Hosting/Composition/BridgeOrderHandler.cs", """
            public interface IEventHandler<TFact>;

            public sealed class OrderPlacedEvent;

            public sealed class BridgeOrderHandler : IEventHandler<OrderPlacedEvent>
            {
                public void Handle()
                {
                }
            }
            """, "BridgeOrderHandler");

        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(projection, KindContext.Empty));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(bridge, KindContext.Empty, "Shop.Infrastructure"));
    }

    /// <summary>A process orchestrator and its state are process kinds from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A process orchestrator and its state are process kinds from their symbols")]
    public void ProcessKindsAreRecognizedFromSymbols()
    {
        var orchestrator = SymbolOf("""
            namespace Shop.Processes.SettleExpense
            {
                public sealed class SettleExpenseProcessOrchestrator;
            }
            """, "SettleExpenseProcessOrchestrator");
        var saga = SymbolOf("""
            namespace Shop.Processes.SettleExpense
            {
                public interface ISagaOrchestrator;

                public sealed class SettleExpenseSaga : ISagaOrchestrator;
            }
            """, "SettleExpenseSaga");
        var state = SymbolOf("""
            namespace Shop.Processes.SettleExpense
            {
                public sealed record SettleExpenseProcessState(string Reference);
            }
            """, "SettleExpenseProcessState");

        Assert.Equal(CodeKind.ProcessOrchestrator, KindReader.KindOf(orchestrator, KindContext.Empty));
        Assert.Equal(CodeKind.ProcessOrchestrator, KindReader.KindOf(saga, KindContext.Empty));
        Assert.Equal(CodeKind.ProcessPart, KindReader.KindOf(state, KindContext.Empty));
    }

    /// <summary>A schedule and a concrete selection in Application/Jobs are job parts from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A schedule and a selection are job parts from their symbols")]
    public void JobPartsAreRecognizedFromSymbols()
    {
        var schedule = SymbolOf("""
            namespace Shop.Application.Jobs.ChargeDues
            {
                public sealed class ChargeDuesSchedule;
            }
            """, "ChargeDuesSchedule");
        var selection = SymbolOf("""
            namespace Shop.Application.Jobs.ChargeDues
            {
                public sealed class ChargeDuesSelection;
            }
            """, "ChargeDuesSelection");
        var selectionContract = SymbolOf("""
            namespace Shop.Application.Jobs.ChargeDues
            {
                public interface IChargeDuesSelection;
            }
            """, "IChargeDuesSelection");

        Assert.Equal(CodeKind.JobPart, KindReader.KindOf(schedule, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.JobPart, KindReader.KindOf(selection, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.JobPart, KindReader.KindOf(selectionContract, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A typed identifier is a typed identifier from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A typed identifier is a typed identifier from its symbol")]
    public void TypedIdentifiersAreRecognizedFromSymbols()
    {
        var typed = SymbolOf("""
            public interface ITypedId<TSelf>;

            public sealed record ExpenseId(string Value) : ITypedId<ExpenseId>;
            """, "ExpenseId");
        var placed = SymbolOf("""
            namespace Shop.Domain.Expenses.Identifiers
            {
                public sealed record ExpenseId(string Value);
            }
            """, "ExpenseId");

        Assert.Equal(CodeKind.TypedIdentifier, KindReader.KindOf(typed, KindContext.Empty));
        Assert.Equal(CodeKind.TypedIdentifier, KindReader.KindOf(placed, KindContext.Empty));
    }

    /// <summary>Aggregate state bases and cases are aggregate states from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Aggregate states are recognized from their symbols")]
    public void AggregateStatesAreRecognizedFromSymbols()
    {
        var stateBase = SymbolOf("""
            namespace Shop.Domain.Expenses.States
            {
                public abstract record ExpenseState;
            }
            """, "ExpenseState");
        var stateCase = SymbolOf("""
            public abstract record ExpenseState;

            public sealed record ExpenseSubmittedState : ExpenseState;
            """, "ExpenseSubmittedState");

        Assert.Equal(CodeKind.AggregateState, KindReader.KindOf(stateBase, KindContext.Empty));
        Assert.Equal(CodeKind.AggregateState, KindReader.KindOf(stateCase, KindContext.Empty));
    }

    /// <summary>Child entities and contract models are aggregate parts from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Aggregate parts are recognized from their symbols")]
    public void AggregatePartsAreRecognizedFromSymbols()
    {
        var entity = SymbolOf("""
            public abstract class Entity<TId>;

            public sealed class ExpenseLineId;

            public sealed class ExpenseLine : Entity<ExpenseLineId>;
            """, "ExpenseLine");
        var formResponse = SymbolOf("""
            public abstract class Entity<TId>;

            public sealed class FormResponseId;

            public sealed class FormResponse : Entity<FormResponseId>;
            """, "FormResponse");
        var contractModel = SymbolOf("""
            namespace Shop.Contracts.Expenses
            {
                public sealed record ExpenseSummary(string Reference);
            }
            """, "ExpenseSummary");

        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(entity, KindContext.Empty));
        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(formResponse, KindContext.Empty, "Shop.WebApi"));
        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(contractModel, KindContext.Empty));
    }

    /// <summary>A repository interface and its implementation are repositories from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Repositories are recognized from their symbols")]
    public void RepositoriesAreRecognizedFromSymbols()
    {
        var contract = SymbolOf("""
            public interface IExpenseRepository;
            """, "IExpenseRepository");
        var implementation = SymbolOf("""
            namespace Shop.Infrastructure.Persistence.Expenses
            {
                public interface IExpenseRepository;

                public sealed class ExpenseRepository : IExpenseRepository;
            }
            """, "ExpenseRepository");

        Assert.Equal(CodeKind.Repository, KindReader.KindOf(contract, KindContext.Empty));
        Assert.Equal(CodeKind.Repository, KindReader.KindOf(implementation, KindContext.Empty));
    }

    /// <summary>Stored types under Persistence are persistence parts from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Persistence parts are recognized from their symbols")]
    public void PersistencePartsAreRecognizedFromSymbols()
    {
        var document = SymbolOf("""
            namespace Shop.Infrastructure.Persistence.Expenses
            {
                public sealed record ExpenseDocument(string Reference);
            }
            """, "ExpenseDocument");

        Assert.Equal(CodeKind.PersistencePart, KindReader.KindOf(document, KindContext.Empty));
    }

    /// <summary>Port models and options under Ports are port parts from their symbols; a faceted port mark does not make a port.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Port parts are recognized from their symbols")]
    public void PortPartsAreRecognizedFromSymbols()
    {
        var model = SymbolOf("""
            namespace Shop.Application.Ports.PayoutBank.Models
            {
                public sealed record PayoutModel(string Reference);
            }
            """, "PayoutModel");
        var options = SymbolOf("""
            namespace Shop.Application.Ports.PayoutBank
            {
                public sealed class PayoutOptions;
            }
            """, "PayoutOptions");
        var facetedModel = SymbolOf("""
            namespace Shop.Application.Ports.PayoutBank.Models
            {
                /// <implements>external-system/payout-bank#model</implements>
                public interface IPayoutModel;
            }
            """, "IPayoutModel");

        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(model, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(options, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(facetedModel, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>Rule tables and rows are rule table kinds from their symbols.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Rule table kinds are recognized from their symbols")]
    public void RuleTableKindsAreRecognizedFromSymbols()
    {
        var table = SymbolOf("""
            public sealed class ExpenseRuleTable;
            """, "ExpenseRuleTable");
        var row = SymbolOf("""
            public sealed class ExpenseRuleTableRow;
            """, "ExpenseRuleTableRow");

        Assert.Equal(CodeKind.RuleTable, KindReader.KindOf(table, KindContext.Empty));
        Assert.Equal(CodeKind.RuleTableRow, KindReader.KindOf(row, KindContext.Empty));
    }

    /// <summary>A module contract class is a module entry from its symbol; host placement is not.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Module entries are recognized from their symbols")]
    public void ModuleEntriesAreRecognizedFromSymbols()
    {
        var entry = SymbolOf("""
            namespace Shop.Modules.Billing
            {
                public interface IModule;

                public sealed class BillingModule : IModule;
            }
            """, "BillingModule");
        var hostEntry = SymbolOf("""
            namespace Shop.Hosts.Api
            {
                public interface IModule;

                public sealed class HostModule : IModule
                {
                    public void Register()
                    {
                    }
                }
            }
            """, "HostModule");

        Assert.Equal(CodeKind.ModuleEntry, KindReader.KindOf(entry, KindContext.Empty));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(hostEntry, KindContext.Empty, "Shop.Worker"));
    }

    /// <summary>A pipeline handler under Infrastructure/Pipeline is a pipeline handler from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Pipeline handlers are recognized from their symbols")]
    public void PipelineHandlersAreRecognizedFromSymbols()
    {
        var handler = SymbolOf("""
            namespace Shop.Infrastructure.Pipeline.SubmitExpense
            {
                public sealed class SubmitExpensePipelineHandler
                {
                    public void Handle()
                    {
                    }
                }
            }
            """, "SubmitExpensePipelineHandler");
        var platformHandler = SymbolOf("""
            namespace Shop.Platform.Pipeline.SubmitExpense
            {
                public sealed class SubmitExpensePipelineHandler
                {
                    public void Handle()
                    {
                    }
                }
            }
            """, "SubmitExpensePipelineHandler");

        Assert.Equal(CodeKind.PipelineHandler, KindReader.KindOf(handler, KindContext.Empty));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(platformHandler, KindContext.Empty, "Shop.Platform"));
    }

    /// <summary>Platform code is technical from its symbol and Kernel code stays exempt.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Platform is technical and Kernel is exempt from symbols")]
    public void PlatformIsTechnicalAndKernelIsExemptFromSymbols()
    {
        var symbol = SymbolOf("""
            public sealed class CommitStep
            {
                public void Commit()
                {
                }
            }
            """, "CommitStep");

        Assert.Equal(CodeKind.Technical, KindReader.KindOf(symbol, KindContext.Empty, "Shop.Platform"));
        Assert.Null(KindReader.KindOf(symbol, KindContext.Empty, "Shop.Kernel"));
    }

    /// <summary>Test support types take no production kind from their symbols, by name or by Support path.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Test support types take no kind from their symbols")]
    public void TestSupportTypesTakeNoKindFromSymbols()
    {
        var steps = SymbolOf("""
            public sealed class SubmitExpenseSteps
            {
                public void Commit()
                {
                }
            }
            """, "SubmitExpenseSteps");
        var inSupport = SymbolAtPath("Tests/Support/CommitStep.cs", """
            public sealed class CommitStep
            {
                public void Commit()
                {
                }
            }
            """, "CommitStep");

        Assert.Null(KindReader.KindOf(steps, KindContext.Empty, "Shop.Application"));
        Assert.Null(KindReader.KindOf(inSupport, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A faceted rule mark does not make a domain service from its symbol.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A faceted rule mark does not make a domain service from its symbol")]
    public void FacetedMarkDoesNotMakeDomainServiceFromSymbol()
    {
        var symbol = SymbolOf("""
            /// <implements>rule/spending.receipt-threshold#validation</implements>
            public sealed class ReceiptThresholdPolicy;
            """, "ReceiptThresholdPolicy");

        Assert.Null(KindReader.KindOf(symbol, KindContext.Empty, "Claimwick.Domain"));
    }

    /// <summary>Context names recognize repository and state symbols through their bases.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Context names recognize cross-file kinds from symbols")]
    public void ContextNamesRecognizeCrossFileKindsFromSymbols()
    {
        var repository = SymbolOf("""
            public class CustomStoreBase;

            public sealed class CustomStore : CustomStoreBase;
            """, "CustomStore");
        var repositoryContext = new KindContext([], [], [], repositories: ["CustomStoreBase"]);
        var state = SymbolOf("""
            public abstract record ExpenseStateBase;

            public sealed record DraftState : ExpenseStateBase;
            """, "DraftState");
        var stateContext = new KindContext([], [], [], stateTypes: ["ExpenseStateBase"]);

        Assert.Equal(CodeKind.Repository, KindReader.KindOf(repository, repositoryContext));
        Assert.Equal(CodeKind.AggregateState, KindReader.KindOf(state, stateContext));
    }

    private static INamedTypeSymbol SymbolOf(string code, string name)
    {
        var compilation = TestTrees.Compile(code);
        var tree = compilation.SyntaxTrees[0];
        var model = compilation.GetSemanticModel(tree);
        var node = tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == name);
        var symbol = model.GetDeclaredSymbol(node);
        Assert.NotNull(symbol);

        return symbol;
    }

    private static INamedTypeSymbol SymbolAtPath(string path, string code, string name)
    {
        var tree = CSharpSyntaxTree.ParseText(code, path: path);
        var compilation = CSharpCompilation.Create(
            "Tests",
            [tree],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var model = compilation.GetSemanticModel(tree);
        var node = tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == name);
        var symbol = model.GetDeclaredSymbol(node);
        Assert.NotNull(symbol);

        return symbol;
    }
}
