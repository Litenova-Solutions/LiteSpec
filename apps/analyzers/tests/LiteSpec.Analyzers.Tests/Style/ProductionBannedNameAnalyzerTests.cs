using LiteSpec.Analyzers.Rules.Style;
using LiteSpec.Analyzers.Tests.Support;

namespace LiteSpec.Analyzers.Tests.Style;

/// <summary>Tests for LS3010, production banned vague names.</summary>
public sealed class ProductionBannedNameAnalyzerTests
{
    /// <summary>LS3010 reports a Manager class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Manager class")]
    public Task ReportsAManagerClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseManager|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseManager.cs");

    /// <summary>LS3010 reports a Helper class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Helper class")]
    public Task ReportsAHelperClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public static class {|LS3010:ReceiptHelper|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ReceiptHelper.cs");

    /// <summary>LS3010 reports a clean type in a Helpers folder.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a clean type in a Helpers folder")]
    public Task ReportsACleanTypeInAHelpersFolder() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.Helpers;

            public sealed class {|LS3010:ExpenseSubmissionPolicy|}
            {
            }
            """, path: "Claimwick.Spending/Application/Helpers/ExpenseSubmissionPolicy.cs");

    /// <summary>LS3010 reports a Factory suffix class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Factory suffix class")]
    public Task ReportsAFactorySuffixClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseFactory|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseFactory.cs");

    /// <summary>LS3010 reports a Util suffix class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Util suffix class")]
    public Task ReportsAUtilSuffixClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public static class {|LS3010:ReceiptUtil|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ReceiptUtil.cs");

    /// <summary>LS3010 reports a Utils suffix class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Utils suffix class")]
    public Task ReportsAUtilsSuffixClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public static class {|LS3010:ReceiptUtils|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ReceiptUtils.cs");

    /// <summary>LS3010 reports a Utility suffix class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Utility suffix class")]
    public Task ReportsAUtilitySuffixClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public static class {|LS3010:ReceiptUtility|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ReceiptUtility.cs");

    /// <summary>LS3010 reports a Coordinator interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Coordinator interface")]
    public Task ReportsACoordinatorInterface() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public interface {|LS3010:IExpenseCoordinator|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/IExpenseCoordinator.cs");

    /// <summary>LS3010 reports an Engine record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports an Engine record")]
    public Task ReportsAnEngineRecord() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed record {|LS3010:ExpenseEngine|}(int ExpenseId);
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseEngine.cs");

    /// <summary>LS3010 reports a Shared record.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Shared record")]
    public Task ReportsASharedRecord() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed record {|LS3010:SharedExpense|}(int ExpenseId);
            """, path: "Claimwick.Spending/Application/SubmitExpense/SharedExpense.cs");

    /// <summary>LS3010 reports a Common class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Common class")]
    public Task ReportsACommonClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:CommonExpense|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/CommonExpense.cs");

    /// <summary>LS3010 reports a Misc class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Misc class")]
    public Task ReportsAMiscClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseMisc|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseMisc.cs");

    /// <summary>LS3010 reports a Facade class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Facade class")]
    public Task ReportsAFacadeClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseFacade|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseFacade.cs");

    /// <summary>LS3010 reports a Wrapper class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Wrapper class")]
    public Task ReportsAWrapperClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseWrapper|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseWrapper.cs");

    /// <summary>LS3010 reports a DataService class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a DataService class")]
    public Task ReportsADataServiceClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseDataService|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseDataService.cs");

    /// <summary>LS3010 reports a BaseService class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a BaseService class")]
    public Task ReportsABaseServiceClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseBaseService|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseBaseService.cs");

    /// <summary>LS3010 reports a DataService sequence contained in the middle of a type name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a DataService sequence contained in the middle of a type name")]
    public Task ReportsADataServiceContainedInTheMiddleOfATypeName() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseDataServiceReceipt|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseDataServiceReceipt.cs");

    /// <summary>LS3010 reports a BaseService sequence contained in the middle of a type name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a BaseService sequence contained in the middle of a type name")]
    public Task ReportsABaseServiceContainedInTheMiddleOfATypeName() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseBaseServiceReceipt|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseBaseServiceReceipt.cs");

    /// <summary>LS3010 reports a DataService sequence at the start of a type name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a DataService sequence at the start of a type name")]
    public Task ReportsADataServiceAtTheStartOfATypeName() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:DataServiceExpense|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/DataServiceExpense.cs");

