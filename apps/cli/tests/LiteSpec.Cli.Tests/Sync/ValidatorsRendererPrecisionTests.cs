using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves the structural validator renderer never over-validates optional inputs, skips empty collection loops, and emits declared bounds and 422 identity handling.</summary>
public sealed class ValidatorsRendererPrecisionTests
{
    /// <summary>Builds one validator field with the PascalCase property name of its camelCase record name.</summary>
    /// <param name="name">The field name as written in YAML.</param>
    /// <param name="type">The record field type.</param>
    /// <param name="required">Whether the field is required.</param>
    /// <param name="identifies">The optional identifies target.</param>
    /// <param name="choices">The declared choice strings.</param>
    /// <param name="unique">Whether the scalar list or item is unique.</param>
    /// <param name="minItems">The minimum list item count.</param>
    /// <param name="uniqueFields">The row field names forming a row-list uniqueness key.</param>
    /// <param name="nestedTypeName">The part record name for an object or row-list field.</param>
    /// <param name="scalarItem">The scalar item descriptor of a scalar list.</param>
    /// <param name="nestedFields">The nested fields of an object or row-list field.</param>
    /// <param name="nonEmpty">Whether a required collection must be non-empty.</param>
    /// <param name="min">The inclusive numeric minimum.</param>
    /// <param name="max">The inclusive numeric maximum.</param>
    /// <param name="exclusiveMin">The exclusive numeric minimum.</param>
    /// <param name="exclusiveMax">The exclusive numeric maximum.</param>
    /// <param name="minLength">The minimum string length.</param>
    /// <param name="maxLength">The maximum string length.</param>
    /// <param name="validationStatus">The HTTP status declared for identity validation.</param>
    /// <returns>The validator field descriptor.</returns>
    private static ValidatorsRenderer.ValidatorField Field(
        string name,
        string type,
        bool required,
        string? identifies = null,
        IReadOnlyList<string>? choices = null,
        bool unique = false,
        int? minItems = null,
        IReadOnlyList<string>? uniqueFields = null,
        string? nestedTypeName = null,
        ValidatorsRenderer.ValidatorField? scalarItem = null,
        IReadOnlyList<ValidatorsRenderer.ValidatorField>? nestedFields = null,
        bool nonEmpty = false,
        decimal? min = null,
        decimal? max = null,
        decimal? exclusiveMin = null,
        decimal? exclusiveMax = null,
        int? minLength = null,
        int? maxLength = null,
        int? validationStatus = null) =>
        new(
            name,
            PropertyOf(name),
            type,
            required,
            identifies,
            choices ?? [],
            [],
            null,
            unique,
            minItems,
            uniqueFields ?? [],
            nestedTypeName,
            scalarItem,
            nestedFields,
            NonEmpty: nonEmpty,
            Min: min,
            Max: max,
            ExclusiveMin: exclusiveMin,
            ExclusiveMax: exclusiveMax,
            MinLength: minLength,
            MaxLength: maxLength,
            ValidationStatus: validationStatus);

