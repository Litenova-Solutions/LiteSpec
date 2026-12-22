using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves domain exception shells render required parameters as non-nullable init-only properties with no parameterless constructor, render optional parameters as nullable types whose parameterless constructor needs no initialization, and render domain events with nullable types for fields marked optional.</summary>
public sealed class DomainEventsAndExceptionsNullabilityTests
{
    /// <summary>A required string parameter stays non-nullable as an init-only property and a required Guid parameter renders the same way, with no parameterless constructor and no initialization of either property.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void RequiredParametersRenderInitPropertiesWithoutParameterlessConstructor()
    {
        var shell = new DomainExceptionsRenderer.DomainExceptionShell(
            "rule/loan.import-refused",
            "lending.import-refused",
            "The loan {loanId} imported on {importedOn} was refused.",
            "LoanImportRefusedDomainException",
            Parameters:
            [
                new DomainExceptionsRenderer.ExceptionParameter("loanId", "Guid", "The loan identifier."),
                new DomainExceptionsRenderer.ExceptionParameter("importedOn", "string", "When the loan was imported."),
            ]);

        var text = DomainExceptionsRenderer.RenderDotnet(shell, "Library.Lending.Domain.Loans.Exceptions");

        Assert.Contains("public LoanImportRefusedDomainException(Guid loanId, string importedOn)", text);
        Assert.Contains("public Guid LoanId { get; init; }", text);
        Assert.Contains("public string ImportedOn { get; init; }", text);
        Assert.DoesNotContain("public LoanImportRefusedDomainException()", text, StringComparison.Ordinal);
        Assert.DoesNotContain("string.Empty", text, StringComparison.Ordinal);
        Assert.DoesNotContain("default!", text, StringComparison.Ordinal);
    }

