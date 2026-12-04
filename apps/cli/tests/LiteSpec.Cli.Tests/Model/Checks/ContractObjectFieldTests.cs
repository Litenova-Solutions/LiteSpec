using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Handlers;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the object contract fields: an object of two scalar fields passes the schema and the shape checks, a nested object, a nested list, one field and no fields report, and a nested record behind the declared name carries the group.</summary>
public sealed class ContractObjectFieldTests
{
    /// <summary>The record schema file, relative to the release root.</summary>
    const string SchemaFile = "schemas/record.schema.yaml";

    /// <summary>An object input of two scalar fields passes the schema and the shape check.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void ObjectInputWithTwoScalarFieldsPasses()
    {
        const string json = """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}""";

        Assert.Empty(SchemaProblems("use-case", "use-case/lending.borrow-copy", json));

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.False(Reports(model, "record-invalid", "inputs field 'approval'"));
    }

    /// <summary>A list input whose items are files passes the schema and the shape check, and a list whose items state neither a type nor fields reports.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    /// <param name="items">The items shape of the list input.</param>
    /// <param name="reports">Whether the shape check reports a list with no items.</param>
    [Theory]
    [InlineData("""{"type": "file", "contentTypes": ["application/pdf", "image/jpeg"], "maxSize": "10 MB"}""", false)]
    [InlineData("""{"type": "text"}""", false)]
    [InlineData("""{}""", true)]
    public void ListInputItemsReportOnlyWithoutTypeOrFields(string items, bool reports)
    {
        var json = """{"kind": "command", "inputs": [{"name": "receipts", "meaning": "The scanned receipts.", "type": "list", "required": true, "origin": "caller", "classification": "personal", "items": """ + items + "}]}";

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.Equal(reports, Reports(model, "record-invalid", "inputs field 'receipts' of type list with no items"));
    }

    /// <summary>An object field inside an object reports, since groups hold scalars only.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void ObjectInsideObjectReports()
    {
        const string json = """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "nested", "meaning": "The nested group.", "type": "object", "required": true, "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}]}""";

        Assert.NotEmpty(SchemaProblems("use-case", "use-case/lending.borrow-copy", json));

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.True(Reports(model, "record-invalid", "of inputs field 'approval' with type 'object' outside the scalar types"));
    }

    /// <summary>A list field inside an object reports, since groups hold scalars only.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void ListInsideObjectReports()
    {
        const string json = """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "lines", "meaning": "The handled lines.", "type": "list", "required": true, "items": {"type": "text"}}]}]}""";

        Assert.NotEmpty(SchemaProblems("use-case", "use-case/lending.borrow-copy", json));

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.True(Reports(model, "record-invalid", "of inputs field 'approval' with type 'list' outside the scalar types"));
    }

    /// <summary>An object field with one field reports, since a group holds two or more fields.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void ObjectWithOneFieldReports()
    {
        const string json = """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}]}]}""";

        Assert.NotEmpty(SchemaProblems("use-case", "use-case/lending.borrow-copy", json));

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.True(Reports(model, "record-invalid", "inputs field 'approval' of type object with one field; an object groups two or more fields"));
    }

    /// <summary>An object field with no fields reports.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void ObjectWithoutFieldsReports()
    {
        const string json = """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal"}]}""";

        Assert.NotEmpty(SchemaProblems("use-case", "use-case/lending.borrow-copy", json));

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.True(Reports(model, "record-invalid", "inputs field 'approval' of type object with no fields"));
    }

    /// <summary>An object group inside a list row passes the schema and the shape check.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void ObjectRowInsideListPasses()
    {
        const string json = """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "lines", "meaning": "The handled lines.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"fields": [{"name": "amount", "meaning": "The line amount.", "type": "decimal", "required": true}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}}]}""";

        Assert.Empty(SchemaProblems("use-case", "use-case/lending.borrow-copy", json));

        using var temp = TestCli.Temp("checks");
        var model = ShapeModel(temp.Path, json);

        Assert.False(Reports(model, "record-invalid", "inputs field 'lines'"));
    }

