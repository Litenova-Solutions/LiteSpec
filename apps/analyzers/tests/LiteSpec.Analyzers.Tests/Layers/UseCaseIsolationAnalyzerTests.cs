using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers;

/// <summary>Tests for LS2019, use case isolation between use case folders.</summary>
public sealed class UseCaseIsolationAnalyzerTests
{
    /// <summary>LS2019 reports a use case folder naming another use case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a use case folder naming another use case folder")]
    public Task ReportsAUseCaseNamingAnotherUseCase() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamHandler.cs", """
                    using Claimwick.Organizations.Application.Teams.RenameTeam;

                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    internal sealed class CreateTeamHandler
                    {
                        internal void Handle({|LS2019:RenameTeamPolicy|} policy)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamPolicy.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamPolicy
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 reports a reaction filed in another use case folder that sends a use case command and reads its result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a reaction filed in another use case folder that sends a use case command")]
    public Task ReportsAReactionFiledOutsideTheUseCaseItRuns() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/RenameTeamOnTeamCreatedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    using Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamOnTeamCreatedHandler
                    {
                        internal void Handle()
                        {
                            var command = new {|LS2019:RenameTeamCommand|}("Finance");
                            {|LS2019:RenameTeamCommandResult|} result = new {|LS2019:RenameTeamCommandResult|}();
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamCommand
                    {
                        internal RenameTeamCommand(string name)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamCommandResult.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamCommandResult
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a reaction in the folder of the use case it runs, which sends that use case's command and reads its result.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a reaction in the folder of the use case it runs")]
    public Task AcceptsAReactionInTheFolderOfTheUseCaseItRuns() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamOnTeamCreatedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamOnTeamCreatedHandler
                    {
                        internal void Handle()
                        {
                            var command = new RenameTeamCommand("Finance");
                            RenameTeamCommandResult result = new RenameTeamCommandResult();
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamCommand
                    {
                        internal RenameTeamCommand(string name)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamCommandResult.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamCommandResult
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>
    ///     LS2019 accepts a reaction in Application Reactions building the input row the command it sends carries, and
    ///     still reports the output row of that command's result.
    /// </summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a reaction building the input rows of the command it sends")]
    public Task AcceptsAReactionBuildingTheInputRowsOfTheCommandItSends() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Spending/Application/Reactions/OnExpenseSubmitted/RecordReceiptLinesOnExpenseSubmittedHandler.cs", """
                    namespace Claimwick.Spending.Application.Reactions.OnExpenseSubmitted;

                    using Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines;
                    using Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Inputs;
                    using Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Outputs;

                    internal sealed class RecordReceiptLinesOnExpenseSubmittedHandler
                    {
                        internal void Handle()
                        {
                            var command = new RecordReceiptLinesCommand([new RecordReceiptLinesCommandLine("Taxi")]);
                            {|LS2019:RecordReceiptLinesCommandResultLine|} line = new {|LS2019:RecordReceiptLinesCommandResultLine|}();
                        }
                    }
                    """),
                ("Claimwick.Modules/Spending/Application/UseCases/Expenses/RecordReceiptLines/RecordReceiptLinesCommand.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines;

                    using Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Inputs;

                    internal sealed class RecordReceiptLinesCommand
                    {
                        internal RecordReceiptLinesCommand(RecordReceiptLinesCommandLine[] lines)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Spending/Application/UseCases/Expenses/RecordReceiptLines/Inputs/RecordReceiptLinesCommandLine.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Inputs;

                    internal sealed class RecordReceiptLinesCommandLine
                    {
                        internal RecordReceiptLinesCommandLine(string description)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Spending/Application/UseCases/Expenses/RecordReceiptLines/Outputs/RecordReceiptLinesCommandResultLine.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Outputs;

                    internal sealed class RecordReceiptLinesCommandResultLine
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 reports a use case handler naming the input row of another use case's message.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a use case handler naming another use case's input row")]
    public Task ReportsAUseCaseHandlerNamingAnotherUseCasesInputRow() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Spending/Application/UseCases/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense;

                    using Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Inputs;

                    internal sealed class SubmitExpenseCommandHandler
                    {
                        internal void Handle()
                        {
                            var line = new {|LS2019:RecordReceiptLinesCommandLine|}("Taxi");
                        }
                    }
                    """),
                ("Claimwick.Modules/Spending/Application/UseCases/Expenses/RecordReceiptLines/Inputs/RecordReceiptLinesCommandLine.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Expenses.RecordReceiptLines.Inputs;

                    internal sealed class RecordReceiptLinesCommandLine
                    {
                        internal RecordReceiptLinesCommandLine(string description)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a use case folder naming its own types and aggregate types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case folder naming its own types and aggregate types")]
    public Task AcceptsAUseCaseNamingItsOwnUseCase() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamHandler.cs", """
                    using Claimwick.Organizations.Domain.Teams;

                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    internal sealed class CreateTeamHandler
                    {
                        internal Team Handle(CreateTeamCommand command) => null!;
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    internal sealed class CreateTeamCommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Organizations/Domain/Teams/Team.cs", """
                    namespace Claimwick.Organizations.Domain.Teams;

                    internal sealed class Team
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a use case naming layer folder types whose files carry role suffixes.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case naming layer folder types whose files carry role suffixes")]
    public Task AcceptsLayerFolderTypesWithRoleSuffixes() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    internal sealed class CreateTeamCommand : IActingAccountCommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/IActingAccountCommand.cs", """
                    namespace Claimwick.Organizations.Application;

                    internal interface IActingAccountCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 stays quiet in a project laid out without product layer folders, such as a tool.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 stays quiet in a project laid out without product layer folders")]
    public Task StaysQuietWithoutProductLayerFolders() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Cli/Exercises/SignInCommand.cs", """
                    namespace Claimwick.Cli.Exercises;

                    internal sealed class SignInCommand
                    {
                        internal void Run(Claimwick.Cli.Stack.StartStackCommand start)
                        {
                        }
                    }
                    """),
                ("Claimwick.Cli/Stack/StartStackCommand.cs", """
                    namespace Claimwick.Cli.Stack;

                    internal sealed class StartStackCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Cli");

    /// <summary>LS2019 stays quiet when a shared Application file names a use case type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 stays quiet when a shared Application file names a use case type")]
    public Task StaysQuietOutsideUseCaseFolders() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/TeamQueries.cs", """
                    using Claimwick.Organizations.Application.Teams.RenameTeam;

                    namespace Claimwick.Organizations.Application;

                    internal sealed class TeamQueries
                    {
                        internal RenameTeamCommand? Current() => null;
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    internal sealed class RenameTeamCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 stays quiet for test files mirroring use case folders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 stays quiet for test files mirroring use case folders")]
    public Task StaysQuietInTestFiles() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending.Tests/Application/CreateTeam/CreateTeamHandler.cs", """
                    using Claimwick.Spending.Tests.Application.RenameTeam;

                    namespace Claimwick.Spending.Tests.Application.CreateTeam;

                    internal sealed class CreateTeamHandler
                    {
                        internal void Handle(RenameTeamCommand command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending.Tests/Application/RenameTeam/RenameTeamCommand.cs", """
                    namespace Claimwick.Spending.Tests.Application.RenameTeam;

                    internal sealed class RenameTeamCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending.Tests");

    /// <summary>LS2019 isolates two use cases in one module.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 isolates two use cases in one module")]
    public Task ReportsTwoUseCasesInOneModule() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Billing/Application/Invoices/CreateInvoice/CreateInvoiceHandler.cs", """
                    using Claimwick.Billing.Application.Invoices.CancelInvoice;

                    namespace Claimwick.Billing.Application.Invoices.CreateInvoice;

                    internal sealed class CreateInvoiceHandler
                    {
                        internal void Handle({|LS2019:CancelInvoicePolicy|} policy)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Billing/Application/Invoices/CancelInvoice/CancelInvoicePolicy.cs", """
                    namespace Claimwick.Billing.Application.Invoices.CancelInvoice;

                    internal sealed class CancelInvoicePolicy
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 reports a reaction naming another use case.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a reaction naming another use case")]
    public Task ReportsAReactionNamingAnotherUseCase() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/RemoveTeamMember/SendNoticeOnTeamMemberRemovedHandler.cs", """
                    using Claimwick.Organizations.Application.Teams.CreateTeam;

                    namespace Claimwick.Organizations.Application.Teams.RemoveTeamMember;

                    internal sealed class SendNoticeOnTeamMemberRemovedHandler
                    {
                        internal void Handle({|LS2019:CreateTeamPolicy|} policy)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamPolicy.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    internal sealed class CreateTeamPolicy
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a use case naming a port.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case naming a port")]
    public Task AcceptsAUseCaseNamingAPort() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseHandler.cs", """
                    using Claimwick.Spending.Ports.ReceiptPdf;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseHandler
                    {
                        internal void Handle(IReceiptPdf pdf)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Ports/ReceiptPdf/IReceiptPdf.cs", """
                    namespace Claimwick.Spending.Ports.ReceiptPdf;

                    internal interface IReceiptPdf
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 stays quiet when an adapter names a use case type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 stays quiet when an adapter names a use case type")]
    public Task StaysQuietWhenAnAdapterNamesAUseCaseType() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/ReceiptPdf/ReceiptPdfRenderer.cs", """
                    using Claimwick.Spending.Application.Expenses.SubmitExpense;

                    namespace Claimwick.Spending.Infrastructure.ReceiptPdf;

                    internal sealed class ReceiptPdfRenderer
                    {
                        internal void Render(SubmitExpenseCommand command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 reports a WebApi use case folder naming another use case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a WebApi use case folder naming another use case folder")]
    public Task ReportsAWebApiUseCaseNamingAnotherUseCase() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.ApproveExpense;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal void Describe({|LS2019:ApproveExpenseCommand|} command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ApproveExpense/ApproveExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ApproveExpense;

                    internal sealed class ApproveExpenseCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 accepts a WebApi use case folder naming its own Application use case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case folder naming its own Application use case folder")]
    public Task AcceptsAWebApiUseCaseNamingItsOwnApplicationUseCase() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.SubmitExpense;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal void Describe(SubmitExpenseCommand command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 reports a use case naming another use case of its aggregate.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a use case naming another use case of its aggregate")]
    public Task ReportsAUseCaseNamingAnotherUseCaseOfItsAggregate() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseHandler.cs", """
                    using Claimwick.Spending.Application.Expenses.ApproveExpense;

                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseHandler
                    {
                        internal void Handle({|LS2019:ApproveExpensePolicy|} policy)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ApproveExpense/ApproveExpensePolicy.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ApproveExpense;

                    internal sealed class ApproveExpensePolicy
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 reports a module-level use case naming another module-level use case.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a module-level use case naming another module-level use case")]
    public Task ReportsAModuleLevelUseCaseNamingAnother() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/Application/ChangeReceiptThreshold/ChangeReceiptThresholdHandler.cs", """
                    using Claimwick.Spending.Application.CloseExpensePeriod;

                    namespace Claimwick.Spending.Application.ChangeReceiptThreshold;

                    internal sealed class ChangeReceiptThresholdHandler
                    {
                        internal void Handle({|LS2019:CloseExpensePeriodPolicy|} policy)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/CloseExpensePeriod/CloseExpensePeriodPolicy.cs", """
                    namespace Claimwick.Spending.Application.CloseExpensePeriod;

                    internal sealed class CloseExpensePeriodPolicy
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    [Fact(DisplayName = "LS2019 accepts a use case reading the module options class in Application/Settings")]
    public Task AcceptsAUseCaseReadingTheModuleOptions() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/RenameTeam/RenameTeamCommandHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RenameTeam;

                    using Claimwick.Organizations.Application.Settings;

                    internal sealed class RenameTeamCommandHandler
                    {
                        internal int Limit(OrganizationsOptions options) => options.MaxTeamNameLength;
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Settings/OrganizationsOptions.cs", """
                    namespace Claimwick.Organizations.Application.Settings;

                    internal sealed class OrganizationsOptions
                    {
                        internal int MaxTeamNameLength { get; init; }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a reaction that sends the command of the use case it runs on refusal from the catch of the refused run.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a reaction sending its refusal use case command from a catch")]
    public Task AcceptsARefusalCommandSentFromACatch() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamOnTeamRequestedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    using Claimwick.Organizations.Application.Teams.RecordTeamRefused;
                    using LiteBus.Events.Abstractions;

                    internal sealed class CreateTeamOnTeamRequestedHandler : IEventHandler<string>
                    {
                        internal void Handle()
                        {
                            try
                            {
                            }
                            catch (System.InvalidOperationException)
                            {
                                var command = new RecordTeamRefusedCommand();
                            }
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommandResult.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommandResult
                    {
                    }
                    """),
                ("Claimwick.Modules/EventHandler.cs", """
                    namespace LiteBus.Events.Abstractions;

                    public interface IEventHandler<TEvent>
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 reports a reaction that names another use case command outside a catch.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a reaction naming another use case command outside a catch")]
    public Task ReportsAnotherUseCaseCommandOutsideACatch() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamOnTeamRequestedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    using Claimwick.Organizations.Application.Teams.RecordTeamRefused;
                    using LiteBus.Events.Abstractions;

                    internal sealed class CreateTeamOnTeamRequestedHandler : IEventHandler<string>
                    {
                        internal void Handle()
                        {
                            var command = new {|LS2019:RecordTeamRefusedCommand|}();
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommandResult.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommandResult
                    {
                    }
                    """),
                ("Claimwick.Modules/EventHandler.cs", """
                    namespace LiteBus.Events.Abstractions;

                    public interface IEventHandler<TEvent>
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 reports another use case result even inside a catch: only the command message is the refusal run.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports another use case result inside a catch")]
    public Task ReportsAnotherUseCaseResultInsideACatch() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamOnTeamRequestedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    using Claimwick.Organizations.Application.Teams.RecordTeamRefused;
                    using LiteBus.Events.Abstractions;

                    internal sealed class CreateTeamOnTeamRequestedHandler : IEventHandler<string>
                    {
                        internal void Handle()
                        {
                            try
                            {
                            }
                            catch (System.InvalidOperationException)
                            {
                                {|LS2019:RecordTeamRefusedCommandResult|} result = new {|LS2019:RecordTeamRefusedCommandResult|}();
                            }
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommand
                    {
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommandResult.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommandResult
                    {
                    }
                    """),
                ("Claimwick.Modules/EventHandler.cs", """
                    namespace LiteBus.Events.Abstractions;

                    public interface IEventHandler<TEvent>
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a handler in Application Reactions naming another use case command to send.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a reaction in Reactions naming another use case command")]
    public Task AcceptsAReactionInReactionsNamingAnotherUseCaseCommand() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Reactions/OnTeamRequested/SendNoticeOnTeamRequestedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Reactions.OnTeamRequested;

                    using Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class SendNoticeOnTeamRequestedHandler
                    {
                        internal void Handle()
                        {
                            var command = new RecordTeamRefusedCommand();
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedCommand.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a job in Application Jobs naming another use case query to send.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a job in Jobs naming another use case query")]
    public Task AcceptsAJobInJobsNamingAnotherUseCaseQuery() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Jobs/CloseTeam/CloseTeamJob.cs", """
                    namespace Claimwick.Organizations.Application.Jobs.CloseTeam;

                    using Claimwick.Organizations.Application.Teams.ReadTeam;

                    internal sealed class CloseTeamJob
                    {
                        internal void Run()
                        {
                            var query = new ReadTeamQuery();
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/ReadTeam/ReadTeamQuery.cs", """
                    namespace Claimwick.Organizations.Application.Teams.ReadTeam;

                    internal sealed class ReadTeamQuery
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 reports a handler in Application Reactions naming another use case handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a reaction in Reactions naming another use case handler")]
    public Task ReportsAReactionInReactionsNamingAnotherUseCaseHandler() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Reactions/OnTeamRequested/SendNoticeOnTeamRequestedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Reactions.OnTeamRequested;

                    using Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class SendNoticeOnTeamRequestedHandler
                    {
                        internal void Handle({|LS2019:RecordTeamRefusedHandler|} handler)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/Teams/RecordTeamRefused/RecordTeamRefusedHandler.cs", """
                    namespace Claimwick.Organizations.Application.Teams.RecordTeamRefused;

                    internal sealed class RecordTeamRefusedHandler
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a WebApi use case folder naming its own Application use case folder when a shared support file sits directly in the aggregate folder beside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case folder naming its own use case when a shared support file sits in the aggregate folder")]
    public Task AcceptsAWebApiUseCaseNamingItsOwnUseCaseBesideSharedSupport() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.SubmitExpense;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal void Describe(SubmitExpenseCommand command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ExpenseEndpointSupport.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses;

                    internal sealed class ExpenseEndpointSupport
                    {
                        internal void Describe()
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 accepts a WebApi use case folder naming a shared support type filed directly in the WebApi aggregate folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case folder naming a shared support type in the aggregate folder")]
    public Task AcceptsAWebApiUseCaseNamingASharedSupportType() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.WebApi.Expenses;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal void Describe(ExpenseEndpointSupport support)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ExpenseEndpointSupport.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses;

                    internal sealed class ExpenseEndpointSupport
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 stays quiet in a shared WebApi support file filed directly in the aggregate folder that names use case types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 stays quiet in a shared WebApi support file naming use case types")]
    public Task StaysQuietInASharedWebApiSupportFileNamingUseCaseTypes() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/ExpenseEndpointSupport.cs", """
                    using Claimwick.Spending.Application.Expenses.ApproveExpense;
                    using Claimwick.Spending.Application.Expenses.SubmitExpense;

                    namespace Claimwick.Spending.WebApi.Expenses;

                    internal sealed class ExpenseEndpointSupport
                    {
                        internal void Describe(SubmitExpenseCommand submit, ApproveExpenseCommand approve)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseCommand
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ApproveExpense/ApproveExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ApproveExpense;

                    internal sealed class ApproveExpenseCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 reports a WebApi use case folder naming another use case folder when a shared support file sits directly in the aggregate folder beside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a WebApi use case folder naming another use case folder when a shared support file sits in the aggregate folder")]
    public Task ReportsAWebApiUseCaseNamingAnotherUseCaseBesideSharedSupport() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Expenses/SubmitExpense/SubmitExpenseEndpoint.cs", """
                    using Claimwick.Spending.Application.Expenses.ApproveExpense;

                    namespace Claimwick.Spending.WebApi.Expenses.SubmitExpense;

                    internal sealed class SubmitExpenseEndpoint
                    {
                        internal void Describe({|LS2019:ApproveExpenseCommand|} command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Expenses/ExpenseEndpointSupport.cs", """
                    namespace Claimwick.Spending.WebApi.Expenses;

                    internal sealed class ExpenseEndpointSupport
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/Expenses/ApproveExpense/ApproveExpenseCommand.cs", """
                    namespace Claimwick.Spending.Application.Expenses.ApproveExpense;

                    internal sealed class ApproveExpenseCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 accepts a module-level WebApi use case folder naming its own Application use case folder when a shared support file sits directly in the WebApi Module folder beside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a module-level WebApi use case folder naming its own use case when a shared support file sits in the Module folder")]
    public Task AcceptsAModuleLevelWebApiUseCaseBesideSharedSupport() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Spending/WebApi/Module/CloseExpensePeriod/CloseExpensePeriodEndpoint.cs", """
                    using Claimwick.Spending.Application.UseCases.Module.CloseExpensePeriod;

                    namespace Claimwick.Spending.WebApi.Module.CloseExpensePeriod;

                    internal sealed class CloseExpensePeriodEndpoint
                    {
                        internal void Describe(CloseExpensePeriodCommand command)
                        {
                        }
                    }
                    """),
                ("Claimwick.Spending/WebApi/Module/ModuleEndpointSupport.cs", """
                    namespace Claimwick.Spending.WebApi.Module;

                    internal sealed class ModuleEndpointSupport
                    {
                    }
                    """),
                ("Claimwick.Spending/Application/UseCases/Module/CloseExpensePeriod/CloseExpensePeriodCommand.cs", """
                    namespace Claimwick.Spending.Application.UseCases.Module.CloseExpensePeriod;

                    internal sealed class CloseExpensePeriodCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2019 accepts a WebApi use case folder naming its own Contracts command and a Domain aggregate value.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case naming its own Contracts command and a Domain aggregate value")]
    public Task AcceptsAWebApiUseCaseNamingItsOwnContractsCommandAndADomainValue() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders/WebApi/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleEndpoint.cs", """
                    using Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;
                    using Shop.Orders.Domain.Orders.Values;

                    namespace Shop.Orders.WebApi.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleEndpoint
                    {
                        internal void Describe(WithdrawOrderTicketResaleCommand command, OrderNumber orderNumber)
                        {
                        }
                    }
                    """),
                ("Shop.Orders.Contracts/Orders/WithdrawOrderTicketResale/Inputs/WithdrawOrderTicketResaleCommand.cs", """
                    namespace Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;

                    internal sealed class WithdrawOrderTicketResaleCommand
                    {
                    }
                    """),
                ("Shop.Orders/Domain/Orders/Values/OrderNumber.cs", """
                    namespace Shop.Orders.Domain.Orders.Values;

                    internal sealed class OrderNumber
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");

    /// <summary>LS2019 reports a WebApi use case folder naming another use case folder in the sibling Contracts project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a WebApi use case naming another Contracts use case command")]
    public Task ReportsAWebApiUseCaseNamingAnotherContractsUseCaseCommand() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders/WebApi/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleEndpoint.cs", """
                    using Shop.Orders.Contracts.Orders.CancelOrder.Inputs;

                    namespace Shop.Orders.WebApi.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleEndpoint
                    {
                        internal void Describe({|LS2019:CancelOrderCommand|} command)
                        {
                        }
                    }
                    """),
                ("Shop.Orders.Contracts/Orders/CancelOrder/Inputs/CancelOrderCommand.cs", """
                    namespace Shop.Orders.Contracts.Orders.CancelOrder.Inputs;

                    internal sealed class CancelOrderCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");

    /// <summary>LS2019 accepts a WebApi use case folder naming Contracts aggregate types outside a use case folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case naming Contracts aggregate types")]
    public Task AcceptsAWebApiUseCaseNamingContractsAggregateTypes() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders/WebApi/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleEndpoint.cs", """
                    using Shop.Orders.Contracts.Orders;
                    using Shop.Orders.Contracts.Orders.Identifiers;
                    using Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;

                    namespace Shop.Orders.WebApi.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleEndpoint
                    {
                        internal void Describe(WithdrawOrderTicketResaleCommand command, OrderId orderId, OrderSummary summary)
                        {
                        }
                    }
                    """),
                ("Shop.Orders.Contracts/Orders/WithdrawOrderTicketResale/Inputs/WithdrawOrderTicketResaleCommand.cs", """
                    namespace Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;

                    internal sealed class WithdrawOrderTicketResaleCommand
                    {
                    }
                    """),
                ("Shop.Orders.Contracts/Orders/Identifiers/OrderId.cs", """
                    namespace Shop.Orders.Contracts.Orders.Identifiers;

                    internal sealed class OrderId
                    {
                    }
                    """),
                ("Shop.Orders.Contracts/Orders/OrderSummary.cs", """
                    namespace Shop.Orders.Contracts.Orders;

                    internal sealed class OrderSummary
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");

    /// <summary>LS2019 reports an Application use case handler naming an input row of another Contracts use case.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports an Application use case naming another Contracts use case input row")]
    public Task ReportsAnApplicationUseCaseNamingAnotherContractsUseCaseInputRow() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders/Application/UseCases/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleHandler.cs", """
                    using Shop.Orders.Contracts.Orders.CancelOrder.Inputs;

                    namespace Shop.Orders.Application.UseCases.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleHandler
                    {
                        internal void Handle({|LS2019:CancelOrderLine|} line)
                        {
                        }
                    }
                    """),
                ("Shop.Orders.Contracts/Orders/CancelOrder/Inputs/CancelOrderLine.cs", """
                    namespace Shop.Orders.Contracts.Orders.CancelOrder.Inputs;

                    internal sealed class CancelOrderLine
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");

    /// <summary>LS2019 reports a Contracts use case naming another use case in Application.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 reports a Contracts use case naming another Application use case")]
    public Task ReportsAContractsUseCaseNamingAnotherApplicationUseCase() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders.Contracts/Orders/WithdrawOrderTicketResale/Inputs/WithdrawOrderTicketResaleCommand.cs", """
                    using Shop.Orders.Application.UseCases.Orders.CancelOrder;

                    namespace Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;

                    internal sealed class WithdrawOrderTicketResaleCommand
                    {
                        internal void Describe({|LS2019:CancelOrderCommand|} command)
                        {
                        }
                    }
                    """),
                ("Shop.Orders/Application/UseCases/Orders/CancelOrder/CancelOrderCommand.cs", """
                    namespace Shop.Orders.Application.UseCases.Orders.CancelOrder;

                    internal sealed class CancelOrderCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");

    /// <summary>LS2019 accepts a WebApi use case folder naming its own Application use case folder when a file sits directly in the Application aggregate folder beside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case naming its own Application use case when a file sits in the Application aggregate folder")]
    public Task AcceptsAWebApiUseCaseNamingItsOwnUseCaseBesideAnApplicationAggregateFile() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders/WebApi/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleEndpoint.cs", """
                    using Shop.Orders.Application.UseCases.Orders.WithdrawOrderTicketResale;

                    namespace Shop.Orders.WebApi.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleEndpoint
                    {
                        internal void Describe(WithdrawOrderTicketResaleCommand command)
                        {
                        }
                    }
                    """),
                ("Shop.Orders/Application/UseCases/Orders/OrderQueries.cs", """
                    namespace Shop.Orders.Application.UseCases.Orders;

                    internal sealed class OrderQueries
                    {
                    }
                    """),
                ("Shop.Orders/Application/UseCases/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleCommand.cs", """
                    namespace Shop.Orders.Application.UseCases.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleCommand
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");

    /// <summary>LS2019 accepts a WebApi use case folder naming its own command in a module Contracts folder and a Contracts aggregate identifier beside it.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a WebApi use case naming its own module Contracts command and aggregate identifier")]
    public Task AcceptsAWebApiUseCaseNamingItsOwnModuleContractsCommand() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Shop.Orders/WebApi/Orders/WithdrawOrderTicketResale/WithdrawOrderTicketResaleEndpoint.cs", """
                    using Shop.Orders.Contracts.Orders.Identifiers;
                    using Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;

                    namespace Shop.Orders.WebApi.Orders.WithdrawOrderTicketResale;

                    internal sealed class WithdrawOrderTicketResaleEndpoint
                    {
                        internal void Describe(WithdrawOrderTicketResaleCommand command, OrderId orderId)
                        {
                        }
                    }
                    """),
                ("Shop.Orders/Contracts/Orders/WithdrawOrderTicketResale/Inputs/WithdrawOrderTicketResaleCommand.cs", """
                    namespace Shop.Orders.Contracts.Orders.WithdrawOrderTicketResale.Inputs;

                    internal sealed class WithdrawOrderTicketResaleCommand
                    {
                    }
                    """),
                ("Shop.Orders/Contracts/Orders/Identifiers/OrderId.cs", """
                    namespace Shop.Orders.Contracts.Orders.Identifiers;

                    internal sealed class OrderId
                    {
                    }
                    """),
            ],
            assemblyName: "Shop.Orders");
}