    /// <summary>Optional string and Guid parameters render nullable parameter and property types, carry the System using their types need, and need no parameterless initialization.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void OptionalParametersRenderNullableTypesAndNeedNoParameterlessInitialization()
    {
        var shell = new DomainExceptionsRenderer.DomainExceptionShell(
            "rule/loan.import-refused",
            "lending.import-refused",
            "The loan imported on {importedOn} was refused for {reviewerId}.",
            "LoanImportRefusedDomainException",
            Parameters:
            [
                new DomainExceptionsRenderer.ExceptionParameter("importedOn", "string?", "When the loan was imported."),
                new DomainExceptionsRenderer.ExceptionParameter("reviewerId", "Guid?", "The optional reviewer identifier."),
            ]);

        var text = DomainExceptionsRenderer.RenderDotnet(shell, "Library.Lending.Domain.Loans.Exceptions");

        Assert.Contains("using System;", text);
        Assert.Contains("public LoanImportRefusedDomainException(string? importedOn, Guid? reviewerId)", text);
        Assert.Contains("public LoanImportRefusedDomainException()", text);
        Assert.Contains("public string? ImportedOn { get; init; }", text);
        Assert.Contains("public Guid? ReviewerId { get; init; }", text);
        Assert.DoesNotContain("string.Empty", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Array.Empty", text, StringComparison.Ordinal);
        Assert.DoesNotContain("default!", text, StringComparison.Ordinal);
    }

    /// <summary>A required byte array parameter stays non-nullable as an init-only property, with no parameterless constructor, no empty-array initialization, and no System using.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void RequiredByteArrayParameterRendersInitPropertyWithoutParameterlessConstructor()
    {
        var shell = new DomainExceptionsRenderer.DomainExceptionShell(
            "rule/loan.import-refused",
            "lending.import-refused",
            "The loan with receipt {receiptBytes} was refused.",
            "LoanImportRefusedDomainException",
            Parameters:
            [
                new DomainExceptionsRenderer.ExceptionParameter("receiptBytes", "byte[]", "The receipt bytes."),
            ]);

        var text = DomainExceptionsRenderer.RenderDotnet(shell, "Library.Lending.Domain.Loans.Exceptions");

        Assert.DoesNotContain("using System;", text, StringComparison.Ordinal);
        Assert.Contains("public LoanImportRefusedDomainException(byte[] receiptBytes)", text);
        Assert.Contains("public byte[] ReceiptBytes { get; init; }", text);
        Assert.DoesNotContain("public LoanImportRefusedDomainException()", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Array.Empty", text, StringComparison.Ordinal);
    }

    /// <summary>A parameter whose type is neither a known value type nor string or byte array renders as a non-nullable init-only property, with no parameterless constructor and no suppressed-default initialization.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void RequiredCustomParameterTypeRendersInitPropertyWithoutParameterlessConstructor()
    {
        var shell = new DomainExceptionsRenderer.DomainExceptionShell(
            "rule/loan.import-refused",
            "lending.import-refused",
            "The loan priced at {price} was refused.",
            "LoanImportRefusedDomainException",
            Parameters:
            [
                new DomainExceptionsRenderer.ExceptionParameter("price", "Money", "The price of the loan."),
            ]);

        var text = DomainExceptionsRenderer.RenderDotnet(shell, "Library.Lending.Domain.Loans.Exceptions");

        Assert.Contains("public Money Price { get; init; }", text);
        Assert.DoesNotContain("public LoanImportRefusedDomainException()", text, StringComparison.Ordinal);
        Assert.DoesNotContain("default!", text, StringComparison.Ordinal);
    }

    /// <summary>An exception with required and optional string, Guid, byte array, date-time and integer parameters compiles cleanly with nullable reference types and warnings as errors, through its parameterized constructor.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void RenderedExceptionsWithRequiredAndOptionalParametersCompileWithZeroDiagnostics()
    {
        var shell = new DomainExceptionsRenderer.DomainExceptionShell(
            "rule/loan.import-refused",
            "lending.import-refused",
            "The loan {loanId} imported on {importedOn} with note {note} and receipt {receiptBytes} at {importedAt} after {attempts} attempts was refused.",
            "LoanImportRefusedDomainException",
            Parameters:
            [
                new DomainExceptionsRenderer.ExceptionParameter("loanId", "Guid", "The loan identifier."),
                new DomainExceptionsRenderer.ExceptionParameter("importedOn", "string", "When the loan was imported."),
                new DomainExceptionsRenderer.ExceptionParameter("note", "string?", "An optional note."),
                new DomainExceptionsRenderer.ExceptionParameter("receiptBytes", "byte[]", "The receipt bytes."),
                new DomainExceptionsRenderer.ExceptionParameter("importedAt", "DateTimeOffset?", "When the loan was imported."),
                new DomainExceptionsRenderer.ExceptionParameter("attempts", "int", "How many attempts were made."),
            ]);
        var generated = DomainExceptionsRenderer.RenderDotnet(shell, "Library.Lending.Domain.Loans.Exceptions");

        var baseSource = """
            namespace Library.Kernel.Domain
            {
                /// <summary>Base domain refusal exception.</summary>
                /// <param name="message">Diagnostic message.</param>
                public abstract class DomainException(string message) : System.Exception(message)
                {
                    /// <summary>Stable refusal code.</summary>
                    public abstract string Code { get; }
                }
            }
            """;
        var callSites = """
            using System;

            namespace Library.Lending.Domain.Loans.Exceptions
            {
                /// <summary>Verifies the parameterized constructor and the code override.</summary>
                internal static class ProbeCallers
                {
                    /// <summary>Constructs the exception from its declared values and reads its code and properties.</summary>
                    /// <returns>The refusal code of the constructed exception.</returns>
                    public static string Create()
                    {
                        var parameterized = new LoanImportRefusedDomainException(Guid.NewGuid(), "imported", null, Array.Empty<byte>(), null, 3);
                        return parameterized.Code + parameterized.ImportedOn + parameterized.ReceiptBytes.Length;
                    }
                }
            }
            """;

        AssertCompiles("DomainExceptionsNullabilityProbe", [baseSource, callSites, generated]);
    }

    /// <summary>A refusal whose file marks one field optional with optional true and one parameter optional with required false renders nullable parameter and property types for both, and keeps the required field non-nullable.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void CollectRendersNullableParameterTypesFromRefusalFileOptionalMarks()
    {
        using var temp = TestCli.Temp("sync-exceptions-nullability");
        WriteProject(temp.Path);
        var refusalsFile = Path.Combine(temp.Path, "refusals.yaml");
        File.WriteAllText(
            refusalsFile,
            """
            refusals:
              - id: refusal/lending.loan-not-active
                meaning: "The loan {loanId} imported on {importedOn} with note {note} is already returned."
                parameters:
                  - name: loanId
                    meaning: The loan identifier.
                  - name: importedOn
                    meaning: When the loan was imported.
                  - name: note
                    meaning: An optional note.
                    required: false
                fields:
                  - name: loanId
                    type: integer
                    required: true
                  - name: importedOn
                    type: text
                    optional: true
            """);
        var entry = new RefusalEntry(
            "lending",
            "lending.loan-not-active",
            "The loan {loanId} imported on {importedOn} with note {note} is already returned.",
            refusalsFile,
            "loans")
        {
            Parameters =
            [
                new RefusalParameter("loanId", "The loan identifier."),
                new RefusalParameter("importedOn", "When the loan was imported."),
                new RefusalParameter("note", "An optional note."),
            ],
        };
        var model = Model(
            temp.Path,
            [RuleRecord(temp.Path, "rule/loan.returned-while-active", """{"refusal": "refusal/lending.loan-not-active"}""")],
            [entry]);

        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "domain-exceptions"));

        Assert.Empty(plan.Errors);
        var file = Assert.Single(plan.Files);
        Assert.Contains("public LoanNotActiveDomainException(int loanId, string? importedOn, string? note)", file.Content);
        Assert.Contains("public int LoanId { get; init; }", file.Content);
        Assert.Contains("public string? ImportedOn { get; init; }", file.Content);
        Assert.Contains("public string? Note { get; init; }", file.Content);
        Assert.DoesNotContain("string.Empty", file.Content, StringComparison.Ordinal);

        var baseSource = """
            namespace Library.Kernel.Domain
            {
                /// <summary>Base domain refusal exception.</summary>
                /// <param name="message">Diagnostic message.</param>
                public abstract class DomainException(string message) : System.Exception(message)
                {
                    /// <summary>Stable refusal code.</summary>
                    public abstract string Code { get; }
                }
            }
            """;

        AssertCompiles("DomainExceptionsCollectProbe", [baseSource, file.Content]);
    }

