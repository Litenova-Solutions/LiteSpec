using System.Linq;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Model.Tests.Roslyn;

/// <summary>Tests for recognizing each new code kind from syntax, with its near misses and precedence traps.</summary>
public sealed class KindReaderNewKindsTests
{
    /// <summary>Every typed definition contract beside a message is a pipeline definition.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Every typed definition contract beside a message is a pipeline definition")]
    public void PipelineDefinitionsAreRecognized()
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
            var code = $$"""
                public interface {{contractName}}<TMessage>;
                public interface {{contractName}}<TMessage, TRequirement>;
                public sealed class SubmitExpenseCommand;
                public sealed class SubmitExpenseCommandDefinition : {{contract}};
                """;
            if (!contract.Contains(','))
            {
                code = $$"""
                    public interface {{contractName}}<TMessage>;
                    public sealed class SubmitExpenseCommand;
                    public sealed class SubmitExpenseCommandDefinition : {{contract}};
                    """;
            }

            var type = TypeAt(code, "SubmitExpenseCommandDefinition");

            Assert.Equal(CodeKind.PipelineDefinition, KindReader.KindOf(type, KindContext.Empty, "Shop.Application"));
        }
    }

    /// <summary>A raw one-argument message definition takes no kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A raw one-argument message definition takes no kind")]
    public void RawMessageDefinitionTakesNoKind()
    {
        var type = TypeAt("""
            public interface IMessageDefinition<TMessage>;
            public sealed class SubmitExpenseCommand;
            public sealed class SubmitExpenseCommandDefinition : IMessageDefinition<SubmitExpenseCommand>
            {
                public void Declare()
                {
                }
            }
            """, "SubmitExpenseCommandDefinition");

        Assert.Null(KindReader.KindOf(type, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>Aggregate roots named like requests or definitions stay aggregate roots.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Aggregate roots named like requests or definitions stay aggregate roots")]
    public void AggregateRootNamesBeatSuffixKinds()
    {
        foreach (var name in new[] { "SignInRequest", "ErasureRequest", "FormResponse", "BundleDefinition" })
        {
            var type = TypeAt($$"""
                public sealed class {{name}} : AggregateRoot<{{name}}State>;
                """, name);

            Assert.Equal(CodeKind.AggregateRoot, KindReader.KindOf(type, KindContext.Empty, "Shop.Domain"));
            Assert.Equal(CodeKind.AggregateRoot, KindReader.KindOf(type, KindContext.Empty, "Shop.WebApi"));
        }
    }

    /// <summary>A class implementing a validator contract is a validator.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A class implementing a validator contract is a validator")]
    public void ValidatorsAreRecognized()
    {
        var validator = TypeAt("""
            public sealed class SubmitExpenseValidator : IValidator<SubmitExpenseCommand>;
            """, "SubmitExpenseValidator");
        var messageValidator = TypeAt("""
            public sealed class SubmitExpenseMessageValidator : IMessageValidator<SubmitExpenseCommand>;
            """, "SubmitExpenseMessageValidator");

        Assert.Equal(CodeKind.Validator, KindReader.KindOf(validator, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Validator, KindReader.KindOf(messageValidator, KindContext.Empty));
    }

    /// <summary>An options validator stays technical, and a validator contract under Ports stays a port part of host code, not a validator.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An options validator stays technical and a Ports validator is not a validator")]
    public void ValidateOptionsAndPortsValidatorsAreNotValidators()
    {
        var options = TypeAt("""
            public sealed class ExpenseOptionsValidator : IValidateOptions<ExpenseOptions>
            {
                public void Validate()
                {
                }
            }
            """, "ExpenseOptionsValidator");
        var portValidator = TypeAt("""
            namespace Shop.Application.Ports.Oidc
            {
                public sealed class OidcTokenValidator : IValidator<OidcToken>
                {
                    public void Validate()
                    {
                    }
                }
            }
            """, "OidcTokenValidator");
        var port = TypeAt("""
            /// <implements>external-system/oidc-provider</implements>
            public interface IOidcTokenValidator;
            """, "IOidcTokenValidator");

        Assert.Equal(CodeKind.Technical, KindReader.KindOf(options, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(portValidator, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Port, KindReader.KindOf(port, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A parser in a use-case folder is a parser; the same name in Domain without a use-case folder is not.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A parser in a use-case folder is a parser")]
    public void ParsersAreRecognized()
    {
        var parser = TypeAt("""
            namespace Shop.Application.UseCases.SubmitExpense
            {
                public sealed class SubmitExpenseParser;
            }
            """, "SubmitExpenseParser");
        var domainParser = TypeAt("""
            public sealed class MoneyParser
            {
                public void Parse()
                {
                }
            }
            """, "MoneyParser");

        Assert.Equal(CodeKind.Parser, KindReader.KindOf(parser, KindContext.Empty, "Shop.Application"));
        Assert.Null(KindReader.KindOf(domainParser, KindContext.Empty, "Shop.Domain"));
    }

    /// <summary>Mappings types in a use-case or web folder are mappings.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Mappings types in a use-case or web folder are mappings")]
    public void MappingsAreRecognized()
    {
        var mappings = TypeAt("""
            namespace Shop.Application.UseCases.SubmitExpense
            {
                public sealed class SubmitExpenseMappings;
            }
            """, "SubmitExpenseMappings");
        var apiMappings = TypeAt("""
            namespace Shop.WebApi.SubmitExpense
            {
                public sealed class SubmitExpenseApiMappings;
            }
            """, "SubmitExpenseApiMappings");

        Assert.Equal(CodeKind.Mappings, KindReader.KindOf(mappings, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.Mappings, KindReader.KindOf(apiMappings, KindContext.Empty, "Shop.WebApi"));
    }

    /// <summary>Messages and input types outside the web folders are input parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Messages and input types outside the web folders are input parts")]
    public void InputPartsAreRecognized()
    {
        var input = TypeAt("""
            namespace Shop.Application.UseCases.SubmitExpense.Inputs
            {
                public sealed record SubmitExpenseAddressInput(string Street);
            }
            """, "SubmitExpenseAddressInput");
        var contractCommand = TypeAt("""
            namespace Shop.Contracts.Expenses.SubmitExpense
            {
                public sealed record SubmitExpenseCommand(string Reference);
            }
            """, "SubmitExpenseCommand");
        var mcpInput = TypeAt("""
            namespace Library.Mcp.Lending.BorrowCopy.Inputs
            {
                public sealed record BorrowCopyInput(string LoanId);
            }
            """, "BorrowCopyInput");
        var applicationCommand = TypeAt("""
            public sealed record SubmitExpenseCommand(string Reference);
            """, "SubmitExpenseCommand");
        var unknownCommand = TypeAt("""
            public sealed record SubmitExpenseCommand(string Reference);
            """, "SubmitExpenseCommand");

        Assert.Equal(CodeKind.InputPart, KindReader.KindOf(input, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.InputPart, KindReader.KindOf(contractCommand, KindContext.Empty));
        Assert.Equal(CodeKind.InputPart, KindReader.KindOf(mcpInput, KindContext.Empty));
        Assert.Equal(CodeKind.InputPart, KindReader.KindOf(applicationCommand, KindContext.Empty, "Shop.Application"));
        Assert.Null(KindReader.KindOf(unknownCommand, KindContext.Empty));
    }

    /// <summary>Results and output types outside the web folders are output parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Results and output types outside the web folders are output parts")]
    public void OutputPartsAreRecognized()
    {
        var output = TypeAt("""
            namespace Shop.Application.UseCases.SubmitExpense.Outputs
            {
                public sealed record SubmitExpenseCommandResult(string Reference);
            }
            """, "SubmitExpenseCommandResult");
        var contractResult = TypeAt("""
            namespace Shop.Contracts.Expenses.SubmitExpense
            {
                public sealed record SubmitExpenseResult(string Reference);
            }
            """, "SubmitExpenseResult");

        Assert.Equal(CodeKind.OutputPart, KindReader.KindOf(output, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.OutputPart, KindReader.KindOf(contractResult, KindContext.Empty));
    }

    /// <summary>Request and response models of the web layer are transport parts; WorkspaceRoute and domain types never are.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Web request and response models are transport parts")]
    public void TransportPartsAreRecognized()
    {
        var response = TypeAt("""
            namespace Shop.WebApi.SubmitExpense.Responses
            {
                public sealed record SubmitExpenseResponse(string Reference);
            }
            """, "SubmitExpenseResponse");
        var request = TypeAt("""
            namespace Shop.WebApi.SubmitExpense.Requests
            {
                public sealed record SubmitExpenseHttpRequest(string Reference);
            }
            """, "SubmitExpenseHttpRequest");
        var workspaceRoute = TypeAt("""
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
        var domainRequest = TypeAt("""
            namespace Shop.Domain.Expenses
            {
                public sealed record ExpenseRequest(string Reference);
            }
            """, "ExpenseRequest");

        Assert.Equal(CodeKind.TransportPart, KindReader.KindOf(response, KindContext.Empty, "Shop.WebApi"));
        Assert.Equal(CodeKind.TransportPart, KindReader.KindOf(request, KindContext.Empty, "Shop.WebApi"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(workspaceRoute, KindContext.Empty, "Shop.WebApi"));
        Assert.Null(KindReader.KindOf(domainRequest, KindContext.Empty, "Shop.Domain"));
    }

    /// <summary>An MCP tool class is an MCP tool, by its contract or its Mcp placement.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "An MCP tool class is an MCP tool")]
    public void McpToolsAreRecognized()
    {
        var tool = TypeAt("""
            public sealed class BorrowCopyMcpTool : IMcpTool;
            """, "BorrowCopyMcpTool");
        var placedTool = TypeAt("""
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

    /// <summary>Module and integration event types are contract events.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Module and integration event types are contract events")]
    public void ContractEventsAreRecognized()
    {
        var moduleEvent = TypeAt("""
            public sealed record ExpenseSubmittedModuleEvent : IModuleEvent;
            """, "ExpenseSubmittedModuleEvent");
        var integrationEvent = TypeAt("""
            namespace Shop.Contracts.Expenses.Events
            {
                public sealed record ExpenseSubmittedIntegrationEvent : IIntegrationEvent;
            }
            """, "ExpenseSubmittedIntegrationEvent");

        Assert.Equal(CodeKind.ContractEvent, KindReader.KindOf(moduleEvent, KindContext.Empty));
        Assert.Equal(CodeKind.ContractEvent, KindReader.KindOf(integrationEvent, KindContext.Empty));
    }

    /// <summary>A read-model document under ReadModels is a read-model document.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A read-model document under ReadModels is a read-model document")]
    public void ReadModelDocumentsAreRecognized()
    {
        var document = TypeAt("""
            namespace Shop.ReadModels.Expenses
            {
                public sealed record ExpenseReadModel(string Reference);
            }
            """, "ExpenseReadModel");

        Assert.Equal(CodeKind.ReadModelDocument, KindReader.KindOf(document, KindContext.Empty));
    }

    /// <summary>Read-model keys, readers, and configurations under ReadModels are read-model parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Read-model keys, readers, and configurations are read-model parts")]
    public void ReadModelPartsAreRecognized()
    {
        var key = TypeAt("""
            namespace Shop.ReadModels.Expenses
            {
                public sealed record ExpenseReadModelKey(string Reference);
            }
            """, "ExpenseReadModelKey");
        var reader = TypeAt("""
            namespace Shop.ReadModels.Expenses
            {
                public interface IExpenseReader;
            }
            """, "IExpenseReader");
        var configuration = TypeAt("""
            namespace Shop.ReadModels.Expenses
            {
                public sealed class ExpenseReadModelConfiguration;
            }
            """, "ExpenseReadModelConfiguration");

        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(key, KindContext.Empty));
        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(reader, KindContext.Empty));
        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(configuration, KindContext.Empty));
    }

    /// <summary>A projection is a read-model part even when it also handles the fact.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A projection is a read-model part even when it handles the fact")]
    public void ProjectionPreemptsEventHandler()
    {
        var placed = TypeAt("""
            namespace Shop.ReadModels.Expenses
            {
                public sealed class ExpenseSubmittedProjection : IEventHandler<ExpenseSubmittedEvent>;
            }
            """, "ExpenseSubmittedProjection");
        var onNamed = TypeAt("""
            public sealed class OnExpenseSubmittedProjection : IEventHandler<ExpenseSubmittedEvent>;
            """, "OnExpenseSubmittedProjection");

        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(placed, KindContext.Empty));
        Assert.Equal(CodeKind.ReadModelPart, KindReader.KindOf(onNamed, KindContext.Empty));
    }

    /// <summary>A host composition bridge handler stays technical, not an event handler.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A host composition bridge handler stays technical")]
    public void HostBridgeHandlerStaysTechnical()
    {
        var bridge = TypeAtPath("Hosts/Api/Hosting/Composition/BridgeOrderHandler.cs", """
            public sealed class BridgeOrderHandler : IEventHandler<OrderPlacedEvent>
            {
                public void Handle()
                {
                }
            }
            """, "BridgeOrderHandler");

        Assert.Equal(CodeKind.Technical, KindReader.KindOf(bridge, KindContext.Empty, "Shop.Infrastructure"));
    }

    /// <summary>A process orchestrator and its state under Processes are process kinds.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A process orchestrator and its state under Processes are process kinds")]
    public void ProcessKindsAreRecognized()
    {
        var orchestrator = TypeAt("""
            namespace Shop.Processes.SettleExpense
            {
                public sealed class SettleExpenseProcessOrchestrator;
            }
            """, "SettleExpenseProcessOrchestrator");
        var saga = TypeAt("""
            namespace Shop.Processes.SettleExpense
            {
                public sealed class SettleExpenseSaga : ISagaOrchestrator;
            }
            """, "SettleExpenseSaga");
        var state = TypeAt("""
            namespace Shop.Processes.SettleExpense
            {
                public sealed record SettleExpenseProcessState(string Reference);
            }
            """, "SettleExpenseProcessState");

        Assert.Equal(CodeKind.ProcessOrchestrator, KindReader.KindOf(orchestrator, KindContext.Empty));
        Assert.Equal(CodeKind.ProcessOrchestrator, KindReader.KindOf(saga, KindContext.Empty));
        Assert.Equal(CodeKind.ProcessPart, KindReader.KindOf(state, KindContext.Empty));
    }

    /// <summary>A schedule in Jobs and a selection in Application/Jobs are job parts, even with a faceted job mark.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A schedule and a selection are job parts")]
    public void JobPartsAreRecognized()
    {
        var schedule = TypeAt("""
            namespace Shop.Application.Jobs.ChargeDues
            {
                public sealed class ChargeDuesSchedule;
            }
            """, "ChargeDuesSchedule");
        var selection = TypeAt("""
            namespace Shop.Application.Jobs.ChargeDues
            {
                /// <implements>job/billing.charge-dues#selection</implements>
                public sealed class ChargeDuesSelection;
            }
            """, "ChargeDuesSelection");
        var selectionContract = TypeAt("""
            namespace Shop.Application.Jobs.ChargeDues
            {
                public interface IChargeDuesSelection;
            }
            """, "IChargeDuesSelection");

        Assert.Equal(CodeKind.JobPart, KindReader.KindOf(schedule, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.JobPart, KindReader.KindOf(selection, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.JobPart, KindReader.KindOf(selectionContract, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A typed identifier is a typed identifier, by its contract or its Identifiers placement.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A typed identifier is a typed identifier")]
    public void TypedIdentifiersAreRecognized()
    {
        var typed = TypeAt("""
            public sealed record ExpenseId(string Value) : ITypedId<ExpenseId>;
            """, "ExpenseId");
        var placed = TypeAt("""
            namespace Shop.Domain.Expenses.Identifiers
            {
                public sealed record ExpenseId(string Value);
            }
            """, "ExpenseId");

        Assert.Equal(CodeKind.TypedIdentifier, KindReader.KindOf(typed, KindContext.Empty));
        Assert.Equal(CodeKind.TypedIdentifier, KindReader.KindOf(placed, KindContext.Empty));
    }

    /// <summary>Aggregate state bases and cases are aggregate states; a plain State name alone is not.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Aggregate state bases and cases are aggregate states")]
    public void AggregateStatesAreRecognized()
    {
        var stateBase = TypeAt("""
            namespace Shop.Domain.Expenses.States
            {
                public abstract record ExpenseState;
            }
            """, "ExpenseState");
        var stateCase = TypeAt("""
            public sealed record ExpenseSubmittedState : ExpenseState;
            """, "ExpenseSubmittedState");
        var plainState = TypeAt("""
            public sealed class ExpenseState;
            """, "ExpenseState");

        Assert.Equal(CodeKind.AggregateState, KindReader.KindOf(stateBase, KindContext.Empty));
        Assert.Equal(CodeKind.AggregateState, KindReader.KindOf(stateCase, KindContext.Empty));
        Assert.Null(KindReader.KindOf(plainState, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>Child entities, values, and shared contract models are aggregate parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Child entities, values, and shared contract models are aggregate parts")]
    public void AggregatePartsAreRecognized()
    {
        var entity = TypeAt("""
            public sealed class ExpenseLine : Entity<ExpenseLineId>;
            """, "ExpenseLine");
        var formResponse = TypeAt("""
            public sealed class FormResponse : Entity<FormResponseId>;
            """, "FormResponse");
        var value = TypeAt("""
            namespace Shop.Domain.Expenses.Values
            {
                public sealed record MoneyAmount(decimal Amount);
            }
            """, "MoneyAmount");
        var contractModel = TypeAt("""
            namespace Shop.Contracts.Expenses
            {
                public sealed record ExpenseSummary(string Reference);
            }
            """, "ExpenseSummary");

        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(entity, KindContext.Empty));
        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(formResponse, KindContext.Empty, "Shop.WebApi"));
        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(value, KindContext.Empty));
        Assert.Equal(CodeKind.AggregatePart, KindReader.KindOf(contractModel, KindContext.Empty));
    }

    /// <summary>A repository interface and its persistence implementation are repositories.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A repository interface and its implementation are repositories")]
    public void RepositoriesAreRecognized()
    {
        var contract = TypeAt("""
            public interface IExpenseRepository;
            """, "IExpenseRepository");
        var implementation = TypeAt("""
            namespace Shop.Infrastructure.Persistence.Expenses
            {
                public sealed class ExpenseRepository : IExpenseRepository;
            }
            """, "ExpenseRepository");
        var byName = TypeAt("""
            namespace Shop.Infrastructure.Persistence.Expenses
            {
                public sealed class ExpenseRepository;
            }
            """, "ExpenseRepository");

        Assert.Equal(CodeKind.Repository, KindReader.KindOf(contract, KindContext.Empty));
        Assert.Equal(CodeKind.Repository, KindReader.KindOf(implementation, KindContext.Empty));
        Assert.Equal(CodeKind.Repository, KindReader.KindOf(byName, KindContext.Empty));
    }

    /// <summary>Stored and configured types under Persistence are persistence parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Stored and configured types under Persistence are persistence parts")]
    public void PersistencePartsAreRecognized()
    {
        var document = TypeAt("""
            namespace Shop.Infrastructure.Persistence.Expenses
            {
                public sealed record ExpenseDocument(string Reference);
            }
            """, "ExpenseDocument");
        var configuration = TypeAt("""
            namespace Shop.Infrastructure.Persistence.Expenses
            {
                public sealed class ExpenseConfiguration;
            }
            """, "ExpenseConfiguration");

        Assert.Equal(CodeKind.PersistencePart, KindReader.KindOf(document, KindContext.Empty));
        Assert.Equal(CodeKind.PersistencePart, KindReader.KindOf(configuration, KindContext.Empty));
    }

    /// <summary>Port models, options, and exceptions under Ports are port parts.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Port models, options, and exceptions under Ports are port parts")]
    public void PortPartsAreRecognized()
    {
        var model = TypeAt("""
            namespace Shop.Application.Ports.PayoutBank.Models
            {
                public sealed record PayoutModel(string Reference);
            }
            """, "PayoutModel");
        var options = TypeAt("""
            namespace Shop.Application.Ports.PayoutBank
            {
                public sealed class PayoutOptions;
            }
            """, "PayoutOptions");
        var exception = TypeAt("""
            namespace Shop.Application.Ports.PayoutBank.Models
            {
                public sealed class PayoutUnavailableException : Exception;
            }
            """, "PayoutUnavailableException");
        var facetedModel = TypeAt("""
            namespace Shop.Application.Ports.PayoutBank.Models
            {
                /// <implements>external-system/payout-bank#model</implements>
                public interface IPayoutModel;
            }
            """, "IPayoutModel");

        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(model, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(options, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(exception, KindContext.Empty, "Shop.Application"));
        Assert.Equal(CodeKind.PortPart, KindReader.KindOf(facetedModel, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>Rule tables, rulebook catalogs, and their rows are rule table kinds.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Rule tables, catalogs, and rows are rule table kinds")]
    public void RuleTableKindsAreRecognized()
    {
        var table = TypeAt("""
            public sealed class ExpenseRuleTable;
            """, "ExpenseRuleTable");
        var catalog = TypeAt("""
            namespace Shop.Rulebooks.Expenses
            {
                public sealed class ExpenseCatalog;
            }
            """, "ExpenseCatalog");
        var row = TypeAt("""
            public sealed class ExpenseRuleTableRow;
            """, "ExpenseRuleTableRow");
        var rulebookRow = TypeAt("""
            namespace Shop.Rulebooks.Expenses
            {
                public sealed class HighValueRow : ExpenseTable;
            }
            """, "HighValueRow");

        Assert.Equal(CodeKind.RuleTable, KindReader.KindOf(table, KindContext.Empty));
        Assert.Equal(CodeKind.RuleTable, KindReader.KindOf(catalog, KindContext.Empty));
        Assert.Equal(CodeKind.RuleTableRow, KindReader.KindOf(row, KindContext.Empty));
        Assert.Equal(CodeKind.RuleTableRow, KindReader.KindOf(rulebookRow, KindContext.Empty));
    }

    /// <summary>A top-level module contract class is a module entry; host placement is not.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A top-level module contract class is a module entry")]
    public void ModuleEntriesAreRecognized()
    {
        var entry = TypeAt("""
            namespace Shop.Modules.Billing
            {
                public sealed class BillingModule : IModule;
            }
            """, "BillingModule");
        var hostEntry = TypeAt("""
            namespace Shop.Hosts.Api
            {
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

    /// <summary>A pipeline handler under Infrastructure/Pipeline is a pipeline handler, outside Platform.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A pipeline handler under Infrastructure/Pipeline is a pipeline handler")]
    public void PipelineHandlersAreRecognized()
    {
        var handler = TypeAt("""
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
        var platformHandler = TypeAt("""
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

    /// <summary>Platform code is technical and Kernel code stays exempt.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Platform code is technical and Kernel code stays exempt")]
    public void PlatformIsTechnicalAndKernelIsExempt()
    {
        var type = TypeAt("""
            public sealed class CommitStep
            {
                public void Commit()
                {
                }
            }
            """, "CommitStep");

        Assert.Equal(CodeKind.Technical, KindReader.KindOf(type, KindContext.Empty, "Shop.Platform"));
        Assert.Equal(CodeKind.Technical, KindReader.KindOf(type, KindContext.Empty, "Shop.Billing", "Platform"));
        Assert.Null(KindReader.KindOf(type, KindContext.Empty, "Shop.Kernel"));
        Assert.Null(KindReader.KindOf(type, KindContext.Empty, "Shop.Billing", "Kernel"));
    }

    /// <summary>Test support types take no production kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Test support types take no production kind")]
    public void TestSupportTypesTakeNoKind()
    {
        var steps = TypeAt("""
            public sealed class SubmitExpenseSteps
            {
                public void Commit()
                {
                }
            }
            """, "SubmitExpenseSteps");
        var inSupport = TypeAtPath("Tests/Support/CommitStep.cs", """
            public sealed class CommitStep
            {
                public void Commit()
                {
                }
            }
            """, "CommitStep");
        var fixtureHandler = TypeAt("""
            public sealed class ExpenseFixture : ICommandHandler<SubmitExpenseCommand>;
            """, "ExpenseFixture");

        Assert.Null(KindReader.KindOf(steps, KindContext.Empty, "Shop.Application"));
        Assert.Null(KindReader.KindOf(inSupport, KindContext.Empty, "Shop.Application"));
        Assert.Null(KindReader.KindOf(fixtureHandler, KindContext.Empty));
    }

    /// <summary>A nested validator type takes no new kind.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A nested validator type takes no new kind")]
    public void NestedTypesTakeNoNewKind()
    {
        var nested = TestTrees.Parse("""
            public sealed class Outer
            {
                public sealed class NestedValidator : IValidator<SubmitExpenseCommand>
                {
                    public void Validate()
                    {
                    }
                }
            }
            """).GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<ClassDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == "NestedValidator");

        Assert.Null(KindReader.KindOf(nested, KindContext.Empty, "Shop.Application"));
    }

    /// <summary>A faceted rule mark does not make a domain class a domain service.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "A faceted rule mark does not make a domain service")]
    public void FacetedMarkDoesNotMakeDomainService()
    {
        var type = TypeAt("""
            /// <implements>rule/spending.receipt-threshold#validation</implements>
            public sealed class ReceiptThresholdPolicy;
            """, "ReceiptThresholdPolicy");

        Assert.Null(KindReader.KindOf(type, KindContext.Empty, "Claimwick.Domain"));
    }

    /// <summary>Cross-file names from the context recognize validators, parsers, definitions, tools, repositories, and states.</summary>
    /// <proves>litespec/core/system#point-code-and-tests-up-to-records</proves>
    [Fact(DisplayName = "Context names recognize cross-file kinds from syntax")]
    public void ContextNamesRecognizeCrossFileKinds()
    {
        var validator = TypeAt("""
            public sealed class SubmitExpenseValidator : SubmitExpenseValidatorBase;
            """, "SubmitExpenseValidator");
        var validatorContext = new KindContext([], [], [], validators: ["SubmitExpenseValidatorBase"]);
        var parser = TypeAt("""
            public sealed class CustomExpenseParser : ExpenseParserBase;
            """, "CustomExpenseParser");
        var parserContext = new KindContext([], [], [], parsers: ["ExpenseParserBase"]);
        var definition = TypeAt("""
            public sealed class CustomDefinition : KnownDefinitionBase;
            """, "CustomDefinition");
        var definitionContext = new KindContext([], [], [], pipelineDefinitions: ["KnownDefinitionBase"]);
        var tool = TypeAt("""
            public sealed class CustomTool : KnownToolBase;
            """, "CustomTool");
        var toolContext = new KindContext([], [], [], mcpTools: ["KnownToolBase"]);
        var repository = TypeAt("""
            public sealed class CustomStore : CustomStoreBase;
            """, "CustomStore");
        var repositoryContext = new KindContext([], [], [], repositories: ["CustomStoreBase"]);
        var state = TypeAt("""
            public sealed record DraftState : ExpenseStateBase;
            """, "DraftState");
        var stateContext = new KindContext([], [], [], stateTypes: ["ExpenseStateBase"]);

        Assert.Equal(CodeKind.Validator, KindReader.KindOf(validator, validatorContext, "Shop.Application"));
        Assert.Equal(CodeKind.Parser, KindReader.KindOf(parser, parserContext, "Shop.Application"));
        Assert.Equal(CodeKind.PipelineDefinition, KindReader.KindOf(definition, definitionContext));
        Assert.Equal(CodeKind.McpTool, KindReader.KindOf(tool, toolContext));
        Assert.Equal(CodeKind.Repository, KindReader.KindOf(repository, repositoryContext));
        Assert.Equal(CodeKind.AggregateState, KindReader.KindOf(state, stateContext));
    }

    private static TypeDeclarationSyntax TypeAt(string code, string name) =>
        TestTrees.Parse(code).GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == name);

    private static TypeDeclarationSyntax TypeAtPath(string path, string code, string name) =>
        CSharpSyntaxTree.ParseText(code, path: path, cancellationToken: TestContext.Current.CancellationToken)
            .GetRoot(TestContext.Current.CancellationToken).DescendantNodes().OfType<TypeDeclarationSyntax>()
            .First(type => type.Identifier.ValueText == name);
}
