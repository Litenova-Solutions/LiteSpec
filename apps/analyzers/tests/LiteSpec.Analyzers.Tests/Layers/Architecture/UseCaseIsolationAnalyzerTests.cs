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
}
