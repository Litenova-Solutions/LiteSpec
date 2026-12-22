using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Marks;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves a translated integration event with its envelope copy helper compiles cleanly, and the comment-only check skips a file whose declarations stand inside #if DEBUG.</summary>
public sealed class ContractEventsWithEnvelopeProbeTests
{
    /// <summary>A translated integration event rendered with its From factory and WithEnvelope copy compiles with zero diagnostics, so no CS8858 record-copy error can return.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void TranslatedIntegrationEventWithEnvelopeCompilesWithZeroDiagnostics()
    {
        var generated = ContractEventsRenderer.RenderDotnet(
            new ContractEventsRenderer.ContractEvent(
                "integration-event/lending.loan-borrowed",
                "LoanBorrowedIntegrationEvent",
                "A copy was lent to a reader, published to other contexts.",
                [
                    new DomainEventsRenderer.DomainEventField("loanId", "string"),
                    new DomainEventsRenderer.DomainEventField("note", "string?"),
                ],
                EventType: "loan.borrowed",
                Source: "/lending/loans",
                Subject: "loans",
                DomainEventType: "LoanBorrowedDomainEvent",
                DomainEventNamespace: "Library.Lending.Domain.Loans.Events",
                TranslatedFields: ["loanId", "note"],
                IsIntegrationEvent: true),
            "Library.Lending.Contracts.Loans.Events");

        Assert.Contains("internal static LoanBorrowedIntegrationEvent From(LoanBorrowedDomainEvent domainEvent)", generated);
        Assert.Contains("internal LoanBorrowedIntegrationEvent WithEnvelope(Guid messageId, DateTimeOffset? occurredAt = null)", generated);
        Assert.Contains("return new LoanBorrowedIntegrationEvent(", generated);

        var stubs = """
            using System;

            namespace LiteBus.Events.Abstractions
            {
                /// <summary>Marker for a contract event.</summary>
                public interface IEvent
                {
                }
            }

            namespace LiteBus.Messaging.Abstractions
            {
                /// <summary>Names the stable contract of a message.</summary>
                [AttributeUsage(AttributeTargets.Class)]
                public sealed class MessageContractAttribute(string name, int version) : Attribute
                {
                    /// <summary>The contract name.</summary>
                    public string Name { get; } = name;

                    /// <summary>The contract version.</summary>
                    public int Version { get; } = version;
                }
            }

            namespace Library.Kernel.Messaging
            {
                /// <summary>Marker for an integration event envelope.</summary>
                public interface IIntegrationEvent
                {
                }
            }

            namespace Library.Lending.Domain.Loans.Events
            {
                /// <summary>The domain event the integration event translates.</summary>
                public sealed class LoanBorrowedDomainEvent
                {
                    /// <summary>The loan the copy was lent for.</summary>
                    public string LoanId { get; init; } = string.Empty;

                    /// <summary>The note carried by the loan.</summary>
                    public string? Note { get; init; }
                }
            }
            """;
        var callSites = """
            using System;

            namespace Library.Lending.Contracts.Loans.Events
            {
                /// <summary>Exercises the translated factory and the envelope copy.</summary>
                internal static class ProbeCallers
                {
                    /// <summary>Translates a domain event and stamps its envelope.</summary>
                    /// <returns>The published name and message identity of the stamped copy.</returns>
                    public static string Create()
                    {
                        var domainEvent = new Library.Lending.Domain.Loans.Events.LoanBorrowedDomainEvent
                        {
                            LoanId = "loan-1",
                            Note = "first",
                        };
                        var copy = LoanBorrowedIntegrationEvent.From(domainEvent).WithEnvelope(Guid.NewGuid());
                        return copy.PublishedName + copy.MessageId;
                    }
                }
            }
            """;
        AssertCompiles("ContractEventsProbe", [stubs, callSites, generated]);
    }

    /// <summary>The comment-only check skips a file whose only declarations stand inside #if DEBUG, parsed without DEBUG, while a plain comment-only husk beside it still reports.</summary>
    /// <proves>litespec/core/layers#implement-only-declared-behavior</proves>
    [Fact]
    public void CommentOnlyCheckSkipsAFileWhoseDeclarationsStandInsideIfDebug()
    {
        using var fixture = MarksFixture.Prepare("clean");
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanDebugOnly.cs", """
            #if DEBUG
            namespace Library.Lending.Domain.Loans;

            public sealed class LoanDebugOnly
            {
            }
            #endif
            """);
        WriteSource(fixture.Path, Path.Combine("Modules", "Library.Lending", "Domain", "Loans"), "LoanPlainDraft.cs", """
            // The loan draft was retired and its type moved to the aggregate root.

            namespace Library.Lending.Domain.Loans;
            """);

        var config = ConsumerConfig.Load(fixture.Path);
        var model = ModelBuilder.Build(config);
        var findings = new List<Finding>();
        UnrecordedCode.RunCommentOnlyChecks(model, findings);

        Assert.DoesNotContain(findings, found =>
            found.Code == "comment-only-file" && found.Path.Contains("LoanDebugOnly.cs", StringComparison.Ordinal));
        Assert.Contains(findings, found =>
            found.Code == "comment-only-file" && found.Path.Contains("LoanPlainDraft.cs", StringComparison.Ordinal));
    }

    /// <summary>Compiles C# sources with nullable reference types and warnings-as-errors, asserting zero diagnostics.</summary>
    /// <param name="assemblyName">The probe assembly name.</param>
    /// <param name="sources">The C# source texts to compile.</param>
    private static void AssertCompiles(string assemblyName, params string[] sources)
    {
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var trees = sources
            .Select(source => CSharpSyntaxTree.ParseText(source, parseOptions, cancellationToken: TestContext.Current.CancellationToken))
            .ToArray();
        var references = new List<MetadataReference>();
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            references,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                generalDiagnosticOption: ReportDiagnostic.Error,
                nullableContextOptions: NullableContextOptions.Enable));

        using var stream = new MemoryStream();
        using var xmlStream = new MemoryStream();
        var emit = compilation.Emit(stream, xmlDocumentationStream: xmlStream, cancellationToken: TestContext.Current.CancellationToken);
        var diagnostics = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success && diagnostics.Count == 0, string.Join("\n", diagnostics));
    }

    /// <summary>Writes one C# source file under the fixture API sources.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="project">The folder under the API sources the file sits in.</param>
    /// <param name="file">The file name.</param>
    /// <param name="text">The source text.</param>
    private static void WriteSource(string root, string project, string file, string text)
    {
        var folder = Path.Combine(root, "apps", "api", "src", project);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, file), text);
    }
}