    /// <summary>Fields marked optional with optional true render nullable types across identifier, text, money, date, list and object fields, including inside the standalone payload class, while a required field stays non-nullable.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalTrueFieldsRenderNullableTypesAtPlanLevel()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-reviewed",
                "lending",
                """
                {
                  "meaning": "A loan was reviewed.",
                  "fields": [
                    {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                    {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "optional": true},
                    {"name": "note", "type": "text", "optional": true},
                    {"name": "fee", "type": "money", "required": false},
                    {"name": "dueDate", "type": "date", "optional": true},
                    {"name": "tags", "type": "list", "optional": true, "items": {"type": "text"}},
                    {"name": "reviewer", "type": "object", "meaning": "The reviewer of the loan.", "optional": true, "fields": [{"name": "comment", "type": "text", "optional": true}, {"name": "score", "type": "integer", "required": true}]}
                  ]
                }
                """));

        var file = Assert.Single(DomainEventFiles(model));

        Assert.Contains("using System;", file.Content);
        Assert.Contains("using System.Collections.Generic;", file.Content);
        Assert.Contains("using Library.Kernel.Values;", file.Content);
        Assert.Contains("using Library.Lending.Domain.Loans.Identifiers;", file.Content);
        Assert.Contains("using Library.Lending.Domain.Copies.Identifiers;", file.Content);
        Assert.Contains(
            "        LoanId loanId,\n"
            + "        CopyId? copyId,\n"
            + "        string? note,\n"
            + "        Money? fee,\n"
            + "        DateOnly? dueDate,\n"
            + "        IReadOnlyList<string>? tags,\n"
            + "        LoanReviewedDomainEventReviewer? reviewer)",
            file.Content);
        Assert.Contains("public LoanId LoanId { get; init; }", file.Content);
        Assert.Contains("public CopyId? CopyId { get; init; }", file.Content);
        Assert.Contains("public string? Note { get; init; }", file.Content);
        Assert.Contains("public Money? Fee { get; init; }", file.Content);
        Assert.Contains("public DateOnly? DueDate { get; init; }", file.Content);
        Assert.Contains("public IReadOnlyList<string>? Tags { get; init; }", file.Content);
        Assert.Contains("public LoanReviewedDomainEventReviewer? Reviewer { get; init; }", file.Content);
        Assert.DoesNotContain("LoanId?", file.Content, StringComparison.Ordinal);

        var reviewer = PlanFile(model, "LoanReviewedDomainEventReviewer.generated.cs");
        Assert.Contains("namespace Library.Lending.Domain.Loans.Events;", reviewer.Content);
        Assert.Contains("/// <summary>The reviewer of the loan.</summary>", reviewer.Content);
        Assert.Contains("/// <implements>domain-event/loan.loan-reviewed#payload</implements>", reviewer.Content);
        Assert.Contains("internal sealed class LoanReviewedDomainEventReviewer\n{", reviewer.Content);
        Assert.Contains(
            "    public LoanReviewedDomainEventReviewer(\n"
            + "        string? comment,\n"
            + "        int score)",
            reviewer.Content);
        Assert.Contains("public string? Comment { get; init; }", reviewer.Content);
        Assert.Contains("public int Score { get; init; }", reviewer.Content);
        Assert.DoesNotContain("int? Score", reviewer.Content, StringComparison.Ordinal);
    }

    /// <summary>List fields marked optional with optional true render a nullable list type, and an optional list item or row field renders a nullable item type inside the list.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalListItemsRenderNullableItemTypesAtPlanLevel()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-reviewed",
                "lending",
                """
                {
                  "meaning": "A copy was lent.",
                  "fields": [
                    {"name": "notes", "type": "list", "required": true, "items": {"fields": [{"name": "note", "type": "text", "optional": true}]}},
                    {"name": "copyIds", "type": "list", "required": false, "items": {"type": "id", "identifies": "aggregate/lending.copy", "optional": true}},
                    {"name": "lines", "type": "list", "meaning": "The lines of the loan.", "optional": true, "items": {"fields": [{"name": "label", "type": "text", "required": true}, {"name": "amount", "type": "money", "optional": true}]}}
                  ]
                }
                """));

        var file = Assert.Single(DomainEventFiles(model));

        Assert.Contains("using System.Collections.Generic;", file.Content);
        Assert.Contains("using Library.Lending.Domain.Copies.Identifiers;", file.Content);
        Assert.DoesNotContain("using Library.Kernel.Values;", file.Content);
        Assert.Contains(
            "        IReadOnlyList<string?> notes,\n"
            + "        IReadOnlyList<CopyId?>? copyIds,\n"
            + "        IReadOnlyList<LoanReviewedDomainEventLineRow>? lines)",
            file.Content);
        Assert.Contains("public IReadOnlyList<string?> Notes { get; init; }", file.Content);
        Assert.Contains("public IReadOnlyList<CopyId?>? CopyIds { get; init; }", file.Content);
        Assert.Contains("public IReadOnlyList<LoanReviewedDomainEventLineRow>? Lines { get; init; }", file.Content);

        var lineRow = PlanFile(model, "LoanReviewedDomainEventLineRow.generated.cs");
        Assert.Contains("using Library.Kernel.Values;", lineRow.Content);
        Assert.Contains("/// <summary>The lines of the loan.</summary>", lineRow.Content);
        Assert.Contains("/// <implements>domain-event/loan.loan-reviewed#payload</implements>", lineRow.Content);
        Assert.Contains("internal sealed class LoanReviewedDomainEventLineRow\n{", lineRow.Content);
        Assert.Contains(
            "    public LoanReviewedDomainEventLineRow(\n"
            + "        string label,\n"
            + "        Money? amount)",
            lineRow.Content);
        Assert.Contains("public string Label { get; init; }", lineRow.Content);
        Assert.Contains("public Money? Amount { get; init; }", lineRow.Content);
        Assert.DoesNotContain("string? Label", lineRow.Content, StringComparison.Ordinal);
    }

    /// <summary>A rendered domain event with optional true fields, a required false field, and an optional list of standalone row classes compiles cleanly with nullable reference types and warnings as errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RenderedEventWithOptionalTrueFieldsCompilesWithZeroDiagnostics()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-reviewed",
                "lending",
                """
                {
                  "meaning": "A loan was reviewed.",
                  "fields": [
                    {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                    {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "optional": true},
                    {"name": "note", "type": "text", "optional": true},
                    {"name": "fee", "type": "money", "required": false},
                    {"name": "reviewLines", "type": "list", "meaning": "The review lines of the loan.", "optional": true, "items": {"fields": [{"name": "comment", "type": "text", "optional": true}, {"name": "fee", "type": "money", "required": false}]}}
                  ]
                }
                """));

        var files = DomainEventPlanFiles(model);

        Assert.Equal(2, files.Count);
        Assert.EndsWith(
            Path.Combine("Loans", "Events", "LoanReviewedDomainEventReviewLineRow.generated.cs"),
            files[1].AbsolutePath);
        var support = """
            namespace Library.Kernel.Domain
            {
                /// <summary>Domain event marker.</summary>
                public interface IDomainEvent;
            }

            namespace Library.Kernel.Values
            {
                /// <summary>Monetary value.</summary>
                /// <param name="Amount">Amount.</param>
                public readonly record struct Money(decimal Amount);
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                /// <summary>Loan identifier.</summary>
                /// <param name="Value">Raw value.</param>
                public readonly record struct LoanId(System.Guid Value);
            }

            namespace Library.Lending.Domain.Copies.Identifiers
            {
                /// <summary>Copy identifier.</summary>
                /// <param name="Value">Raw value.</param>
                public readonly record struct CopyId(System.Guid Value);
            }
            """;

        AssertCompiles("DomainEventsNullabilityProbe", [support, .. files.Select(file => file.Content)]);
    }

    /// <summary>A domain event with an object-typed field whose name matches its payload name compiles cleanly with zero errors as standalone top-level classes, including the payload fields marked optional.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ObjectPayloadEventWithOptionalFieldsCompilesWithZeroErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-reviewed",
                "lending",
                """
                {
                  "meaning": "A copy was lent.",
                  "fields": [
                    {"name": "loanId", "type": "id", "identifies": "aggregate/lending.loan", "required": true},
                    {"name": "address", "type": "object", "meaning": "The address the copy was sent to.", "optional": true, "fields": [{"name": "street", "type": "text", "optional": true}, {"name": "copyId", "type": "id", "identifies": "aggregate/lending.copy", "required": true}]}
                  ]
                }
                """));

        var files = DomainEventPlanFiles(model);

        Assert.Equal(2, files.Count);
        Assert.Contains("LoanReviewedDomainEventAddress? Address", files[0].Content);
        Assert.Contains("public LoanReviewedDomainEventAddress? Address { get; init; }", files[0].Content);
        Assert.Contains("/// <implements>domain-event/loan.loan-reviewed#payload</implements>", files[1].Content);
        Assert.Contains("internal sealed class LoanReviewedDomainEventAddress\n{", files[1].Content);
        Assert.Contains(
            "    public LoanReviewedDomainEventAddress(\n"
            + "        string? street,\n"
            + "        CopyId copyId)",
            files[1].Content);
        Assert.Contains("public string? Street { get; init; }", files[1].Content);
        Assert.Contains("public CopyId CopyId { get; init; }", files[1].Content);
        var support = """
            namespace Library.Kernel.Domain
            {
                /// <summary>Domain event marker.</summary>
                public interface IDomainEvent;
            }

            namespace Library.Lending.Domain.Loans.Identifiers
            {
                /// <summary>Loan identifier.</summary>
                /// <param name="Value">Raw value.</param>
                public readonly record struct LoanId(System.Guid Value);
            }

            namespace Library.Lending.Domain.Copies.Identifiers
            {
                /// <summary>Copy identifier.</summary>
                /// <param name="Value">Raw value.</param>
                public readonly record struct CopyId(System.Guid Value);
            }
            """;

        AssertCompiles("DomainEventsObjectPayloadNullabilityProbe", [support, .. files.Select(file => file.Content)]);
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

    /// <summary>The domain event files of one sync plan, in plan order.</summary>
    /// <param name="model">The built project model the plan renders from.</param>
    /// <returns>The domain event shell files the plan renders.</returns>
    private static List<SyncPlan.SyncedFile> DomainEventFiles(ProjectModel model) =>
        [.. SyncPlan.Build(model).Files.Where(file => file.AbsolutePath.EndsWith("DomainEvent.generated.cs", StringComparison.Ordinal))];

    /// <summary>The generated domain event and standalone payload files of one sync plan under the Loans Events folder, in plan order.</summary>
    /// <param name="model">The built project model the plan renders from.</param>
    /// <returns>The Loans Events generated files the plan renders.</returns>
    private static List<SyncPlan.SyncedFile> DomainEventPlanFiles(ProjectModel model) =>
        [.. SyncPlan.Build(model).Files.Where(file =>
            file.AbsolutePath.Contains(Path.Combine("Loans", "Events") + Path.DirectorySeparatorChar, StringComparison.Ordinal))];

    /// <summary>The one generated plan file with the given file name.</summary>
    /// <param name="model">The built project model the plan renders from.</param>
    /// <param name="fileName">The generated file name to find.</param>
    /// <returns>The plan file with that name.</returns>
    private static SyncPlan.SyncedFile PlanFile(ProjectModel model, string fileName) =>
        Assert.Single(DomainEventPlanFiles(model), file => file.AbsolutePath.EndsWith(fileName, StringComparison.Ordinal));

    /// <summary>One domain event record with the given identifier and module folder, holding the JSON fields as written.</summary>
    /// <param name="id">The domain event record identifier.</param>
    /// <param name="module">The module folder name, or null outside a module folder.</param>
    /// <param name="json">The record fields as one JSON object.</param>
    /// <returns>The domain event record.</returns>
    private static Record EventRecord(string id, string? module, string json)
    {
        var record = TestModel.Record("domain-event", id, id.Replace('/', '_') + ".yaml", json);

        return new Record
        {
            Type = record.Type,
            Id = record.Id,
            Folder = record.Folder,
            Module = module,
            Title = record.Title,
            File = record.File,
            Line = record.Line,
            ExplanationFile = record.ExplanationFile,
            Explanation = record.Explanation,
            IsEntry = record.IsEntry,
            PageId = record.PageId,
            Raw = record.Raw,
        };
    }

    /// <summary>Writes a minimal v2 project file rooted at the folder.</summary>
    /// <param name="root">The folder the project root.</param>
    static void WriteProject(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".litespec"));
        File.WriteAllText(
            Path.Combine(root, ".litespec", "project.yaml"),
            """
            schemaVersion: 2
            project:
              name: Library
              size: small
              shape: server
            stacks:
            - dotnet
            layers:
              intent: litespec
              behavior: litespec
              implementation: litespec
              proof: litespec
            reviewedLiteSpecVersion: 7.0.0
            selectedExtensions: []
            """);
    }

    /// <summary>A rule record with the given JSON fields.</summary>
    /// <param name="root">The folder the record file sits in.</param>
    /// <param name="id">The rule identifier.</param>
    /// <param name="json">The record fields as a JSON object.</param>
    /// <returns>The rule record the file reader yields.</returns>
    static Record RuleRecord(string root, string id, string json) =>
        TestModel.Record("rule", id, Path.Combine(root, "rule.yaml"), json);

    /// <summary>A model holding the rule records and refusal entries over a config rooted at the folder.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="records">The rule records.</param>
    /// <param name="entries">The refusal entries.</param>
    /// <returns>The project model.</returns>
    static ProjectModel Model(string root, IReadOnlyList<Record> records, IReadOnlyList<RefusalEntry> entries)
    {
        var model = TestModel.Model(TestModel.Config(root), [.. records]);
        model.RefusalSets.AddRange(entries);
        return model;
    }
}
