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

/// <summary>Proves domain exception shells initialize required reference properties in the parameterless constructor, optional parameters render nullable types, and domain events render nullable types for fields marked optional.</summary>
public sealed class DomainEventsAndExceptionsNullabilityTests
{
    /// <summary>A required string parameter stays non-nullable and is initialized to the empty string in the parameterless constructor, while a required Guid parameter needs no initialization.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void RequiredStringParameterInitializesInParameterlessConstructor()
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
        Assert.Contains("public Guid LoanId { get; }", text);
        Assert.Contains("public string ImportedOn { get; }", text);
        Assert.Contains("this.ImportedOn = string.Empty;", text);
        Assert.Equal(1, CountOf(text, "this.ImportedOn = string.Empty;"));
        Assert.DoesNotContain("this.LoanId = default", text, StringComparison.Ordinal);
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
        Assert.Contains("public string? ImportedOn { get; }", text);
        Assert.Contains("public Guid? ReviewerId { get; }", text);
        Assert.DoesNotContain("string.Empty", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Array.Empty", text, StringComparison.Ordinal);
        Assert.DoesNotContain("default!", text, StringComparison.Ordinal);
    }

    /// <summary>A required byte array parameter stays non-nullable, is initialized to an empty array in the parameterless constructor, and brings the System using the initialization needs.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void ByteArrayParameterInitializesToEmptyArrayInParameterlessConstructor()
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

        Assert.Contains("using System;", text);
        Assert.Contains("public LoanImportRefusedDomainException(byte[] receiptBytes)", text);
        Assert.Contains("public byte[] ReceiptBytes { get; }", text);
        Assert.Equal(1, CountOf(text, "this.ReceiptBytes = Array.Empty<byte>();"));
    }

    /// <summary>A parameter whose type is neither a known value type nor string or byte array still defaults in the parameterless constructor, so the constructor never exits with an unassigned non-nullable property.</summary>
    /// <proves>litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions</proves>
    [Fact]
    public void OtherParameterTypeDefaultsInParameterlessConstructor()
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

        Assert.Contains("public Money Price { get; }", text);
        Assert.Equal(1, CountOf(text, "this.Price = default!;"));
    }

    /// <summary>An exception with required and optional string, Guid, byte array, date-time and integer parameters compiles cleanly with nullable reference types and warnings as errors, through both constructors.</summary>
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
                /// <summary>Verifies constructor overloads and the code override.</summary>
                internal static class ProbeCallers
                {
                    /// <summary>Constructs the exception both ways and reads its code and properties.</summary>
                    /// <returns>The refusal code of the constructed exceptions.</returns>
                    public static string Create()
                    {
                        var parameterless = new LoanImportRefusedDomainException();
                        var parameterized = new LoanImportRefusedDomainException(Guid.NewGuid(), "imported", null, Array.Empty<byte>(), null, 3);
                        return parameterless.Code + parameterized.Code + parameterless.ImportedOn + parameterized.ReceiptBytes.Length;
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
        Assert.Contains("public int LoanId { get; }", file.Content);
        Assert.Contains("public string? ImportedOn { get; }", file.Content);
        Assert.Contains("public string? Note { get; }", file.Content);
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

    /// <summary>Fields marked optional with optional true render nullable types across identifier, text, money, date, list and object fields, including inside the standalone payload record, while a required field stays non-nullable.</summary>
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
            "    LoanId LoanId,\n"
            + "    CopyId? CopyId,\n"
            + "    string? Note,\n"
            + "    Money? Fee,\n"
            + "    DateOnly? DueDate,\n"
            + "    IReadOnlyList<string>? Tags,\n"
            + "    LoanLoanReviewedDomainEventReviewer? Reviewer) : IDomainEvent;\n",
            file.Content);
        Assert.DoesNotContain("LoanId?", file.Content, StringComparison.Ordinal);

        var reviewer = PlanFile(model, "LoanLoanReviewedDomainEventReviewer.generated.cs");
        Assert.Contains("namespace Library.Lending.Domain.Loans.Events;", reviewer.Content);
        Assert.Contains(
            "/// <summary>The reviewer of the loan.</summary>\n"
            + "internal sealed record LoanLoanReviewedDomainEventReviewer(\n"
            + "    string? Comment,\n"
            + "    int Score);",
            reviewer.Content);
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
                "domain-event/loan.loan-borrowed",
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
            "    IReadOnlyList<string?> Notes,\n"
            + "    IReadOnlyList<CopyId?>? CopyIds,\n"
            + "    IReadOnlyList<LoanLoanBorrowedDomainEventLineRow>? Lines) : IDomainEvent;\n",
            file.Content);

        var lineRow = PlanFile(model, "LoanLoanBorrowedDomainEventLineRow.generated.cs");
        Assert.Contains("using Library.Kernel.Values;", lineRow.Content);
        Assert.Contains(
            "/// <summary>The lines of the loan.</summary>\n"
            + "internal sealed record LoanLoanBorrowedDomainEventLineRow(\n"
            + "    string Label,\n"
            + "    Money? Amount);",
            lineRow.Content);
        Assert.DoesNotContain("string? Label", lineRow.Content, StringComparison.Ordinal);
    }

    /// <summary>A rendered domain event with optional true fields, a required false field, and an optional list of standalone row records compiles cleanly with nullable reference types and warnings as errors.</summary>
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
            Path.Combine("Loans", "Events", "LoanLoanReviewedDomainEventReviewLineRow.generated.cs"),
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

    /// <summary>A domain event with an object-typed field whose name matches its payload name compiles cleanly with zero errors as standalone top-level records, including the payload fields marked optional.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ObjectPayloadEventWithOptionalFieldsCompilesWithZeroErrors()
    {
        using var temp = ModelFixture.Prepare("small");
        var model = TestModel.Model(
            ConsumerConfig.Load(temp.Path),
            EventRecord(
                "domain-event/loan.loan-borrowed",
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
        Assert.Contains("LoanLoanBorrowedDomainEventAddress? Address", files[0].Content);
        Assert.Contains(
            "internal sealed record LoanLoanBorrowedDomainEventAddress(\n"
            + "    string? Street,\n"
            + "    CopyId CopyId);",
            files[1].Content);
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

    /// <summary>Counts the non-overlapping occurrences of one text in another.</summary>
    /// <param name="text">The text to search.</param>
    /// <param name="needle">The text to count.</param>
    /// <returns>The occurrence count.</returns>
    private static int CountOf(string text, string needle) =>
        text.Split(needle, StringSplitOptions.None).Length - 1;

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
