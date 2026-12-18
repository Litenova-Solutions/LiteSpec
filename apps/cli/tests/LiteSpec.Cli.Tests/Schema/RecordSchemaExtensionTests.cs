using System.Text.Json.Nodes;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Schema;

/// <summary>
///     Proves the record schema extensions for reusable input shapes, nested contract rows,
///     discriminated variants, cross-field input constraints, caller kinds, audit target and
///     reason templates, and composite-keyed read models: each new construct passes the schema
///     in its Claimwick expense form, and each broken form reports. The plain forms the schema
///     already accepted keep passing.
/// </summary>
/// <follows>litespec/core/model#keep-shape-rules-in-the-schema</follows>
public sealed class RecordSchemaExtensionTests
{
    /// <summary>The record schema file, relative to the release root.</summary>
    const string SchemaFile = "schemas/record.schema.yaml";

    /// <summary>The use case identifier of the Claimwick expense examples.</summary>
    const string UseCaseId = "use-case/spending.submit-expense";

    /// <summary>The read model identifier of the Claimwick expense examples.</summary>
    const string ReadModelId = "read-model/reporting.expense-line";

    /// <summary>A valid use case record holding the fields each case sets or replaces.</summary>
    const string UseCaseBaseline = """{"kind": "command", "access": {"grant": "signed-in", "tenant": "own"}, "steps": [{"statement": "The employee submits the expense."}], "idempotency": {"mode": "none", "reason": "A second submit answers the first result."}}""";

    /// <summary>The expense identifier input shared by the use case cases.</summary>
    const string ExpenseIdInput = """{"name": "expenseId", "meaning": "The expense being submitted.", "type": "id", "identifies": "aggregate/spending.expense", "required": true, "origin": "caller", "classification": "internal"}""";

    /// <summary>A valid read model record holding the key and fields each case sets or replaces.</summary>
    const string ReadModelBaseline = """{"summary": "What Reporting keeps about each expense line.", "keyedBy": "aggregate/spending.expense", "fields": [{"name": "expenseId", "meaning": "The expense the line belongs to.", "type": "id", "identifies": "aggregate/spending.expense", "from": "integration-event/expense-submitted#expenseId", "classification": "internal"}], "freshness": {"mode": "snapshot", "within": "PT5S"}}""";