    /// <summary>The PascalCase property name of a camelCase field name.</summary>
    /// <param name="name">The field name.</param>
    /// <returns>The property name with its first letter uppercased.</returns>
    private static string PropertyOf(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    /// <summary>Renders one validator for the given fields.</summary>
    /// <param name="fields">The validator fields.</param>
    /// <returns>The rendered validator source text.</returns>
    private static string Render(params ValidatorsRenderer.ValidatorField[] fields) =>
        ValidatorsRenderer.RenderDotnet(new ValidatorsRenderer.ValidatorSpec(
            "use-case/tasks.add-todo-item",
            "Add todo item",
            "command",
            "AddTodoItemCommand",
            "TodoReference.Tasks.Application.UseCases.TodoLists.AddTodoItem",
            "TodoReference.Tasks.Application.UseCases.TodoLists.AddTodoItem.Inputs",
            fields,
            []));

    /// <summary>An optional collection with a plain scalar item emits no non-empty check, no presence check, and no loop.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalCollectionEmitsNoNonEmptyCheckAndNoLoop()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            scalarItem: Field("tagsItem", "text", required: true)));

        Assert.DoesNotContain("message.Tags", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
        Assert.DoesNotContain("for (var", text);
    }

    /// <summary>Declaring nonEmpty on an optional collection still emits no non-empty check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalCollectionWithNonEmptyDeclaredStillEmitsNoCountCheck()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            nonEmpty: true,
            scalarItem: Field("tagsItem", "text", required: true)));

        Assert.DoesNotContain("message.Tags", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
        Assert.DoesNotContain("for (var", text);
    }

    /// <summary>A required collection without nonEmpty emits only the null check and no loop for a plain scalar item.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredCollectionWithoutNonEmptyEmitsNullCheckOnly()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: true,
            scalarItem: Field("tagsItem", "text", required: true)));

        Assert.Contains("if (message.Tags is not { } tags)", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
        Assert.DoesNotContain("for (var", text);
    }

    /// <summary>A required collection with nonEmpty true emits the Count greater than zero check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredCollectionWithNonEmptyEmitsCountCheck()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: true,
            nonEmpty: true,
            scalarItem: Field("tagsItem", "text", required: true)));

        Assert.Contains("if (message.Tags is not { Count: > 0 } tags)", text);
        Assert.DoesNotContain("for (var", text);
    }

    /// <summary>An optional collection with minItems emits the item-count check only inside the present guard.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalCollectionWithMinItemsEmitsCountCheckWhenPresent()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            minItems: 2,
            scalarItem: Field("tagsItem", "text", required: true)));

        Assert.Contains("if (message.Tags is { } tags)", text);
        Assert.Contains("tags.Count < 2", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
        Assert.DoesNotContain("for (var", text);
    }

    /// <summary>An optional string emits no required check but still emits its declared length bounds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalStringEmitsNoRequiredCheckButEmitsLengthBounds()
    {
        var text = Render(Field("title", "text", required: false, minLength: 3, maxLength: 10));

        Assert.DoesNotContain("string.IsNullOrWhiteSpace(message.Title)", text);
        Assert.Contains("message.Title is not null && message.Title.Length < 3", text);
        Assert.Contains("message.Title is not null && message.Title.Length > 10", text);
        Assert.Contains("\"invalid-length\"", text);
    }

    /// <summary>A required string emits both the required check and its declared length bounds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredStringEmitsRequiredAndLengthChecks()
    {
        var text = Render(Field("title", "text", required: true, minLength: 3));

        Assert.Contains("string.IsNullOrWhiteSpace(message.Title)", text);
        Assert.Contains("message.Title is not null && message.Title.Length < 3", text);
    }

    /// <summary>An optional nested object emits no required check for the object itself and guards its child checks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalNestedObjectEmitsNoRequiredCheck()
    {
        var text = Render(Field(
            "address",
            "object",
            required: false,
            nestedFields: [Field("postalCode", "text", required: true)]));

        Assert.Contains("if (message.Address is { } address)", text);
        Assert.DoesNotContain("\"A address is required.\"", text);
        Assert.Contains("\"A postal code is required.\"", text);
    }

    /// <summary>A required vowel-initial field opens its failure message with the article the label sound needs.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredVowelInitialFieldUsesAnArticle()
    {
        var text = Render(
            Field("invoice", "text", required: true),
            Field("entry", "text", required: true));

        Assert.Contains("\"An invoice is required.\"", text);
        Assert.Contains("\"An entry is required.\"", text);
        Assert.DoesNotContain("\"A invoice is required.\"", text);
        Assert.DoesNotContain("\"A entry is required.\"", text);
    }

    /// <summary>A required nested child with a vowel-initial label opens its failure message with the agreed article.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredNestedChildWithVowelInitialLabelUsesAnArticle()
    {
        var text = Render(Field(
            "address",
            "object",
            required: false,
            nestedFields: [Field("entry", "text", required: true)]));

        Assert.Contains("\"An entry is required.\"", text);
        Assert.DoesNotContain("\"A entry is required.\"", text);
    }

    /// <summary>A validator without a title falls back to a descriptive summary built from the use case stem, never the bare record identifier.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void EmptyTitleValidatorSummaryIsDescriptiveNotBareId()
    {
        var text = ValidatorsRenderer.RenderDotnet(new ValidatorsRenderer.ValidatorSpec(
            "use-case/tasks.add-todo-item",
            "",
            "command",
            "AddTodoItemCommand",
            "TodoReference.Tasks.Application.UseCases.TodoLists.AddTodoItem",
            "TodoReference.Tasks.Application.UseCases.TodoLists.AddTodoItem.Inputs",
            [Field("title", "text", required: true)],
            []));

        Assert.Contains("Checks the structural input of Add todo item before Domain runs.", text);
        Assert.DoesNotContain("input of use-case/tasks.add-todo-item", text);
    }

    /// <summary>A rendered validator opens with the unified generated header and keeps the usings its body uses.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ValidatorHeaderIsUnifiedAndKeepsUsedUsings()
    {
        var text = Render(Field("title", "text", required: true));

        Assert.StartsWith("// Written by litespec sync from the records. Edit the records, then run litespec sync.\n// <auto-generated/>\n#nullable enable\n", text);
        Assert.DoesNotContain("// <auto-generated />", text);
        Assert.Contains("using System.Collections.Generic;", text);
        Assert.Contains("using System.Threading.Tasks;", text);
    }

    /// <summary>Declared inclusive and exclusive numeric bounds emit comparison checks with the out-of-range code.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void NumericBoundsEmitInclusiveAndExclusiveChecks()
    {
        var text = Render(
            Field("priority", "integer", required: false, min: 1, max: 5),
            Field("score", "decimal", required: false, exclusiveMin: 0, exclusiveMax: 100));

        Assert.Contains("message.Priority < 1", text);
        Assert.Contains("message.Priority > 5", text);
        Assert.Contains("message.Score <= 0", text);
        Assert.Contains("message.Score >= 100", text);
        Assert.Contains("The priority must be at least 1.", text);
        Assert.Contains("The score must be greater than 0.", text);
        Assert.Contains("\"out-of-range\"", text);
    }

    /// <summary>A unique scalar list emits a per-element loop with the duplicate check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScalarListWithUniqueItemsEmitsLoop()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            unique: true,
            scalarItem: Field("tagsItem", "text", required: true)));

        Assert.Contains("for (var index = 0; index < tags.Count; index++)", text);
        Assert.Contains("new HashSet<string>(StringComparer.Ordinal)", text);
        Assert.Contains("\"duplicate\"", text);
    }

    /// <summary>A scalar list whose items declare numeric bounds emits a loop carrying the bound checks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ScalarListWithItemBoundsEmitsLoopWithBoundChecks()
    {
        var text = Render(Field(
            "scores",
            "list",
            required: false,
            scalarItem: Field("scoresItem", "integer", required: true, min: 1, max: 5)));

        Assert.Contains("for (var index = 0; index < scores.Count; index++)", text);
        Assert.Contains("item < 1", text);
        Assert.Contains("item > 5", text);
    }

    /// <summary>Identity fields declared with validation status 422 emit no empty-identity check for typed or Guid identities.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ValidationStatus422IdentityOmitsDefaultCheck()
    {
        var text = Render(
            Field("todoListId", "id", required: true, identifies: "aggregate/tasks.todo-list", validationStatus: 422),
            Field("correlationId", "id", required: true, validationStatus: 422));

        Assert.DoesNotContain("message.TodoListId == default", text);
        Assert.DoesNotContain("message.CorrelationId == Guid.Empty", text);
        Assert.DoesNotContain("\"A todo list id is required.\"", text);
    }

    /// <summary>An identity field declared with validation status 400 still emits the empty-identity check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void ValidationStatus400IdentityStillEmitsDefaultCheck()
    {
        var text = Render(Field(
            "todoListId",
            "id",
            required: true,
            identifies: "aggregate/tasks.todo-list",
            validationStatus: 400));

        Assert.Contains("message.TodoListId == default", text);
        Assert.Contains("\"A todo list id is required.\"", text);
    }

    /// <summary>An optional discriminated object guards the variant switch behind a not-null check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalDiscriminatedObjectGuardsVariantSwitch()
    {
        var payload = new ValidatorsRenderer.ValidatorField(
            "payload",
            "Payload",
            "object",
            false,
            null,
            [],
            [],
            null,
            false,
            null,
            [],
            "AddTodoItemCommandPayload",
            null,
            [],
            Discriminator: "kind",
            Variants: [new ValidatorsRenderer.ValidatorVariant("note", [Field("text", "text", required: true)])]);

        var text = Render(payload);

        Assert.Contains("if (message.Payload is not null)", text);
        Assert.Contains("            switch (message.Payload.Kind)", text);
        Assert.DoesNotContain("\n        switch (message.Payload.Kind)", text);
    }

    /// <summary>Record fields parse optional, nonEmpty, numeric and length bounds, and validation status into the rendered checks.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RecordFieldsParseOptionalNonEmptyBoundsAndValidationStatus()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case",
            "use-case/tasks.add-todo-item",
            Path.Combine(temp.Path, "add-todo-item.yaml"),
            """{"title": "Add todo item", "kind": "command", "inputs": [{"name": "todoListId", "meaning": "The owning list.", "type": "id", "identifies": "aggregate/tasks.todo-list", "required": true, "validationStatus": 422}, {"name": "title", "meaning": "Item title.", "type": "text", "required": true, "minLength": 3, "maxLength": 120}, {"name": "priority", "meaning": "Priority.", "type": "integer", "min": 1, "max": 5}, {"name": "tags", "meaning": "Tags.", "type": "list", "optional": true, "nonEmpty": false, "items": {"type": "text"}}, {"name": "lines", "meaning": "Lines.", "type": "list", "required": true, "nonEmpty": true, "items": {"fields": [{"name": "code", "meaning": "Code.", "type": "text", "required": true}, {"name": "note", "meaning": "Note.", "type": "text", "optional": true}]}}]}""");

        var errors = new List<string>();
        var fields = ValidatorsRenderer.ReadValidatorFields(record, "AddTodoItemCommand", errors);

        Assert.Empty(errors);

        var todoListId = Assert.Single(fields, field => field.Name == "todoListId");
        Assert.True(todoListId.Required);
        Assert.Equal(422, todoListId.ValidationStatus);

        var title = Assert.Single(fields, field => field.Name == "title");
        Assert.Equal(3, title.MinLength);
        Assert.Equal(120, title.MaxLength);

        var priority = Assert.Single(fields, field => field.Name == "priority");
        Assert.False(priority.Required);
        Assert.Equal(1m, priority.Min);
        Assert.Equal(5m, priority.Max);

        var tags = Assert.Single(fields, field => field.Name == "tags");
        Assert.False(tags.Required);
        Assert.False(tags.NonEmpty);
        Assert.NotNull(tags.ScalarItem);

        var lines = Assert.Single(fields, field => field.Name == "lines");
        Assert.True(lines.Required);
        Assert.True(lines.NonEmpty);

        var note = Assert.Single(lines.NestedFields!, field => field.Name == "note");
        Assert.False(note.Required);

        var text = Render([.. fields]);

        Assert.Contains("message.Lines is not { Count: > 0 } lines", text);
        Assert.DoesNotContain("message.TodoListId == default", text);
        Assert.Contains("message.Priority < 1", text);
        Assert.Contains("message.Title is not null && message.Title.Length < 3", text);
        Assert.DoesNotContain("\"A note is required.\"", text);
    }

    /// <summary>A required list nested in a row without nonEmpty emits only the null presence check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredListNestedInRowWithoutNonEmptyEmitsNullCheckOnly()
    {
        var text = Render(Field(
            "lines",
            "list",
            required: true,
            nestedFields: [Field(
                "tags",
                "list",
                required: true,
                scalarItem: Field("tagsItem", "text", required: true))]));

        Assert.Contains("if (row.Tags is null)", text);
        Assert.DoesNotContain("row.Tags.Count == 0", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
    }

    /// <summary>A required list nested in a row with nonEmpty true emits the Count equals zero presence check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredListNestedInRowWithNonEmptyEmitsCountCheck()
    {
        var text = Render(Field(
            "lines",
            "list",
            required: true,
            nestedFields: [Field(
                "tags",
                "list",
                required: true,
                nonEmpty: true,
                scalarItem: Field("tagsItem", "text", required: true))]));

        Assert.Contains("if (row.Tags is null || row.Tags.Count == 0)", text);
    }

    /// <summary>A required list nested in a group object without nonEmpty emits only the null presence check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredListNestedInGroupWithoutNonEmptyEmitsNullCheckOnly()
    {
        var text = Render(Field(
            "address",
            "object",
            required: true,
            nestedFields: [Field(
                "tags",
                "list",
                required: true,
                scalarItem: Field("tagsItem", "text", required: true))]));

        Assert.Contains("if (address.Tags is null)", text);
        Assert.DoesNotContain("address.Tags.Count == 0", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
    }

    /// <summary>A required list nested in a group object with nonEmpty true emits the Count equals zero presence check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredListNestedInGroupWithNonEmptyEmitsCountCheck()
    {
        var text = Render(Field(
            "address",
            "object",
            required: true,
            nestedFields: [Field(
                "tags",
                "list",
                required: true,
                nonEmpty: true,
                scalarItem: Field("tagsItem", "text", required: true))]));

        Assert.Contains("if (address.Tags is null || address.Tags.Count == 0)", text);
    }

    /// <summary>A required list nested in a variant without nonEmpty emits only the null presence check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredListNestedInVariantWithoutNonEmptyEmitsNullCheckOnly()
    {
        var payload = new ValidatorsRenderer.ValidatorField(
            "payload",
            "Payload",
            "object",
            true,
            null,
            [],
            [],
            null,
            false,
            null,
            [],
            "AddTodoItemCommandPayload",
            null,
            [],
            Discriminator: "kind",
            Variants: [new ValidatorsRenderer.ValidatorVariant("note", [Field(
                "tags",
                "list",
                required: true,
                scalarItem: Field("tagsItem", "text", required: true))])]);

        var text = Render(payload);

        Assert.Contains("if (message.Payload.Tags is null)", text);
        Assert.DoesNotContain("message.Payload.Tags.Count == 0", text);
        Assert.DoesNotContain("{ Count: > 0 }", text);
    }

    /// <summary>A required list nested in a variant with nonEmpty true emits the Count equals zero presence check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredListNestedInVariantWithNonEmptyEmitsCountCheck()
    {
        var payload = new ValidatorsRenderer.ValidatorField(
            "payload",
            "Payload",
            "object",
            true,
            null,
            [],
            [],
            null,
            false,
            null,
            [],
            "AddTodoItemCommandPayload",
            null,
            [],
            Discriminator: "kind",
            Variants: [new ValidatorsRenderer.ValidatorVariant("note", [Field(
                "tags",
                "list",
                required: true,
                nonEmpty: true,
                scalarItem: Field("tagsItem", "text", required: true))])]);

        var text = Render(payload);

        Assert.Contains("if (message.Payload.Tags is null || message.Payload.Tags.Count == 0)", text);
    }

    /// <summary>An optional choice scalar item admitted by uniqueness emits only the guarded membership check and no required check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalChoiceScalarItemEmitsNoRequiredCheck()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            unique: true,
            scalarItem: Field("tagsItem", "choice", required: false, choices: ["urgent", "damage"])));

        Assert.Contains("for (var index = 0; index < tags.Count; index++)", text);
        Assert.DoesNotContain("string.IsNullOrWhiteSpace(item)", text);
        Assert.Contains("if (item is not null && !AllowedTagsItemChoices.Contains(item))", text);
    }

    /// <summary>An optional choice scalar item with declared choices emits the guarded membership check without uniqueness or bounds.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void OptionalChoiceScalarItemWithDeclaredChoicesEmitsMembershipCheckOnly()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            scalarItem: Field("tagsItem", "choice", required: false, choices: ["urgent", "damage"])));

        Assert.Contains("for (var index = 0; index < tags.Count; index++)", text);
        Assert.DoesNotContain("string.IsNullOrWhiteSpace(item)", text);
        Assert.Contains("if (item is not null && !AllowedTagsItemChoices.Contains(item))", text);
    }

    /// <summary>A required choice scalar item still emits the required check before the membership check.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void RequiredChoiceScalarItemEmitsRequiredCheck()
    {
        var text = Render(Field(
            "tags",
            "list",
            required: false,
            unique: true,
            scalarItem: Field("tagsItem", "choice", required: true, choices: ["urgent", "damage"])));

        Assert.Contains("if (string.IsNullOrWhiteSpace(item))", text);
        Assert.Contains("else if (!AllowedTagsItemChoices.Contains(item))", text);
    }
}
