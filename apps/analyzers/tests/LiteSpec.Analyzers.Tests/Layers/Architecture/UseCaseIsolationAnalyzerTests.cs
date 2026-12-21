using LiteSpec.Analyzers.Rules.Layers.Architecture;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Architecture;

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

    /// <summary>LS2019 accepts a process orchestrator in Application Processes naming the use cases it coordinates.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a process orchestrator in Application Processes naming the use cases it coordinates")]
    public Task AcceptsAProcessOrchestratorInApplicationProcesses() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Processes/CreateTeam/CreateTeamProcessOrchestrator.cs", """
                    using Claimwick.Organizations.Application.Teams.RenameTeam;

                    namespace Claimwick.Organizations.Application.Processes.CreateTeam;

                    internal sealed class CreateTeamProcessOrchestrator
                    {
                        internal void Handle()
                        {
                            var command = new RenameTeamCommand("Finance");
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
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a ProcessOrchestrator type outside Application Processes naming the use cases it coordinates.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a ProcessOrchestrator type naming the use cases it coordinates")]
    public Task AcceptsAProcessOrchestratorTypeOutsideApplicationProcesses() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Teams/CreateTeam/CreateTeamProcessOrchestrator.cs", """
                    using Claimwick.Organizations.Application.Teams.RenameTeam;

                    namespace Claimwick.Organizations.Application.Teams.CreateTeam;

                    internal sealed class CreateTeamProcessOrchestrator
                    {
                        internal void Handle()
                        {
                            var command = new RenameTeamCommand("Finance");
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
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts two use cases referencing shared context types under Application/Contexts and concept subfolders.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts two use cases referencing shared Application Contexts")]
    public Task AcceptsTwoUseCasesReferencingSharedApplicationContexts() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Application/Contexts/OrganizationContext.cs", """
                    namespace Claimwick.Organizations.Application.Contexts;

                    internal sealed record OrganizationContext(string Name);
                    """),
                ("Claimwick.Modules/Organizations/Application/Contexts/Teams/TeamMembershipContext.cs", """
                    namespace Claimwick.Organizations.Application.Contexts.Teams;

                    internal sealed record TeamMembershipContext(string Role);
                    """),
                ("Claimwick.Modules/Organizations/Application/UseCases/Teams/CreateTeam/CreateTeamHandler.cs", """
                    using Claimwick.Organizations.Application.Contexts;
                    using Claimwick.Organizations.Application.Contexts.Teams;

                    namespace Claimwick.Organizations.Application.UseCases.Teams.CreateTeam;

                    internal sealed class CreateTeamHandler
                    {
                        internal void Handle(OrganizationContext organization, TeamMembershipContext membership)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/UseCases/Teams/RenameTeam/RenameTeamHandler.cs", """
                    using Claimwick.Organizations.Application.Contexts;
                    using Claimwick.Organizations.Application.Contexts.Teams;

                    namespace Claimwick.Organizations.Application.UseCases.Teams.RenameTeam;

                    internal sealed class RenameTeamHandler
                    {
                        internal void Handle(OrganizationContext organization, TeamMembershipContext membership)
                        {
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Modules");

    /// <summary>LS2019 accepts a use case handler naming refusal codes in Application/Refusals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case handler naming refusal codes in Application/Refusals")]
    public Task AcceptsAHandlerNamingApplicationRefusalCodes() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Library.Modules/Lending/Application/Loans/IssueLoan/IssueLoanHandler.cs", """
                    using Library.Lending.Application.Refusals;

                    namespace Library.Lending.Application.Loans.IssueLoan;

                    internal sealed class IssueLoanHandler
                    {
                        internal string Refuse() => LendingRefusalCodes.CopyNotAvailable;
                    }
                    """),
                ("Library.Modules/Lending/Application/Refusals/LendingRefusalCodes.generated.cs", """
                    namespace Library.Lending.Application.Refusals;

                    internal static class LendingRefusalCodes
                    {
                        internal const string CopyNotAvailable = "copy-not-available";
                    }
                    """),
            ],
            assemblyName: "Library.Modules");

    /// <summary>LS2019 accepts a use case handler naming permissions in Application/Security.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case handler naming permissions in Application/Security")]
    public Task AcceptsAHandlerNamingApplicationPermissions() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Library.Modules/Lending/Application/Loans/ReturnLoan/ReturnLoanHandler.cs", """
                    using Library.Lending.Application.Security;

                    namespace Library.Lending.Application.Loans.ReturnLoan;

                    internal sealed class ReturnLoanHandler
                    {
                        internal string Permission() => LendingPermissions.CanIssueLoans;
                    }
                    """),
                ("Library.Modules/Lending/Application/Security/LendingPermissions.generated.cs", """
                    namespace Library.Lending.Application.Security;

                    internal static class LendingPermissions
                    {
                        internal const string CanIssueLoans = "can-issue-loans";
                    }
                    """),
            ],
            assemblyName: "Library.Modules");

    /// <summary>LS2019 accepts a use case endpoint naming refusal fields in WebApi/Refusals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case endpoint naming refusal fields in WebApi/Refusals")]
    public Task AcceptsAnEndpointNamingWebApiRefusalFields() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Library.Modules/Lending/WebApi/Loans/IssueLoan/IssueLoanEndpoint.cs", """
                    using Library.Lending.WebApi.Refusals;

                    namespace Library.Lending.WebApi.Loans.IssueLoan;

                    internal sealed class IssueLoanEndpoint
                    {
                        internal string Code() => CopyNotAvailableRefusalFields.Code;
                    }
                    """),
                ("Library.Modules/Lending/WebApi/Refusals/CopyNotAvailableRefusalFields.generated.cs", """
                    namespace Library.Lending.WebApi.Refusals;

                    internal static class CopyNotAvailableRefusalFields
                    {
                        internal const string Code = "copy-not-available";
                    }
                    """),
            ],
            assemblyName: "Library.Modules");

    /// <summary>LS2019 accepts a use case handler naming types in Application/Startup and Application/Telemetry.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/architecture#keep-use-case-folders-isolated</proves>
    [Fact(DisplayName = "LS2019 accepts a use case handler naming types in Application/Startup and Application/Telemetry")]
    public Task AcceptsAHandlerNamingStartupAndTelemetryTypes() =>
        Verify.AnalyzerAsync<UseCaseIsolationAnalyzer>(
            [
                ("Library.Modules/Lending/Application/Loans/IssueLoan/IssueLoanHandler.cs", """
                    using Library.Lending.Application.Startup;
                    using Library.Lending.Application.Telemetry;

                    namespace Library.Lending.Application.Loans.IssueLoan;

                    internal sealed class IssueLoanHandler
                    {
                        internal void Handle(LendingStartupOptions options, LendingTelemetry telemetry)
                        {
                        }
                    }
                    """),
                ("Library.Modules/Lending/Application/Startup/LendingStartupOptions.cs", """
                    namespace Library.Lending.Application.Startup;

                    internal sealed class LendingStartupOptions
                    {
                    }
                    """),
                ("Library.Modules/Lending/Application/Telemetry/LendingTelemetry.cs", """
                    namespace Library.Lending.Application.Telemetry;

                    internal sealed class LendingTelemetry
                    {
                    }
                    """),
            ],
            assemblyName: "Library.Modules");
}
