using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the seven strict enforcement checks: storage access, reader duplicates, custom handler reasons, external clients, sync suppression, reader registration and endpoint drift.</summary>
public sealed class StrictEnforcementChecksTests
{
    /// <summary>A raw storage table literal in application code reports storage-access-foreign.</summary>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact]
    public void RawStorageLiteralReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "Application", "BookCopies", "LoadBook.cs");
        var model = Model(temp.Path, [], (file, """
            namespace Library.Lending.Application.BookCopies;

            public sealed class LoadBook
            {
                public string Sql() => "select * from mt_doc_bookcopy where id = @id";
            }
            """));

        var finding = Assert.Single(Findings(model, "storage-access-foreign"));

        Assert.Equal(file, finding.Path);
        Assert.Contains("mt_doc_", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>The same literal inside a sanctioned Persistence slot, or in a generated file, reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact]
    public void SanctionedPersistenceLiteralPasses()
    {
        using var temp = TestCli.Temp("checks");
        var persistence = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "Persistence", "LoadBook.cs");
        var generated = SourcePath(temp.Path, "src", "Library.Lending", "Application", "BookCopies", "LoadBook.generated.cs");
        const string text = """
            namespace Library.Lending.Application.BookCopies;

            public sealed class LoadBook
            {
                public string Sql() => "select * from mt_doc_bookcopy where id = @id";
            }
            """;
        var model = Model(temp.Path, [], (persistence, text), (generated, text));

        Assert.Empty(Findings(model, "storage-access-foreign"));
    }

    /// <summary>A consumer module port naming an owner module reader reports cross-module-reader-duplicate.</summary>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact]
    public void ConsumerReaderPortReports()
    {
        using var temp = TestCli.Temp("checks");
        var record = ReadModelRecord(temp.Path);
        var file = SourcePath(temp.Path, "src", "Library.Reporting", "Application", "Ports", "IBookCopyReader.cs");
        var model = Model(temp.Path, [record], (file, """
            namespace Library.Reporting.Application.Ports;

            public interface IBookCopyReader
            {
            }
            """));

        var finding = Assert.Single(Findings(model, "cross-module-reader-duplicate"));

        Assert.Equal("read-model/lending.book-copy", finding.Subject);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>The owner module's own keyed reader port reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/persistence#stage-aggregate-writes-through-repositories</proves>
    [Fact]
    public void OwnerReaderPortPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = ReadModelRecord(temp.Path);
        var file = SourcePath(temp.Path, "src", "Library.Lending", "Application", "Ports", "IBookCopyReader.cs");
        var model = Model(temp.Path, [record], (file, """
            namespace Library.Lending.Application.Ports;

            public interface IBookCopyReader
            {
            }
            """));

        Assert.Empty(Findings(model, "cross-module-reader-duplicate"));
    }

    /// <summary>A custom handler without a reason reports custom-handler-unreasoned.</summary>
    /// <proves>litespec/packs/dotnet/application#enforce-handler-budgets-read-boundaries-and-sync-parity</proves>
    [Fact]
    public void MissingCustomHandlerReasonReports()
    {
        using var temp = TestCli.Temp("checks");
        var record = UseCaseRecord(temp.Path, """{"customHandler": true}""");
        var model = Model(temp.Path, [record]);

        var finding = Assert.Single(Findings(model, "custom-handler-unreasoned"));

        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
        Assert.Contains("customHandlerReason", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A custom handler with a reason outside the closed set reports custom-handler-unreasoned.</summary>
    /// <proves>litespec/packs/dotnet/application#enforce-handler-budgets-read-boundaries-and-sync-parity</proves>
    [Fact]
    public void InvalidCustomHandlerReasonReports()
    {
        using var temp = TestCli.Temp("checks");
        var record = UseCaseRecord(temp.Path, """{"customHandler": true, "customHandlerReason": "misc"}""");
        var model = Model(temp.Path, [record]);

        var finding = Assert.Single(Findings(model, "custom-handler-unreasoned"));

        Assert.Contains("misc", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A custom handler with a closed reason, and a use case without the flag, report nothing.</summary>
    /// <proves>litespec/packs/dotnet/application#enforce-handler-budgets-read-boundaries-and-sync-parity</proves>
    [Fact]
    public void ClosedCustomHandlerReasonPasses()
    {
        using var temp = TestCli.Temp("checks");
        var reasoned = UseCaseRecord(temp.Path, """{"customHandler": true, "customHandlerReason": "security-crypto"}""");
        var plain = TestModel.Record(
            "use-case",
            "use-case/lending.return-copy",
            Path.Combine(temp.Path, "records", "return-copy.yaml"),
            """{"summary": "Returns one borrowed copy."}""");
        var model = Model(temp.Path, [reasoned, plain]);

        Assert.Empty(Findings(model, "custom-handler-unreasoned"));
    }

    /// <summary>An HTTP client injected in a module with no declared external system reports external-client-undeclared.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void UndeclaredHttpClientReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "Application", "BookCopies", "FetchBook.cs");
        var model = Model(temp.Path, [], (file, """
            using System.Net.Http;

            namespace Library.Lending.Application.BookCopies;

            public sealed class FetchBook(HttpClient client)
            {
            }
            """));

        var finding = Assert.Single(Findings(model, "external-client-undeclared"));

        Assert.Equal(file, finding.Path);
        Assert.Contains("HttpClient", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>Two registrations of one named HTTP client report the second registration.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void DuplicateNamedClientReports()
    {
        using var temp = TestCli.Temp("checks");
        var first = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "FirstRegistration.cs");
        var second = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "SecondRegistration.cs");
        const string text = """
            using System.Net.Http;

            namespace Library.Lending.Infrastructure;

            public static class Registration
            {
                public static void Add(object services)
                {
                    services.AddHttpClient("weather");
                }
            }
            """;
        var model = Model(temp.Path, [], (first, text), (second, text));

        var finding = Assert.Single(Findings(model, "external-client-undeclared"));

        Assert.Equal(second, finding.Path);
        Assert.Contains("weather", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>An HTTP client inside a declared external system's adapter reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void DeclaredAdapterClientPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = TestModel.Record(
            "external-system",
            "external-system/lending.payment-gateway",
            Path.Combine(temp.Path, "records", "payment-gateway.yaml"),
            """{"summary": "Charges payments through the gateway."}""");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "PaymentGateway", "PaymentGatewayAdapter.cs");
        var model = Model(temp.Path, [record], (file, """
            using System.Net.Http;

            namespace Library.Lending.Infrastructure.PaymentGateway;

            public sealed class PaymentGatewayAdapter(HttpClient client)
            {
            }
            """));

        Assert.Empty(Findings(model, "external-client-undeclared"));
    }

    /// <summary>One named HTTP client registration reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void SingleNamedClientPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "WeatherRegistration.cs");
        var model = Model(temp.Path, [], (file, """
            using System.Net.Http;

            namespace Library.Lending.Infrastructure;

            public static class WeatherRegistration
            {
                public static void Add(object services)
                {
                    services.AddHttpClient("weather");
                }
            }
            """));

        Assert.Empty(Findings(model, "external-client-undeclared"));
    }

    /// <summary>A hand-written non-partial type duplicating a generated type reports sync-suppression-wide.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NonPartialSuppressorReports()
    {
        using var temp = TestCli.Temp("checks");
        var generated = SourcePath(temp.Path, "src", "Library.Lending", "Domain", "Widgets", "Widget.generated.cs");
        var handWritten = SourcePath(temp.Path, "src", "Library.Lending", "Domain", "Widgets", "Widget.cs");
        var model = Model(temp.Path, [], (generated, """
            namespace Library.Lending.Domain.Widgets;

            public sealed class Widget
            {
            }
            """), (handWritten, """
            namespace Library.Lending.Domain.Widgets;

            public class Widget
            {
            }
            """));

        var finding = Assert.Single(Findings(model, "sync-suppression-wide"));

        Assert.Equal(handWritten, finding.Path);
        Assert.Contains("Widget", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>A hand-written partial companion of a generated type reports nothing here.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void PartialCompanionPasses()
    {
        using var temp = TestCli.Temp("checks");
        var generated = SourcePath(temp.Path, "src", "Library.Lending", "Domain", "Widgets", "Widget.generated.cs");
        var companion = SourcePath(temp.Path, "src", "Library.Lending", "Domain", "Widgets", "Widget.cs");
        var model = Model(temp.Path, [], (generated, """
            namespace Library.Lending.Domain.Widgets;

            public sealed class Widget
            {
            }
            """), (companion, """
            namespace Library.Lending.Domain.Widgets;

            public partial class Widget
            {
            }
            """));

        Assert.Empty(Findings(model, "sync-suppression-wide"));
    }

    /// <summary>A hand-written handler for a declared custom handler use case reports nothing.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void CustomHandlerSlotPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = UseCaseRecord(temp.Path, """{"customHandler": true, "customHandlerReason": "complex-projection"}""");
        var generated = SourcePath(temp.Path, "src", "Library.Lending", "Application", "BorrowCopy", "BorrowCopyHandler.generated.cs");
        var handWritten = SourcePath(temp.Path, "src", "Library.Lending", "Application", "BorrowCopy", "BorrowCopyHandler.cs");
        var model = Model(temp.Path, [record], (generated, """
            namespace Library.Lending.Application.BorrowCopy;

            public partial class BorrowCopyHandler
            {
            }
            """), (handWritten, """
            namespace Library.Lending.Application.BorrowCopy;

            public class BorrowCopyHandler
            {
                public void Execute()
                {
                }
            }
            """));

        Assert.Empty(Findings(model, "sync-suppression-wide"));
    }

    /// <summary>A generated keyed reader with no registration in the owner wiring reports reader-registration-missing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void MissingReaderRegistrationReports()
    {
        using var temp = TestCli.Temp("checks");
        var record = ReadModelRecord(temp.Path);
        var reader = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "Readers", "BookCopies", "EfCoreBookCopyReader.generated.cs");
        var wiring = SourcePath(temp.Path, "src", "Library.Lending", "LendingModule.cs");
        var model = Model(temp.Path, [record], (reader, """
            namespace Library.Lending.Infrastructure.Readers.BookCopies;

            internal sealed class EfCoreBookCopyReader
            {
            }
            """), (wiring, """
            namespace Library.Lending;

            public static class LendingModule
            {
                public static void Configure()
                {
                }
            }
            """));

        var finding = Assert.Single(Findings(model, "reader-registration-missing"));

        Assert.Equal(reader, finding.Path);
        Assert.Equal("read-model/lending.book-copy", finding.Subject);
    }

    /// <summary>A generated keyed reader registered through generated module services reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void RegisteredReaderPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = ReadModelRecord(temp.Path);
        var reader = SourcePath(temp.Path, "src", "Library.Lending", "Infrastructure", "Readers", "BookCopies", "EfCoreBookCopyReader.generated.cs");
        var wiring = SourcePath(temp.Path, "src", "Library.Lending", "LendingModule.generated.cs");
        var model = Model(temp.Path, [record], (reader, """
            namespace Library.Lending.Infrastructure.Readers.BookCopies;

            internal sealed class EfCoreBookCopyReader
            {
            }
            """), (wiring, """
            namespace Library.Lending;

            public static class LendingModule
            {
                public static void AddServices()
                {
                    AddGeneratedServices();
                }
            }
            """));

        Assert.Empty(Findings(model, "reader-registration-missing"));
    }

    /// <summary>A keyed read model with no generated reader yet synced reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point</proves>
    [Fact]
    public void UnsyncedReaderPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = ReadModelRecord(temp.Path);
        var model = Model(temp.Path, [record]);

        Assert.Empty(Findings(model, "reader-registration-missing"));
    }

    /// <summary>A hand-written endpoint mapping a verb other than the declared http method reports endpoint-contract-drift.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-host-endpoints-in-hosts</proves>
    [Fact]
    public void EndpointVerbDriftReports()
    {
        using var temp = TestCli.Temp("checks");
        var record = UseCaseRecord(temp.Path, """{"http": {"method": "POST", "route": "/api/copies"}}""");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "WebApi", "BorrowCopyEndpoint.cs");
        var model = Model(temp.Path, [record], (file, """
            namespace Library.Lending.WebApi;

            public static class BorrowCopyEndpoint
            {
                public static void Map(object app)
                {
                    app.MapGet("/api/copies", Handle);
                }

                private static object? Handle() => null;
            }
            """));

        var finding = Assert.Single(Findings(model, "endpoint-contract-drift"));

        Assert.Equal(file, finding.Path);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
    }

    /// <summary>A hand-written endpoint mapping the declared verb reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-host-endpoints-in-hosts</proves>
    [Fact]
    public void MatchingEndpointVerbPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = UseCaseRecord(temp.Path, """{"http": {"method": "POST", "route": "/api/copies"}}""");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "WebApi", "BorrowCopyEndpoint.cs");
        var model = Model(temp.Path, [record], (file, """
            namespace Library.Lending.WebApi;

            public static class BorrowCopyEndpoint
            {
                public static void Map(object app)
                {
                    app.MapPost("/api/copies", Handle);
                }

                private static object? Handle() => null;
            }
            """));

        Assert.Empty(Findings(model, "endpoint-contract-drift"));
    }

    /// <summary>A hand-written endpoint for a use case with no http declaration reports nothing.</summary>
    /// <proves>litespec/packs/dotnet/architecture#keep-host-endpoints-in-hosts</proves>
    [Fact]
    public void UndeclaredEndpointPasses()
    {
        using var temp = TestCli.Temp("checks");
        var record = UseCaseRecord(temp.Path, """{"summary": "Borrows one copy."}""");
        var file = SourcePath(temp.Path, "src", "Library.Lending", "WebApi", "BorrowCopyEndpoint.cs");
        var model = Model(temp.Path, [record], (file, """
            namespace Library.Lending.WebApi;

            public static class BorrowCopyEndpoint
            {
                public static void Map(object app)
                {
                    app.MapGet("/api/copies", Handle);
                }

                private static object? Handle() => null;
            }
            """));

        Assert.Empty(Findings(model, "endpoint-contract-drift"));
    }

    /// <summary>A model holding the records and the parsed source trees under test.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="records">The records the model holds.</param>
    /// <param name="sources">The source files and their text.</param>
    /// <returns>The project model holding the records and trees.</returns>
    static ProjectModel Model(string root, Record[] records, params (string File, string Text)[] sources)
    {
        var model = TestModel.Model(TestModel.Config(root), records);
        var trees = new Dictionary<string, SyntaxTree>(StringComparer.Ordinal);

        foreach (var (file, text) in sources)
        {
            trees[file] = CSharpSyntaxTree.ParseText(text, path: file);
        }

        model.SourceTrees = trees;
        return model;
    }

    /// <summary>The findings one code raises for a model.</summary>
    /// <param name="model">The model to run the checks against.</param>
    /// <param name="code">The finding code to keep.</param>
    /// <returns>The findings with that code.</returns>
    static List<Finding> Findings(ProjectModel model, string code) =>
        StrictEnforcementChecks.Run(model).Where(finding => finding.Code == code).ToList();

    /// <summary>A source file path under the fixture root.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="parts">The folder and file segments under the root.</param>
    /// <returns>The absolute source file path.</returns>
    static string SourcePath(string root, params string[] parts) =>
        Path.Combine([root, .. parts]);

    /// <summary>The keyed book-copy read-model record of the lending module.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The read-model record.</returns>
    static Record ReadModelRecord(string root) => TestModel.Record(
        "read-model",
        "read-model/lending.book-copy",
        Path.Combine(root, "records", "book-copy.yaml"),
        """{"keyedBy": "aggregate/lending.book", "summary": "Copies of one book."}""");

    /// <summary>The borrow-copy use-case record of the lending module with the stated fields.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The use-case record.</returns>
    static Record UseCaseRecord(string root, string json) => TestModel.Record(
        "use-case",
        "use-case/lending.borrow-copy",
        Path.Combine(root, "records", "borrow-copy.yaml"),
        json);
}