    /// <summary>A message carrying a nested record per object field reports nothing.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void MatchingObjectInputReportsNothing()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = FieldModel(
            temp.Path,
            folder,
            """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}""");
        WriteSource(folder, "BorrowCopyCommand.cs", "internal sealed record BorrowCopyCommand(string Reference, BorrowCopyCommandApproval Approval);");
        WriteSource(folder, "BorrowCopyCommandApproval.cs", "internal sealed record BorrowCopyCommandApproval(DateTimeOffset HandledAt, string Note);");

        Assert.Empty(Run(model, "input-field-drift"));
        Assert.False(Reports(model, "record-invalid", "inputs field 'approval'"));
    }

    /// <summary>A nested record lacking a property for an inner field reports input-field-drift.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void MissingNestedPropertyReportsInputFieldDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = FieldModel(
            temp.Path,
            folder,
            """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}""");
        WriteSource(folder, "BorrowCopyCommand.cs", "internal sealed record BorrowCopyCommand(string Reference, BorrowCopyCommandApproval Approval);");
        WriteSource(folder, "BorrowCopyCommandApproval.cs", "internal sealed record BorrowCopyCommandApproval(DateTimeOffset HandledAt);");

        var finding = Assert.Single(Run(model, "input-field-drift"));

        Assert.Equal("input-field-drift", finding.Code);
        Assert.Equal("Use case 'use-case/lending.borrow-copy' message 'BorrowCopyCommand' drifts from its declared input: no property for input 'approval.note'.", finding.Message);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
    }

    /// <summary>A nested property typed as no declared nested record reports input-field-drift.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void MisnamedNestedTypeReportsInputFieldDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = FieldModel(
            temp.Path,
            folder,
            """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}""");
        WriteSource(folder, "BorrowCopyCommand.cs", "internal sealed record BorrowCopyCommand(string Reference, WrongApproval Approval);");
        WriteSource(folder, "WrongApproval.cs", "internal sealed record WrongApproval(DateTimeOffset HandledAt, string Note);");

        var finding = Assert.Single(Run(model, "input-field-drift"));

        Assert.Equal("input-field-drift", finding.Code);
        Assert.Equal("Use case 'use-case/lending.borrow-copy' message 'BorrowCopyCommand' drifts from its declared input: property 'Approval' is 'WrongApproval' for input 'approval' of type 'object'.", finding.Message);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
    }

    /// <summary>A required object behind a nullable property reports input-field-drift.</summary>
    /// <proves>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</proves>
    [Fact]
    public void RequiredObjectWithNullablePropertyReportsInputFieldDrift()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = FieldModel(
            temp.Path,
            folder,
            """{"kind": "command", "inputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text", "required": true, "origin": "caller", "classification": "internal"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}""");
        WriteSource(folder, "BorrowCopyCommand.cs", "internal sealed record BorrowCopyCommand(string Reference, BorrowCopyCommandApproval? Approval);");
        WriteSource(folder, "BorrowCopyCommandApproval.cs", "internal sealed record BorrowCopyCommandApproval(DateTimeOffset HandledAt, string Note);");

        var finding = Assert.Single(Run(model, "input-field-drift"));

        Assert.Equal("input-field-drift", finding.Code);
        Assert.Equal("Use case 'use-case/lending.borrow-copy' message 'BorrowCopyCommand' drifts from its declared input: property 'Approval' is 'BorrowCopyCommandApproval?' for input 'approval' of type 'object'.", finding.Message);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
    }

    /// <summary>An optional object behind a nullable nested record reports nothing.</summary>
    /// <proves>litespec/core/use-cases#type-every-output-field</proves>
    [Fact]
    public void OptionalObjectMapsToNullableProperty()
    {
        using var temp = TestCli.Temp("checks");
        var folder = ApplicationFolder(temp.Path);
        var model = FieldModel(
            temp.Path,
            folder,
            """{"kind": "command", "outputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": false, "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}""");
        WriteSource(folder, "BorrowCopyCommandHandler.cs", """
            internal sealed class BorrowCopyCommandHandler : ICommandHandler<BorrowCopyCommand, BorrowCopyCommandResult>
            {
                public Task<BorrowCopyCommandResult> HandleAsync(BorrowCopyCommand command, CancellationToken cancellationToken) => throw new InvalidOperationException();
            }
            """);
        WriteSource(folder, "BorrowCopyCommandResult.cs", "internal sealed record BorrowCopyCommandResult(string Reference, BorrowCopyCommandResultApproval? Approval);");
        WriteSource(folder, "BorrowCopyCommandResultApproval.cs", "internal sealed record BorrowCopyCommandResultApproval(DateTimeOffset HandledAt, string Note);");

        Assert.Empty(Run(model, "output-field-drift"));
        Assert.Empty(SchemaProblems(
            "use-case",
            "use-case/lending.borrow-copy",
            """{"kind": "command", "outputs": [{"name": "reference", "meaning": "The caller reference.", "type": "text"}, {"name": "approval", "meaning": "The approval group.", "type": "object", "required": false, "fields": [{"name": "handledAt", "meaning": "The moment the group was handled.", "type": "date-time", "required": true}, {"name": "note", "meaning": "The handling note.", "type": "text", "required": true}]}]}"""));
    }

    /// <summary>Runs the message field checks and keeps their findings for one code.</summary>
    /// <param name="model">The project model to check.</param>
    /// <param name="code">The finding code to keep.</param>
    /// <returns>The message field findings for the code.</returns>
    static List<Finding> Run(ProjectModel model, string code)
    {
        var findings = new List<Finding>();
        MessageFieldChecks.Run(model, findings);

        return findings.Where(finding => finding.Code == code).ToList();
    }

    /// <summary>Whether the full check reports the code with the text in its message.</summary>
    /// <param name="model">The model to run the check against.</param>
    /// <param name="code">The finding code to look for.</param>
    /// <param name="text">The text the finding message must contain.</param>
    /// <returns>True when a finding carries the code and the text in its message.</returns>
    static bool Reports(ProjectModel model, string code, string text) =>
        Checker.Check(model).Findings.Any(finding =>
            finding.Code == code && finding.Message.Contains(text, StringComparison.Ordinal));

    /// <summary>A model with the use case record holding the JSON fields.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="json">The use case record fields as a JSON object.</param>
    /// <returns>The project model holding the record.</returns>
    static ProjectModel ShapeModel(string root, string json) =>
        TestModel.Model(
            TestModel.Config(root),
            TestModel.Record("module", "module/lending", Path.Combine(root, "module.yaml"), """{"summary": "Lending.", "dependsOn": [], "covers": ["Lends copies."], "excludes": ["Sells copies."]}"""),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", Path.Combine(root, "borrow-copy.yaml"), WithUseCaseShell(json)));

    static string WithUseCaseShell(string json)
    {
        var obj = JsonNode.Parse(json) as JsonObject ?? new JsonObject();

        if (obj["access"] is null)
        {
            obj["access"] = JsonNode.Parse("""{"grant": "permission/sample", "tenant": "own"}""");
        }

        if (obj["steps"] is null)
        {
            obj["steps"] = JsonNode.Parse("""[{"statement": "Sample."}]""");
        }

        if (obj["via"] is null)
        {
            obj["via"] = JsonNode.Parse("""["module/lending"]""");
        }

        if (obj["kind"] is JsonValue kind
            && kind.TryGetValue<string>(out var kindText)
            && kindText == "command"
            && obj["idempotency"] is null)
        {
            obj["idempotency"] = JsonNode.Parse("""{"mode": "none", "reason": "Sample."}""");
        }

        return obj.ToJsonString();
    }

    /// <summary>A model with the use case record and its handler in the Application folder.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <param name="folder">The Application folder holding the handler.</param>
    /// <param name="json">The use case record fields as a JSON object.</param>
    /// <param name="message">The message type the handler handles.</param>
    /// <returns>The project model holding the record and its handler.</returns>
    static ProjectModel FieldModel(string root, string folder, string json, string message = "BorrowCopyCommand")
    {
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record(RecordTypes.UseCase, "use-case/lending.borrow-copy", Path.Combine(root, ".litespec", "borrow-copy.yaml"), json));
        var handler = message.EndsWith("Query", StringComparison.Ordinal) ? "BorrowCopyQueryHandler" : "BorrowCopyCommandHandler";
        model.Code.Handlers.Add(new CodeHandler(
            "use-case/lending.borrow-copy", "lending", "borrow-copy", "BorrowCopy", "command",
            Path.Combine(folder, handler + ".cs"),
            handler,
            MessageType: message));

        return model;
    }

    /// <summary>The use case Application folder holding the handler and its messages.</summary>
    /// <param name="root">The fixture root folder.</param>
    /// <returns>The Application folder.</returns>
    static string ApplicationFolder(string root)
    {
        var folder = Path.Combine(root, "apps", "api", "src", "Modules", "Library.Lending", "Application", "BorrowCopy");
        Directory.CreateDirectory(folder);

        return folder;
    }

    /// <summary>Writes one source file holding the text.</summary>
    /// <param name="folder">The Application folder holding the file.</param>
    /// <param name="file">The source file name.</param>
    /// <param name="text">The file text.</param>
    static void WriteSource(string folder, string file, string text)
    {
        File.WriteAllText(Path.Combine(folder, file), text + "\n");
    }

    /// <summary>The problems the record schema reports for the record.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="json">The record fields as JSON.</param>
    /// <returns>The problem messages, empty when the schema accepts the record.</returns>
    static List<string> SchemaProblems(string type, string id, string json)
    {
        var record = Node(type, id, json);
        var schema = RecordText.Read(LiteSpecHome.PathTo(SchemaFile));

        return JsonSchema.Problems(SchemaFile, record, id, _ => schema);
    }

    /// <summary>The record as the schema reads it: the type, identifier and title, then the fields.</summary>
    /// <param name="type">The record type.</param>
    /// <param name="id">The record identifier.</param>
    /// <param name="json">The record fields as JSON.</param>
    /// <returns>The record node.</returns>
    static JsonNode Node(string type, string id, string json)
    {
        var record = new JsonObject
        {
            [RecordFields.Type] = type,
            [RecordFields.Id] = id,
            [RecordFields.Title] = id,
        };

        foreach (var property in (JsonNode.Parse(json) as JsonObject)!)
        {
            record[property.Key] = property.Value?.DeepClone();
        }

        if (type == "use-case")
        {
            if (record["access"] is null)
            {
                record["access"] = JsonNode.Parse("""{"grant": "permission/sample", "tenant": "own"}""");
            }

            if (record["steps"] is null)
            {
                record["steps"] = JsonNode.Parse("""[{"statement": "Sample."}]""");
            }

            if (JsonString(record["kind"]) == "command" && record["idempotency"] is null)
            {
                record["idempotency"] = JsonNode.Parse("""{"mode": "none", "reason": "Sample."}""");
            }
        }

        return record;
    }

    static string? JsonString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