    /// <summary>LS3010 reports a BaseService sequence at the start of a type name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a BaseService sequence at the start of a type name")]
    public Task ReportsABaseServiceAtTheStartOfATypeName() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:BaseServiceExpense|}
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/BaseServiceExpense.cs");

    /// <summary>LS3010 reports a clean type in a folder with a DataService sequence contained in the middle of its name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a clean type in a folder with a DataService sequence contained in the middle of its name")]
    public Task ReportsACleanTypeInAFolderWithADataServiceSequenceContainedMidName() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseSubmissionPolicy|}
            {
            }
            """, path: "Claimwick.Spending/Application/ExpenseDataServiceFolder/ExpenseSubmissionPolicy.cs");

    /// <summary>LS3010 reports a clean type in a folder with a BaseService sequence contained in the middle of its name.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a clean type in a folder with a BaseService sequence contained in the middle of its name")]
    public Task ReportsACleanTypeInAFolderWithABaseServiceSequenceContainedMidName() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public sealed class {|LS3010:ExpenseSubmissionPolicy|}
            {
            }
            """, path: "Claimwick.Spending/Application/ExpenseBaseServiceFolder/ExpenseSubmissionPolicy.cs");

    /// <summary>LS3010 accepts a Policy class.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Policy class")]
    public Task AcceptsAPolicyClass() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Domain.Expenses.Policies;

            public sealed class ExpenseSubmissionPolicy
            {
            }
            """, path: "Claimwick.Spending/Domain/Expenses/Policies/ExpenseSubmissionPolicy.cs");

    /// <summary>LS3010 accepts a Management token that is not Manager.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Management token that is not Manager")]
    public Task AcceptsAManagementToken() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Domain.Expenses.Policies;

            public sealed class ExpenseManagementPolicy
            {
            }
            """, path: "Claimwick.Spending/Domain/Expenses/Policies/ExpenseManagementPolicy.cs");

    /// <summary>LS3010 accepts Factory when it is not the closing suffix.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts Factory when it is not the closing suffix")]
    public Task AcceptsFactoryWhenItIsNotTheClosingSuffix() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Domain.Expenses.Policies;

            public sealed class FactoryReceiptPolicy
            {
            }
            """, path: "Claimwick.Spending/Domain/Expenses/Policies/FactoryReceiptPolicy.cs");

    /// <summary>LS3010 ignores the Kernel assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 ignores the Kernel assembly")]
    public Task IgnoresTheKernelAssembly() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Kernel;

            public sealed class ExpenseManager
            {
            }
            """, assemblyName: "Claimwick.Kernel", path: "Claimwick.Kernel/Domain/ExpenseManager.cs");

    /// <summary>LS3010 ignores a Kernel folder in a module assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 ignores a Kernel folder in a module assembly")]
    public Task IgnoresAKernelFolderInAModuleAssembly() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Kernel.SharedKernel;

            public sealed class ExpenseManager
            {
            }
            """, path: "Claimwick.Kernel/Domain/ExpenseManager.cs");

    /// <summary>LS3010 ignores a test assembly.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 ignores a test assembly")]
    public Task IgnoresATestAssembly() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Tests;

            public sealed class ExpenseManager
            {
            }
            """, assemblyName: "Claimwick.Spending.Tests", path: "Claimwick.Spending.Tests/Application/ExpenseManager.cs");

    /// <summary>LS3010 ignores a generated file.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 ignores a generated file")]
    public Task IgnoresAGeneratedFile() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.Helpers;

            public sealed class ExpenseManager
            {
            }
            """, path: "Claimwick.Spending/Application/Helpers/ExpenseManager.generated.cs");

    /// <summary>LS3010 accepts a Factory suffix type deriving from JsonConverterFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Factory suffix type deriving from JsonConverterFactory")]
    public Task AcceptsAFactoryTypeDerivingFromJsonConverterFactory() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            namespace Claimwick.Spending.Infrastructure.Serialization;

            public sealed class ExpenseJsonConverterFactory : JsonConverterFactory
            {
                public override bool CanConvert(Type typeToConvert) => true;

                public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) => null;
            }
            """, path: "Claimwick.Spending/Infrastructure/Serialization/ExpenseJsonConverterFactory.cs");

    /// <summary>LS3010 accepts a Factory suffix type deriving indirectly from JsonConverterFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Factory suffix type deriving indirectly from JsonConverterFactory")]
    public Task AcceptsAFactoryTypeDerivingIndirectlyFromJsonConverterFactory() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            namespace Claimwick.Spending.Infrastructure.Serialization;

            public abstract class ExpenseConverterFactoryBase : JsonConverterFactory
            {
                public override bool CanConvert(Type typeToConvert) => true;

                public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) => null;
            }

            public sealed class ReceiptConverterFactory : ExpenseConverterFactoryBase
            {
            }
            """, path: "Claimwick.Spending/Infrastructure/Serialization/ReceiptConverterFactory.cs");

    /// <summary>LS3010 accepts a Factory suffix type implementing IHttpClientFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Factory suffix type implementing IHttpClientFactory")]
    public Task AcceptsAFactoryTypeImplementingIHttpClientFactory() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace System.Net.Http
            {
                public interface IHttpClientFactory
                {
                    HttpClient CreateClient(string name);
                }
            }

            namespace Claimwick.Spending.Infrastructure.Http
            {
                using System.Net.Http;

                public sealed class ExpenseHttpClientFactory : IHttpClientFactory
                {
                    public HttpClient CreateClient(string name = "") => new HttpClient();
                }
            }
            """, path: "Claimwick.Spending/Infrastructure/Http/ExpenseHttpClientFactory.cs");

    /// <summary>LS3010 accepts a Factory suffix type implementing IDesignTimeDbContextFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Factory suffix type implementing IDesignTimeDbContextFactory")]
    public Task AcceptsAFactoryTypeImplementingIDesignTimeDbContextFactory() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Microsoft.EntityFrameworkCore.Design
            {
                public interface IDesignTimeDbContextFactory<TContext>
                {
                    TContext CreateDbContext(string[] args);
                }
            }

            namespace Claimwick.Spending.Infrastructure.Persistence
            {
                public sealed class ExpenseDbContextFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<object>
                {
                    public object CreateDbContext(string[] args) => new object();
                }
            }
            """, path: "Claimwick.Spending/Infrastructure/Persistence/ExpenseDbContextFactory.cs");

    /// <summary>LS3010 accepts a Factory suffix type deriving from WebApplicationFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Factory suffix type deriving from WebApplicationFactory")]
    public Task AcceptsAFactoryTypeDerivingFromWebApplicationFactory() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Microsoft.AspNetCore.Mvc.Testing
            {
                public abstract class WebApplicationFactory<TEntryPoint>
                {
                }
            }

            namespace Claimwick.Spending.Infrastructure.Testing
            {
                public sealed class ExpenseWebApplicationFactory : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<object>
                {
                }
            }
            """, path: "Claimwick.Spending/Infrastructure/Testing/ExpenseWebApplicationFactory.cs");

    /// <summary>LS3010 accepts a Factory suffix type implementing ILoggerFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 accepts a Factory suffix type implementing ILoggerFactory")]
    public Task AcceptsAFactoryTypeImplementingILoggerFactory() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Microsoft.Extensions.Logging
            {
                public interface ILoggerFactory
                {
                }
            }

            namespace Claimwick.Spending.Infrastructure.Logging
            {
                public sealed class ExpenseLoggerFactory : Microsoft.Extensions.Logging.ILoggerFactory
                {
                }
            }
            """, path: "Claimwick.Spending/Infrastructure/Logging/ExpenseLoggerFactory.cs");

    /// <summary>LS3010 reports a Factory suffix type implementing a hand-written Factory interface.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Factory suffix type implementing a hand-written Factory interface")]
    public Task ReportsAFactoryTypeImplementingAHandWrittenFactoryInterface() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Claimwick.Spending.Application.SubmitExpense;

            public interface {|LS3010:IExpenseFactory|}
            {
            }

            public sealed class {|LS3010:ExpenseFactory|} : IExpenseFactory
            {
            }
            """, path: "Claimwick.Spending/Application/SubmitExpense/ExpenseFactory.cs");

    /// <summary>LS3010 reports a Factory suffix type deriving from a same-named type outside the framework namespace.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Factory suffix type deriving from a same-named type outside the framework namespace")]
    public Task ReportsAFactoryTypeDerivingFromASameNamedNonFrameworkType() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            namespace Fake.Serialization
            {
                public abstract class {|LS3010:JsonConverterFactory|}
                {
                }
            }

            namespace Claimwick.Spending.Infrastructure.Serialization
            {
                public sealed class {|LS3010:ReceiptConverterFactory|} : Fake.Serialization.JsonConverterFactory
                {
                }
            }
            """, path: "Claimwick.Spending/Infrastructure/Serialization/ReceiptConverterFactory.cs");

    /// <summary>LS3010 reports a Helper token on a type deriving from JsonConverterFactory.</summary>
    /// <returns>A task that completes when the assertion finishes.</returns>
    /// <proves>litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason</proves>
    [Fact(DisplayName = "LS3010 reports a Helper token on a type deriving from JsonConverterFactory")]
    public Task ReportsAHelperTokenOnAJsonConverterFactoryType() =>
        Verify.AnalyzerAsync<ProductionBannedNameAnalyzer>("""
            using System;
            using System.Text.Json;
            using System.Text.Json.Serialization;

            namespace Claimwick.Spending.Infrastructure.Serialization;

            public sealed class {|LS3010:ExpenseHelperFactory|} : JsonConverterFactory
            {
                public override bool CanConvert(Type typeToConvert) => true;

                public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options) => null;
            }
            """, path: "Claimwick.Spending/Infrastructure/Serialization/ExpenseHelperFactory.cs");
}
