using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2068, raw HttpClient construction and HTTP client resilience.</summary>
public sealed class HttpClientResilienceAnalyzerTests
{
    /// <summary>The HTTP surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;
        using System.Net.Http;

        namespace Claimwick.Spending.Infrastructure.Mail
        {
            public sealed class ClientBuilder
            {
                public ClientBuilder ConfigureHttpClient(Action<HttpClient> configure) => this;

                public ClientBuilder AddStandardResilienceHandler() => this;

                public ClientBuilder AddRetryHandler() => this;
            }

            public sealed class ServiceCollection
            {
                public ClientBuilder AddHttpClient(string name) => new();
            }
        }
        """;

    /// <summary>LS2068 reports a raw HttpClient construction in an adapter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 reports a raw HttpClient construction in an adapter")]
    public Task ReportsARawHttpClientConstruction() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/MailSenderAdapter.cs", """
                    using System.Net.Http;

                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailSenderAdapter
                    {
                        internal HttpClient Client()
                        {
                            return new {|LS2068:HttpClient|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 reports a fully qualified raw HttpClient construction in an adapter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 reports a fully qualified raw HttpClient construction in an adapter")]
    public Task ReportsAFullyQualifiedRawHttpClientConstruction() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/MailSenderAdapter.cs", """
                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailSenderAdapter
                    {
                        internal System.Net.Http.HttpClient Client()
                        {
                            return new {|LS2068:System.Net.Http.HttpClient|}();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 stays quiet for a construction of a non-system type named HttpClient.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 stays quiet for a non-system HttpClient construction")]
    public Task StaysQuietForANonSystemHttpClientConstruction() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/MailSenderAdapter.cs", """
                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class HttpClient
                    {
                    }

                    internal sealed class MailSenderAdapter
                    {
                        internal HttpClient Client()
                        {
                            return new HttpClient();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 reports a port registration whose text mentions Timeout only in the client name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 reports a registration whose client name only mentions Timeout")]
    public Task ReportsARegistrationWhoseClientNameOnlyMentionsTimeout() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Mail/MailRegistration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.{|LS2068:AddHttpClient|}("mail-Timeout")
                                .AddStandardResilienceHandler();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 reports a port registration with neither a Timeout nor a resilience handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 reports a port registration with neither a Timeout nor a resilience handler")]
    public Task ReportsARegistrationWithoutTimeoutOrResilience() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Mail/MailRegistration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.{|LS2068:AddHttpClient|}("mail");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 reports a port registration with a Timeout but no resilience handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 reports a port registration with a Timeout but no resilience handler")]
    public Task ReportsARegistrationWithTimeoutOnly() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Mail/MailRegistration.cs", """
                    using System;

                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.{|LS2068:AddHttpClient|}("mail")
                                .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30));
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 accepts a port registration with an explicit Timeout and the standard resilience handler.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 accepts a port registration with an explicit Timeout and the standard resilience handler")]
    public Task AcceptsARegistrationWithTimeoutAndStandardResilience() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Mail/MailRegistration.cs", """
                    using System;

                    namespace Claimwick.Spending.Infrastructure.Mail;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail")
                                .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30))
                                .AddStandardResilienceHandler();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 accepts a Platform registration with an explicit retry policy and Timeout.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 accepts a Platform registration with an explicit retry policy and Timeout")]
    public Task AcceptsAPlatformRegistrationWithRetryAndTimeout() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Mail/Stubs.cs", Stubs),
                ("Claimwick.Spending/Infrastructure/Platform/Mail/HttpRegistration.cs", """
                    using System;
                    using Claimwick.Spending.Infrastructure.Mail;

                    namespace Claimwick.Spending.Infrastructure.Platform.Mail;

                    internal sealed class HttpRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail")
                                .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(30))
                                .AddRetryHandler();
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");

    /// <summary>LS2068 stays quiet for a registration outside a port folder and Platform.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</proves>
    [Fact(DisplayName = "LS2068 stays quiet for a registration outside a port folder and Platform")]
    public Task StaysQuietOutsidePortAndPlatformFolders() =>
        Verify.AnalyzerAsync<HttpClientResilienceAnalyzer>(
            [
                ("Claimwick.Spending/Infrastructure/Persistence/Stubs.cs", Stubs.Replace("Claimwick.Spending.Infrastructure.Mail", "Claimwick.Spending.Infrastructure.Persistence")),
                ("Claimwick.Spending/Infrastructure/Persistence/MailRegistration.cs", """
                    namespace Claimwick.Spending.Infrastructure.Persistence;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail");
                        }
                    }
                    """),
            ],
            assemblyName: "Claimwick.Spending");
}
