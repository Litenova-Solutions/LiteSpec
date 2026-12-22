using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Domain;

/// <summary>Tests for LS1001, outer-layer references in Domain.</summary>
public sealed class DomainOuterLayerAnalyzerTests
{
    /// <summary>LS1001 reports a using directive that imports an outer-layer namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a using directive that imports an outer-layer namespace")]
    public Task ReportsAUsingOfAnOuterLayerNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    using {|LS1001:Microsoft.Extensions.Logging|};

                    namespace Shop.Orders;

                    public sealed class Order
                    {
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Microsoft.Extensions.Logging
                    {
                        public interface ILogger
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 reports a base type from an outer-layer namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a base type from an outer-layer namespace")]
    public Task ReportsABaseTypeFromAnOuterLayerNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    namespace Shop.Orders;

                    public sealed class Order : Microsoft.EntityFrameworkCore.{|LS1001:DbContext|}
                    {
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Microsoft.EntityFrameworkCore
                    {
                        public class DbContext
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 reports an attribute from an outer-layer namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports an attribute from an outer-layer namespace")]
    public Task ReportsAnAttributeFromAnOuterLayerNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class Order
            {
                [System.Text.Json.Serialization.{|LS1001:JsonPropertyName|}("id")]
                public string Id { get; }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports a generic argument and a nested outer-layer namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a generic argument and a nested outer-layer namespace")]
    public Task ReportsAGenericArgumentAndANestedNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    using System.Collections.Generic;

                    namespace Shop.Orders;

                    public sealed class OrderLog
                    {
                        public List<Microsoft.Extensions.Logging.{|LS1001:ILogger|}> Loggers { get; } = new();

                        public Microsoft.Extensions.Logging.Abstractions.{|LS1001:NullLogger|}? Logger { get; set; }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Microsoft.Extensions.Logging
                    {
                        public interface ILogger
                        {
                        }
                    }

                    namespace Microsoft.Extensions.Logging.Abstractions
                    {
                        public sealed class NullLogger
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 reports a global using of an outer-layer namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a global using of an outer-layer namespace")]
    public Task ReportsAGlobalUsingOfAnOuterLayerNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    global using {|LS1001:Marten|};

                    namespace Shop.Orders;

                    public sealed class Order
                    {
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Marten
                    {
                        public interface IDocumentStore
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 accepts base class library and project types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts base class library and project types")]
    public Task AcceptsBaseClassLibraryAndProjectTypes() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class Order
            {
                public List<string> Tags { get; } = new();

                public DateTime PlacedAt { get; init; }
            }

            public interface IOrderRepository
            {
                Task<int> CountAsync(CancellationToken cancellationToken);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports a namespace that only shares a prefix with an allowed namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a namespace that only shares a prefix with an allowed namespace")]
    public Task ReportsANamespaceThatOnlySharesAPrefixWithAnAllowedNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Track(System.Collections.Concurrent.{|LS1001:ConcurrentDictionary|}<string, string> entries)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports a parameter and a member access on an outer-layer type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a parameter and a member access on an outer-layer type")]
    public Task ReportsAParameterAndAMemberAccess() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public void Save(Marten.{|LS1001:IDocumentSession|} session)
                        {
                            session.{|LS1001:Store|}(new object());
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Marten
                    {
                        public interface IDocumentSession
                        {
                            void Store(object entity);
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 reports object creation and typeof of an outer-layer type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports object creation and typeof of an outer-layer type")]
    public Task ReportsObjectCreationAndTypeof() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public string Describe()
                        {
                            var factory = new Microsoft.Extensions.Logging.{|LS1001:LoggerFactory|}();
                            return factory.ToString() + typeof(Microsoft.Extensions.Logging.{|LS1001:LoggerFactory|}).FullName;
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Microsoft.Extensions.Logging
                    {
                        public sealed class LoggerFactory
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 reports a using static and an unqualified member call.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a using static and an unqualified member call")]
    public Task ReportsAUsingStaticAndAnUnqualifiedCall() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using static {|LS1001:System.Text.Json.JsonSerializer|};

            namespace Shop.Orders;

            public sealed class OrderService
            {
                public string Describe(object value)
                {
                    return {|LS1001:Serialize|}(value);
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 ignores outer-layer types outside Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 ignores outer-layer types outside Domain")]
    public Task IgnoresOuterLayerTypesOutsideDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.WebApi/WebApi/OrderService.cs", """
                    using Microsoft.Extensions.Logging;

                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public void Record(ILogger logger)
                        {
                        }
                    }
                    """),
                ("Shop.WebApi/WebApi/Stubs.cs", """
                    namespace Microsoft.Extensions.Logging
                    {
                        public interface ILogger
                        {
                        }
                    }
                    """),
            ], assemblyName: "Shop.WebApi");


    /// <summary>LS1001 reports a Domain file naming an Application type.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a Domain file naming an Application type")]
    public Task ReportsADomainFileNamingAnApplicationType() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Domain/Team/Team.cs", """
                    using Claimwick.Organizations.Application.CreateTeam;

                    namespace Claimwick.Organizations.Domain.Team;

                    internal sealed class Team
                    {
                        internal Team Rename({|LS1001:CreateTeamCommand|} command) => this;
                    }
                    """),
                ("Claimwick.Modules/Organizations/Application/CreateTeam/CreateTeamCommand.cs", """
                    namespace Claimwick.Organizations.Application.CreateTeam;

                    internal sealed class CreateTeamCommand
                    {
                    }
                    """),
            ], assemblyName: "Claimwick.Modules");

    /// <summary>LS1001 reports a Domain file naming Infrastructure and WebApi types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a Domain file naming Infrastructure and WebApi types")]
    public Task ReportsADomainFileNamingInfrastructureAndWebApiTypes() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Domain/Team/Team.cs", """
                    using Claimwick.Organizations.Infrastructure.Persistence;
                    using Claimwick.Organizations.WebApi.CreateTeam;

                    namespace Claimwick.Organizations.Domain.Team;

                    internal sealed class Team
                    {
                        internal void Link({|LS1001:TeamStore|} store, {|LS1001:CreateTeamEndpoint|} endpoint)
                        {
                        }
                    }
                    """),
                ("Claimwick.Modules/Organizations/Infrastructure/Persistence/TeamStore.cs", """
                    namespace Claimwick.Organizations.Infrastructure.Persistence;

                    internal sealed class TeamStore
                    {
                    }
                    """),
                ("Claimwick.Modules/Organizations/WebApi/CreateTeam/CreateTeamEndpoint.cs", """
                    namespace Claimwick.Organizations.WebApi.CreateTeam;

                    internal sealed class CreateTeamEndpoint
                    {
                    }
                    """),
            ], assemblyName: "Claimwick.Modules");

    /// <summary>LS1001 reports a Domain file naming a port.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a Domain file naming a port")]
    public Task ReportsADomainFileNamingAPort() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Spending/Domain/Expenses/Expense.cs", """
                    using Claimwick.Spending.Ports.ReceiptPdf;

                    namespace Claimwick.Spending.Domain.Expenses;

                    internal sealed class Expense
                    {
                        internal void Print({|LS1001:IReceiptPdf|} pdf)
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
            ], assemblyName: "Claimwick.Spending");

    /// <summary>LS1001 accepts a typed identifier from another module's Contracts and reports a port there.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a typed identifier from Contracts and reports a port there")]
    public Task AcceptsAContractsIdentifierAndReportsAContractsPort() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Modules/Billing/Domain/Invoice/Invoice.cs", """
                    namespace Claimwick.Billing.Domain.Invoice;

                    internal sealed class Invoice
                    {
                        internal Invoice Bill(Claimwick.Organizations.Contracts.Identifiers.OrganizerId organizer, Claimwick.Organizations.Contracts.Ports.{|LS1001:IOrganizerReader|} reader) => this;
                    }
                    """),
                ("Claimwick.Modules/Organizations/Contracts/Identifiers/OrganizerId.cs", """
                    namespace Claimwick.Organizations.Contracts.Identifiers;

                    internal readonly record struct OrganizerId(System.Guid Value);
                    """),
                ("Claimwick.Modules/Organizations/Contracts/Ports/IOrganizerReader.cs", """
                    namespace Claimwick.Organizations.Contracts.Ports;

                    internal interface IOrganizerReader
                    {
                    }
                    """),
            ], assemblyName: "Claimwick.Modules");

    /// <summary>LS1001 accepts a rule refusal another module publishes in its Contracts.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a rule refusal from Contracts")]
    public Task AcceptsAContractsRuleRefusal() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Modules/Billing/Domain/Invoice/Invoice.cs", """
                    namespace Claimwick.Billing.Domain.Invoice;

                    internal sealed class Invoice
                    {
                        internal static void Refuse() => throw new Claimwick.Organizations.Contracts.Exceptions.OrganizerUnknownException();
                    }
                    """),
                ("Claimwick.Modules/Organizations/Contracts/Exceptions/OrganizerUnknownException.cs", """
                    namespace Claimwick.Organizations.Contracts.Exceptions;

                    internal sealed class OrganizerUnknownException : System.Exception
                    {
                    }
                    """),
            ], assemblyName: "Claimwick.Modules");

    /// <summary>LS1001 accepts a Domain file naming only Domain types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a Domain file naming only Domain types")]
    public Task AcceptsADomainFileNamingOnlyDomainTypes() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Modules/Organizations/Domain/Team/Team.cs", """
                    namespace Claimwick.Organizations.Domain.Team;

                    internal sealed class Team
                    {
                        internal Team Rename(TeamName name) => this;
                    }
                    """),
                ("Claimwick.Modules/Organizations/Domain/Team/TeamName.cs", """
                    namespace Claimwick.Organizations.Domain.Team;

                    internal sealed record TeamName(string Value);
                    """),
            ], assemblyName: "Claimwick.Modules");

    /// <summary>LS1001 reports composition, logging and options in a rulebook model: a model references only the base class library and the Kernel.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact(DisplayName = "LS1001 reports composition, logging and options in a rulebook model")]
    public Task ReportsCompositionLoggingAndOptionsInARulebookModel() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("src/Rulebooks/Claimwick.Travel/TravelComposition.cs", """
                    using {|LS1001:Microsoft.Extensions.DependencyInjection|};
                    using {|LS1001:Microsoft.Extensions.Logging|};
                    using {|LS1001:Microsoft.Extensions.Options|};

                    namespace Claimwick.Travel;

                    public sealed class TravelComposition
                    {
                        public void Add({|LS1001:IServiceCollection|} services, {|LS1001:ILogger|}<TravelRegistry> logger, {|LS1001:IOptions|}<TravelSettings> settings)
                        {
                        }
                    }
                    """),
                ("src/Rulebooks/Claimwick.Travel/TravelRegistry.cs", """
                    namespace Claimwick.Travel;

                    public sealed class TravelRegistry
                    {
                    }
                    """),
                ("src/Rulebooks/Claimwick.Travel/TravelSettings.cs", """
                    namespace Claimwick.Travel;

                    public sealed class TravelSettings
                    {
                    }
                    """),
                ("src/Rulebooks/Claimwick.Travel/Stubs.cs", """
                    namespace Microsoft.Extensions.DependencyInjection
                    {
                        public interface IServiceCollection
                        {
                        }
                    }

                    namespace Microsoft.Extensions.Logging
                    {
                        public interface ILogger<T>
                        {
                        }
                    }

                    namespace Microsoft.Extensions.Options
                    {
                        public interface IOptions<T>
                        {
                            T Value { get; }
                        }
                    }
                    """),
            ], assemblyName: "Claimwick.Travel");

    /// <summary>LS1001 accepts a rulebook model file naming only base class library types.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a rulebook model file naming only base class library types")]
    public Task AcceptsARulebookModelFileNamingOnlyBaseClassLibraryTypes() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System;
            using System.Collections.Generic;

            namespace Claimwick.Travel;

            public sealed class TravelRates
            {
                public List<string> Codes { get; } = new();

                public DateTime From { get; init; }
            }
            """, path: "src/Rulebooks/Claimwick.Travel/TravelRates.cs", assemblyName: "Claimwick.Travel");

    /// <summary>LS1001 accepts a Domain file naming a rulebook model type: Domain reads the model directly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact(DisplayName = "LS1001 accepts a Domain file naming a rulebook model type")]
    public Task AcceptsADomainFileNamingARulebookModelType() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Claimwick.Modules/Billing/Domain/Invoice/Invoice.cs", """
                    using Claimwick.Travel;

                    namespace Claimwick.Billing.Domain.Invoice;

                    internal sealed class Invoice
                    {
                        internal Invoice Bill(ITravelRules rules) => this;
                    }
                    """),
                ("src/Rulebooks/Claimwick.Travel/ITravelRules.cs", """
                    namespace Claimwick.Travel;

                    public interface ITravelRules
                    {
                    }
                    """),
            ], assemblyName: "Claimwick.Modules");

    /// <summary>LS1001 reports any other outer-layer reference in a rulebook model.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact(DisplayName = "LS1001 reports any other outer-layer reference in a rulebook model")]
    public Task ReportsAnyOtherOuterLayerReferenceInARulebookModel() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("src/Rulebooks/Claimwick.Travel/TravelStore.cs", """
                    using {|LS1001:Microsoft.EntityFrameworkCore|};

                    namespace Claimwick.Travel;

                    public sealed class TravelStore : {|LS1001:DbContext|}
                    {
                    }
                    """),
                ("src/Rulebooks/Claimwick.Travel/Stubs.cs", """
                    namespace Microsoft.EntityFrameworkCore
                    {
                        public class DbContext
                        {
                        }
                    }
                    """),
            ], assemblyName: "Claimwick.Travel");

    /// <summary>LS1001 reports System.IO in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports System.IO in Domain")]
    public Task ReportsSystemIOInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using {|LS1001:System.IO|};

            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Open(System.IO.{|LS1001:FileInfo|} file)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports System.Net.Http and System.Net.Sockets in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports System.Net.Http and System.Net.Sockets in Domain")]
    public Task ReportsSystemNetHttpAndSocketsInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Send(System.Net.Http.{|LS1001:HttpClient|} client, System.Net.Sockets.{|LS1001:Socket|} socket)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports System.Diagnostics.Process in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports System.Diagnostics.Process in Domain")]
    public Task ReportsSystemDiagnosticsProcessInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Run(System.Diagnostics.{|LS1001:Process|} process)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports System.Reflection in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports System.Reflection in Domain")]
    public Task ReportsSystemReflectionInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Inspect(System.Reflection.{|LS1001:Assembly|} assembly)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports an external package namespace in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports an external package namespace in Domain")]
    public Task ReportsAnExternalPackageNamespaceInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    using {|LS1001:Acme.Widgets|};

                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public void Fit({|LS1001:Widget|} widget)
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Acme.Widgets
                    {
                        public sealed class Widget
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 accepts a Kernel type from a Kernel assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a Kernel type from a Kernel assembly")]
    public Task AcceptsAKernelTypeFromAKernelAssembly() =>
        Verify.AnalyzerWithMetadataAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Order.cs", """
                    using Shop.Kernel;

                    namespace Shop.Orders.Domain;

                    public sealed class Order
                    {
                        public Order Price(Money money) => this;
                    }
                    """),
            ],
            [
                new Verify.ReferencedAssembly(
                    "Shop.Kernel",
                    [
                        ("Shop.Kernel/Money.cs", """
                            namespace Shop.Kernel;

                            public sealed class Money
                            {
                                public decimal Amount { get; init; }
                            }
                            """),
                    ]),
            ],
            assemblyName: "Shop.Spending");

    /// <summary>LS1001 accepts a generated LiteSpec mark attribute in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a generated LiteSpec mark attribute in Domain")]
    public Task AcceptsAGeneratedLiteSpecMarkAttributeInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    using LiteSpec;

                    namespace Shop.Orders;

                    [LiteSpecMark]
                    public sealed class Order
                    {
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace LiteSpec
                    {
                        public sealed class LiteSpecMarkAttribute : System.Attribute
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 accepts every allowed base class library namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts every allowed base class library namespace")]
    public Task AcceptsEveryAllowedBaseClassLibraryNamespace() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Collections.ObjectModel;
            using System.ComponentModel;
            using System.Diagnostics.CodeAnalysis;
            using System.Globalization;
            using System.Linq;
            using System.Numerics;
            using System.Runtime.CompilerServices;
            using System.Text;
            using System.Text.RegularExpressions;
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders.Domain;

            public sealed class Order
            {
                public ImmutableList<string> Tags { get; } = ImmutableList<string>.Empty;

                public Collection<string> Notes { get; } = new();

                public ArrayList History { get; } = new();

                public StringBuilder Draft { get; } = new();

                public Regex Pattern { get; } = new("x");

                public BigInteger Total { get; init; }

                public INotifyPropertyChanged? Changed { get; init; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public DateTime PlacedAt(System.Globalization.CultureInfo culture, CancellationToken cancellationToken, [NotNull] string name)
                {
                    _ = Tags.Where(tag => tag.Length > 0).ToList();
                    return DateTime.Now;
                }
            }

            public interface IOrderRepository
            {
                Task<int> CountAsync(CancellationToken cancellationToken);

                ValueTask<string> NameAsync();
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports System.Threading.Thread in Domain: System.Threading allows CancellationToken only.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports System.Threading.Thread in Domain")]
    public Task ReportsAThreadInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System.Threading;

            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Run({|LS1001:Thread|} thread)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports System.Threading.Tasks.Parallel in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports System.Threading.Tasks.Parallel in Domain")]
    public Task ReportsParallelInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Run()
                {
                    Parallel.{|LS1001:For|}(0, 1, index => { });
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports Task in Domain outside a repository interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports Task outside a repository interface in Domain")]
    public Task ReportsTaskOutsideARepositoryInterfaceInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public abstract class OrderService
            {
                public abstract {|LS1001:Task|}<int> CountAsync(CancellationToken cancellationToken);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 accepts Task, Task of T, ValueTask and ValueTask of T on a repository interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts task types on a repository interface")]
    public Task AcceptsTaskTypesOnARepositoryInterface() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System.Threading;
            using System.Threading.Tasks;

            namespace Shop.Orders;

            public interface IOrderRepository
            {
                Task SaveAsync(CancellationToken cancellationToken);

                Task<int> CountAsync(CancellationToken cancellationToken);

                ValueTask<string> NameAsync();

                ValueTask<int> TotalAsync(CancellationToken cancellationToken);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports an external Kernel namespace in Domain, even though it holds a Kernel segment.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports an external Kernel namespace in Domain")]
    public Task ReportsAnExternalKernelNamespaceInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    using {|LS1001:Acme.Kernel.Widgets|};

                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public void Fit({|LS1001:Widget|} widget)
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Acme.Kernel.Widgets
                    {
                        public sealed class Widget
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 reports an external Domain namespace and a same-root namespace outside Domain, Kernel and Contracts in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports an external Domain namespace and a same-root unrelated namespace in Domain")]
    public Task ReportsAnExternalDomainNamespaceAndASameRootUnrelatedNamespaceInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    using {|LS1001:Acme.Domain.Widget|};
                    using {|LS1001:Shop.Unrelated|};

                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public void Fit({|LS1001:Widget|} widget, {|LS1001:Gadget|} gadget)
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace Acme.Domain.Widget
                    {
                        public sealed class Widget
                        {
                        }
                    }

                    namespace Shop.Unrelated
                    {
                        public sealed class Gadget
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 accepts System.Buffers and System.Buffers.Text types in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts System.Buffers and System.Buffers.Text types in Domain")]
    public Task AcceptsSystemBuffersTypesInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System;
            using System.Buffers;
            using System.Buffers.Text;

            namespace Shop.Orders;

            public sealed class OrderCode
            {
                public OperationStatus Encode(ReadOnlySpan<byte> source, Span<byte> destination) =>
                    Base64Url.EncodeToUtf8(source, destination, out _, out _);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 accepts sub-namespaces inside the same rulebook model project.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/core/rulebooks#read-each-rulebook-through-its-model</proves>
    [Fact(DisplayName = "LS1001 accepts sub-namespaces inside a rulebook model project")]
    public Task AcceptsSubNamespacesInsideRulebookModelProject() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("src/Rulebooks/Shop.Travel/Vat/VatRate.cs", """
                    namespace Shop.Travel.Vat;

                    public readonly record struct VatRate(decimal Percent);
                    """),
                ("src/Rulebooks/Shop.Travel/TravelData.cs", """
                    using Shop.Travel.Vat;

                    namespace Shop.Travel;

                    public sealed class TravelData
                    {
                        public VatRate Standard { get; } = new(0.21m);
                    }
                    """),
            ],
            assemblyName: "Shop.Travel");

    /// <summary>LS1001 accepts deterministic hash types from System.Security.Cryptography in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts deterministic SHA256 hashing in Domain")]
    public Task AcceptsDeterministicSha256InDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System;
            using System.Security.Cryptography;

            namespace Shop.Orders;

            public sealed class OrderDigest
            {
                public byte[] Compute(ReadOnlySpan<byte> source) => SHA256.HashData(source);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports impure System.Security.Cryptography and System.Text.Json types in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports impure System.Security.Cryptography and System.Text.Json types in Domain")]
    public Task ReportsCryptographyAndTextJsonTypesInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class OrderService
            {
                public void Track(System.Security.Cryptography.{|LS1001:RandomNumberGenerator|} rng, System.Text.Json.{|LS1001:JsonDocument|} document)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 accepts System.Diagnostics.UnreachableException and debugger attributes, and reports Stopwatch in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts UnreachableException and reports Stopwatch in Domain")]
    public Task AcceptsUnreachableExceptionAndReportsStopwatchInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            using System.Diagnostics;

            namespace Shop.Orders;

            [DebuggerDisplay("{State}")]
            public sealed class Order
            {
                public string State { get; } = "open";

                public int Describe(int code) => code switch
                {
                    1 => 1,
                    _ => throw new UnreachableException("Unexpected state."),
                };

                public void Time({|LS1001:Stopwatch|} watch)
                {
                }
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 accepts reading Type.Name on a System.Type receiver and still reports System.Reflection members.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts Type.Name and still reports System.Reflection members")]
    public Task AcceptsTypeNameAndReportsReflectionMembersInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>("""
            namespace Shop.Orders;

            public sealed class Order
            {
                public string StateName(object state) => state.GetType().Name + typeof(Order).Name;

                public object[] Attributes() => typeof(Order).{|LS1001:GetCustomAttributes|}(false);
            }
            """, path: "Shop.Spending/Domain/Source.cs");

    /// <summary>LS1001 reports a namespace nested under System.Buffers.Text in Domain.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a namespace nested under System.Buffers.Text in Domain")]
    public Task ReportsANamespaceNestedUnderSystemBuffersTextInDomain() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Shop.Spending/Domain/Source.cs", """
                    namespace Shop.Orders;

                    public sealed class OrderService
                    {
                        public void Track(System.Buffers.Text.Extra.{|LS1001:BufferEncoder|} encoder)
                        {
                        }
                    }
                    """),
                ("Shop.Spending/Domain/Stubs.cs", """
                    namespace System.Buffers.Text.Extra
                    {
                        public sealed class BufferEncoder
                        {
                        }
                    }
                    """),
            ]);

    /// <summary>LS1001 accepts a Domain exception naming a generated refusal-code catalog in Application/Refusals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a Domain exception naming a generated refusal-code catalog")]
    public Task AcceptsADomainExceptionNamingAGeneratedRefusalCodeCatalog() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Library.Modules/Lending/Domain/Loans/LoanNotAvailableException.cs", """
                    using Library.Lending.Application.Refusals;
                    using System;

                    namespace Library.Lending.Domain.Loans;

                    internal sealed class LoanNotAvailableException : Exception
                    {
                        internal string Code => LendingRefusalCodes.CopyNotAvailable;
                    }
                    """),
                ("Library.Modules/Lending/Application/Refusals/LendingRefusalCodes.generated.cs", """
                    namespace Library.Lending.Application.Refusals;

                    internal static class LendingRefusalCodes
                    {
                        internal const string CopyNotAvailable = "copy-not-available";
                    }
                    """),
            ], assemblyName: "Library.Modules");

    /// <summary>LS1001 accepts a Domain exception naming a refusal-code catalog file without the generated suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a Domain exception naming a refusal-code catalog file")]
    public Task AcceptsADomainExceptionNamingARefusalCodeCatalogFile() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Library.Modules/Lending/Domain/Loans/LoanNotAvailableException.cs", """
                    using Library.Lending.Application.Refusals;
                    using System;

                    namespace Library.Lending.Domain.Loans;

                    internal sealed class LoanNotAvailableException : Exception
                    {
                        internal string Code => LendingRefusalCodes.CopyNotAvailable;
                    }
                    """),
                ("Library.Modules/Lending/Application/Refusals/LendingRefusalCodes.cs", """
                    namespace Library.Lending.Application.Refusals;

                    internal static class LendingRefusalCodes
                    {
                        internal const string CopyNotAvailable = "copy-not-available";
                    }
                    """),
            ], assemblyName: "Library.Modules");

    /// <summary>LS1001 reports a Domain file naming a catalog-named type outside Application/Refusals.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 reports a Domain file naming a catalog-named type outside Application/Refusals")]
    public Task ReportsADomainFileNamingACatalogNamedTypeOutsideApplicationRefusals() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Library.Modules/Lending/Domain/Loans/LoanNotAvailableException.cs", """
                    using Library.Lending.Application.Loans;
                    using System;

                    namespace Library.Lending.Domain.Loans;

                    internal sealed class LoanNotAvailableException : Exception
                    {
                        internal string Code => LendingRefusalCodes.{|LS1001:CopyNotAvailable|};
                    }
                    """),
                ("Library.Modules/Lending/Application/Loans/LendingRefusalCodes.cs", """
                    namespace Library.Lending.Application.Loans;

                    internal static class LendingRefusalCodes
                    {
                        internal const string CopyNotAvailable = "copy-not-available";
                    }
                    """),
            ], assemblyName: "Library.Modules");

    /// <summary>LS1001 accepts a Domain type naming a generated permission constant catalog in Application/Security.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns</proves>
    [Fact(DisplayName = "LS1001 accepts a Domain type naming a generated permission catalog in Application/Security")]
    public Task AcceptsADomainTypeNamingAGeneratedPermissionCatalog() =>
        Verify.AnalyzerAsync<DomainOuterLayerAnalyzer>(
            [
                ("Library.Modules/Lending/Domain/Roles/Role.cs", """
                    namespace Library.Lending.Domain.Roles;

                    internal sealed class Role
                    {
                        internal static bool IsReserved(string permission) => permission == Library.Lending.LendingPermissions.ManageAccess;
                    }
                    """),
                ("Library.Modules/Lending/Application/Security/LendingPermissions.generated.cs", """
                    namespace Library.Lending;

                    public static class LendingPermissions
                    {
                        public const string ManageAccess = "lending.manage-access";
                    }
                    """),
            ], assemblyName: "Library.Modules");
}
