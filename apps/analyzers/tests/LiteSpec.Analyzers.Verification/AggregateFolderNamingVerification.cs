using System.Collections.Immutable;
using LiteSpec.Analyzers.Rules.Domain;
using LiteSpec.Analyzers.Rules.Layers.Naming;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Verification;

/// <summary>
///     Verifies <c>LS1040</c> aggregate-to-folder plural naming parity across Domain,
///     Infrastructure/Persistence, Application, ModuleApi, and WebApi, and WebApi placement
///     for module HTTP endpoints.
/// </summary>
public sealed class AggregateFolderNamingVerification
{
    private const string SharedKernelStub = """
        using System;
        using System.Threading;
        using System.Threading.Tasks;

        namespace Storefront.Kernel;

        public interface IEntity { }
        public interface IAggregateRoot : IEntity { }
        public interface IDocumentMap<T> { }
        public interface ITableMap<T> { }
        public interface ICommandHandler<TCommand, TResult>
        {
            Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
        }
        public interface IQueryHandler<TQuery, TResult>
        {
            Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
        }
        public interface IAsyncMessageHandler<TMessage, TResult>
        {
            Task<TResult> HandleAsync(TMessage message, CancellationToken cancellationToken);
        }
        public interface IEndpoint
        {
            void MapEndpoint();
        }
        public abstract class AggregateRoot<TId> : IAggregateRoot where TId : struct
        {
            public TId Id { get; protected set; }
        }
        public readonly record struct BusinessId(Guid Value);
        public readonly record struct BusinessProfileId(Guid Value);
        public readonly record struct JournalEntryId(Guid Value);
        public readonly record struct McpTokenId(Guid Value);
        public readonly record struct BankAccountId(Guid Value);
        public readonly record struct AccountId(Guid Value);
        """;

