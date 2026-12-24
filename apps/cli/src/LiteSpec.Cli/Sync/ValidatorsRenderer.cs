using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the structural validators the use case records determine: one
///     <c>internal sealed partial class {Message}Validator</c> implementing
///     <c>ICommandValidator&lt;{Message}&gt;</c> or <c>IQueryValidator&lt;{Message}&gt;</c>
///     under <c>Application/UseCases/{Aggregates}/{Stem}/</c> or
///     <c>Application/UseCases/Module/{Stem}/</c>, checking required fields, choice
///     membership, file content types and byte-converted size limits, unique row fields,
///     and required nested row fields, returning <c>Validity.Valid</c> when empty and
///     calling <c>partial void ValidateCrossFieldRules</c> for cross-field custom checks. Optional
///     fields are never required-checked, collection non-empty checks appear only when
///     <c>nonEmpty: true</c> is declared on a required collection, declared numeric and string
///     length bounds are enforced, and identity fields declared with <c>validationStatus: 422</c>
///     defer empty checks to domain rules.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ValidatorsRenderer
{
    /// <summary>One declared input field along with its resolved C# property name and nested fields.</summary>
    /// <param name="Name">The field name as written in YAML.</param>
    /// <param name="PropertyName">The PascalCase C# property name on the containing record.</param>
    /// <param name="Type">The record field type.</param>
    /// <param name="Required">Whether the field is required in its context.</param>
    /// <param name="Identifies">The optional <c>identifies</c> target.</param>
    /// <param name="Choices">The declared allowed choice strings, if any.</param>
    /// <param name="ContentTypes">The declared allowed file media types, if any.</param>
    /// <param name="MaxSizeBytes">The declared maximum file size in bytes, or null.</param>
    /// <param name="Unique">Whether a scalar list or scalar item is declared unique.</param>
    /// <param name="MinItems">The minimum list item count, or null.</param>
    /// <param name="UniqueFields">The row field names forming the uniqueness key of a row list.</param>
    /// <param name="NestedTypeName">The part record name for an object or row-list field, or null.</param>
    /// <param name="ScalarItem">The scalar item node for a scalar or file list, or null.</param>
    /// <param name="NestedFields">The nested fields for an object or row-list field, or null.</param>
    /// <param name="Discriminator">The discriminator field name for a discriminated object input, or null.</param>
    /// <param name="Variants">The variants of a discriminated object input, or null.</param>
    /// <param name="NonEmpty">Whether a required collection must contain at least one element (<c>nonEmpty: true</c>).</param>
    /// <param name="Min">The declared inclusive numeric minimum bound, or null.</param>
    /// <param name="Max">The declared inclusive numeric maximum bound, or null.</param>
    /// <param name="ExclusiveMin">The declared exclusive numeric minimum bound, or null.</param>
    /// <param name="ExclusiveMax">The declared exclusive numeric maximum bound, or null.</param>
    /// <param name="MinLength">The declared minimum string length bound, or null.</param>
    /// <param name="MaxLength">The declared maximum string length bound, or null.</param>
    /// <param name="ValidationStatus">The declared HTTP status for identity validation (<c>400</c> or <c>422</c>), or null.</param>
    /// <param name="PropertyType">The actual C# property type declared on the message on disk, or null when unknown.</param>
    internal sealed record ValidatorField(
        string Name,
        string PropertyName,
        string Type,
        bool Required,
        string? Identifies,
        IReadOnlyList<string> Choices,
        IReadOnlyList<string> ContentTypes,
        long? MaxSizeBytes,
        bool Unique,
        int? MinItems,
        IReadOnlyList<string> UniqueFields,
        string? NestedTypeName,
        ValidatorField? ScalarItem,
        IReadOnlyList<ValidatorField>? NestedFields,
        string? Discriminator = null,
        IReadOnlyList<ValidatorVariant>? Variants = null,
        bool NonEmpty = false,
        decimal? Min = null,
        decimal? Max = null,
        decimal? ExclusiveMin = null,
        decimal? ExclusiveMax = null,
        int? MinLength = null,
        int? MaxLength = null,
        int? ValidationStatus = null,
        string? PropertyType = null);

    /// <summary>One variant of a discriminated object input.</summary>
    internal sealed record ValidatorVariant(string Value, IReadOnlyList<ValidatorField> Fields);

    /// <summary>Resolved structural validator plan for one use case.</summary>
    /// <param name="UseCaseId">The use case record identifier.</param>
    /// <param name="Title">The use case title.</param>
    /// <param name="Kind">The use case kind: <c>command</c> or <c>query</c>.</param>
    /// <param name="MessageName">The message type name, such as <c>BorrowCopyCommand</c>.</param>
    /// <param name="AppNamespace">The Application use-case namespace.</param>
    /// <param name="InputsNamespace">The namespace holding the message and its part types.</param>
    /// <param name="Fields">The non-derived input fields to validate.</param>
    /// <param name="ExtraUsings">Additional namespaces needed by typed unique key sets.</param>
    /// <param name="InputConstraints">The cross-field constraints over the inputs.</param>
    public sealed record ValidatorSpec(
        string UseCaseId,
        string Title,
        string Kind,
        string MessageName,
        string AppNamespace,
        string InputsNamespace,
        IReadOnlyList<ValidatorField> Fields,
        IReadOnlyList<string> ExtraUsings,
        IReadOnlyList<InputConstraintSpec> InputConstraints = null!);

    /// <summary>One cross-field input constraint.</summary>
    public sealed record InputConstraintSpec(
        string Kind,
        IReadOnlyList<string> Fields,
        string? Format,
        int? Min,
        int? Max,
        string? Code,
        string? Message);

    /// <summary>
    ///     Collects one generated structural validator file per command or query use case
    ///     whose <c>inputs[]</c> carry structural checks (or whose hand-written partial
    ///     companion implements <c>ValidateCrossFieldRules</c>), omitting any validator where a
    ///     hand-written <c>{Message}Validator.cs</c> already defines <c>ValidateAsync</c>
    ///     or is non-partial.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated <c>validators</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        var declaredMembersByFolder = new Dictionary<string, Dictionary<string, (Dictionary<string, string> Members, List<string> BaseTypeNames)>>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            var kind = record.Field(RecordFields.Kind);

            if (kind is not ("command" or "query"))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(record.Id))
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, kind);
            var segment = AggregateSegmentOf(model, record);
            var layerSegment = segment ?? "Module";
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = $"{moduleNamespace}.Application.UseCases.{layerSegment}.{stem}";
            var (inputsNamespace, _) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", layerSegment, stem);
            var (overridesAll, hasCrossFieldRulesHook, suppressorPath) = InspectHandWrittenValidator(useCaseFolder, $"{messageName}Validator", messageName);

            if (overridesAll && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                RecordAudit(
                    model,
                    target.Kind,
                    module,
                    record.Id,
                    Path.Combine(useCaseFolder, $"{messageName}Validator.generated.cs"),
                    "suppressed",
                    suppressorPath ?? Path.Combine(useCaseFolder, $"{messageName}Validator.cs"),
                    "method-decl",
                    $"Hand-written {messageName}Validator suppresses the generated validator.");
                continue;
            }

            var declaredMessage = SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true);

            if (declaredMessage is not null)
            {
                messageName = declaredMessage.Value.TypeName;
                inputsNamespace = declaredMessage.Value.Namespace;
            }

            var fields = ReadValidatorFields(record, messageName, errors);
            var declaredPropertyTypes = ResolveDeclaredPropertyTypes(model, moduleFolder, contractsFolder, messageName, declaredMembersByFolder);

            if (declaredPropertyTypes.Count > 0)
            {
                fields = fields
                    .Select(field => field.Type == "id"
                        && declaredPropertyTypes.TryGetValue(field.PropertyName, out var propertyType)
                        ? field with { PropertyType = propertyType }
                        : field)
                    .ToList();
            }

            var constraints = ReadInputConstraints(record);
            var hasRules = fields.Any(HasStructuralRule) || constraints.Count > 0;

            if (!hasRules && !hasCrossFieldRulesHook)
            {
                continue;
            }

            if (!SyncPlan.UseCaseMessageExists(model, record, module, moduleFolder, contractsFolder, messageName))
            {
                continue;
            }

            var extraUsings = CollectTypedIdUsings(model, target, module, fields);
            var spec = new ValidatorSpec(
                record.Id,
                record.Title,
                kind,
                messageName,
                appNamespace,
                inputsNamespace,
                fields,
                extraUsings,
                constraints);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(useCaseFolder, $"{messageName}Validator.generated.cs"),
                RenderDotnet(spec)));
        }
    }

    /// <summary>Records one audit entry for a validators file when the active build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The use case identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">One of generated, suppressed, shape-refused, or unconfigured.</param>
    /// <param name="absoluteSuppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression trigger.</param>
    /// <param name="reason">Optional detail explaining the status.</param>
    private static void RecordAudit(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string absoluteTargetPath,
        string status,
        string? absoluteSuppressorPath,
        string? trigger,
        string? reason = null)
    {
        if (SyncPlan.CurrentOptions.AuditSink is null)
        {
            return;
        }

        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            kind,
            module,
            recordId,
            RelativePathOf(model, absoluteTargetPath),
            status,
            absoluteSuppressorPath is null ? null : RelativePathOf(model, absoluteSuppressorPath),
            trigger,
            reason));
    }

    /// <summary>The consumer-root-relative path of one absolute path with forward slashes, as audit entries state it.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="absolutePath">The absolute file path.</param>
    /// <returns>The relative path with forward slashes.</returns>
    private static string RelativePathOf(ProjectModel model, string absolutePath) =>
        Path.GetRelativePath(model.Config.Root, absolutePath).Replace('\\', '/');

    /// <summary>
    ///     Renders one structural validator class as C#: an <c>internal sealed partial class</c>
    ///     implementing <c>ICommandValidator&lt;{Message}&gt;</c> or
    ///     <c>IQueryValidator&lt;{Message}&gt;</c>, evaluating every structural rule from
    ///     <c>inputs[]</c>, invoking <c>ValidateCrossFieldRules</c>, and returning
    ///     <c>Validity.Valid</c> when <c>failures</c> is empty.
    /// </summary>
    /// <param name="spec">The resolved validator specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderDotnet(ValidatorSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var contractInterface = spec.Kind == "command"
            ? $"ICommandValidator<{spec.MessageName}>"
            : $"IQueryValidator<{spec.MessageName}>";
        var contractUsing = spec.Kind == "command"
            ? "LiteBus.Commands.Abstractions"
            : "LiteBus.Queries.Abstractions";

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            contractUsing,
            "LiteBus.Messaging.Abstractions",
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
        };

        foreach (var extraUsing in spec.ExtraUsings)
        {
            usings.Add(extraUsing);
        }

        var staticMembers = new List<string>();
        var bodyLines = new List<string>();
        var state = new EmitState();

        foreach (var field in spec.Fields)
        {
            EmitTopLevelField(field, staticMembers, bodyLines, state);
        }

        var lines = new List<string>();
        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        var stemTitle = Naming.Kebab(SyncNaming.UseCaseStem(spec.UseCaseId)).Replace('-', ' ');
        var title = spec.Title.Length > 0
            ? spec.Title
            : stemTitle.Length > 0
                ? char.ToUpperInvariant(stemTitle[0]) + stemTitle[1..]
                : "the use case";
        lines.AddRange(SyncNaming.XmlDocLines($"Checks the structural input of {title} before Domain runs.", ""));
        lines.Add(SyncNaming.ImplementsLine(spec.UseCaseId, "validation"));
        lines.Add($"internal sealed partial class {spec.MessageName}Validator : {contractInterface}");
        lines.Add("{");

        if (staticMembers.Count > 0)
        {
            lines.AddRange(staticMembers);
            lines.Add("");
        }

        lines.Add("    /// <inheritdoc />");
        lines.Add($"    public Task<Validity> ValidateAsync({spec.MessageName} message, CancellationToken cancellationToken = default)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(message);");
        lines.Add("        var failures = new List<ValidationFailure>();");

        if (bodyLines.Count > 0)
        {
            lines.Add("");
            lines.AddRange(bodyLines);
        }

        var constraintLines = new List<string>();
        EmitInputConstraints(spec, constraintLines);

        if (constraintLines.Count > 0)
        {
            lines.Add("");
            lines.AddRange(constraintLines);
        }

        lines.Add("");
        lines.Add("        ValidateCrossFieldRules(message, failures);");
        lines.Add("");
        lines.Add("        return Task.FromResult(failures.Count == 0 ? Validity.Valid : Validity.Invalid(failures));");
        lines.Add("    }");

        if (state.NeedsContentTypeHelper)
        {
            lines.Add("");
            AppendContentTypeHelper(lines);
        }

        lines.Add("");
        lines.Add("    /// <summary>Allows a hand-written partial companion to append cross-field checks.</summary>");
        lines.Add("    /// <param name=\"message\">The message under validation.</param>");
        lines.Add("    /// <param name=\"failures\">The failure list to append to.</param>");
        lines.Add($"    partial void ValidateCrossFieldRules({spec.MessageName} message, List<ValidationFailure> failures);");
        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), spec.AppNamespace);

        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);
        return string.Join('\n', fileLines) + "\n";
    }

    /// <summary>Reads the cross-field input constraints declared on a use case record.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The parsed constraints.</returns>
    private static List<InputConstraintSpec> ReadInputConstraints(Record record)
    {
        var constraints = new List<InputConstraintSpec>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty("inputConstraints", out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            return constraints;
        }

        foreach (var node in array.EnumerateArray())
        {
            if (node.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var kind = TextOf(node, "kind") ?? string.Empty;
            var fields = StringArrayOf(node, "fields");
            var format = TextOf(node, "format");
            var min = IntOf(node, "min");
            var max = IntOf(node, "max");
            var code = TextOf(node, "code");
            var message = TextOf(node, "message");

            constraints.Add(new InputConstraintSpec(kind, fields, format, min, max, code, message));
        }

        return constraints;
    }

    /// <summary>Reads the non-derived validator fields from a use case record and reports structural contract errors.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="messageName">The message type name owning nested part records.</param>
    /// <param name="errors">The error list receiving invalid <c>maxSize</c> or missing <c>unique</c> fields.</param>
    /// <returns>The parsed fields in record order.</returns>
    internal static List<ValidatorField> ReadValidatorFields(Record record, string messageName, List<string> errors)
    {
        var nodes = record.Objects(RecordFields.Inputs)
            .Where(node => SyncPlan.IsTopLevelFieldName(TextOf(node, RecordFields.Name))
                && !string.Equals(TextOf(node, RecordFields.Origin), "derived", StringComparison.Ordinal));

        return ReadFields(record, nodes, messageName, isInputContext: true, errors);
    }

    /// <summary>Reads a sibling collection of fields, resolving de-duplicated C# property names and nested shapes.</summary>
    /// <param name="record">The owning use case record.</param>
    /// <param name="nodes">The field nodes in record order.</param>
    /// <param name="ownerTypeName">The owning type name for part record naming.</param>
    /// <param name="isInputContext">Whether omitted <c>required</c> defaults to false (top-level input) or true (row leaf).</param>
    /// <param name="errors">The error list receiving invalid field shapes.</param>
    /// <returns>The parsed fields in record order.</returns>
    private static List<ValidatorField> ReadFields(
        Record record,
        IEnumerable<JsonElement> nodes,
        string ownerTypeName,
        bool isInputContext,
        List<string> errors)
    {
        var fields = new List<ValidatorField>();
        var takenProps = new HashSet<string>(StringComparer.Ordinal);
        var takenNested = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            var name = TextOf(node, RecordFields.Name);

            if (!SyncPlan.IsTopLevelFieldName(name))
            {
                continue;
            }

            var propName = SyncNaming.UniqueName(ScaffoldNaming.PropertyName(name), takenProps);
            fields.Add(ReadField(record, node, name, propName, ownerTypeName, takenNested, isInputContext, errors));
        }

        return fields;
    }

    /// <summary>Reads the variants of a discriminated object input, in either array or object form.</summary>
    /// <param name="record">The owning use case record.</param>
    /// <param name="node">The field node.</param>
    /// <param name="ownerTypeName">The owning type name.</param>
    /// <param name="takenNested">The taken nested names.</param>
    /// <param name="errors">The error list.</param>
    /// <returns>The parsed variants.</returns>
    private static List<ValidatorVariant>? ReadVariants(
        Record record,
        JsonElement node,
        string ownerTypeName,
        HashSet<string> takenNested,
        List<string> errors)
    {
        if (!node.TryGetProperty("variants", out var variantsNode))
        {
            return null;
        }

        var variantNodes = new List<JsonElement>();

        if (variantsNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in variantsNode.EnumerateArray())
            {
                variantNodes.Add(item);
            }
        }
        else if (variantsNode.ValueKind == JsonValueKind.Object)
        {
            var arrayProp = variantsNode.TryGetProperty("variants", out var v) ? v
                : variantsNode.TryGetProperty("cases", out var c) ? c
                : variantsNode.TryGetProperty("options", out var o) ? o
                : default;
            if (arrayProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in arrayProp.EnumerateArray())
                {
                    variantNodes.Add(item);
                }
            }
        }

        if (variantNodes.Count == 0)
        {
            return null;
        }

        var variants = new List<ValidatorVariant>();

        foreach (var variantNode in variantNodes)
        {
            if (variantNode.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var value = TextOf(variantNode, "value") ?? string.Empty;
            var childNodes = variantNode.TryGetProperty("fields", out var fn) && fn.ValueKind == JsonValueKind.Array
                ? fn.EnumerateArray().ToList()
                : new List<JsonElement>();
            var children = ReadFields(record, childNodes, ownerTypeName, isInputContext: false, errors);

            variants.Add(new ValidatorVariant(value, children));
        }

        return variants.Count > 0 ? variants : null;
    }

    /// <summary>Reads one field node into a <see cref="ValidatorField"/>.</summary>
    /// <param name="record">The owning use case record.</param>
    /// <param name="node">The field JSON object.</param>
    /// <param name="name">The field name.</param>
    /// <param name="propName">The de-duplicated C# property name.</param>
    /// <param name="ownerTypeName">The owning type name for part record naming.</param>
    /// <param name="takenNested">The part record names already taken among siblings.</param>
    /// <param name="isInputContext">Whether omitted <c>required</c> defaults to false.</param>
    /// <param name="errors">The error list receiving invalid field shapes.</param>
    /// <returns>The parsed field.</returns>
    private static ValidatorField ReadField(
        Record record,
        JsonElement node,
        string name,
        string propName,
        string ownerTypeName,
        HashSet<string> takenNested,
        bool isInputContext,
        List<string> errors)
    {
        var type = TextOf(node, RecordFields.Type) ?? "text";
        var required = RequiredOf(node, isInputContext);
        var identifies = string.Equals(TextOf(node, "held"), "opaque", StringComparison.Ordinal)
            ? null
            : TextOf(node, RecordFields.Identifies);
        var choices = StringArrayOf(node, RecordFields.Choices);
        var contentTypes = StringArrayOf(node, RecordFields.ContentTypes);
        var maxSizeBytes = ReadMaxSizeBytes(record, name, node, errors);
        var uniqueFlag = FlagOf(node, RecordFields.Unique);
        var nonEmpty = FlagOf(node, RecordFields.NonEmpty);
        var min = DecimalOf(node, RecordFields.Min);
        var max = DecimalOf(node, RecordFields.Max);
        var exclusiveMin = DecimalOf(node, RecordFields.ExclusiveMin);
        var exclusiveMax = DecimalOf(node, RecordFields.ExclusiveMax);
        var minLength = IntOf(node, RecordFields.MinLength);
        var maxLength = IntOf(node, RecordFields.MaxLength);
        var validationStatus = IntOf(node, RecordFields.ValidationStatus);
        if (validationStatus is null
            && type == "id"
            && isInputContext
            && TextOf(node, "source") is not ("session" or "clock" or "system")
            && TextOf(node, "origin") is not ("verified-claim" or "derived")
            && DeclaresIdentityRequiredRefusal(record))
        {
            validationStatus = 409;
        }

        if (type == "object")
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + ScaffoldNaming.PropertyName(name), takenNested);
            var childNodes = ObjectArrayOf(node, RecordFields.Fields);
            var children = ReadFields(record, childNodes, nestedName, isInputContext: false, errors);
            var discriminator = TextOf(node, "discriminator");
            var variants = ReadVariants(record, node, nestedName, takenNested, errors);

            return new ValidatorField(
                name,
                propName,
                type,
                required,
                null,
                choices,
                contentTypes,
                maxSizeBytes,
                uniqueFlag,
                null,
                [],
                nestedName,
                null,
                children,
                discriminator,
                variants,
                NonEmpty: nonEmpty,
                Min: min,
                Max: max,
                ExclusiveMin: exclusiveMin,
                ExclusiveMax: exclusiveMax,
                MinLength: minLength,
                MaxLength: maxLength,
                ValidationStatus: validationStatus);
        }

        if (type == "list" && ObjectOf(node, RecordFields.Items) is { } itemsNode)
        {
            if (itemsNode.TryGetProperty(RecordFields.Fields, out var rowFieldsElement)
                && rowFieldsElement.ValueKind == JsonValueKind.Array)
            {
                var nestedName = SyncNaming.UniqueName(ownerTypeName + RowNameOf(name), takenNested);
                var rowNodes = ObjectArrayOf(itemsNode, RecordFields.Fields);
                var children = ReadFields(record, rowNodes, nestedName, isInputContext: false, errors);
                var minItems = IntOf(itemsNode, RecordFields.MinItems);
                var uniqueKeys = StringArrayOf(itemsNode, RecordFields.Unique);
                var childNames = children.Select(child => child.Name).ToHashSet(StringComparer.Ordinal);

                foreach (var key in uniqueKeys)
                {
                    if (!childNames.Contains(key))
                    {
                        errors.Add($"Use case '{record.Id}' input '{name}' declares unique field '{key}' that is missing from items.fields.");
                    }
                }

                return new ValidatorField(
                    name,
                    propName,
                    type,
                    required,
                    null,
                    [],
                    [],
                    null,
                    uniqueFlag,
                    minItems,
                    uniqueKeys,
                    nestedName,
                    null,
                    children,
                    NonEmpty: nonEmpty,
                    Min: min,
                    Max: max,
                    ExclusiveMin: exclusiveMin,
                    ExclusiveMax: exclusiveMax,
                    MinLength: minLength,
                    MaxLength: maxLength,
                    ValidationStatus: validationStatus);
            }

            var scalarItem = ReadField(
                record,
                itemsNode,
                name + "Item",
                propName + "Item",
                ownerTypeName,
                takenNested,
                isInputContext: false,
                errors);
            var listMinItems = IntOf(itemsNode, RecordFields.MinItems);

            return new ValidatorField(
                name,
                propName,
                type,
                required,
                null,
                [],
                [],
                null,
                uniqueFlag || scalarItem.Unique,
                listMinItems,
                [],
                null,
                scalarItem,
                null,
                NonEmpty: nonEmpty,
                Min: min,
                Max: max,
                ExclusiveMin: exclusiveMin,
                ExclusiveMax: exclusiveMax,
                MinLength: minLength,
                MaxLength: maxLength,
                ValidationStatus: validationStatus);
        }

        return new ValidatorField(
            name,
            propName,
            type,
            required,
            identifies,
            choices,
            contentTypes,
            maxSizeBytes,
            uniqueFlag,
            null,
            [],
            null,
            null,
            null,
            NonEmpty: nonEmpty,
            Min: min,
            Max: max,
            ExclusiveMin: exclusiveMin,
            ExclusiveMax: exclusiveMax,
            MinLength: minLength,
            MaxLength: maxLength,
            ValidationStatus: validationStatus);
    }

    /// <summary>Emits the validation code for one top-level message property.</summary>
    /// <param name="field">The top-level validator field.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    private static void EmitTopLevelField(
        ValidatorField field,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state)
    {
        var expr = $"message.{field.PropertyName}";
        var nameofExpr = $"nameof(message.{field.PropertyName})";
        var label = LabelOf(field.Name);

        if (field.Type == "object" && field.Variants is { Count: > 0 } variants && field.Discriminator is { Length: > 0 } discriminator)
        {
            EmitVariantChecks(field, variants, discriminator, expr, nameofExpr, staticMembers, bodyLines, state);
            return;
        }

        if (field.Type == "object")
        {
            EmitObjectChecks(field, expr, nameofExpr, "message." + field.PropertyName, staticMembers, bodyLines, state);
            return;
        }

        if (field.Type == "list")
        {
            EmitListChecks(field, expr, nameofExpr, staticMembers, bodyLines, state);
            return;
        }

        if (field.Type == "file")
        {
            EmitFileChecks(field, expr, nameofExpr, field.Required, staticMembers, bodyLines, state, "        ");
            return;
        }

        if (field.Type == "choice")
        {
            EmitChoiceChecks(field, expr, nameofExpr, field.Required, staticMembers, bodyLines, state, "        ");
            EmitScalarBounds(field, expr, nameofExpr, "        ", bodyLines);
            return;
        }

        if (field.Required && PresenceExpression(field, expr) is { } check)
        {
            AppendLineGap(bodyLines);
            bodyLines.Add($"        if ({check})");
            bodyLines.Add("        {");
            bodyLines.Add("            failures.Add(new ValidationFailure(");
            bodyLines.Add($"                \"{RequiredMessageOf(label)} is required.\", {nameofExpr}, \"required\"));");
            bodyLines.Add("        }");
        }

        EmitScalarBounds(field, expr, nameofExpr, "        ", bodyLines);
    }

    /// <summary>Emits a switch on the discriminator of a discriminated object input, checking each variant's required fields.</summary>
    /// <param name="field">The field.</param>
    /// <param name="variants">The variants.</param>
    /// <param name="discriminator">The discriminator.</param>
    /// <param name="expr">The expression.</param>
    /// <param name="nameofExpr">The nameof expression.</param>
    /// <param name="staticMembers">The static members.</param>
    /// <param name="bodyLines">The body lines.</param>
    /// <param name="state">The state.</param>
    private static void EmitVariantChecks(
        ValidatorField field,
        IReadOnlyList<ValidatorVariant> variants,
        string discriminator,
        string expr,
        string nameofExpr,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state)
    {
        var discProp = Naming.Pascal(discriminator);
        var label = LabelOf(field.Name);
        var pad = field.Required ? string.Empty : "    ";

        AppendLineGap(bodyLines);

        if (pad.Length > 0)
        {
            bodyLines.Add($"        if ({expr} is not null)");
            bodyLines.Add("        {");
        }

        bodyLines.Add($"{pad}        switch ({expr}.{discProp})");
        bodyLines.Add($"{pad}        {{");

        foreach (var variant in variants)
        {
            bodyLines.Add($"{pad}            case \"{SyncNaming.EscapeLiteral(variant.Value)}\":");

            foreach (var child in variant.Fields)
            {
                var childExpr = $"{expr}.{child.PropertyName}";
                var childNameof = $"$\"{{{nameofExpr}}}.{{nameof({expr}.{child.PropertyName})}}\"";
                var childLabel = LabelOf(child.Name);

                if (child.Required && PresenceExpression(child, childExpr) is { } check)
                {
                    bodyLines.Add($"{pad}                if (" + check + ")");
                    bodyLines.Add($"{pad}                {{");
                    bodyLines.Add($"{pad}                    failures.Add(new ValidationFailure(");
                    bodyLines.Add($"{pad}                        \"{RequiredMessageOf(childLabel)} is required.\", {childNameof}, \"required\"));");
                    bodyLines.Add($"{pad}                }}");
                }

                EmitScalarBounds(child, childExpr, childNameof, pad + "                ", bodyLines);
            }

            bodyLines.Add($"{pad}                break;");
        }

        bodyLines.Add($"{pad}            default:");
        bodyLines.Add($"{pad}                failures.Add(new ValidationFailure(");
        bodyLines.Add($"{pad}                    \"The {SyncNaming.EscapeLiteral(label)} variant is not supported.\", {nameofExpr}, \"invalid-variant\"));");
        bodyLines.Add($"{pad}                break;");
        bodyLines.Add($"{pad}        }}");

        if (pad.Length > 0)
        {
            bodyLines.Add("        }");
        }
    }

    /// <summary>Emits structural checks for an <c>object</c> field and its scalar group fields.</summary>
    /// <param name="field">The object validator field.</param>
    /// <param name="expr">The C# expression accessing the object property.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="pathPrefix">The diagnostic path prefix.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    private static void EmitObjectChecks(
        ValidatorField field,
        string expr,
        string nameofExpr,
        string pathPrefix,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state)
    {
        var label = LabelOf(field.Name);
        var children = field.NestedFields ?? [];
        var hasChildRules = children.Any(HasStructuralRule);

        if (!field.Required && !hasChildRules)
        {
            return;
        }

        var local = state.NextLocal(field.PropertyName);

        if (field.Required)
        {
            AppendLineGap(bodyLines);
            bodyLines.Add($"        if ({expr} is not {{ }} {local})");
            bodyLines.Add("        {");
            bodyLines.Add("            failures.Add(new ValidationFailure(");
            bodyLines.Add($"                \"{RequiredMessageOf(label)} is required.\", {nameofExpr}, \"required\"));");
            bodyLines.Add("        }");

            if (hasChildRules)
            {
                bodyLines.Add("        else");
                bodyLines.Add("        {");
                EmitGroupChildren(children, local, $"{{{nameofExpr}}}", staticMembers, bodyLines, state, "            ");
                bodyLines.Add("        }");
            }
        }
        else if (hasChildRules)
        {
            AppendLineGap(bodyLines);
            bodyLines.Add($"        if ({expr} is {{ }} {local})");
            bodyLines.Add("        {");
            EmitGroupChildren(children, local, $"{{{nameofExpr}}}", staticMembers, bodyLines, state, "            ");
            bodyLines.Add("        }");
        }
    }

    /// <summary>Emits structural checks for the children of a non-null group object.</summary>
    /// <param name="children">The scalar group fields.</param>
    /// <param name="ownerVar">The local variable holding the non-null group object.</param>
    /// <param name="ownerPathFragment">The interpolated string fragment naming the group object path.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitGroupChildren(
        IReadOnlyList<ValidatorField> children,
        string ownerVar,
        string ownerPathFragment,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        string indent)
    {
        foreach (var child in children)
        {
            var childExpr = $"{ownerVar}.{child.PropertyName}";
            var childNameof = $"$\"{ownerPathFragment}.{{nameof({ownerVar}.{child.PropertyName})}}\"";
            var childLabel = LabelOf(child.Name);

            if (child.Type == "choice")
            {
                EmitChoiceChecks(child, childExpr, childNameof, child.Required, staticMembers, bodyLines, state, indent);
            }
            else if (child.Required && PresenceExpression(child, childExpr) is { } check)
            {
                bodyLines.Add($"{indent}if ({check})");
                bodyLines.Add($"{indent}{{");
                bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
                bodyLines.Add($"{indent}        \"{RequiredMessageOf(childLabel)} is required.\", {childNameof}, \"required\"));");
                bodyLines.Add($"{indent}}}");
            }

            EmitScalarBounds(child, childExpr, childNameof, indent, bodyLines);
        }
    }

    /// <summary>Emits structural checks for a <c>list</c> field (required, minItems, unique, scalar items, or nested row fields).</summary>
    /// <param name="field">The list validator field.</param>
    /// <param name="expr">The C# expression accessing the list property.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    private static void EmitListChecks(
        ValidatorField field,
        string expr,
        string nameofExpr,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state)
    {
        var label = LabelOf(field.Name);
        var hasRowRules = field.NestedFields is { Count: > 0 } rows
            && (field.UniqueFields.Count > 0 || rows.Any(HasStructuralRule));
        var hasScalarItemRules = field.ScalarItem is not null
            && HasPerElementScalarRules(field.ScalarItem, field.Unique);
        var needsBody = hasRowRules || hasScalarItemRules || field.MinItems is > 0;

        if (!field.Required && !needsBody)
        {
            return;
        }

        var listLocal = state.NextLocal(field.PropertyName);

        if (field.Required)
        {
            var pattern = field.NonEmpty ? "{ Count: > 0 }" : "{ }";
            AppendLineGap(bodyLines);
            bodyLines.Add($"        if ({expr} is not {pattern} {listLocal})");
            bodyLines.Add("        {");
            bodyLines.Add("            failures.Add(new ValidationFailure(");
            bodyLines.Add($"                \"{RequiredMessageOf(label)} is required.\", {nameofExpr}, \"required\"));");
            bodyLines.Add("        }");

            if (needsBody)
            {
                bodyLines.Add("        else");
                bodyLines.Add("        {");
                EmitListBody(field, listLocal, nameofExpr, staticMembers, bodyLines, state, "            ");
                bodyLines.Add("        }");
            }
        }
        else if (needsBody)
        {
            AppendLineGap(bodyLines);
            bodyLines.Add($"        if ({expr} is {{ }} {listLocal})");
            bodyLines.Add("        {");
            EmitListBody(field, listLocal, nameofExpr, staticMembers, bodyLines, state, "            ");
            bodyLines.Add("        }");
        }
    }

    /// <summary>Emits the inside of the non-null list check: minItems, scalar item checks, row field checks, and uniqueness.</summary>
    /// <param name="field">The list validator field.</param>
    /// <param name="listVar">The local variable holding the non-null list.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitListBody(
        ValidatorField field,
        string listVar,
        string nameofExpr,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        string indent)
    {
        if (field.MinItems is { } minItems && minItems > 0)
        {
            bodyLines.Add($"{indent}if ({listVar}.Count < {minItems})");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"The {SyncNaming.EscapeLiteral(LabelOf(field.Name))} requires at least {minItems} item(s).\", {nameofExpr}, \"min-items\"));");
            bodyLines.Add($"{indent}}}");
        }

        if (field.NestedFields is { Count: > 0 } rowFields)
        {
            EmitRowListLoop(field, rowFields, listVar, nameofExpr, staticMembers, bodyLines, state, indent);
            return;
        }

        if (field.ScalarItem is { } scalarItem)
        {
            EmitScalarListLoop(field, scalarItem, listVar, nameofExpr, staticMembers, bodyLines, state, indent);
        }
    }

    /// <summary>Emits row-level checks and row uniqueness across a list of row records.</summary>
    /// <param name="listField">The parent list validator field.</param>
    /// <param name="rowFields">The fields on each row record.</param>
    /// <param name="listVar">The local variable holding the non-null list.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitRowListLoop(
        ValidatorField listField,
        IReadOnlyList<ValidatorField> rowFields,
        string listVar,
        string nameofExpr,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        string indent)
    {
        var hasUnique = listField.UniqueFields.Count > 0;
        var hasAnyRowRule = rowFields.Any(HasStructuralRule);

        if (!hasUnique && !hasAnyRowRule)
        {
            return;
        }

        string? seenVar = null;
        var keyFields = new List<ValidatorField>();

        if (hasUnique)
        {
            foreach (var keyName in listField.UniqueFields)
            {
                if (rowFields.FirstOrDefault(rf => string.Equals(rf.Name, keyName, StringComparison.Ordinal)) is { } match)
                {
                    keyFields.Add(match);
                }
            }

            if (keyFields.Count > 0)
            {
                seenVar = state.NextLocal("seen" + listField.PropertyName + "Keys");
                var keyType = keyFields.Count == 1
                    ? NonNullableRowFieldType(keyFields[0])
                    : $"({string.Join(", ", keyFields.Select(NonNullableRowFieldType))})";
                var comparer = keyFields.Count == 1 && IsStringType(keyFields[0])
                    ? "StringComparer.Ordinal"
                    : "";
                bodyLines.Add($"{indent}var {seenVar} = new HashSet<{keyType}>({comparer});");
            }
        }

        var indexVar = state.NextLocal("index");
        var rowVar = state.NextLocal("row");
        bodyLines.Add($"{indent}for (var {indexVar} = 0; {indexVar} < {listVar}.Count; {indexVar}++)");
        bodyLines.Add($"{indent}{{");
        bodyLines.Add($"{indent}    var {rowVar} = {listVar}[{indexVar}];");
        bodyLines.Add($"{indent}    if ({rowVar} is null)");
        bodyLines.Add($"{indent}    {{");
        bodyLines.Add($"{indent}        failures.Add(new ValidationFailure(");
        bodyLines.Add($"{indent}            \"A row in {SyncNaming.EscapeLiteral(LabelOf(listField.Name))} is required.\", $\"{{{nameofExpr}}}[{{{indexVar}}}]\", \"required\"));");
        bodyLines.Add($"{indent}        continue;");
        bodyLines.Add($"{indent}    }}");

        if (seenVar is not null && keyFields.Count > 0)
        {
            var keyExpr = keyFields.Count == 1
                ? KeyComponentExpression(rowVar, keyFields[0])
                : $"({string.Join(", ", keyFields.Select(kf => KeyComponentExpression(rowVar, kf)))})";
            var keyLabels = string.Join(", ", keyFields.Select(kf => LabelOf(kf.Name)));
            bodyLines.Add($"{indent}    if (!{seenVar}.Add({keyExpr}))");
            bodyLines.Add($"{indent}    {{");
            bodyLines.Add($"{indent}        failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}            \"Duplicate {SyncNaming.EscapeLiteral(keyLabels)} in {SyncNaming.EscapeLiteral(LabelOf(listField.Name))}.\", $\"{{{nameofExpr}}}[{{{indexVar}}}]\", \"duplicate\"));");
            bodyLines.Add($"{indent}    }}");
        }

        foreach (var rowField in rowFields)
        {
            var rowFieldExpr = $"{rowVar}.{rowField.PropertyName}";
            var rowFieldFragment = $"{{{nameofExpr}}}[{{{indexVar}}}].{{nameof({rowVar}.{rowField.PropertyName})}}";
            var rowFieldNameof = $"$\"{rowFieldFragment}\"";

            if (rowField.Type == "object")
            {
                var nestedChildren = rowField.NestedFields ?? [];
                var hasNestedRules = nestedChildren.Any(HasStructuralRule);

                if (!rowField.Required && !hasNestedRules)
                {
                    continue;
                }

                var nestedLocal = state.NextLocal(rowField.PropertyName);

                if (rowField.Required)
                {
                    bodyLines.Add($"{indent}    if ({rowFieldExpr} is not {{ }} {nestedLocal})");
                    bodyLines.Add($"{indent}    {{");
                    bodyLines.Add($"{indent}        failures.Add(new ValidationFailure(");
                    bodyLines.Add($"{indent}            \"{RequiredMessageOf(LabelOf(rowField.Name))} is required.\", {rowFieldNameof}, \"required\"));");
                    bodyLines.Add($"{indent}    }}");

                    if (hasNestedRules)
                    {
                        bodyLines.Add($"{indent}    else");
                        bodyLines.Add($"{indent}    {{");
                        EmitGroupChildren(nestedChildren, nestedLocal, rowFieldFragment, staticMembers, bodyLines, state, indent + "        ");
                        bodyLines.Add($"{indent}    }}");
                    }
                }
                else if (hasNestedRules)
                {
                    bodyLines.Add($"{indent}    if ({rowFieldExpr} is {{ }} {nestedLocal})");
                    bodyLines.Add($"{indent}    {{");
                    EmitGroupChildren(nestedChildren, nestedLocal, rowFieldFragment, staticMembers, bodyLines, state, indent + "        ");
                    bodyLines.Add($"{indent}    }}");
                }

                continue;
            }

            if (rowField.Type == "choice")
            {
                EmitChoiceChecks(rowField, rowFieldExpr, rowFieldNameof, rowField.Required, staticMembers, bodyLines, state, indent + "    ");
            }
            else if (rowField.Required && PresenceExpression(rowField, rowFieldExpr) is { } check)
            {
                bodyLines.Add($"{indent}    if ({check})");
                bodyLines.Add($"{indent}    {{");
                bodyLines.Add($"{indent}        failures.Add(new ValidationFailure(");
                bodyLines.Add($"{indent}            \"{RequiredMessageOf(LabelOf(rowField.Name))} is required.\", {rowFieldNameof}, \"required\"));");
                bodyLines.Add($"{indent}    }}");
            }

            EmitScalarBounds(rowField, rowFieldExpr, rowFieldNameof, indent + "    ", bodyLines);
        }

        bodyLines.Add($"{indent}}}");
    }

    /// <summary>Emits item-level checks across a list of scalar or file items.</summary>
    /// <param name="listField">The parent list validator field.</param>
    /// <param name="itemField">The scalar or file item descriptor.</param>
    /// <param name="listVar">The local variable holding the non-null list.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitScalarListLoop(
        ValidatorField listField,
        ValidatorField itemField,
        string listVar,
        string nameofExpr,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        string indent)
    {
        var hasUnique = listField.Unique || itemField.Unique;

        if (!HasPerElementScalarRules(itemField, hasUnique))
        {
            return;
        }

        string? seenVar = null;

        if (hasUnique)
        {
            seenVar = state.NextLocal("seen" + listField.PropertyName);
            var itemType = NonNullableRowFieldType(itemField);
            var comparer = IsStringType(itemField) ? "StringComparer.Ordinal" : "";
            bodyLines.Add($"{indent}var {seenVar} = new HashSet<{itemType}>({comparer});");
        }

        var indexVar = state.NextLocal("index");
        var itemVar = state.NextLocal("item");
        bodyLines.Add($"{indent}for (var {indexVar} = 0; {indexVar} < {listVar}.Count; {indexVar}++)");
        bodyLines.Add($"{indent}{{");
        bodyLines.Add($"{indent}    var {itemVar} = {listVar}[{indexVar}];");
        var itemNameof = $"$\"{{{nameofExpr}}}[{{{indexVar}}}]\"";

        if (seenVar is not null)
        {
            var keyExpr = IsStringType(itemField) ? $"{itemVar} ?? \"\"" : itemVar;
            bodyLines.Add($"{indent}    if (!{seenVar}.Add({keyExpr}))");
            bodyLines.Add($"{indent}    {{");
            bodyLines.Add($"{indent}        failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}            \"Duplicate item in {SyncNaming.EscapeLiteral(LabelOf(listField.Name))}.\", {itemNameof}, \"duplicate\"));");
            bodyLines.Add($"{indent}    }}");
        }

        if (itemField.Type == "file")
        {
            EmitFileChecks(itemField, itemVar, itemNameof, required: true, staticMembers, bodyLines, state, indent + "    ");
        }
        else if (itemField.Type == "choice")
        {
            EmitChoiceChecks(itemField, itemVar, itemNameof, itemField.Required, staticMembers, bodyLines, state, indent + "    ");
        }

        EmitScalarBounds(itemField, itemVar, itemNameof, indent + "    ", bodyLines);

        bodyLines.Add($"{indent}}}");
    }

    /// <summary>Emits <c>required</c> and <c>choices</c> membership checks for a choice value.</summary>
    /// <param name="field">The choice field descriptor.</param>
    /// <param name="expr">The C# expression reading the choice value.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="required">Whether the choice value is required.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitChoiceChecks(
        ValidatorField field,
        string expr,
        string nameofExpr,
        bool required,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        string indent)
    {
        var label = LabelOf(field.Name);
        var hasChoices = field.Choices.Count > 0;
        string? setName = null;

        if (hasChoices)
        {
            setName = state.NextStatic("Allowed" + field.PropertyName + "Choices");
            var literals = string.Join(", ", field.Choices.Select(choice => $"\"{SyncNaming.EscapeLiteral(choice)}\""));
            staticMembers.Add($"    /// <summary>The allowed choice values for {SyncNaming.EscapeXml(label)}.</summary>");
            staticMembers.Add($"    private static readonly HashSet<string> {setName} = new(StringComparer.Ordinal) {{ {literals} }};");
        }

        if (indent == "        ")
        {
            AppendLineGap(bodyLines);
        }

        if (required)
        {
            bodyLines.Add($"{indent}if (string.IsNullOrWhiteSpace({expr}))");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"{RequiredMessageOf(label)} is required.\", {nameofExpr}, \"required\"));");
            bodyLines.Add($"{indent}}}");

            if (setName is not null)
            {
                bodyLines.Add($"{indent}else if (!{setName}.Contains({expr}))");
                bodyLines.Add($"{indent}{{");
                bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
                bodyLines.Add($"{indent}        \"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
                bodyLines.Add($"{indent}}}");
            }
        }
        else if (setName is not null)
        {
            bodyLines.Add($"{indent}if ({expr} is not null && !{setName}.Contains({expr}))");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"The {SyncNaming.EscapeLiteral(label)} value is not an allowed choice.\", {nameofExpr}, \"invalid-choice\"));");
            bodyLines.Add($"{indent}}}");
        }
    }

    /// <summary>Emits <c>required</c>, <c>maxSize</c> (in bytes), and <c>contentTypes</c> checks for a file value.</summary>
    /// <param name="field">The file field descriptor.</param>
    /// <param name="expr">The C# expression reading the byte array.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="required">Whether the file is required.</param>
    /// <param name="staticMembers">The class-level static fields list.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="state">Per-class unique name and helper state.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitFileChecks(
        ValidatorField field,
        string expr,
        string nameofExpr,
        bool required,
        List<string> staticMembers,
        List<string> bodyLines,
        EmitState state,
        string indent)
    {
        var label = LabelOf(field.Name);
        var hasContentTypes = field.ContentTypes.Count > 0;
        var hasMaxSize = field.MaxSizeBytes is > 0;
        string? typesName = null;
        string? maxBytesName = null;

        if (hasContentTypes)
        {
            typesName = state.NextStatic("Allowed" + field.PropertyName + "ContentTypes");
            var literals = string.Join(", ", field.ContentTypes.Select(ct => $"\"{SyncNaming.EscapeLiteral(ct)}\""));
            staticMembers.Add($"    /// <summary>The allowed media types for {SyncNaming.EscapeXml(label)}.</summary>");
            staticMembers.Add($"    private static readonly string[] {typesName} = [{literals}];");
            state.NeedsContentTypeHelper = true;
        }

        if (hasMaxSize)
        {
            maxBytesName = state.NextStatic("Max" + field.PropertyName + "Bytes");
            staticMembers.Add($"    /// <summary>The maximum allowed byte length for {SyncNaming.EscapeXml(label)}.</summary>");
            staticMembers.Add($"    private const long {maxBytesName} = {field.MaxSizeBytes!.Value}L;");
        }

        if (indent == "        ")
        {
            AppendLineGap(bodyLines);
        }

        var local = state.NextLocal(field.PropertyName + "Bytes");

        if (required)
        {
            bodyLines.Add($"{indent}if ({expr} is not {{ Length: > 0 }} {local})");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"{RequiredMessageOf(label)} is required.\", {nameofExpr}, \"required\"));");
            bodyLines.Add($"{indent}}}");

            if (hasMaxSize || hasContentTypes)
            {
                bodyLines.Add($"{indent}else");
                bodyLines.Add($"{indent}{{");
                EmitFileConstraintChecks(local, label, nameofExpr, maxBytesName, typesName, bodyLines, indent + "    ");
                bodyLines.Add($"{indent}}}");
            }
        }
        else if (hasMaxSize || hasContentTypes)
        {
            bodyLines.Add($"{indent}if ({expr} is {{ Length: > 0 }} {local})");
            bodyLines.Add($"{indent}{{");
            EmitFileConstraintChecks(local, label, nameofExpr, maxBytesName, typesName, bodyLines, indent + "    ");
            bodyLines.Add($"{indent}}}");
        }
    }

    /// <summary>Emits the byte-length and content-type signature checks on a non-empty file buffer.</summary>
    /// <param name="bufferVar">The local variable holding the non-empty byte array.</param>
    /// <param name="label">The human-readable field label.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="maxBytesName">The constant name holding the byte limit, or null.</param>
    /// <param name="typesName">The static field name holding allowed content types, or null.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    /// <param name="indent">The line indentation.</param>
    private static void EmitFileConstraintChecks(
        string bufferVar,
        string label,
        string nameofExpr,
        string? maxBytesName,
        string? typesName,
        List<string> bodyLines,
        string indent)
    {
        if (maxBytesName is not null)
        {
            bodyLines.Add($"{indent}if ({bufferVar}.LongLength > {maxBytesName})");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"The {SyncNaming.EscapeLiteral(label)} exceeds the maximum allowed size.\", {nameofExpr}, \"file-too-large\"));");
            bodyLines.Add($"{indent}}}");
        }

        if (typesName is not null)
        {
            bodyLines.Add($"{indent}if (!HasAllowedContentType({bufferVar}, {typesName}))");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"The {SyncNaming.EscapeLiteral(label)} media type is not allowed.\", {nameofExpr}, \"invalid-content-type\"));");
            bodyLines.Add($"{indent}}}");
        }
    }

    /// <summary>Emits cross-field input constraint checks.</summary>
    /// <param name="spec">The validator spec.</param>
    /// <param name="bodyLines">The body lines.</param>
    private static void EmitInputConstraints(ValidatorSpec spec, List<string> bodyLines)
    {
        var constraints = spec.InputConstraints ?? (IReadOnlyList<InputConstraintSpec>)Array.Empty<InputConstraintSpec>();

        foreach (var constraint in constraints)
        {
            var fields = constraint.Fields.Select(Naming.Pascal).ToList();
            var exprs = fields.Select(field => $"message.{field}").ToList();
            var code = constraint.Code ?? constraint.Kind;
            var messageText = constraint.Message ?? $"The {string.Join(", ", fields)} constraint is violated.";

            AppendLineGap(bodyLines);

            switch (constraint.Kind)
            {
                case "all-or-none":
                    {
                        var present = string.Join(" || ", fields.Select(f => $"message.{f} is not null"));
                        var allPresent = string.Join(" && ", fields.Select(f => $"message.{f} is not null"));
                        bodyLines.Add($"        if (({present}) && !({allPresent}))");
                        bodyLines.Add("        {");
                        bodyLines.Add("            failures.Add(new ValidationFailure(");
                        bodyLines.Add($"                \"{SyncNaming.EscapeLiteral(messageText)}\", nameof(message), \"{SyncNaming.EscapeLiteral(code)}\"));");
                        bodyLines.Add("        }");
                        break;
                    }
                case "exactly-one-of":
                    {
                        var count = string.Join(" + ", fields.Select(f => $"(message.{f} is null ? 0 : 1)"));
                        bodyLines.Add($"        if ({count} != 1)");
                        bodyLines.Add("        {");
                        bodyLines.Add("            failures.Add(new ValidationFailure(");
                        bodyLines.Add($"                \"{SyncNaming.EscapeLiteral(messageText)}\", nameof(message), \"{SyncNaming.EscapeLiteral(code)}\"));");
                        bodyLines.Add("        }");
                        break;
                    }
                case "at-least-one-of":
                    {
                        var any = string.Join(" || ", fields.Select(f => $"message.{f} is not null"));
                        bodyLines.Add($"        if (!({any}))");
                        bodyLines.Add("        {");
                        bodyLines.Add("            failures.Add(new ValidationFailure(");
                        bodyLines.Add($"                \"{SyncNaming.EscapeLiteral(messageText)}\", nameof(message), \"{SyncNaming.EscapeLiteral(code)}\"));");
                        bodyLines.Add("        }");
                        break;
                    }
                case "min-items":
                case "max-items":
                    {
                        var min = constraint.Min ?? 0;
                        var max = constraint.Max ?? int.MaxValue;
                        foreach (var field in fields)
                        {
                            if (constraint.Kind == "min-items")
                            {
                                bodyLines.Add($"        if (message.{field} is {{ Count: < {min} }})");
                            }
                            else
                            {
                                bodyLines.Add($"        if (message.{field} is {{ Count: > {max} }})");
                            }
                            bodyLines.Add("        {");
                            bodyLines.Add("            failures.Add(new ValidationFailure(");
                            bodyLines.Add($"                \"{SyncNaming.EscapeLiteral(messageText)}\", nameof(message.{field}), \"{SyncNaming.EscapeLiteral(code)}\"));");
                            bodyLines.Add("        }");
                        }
                        break;
                    }
                case "format":
                    {
                        foreach (var field in fields)
                        {
                            var check = constraint.Format switch
                            {
                                "https-url" => $"!Uri.TryCreate(message.{field}, UriKind.Absolute, out var _) || !message.{field}.StartsWith(\"https://\", StringComparison.Ordinal)",
                                "hh-mm" => $"!System.Text.RegularExpressions.Regex.IsMatch(message.{field} ?? \"\", \"^\\\\d{{2}}:\\\\d{{2}}$\")",
                                "iso-currency" => $"!System.Text.RegularExpressions.Regex.IsMatch(message.{field} ?? \"\", \"^[A-Z]{{3}}$\")",
                                "date-range" => "false",
                                _ => "false",
                            };
                            if (constraint.Format == "date-range" && fields.Count >= 2)
                            {
                                check = $"message.{fields[0]} > message.{fields[1]}";
                            }
                            bodyLines.Add($"        if (message.{field} is not null && ({check}))");
                            bodyLines.Add("        {");
                            bodyLines.Add("            failures.Add(new ValidationFailure(");
                            bodyLines.Add($"                \"{SyncNaming.EscapeLiteral(messageText)}\", nameof(message.{field}), \"{SyncNaming.EscapeLiteral(code)}\"));");
                            bodyLines.Add("        }");
                        }
                        break;
                    }
            }
        }
    }

    /// <summary>Appends the magic-byte content-type detection helper when at least one file field checks content types.</summary>
    /// <param name="lines">The class lines list to append the helper methods to.</param>
    private static void AppendContentTypeHelper(List<string> lines)
    {
        lines.Add("    /// <summary>Checks whether <paramref name=\"content\"/> matches at least one declared media type signature.</summary>");
        lines.Add("    /// <param name=\"content\">The uploaded file bytes.</param>");
        lines.Add("    /// <param name=\"allowedContentTypes\">The declared media types.</param>");
        lines.Add("    /// <returns>True when the bytes match an allowed media type; otherwise false.</returns>");
        lines.Add("    private static bool HasAllowedContentType(byte[] content, string[] allowedContentTypes)");
        lines.Add("    {");
        lines.Add("        foreach (var contentType in allowedContentTypes)");
        lines.Add("        {");
        lines.Add("            if (MatchesContentType(content, contentType))");
        lines.Add("            {");
        lines.Add("                return true;");
        lines.Add("            }");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return false;");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Matches file magic bytes or textual structure against one media type.</summary>");
        lines.Add("    /// <param name=\"content\">The uploaded file bytes.</param>");
        lines.Add("    /// <param name=\"contentType\">The expected media type.</param>");
        lines.Add("    /// <returns>True when the content satisfies the signature check for <paramref name=\"contentType\"/>.</returns>");
        lines.Add("    private static bool MatchesContentType(byte[] content, string contentType) => contentType switch");
        lines.Add("    {");
        lines.Add("        \"application/pdf\" => content.Length >= 5 && content[0] == 0x25 && content[1] == 0x50 && content[2] == 0x44 && content[3] == 0x46 && content[4] == 0x2D,");
        lines.Add("        \"image/png\" => content.Length >= 8 && content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47 && content[4] == 0x0D && content[5] == 0x0A && content[6] == 0x1A && content[7] == 0x0A,");
        lines.Add("        \"image/jpeg\" or \"image/jpg\" => content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF,");
        lines.Add("        \"image/gif\" => content.Length >= 6 && content[0] == (byte)'G' && content[1] == (byte)'I' && content[2] == (byte)'F' && content[3] == (byte)'8' && (content[4] == (byte)'7' || content[4] == (byte)'9') && content[5] == (byte)'a',");
        lines.Add("        \"image/webp\" => content.Length >= 12 && content[0] == (byte)'R' && content[1] == (byte)'I' && content[2] == (byte)'F' && content[3] == (byte)'F' && content[8] == (byte)'W' && content[9] == (byte)'E' && content[10] == (byte)'B' && content[11] == (byte)'P',");
        lines.Add("        \"application/zip\" => content.Length >= 4 && content[0] == 0x50 && content[1] == 0x4B && ((content[2] == 0x03 && content[3] == 0x04) || (content[2] == 0x05 && content[3] == 0x06)),");
        lines.Add("        \"application/json\" => IsTrimmedLead(content, (byte)'{', (byte)'['),");
        lines.Add("        \"application/xml\" or \"text/xml\" or \"image/svg+xml\" => IsTrimmedLead(content, (byte)'<', (byte)'<'),");
        lines.Add("        \"text/plain\" or \"text/csv\" => Array.IndexOf(content, (byte)0) < 0,");
        lines.Add("        _ => content.Length > 0,");
        lines.Add("    };");
        lines.Add("");
        lines.Add("    /// <summary>Checks whether the first non-whitespace byte matches either expected prefix byte.</summary>");
        lines.Add("    /// <param name=\"content\">The uploaded file bytes.</param>");
        lines.Add("    /// <param name=\"first\">The first acceptable leading byte.</param>");
        lines.Add("    /// <param name=\"second\">The second acceptable leading byte.</param>");
        lines.Add("    /// <returns>True when the first non-whitespace byte matches; otherwise false.</returns>");
        lines.Add("    private static bool IsTrimmedLead(byte[] content, byte first, byte second)");
        lines.Add("    {");
        lines.Add("        foreach (var value in content)");
        lines.Add("        {");
        lines.Add("            if (value is (byte)' ' or (byte)'\\t' or (byte)'\\r' or (byte)'\\n')");
        lines.Add("            {");
        lines.Add("                continue;");
        lines.Add("            }");
        lines.Add("");
        lines.Add("            return value == first || value == second;");
        lines.Add("        }");
        lines.Add("");
        lines.Add("        return false;");
        lines.Add("    }");
    }

    /// <summary>Whether a field or any of its nested shapes carries at least one structural rule.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <returns>True when at least one structural rule applies; otherwise false.</returns>
    private static bool HasStructuralRule(ValidatorField field)
    {
        if (field.Type == "file")
        {
            return field.Required || field.ContentTypes.Count > 0 || field.MaxSizeBytes is > 0;
        }

        if (field.Type == "choice")
        {
            return field.Required || field.Choices.Count > 0 || HasLengthBounds(field);
        }

        if (field.Type == "object")
        {
            return field.Required || (field.NestedFields?.Any(HasStructuralRule) ?? false);
        }

        if (field.Type == "list")
        {
            return field.Required
                || field.MinItems is > 0
                || field.Unique
                || field.UniqueFields.Count > 0
                || (field.ScalarItem is not null && HasPerElementScalarRules(field.ScalarItem, field.Unique))
                || (field.NestedFields?.Any(HasStructuralRule) ?? false);
        }

        return (field.Required && PresenceExpression(field, "x") is not null) || HasApplicableBounds(field);
    }

    /// <summary>Whether the field declares any string length bound.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <returns>True when <c>minLength</c> or <c>maxLength</c> is declared; otherwise false.</returns>
    private static bool HasLengthBounds(ValidatorField field) =>
        field.MinLength is not null || field.MaxLength is not null;

    /// <summary>Whether the field declares any numeric bound.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <returns>True when <c>min</c>, <c>max</c>, <c>exclusiveMin</c>, or <c>exclusiveMax</c> is declared; otherwise false.</returns>
    private static bool HasNumericBounds(ValidatorField field) =>
        field.Min is not null || field.Max is not null || field.ExclusiveMin is not null || field.ExclusiveMax is not null;

    /// <summary>Whether the field declares a bound its C# type can enforce.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <returns>True when a numeric bound sits on a numeric field or a length bound sits on a string field; otherwise false.</returns>
    private static bool HasApplicableBounds(ValidatorField field) =>
        (field.Type is "integer" or "decimal" && HasNumericBounds(field))
        || (IsStringType(field) && HasLengthBounds(field));

    /// <summary>Whether one scalar list element carries a per-element validation rule worth a loop.</summary>
    /// <param name="itemField">The scalar or file item descriptor.</param>
    /// <param name="unique">Whether the parent list or the item declares uniqueness.</param>
    /// <returns>True when uniqueness, a file presence check, a choice check, or an applicable bound applies; otherwise false.</returns>
    private static bool HasPerElementScalarRules(ValidatorField itemField, bool unique)
    {
        if (unique || HasApplicableBounds(itemField))
        {
            return true;
        }

        if (itemField.Type == "file")
        {
            return true;
        }

        return itemField.Type == "choice" && (itemField.Required || itemField.Choices.Count > 0);
    }

    /// <summary>Emits the declared numeric and string length bound checks for one scalar value.</summary>
    /// <param name="field">The scalar field descriptor.</param>
    /// <param name="expr">The C# expression reading the scalar value.</param>
    /// <param name="nameofExpr">The C# property name expression for failure reporting.</param>
    /// <param name="indent">The line indentation.</param>
    /// <param name="bodyLines">The <c>ValidateAsync</c> method body lines.</param>
    private static void EmitScalarBounds(
        ValidatorField field,
        string expr,
        string nameofExpr,
        string indent,
        List<string> bodyLines)
    {
        var label = LabelOf(field.Name);
        var checks = new List<(string Condition, string Message, string Code)>();

        if (field.Type is "integer" or "decimal")
        {
            if (field.Min is { } min)
            {
                checks.Add(($"{expr} < {BoundLiteral(min)}", $"The {label} must be at least {BoundText(min)}.", "out-of-range"));
            }

            if (field.Max is { } max)
            {
                checks.Add(($"{expr} > {BoundLiteral(max)}", $"The {label} must be at most {BoundText(max)}.", "out-of-range"));
            }

            if (field.ExclusiveMin is { } exclusiveMin)
            {
                checks.Add(($"{expr} <= {BoundLiteral(exclusiveMin)}", $"The {label} must be greater than {BoundText(exclusiveMin)}.", "out-of-range"));
            }

            if (field.ExclusiveMax is { } exclusiveMax)
            {
                checks.Add(($"{expr} >= {BoundLiteral(exclusiveMax)}", $"The {label} must be less than {BoundText(exclusiveMax)}.", "out-of-range"));
            }
        }

        if (IsStringType(field))
        {
            if (field.MinLength is { } minLength)
            {
                checks.Add(($"{expr} is not null && {expr}.Length < {minLength}", $"The {label} must be at least {minLength} character(s).", "invalid-length"));
            }

            if (field.MaxLength is { } maxLength)
            {
                checks.Add(($"{expr} is not null && {expr}.Length > {maxLength}", $"The {label} must be at most {maxLength} character(s).", "invalid-length"));
            }
        }

        if (checks.Count == 0)
        {
            return;
        }

        if (indent == "        ")
        {
            AppendLineGap(bodyLines);
        }

        foreach (var (condition, message, code) in checks)
        {
            bodyLines.Add($"{indent}if ({condition})");
            bodyLines.Add($"{indent}{{");
            bodyLines.Add($"{indent}    failures.Add(new ValidationFailure(");
            bodyLines.Add($"{indent}        \"{SyncNaming.EscapeLiteral(message)}\", {nameofExpr}, \"{code}\"));");
            bodyLines.Add($"{indent}}}");
        }
    }

    /// <summary>The invariant plain text of one numeric bound for failure messages.</summary>
    /// <param name="value">The bound value.</param>
    /// <returns>The invariant decimal text.</returns>
    private static string BoundText(decimal value) =>
        value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The C# literal of one numeric bound.</summary>
    /// <param name="value">The bound value.</param>
    /// <returns>The literal text, with a decimal suffix for fractional values.</returns>
    private static string BoundLiteral(decimal value)
    {
        var text = BoundText(value);

        return text.Contains('.') ? text + "m" : text;
    }

    /// <summary>Whether the use case declares an identity-required refusal whose domain rule handles empty identifiers.</summary>
    /// <param name="record">The owning use case record.</param>
    /// <returns>True when any refusal code ends with <c>-identity-required</c>.</returns>
    private static bool DeclaresIdentityRequiredRefusal(Record record)
    {
        foreach (var entry in record.Objects(RecordFields.Results))
        {
            var code = TextOf(entry, RecordFields.Refusal) ?? TextOf(entry, RecordFields.Code);
            if (code is { Length: > 0 }
                && code.EndsWith("-identity-required", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The presence-check expression for a required field, or null when its type carries no empty sentinel or domain rules enforce the identity check with HTTP 409 or 422. A list field reports emptiness only when <c>nonEmpty: true</c> is declared on the required collection.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <param name="expr">The C# expression reading the field value.</param>
    /// <returns>The boolean C# expression evaluating emptiness, or null.</returns>
    private static string? PresenceExpression(ValidatorField field, string expr)
    {
        if (field.Type == "id" && field.ValidationStatus is 409 or 422)
        {
            return null;
        }

        if (field.Type is "text" or "email" or "choice")
        {
            return $"string.IsNullOrWhiteSpace({expr})";
        }

        if (field.Type == "id")
        {
            // The declared message property type on disk wins over the YAML-derived type:
            // a hand-written typed identifier has no equality operator against Guid.Empty.
            return PresenceExpressionForId(field, expr);
        }

        if (field.Type is "date" or "date-time")
        {
            return $"{expr} == default";
        }

        if (field.Type == "file")
        {
            return $"{expr} is null || {expr}.Length == 0";
        }

        if (field.Type == "list")
        {
            return field.Required && field.NonEmpty
                ? $"{expr} is null || {expr}.Count == 0"
                : $"{expr} is null";
        }

        if (field.Type == "object")
        {
            return $"{expr} is null";
        }

        return null;
    }

    /// <summary>The presence-check expression for one required identity field.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <param name="expr">The C# expression reading the field value.</param>
    /// <returns>The boolean C# expression evaluating emptiness.</returns>
    private static string PresenceExpressionForId(ValidatorField field, string expr)
    {
        if (field.PropertyType is { Length: > 0 } propertyType)
        {
            var (simpleName, isNullable) = SplitDeclaredType(propertyType);

            if (string.Equals(simpleName, "Guid", StringComparison.Ordinal))
            {
                return isNullable ? $"{expr} is null || {expr} == Guid.Empty" : $"{expr} == Guid.Empty";
            }

            if (simpleName is "string" or "String")
            {
                return $"string.IsNullOrWhiteSpace({expr})";
            }

            return isNullable ? $"{expr} is null || {expr} == default" : $"{expr} == default";
        }

        return ScaffoldNaming.IdType(field.Identifies) == "Guid"
            ? $"{expr} == Guid.Empty"
            : $"{expr} == default";
    }

    /// <summary>Splits one declared C# type text into its simple type name and whether it is a nullable value type.</summary>
    /// <param name="propertyType">The declared C# type text, such as <c>TicketId?</c> or <c>System.Guid</c>.</param>
    /// <returns>The simple type name and the nullable flag.</returns>
    private static (string SimpleName, bool IsNullable) SplitDeclaredType(string propertyType)
    {
        var text = propertyType.Trim();
        var isNullable = text.EndsWith('?');

        if (text.StartsWith("Nullable<", StringComparison.Ordinal) && text.EndsWith('>'))
        {
            isNullable = true;
            text = text["Nullable<".Length..^1];
        }

        text = text.Trim().TrimEnd('?');
        var separator = text.LastIndexOf('.');

        if (separator >= 0)
        {
            text = text[(separator + 1)..];
        }

        var generic = text.IndexOf('<');

        if (generic >= 0)
        {
            text = text[..generic];
        }

        return (text.Trim(), isNullable);
    }

    /// <summary>Non-nullable C# type of a unique key or scalar list item for <c>HashSet&lt;T&gt;</c> construction.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <returns>The non-nullable C# type name.</returns>
    private static string NonNullableRowFieldType(ValidatorField field)
    {
        if (field.Type == "id")
        {
            return ScaffoldNaming.IdType(field.Identifies);
        }

        return ScaffoldNaming.FieldType(field.Type, required: true);
    }

    /// <summary>Expression reading a unique key component from a row variable, normalizing nullable strings to empty.</summary>
    /// <param name="rowVar">The row variable name.</param>
    /// <param name="field">The key field descriptor.</param>
    /// <returns>The C# key component expression.</returns>
    private static string KeyComponentExpression(string rowVar, ValidatorField field)
    {
        var expr = $"{rowVar}.{field.PropertyName}";

        if (IsStringType(field) && !field.Required)
        {
            return $"{expr} ?? \"\"";
        }

        if (!field.Required && field.Type is not ("text" or "email" or "choice" or "file" or "list" or "object"))
        {
            return $"{expr} ?? default";
        }

        return expr;
    }

    /// <summary>Whether the field renders as a C# <c>string</c>.</summary>
    /// <param name="field">The validator field descriptor.</param>
    /// <returns>True when the field type maps to <c>string</c>.</returns>
    private static bool IsStringType(ValidatorField field) =>
        field.Type is "text" or "email" or "choice";

    /// <summary>Collects typed identifier namespaces needed when unique row keys reference typed IDs.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="currentTarget">The active sync target.</param>
    /// <param name="fallbackModule">The module owning the use case.</param>
    /// <param name="fields">The parsed validator fields.</param>
    /// <returns>Distinct sorted namespaces for typed IDs used in uniqueness sets.</returns>
    private static List<string> CollectTypedIdUsings(
        ProjectModel model,
        SyncTarget currentTarget,
        string fallbackModule,
        IReadOnlyList<ValidatorField> fields)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        void Scan(IEnumerable<ValidatorField> list)
        {
            foreach (var field in list)
            {
                if (field.NestedFields is { Count: > 0 } nested)
                {
                    foreach (var keyName in field.UniqueFields)
                    {
                        var keyField = nested.FirstOrDefault(nf => string.Equals(nf.Name, keyName, StringComparison.Ordinal));

                        if (keyField is not null && keyField.Type == "id")
                        {
                            AddIdUsing(keyField.Identifies);
                        }
                    }

                    Scan(nested);
                }
            }
        }

        void AddIdUsing(string? identifies)
        {
            if (!SyncNaming.TrySplitAggregateIdentifies(identifies, out var home, out var aggregateName))
            {
                return;
            }

            var idType = SyncNaming.ModulePascal(aggregateName) + "Id";

            if (PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
            {
                usings.Add(kernelNamespace);
                return;
            }

            if (home is null)
            {
                var bare = SyncNaming.StripFragment(identifies!);
                home = model.Records
                    .FirstOrDefault(r => r.Type == RecordTypes.Aggregate && string.Equals(r.Id, bare, StringComparison.Ordinal))
                    ?.Module ?? fallbackModule;
            }

            usings.Add(SyncPlan.TypedIdNamespaceOf(model, currentTarget, home, aggregateName));
        }

        Scan(fields);
        return [.. usings];
    }

    /// <summary>Resolves the member types declared by one message type on disk, walking its base types.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="messageName">The message type name to resolve.</param>
    /// <param name="cache">The per-collect scan cache keyed by folder pair.</param>
    /// <returns>The declared member names mapped to their C# type texts, or an empty map when the type is not declared on disk.</returns>
    private static Dictionary<string, string> ResolveDeclaredPropertyTypes(
        ProjectModel model,
        string moduleFolder,
        string? contractsFolder,
        string messageName,
        Dictionary<string, Dictionary<string, (Dictionary<string, string> Members, List<string> BaseTypeNames)>> cache)
    {
        var key = DeclaredFolderKeyOf(moduleFolder) + "|" + DeclaredFolderKeyOf(contractsFolder);

        if (!cache.TryGetValue(key, out var types))
        {
            types = ScanDeclaredMemberTypes(model, moduleFolder, contractsFolder);
            cache[key] = types;
        }

        var members = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Visit(string typeName)
        {
            if (!visited.Add(typeName) || !types.TryGetValue(typeName, out var declared))
            {
                return;
            }

            foreach (var (memberName, memberType) in declared.Members)
            {
                members.TryAdd(memberName, memberType);
            }

            foreach (var baseName in declared.BaseTypeNames)
            {
                Visit(baseName);
            }
        }

        Visit(messageName);

        return members;
    }

    /// <summary>The normalized full path of one folder for declared-type cache lookups.</summary>
    /// <param name="folder">The folder path, or null.</param>
    /// <returns>The normalized full path without a trailing separator, or empty.</returns>
    private static string DeclaredFolderKeyOf(string? folder) =>
        string.IsNullOrWhiteSpace(folder)
            ? string.Empty
            : Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    /// <summary>Scans the C# files under the module and contracts folders for top-level type declarations and their declared members.</summary>
    /// <param name="model">The built project model whose source trees are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <returns>The type names mapped to their declared members and base type names.</returns>
    private static Dictionary<string, (Dictionary<string, string> Members, List<string> BaseTypeNames)> ScanDeclaredMemberTypes(
        ProjectModel model,
        string moduleFolder,
        string? contractsFolder)
    {
        var declarations = new Dictionary<string, List<(TypeDeclarationSyntax Declaration, bool IsGenerated)>>(StringComparer.OrdinalIgnoreCase);
        var roots = new List<string>();

        void AddRoot(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (!roots.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(full);
            }
        }

        AddRoot(contractsFolder);
        AddRoot(moduleFolder);

        var inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedSourceTrees = SyncPlan.GetNormalizedSourceTrees(model);
        var treeLookup = normalizedSourceTrees.Lookup;

        void IndexTree(string filePath, SyntaxTree tree)
        {
            var isGenerated = Path.GetFileName(filePath).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);

            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                var name = declaration.Identifier.ValueText;

                if (name.Length == 0)
                {
                    continue;
                }

                if (!declarations.TryGetValue(name, out var typeDeclarations))
                {
                    typeDeclarations = [];
                    declarations[name] = typeDeclarations;
                }

                typeDeclarations.Add((declaration, isGenerated));
            }
        }

        try
        {
            foreach (var root in roots)
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                foreach (var file in SourceTree.Files(root, ".cs"))
                {
                    var full = Path.GetFullPath(file);

                    if (SyncPlan.IsDeletedPath(full) || !inspectedFiles.Add(full))
                    {
                        continue;
                    }

                    if (treeLookup.TryGetValue(full, out var cachedTree))
                    {
                        IndexTree(full, cachedTree);
                        continue;
                    }

                    string text;

                    try
                    {
                        text = File.ReadAllText(full);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    IndexTree(full, CSharpSyntaxTree.ParseText(text));
                }
            }

            var rootPrefixes = roots
                .Select(root => root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .ToList();

            foreach (var (normalized, tree) in normalizedSourceTrees.SortedEntries)
            {
                if (!Path.IsPathFullyQualified(normalized)
                    || !rootPrefixes.Any(prefix => normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    || SyncPlan.IsDeletedPath(normalized)
                    || !inspectedFiles.Add(normalized))
                {
                    continue;
                }

                IndexTree(normalized, tree);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Keep the declarations collected so far; the YAML-derived check still applies.
        }

        var types = new Dictionary<string, (Dictionary<string, string> Members, List<string> BaseTypeNames)>(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, typeDeclarations) in declarations)
        {
            var members = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var baseTypeNames = new List<string>();

            foreach (var (declaration, _) in typeDeclarations.Where(entry => !entry.IsGenerated).Concat(typeDeclarations.Where(entry => entry.IsGenerated)))
            {
                AddDeclaredMembers(declaration, members);

                if (declaration.BaseList is not null)
                {
                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        var baseName = SimpleTypeNameOf(baseType.Type);

                        if (baseName.Length > 0 && !baseTypeNames.Contains(baseName, StringComparer.OrdinalIgnoreCase))
                        {
                            baseTypeNames.Add(baseName);
                        }
                    }
                }
            }

            types[name] = (members, baseTypeNames);
        }

        return types;
    }

    /// <summary>Adds the members one type declaration states to the declared member map.</summary>
    /// <param name="declaration">The type declaration syntax.</param>
    /// <param name="members">The declared member names mapped to their C# type texts.</param>
    private static void AddDeclaredMembers(TypeDeclarationSyntax declaration, Dictionary<string, string> members)
    {
        if (declaration is RecordDeclarationSyntax recordDeclaration && recordDeclaration.ParameterList is not null)
        {
            foreach (var parameter in recordDeclaration.ParameterList.Parameters)
            {
                if (parameter.Type is not null)
                {
                    members.TryAdd(parameter.Identifier.ValueText, parameter.Type.ToString());
                }
            }
        }

        foreach (var member in declaration.Members)
        {
            switch (member)
            {
                case PropertyDeclarationSyntax property:
                    members.TryAdd(property.Identifier.ValueText, property.Type.ToString());
                    break;
                case FieldDeclarationSyntax field:
                    foreach (var variable in field.Declaration.Variables)
                    {
                        members.TryAdd(variable.Identifier.ValueText, field.Declaration.Type.ToString());
                    }

                    break;
            }
        }
    }

    /// <summary>The simple name of one type syntax.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleTypeNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleTypeNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleTypeNameOf(alias.Name),
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => type.ToString(),
    };

    /// <summary>Inspects non-generated C# files in a use-case folder to check whether a hand-written validator replaces generation or only contributes <c>ValidateCrossFieldRules</c>.</summary>
    /// <param name="useCaseFolder">The resolved Application use-case folder.</param>
    /// <param name="validatorClassName">The expected validator class name.</param>
    /// <param name="messageName">The message type name validated by the validator.</param>
    /// <returns>Flags indicating full override and presence of a <c>ValidateCrossFieldRules</c> hook.</returns>
    private static (bool OverridesAll, bool HasCrossFieldRulesHook, string? SuppressorPath) InspectHandWrittenValidator(
        string useCaseFolder,
        string validatorClassName,
        string messageName)
    {
        if (!Directory.Exists(useCaseFolder))
        {
            return (false, false, null);
        }

        var overridesAll = false;
        var hasCrossFieldRulesHook = false;
        string? suppressorPath = null;

        try
        {
            foreach (var file in Directory.EnumerateFiles(useCaseFolder, "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                var root = CSharpSyntaxTree.ParseText(text).GetRoot();

                foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    if (type.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    var isExpectedName = string.Equals(type.Identifier.ValueText, validatorClassName, StringComparison.OrdinalIgnoreCase);

                    if (type.BaseList is not null)
                    {
                        foreach (var baseType in type.BaseList.Types)
                        {
                            if (ImplementsValidatorFor(baseType.Type, messageName) && !isExpectedName)
                            {
                                overridesAll = true;
                                suppressorPath ??= file;
                            }
                        }
                    }

                    if (!isExpectedName)
                    {
                        continue;
                    }

                    var isPartial = type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));

                    if (!isPartial)
                    {
                        overridesAll = true;
                        suppressorPath ??= file;
                    }

                    foreach (var method in type.Members.OfType<MethodDeclarationSyntax>())
                    {
                        if (string.Equals(method.Identifier.ValueText, "ValidateAsync", StringComparison.Ordinal))
                        {
                            overridesAll = true;
                            suppressorPath ??= file;
                        }
                        else if (string.Equals(method.Identifier.ValueText, "ValidateCrossFieldRules", StringComparison.Ordinal))
                        {
                            hasCrossFieldRulesHook = true;
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (overridesAll, hasCrossFieldRulesHook, suppressorPath);
        }

        return (overridesAll, hasCrossFieldRulesHook, suppressorPath);
    }

    /// <summary>Whether <paramref name="type" /> names <c>ICommandValidator&lt;T&gt;</c> or <c>IQueryValidator&lt;T&gt;</c> for <paramref name="messageName" />.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <param name="messageName">The message type name to match case-insensitively.</param>
    /// <returns>True when the base type validates the message; otherwise false.</returns>
    private static bool ImplementsValidatorFor(TypeSyntax type, string messageName)
    {
        var generic = type switch
        {
            GenericNameSyntax direct => direct,
            QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
            _ => null,
        };

        if (generic is null
            || generic.Identifier.ValueText is not ("ICommandValidator" or "IQueryValidator")
            || generic.TypeArgumentList.Arguments.Count != 1)
        {
            return false;
        }

        var arg = generic.TypeArgumentList.Arguments[0] switch
        {
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => generic.TypeArgumentList.Arguments[0].ToString(),
        };

        return string.Equals(arg, messageName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Parses a <c>file</c> input's <c>maxSize</c> into bytes and records a sync error on invalid text.</summary>
    /// <param name="record">The owning use case record.</param>
    /// <param name="fieldName">The input field name.</param>
    /// <param name="node">The input JSON object.</param>
    /// <param name="errors">The error list receiving invalid size messages.</param>
    /// <returns>The size limit in bytes, or null when absent or invalid.</returns>
    private static long? ReadMaxSizeBytes(Record record, string fieldName, JsonElement node, List<string> errors)
    {
        var raw = TextOf(node, RecordFields.MaxSize);

        if (raw is not { Length: > 0 })
        {
            return null;
        }

        var bytes = ScreenContractsRenderer.MaxSizeBytesOf(raw);

        if (bytes is null)
        {
            errors.Add($"Use case '{record.Id}' input '{fieldName}' declares invalid maxSize '{raw}'.");
        }

        return bytes;
    }

    /// <summary>The plural aggregate folder segment of a use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The PascalCase plural aggregate name, or null.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>Human-readable label for failure messages derived from the camelCase or kebab-case input name.</summary>
    /// <param name="name">The input field name.</param>
    /// <returns>The lowercase space-separated label.</returns>
    private static string LabelOf(string name) => Naming.Kebab(name).Replace('-', ' ');

    /// <summary>The required-field failure message for one human-readable field label, opening with the article the label sound needs.</summary>
    /// <param name="label">The lowercase space-separated field label.</param>
    /// <returns>The failure message with the agreed indefinite article.</returns>
    private static string RequiredMessageOf(string label)
    {
        var article = SyncNaming.IndefiniteArticle(label);
        return $"{char.ToUpperInvariant(article[0])}{article[1..]} {SyncNaming.EscapeLiteral(label)}";
    }

    /// <summary>The row part name of a list field, matching <see cref="UseCaseMessagesRenderer"/>.</summary>
    /// <param name="fieldName">The list field name.</param>
    /// <returns>The row type suffix.</returns>
    private static string RowNameOf(string fieldName) =>
        ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(fieldName)) + "Row";

    /// <summary>Reads the <c>required</c> boolean flag according to input or row context; <c>optional: true</c> always makes the field not required.</summary>
    /// <param name="node">The field JSON object.</param>
    /// <param name="isInputContext">Whether omitted <c>required</c> defaults to false.</param>
    /// <returns>True when the field is required.</returns>
    private static bool RequiredOf(JsonElement node, bool isInputContext)
    {
        if (FlagOf(node, RecordFields.Optional))
        {
            return false;
        }

        bool? stated = node.ValueKind == JsonValueKind.Object
            && node.TryGetProperty(RecordFields.Required, out var flag)
            && flag.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? flag.ValueKind == JsonValueKind.True
                : null;

        return isInputContext ? stated == true : stated ?? true;
    }

    /// <summary>Reads an optional numeric bound property or returns null.</summary>
    /// <param name="node">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The numeric bound as a decimal, or null.</returns>
    private static decimal? DecimalOf(JsonElement node, string name)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        if (value.TryGetDecimal(out var parsed))
        {
            return parsed;
        }

        if (value.TryGetInt64(out var whole))
        {
            return whole;
        }

        return value.TryGetDouble(out var floating) ? (decimal)floating : null;
    }

    /// <summary>Reads an optional string property or returns null.</summary>
    /// <param name="node">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Reads an optional boolean flag, defaulting to false.</summary>
    /// <param name="node">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>True when the property equals boolean true.</returns>
    private static bool FlagOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.True;

    /// <summary>Reads an optional integer property or returns null.</summary>
    /// <param name="node">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The integer value, or null.</returns>
    private static int? IntOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var parsed)
            ? parsed
            : null;

    /// <summary>Reads an optional nested JSON object.</summary>
    /// <param name="node">The parent JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The nested object, or null.</returns>
    private static JsonElement? ObjectOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : null;

    /// <summary>Reads an optional array of JSON objects.</summary>
    /// <param name="node">The parent JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The object elements in declaration order.</returns>
    private static List<JsonElement> ObjectArrayOf(JsonElement node, string name)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(name, out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return array.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>Reads an optional array of non-empty strings.</summary>
    /// <param name="node">The parent JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string elements in declaration order.</returns>
    private static List<string> StringArrayOf(JsonElement node, string name) =>
        SyncPlan.EntryStrings(node, name);

    /// <summary>Appends a blank separator line between top-level checks when body lines already exist.</summary>
    /// <param name="lines">The method body lines list.</param>
    private static void AppendLineGap(List<string> lines)
    {
        if (lines.Count > 0)
        {
            lines.Add("");
        }
    }

    /// <summary>Per-validator local variable and static field naming state.</summary>
    private sealed class EmitState
    {
        /// <summary>Reserved and allocated local variable names inside <c>ValidateAsync</c>.</summary>
        private readonly HashSet<string> _locals = new(StringComparer.Ordinal)
        {
            "message", "cancellationToken", "failures",
        };

        /// <summary>Allocated static field names inside the validator class.</summary>
        private readonly HashSet<string> _statics = new(StringComparer.Ordinal);

        /// <summary>Gets or sets a value indicating whether the file-header helper must be emitted.</summary>
        public bool NeedsContentTypeHelper { get; set; }

        /// <summary>Returns a unique camelCase local variable name within <c>ValidateAsync</c>.</summary>
        /// <param name="hint">The preferred local identifier hint.</param>
        /// <returns>A valid unique local variable name.</returns>
        public string NextLocal(string hint)
        {
            var camel = SyncNaming.Camel(SyncNaming.Kebab(hint));

            if (camel.Length == 0 || char.IsDigit(camel[0]))
            {
                camel = "v" + camel;
            }

            if (camel is "default" or "object" or "string" or "event" or "params" or "in" or "out" or "ref")
            {
                camel += "Value";
            }

            return SyncNaming.UniqueName(camel, _locals);
        }

        /// <summary>Returns a unique PascalCase static field name within the validator class.</summary>
        /// <param name="hint">The preferred static field name hint.</param>
        /// <returns>A unique static field name.</returns>
        public string NextStatic(string hint) => SyncNaming.UniqueName(hint, _statics);
    }
}

/// <summary>The structural validators part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated structural validator files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectValidators(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ValidatorsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