    /// <summary>A list row holding a nested list, a one-field grouping object and a scalar passes the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void ListRowWithNestedListAndObjectFieldsPasses()
    {
        var inputs = "[" + ExpenseIdInput + """, {"name": "lines", "meaning": "The expense lines.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"fields": [{"name": "category", "meaning": "The line category.", "type": "text", "required": true}, {"name": "evidence", "meaning": "The receipt evidence.", "type": "object", "required": true, "fields": [{"name": "note", "meaning": "The evidence note.", "type": "text", "required": true}]}, {"name": "tags", "meaning": "The line tags.", "type": "list", "required": true, "items": {"type": "text"}}]}}]""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("inputs", inputs)));
    }

    /// <summary>A nested list field with no items and a nested grouping object with no fields report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void NestedRowShapesWithoutItemsOrFieldsReport()
    {
        var listWithoutItems = "[" + ExpenseIdInput + """, {"name": "lines", "meaning": "The expense lines.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"fields": [{"name": "tags", "meaning": "The line tags.", "type": "list", "required": true}]}}]""";
        var objectWithoutFields = "[" + ExpenseIdInput + """, {"name": "lines", "meaning": "The expense lines.", "type": "list", "required": true, "origin": "caller", "classification": "internal", "items": {"fields": [{"name": "evidence", "meaning": "The receipt evidence.", "type": "object", "required": true, "fields": []}]}}]""";

        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", listWithoutItems)));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", objectWithoutFields)));
    }

    /// <summary>An object input carrying a discriminator and a variants array passes the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void ObjectInputWithVariantsPasses()
    {
        var payment = """{"name": "payment", "meaning": "How the expense is paid.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "method", "meaning": "The payment method.", "type": "text", "required": true}, {"name": "amount", "meaning": "The payment amount.", "type": "decimal", "required": true}], "discriminator": "method", "variants": [{"value": "card", "fields": [{"name": "cardholder", "meaning": "The card holder.", "type": "text", "required": true}, {"name": "cardLastFour", "meaning": "The last four card digits.", "type": "text", "required": true}]}, {"value": "transfer", "fields": [{"name": "iban", "meaning": "The transfer account.", "type": "text", "required": true}]}]}""";
        var objectForm = """{"name": "payment", "meaning": "How the expense is paid.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "method", "meaning": "The payment method.", "type": "text", "required": true}, {"name": "amount", "meaning": "The payment amount.", "type": "decimal", "required": true}], "variants": {"discriminator": "method", "variants": [{"value": "card", "fields": [{"name": "cardholder", "meaning": "The card holder.", "type": "text", "required": true}]}]}}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("inputs", "[" + payment + "]")));
        Assert.Empty(UseCaseProblems(WithUseCaseField("inputs", "[" + objectForm + "]")));
    }

    /// <summary>A variant with no value, an empty variants array and variants on a scalar input report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void BrokenVariantsReport()
    {
        var variantWithoutValue = """{"name": "payment", "meaning": "How the expense is paid.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "method", "meaning": "The payment method.", "type": "text", "required": true}, {"name": "amount", "meaning": "The payment amount.", "type": "decimal", "required": true}], "discriminator": "method", "variants": [{"fields": [{"name": "iban", "meaning": "The transfer account.", "type": "text", "required": true}]}]}""";
        var emptyVariants = """{"name": "payment", "meaning": "How the expense is paid.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "fields": [{"name": "method", "meaning": "The payment method.", "type": "text", "required": true}, {"name": "amount", "meaning": "The payment amount.", "type": "decimal", "required": true}], "variants": []}""";
        var variantsOnScalar = """{"name": "note", "meaning": "The expense note.", "type": "text", "required": true, "origin": "caller", "classification": "internal", "variants": [{"value": "card", "fields": [{"name": "iban", "meaning": "The transfer account.", "type": "text", "required": true}]}]}""";

        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", "[" + variantWithoutValue + "]")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", "[" + emptyVariants + "]")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", "[" + variantsOnScalar + "]")));
    }

    /// <summary>An object input following a reusable shape passes the schema, and a shape reference outside the shape identifier form reports.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void InputWithShapeReferencePassesAndBadShapeReports()
    {
        var shaped = """{"name": "receipt", "meaning": "The receipt details.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "shape": "shape/spending.receipt-details", "fields": [{"name": "merchant", "meaning": "The merchant on the receipt.", "type": "text", "required": true}, {"name": "receiptDate", "meaning": "The date on the receipt.", "type": "date", "required": true}]}""";
        var withoutDot = """{"name": "receipt", "meaning": "The receipt details.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "shape": "shape/receipt-details", "fields": [{"name": "merchant", "meaning": "The merchant on the receipt.", "type": "text", "required": true}, {"name": "receiptDate", "meaning": "The date on the receipt.", "type": "date", "required": true}]}""";
        var withUnderscore = """{"name": "receipt", "meaning": "The receipt details.", "type": "object", "required": true, "origin": "caller", "classification": "internal", "shape": "shape/spending.receipt_details", "fields": [{"name": "merchant", "meaning": "The merchant on the receipt.", "type": "text", "required": true}, {"name": "receiptDate", "meaning": "The date on the receipt.", "type": "date", "required": true}]}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("inputs", "[" + shaped + "]")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", "[" + withoutDot + "]")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("inputs", "[" + withUnderscore + "]")));
    }

    /// <summary>A use case naming the reusable shapes its inputs follow passes the schema, and a bare shape name or an empty list reports.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void UseCaseWithUsesShapesPassesAndBadUsesShapesReports()
    {
        Assert.Empty(UseCaseProblems(WithUseCaseField("usesShapes", """["shape/spending.receipt-details"]""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("usesShapes", """["receipt-details"]""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("usesShapes", "[]")));
    }

    /// <summary>Cross-field input constraints of every kind pass the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void InputConstraintsPass()
    {
        var constraints = """[{"kind": "exactly-one-of", "fields": ["cardPayment", "transferPayment"], "code": "payment-exactly-one", "message": "Exactly one payment method pays the expense."}, {"kind": "at-least-one-of", "fields": ["receiptId", "receiptReference"], "code": "receipt-required", "message": "The expense names its receipt."}, {"kind": "all-or-none", "fields": ["note", "attachment"], "code": "note-with-attachment", "message": "A note travels with its attachment."}, {"kind": "min-items", "fields": ["lines"], "min": 1, "max": 20, "code": "lines-count", "message": "The expense holds between one and twenty lines."}, {"kind": "format", "fields": ["receiptUrl"], "format": "https-url", "code": "receipt-url-format", "message": "The receipt link is an https address."}, {"kind": "format", "fields": ["periodStart", "periodEnd"], "format": "date-range", "min": "periodStart", "max": "periodEnd", "code": "period-range", "message": "The period ends after it starts."}]""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("inputConstraints", constraints)));
    }

    /// <summary>An unknown constraint kind, an empty fields list, a format constraint with no format or an unknown format, and a negative bound report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void InvalidInputConstraintsReport()
    {
        Assert.NotEmpty(ConstraintProblems("""{"kind": "some-of", "fields": ["lines"]}"""));
        Assert.NotEmpty(ConstraintProblems("""{"kind": "exactly-one-of", "fields": []}"""));
        Assert.NotEmpty(ConstraintProblems("""{"kind": "exactly-one-of"}"""));
        Assert.NotEmpty(ConstraintProblems("""{"kind": "format", "fields": ["receiptUrl"]}"""));
        Assert.NotEmpty(ConstraintProblems("""{"kind": "format", "fields": ["receiptUrl"], "format": "url"}"""));
        Assert.NotEmpty(ConstraintProblems("""{"kind": "min-items", "fields": ["lines"], "min": -1}"""));
    }

    /// <summary>Access admitting and denying caller kinds, with the refusal a denied kind answers, passes the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void CallerKindsPass()
    {
        var access = """{"grant": "permission/submit-expense", "tenant": "own", "callerKinds": ["person", "service"], "deniedCallerKinds": ["device"], "callerRefusal": "refusal/spending.caller-kind-denied"}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("access", access)));
    }

    /// <summary>An unknown caller kind, an empty caller kinds list and a caller refusal outside the refusal identifier form report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void UnknownCallerKindsReport()
    {
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("access", """{"grant": "signed-in", "tenant": "own", "callerKinds": ["robot"]}""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("access", """{"grant": "signed-in", "tenant": "own", "callerKinds": []}""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("access", """{"grant": "signed-in", "tenant": "own", "callerRefusal": "denied"}""")));
    }

    /// <summary>An audit target template over the inputs passes the schema, as the target and as its own audit field.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void AuditTargetTemplatePasses()
    {
        var asTarget = """{"level": "required", "category": "monetary-action", "target": "{expenseId}:{periodCode}", "targetKind": "expense"}""";
        var asField = """{"level": "required", "category": "monetary-action", "targetKind": "expense", "auditTargetTemplate": "{expenseId}:{periodCode}"}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", asTarget)));
        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", asField)));
    }

    /// <summary>A conditional audit target passes the schema, as the target and as its own audit field.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void AuditTargetConditionalPasses()
    {
        var conditional = """{"kind": "conditional", "when": "isCorrection", "then": "correctedExpenseId", "else": "expenseId"}""";
        var asTarget = """{"level": "required", "category": "monetary-action", "target": """ + conditional + """, "targetKind": "expense"}""";
        var asField = """{"level": "required", "category": "monetary-action", "targetKind": "expense", "auditTargetConditional": """ + conditional + "}";

        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", asTarget)));
        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", asField)));
    }

    /// <summary>An audit target carried by an outputs field, with and without a template over it, passes the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void AuditTargetFromOutputPasses()
    {
        var withTemplate = """{"level": "required", "category": "monetary-action", "target": {"from": "outputs", "field": "expenseId", "template": "expense:{expenseId}"}, "targetKind": "expense"}""";
        var withoutTemplate = """{"level": "required", "category": "monetary-action", "target": {"from": "outputs", "field": "expenseId"}, "targetKind": "expense"}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", withTemplate)));
        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", withoutTemplate)));
    }

    /// <summary>An audit reason template and an audit reason carried by an outputs field pass the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void AuditReasonTemplateAndFromOutputPass()
    {
        var withTemplate = """{"level": "required", "category": "monetary-action", "target": "expenseId", "targetKind": "expense", "reasonTemplate": "Expense {expenseId} submitted by {employeeId}."}""";
        var fromOutput = """{"level": "required", "category": "monetary-action", "target": "expenseId", "targetKind": "expense", "reasonFromOutput": {"from": "outputs", "field": "reason"}}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", withTemplate)));
        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", fromOutput)));
    }

    /// <summary>A conditional target with no else input or an unknown kind, a target template with no placeholder, an outputs source outside outputs, and an audit reason beside level none report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void InvalidAuditTargetsReport()
    {
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("audit", """{"level": "required", "category": "monetary-action", "target": {"kind": "conditional", "when": "isCorrection", "then": "correctedExpenseId"}, "targetKind": "expense"}""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("audit", """{"level": "required", "category": "monetary-action", "target": {"kind": "whenever", "when": "isCorrection", "then": "correctedExpenseId", "else": "expenseId"}, "targetKind": "expense"}""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("audit", """{"level": "required", "category": "monetary-action", "targetKind": "expense", "auditTargetTemplate": "expenseId"}""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("audit", """{"level": "required", "category": "monetary-action", "target": "expenseId", "targetKind": "expense", "reasonFromOutput": {"from": "inputs", "field": "reason"}}""")));
        Assert.NotEmpty(UseCaseProblems(WithUseCaseField("audit", """{"level": "none", "targetKind": "No audit entry.", "reasonTemplate": "No reason."}""")));
    }

    /// <summary>The batch and per-record audit targets the schema already accepted keep passing.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void ExistingAuditTargetsStillPass()
    {
        var batch = """{"level": "required", "category": "background-process-change", "target": {"kind": "batch", "by": "periodCode"}, "targetKind": "expense"}""";
        var perRecord = """{"level": "required", "category": "monetary-action", "target": {"kind": "per-record", "aggregate": "aggregate/spending.expense"}, "targetKind": "expense"}""";

        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", batch)));
        Assert.Empty(UseCaseProblems(WithUseCaseField("audit", perRecord)));
    }

    /// <summary>A read model keyed by its aggregate, the key form the schema already accepted, keeps passing.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void ReadModelAggregateKeyStillPasses()
    {
        Assert.Empty(ReadModelProblems(ReadModelBaseline));
    }

    /// <summary>A read model keyed by a tuple of fields, by an aggregate with its key fields, and by a key array passes the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void ReadModelTupleAndCompositeKeysPass()
    {
        Assert.Empty(ReadModelProblems(WithReadModelField("keyedBy", "\"(tenantId, expenseId)\"")));
        Assert.Empty(ReadModelProblems(WithReadModelField("keyedBy", """{"aggregate": "aggregate/spending.expense", "fields": ["tenantId", "expenseId"]}""")));
        Assert.Empty(ReadModelProblems(WithReadModelField("keyedBy", """["aggregate/spending.expense", "tenantId", "expenseId"]""")));
    }

    /// <summary>A malformed tuple key, a composite key with no fields or an aggregate outside the aggregate identifier form, and an empty key fields list report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void InvalidReadModelKeysReport()
    {
        Assert.NotEmpty(ReadModelProblems(WithReadModelField("keyedBy", "\"(expenseId\"")));
        Assert.NotEmpty(ReadModelProblems(WithReadModelField("keyedBy", """{"aggregate": "aggregate/spending.expense"}""")));
        Assert.NotEmpty(ReadModelProblems(WithReadModelField("keyedBy", """{"aggregate": "expense", "fields": ["tenantId"]}""")));
        Assert.NotEmpty(ReadModelProblems(WithReadModelField("keyedBy", """{"aggregate": "aggregate/spending.expense", "fields": []}""")));
    }

    /// <summary>A read model field unwinding a child collection and joined from a source read model passes the schema.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void ReadModelFieldWithEachAndJoinPasses()
    {
        var fields = """[{"name": "expenseId", "meaning": "The expense the line belongs to.", "type": "id", "identifies": "aggregate/spending.expense", "from": "integration-event/expense-submitted#expenseId", "classification": "internal"}, {"name": "lineAmount", "meaning": "The amount of the unwound line.", "type": "money", "from": "integration-event/expense-submitted#lineAmount", "classification": "internal", "each": "lines", "joinOn": {"source": "read-model/reporting.expense-line", "localField": "expenseId", "foreignField": "expenseId", "field": "amount"}}]""";

        Assert.Empty(ReadModelProblems(WithReadModelField("fields", fields)));
    }

    /// <summary>A join with no copied field and an empty unwind path report.</summary>
    /// <proves>litespec/core/model#keep-shape-rules-in-the-schema</proves>
    [Fact]
    public void InvalidReadModelJoinReports()
    {
        var joinWithoutField = """[{"name": "lineAmount", "meaning": "The amount of the unwound line.", "type": "money", "from": "integration-event/expense-submitted#lineAmount", "classification": "internal", "joinOn": {"source": "read-model/reporting.expense-line", "localField": "expenseId", "foreignField": "expenseId"}}]""";
        var emptyEach = """[{"name": "lineAmount", "meaning": "The amount of the unwound line.", "type": "money", "from": "integration-event/expense-submitted#lineAmount", "classification": "internal", "each": ""}]""";

        Assert.NotEmpty(ReadModelProblems(WithReadModelField("fields", joinWithoutField)));
        Assert.NotEmpty(ReadModelProblems(WithReadModelField("fields", emptyEach)));
    }

    /// <summary>The problems the record schema reports for the use case holding <paramref name="json" /> as its fields.</summary>
    /// <param name="json">The use case record fields as JSON.</param>
    /// <returns>The problem messages, empty when the schema accepts the record.</returns>
    static List<string> UseCaseProblems(string json) => SchemaProblems("use-case", UseCaseId, json);

    /// <summary>The problems the record schema reports for the read model holding <paramref name="json" /> as its fields.</summary>
    /// <param name="json">The read model record fields as JSON.</param>
    /// <returns>The problem messages, empty when the schema accepts the record.</returns>
    static List<string> ReadModelProblems(string json) => SchemaProblems("read-model", ReadModelId, json);

    /// <summary>The problems the record schema reports for a use case holding the one input constraint.</summary>
    /// <param name="constraint">The input constraint as JSON.</param>
    /// <returns>The problem messages, empty when the schema accepts the record.</returns>
    static List<string> ConstraintProblems(string constraint) =>
        UseCaseProblems(WithUseCaseField("inputConstraints", "[" + constraint + "]"));

    /// <summary>The baseline use case fields with one field set to a JSON value.</summary>
    /// <param name="field">The field to set.</param>
    /// <param name="value">The JSON value.</param>
    /// <returns>The use case fields as JSON.</returns>
    static string WithUseCaseField(string field, string value) => SetField(UseCaseBaseline, field, value);

    /// <summary>The baseline read model fields with one field set to a JSON value.</summary>
    /// <param name="field">The field to set.</param>
    /// <param name="value">The JSON value.</param>
    /// <returns>The read model fields as JSON.</returns>
    static string WithReadModelField(string field, string value) => SetField(ReadModelBaseline, field, value);

    /// <summary>The fields as JSON with one field set to a JSON value.</summary>
    /// <param name="json">The record fields as JSON.</param>
    /// <param name="field">The field to set.</param>
    /// <param name="value">The JSON value.</param>
    /// <returns>The fields as JSON.</returns>
    static string SetField(string json, string field, string value)
    {
        var fields = (JsonNode.Parse(json) as JsonObject)!;
        fields[field] = JsonNode.Parse(value);
        return fields.ToJsonString();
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

            if (record["kind"] is JsonValue kind
                && kind.TryGetValue<string>(out var kindText)
                && kindText == "command"
                && record["idempotency"] is null)
            {
                record["idempotency"] = JsonNode.Parse("""{"mode": "none", "reason": "Sample."}""");
            }
        }

        return record;
    }
}