    /// <summary>Verifies LS1040 flags mismatched Domain aggregate root folders and nested root files.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1040_FlagsDomainAggregateFolderMismatchesAndSubfoldersAsync()
    {
        const string badProfile = """
            using Storefront.Kernel;

            namespace Storefront.Identity.Domain.Businesses;

            internal sealed class BusinessProfile : AggregateRoot<BusinessProfileId> { }
            """;

        const string badEntry = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Entries;

            internal sealed class JournalEntry : AggregateRoot<JournalEntryId> { }
            """;

        const string badNested = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.McpTokens.Core;

            internal sealed class McpToken : AggregateRoot<McpTokenId> { }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (badProfile, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Businesses/BusinessProfile.cs"),
                (badEntry, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Entries/JournalEntry.cs"),
                (badNested, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/McpTokens/Core/McpToken.cs"),
            ],
            new AggregateFolderNamingAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1040" && d.Severity == DiagnosticSeverity.Error)).IsEqualTo(3);
    }

    /// <summary>Verifies LS1040 flags Persistence, Application, and ModuleApi folder mismatches.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1040_FlagsPersistenceApplicationAndModuleApiMismatchesAsync()
    {
        const string domainSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.JournalEntries;

            internal sealed class JournalEntry : AggregateRoot<JournalEntryId> { }
            internal interface IJournalEntryRepository { }
            """;

        const string badMap = """
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain.JournalEntries;

            namespace Storefront.Bookkeeping.Infrastructure.Persistence.Entries;

            internal sealed class JournalEntryDocumentMap : IDocumentMap<JournalEntry> { }
            """;

        const string badRepo = """
            using Storefront.Bookkeeping.Domain.JournalEntries;

            namespace Storefront.Bookkeeping.Infrastructure.Persistence.Entries;

            internal sealed class JournalEntryRepository : IJournalEntryRepository { }
            """;

        const string badAppHandler = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain.JournalEntries;

            namespace Storefront.Bookkeeping.Application.Entries.PostEntry;

            internal sealed class PostEntryCommand { }
            internal sealed class PostEntryCommandResult { }

            internal sealed class PostEntryCommandHandler : ICommandHandler<PostEntryCommand, PostEntryCommandResult>
            {
                private readonly IJournalEntryRepository _entries;
                public PostEntryCommandHandler(IJournalEntryRepository entries) { _entries = entries; }
                public Task<PostEntryCommandResult> HandleAsync(PostEntryCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new PostEntryCommandResult());
            }
            """;

        const string badModuleApiHandler = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.ModuleApi.Entries.ListJournalEntries;

            internal sealed class ListJournalEntriesOperation { }
            internal sealed class ListJournalEntriesOperationResult { }

            internal sealed class ListJournalEntriesOperationHandler : IAsyncMessageHandler<ListJournalEntriesOperation, ListJournalEntriesOperationResult>
            {
                public Task<ListJournalEntriesOperationResult> HandleAsync(ListJournalEntriesOperation message, CancellationToken cancellationToken) =>
                    Task.FromResult(new ListJournalEntriesOperationResult());
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/JournalEntries/JournalEntry.cs"),
                (badMap, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Infrastructure/Persistence/Entries/JournalEntryDocumentMap.cs"),
                (badRepo, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Infrastructure/Persistence/Entries/JournalEntryRepository.cs"),
                (badAppHandler, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Application/Entries/PostEntry/PostEntryCommandHandler.cs"),
                (badModuleApiHandler, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/ModuleApi/Entries/ListJournalEntries/ListJournalEntriesOperationHandler.cs"),
            ],
            new AggregateFolderNamingAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1040")).IsEqualTo(4);
    }

    /// <summary>Verifies LS1040 flags HTTP endpoints outside WebApi/ and endpoints in the wrong WebApi/ folder.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1040_FlagsMisplacedAndWrongFolderHttpEndpointsAsync()
    {
        const string domainSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.JournalEntries;

            internal sealed class JournalEntry : AggregateRoot<JournalEntryId> { }
            """;

        const string mcpTokenRoot = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.McpTokens;

            internal sealed class McpToken : AggregateRoot<McpTokenId> { }
            """;

        const string misplacedEndpoint = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Mcp.Tokens;

            internal sealed class CreateMcpTokenEndpoint : IEndpoint
            {
                public void MapEndpoint() { }
            }
            """;

        const string wrongWebApiFolderEndpoint = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.WebApi.Entries;

            internal sealed class ListJournalEntriesEndpoint : IEndpoint
            {
                public void MapEndpoint() { }
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (domainSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/JournalEntries/JournalEntry.cs"),
                (mcpTokenRoot, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/McpTokens/McpToken.cs"),
                (misplacedEndpoint, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Mcp/Tokens/CreateMcpTokenEndpoint.cs"),
                (wrongWebApiFolderEndpoint, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/WebApi/Entries/ListJournalEntriesEndpoint.cs"),
            ],
            new AggregateFolderNamingAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1040")).IsEqualTo(2);
    }

    /// <summary>Verifies LS1040 reports zero diagnostics for matching plural folders, longest-match words, and exempt folders.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS1040_AllowsMatchingPluralFoldersAndExemptionsAsync()
    {
        const string businessesSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Businesses;

            internal sealed class Business : AggregateRoot<BusinessId> { }
            """;

        const string journalEntriesSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.JournalEntries;

            internal sealed class JournalEntry : AggregateRoot<JournalEntryId> { }
            internal interface IJournalEntryRepository { }
            """;

        const string mcpTokensSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.McpTokens;

            internal sealed class McpToken : AggregateRoot<McpTokenId> { }
            """;

        const string bankAccountsSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.BankAccounts;

            internal sealed class BankAccount : AggregateRoot<BankAccountId> { }
            internal interface IBankAccountRepository { }
            """;

        const string accountsSource = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.Accounts;

            internal sealed class Account : AggregateRoot<AccountId> { }
            """;

        const string goodPersistence = """
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain.JournalEntries;

            namespace Storefront.Bookkeeping.Infrastructure.Persistence.JournalEntries;

            internal sealed class JournalEntryDocumentMap : IDocumentMap<JournalEntry> { }
            internal sealed class JournalEntryRepository : IJournalEntryRepository { }
            """;

        const string goodHandlers = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;
            using Storefront.Bookkeeping.Domain.BankAccounts;

            namespace Storefront.Bookkeeping.Application.BankAccounts.CreateBankAccount;

            internal sealed class CreateBankAccountCommand { }
            internal sealed class CreateBankAccountCommandResult { }

            internal sealed class CreateBankAccountCommandHandler : ICommandHandler<CreateBankAccountCommand, CreateBankAccountCommandResult>
            {
                private readonly IBankAccountRepository _bankAccounts;
                public CreateBankAccountCommandHandler(IBankAccountRepository bankAccounts) { _bankAccounts = bankAccounts; }
                public Task<CreateBankAccountCommandResult> HandleAsync(CreateBankAccountCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new CreateBankAccountCommandResult());
            }
            """;

        const string exemptAndGoodEndpoints = """
            using System.Threading;
            using System.Threading.Tasks;
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Application.Processes.ClosePeriod;

            internal sealed class CloseJournalEntryCommand { }
            internal sealed class CloseJournalEntryCommandResult { }

            internal sealed class CloseJournalEntryCommandHandler : ICommandHandler<CloseJournalEntryCommand, CloseJournalEntryCommandResult>
            {
                public Task<CloseJournalEntryCommandResult> HandleAsync(CloseJournalEntryCommand command, CancellationToken cancellationToken) =>
                    Task.FromResult(new CloseJournalEntryCommandResult());
            }
            """;

        const string goodWebApi = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.WebApi.Reports;

            internal sealed class ListJournalEntriesReportEndpoint : IEndpoint
            {
                public void MapEndpoint() { }
            }
            """;

        const string goodTokenWebApi = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.WebApi.McpTokens;

            internal sealed class CreateMcpTokenEndpoint : IEndpoint
            {
                public void MapEndpoint() { }
            }
            """;

        var diags = await RunAnalyzersAsync(
            [
                (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
                (businessesSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Businesses/Business.cs"),
                (journalEntriesSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/JournalEntries/JournalEntry.cs"),
                (mcpTokensSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/McpTokens/McpToken.cs"),
                (bankAccountsSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/BankAccounts/BankAccount.cs"),
                (accountsSource, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/Accounts/Account.cs"),
                (goodPersistence, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Infrastructure/Persistence/JournalEntries/JournalEntryPersistence.cs"),
                (goodHandlers, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Application/BankAccounts/CreateBankAccount/CreateBankAccountCommandHandler.cs"),
                (exemptAndGoodEndpoints, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Application/Processes/ClosePeriod/CloseJournalEntryCommandHandler.cs"),
                (goodWebApi, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/WebApi/Reports/ListJournalEntriesReportEndpoint.cs"),
                (goodTokenWebApi, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/WebApi/McpTokens/CreateMcpTokenEndpoint.cs"),
            ],
            new AggregateFolderNamingAnalyzer(),
            "Storefront.Bookkeeping").ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1040")).IsEqualTo(0);
    }

    /// <summary>Verifies LS2056 allows REST endpoints for Mcp-named aggregates while flagging MCP tools and misplaced endpoints.</summary>
    /// <returns>A task representing the asynchronous verification.</returns>
    [Test]
    public static async Task LS2056_And_LS1040_AllowMcpTokenRestEndpointAndFlagRealMcpToolsAsync()
    {
        const string mcpTokenRoot = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Domain.McpTokens;

            internal sealed class McpToken : AggregateRoot<McpTokenId> { }
            """;

        const string goodRestEndpoint = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.WebApi.McpTokens.IssueMcpToken;

            internal sealed class IssueMcpTokenEndpoint : IEndpoint
            {
                public void MapEndpoint() { }
            }
            """;

        const string misplacedEndpoint = """
            using Storefront.Kernel;

            namespace Storefront.Bookkeeping.Mcp.Tokens;

            internal sealed class IssueMcpTokenEndpoint : IEndpoint
            {
                public void MapEndpoint() { }
            }
            """;

        const string badMcpTool = """
            namespace Storefront.Bookkeeping.WebApi.Orders;

            internal sealed class OrderMcpTool { }
            """;

        var trees = new (string Source, string Path)[]
        {
            (SharedKernelStub, "/repo/apps/api/Kernel/Storefront.Kernel/Kernel.cs"),
            (mcpTokenRoot, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Domain/McpTokens/McpToken.cs"),
            (goodRestEndpoint, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/WebApi/McpTokens/IssueMcpToken/IssueMcpTokenEndpoint.cs"),
            (misplacedEndpoint, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/Mcp/Tokens/IssueMcpTokenEndpoint.cs"),
            (badMcpTool, "/repo/apps/api/Modules/Bookkeeping/Storefront.Bookkeeping/WebApi/Orders/OrderMcpTool.cs"),
        }.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();

        var compilation = CSharpCompilation.Create(
            "Storefront.Bookkeeping",
            trees,
            MetadataReferences(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var withAnalyzers = compilation.WithAnalyzers([new AggregateFolderNamingAnalyzer(), new McpToolPlacementAnalyzer()]);
        var diags = await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);

        Expect.That(diags.Count(d => d.Id == "LS1040")).IsEqualTo(1);
        Expect.That(diags.Single(d => d.Id == "LS1040").Location.SourceTree?.FilePath).Contains("Mcp/Tokens/IssueMcpTokenEndpoint.cs");

        Expect.That(diags.Count(d => d.Id == "LS2056")).IsEqualTo(1);
        Expect.That(diags.Single(d => d.Id == "LS2056").Location.SourceTree?.FilePath).Contains("WebApi/Orders/OrderMcpTool.cs");
    }

    private static async Task<ImmutableArray<Diagnostic>> RunAnalyzersAsync(
        (string Source, string Path)[] files,
        DiagnosticAnalyzer analyzer,
        string assemblyName)
    {
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Source, path: f.Path)).ToArray();
        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            MetadataReferences(),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
        var withAnalyzers = compilation.WithAnalyzers([analyzer]);
        return await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }

    private static MetadataReference[] MetadataReferences()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        return
        [
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Task).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ImmutableArray).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.Immutable.dll")),
        ];
    }
}
