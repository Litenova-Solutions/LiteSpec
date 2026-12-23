using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2093, hand-written hosted background loops in module projects.</summary>
public sealed class HostedLoopAnalyzerTests
{
    /// <summary>The hosting contracts the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Microsoft.Extensions.Hosting
        {
            public interface IHostedService
            {
                Task StartAsync(CancellationToken cancellationToken);

                Task StopAsync(CancellationToken cancellationToken);
            }

            public abstract class BackgroundService : IHostedService
            {
                protected abstract Task ExecuteAsync(CancellationToken stoppingToken);

                public virtual Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

                public virtual Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
            }
        }
        """;

    /// <summary>LS2093 reports a BackgroundService derivation in a module project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2093 reports a BackgroundService derivation in a module project")]
    public Task ReportsABackgroundServiceDerivationInAModuleProject() =>
        Verify.AnalyzerAsync<HostedLoopAnalyzer>(
            [
                ("Shop.Spending/Platform/Hosting/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/Hosting/LoanPollingService.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Microsoft.Extensions.Hosting;

                    namespace Shop.Spending.Infrastructure.Hosting;

                    internal sealed class {|LS2093:LoanPollingService|} : BackgroundService
                    {
                        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2093 reports an IHostedService implementation in a module project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2093 reports an IHostedService implementation in a module project")]
    public Task ReportsAnIHostedServiceImplementationInAModuleProject() =>
        Verify.AnalyzerAsync<HostedLoopAnalyzer>(
            [
                ("Shop.Spending/Platform/Hosting/Stubs.cs", Stubs),
                ("Shop.Spending/Application/Hosting/LoanSyncService.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Microsoft.Extensions.Hosting;

                    namespace Shop.Spending.Application.Hosting;

                    internal sealed class {|LS2093:LoanSyncService|} : IHostedService
                    {
                        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

                        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2093 stays quiet for a hosted loop in a worker host assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2093 stays quiet for a hosted loop in a worker host assembly")]
    public Task StaysQuietForAHostedLoopInAWorkerHostAssembly() =>
        Verify.AnalyzerAsync<HostedLoopAnalyzer>(
            [
                ("Shop.Worker/Platform/Hosting/Stubs.cs", Stubs),
                ("Shop.Worker/Infrastructure/Hosting/LoanPollingService.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Microsoft.Extensions.Hosting;

                    namespace Shop.Worker.Infrastructure.Hosting;

                    internal sealed class LoanPollingService : BackgroundService
                    {
                        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Shop.Worker");

    /// <summary>LS2093 stays quiet for a hosted loop under a Platform folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2093 stays quiet for a hosted loop under a Platform folder")]
    public Task StaysQuietForAHostedLoopUnderAPlatformFolder() =>
        Verify.AnalyzerAsync<HostedLoopAnalyzer>(
            [
                ("Shop.Spending/Platform/Hosting/Stubs.cs", Stubs),
                ("Shop.Spending/Platform/Hosting/LoanPollingService.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Microsoft.Extensions.Hosting;

                    namespace Shop.Spending.Platform.Hosting;

                    internal sealed class LoanPollingService : BackgroundService
                    {
                        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2093 stays quiet for a generated hosted loop declaration.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2093 stays quiet for a generated hosted loop declaration")]
    public Task StaysQuietForAGeneratedHostedLoopDeclaration() =>
        Verify.AnalyzerAsync<HostedLoopAnalyzer>(
            [
                ("Shop.Spending/Platform/Hosting/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/Hosting/LoanPollingService.generated.cs", """
                    using System.Threading;
                    using System.Threading.Tasks;
                    using Microsoft.Extensions.Hosting;

                    namespace Shop.Spending.Infrastructure.Hosting;

                    internal sealed class LoanPollingService : BackgroundService
                    {
                        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.CompletedTask;
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2093 stays quiet for a polling class that derives from neither hosting contract.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#issue-per-record-work-from-a-job</proves>
    [Fact(DisplayName = "LS2093 stays quiet for a polling class outside the hosting contracts")]
    public Task StaysQuietForAPollingClassOutsideTheHostingContracts() =>
        Verify.AnalyzerAsync<HostedLoopAnalyzer>(
            """
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Spending.Infrastructure.Hosting;

            internal sealed class LoanPollingService
            {
                public async Task RunAsync(CancellationToken cancellationToken)
                {
                    while (!cancellationToken.IsCancellationRequested)
                    {
                        await Task.Delay(1000, cancellationToken);
                    }
                }
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Infrastructure/Hosting/LoanPollingService.cs");
}
