using LiteSpec.Analyzers.Rules.Layers.Infrastructure;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Layers.Infrastructure;

/// <summary>Tests for LS2094, undeclared or duplicate-define HttpClient usage.</summary>
public sealed class UndeclaredHttpClientAnalyzerTests
{
    /// <summary>The HTTP factory and registration surface the test sources name, declared in one file of each project.</summary>
    private const string Stubs = """
        using System;
        using System.Net.Http;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Microsoft.Extensions.Http
        {
            public interface IHttpClientFactory
            {
                HttpClient CreateClient(string name);
            }
        }

        namespace Shop.Hosting
        {
            public sealed class ClientBuilder
            {
                public ClientBuilder ConfigureHttpClient(Action<HttpClient> configure) => this;
            }

            public sealed class ServiceCollection
            {
                public ClientBuilder AddHttpClient(string name) => new();
            }
        }
        """;

    /// <summary>LS2094 reports an injected HttpClient in Application code.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 reports an injected HttpClient in Application code")]
    public Task ReportsAnInjectedHttpClientInApplicationCode() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            """
            using System.Net.Http;

            namespace Shop.Spending.Application.Mail;

            internal sealed class MailSender
            {
                public MailSender({|LS2094:HttpClient|} httpClient)
                {
                }
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Mail/MailSender.cs");

    /// <summary>LS2094 reports an injected IHttpClientFactory in a Persistence adapter.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 reports an injected IHttpClientFactory in a Persistence adapter")]
    public Task ReportsAnInjectedHttpClientFactoryInAPersistenceAdapter() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/Persistence/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/Persistence/MailSender.cs", """
                    using Microsoft.Extensions.Http;

                    namespace Shop.Spending.Infrastructure.Persistence;

                    internal sealed class MailSender
                    {
                        private readonly {|LS2094:IHttpClientFactory|} _factory;

                        public MailSender({|LS2094:IHttpClientFactory|} factory) => _factory = factory;
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2094 reports a constructed HttpClient in Application code.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 reports a constructed HttpClient in Application code")]
    public Task ReportsAConstructedHttpClientInApplicationCode() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            """
            using System.Net.Http;

            namespace Shop.Spending.Application.Mail;

            internal sealed class MailSender
            {
                internal HttpClient Client()
                {
                    return new {|LS2094:HttpClient|}();
                }
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Mail/MailSender.cs");

    /// <summary>LS2094 accepts an injected HttpClient inside a per-port adapter folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 accepts an injected HttpClient inside a per-port adapter folder")]
    public Task AcceptsAnInjectedHttpClientInsideAPerPortAdapterFolder() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            """
            using System.Net.Http;

            namespace Shop.Spending.Infrastructure.MailClient;

            internal sealed class MailClientAdapter
            {
                public MailClientAdapter(HttpClient httpClient)
                {
                }
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Infrastructure/MailClient/MailClientAdapter.cs");

    /// <summary>LS2094 accepts an injected HttpClient under a Platform folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 accepts an injected HttpClient under a Platform folder")]
    public Task AcceptsAnInjectedHttpClientUnderAPlatformFolder() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            """
            using System.Net.Http;

            namespace Shop.Spending.Platform.Mail;

            internal sealed class MailProbe
            {
                public MailProbe(HttpClient httpClient)
                {
                }
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Platform/Mail/MailProbe.cs");

    /// <summary>LS2094 stays quiet for a generated HttpClient injection.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 stays quiet for a generated HttpClient injection")]
    public Task StaysQuietForAGeneratedHttpClientInjection() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            """
            using System.Net.Http;

            namespace Shop.Spending.Application.Mail;

            internal sealed class MailSender
            {
                public MailSender(HttpClient httpClient)
                {
                }
            }
            """,
            assemblyName: "Shop.Spending",
            path: "Shop.Spending/Application/Mail/MailSender.generated.cs");

    /// <summary>LS2094 reports the second registration of a duplicate named HTTP client across module and host files.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 reports the second registration of a duplicate named HTTP client")]
    public Task ReportsTheSecondRegistrationOfADuplicateNamedHttpClient() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/MailClient/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/MailClient/MailRegistration.cs", """
                    using Shop.Hosting;

                    namespace Shop.Spending.Infrastructure.MailClient;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail");
                        }
                    }
                    """),
                ("Shop.WebApi/Composition/HostRegistration.cs", """
                    using Shop.Hosting;

                    namespace Shop.WebApi.Composition;

                    internal sealed class HostRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient({|LS2094:"mail"|});
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2094 accepts two different named HTTP client registrations.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 accepts two different named HTTP client registrations")]
    public Task AcceptsTwoDifferentNamedHttpClientRegistrations() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/MailClient/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/MailClient/MailRegistration.cs", """
                    using Shop.Hosting;

                    namespace Shop.Spending.Infrastructure.MailClient;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail");
                            services.AddHttpClient("sms");
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS2094 stays quiet when the duplicate registration sits in a generated file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/backend-application#build-collaborators-through-the-container</proves>
    [Fact(DisplayName = "LS2094 stays quiet when the duplicate registration sits in a generated file")]
    public Task StaysQuietWhenTheDuplicateRegistrationSitsInAGeneratedFile() =>
        Verify.AnalyzerAsync<UndeclaredHttpClientAnalyzer>(
            [
                ("Shop.Spending/Infrastructure/MailClient/Stubs.cs", Stubs),
                ("Shop.Spending/Infrastructure/MailClient/MailClientHttpClientRegistration.generated.cs", """
                    using Shop.Hosting;

                    namespace Shop.Spending.Infrastructure.MailClient;

                    internal sealed class MailClientHttpClientRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail");
                        }
                    }
                    """),
                ("Shop.Spending/Infrastructure/MailClient/MailRegistration.cs", """
                    using Shop.Hosting;

                    namespace Shop.Spending.Infrastructure.MailClient;

                    internal sealed class MailRegistration
                    {
                        internal void Register(ServiceCollection services)
                        {
                            services.AddHttpClient("mail");
                        }
                    }
                    """),
            ],
            assemblyName: "Shop.Spending");
}
