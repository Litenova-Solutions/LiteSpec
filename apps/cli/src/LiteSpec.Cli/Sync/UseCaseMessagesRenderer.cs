using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the command, query and result messages of every use case the records
///     declare: one sealed class per message under a
///     <c>[MessageContract]</c> attribute naming its stable contract, and one per
///     result, each with an explicit constructor and documented init properties
///     and carrying the implements mark of its use case record. A use case
///     another module reaches is public and writes to
///     <c>Contracts/{Aggregates}/{Stem}/Inputs/</c> and
///     <c>Contracts/{Aggregates}/{Stem}/Outputs/</c>, or to
///     <c>Contracts/Module/{Stem}/Inputs/</c> and
///     <c>Contracts/Module/{Stem}/Outputs/</c> when no aggregate holds it; a
///     module-internal use case is internal and writes to the matching
///     <c>Application/UseCases/</c> folders. A hand-written file of the same name in
///     the same folder replaces the generated file, so an existing hand-written
///     command, query or result is never duplicated.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class UseCaseMessagesRenderer
{
    /// <summary>One typed field a use-case message or result declares: its name as written, its meaning, the C# type it renders as, the record it identifies when it identifies one, and the part record it carries when it is an object or a list of rows.</summary>
    /// <param name="Name">The field name as the record writes it, such as copyId.</param>
    /// <param name="Meaning">The field meaning the record states.</param>
    /// <param name="CSharpType">The C# type the field renders as, such as CopyId or string.</param>
    /// <param name="Identifies">The identifies value behind a typed identifier field, or null when the field identifies nothing.</param>
    /// <param name="NestedFields">The fields of the part record an object field or a multi-field list row carries, or null when the field carries no part record.</param>
    /// <param name="NestedTypeName">The top-level name of the part record the field carries, such as BorrowCopyCommandAddress or ListLoansQueryResultLoanRow, or null.</param>
    /// <param name="From">The closed transform expression the output field record declares in <c>from</c>, such as <c>aggregate.Id</c>, or null when the field declares none.</param>
    public sealed record MessageField(
        string Name,
        string Meaning,
        string CSharpType,
        string? Identifies = null,
        IReadOnlyList<MessageField>? NestedFields = null,
        string? NestedTypeName = null,
        string? From = null);

    /// <summary>Whether a field is a message input, a result output, or a row leaf of a part record: the contexts type it with the scaffold required rules of each place.</summary>
    private enum FieldContext
    {
        /// <summary>A message input: optional unless the record marks it required.</summary>
        Input,

        /// <summary>A result output: always present unless the record marks the field optional.</summary>
        Output,

        /// <summary>A leaf of a part row record: always present unless the record marks it optional.</summary>
        Leaf,
    }

    /// <summary>The message type name of one use case: the stem with the Command or Query suffix, such as BorrowCopyCommand.</summary>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The message type name.</returns>
    public static string MessageNameOf(string stem, string kind) =>
        stem + (kind == "command" ? "Command" : "Query");

    /// <summary>The result type name of one use case: the stem with the CommandResult or QueryResult suffix, such as BorrowCopyCommandResult.</summary>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The result type name.</returns>
    public static string ResultNameOf(string stem, string kind) =>
        stem + (kind == "command" ? "CommandResult" : "QueryResult");

    /// <summary>
    ///     Renders one command or query message as C#: a sealed class under
    ///     its message contract attribute, implementing <c>ICommand</c> or
    ///     <c>IQuery</c> of its result, with an explicit constructor holding
    ///     one documented parameter per declared input in record order and
    ///     one documented <c>{ get; init; }</c> property per input. An object
    ///     input or a list of rows renders as a top-level part class in its
    ///     own Inputs file.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="title">The use case title the record states.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="messageName">The message type name, such as BorrowCopyCommand.</param>
    /// <param name="resultName">The result type name, such as BorrowCopyCommandResult.</param>
    /// <param name="fields">The typed inputs the use case record declares, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced message, including its Application, UseCases, aggregate or Module, stem and Inputs folders, or its Contracts folders.</param>
    /// <param name="outputsNamespace">The C# namespace holding the result type.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="visibility">The accessibility of the message class: public in Contracts, internal in Application.</param>
    /// <param name="recordStyle">The declared record style retained for compatibility; the message always renders as a sealed class with an explicit constructor.</param>
    /// <param name="idempotencyKeyTemplate">The idempotency key template the record declares for a command, or null for none.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="actingAccountMarker">The acting-account marker interface name (optionally namespace-qualified) the message implements, such as <c>IActingAccountCommand</c>, or null when the message carries no acting account.</param>
    /// <param name="actingAccountClaimInput">The claim input field name supplying the acting account value, or null.</param>
    /// <param name="actingAccountGuidMember">Optional explicit interface member (optionally namespace-qualified) forwarding the claim input as a <see cref="Guid"/>.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderMessageDotnet(
        string useCaseId,
        string title,
        string kind,
        string messageName,
        string resultName,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string outputsNamespace,
        string targetNamespace,
        string visibility = "public",
        string? recordStyle = null,
        string? idempotencyKeyTemplate = null,
        string? typedIdSegment = null,
        string? actingAccountMarker = null,
        string? actingAccountClaimInput = null,
        string? actingAccountGuidMember = null,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null)
    {
        _ = recordStyle;
        var propertyNames = ParameterNamesOf(fields);
        var usings = UsingsOf(fields, @namespace, targetNamespace, typedIdSegment, model, typedIdTarget);
        usings.Add(kind == "command" ? "LiteBus.Commands.Abstractions" : "LiteBus.Queries.Abstractions");
        usings.Add("LiteBus.Messaging.Abstractions");
        usings.Add(outputsNamespace);
        var simpleMarker = SplitQualifiedType(actingAccountMarker, usings);
        var guidMemberLines = ActingAccountGuidMemberLinesOf(actingAccountMarker, actingAccountClaimInput, actingAccountGuidMember, fields, propertyNames, usings);
        var heading = HeadingOf(title, useCaseId);
        var summary = heading.EndsWith('.') ? heading : heading + ".";
        var baseTypes = new List<string> { kind == "command" ? $"ICommand<{resultName}>" : $"IQuery<{resultName}>" };

        if (simpleMarker is { Length: > 0 } marker)
        {
            baseTypes.Add(marker);
        }

        var keyTemplate = kind == "command" ? idempotencyKeyTemplate : null;
        var extraMembers = ExtraMembersOf(fields, propertyNames, keyTemplate, guidMemberLines);
        var classLines = ClassLinesOf(
            visibility,
            messageName,
            summary,
            [SyncNaming.ImplementsLine(useCaseId, "inputs")],
            fields,
            baseTypes,
            [$"[MessageContract(\"{SyncNaming.EscapeLiteral(ContractNameOf(useCaseId))}\", 1)]"],
            extraMembers);

        return FileOf(classLines, usings, @namespace);
    }

    /// <summary>The C# reserved keywords that must be escaped with <c>@</c> when used as parameter identifiers.</summary>
    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed",
        "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw",
        "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using",
        "virtual", "void", "volatile", "while",
    };

    /// <summary>
    ///     Renders the static cross-module dispatch factory helper for a public command
    ///     placed in <c>Contracts</c>: a <c>public static class {CommandName}Dispatch</c>
    ///     carrying <c>[GeneratedCode("LiteSpec.Cli", "7.0.0")]</c> with a <c>ForSystem</c>
    ///     factory requiring explicit tenant identity (and an idempotency key when keyed)
    ///     and returning the constructed command alongside <c>CommandMediationSettings</c>
    ///     carrying <c>ExecutionIdentity.System with { TenantId = ... }</c>.
    /// </summary>
    /// <param name="messageName">The command type name, such as BorrowCopyCommand.</param>
    /// <param name="fields">The typed inputs the command declares, in record order.</param>
    /// <param name="namespace">The C# namespace of the command's Inputs folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="recordStyle">The declared record style retained for compatibility; the command always renders as a sealed class constructed through its explicit constructor.</param>
    /// <param name="isKeyed">Whether the command declares keyed idempotency (<c>mode: key</c>).</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="tenantIdType">The tenant identifier parameter type (<c>Guid</c> or <c>TenantId</c>).</param>
    /// <param name="tenantIdNamespace">The optional namespace holding the typed tenant identifier.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="isTenantNone">Whether the command declares <c>access.tenant: none</c> and also exposes a tenantless system factory.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <param name="useCaseId">The use case identifier the dispatch factory implements, such as use-case/lending.borrow-copy, or null for none.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDispatchDotnet(
        string messageName,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string? recordStyle = null,
        bool isKeyed = false,
        string? typedIdSegment = null,
        string tenantIdType = "Guid",
        string? tenantIdNamespace = null,
        ProjectModel? model = null,
        bool isTenantNone = false,
        SyncTarget? typedIdTarget = null,
        string? useCaseId = null)
    {
        var usings = UsingsOf(fields, @namespace, targetNamespace, typedIdSegment, model, typedIdTarget);
        usings.Add("LiteBus.Commands.Abstractions");
        usings.Add("LiteBus.Messaging.Abstractions");
        usings.Add("System");
        usings.Add("System.CodeDom.Compiler");

        var effectiveTenantNamespace = tenantIdNamespace;

        if (model is not null
            && KernelTypeNamespaceOf(model, tenantIdType) is { Length: > 0 } kernelTenantNamespace)
        {
            if (effectiveTenantNamespace is { Length: > 0 })
            {
                usings.Remove(effectiveTenantNamespace);
            }

            effectiveTenantNamespace = kernelTenantNamespace;
        }

        foreach (var field in fields)
        {
            AddKernelFieldUsings(usings, model, field, @namespace, targetNamespace, typedIdSegment, typedIdTarget);
        }

        if (effectiveTenantNamespace is { Length: > 0 })
        {
            usings.Add(effectiveTenantNamespace);
        }

        var useInitProperties = string.Equals(recordStyle, "init-properties", StringComparison.Ordinal);
        var propertyNames = useInitProperties ? ParameterNamesOf(fields) : [];
        var lines = new List<string>();
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add($"/// <summary>Creates <see cref=\"{SyncNaming.EscapeXml(messageName)}\"/> instances with explicit system mediation settings for cross-module dispatch.</summary>");

        if (useCaseId is { Length: > 0 })
        {
            lines.Add(SyncNaming.ImplementsLine(useCaseId, "inputs"));
        }

        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add("[GeneratedCode(\"LiteSpec.Cli\", \"7.0.0\")]");
        lines.Add($"public static class {messageName}Dispatch");
        lines.Add("{");

        var takenParams = new HashSet<string>(StringComparer.Ordinal) { "tenantId" };

        if (isKeyed)
        {
            takenParams.Add("idempotencyKey");
        }

        var methodParams = new List<(string Type, string Name)>(fields.Count + 2)
        {
            (tenantIdType, "tenantId"),
        };

        if (isKeyed)
        {
            methodParams.Add(("string", "idempotencyKey"));
        }

        var payloadParams = new List<string>(fields.Count);

        for (var index = 0; index < fields.Count; index++)
        {
            var paramName = SyncNaming.UniqueName(DispatchParameterNameOf(fields[index].Name), takenParams);
            payloadParams.Add(paramName);
            methodParams.Add((fields[index].CSharpType, paramName));
        }

        lines.Add($"    /// <summary>Creates a <see cref=\"{SyncNaming.EscapeXml(messageName)}\"/> paired with tenant-scoped system mediation settings.</summary>");
        lines.Add("    /// <param name=\"tenantId\">The tenant the command executes in.</param>");

        if (isKeyed)
        {
            lines.Add("    /// <param name=\"idempotencyKey\">The idempotency key supplied for the command dispatch.</param>");
        }

        for (var index = 0; index < fields.Count; index++)
        {
            var doc = fields[index].Meaning.Length > 0 ? fields[index].Meaning : $"The {fields[index].Name} input.";
            var docParam = payloadParams[index].TrimStart('@');
            lines.Add($"    /// <param name=\"{SyncNaming.EscapeXml(docParam)}\">{SyncNaming.EscapeXml(doc)}</param>");
        }

        lines.Add("    /// <returns>The constructed command and system mediation settings.</returns>");
        lines.Add($"    public static ({messageName} Command, CommandMediationSettings Settings) ForSystem(");

        for (var index = 0; index < methodParams.Count; index++)
        {
            var suffix = index + 1 < methodParams.Count ? "," : ")";
            lines.Add($"        {methodParams[index].Type} {methodParams[index].Name}{suffix}");
        }

        lines.Add("    {");
        var emptyCheck = tenantIdType == "Guid" ? "tenantId == Guid.Empty" : "tenantId.Value == Guid.Empty";
        lines.Add($"        if ({emptyCheck})");
        lines.Add("        {");
        lines.Add("            throw new ArgumentException(\"Tenant identity is required.\", nameof(tenantId));");
        lines.Add("        }");

        if (isKeyed)
        {
            lines.Add("");
            lines.Add("        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);");
        }

        lines.Add("");

        if (fields.Count == 0)
        {
            lines.Add($"        var command = new {messageName}();");
        }
        else if (useInitProperties)
        {
            lines.Add($"        var command = new {messageName}");
            lines.Add("        {");

            for (var index = 0; index < fields.Count; index++)
            {
                lines.Add($"            {propertyNames[index]} = {payloadParams[index]},");
            }

            lines.Add("        };");
        }
        else if (fields.Count == 1)
        {
            lines.Add($"        var command = new {messageName}({payloadParams[0]});");
        }
        else
        {
            lines.Add($"        var command = new {messageName}(");

            for (var index = 0; index < fields.Count; index++)
            {
                var suffix = index + 1 < fields.Count ? "," : ");";
                lines.Add($"            {payloadParams[index]}{suffix}");
            }
        }

        lines.Add("        var settings = new CommandMediationSettings");
        lines.Add("        {");
        lines.Add("            Identity = ExecutionIdentity.System with { TenantId = tenantId.ToString() },");

        if (isKeyed)
        {
            lines.Add("            Items =");
            lines.Add("            {");
            lines.Add("                [nameof(SuppliedIdempotencyKey)] = new SuppliedIdempotencyKey(idempotencyKey),");
            lines.Add("            },");
        }

        lines.Add("        };");
        lines.Add("");
        lines.Add("        return (command, settings);");
        lines.Add("    }");

        if (isTenantNone)
        {
            var tenantlessParams = methodParams.Skip(1).ToList();
            lines.Add("");
            lines.Add($"    /// <summary>Creates a <see cref=\"{SyncNaming.EscapeXml(messageName)}\"/> paired with global system mediation settings when no tenant applies.</summary>");
            if (isKeyed)
            {
                lines.Add("    /// <param name=\"idempotencyKey\">The idempotency key supplied for the command dispatch.</param>");
            }

            for (var index = 0; index < fields.Count; index++)
            {
                var doc = fields[index].Meaning.Length > 0 ? fields[index].Meaning : $"The {fields[index].Name} input.";
                var docParam = payloadParams[index].TrimStart('@');
                lines.Add($"    /// <param name=\"{SyncNaming.EscapeXml(docParam)}\">{SyncNaming.EscapeXml(doc)}</param>");
            }

            lines.Add("    /// <returns>The constructed command and global system mediation settings.</returns>");
            if (tenantlessParams.Count == 0)
            {
                lines.Add($"    public static ({messageName} Command, CommandMediationSettings Settings) ForSystem()");
            }
            else
            {
                lines.Add($"    public static ({messageName} Command, CommandMediationSettings Settings) ForSystem(");
                for (var index = 0; index < tenantlessParams.Count; index++)
                {
                    var suffix = index + 1 < tenantlessParams.Count ? "," : ")";
                    lines.Add($"        {tenantlessParams[index].Type} {tenantlessParams[index].Name}{suffix}");
                }
            }

            lines.Add("    {");
            if (isKeyed)
            {
                lines.Add("        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);");
                lines.Add("");
            }

            if (fields.Count == 0)
            {
                lines.Add($"        var command = new {messageName}();");
            }
            else if (useInitProperties)
            {
                lines.Add($"        var command = new {messageName}");
                lines.Add("        {");

                for (var index = 0; index < fields.Count; index++)
                {
                    lines.Add($"            {propertyNames[index]} = {payloadParams[index]},");
                }

                lines.Add("        };");
            }
            else if (fields.Count == 1)
            {
                lines.Add($"        var command = new {messageName}({payloadParams[0]});");
            }
            else
            {
                lines.Add($"        var command = new {messageName}(");
                for (var index = 0; index < fields.Count; index++)
                {
                    var suffix = index + 1 < fields.Count ? "," : ");";
                    lines.Add($"            {payloadParams[index]}{suffix}");
                }
            }

            lines.Add("        var settings = new CommandMediationSettings");
            lines.Add("        {");
            lines.Add("            Identity = ExecutionIdentity.System,");
            if (isKeyed)
            {
                lines.Add("            Items =");
                lines.Add("            {");
                lines.Add("                [nameof(SuppliedIdempotencyKey)] = new SuppliedIdempotencyKey(idempotencyKey),");
                lines.Add("            },");
            }

            lines.Add("        };");
            lines.Add("");
            lines.Add("        return (command, settings);");
            lines.Add("    }");
        }

        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), @namespace);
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

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>The Kernel namespace declaring one simple type name, stripping a trailing nullable marker before resolving, or null when the Kernel declares no such type.</summary>
    /// <param name="model">The built project model holding the Kernel sources.</param>
    /// <param name="typeName">The simple C# type name, optionally nullable.</param>
    /// <returns>The Kernel namespace of the type, or null.</returns>
    private static string? KernelTypeNamespaceOf(ProjectModel model, string typeName)
    {
        var baseType = typeName.Trim();

        if (baseType.EndsWith('?'))
        {
            baseType = baseType[..^1];
        }

        return baseType.Length > 0
            && PlatformTypeLocator.ResolveKernelTypeNamespace(model, baseType) is { Length: > 0 } kernelNamespace
                ? kernelNamespace
                : null;
    }

    /// <summary>Adds the Kernel namespace of every Kernel-hosted typed identifier in one dispatch field type to the usings, removing the module identifier-folder using the same field would otherwise carry.</summary>
    /// <param name="usings">The collected using namespaces to extend.</param>
    /// <param name="model">The built project model, or null when no model resolves Kernel types.</param>
    /// <param name="field">The dispatch field whose type tokens are resolved.</param>
    /// <param name="namespace">The C# namespace of the dispatch record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    private static void AddKernelFieldUsings(
        SortedSet<string> usings,
        ProjectModel? model,
        MessageField field,
        string @namespace,
        string targetNamespace,
        string? typedIdSegment,
        SyncTarget? typedIdTarget = null)
    {
        if (model is null)
        {
            return;
        }

        var segment = typedIdSegment is { Length: > 0 } ? typedIdSegment : "Domain";
        string? fallbackNamespace = null;
        string? contractsNamespace = null;
        var fallbackComputed = false;

        foreach (var token in field.CSharpType.Split(['<', '>', '[', ']', ' ', '.', '?', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            var baseType = token.EndsWith('?') ? token[..^1] : token;

            if (baseType.Length == 0 || !baseType.EndsWith("Id", StringComparison.Ordinal))
            {
                continue;
            }

            if (KernelTypeNamespaceOf(model, baseType) is not { Length: > 0 } kernelNamespace)
            {
                continue;
            }

            usings.Add(kernelNamespace);

            if (!fallbackComputed)
            {
                fallbackComputed = true;

                if (field.Identifies is { Length: > 0 } identifies
                    && (identifies.StartsWith("aggregate/", StringComparison.Ordinal)
                        || identifies.StartsWith("actor/", StringComparison.Ordinal)))
                {
                    var name = NameOfIdentifies(identifies);

                    if (name.Length > 0)
                    {
                        var module = ModuleOf(identifies);
                        var resolvedModuleNamespace = module.Length > 0
                            ? SyncNaming.ResolveModule(targetNamespace, module)
                            : ModuleNamespaceOf(@namespace);
                        var homeModule = module.Length > 0
                            ? module
                            : Naming.Kebab(ModuleNamespaceOf(@namespace).Split('.')[^1]);
                        fallbackNamespace = SyncPlan.TypedIdUsingNamespaceOf(model, typedIdTarget, homeModule, name, segment, resolvedModuleNamespace);
                        var ownerBase = resolvedModuleNamespace;

                        if (ownerBase.EndsWith(".Contracts", StringComparison.Ordinal))
                        {
                            ownerBase = ownerBase[..^".Contracts".Length];
                        }
                        else if (ownerBase.EndsWith(".Domain", StringComparison.Ordinal))
                        {
                            ownerBase = ownerBase[..^".Domain".Length];
                        }

                        contractsNamespace = ownerBase + ".Contracts";
                    }
                }
            }

            if (fallbackNamespace is { Length: > 0 })
            {
                usings.Remove(fallbackNamespace);
            }

            if (contractsNamespace is { Length: > 0 })
            {
                usings.Remove(contractsNamespace);
            }

            if (baseType.Length > 2 && baseType.EndsWith("Id", StringComparison.Ordinal))
            {
                var idStem = baseType[..^2];
                var suffix = "." + Naming.PluralPascal(Naming.Kebab(idStem)) + ".Identifiers";
                usings.RemoveWhere(candidate => candidate.EndsWith(suffix, StringComparison.Ordinal));
            }
        }
    }

    /// <summary>Formats a record field name as a safe camelCase C# parameter identifier.</summary>
    /// <param name="fieldName">The raw field name from the record.</param>
    /// <returns>The camelCase parameter identifier, prefixed if numeric or reserved.</returns>
    private static string DispatchParameterNameOf(string fieldName)
    {
        var camel = SyncNaming.Camel(fieldName);

        if (camel.Length == 0)
        {
            return "value";
        }

        if (char.IsDigit(camel[0]))
        {
            return "_" + camel;
        }

        return CSharpKeywords.Contains(camel) ? "@" + camel : camel;
    }

    /// <summary>The stable message contract name of one use case: its module and kebab-case name, such as lending.borrow-copy.</summary>
    /// <param name="useCaseId">The use case identifier.</param>
    /// <returns>The contract name.</returns>
    internal static string ContractNameOf(string useCaseId)
    {
        return Identifiers.TrySplit(useCaseId, out _, out var module, out var name) && module is { Length: > 0 } && name.Length > 0
            ? $"{module}.{name}"
            : useCaseId;
    }

    /// <summary>The lines of one generated sealed class: an explicit constructor holding one documented camelCase parameter per field and assigning every property, then one documented <c>{ get; init; }</c> property per field, followed by any extra members the caller states inside the class body.</summary>
    /// <param name="visibility">The accessibility of the generated class.</param>
    /// <param name="typeName">The generated type name.</param>
    /// <param name="summary">The class summary text.</param>
    /// <param name="traceMarks">The trace mark lines of the class.</param>
    /// <param name="fields">The typed fields the class carries, in record order.</param>
    /// <param name="baseTypes">The base types or interfaces of the class, or null.</param>
    /// <param name="typeAttributes">The attribute lines placed above the class, or null.</param>
    /// <param name="extraMembers">The extra member lines placed inside the class body after its properties, or null.</param>
    /// <returns>The class declaration lines.</returns>
    private static List<string> ClassLinesOf(
        string visibility,
        string typeName,
        string summary,
        IReadOnlyList<string> traceMarks,
        IReadOnlyList<MessageField> fields,
        IReadOnlyList<string>? baseTypes = null,
        IReadOnlyList<string>? typeAttributes = null,
        IReadOnlyList<string>? extraMembers = null)
    {
        var propertyNames = ParameterNamesOf(fields);
        var properties = new List<SyncNaming.DataClassProperty>(fields.Count);

        for (var index = 0; index < fields.Count; index++)
        {
            var meaning = PropertyMeaningOf(fields[index].Meaning, fields[index].Name, propertyNames[index]);
            properties.Add(new SyncNaming.DataClassProperty(
                propertyNames[index],
                ConstructorParameterNameOf(propertyNames[index]),
                fields[index].CSharpType,
                meaning));
        }

        var lines = new List<string>(SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            visibility,
            typeName,
            summary,
            traceMarks,
            properties,
            BaseTypes: baseTypes,
            TypeAttributes: typeAttributes)));

        if (extraMembers is { Count: > 0 })
        {
            lines.RemoveAt(lines.Count - 1);
            lines.Add("");
            lines.AddRange(extraMembers);
            lines.Add("}");
        }

        return lines;
    }

    /// <summary>The extra member lines of one generated message class: the computed idempotency key property when the command declares a key template, and the explicit acting-account Guid forwarder when one is stated.</summary>
    /// <param name="fields">The typed inputs of the message.</param>
    /// <param name="propertyNames">The rendered property name of each field, in field order.</param>
    /// <param name="idempotencyKeyTemplate">The idempotency key template the command declares, or null for none.</param>
    /// <param name="extraBodyMemberLines">The optional documented member lines emitted inside the class body, or null.</param>
    /// <returns>The extra member lines, in member order.</returns>
    private static List<string> ExtraMembersOf(
        IReadOnlyList<MessageField> fields,
        List<string> propertyNames,
        string? idempotencyKeyTemplate,
        IReadOnlyList<string>? extraBodyMemberLines)
    {
        var members = new List<string>();

        if (idempotencyKeyTemplate is not null)
        {
            AddIdempotencyKeyOf(members, idempotencyKeyTemplate, fields, propertyNames, "    ");
        }

        if (extraBodyMemberLines is not null)
        {
            if (members.Count > 0)
            {
                members.Add("");
            }

            foreach (var line in extraBodyMemberLines)
            {
                members.Add("    " + line);
            }
        }

        return members;
    }

    /// <summary>Assembles one generated file: the shared header, the trimmed usings its class body needs, and the class body in its namespace.</summary>
    /// <param name="classLines">The class declaration lines.</param>
    /// <param name="usingCandidates">The candidate using namespaces.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string FileOf(IReadOnlyList<string> classLines, IEnumerable<string> usingCandidates, string @namespace)
    {
        var usings = SyncNaming.TrimUsings(usingCandidates, string.Join('\n', classLines), @namespace);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>The camelCase constructor parameter name of one property name, escaped when it is a C# keyword and prefixed when it opens with a digit.</summary>
    /// <param name="propertyName">The PascalCase property name.</param>
    /// <returns>The constructor parameter name.</returns>
    private static string ConstructorParameterNameOf(string propertyName)
    {
        var parameterName = SyncNaming.Camel(propertyName);

        if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
        {
            parameterName = "_" + parameterName;
        }

        return SyncNaming.EscapeIdentifier(parameterName);
    }

    /// <summary>The field name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The field name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string Humanized(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>The property summary of one field: its stated meaning, or a fallback that never repeats the property name alone, so a real property such as <c>Summary</c> never reads as the placeholder summary the self-check refuses.</summary>
    /// <param name="meaning">The meaning the record states for the field.</param>
    /// <param name="fieldName">The field name as written.</param>
    /// <param name="propertyName">The rendered PascalCase property name.</param>
    /// <returns>The summary text for the property and its constructor parameter.</returns>
    private static string PropertyMeaningOf(string meaning, string fieldName, string propertyName)
    {
        var trimmed = meaning.Trim();

        if (trimmed.Length == 0)
        {
            var humanized = Humanized(fieldName);
            return humanized.Contains(' ') ? $"The {humanized}." : $"Gets the {humanized} value.";
        }

        return IsBareNameMeaning(trimmed, propertyName) || IsBareNameMeaning(trimmed, fieldName)
            ? $"Gets the {Humanized(fieldName)} value."
            : meaning;
    }

    /// <summary>Whether one meaning is nothing but the given name as a single word, with or without its closing period.</summary>
    /// <param name="meaning">The trimmed meaning text.</param>
    /// <param name="name">The candidate bare name.</param>
    /// <returns>True when the meaning is the bare name alone.</returns>
    private static bool IsBareNameMeaning(string meaning, string name)
    {
        if (name.Length == 0)
        {
            return false;
        }

        var bare = meaning.EndsWith('.') ? meaning[..^1].TrimEnd() : meaning;
        return bare.Length > 0 && !bare.Contains(' ') && string.Equals(bare, name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The typed identifier using namespace of one aggregate: the namespace the identifier actually resolves to, so a Contracts-published identifier never leaves a dead Domain identifier-folder using behind.</summary>
    /// <param name="model">The built project model, or null when no model resolves placement.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <param name="homeModule">The kebab-case module naming the aggregate.</param>
    /// <param name="name">The kebab-case aggregate name.</param>
    /// <param name="segment">The caller-stated namespace segment holding typed identifiers.</param>
    /// <param name="resolvedModuleNamespace">The resolved owning module namespace.</param>
    /// <param name="candidate">The using namespace the placement helper already resolved.</param>
    /// <param name="namespace">The C# namespace of the message being rendered.</param>
    /// <returns>The using namespace to emit.</returns>
    private static string TypedIdUsingFor(
        ProjectModel? model,
        SyncTarget? typedIdTarget,
        string homeModule,
        string name,
        string segment,
        string resolvedModuleNamespace,
        string candidate,
        string @namespace)
    {
        if (model is not null)
        {
            var effectiveTarget = typedIdTarget ?? SyncPlan.ResolveTypedIdTarget(model);

            if (effectiveTarget is not null)
            {
                var resolved = SyncPlan.TypedIdNamespaceOf(model, effectiveTarget, homeModule, name);

                if (candidate.Contains(".Domain.", StringComparison.Ordinal)
                    && (resolved.EndsWith(".Contracts", StringComparison.Ordinal)
                        || resolved.Contains(".Contracts.", StringComparison.Ordinal)))
                {
                    return resolved;
                }

                return candidate;
            }
        }

        if (string.Equals(segment, "Domain", StringComparison.Ordinal)
            && candidate.Contains(".Domain.", StringComparison.Ordinal)
            && @namespace.Contains(".Contracts.", StringComparison.Ordinal))
        {
            var ownerBase = resolvedModuleNamespace;

            if (ownerBase.EndsWith(".Contracts", StringComparison.Ordinal))
            {
                ownerBase = ownerBase[..^".Contracts".Length];
            }
            else if (ownerBase.EndsWith(".Domain", StringComparison.Ordinal))
            {
                ownerBase = ownerBase[..^".Domain".Length];
            }

            return $"{ownerBase}.Contracts.{SyncNaming.PluralPascal(name)}.Identifiers";
        }

        return candidate;
    }

    /// <summary>The summary heading of one use case: its stated title, or its identifier stem as spaced capitalized words when it states no title.</summary>
    /// <param name="title">The use case title the record states.</param>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <returns>The heading text, without a trailing full stop.</returns>
    private static string HeadingOf(string title, string useCaseId)
    {
        if (title.Length > 0)
        {
            return title;
        }

        var stemTitle = SyncNaming.Kebab(SyncNaming.UseCaseStem(useCaseId)).Replace('-', ' ');

        return stemTitle.Length > 0
            ? char.ToUpperInvariant(stemTitle[0]) + stemTitle[1..]
            : "The use case";
    }

    /// <summary>Adds the computed idempotency key property of a command that declares a key template: its summary and its selector over the declared inputs.</summary>
    /// <param name="lines">The output lines to append the property to.</param>
    /// <param name="keyTemplate">The idempotency key template the record declares.</param>
    /// <param name="fields">The typed inputs of the message.</param>
    /// <param name="parameterNames">The rendered property name of each field, in field order.</param>
    /// <param name="indent">The indentation of the property.</param>
    private static void AddIdempotencyKeyOf(
        List<string> lines,
        string keyTemplate,
        IReadOnlyList<MessageField> fields,
        List<string> parameterNames,
        string indent)
    {
        lines.Add($"{indent}/// <summary>The idempotency key the command declares.</summary>");
        lines.Add($"{indent}public string IdempotencyKey => {IdempotencyKeyExpressionOf(keyTemplate, fields, parameterNames)};");
    }

    /// <summary>The key expression of one idempotency key template: each placeholder naming a declared input reads that input, an unknown placeholder stays literal, and a single placeholder reads its input directly.</summary>
    /// <param name="keyTemplate">The idempotency key template as the record writes it.</param>
    /// <param name="fields">The typed inputs of the message.</param>
    /// <param name="parameterNames">The rendered property name of each field, in field order.</param>
    /// <returns>The key selector expression text.</returns>
    private static string IdempotencyKeyExpressionOf(string keyTemplate, IReadOnlyList<MessageField> fields, List<string> parameterNames)
    {
        var template = SyncNaming.EscapeLiteral(keyTemplate);
        var builder = new StringBuilder(template.Length);
        var names = new List<string>();
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                builder.Append(template[index..]);
                break;
            }

            var close = template.IndexOf('}', open + 1);

            if (close < 0)
            {
                builder.Append(template[index..]);
                break;
            }

            var placeholder = template[(open + 1)..close];
            var at = -1;

            for (var fieldIndex = 0; fieldIndex < fields.Count; fieldIndex++)
            {
                if (ScaffoldNaming.PropertyName(fields[fieldIndex].Name) == ScaffoldNaming.PropertyName(placeholder))
                {
                    at = fieldIndex;
                    break;
                }
            }

            builder.Append(template[index..open]);

            if (at < 0)
            {
                builder.Append("{{");
                builder.Append(placeholder);
                builder.Append("}}");
            }
            else
            {
                names.Add(parameterNames[at]);
                builder.Append('{');
                builder.Append(parameterNames[at]);
                builder.Append('}');
            }

            index = close + 1;
        }

        if (names.Count == 1 && builder.Length == names[0].Length + 2)
        {
            return $"{names[0]}.ToString()";
        }

        return $"$\"{builder}\"";
    }

    /// <summary>
    ///     Renders one command or query result as C#: a sealed class with an
    ///     explicit constructor holding one documented parameter per declared
    ///     output in record order and one documented <c>{ get; init; }</c>
    ///     property per output. An object output or a list of rows renders
    ///     as a top-level part class in its own Outputs file.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="summary">The result summary text.</param>
    /// <param name="resultName">The result type name, such as BorrowCopyCommandResult.</param>
    /// <param name="fields">The typed outputs the use case record declares, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced result, including its Application, UseCases, aggregate or Module, stem and Outputs folders, or its Contracts folders.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="visibility">The accessibility of the result class: public in Contracts, internal in Application.</param>
    /// <param name="recordStyle">The declared record style retained for compatibility; the result always renders as a sealed class with an explicit constructor.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResultDotnet(
        string useCaseId,
        string summary,
        string resultName,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string visibility = "public",
        string? recordStyle = null,
        string? typedIdSegment = null,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null)
    {
        _ = recordStyle;
        var classLines = ClassLinesOf(
            visibility,
            resultName,
            summary,
            [SyncNaming.ImplementsLine(useCaseId, "outputs")],
            fields);

        return FileOf(classLines, UsingsOf(fields, @namespace, targetNamespace, typedIdSegment, model, typedIdTarget), @namespace);
    }

    /// <summary>One top-level part record a message or result carries: its type name, its meaning, and its fields.</summary>
    /// <param name="TypeName">The part type name, such as ListLoansQueryResultLoanRow.</param>
    /// <param name="Meaning">The meaning the record states for the carrying field.</param>
    /// <param name="Fields">The fields of the part record.</param>
    private sealed record MessagePart(
        string TypeName,
        string Meaning,
        IReadOnlyList<MessageField> Fields);

    /// <summary>
    ///     Renders one top-level part class of a message as C#: its own file
    ///     in the Inputs folder, named for its type, with an explicit
    ///     constructor holding one documented parameter per declared field
    ///     of the part and one documented <c>{ get; init; }</c> property per
    ///     field.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="partTypeName">The part type name, such as BorrowCopyCommandAddress.</param>
    /// <param name="meaning">The meaning the record states for the carrying field.</param>
    /// <param name="fields">The typed fields of the part class, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced part class.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="visibility">The accessibility of the part class, matching its holding class.</param>
    /// <param name="recordStyle">The declared record style retained for compatibility; the part always renders as a sealed class with an explicit constructor.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderMessagePartDotnet(
        string useCaseId,
        string partTypeName,
        string meaning,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string visibility = "public",
        string? recordStyle = null,
        string? typedIdSegment = null,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null) =>
        RenderPartDotnet(useCaseId, partTypeName, meaning, fields, @namespace, targetNamespace, "inputs", visibility, recordStyle, typedIdSegment, model, typedIdTarget);

    /// <summary>
    ///     Renders one top-level part class of a result as C#: its own file in
    ///     the Outputs folder, named for its type, with an explicit
    ///     constructor holding one documented parameter per declared field
    ///     of the part and one documented <c>{ get; init; }</c> property per
    ///     field.
    /// </summary>
    /// <param name="useCaseId">The use case identifier, such as use-case/lending.borrow-copy.</param>
    /// <param name="partTypeName">The part type name, such as BorrowCopyCommandResultLoanRow.</param>
    /// <param name="meaning">The meaning the record states for the carrying field.</param>
    /// <param name="fields">The typed fields of the part class, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced part class.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="visibility">The accessibility of the part class, matching its holding class.</param>
    /// <param name="recordStyle">The declared record style retained for compatibility; the part always renders as a sealed class with an explicit constructor.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderResultPartDotnet(
        string useCaseId,
        string partTypeName,
        string meaning,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string visibility = "public",
        string? recordStyle = null,
        string? typedIdSegment = null,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null) =>
        RenderPartDotnet(useCaseId, partTypeName, meaning, fields, @namespace, targetNamespace, "outputs", visibility, recordStyle, typedIdSegment, model, typedIdTarget);

    /// <summary>Renders one top-level part class as C#: the header, the usings its direct fields need, and one sealed class with an explicit constructor and one documented init property per field.</summary>
    /// <param name="useCaseId">The use case identifier the part implements.</param>
    /// <param name="partTypeName">The part type name.</param>
    /// <param name="meaning">The meaning the record states for the carrying field.</param>
    /// <param name="fields">The typed fields of the part class, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced part class.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="facet">The facet the part mark carries: inputs or outputs.</param>
    /// <param name="visibility">The accessibility of the part class, matching its holding class.</param>
    /// <param name="recordStyle">The declared record style retained for compatibility; the part always renders as a sealed class with an explicit constructor.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string RenderPartDotnet(
        string useCaseId,
        string partTypeName,
        string meaning,
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string facet,
        string visibility,
        string? recordStyle,
        string? typedIdSegment,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null)
    {
        _ = recordStyle;
        var summary = meaning.Length > 0 && !IsBareNameMeaning(meaning.Trim(), partTypeName) ? meaning : $"The {Humanized(partTypeName)}.";
        var classLines = ClassLinesOf(
            visibility,
            partTypeName,
            summary,
            [SyncNaming.ImplementsLine(useCaseId, facet)],
            fields);

        return FileOf(classLines, UsingsOf(fields, @namespace, targetNamespace, typedIdSegment, model, typedIdTarget), @namespace);
    }

    /// <summary>Adds one generated file per top-level part record the fields carry, in traversal order, skipping a part a hand-written file already defines.</summary>
    /// <param name="useCaseId">The use case identifier the parts implement.</param>
    /// <param name="fields">The typed fields of the owner record.</param>
    /// <param name="ownerTypeName">The owner record name, for the summary fallback.</param>
    /// <param name="folder">The Inputs or Outputs folder holding the part files.</param>
    /// <param name="namespace">The C# namespace of the folder.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="isResult">Whether the parts belong to the result record, or to the message record.</param>
    /// <param name="visibility">The accessibility of the part records, matching their holding record.</param>
    /// <param name="recordStyle">The declared record style of the target, retained for compatibility and ignored by the sealed class shape.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="bypassSuppression">When true, render part files even when a hand-written file of the same name exists.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <param name="auditModel">Optional built project model recording one suppressed audit entry per hand-written part file that replaces its generated part.</param>
    /// <param name="auditModule">The owning module name in kebab-case, stated on the suppressed audit entry of each part.</param>
    private static void AddPartFiles(
        string useCaseId,
        IReadOnlyList<MessageField> fields,
        string ownerTypeName,
        string folder,
        string @namespace,
        string targetNamespace,
        bool isResult,
        string visibility,
        string? recordStyle,
        string typedIdSegment,
        List<SyncPlan.SyncedFile> files,
        bool bypassSuppression = false,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null,
        ProjectModel? auditModel = null,
        string? auditModule = null)
    {
        foreach (var part in PartsOf(fields, ownerTypeName))
        {
            var handFile = Path.Combine(folder, part.TypeName + ".cs");
            if (!bypassSuppression && File.Exists(handFile) && !SyncPlan.IsDeletedPath(handFile))
            {
                if (auditModel is not null && auditModule is not null)
                {
                    RecordAudit(
                        auditModel,
                        auditModule,
                        useCaseId,
                        Path.Combine(folder, part.TypeName + ".generated.cs"),
                        "suppressed",
                        handFile,
                        "file-name",
                        "A hand-written part file replaces the generated part.");
                }

                continue;
            }

            var content = isResult
                ? RenderResultPartDotnet(useCaseId, part.TypeName, part.Meaning, part.Fields, @namespace, targetNamespace, visibility, recordStyle, typedIdSegment, model, typedIdTarget)
                : RenderMessagePartDotnet(useCaseId, part.TypeName, part.Meaning, part.Fields, @namespace, targetNamespace, visibility, recordStyle, typedIdSegment, model, typedIdTarget);
            files.Add(new SyncPlan.SyncedFile(Path.Combine(folder, part.TypeName + ".generated.cs"), content));
        }
    }

    /// <summary>Every top-level part record the fields carry, in traversal order: one part per object or list row field, then the parts those parts carry.</summary>
    /// <param name="fields">The typed fields to read.</param>
    /// <param name="ownerName">The simple name of the record holding the fields, for the summary fallback.</param>
    /// <returns>The part records in traversal order.</returns>
    private static List<MessagePart> PartsOf(IReadOnlyList<MessageField> fields, string ownerName)
    {
        var parts = new List<MessagePart>();

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            var meaning = field.Meaning.Length > 0 && !IsBareNameMeaning(field.Meaning.Trim(), field.NestedTypeName) ? field.Meaning : $"{field.NestedTypeName} of {ownerName}.";
            parts.Add(new MessagePart(field.NestedTypeName, meaning, field.NestedFields));
            parts.AddRange(PartsOf(field.NestedFields, field.NestedTypeName));
        }

        return parts;
    }

    /// <summary>
    ///     Collects one generated message file and one generated result file per
    ///     command or query use case of the target module. A use case another module
    ///     reaches, one the target declares public, or one a contracts placement
    ///     target declares is public and sits in the Contracts folder the placement
    ///     check expects: under <c>Contracts/{Aggregates}/{Stem}/Inputs/</c> and
    ///     <c>Contracts/{Aggregates}/{Stem}/Outputs/</c> when an aggregate holds the
    ///     use case, and under <c>Contracts/Module/{Stem}/Inputs/</c> and
    ///     <c>Contracts/Module/{Stem}/Outputs/</c> when none does. Every other use
    ///     case is internal and sits in the matching Application folder the scaffold
    ///     resolves. A hand-written file of the message or result name in the same
    ///     folder suppresses that generated file; the other file still renders. A
    ///     generated file from an earlier sync never suppresses a render. A command
    ///     that declares
    ///     <c>outputs: none</c> renders an empty result with no aggregate identity
    ///     fallback, and each rendered or suppressed message, result, part, and command
    ///     dispatch records one audit entry when the active build carries an audit sink;
    ///     suppression bypass renders through a hand-written suppressor for diff and adoption.
    ///     The dispatch factory of a public command renders in the producer Contracts
    ///     folder beside the command even when a hand-written message suppresses the
    ///     generated message, and a dispatch path another renderer already planned is
    ///     never duplicated. A use case whose <c>access.identityInput</c> names a verified-claim input renders
    ///     its message with the acting-account marker of its kind.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated use-case-messages sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
        var typedIdSegment = SyncPlan.TypedIdSegmentOf(SyncPlan.TypedIdsPlacementOf(model, target));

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
            var messageName = MessageNameOf(stem, kind);
            var resultName = ResultNameOf(stem, kind);
            var (segment, aggregateName) = AggregateFolderOf(model, record);
            var isPublic = IsPublic(record);
            var visibility = isPublic ? "public" : "internal";
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var homeNamespace = isPublic
                ? segment is null
                    ? $"{moduleNamespace}.Contracts.Module.{stem}"
                    : $"{moduleNamespace}.Contracts.{segment}.{stem}"
                : segment is null
                    ? $"{moduleNamespace}.Application.UseCases.Module.{stem}"
                    : $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";
            var inputsNamespace = homeNamespace + ".Inputs";
            var outputsNamespace = homeNamespace + ".Outputs";
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsRoot = SyncPlan.ResolveContractsFolder(moduleFolder);
            var homeFolder = isPublic
                ? segment is null
                    ? Path.Combine(contractsRoot, "Module", stem)
                    : Path.Combine(contractsRoot, segment, stem)
                : segment is null
                    ? Path.Combine(moduleFolder, "Application", "UseCases", "Module", stem)
                    : Path.Combine(moduleFolder, "Application", "UseCases", segment, stem);
            var inputsFolder = Path.Combine(homeFolder, "Inputs");
            var outputsFolder = Path.Combine(homeFolder, "Outputs");
            var applicationRoot = Path.Combine(moduleFolder, "Application");
            var moduleContractsRoot = Path.Combine(moduleFolder, "Contracts");

            var inputFields = InputFieldsOf(record, messageName);
            var bypassSuppression = SyncPlan.CurrentOptions.BypassSuppression;
            var messagePath = Path.Combine(inputsFolder, messageName + ".generated.cs");
            var existingHandFile = HandWrittenTypeFileOf(inputsFolder, messageName + ".cs", applicationRoot, contractsRoot, moduleContractsRoot);
            var idempotencyKeyTemplate = IdempotencyKeyTemplateOf(record);
            var omittedProperties = existingHandFile is not null
                ? OmittedPropertiesOnHandWrittenMessage(existingHandFile, messageName, inputFields, idempotencyKeyTemplate)
                : [];

            if (omittedProperties.Count > 0)
            {
                RecordAudit(
                    model,
                    module,
                    record.Id,
                    messagePath,
                    "shape-refused",
                    existingHandFile,
                    "shape-gate",
                    $"Hand-written '{messageName}' declares {string.Join(", ", omittedProperties)} omitted by generated inputs.");
            }
            else
            {
                var messageSuppressor = bypassSuppression ? null : existingHandFile;

                if (messageSuppressor is null)
                {
                    var actingAccountClaimInput = ActingAccountClaimInputOf(record, inputFields);
                    files.Add(new SyncPlan.SyncedFile(
                        messagePath,
                        RenderMessageDotnet(
                            record.Id,
                            record.Title,
                            kind,
                            messageName,
                            resultName,
                            inputFields,
                            inputsNamespace,
                            outputsNamespace,
                            target.Namespace,
                            visibility,
                            null,
                            idempotencyKeyTemplate,
                            typedIdSegment,
                            actingAccountMarker: actingAccountClaimInput is null ? null : ActingAccountInterfaceNameOf("IActingAccount", kind),
                            actingAccountClaimInput: actingAccountClaimInput,
                            model: model,
                            typedIdTarget: target)));
                    RecordAudit(model, module, record.Id, messagePath, "generated", null, "file-name");

                    AddPartFiles(record.Id, inputFields, messageName, inputsFolder, inputsNamespace, target.Namespace, isResult: false, visibility, null, typedIdSegment, files, bypassSuppression, model, target, auditModel: model, auditModule: module);
                }
                else
                {
                    RecordAudit(
                        model,
                        module,
                        record.Id,
                        messagePath,
                        "suppressed",
                        messageSuppressor,
                        "file-name",
                        "A hand-written message file replaces the generated message.");
                }

                // The cross-module dispatch factory belongs to the producer Contracts
                // project beside the public command, so it renders even when a
                // hand-written message file suppresses the generated message, and
                // never into a consuming module folder. A dispatch file another
                // renderer already planned for the same path is not duplicated.
                if (kind == "command" && isPublic)
                {
                    var handDispatchPath = Path.Combine(inputsFolder, messageName + "Dispatch.cs");
                    var dispatchPath = Path.Combine(inputsFolder, messageName + "Dispatch.generated.cs");

                    if (!bypassSuppression && File.Exists(handDispatchPath) && !SyncPlan.IsDeletedPath(handDispatchPath))
                    {
                        RecordAudit(
                            model,
                            module,
                            record.Id,
                            dispatchPath,
                            "suppressed",
                            handDispatchPath,
                            "file-name",
                            "A hand-written dispatch file replaces the generated dispatch.");
                    }
                    else if (!files.Any(file => string.Equals(file.AbsolutePath, dispatchPath, StringComparison.OrdinalIgnoreCase)))
                    {
                        var (tenantIdType, tenantIdNamespace) = TenantIdSpecOf(model, target, inputFields, typedIdSegment);
                        files.Add(new SyncPlan.SyncedFile(
                            dispatchPath,
                            RenderDispatchDotnet(
                                messageName,
                                inputFields,
                                inputsNamespace,
                                target.Namespace,
                                null,
                                IsKeyedIdempotency(record),
                                typedIdSegment,
                                tenantIdType,
                                tenantIdNamespace,
                                model,
                                IsTenantNone(record),
                                typedIdTarget: target,
                                useCaseId: record.Id)));
                        RecordAudit(model, module, record.Id, dispatchPath, "generated", null, "file-name");
                    }
                }
            }

            var declaredFields = DeclaredResultFieldsOf(record, kind, resultName);
            List<MessageField> resultFields = DeclaresOutputsNone(record)
                ? []
                : declaredFields.Count > 0 || kind != "command" || aggregateName is null
                    ? declaredFields
                    : ResultFieldsOf(record, kind, resultName, aggregateName);

            var resultPath = Path.Combine(outputsFolder, resultName + ".generated.cs");
            var existingResultFile = HandWrittenTypeFileOf(outputsFolder, resultName + ".cs", applicationRoot, contractsRoot, moduleContractsRoot);
            var resultRefusalReason = existingResultFile is not null
                ? ResultShapeRefusalReason(existingResultFile, resultName, resultFields)
                : null;

            if (resultRefusalReason is not null)
            {
                RecordAudit(
                    model,
                    module,
                    record.Id,
                    resultPath,
                    "shape-refused",
                    existingResultFile,
                    "shape-gate",
                    resultRefusalReason);
            }
            else
            {
                var resultSuppressor = bypassSuppression ? null : existingResultFile;

                if (resultSuppressor is null)
                {
                    files.Add(new SyncPlan.SyncedFile(
                        resultPath,
                        RenderResultDotnet(
                            record.Id,
                            ResultSummaryOf(model, record, kind, declaredFields),
                            resultName,
                            resultFields,
                            outputsNamespace,
                            target.Namespace,
                            visibility,
                            null,
                            typedIdSegment,
                            model,
                            typedIdTarget: target)));
                    RecordAudit(model, module, record.Id, resultPath, "generated", null, "file-name");

                    AddPartFiles(record.Id, resultFields, resultName, outputsFolder, outputsNamespace, target.Namespace, isResult: true, visibility, null, typedIdSegment, files, bypassSuppression, model, target, auditModel: model, auditModule: module);
                }
                else
                {
                    RecordAudit(
                        model,
                        module,
                        record.Id,
                        resultPath,
                        "suppressed",
                        resultSuppressor,
                        "file-name",
                        "A hand-written result file replaces the generated result.");
                }
            }
        }
    }

    /// <summary>Whether the active <c>use-case-messages</c> sync target emits a generated message file for the given use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="useCase">The command or query use-case record.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="messageName">The message type name, such as <c>BorrowCopyCommand</c>.</param>
    /// <returns>True when a <c>use-case-messages</c> target is configured and does not find a suppressing hand-written file; otherwise false.</returns>
    internal static bool WillEmitMessage(ProjectModel model, Record useCase, string module, string messageName)
    {
        var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet");

        if (messagesTarget is null
            || !Identifiers.TrySplit(useCase.Id, out _, out _, out var useCaseName)
            || useCaseName.Length == 0)
        {
            return false;
        }

        var stem = Naming.Pascal(useCaseName);
        var (segment, _) = AggregateFolderOf(model, useCase);
        var isPublic = IsPublic(useCase);
        var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, messagesTarget, module);
        var contractsRoot = SyncPlan.ResolveContractsFolder(moduleFolder);
        var homeFolder = isPublic
            ? segment is null
                ? Path.Combine(contractsRoot, "Module", stem)
                : Path.Combine(contractsRoot, segment, stem)
            : segment is null
                ? Path.Combine(moduleFolder, "Application", "UseCases", "Module", stem)
                : Path.Combine(moduleFolder, "Application", "UseCases", segment, stem);
        var inputsFolder = Path.Combine(homeFolder, "Inputs");
        var applicationRoot = Path.Combine(moduleFolder, "Application");
        var moduleContractsRoot = Path.Combine(moduleFolder, "Contracts");

        return !HasHandWrittenTypeFile(inputsFolder, messageName + ".cs", applicationRoot, contractsRoot, moduleContractsRoot);
    }

    /// <summary>Whether one use case renders public in Contracts: true when its via names a consuming module (<c>module/...</c>), otherwise false for a module-private use case.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when the use case is public.</returns>
    private static bool IsPublic(Record record) => IsCrossModule(record);

    /// <summary>The marker interface name for one kind from the configured name: a name already ending in Command or Query names its own kind and swaps the suffix for the other kind, and any other name reads as a prefix that takes the kind suffix.</summary>
    /// <param name="configured">The configured acting account interface name or prefix.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The marker interface name, or null when the configured name is blank.</returns>
    internal static string? ActingAccountInterfaceNameOf(string? configured, string kind)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        var name = configured.Trim();

        if (name.EndsWith("Command", StringComparison.Ordinal) && name.Length > "Command".Length)
        {
            return kind == "command" ? name : name[..^"Command".Length] + "Query";
        }

        if (name.EndsWith("Query", StringComparison.Ordinal) && name.Length > "Query".Length)
        {
            return kind == "query" ? name : name[..^"Query".Length] + "Command";
        }

        return name + (kind == "command" ? "Command" : "Query");
    }

    /// <summary>Whether one use case record explicitly declares no outputs: the literal <c>none</c> or an empty outputs array, either of which renders an empty result with no aggregate identity fallback.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when the record declares <c>outputs: none</c> or an empty outputs array.</returns>
    internal static bool DeclaresOutputsNone(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs))
        {
            return false;
        }

        return outputs.ValueKind == JsonValueKind.String
            && outputs.GetString() == "none"
            || outputs.ValueKind == JsonValueKind.Array
            && outputs.GetArrayLength() == 0;
    }

    /// <summary>Records one audit entry for a use-case-messages file when the active build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The use case identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">One of generated, suppressed, shape-refused, or unconfigured.</param>
    /// <param name="absoluteSuppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression or refusal trigger.</param>
    /// <param name="reason">Optional detail explaining the status.</param>
    private static void RecordAudit(
        ProjectModel model,
        string module,
        string recordId,
        string absoluteTargetPath,
        string status,
        string? absoluteSuppressorPath,
        string trigger,
        string? reason = null)
    {
        if (SyncPlan.CurrentOptions.AuditSink is null)
        {
            return;
        }

        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            "use-case-messages",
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

    /// <summary>Whether a command record declares keyed idempotency (<c>mode: key</c>).</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when the command declares keyed idempotency.</returns>
    private static bool IsKeyedIdempotency(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
        && idempotency.ValueKind == JsonValueKind.Object
        && idempotency.TryGetProperty(RecordFields.Mode, out var mode)
        && mode.ValueKind == JsonValueKind.String
        && mode.GetString() == "key";

    /// <summary>The verified-claim input a use case record names in <c>access.identityInput</c> when that input renders as a message field: the caller identity of a self-scoped use case. Null when the record declares no identity input, names no rendered input, or names an input whose origin is not <c>verified-claim</c>.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="inputFields">The rendered input fields of the record.</param>
    /// <returns>The identity input field name, or null.</returns>
    private static string? ActingAccountClaimInputOf(Record record, IReadOnlyList<MessageField> inputFields)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Access, out var access)
            || access.ValueKind != JsonValueKind.Object
            || !access.TryGetProperty(RecordFields.IdentityInput, out var identityInput)
            || identityInput.ValueKind != JsonValueKind.String
            || identityInput.GetString() is not { Length: > 0 } claimInput)
        {
            return null;
        }

        if (!inputFields.Any(field => string.Equals(field.Name, claimInput, StringComparison.Ordinal)))
        {
            return null;
        }

        return record.Objects(RecordFields.Inputs).Any(input =>
            string.Equals(TextOf(input, RecordFields.Name), claimInput, StringComparison.Ordinal)
            && string.Equals(TextOf(input, RecordFields.Origin), "verified-claim", StringComparison.Ordinal))
            ? claimInput
            : null;
    }

    /// <summary>Whether a command record explicitly declares <c>access.tenant: none</c>.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when <c>access.tenant</c> is <c>none</c>.</returns>
    private static bool IsTenantNone(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Access, out var access)
        && access.ValueKind == JsonValueKind.Object
        && access.TryGetProperty("tenant", out var tenant)
        && tenant.ValueKind == JsonValueKind.String
        && tenant.GetString() == "none";

    /// <summary>Resolves the tenant identifier parameter type and optional Contracts namespace for a generated command dispatch factory.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="fields">The command input fields.</param>
    /// <param name="typedIdSegment">The resolved typed-ID namespace segment (<c>Contracts</c> or <c>Domain</c>).</param>
    /// <returns>The C# type name (<c>TenantId</c> or <c>Guid</c>) and the optional using namespace for <c>TenantId</c>.</returns>
    private static (string TypeName, string? Namespace) TenantIdSpecOf(
        ProjectModel model,
        SyncTarget target,
        IReadOnlyList<MessageField> fields,
        string typedIdSegment)
    {
        if (typedIdSegment != "Contracts")
        {
            return ("Guid", null);
        }

        foreach (var field in fields)
        {
            if (SyncNaming.TrySplitAggregateIdentifies(field.Identifies, out var fieldModule, out var fieldAggregate)
                && fieldAggregate == "tenant"
                && fieldModule is { Length: > 0 })
            {
                return ("TenantId", KernelTypeNamespaceOf(model, "TenantId") ?? SyncPlan.TypedIdNamespaceOf(model, target, fieldModule, "tenant"));
            }
        }

        var tenantAggregate = model.Records
            .Where(candidate => candidate.Type == RecordTypes.Aggregate && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal)
            .FirstOrDefault(candidate =>
                Identifiers.TrySplit(candidate.Id, out _, out _, out var aggName) && aggName == "tenant");

        if (tenantAggregate is not null
            && Identifiers.TrySplit(tenantAggregate.Id, out _, out var home, out _))
        {
            var ownerModule = home is { Length: > 0 } ? home : tenantAggregate.Module;

            if (ownerModule is { Length: > 0 })
            {
                return ("TenantId", KernelTypeNamespaceOf(model, "TenantId") ?? SyncPlan.TypedIdNamespaceOf(model, target, ownerModule, "tenant"));
            }
        }

        return ("Guid", null);
    }

    /// <summary>Whether a use case is reached from another module: its via names a module, as the placement check derives a public use case.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>True when a via entry names a module.</returns>
    private static bool IsCrossModule(Record record) =>
        record.Ids(RecordFields.Via).Any(id =>
            Identifiers.TrySplit(id, out var prefix, out _, out _) && prefix == RecordTypes.Module);

    /// <summary>Whether a non-generated hand-written message or result file already exists in its target folder or anywhere under the module's <c>Application/</c> or <c>Contracts</c> roots.</summary>
    /// <param name="targetFolder">The primary output folder for the generated file.</param>
    /// <param name="fileName">The exact non-generated file name, such as <c>BorrowCopyCommand.cs</c>.</param>
    /// <param name="searchRoots">The module's <c>Application/</c> and <c>Contracts</c> directories to scan.</param>
    /// <returns>True when a matching hand-written file exists.</returns>
    private static bool HasHandWrittenTypeFile(string targetFolder, string fileName, params string[] searchRoots) =>
        HandWrittenTypeFileOf(targetFolder, fileName, searchRoots) is not null;

    /// <summary>The first matching non-generated hand-written message or result file in its target folder or anywhere under the given module roots, or null when none exists.</summary>
    /// <param name="targetFolder">The primary output folder for the generated file.</param>
    /// <param name="fileName">The exact non-generated file name, such as <c>BorrowCopyCommand.cs</c>.</param>
    /// <param name="searchRoots">The module's <c>Application/</c> and <c>Contracts</c> directories to scan.</param>
    /// <returns>The absolute hand-written file path, or null.</returns>
    private static string? HandWrittenTypeFileOf(string targetFolder, string fileName, params string[] searchRoots)
    {
        var inFolder = Path.Combine(targetFolder, fileName);

        if (File.Exists(inFolder) && !SyncPlan.IsDeletedPath(inFolder))
        {
            return inFolder;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in searchRoots)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                continue;
            }

            var fullRoot = Path.GetFullPath(root);

            if (!seen.Add(fullRoot))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.EnumerateFiles(fullRoot, "*.cs", SearchOption.AllDirectories))
                {
                    var relative = Path.GetRelativePath(fullRoot, file);
                    var segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

                    if (segments.Any(segment => segment is "bin" or "obj"))
                    {
                        continue;
                    }

                    if (string.Equals(Path.GetFileName(file), fileName, StringComparison.OrdinalIgnoreCase)
                        && !SyncPlan.IsDeletedPath(file))
                    {
                        return file;
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable directories.
            }
        }

        return null;
    }

    /// <summary>
    ///     Returns the public constructor parameters or settable properties that a non-partial
    ///     hand-written message file declares and that the generated message omits (for example,
    ///     <c>origin: derived</c> fields), preventing adoption from dropping required message members.
    /// </summary>
    /// <param name="handFile">The existing hand-written message file.</param>
    /// <param name="typeName">The expected message type name.</param>
    /// <param name="inputFields">The generated input fields.</param>
    /// <param name="idempotencyKeyTemplate">Optional idempotency key template adding <c>IdempotencyKey</c>.</param>
    /// <returns>The omitted property names in ordinal order, or empty when none are omitted or the file is a non-positional partial companion.</returns>
    private static List<string> OmittedPropertiesOnHandWrittenMessage(
        string handFile,
        string typeName,
        IReadOnlyList<MessageField> inputFields,
        string? idempotencyKeyTemplate)
    {
        string text;

        try
        {
            text = File.ReadAllText(handFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var root = CSharpSyntaxTree.ParseText(text, path: handFile).GetRoot();
        var declarations = root.DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .Where(type => string.Equals(type.Identifier.ValueText, typeName, StringComparison.Ordinal))
            .ToList();

        if (declarations.Count == 0)
        {
            return [];
        }

        var hasNonCompanion = declarations.Any(declaration =>
            !declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
            || declaration is RecordDeclarationSyntax { ParameterList.Parameters.Count: > 0 });

        if (!hasNonCompanion)
        {
            return [];
        }

        var expected = new HashSet<string>(ParameterNamesOf(inputFields), StringComparer.OrdinalIgnoreCase);

        if (idempotencyKeyTemplate is not null)
        {
            expected.Add("IdempotencyKey");
        }

        var omitted = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var declaration in declarations)
        {
            if (declaration is RecordDeclarationSyntax { ParameterList: { } parameters })
            {
                foreach (var parameter in parameters.Parameters)
                {
                    if (!parameter.Identifier.IsMissing && !expected.Contains(parameter.Identifier.ValueText))
                    {
                        omitted.Add(parameter.Identifier.ValueText);
                    }
                }
            }

            foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
            {
                if (property.ExplicitInterfaceSpecifier is not null
                    || property.Identifier.IsMissing
                    || property.ExpressionBody is not null
                    || !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                    || property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                {
                    continue;
                }

                var hasSetOrInit = property.AccessorList is { Accessors: var accessors }
                    && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration));

                if (hasSetOrInit && !expected.Contains(property.Identifier.ValueText))
                {
                    omitted.Add(property.Identifier.ValueText);
                }
            }
        }

        return [.. omitted];
    }

    /// <summary>
    ///     Returns a shape-gate refusal reason when a non-partial hand-written result file diverges
    ///     from the generated result shape (a constructor-less shape, omitted public properties,
    ///     or custom nested DTO property types), or null when adoption is safe or the file is a companion.
    /// </summary>
    /// <param name="handFile">The existing hand-written result file.</param>
    /// <param name="resultName">The expected result type name.</param>
    /// <param name="resultFields">The generated result fields.</param>
    /// <returns>The shape-refusal reason, or null.</returns>
    private static string? ResultShapeRefusalReason(
        string handFile,
        string resultName,
        List<MessageField> resultFields)
    {
        string text;

        try
        {
            text = File.ReadAllText(handFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var root = CSharpSyntaxTree.ParseText(text, path: handFile).GetRoot();
        var declarations = root.DescendantNodes()
            .OfType<TypeDeclarationSyntax>()
            .Where(type => string.Equals(type.Identifier.ValueText, resultName, StringComparison.Ordinal))
            .ToList();

        if (declarations.Count == 0)
        {
            return null;
        }

        var hasNonCompanion = declarations.Any(declaration =>
            !declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
            || declaration is RecordDeclarationSyntax { ParameterList.Parameters.Count: > 0 });

        if (!hasNonCompanion)
        {
            return null;
        }

        var hasInitProps = declarations
            .SelectMany(declaration => declaration.Members.OfType<PropertyDeclarationSyntax>())
            .Any(property => property.ExplicitInterfaceSpecifier is null
                && !property.Identifier.IsMissing
                && property.ExpressionBody is null
                && property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                && !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword))
                && property.AccessorList is { Accessors: var accessors }
                && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration)));

        var hasPositionalCtor = declarations.Any(declaration =>
            declaration is RecordDeclarationSyntax { ParameterList.Parameters.Count: > 0 }
            || declaration.Members.OfType<ConstructorDeclarationSyntax>().Any());

        if (resultFields.Count > 0 && hasInitProps && !hasPositionalCtor)
        {
            return $"Hand-written '{resultName}' uses init properties without a constructor while the generated result uses a constructor with init properties.";
        }

        var expectedNames = ParameterNamesOf(resultFields);
        var expectedSet = new HashSet<string>(expectedNames, StringComparer.OrdinalIgnoreCase);
        var actualProperties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var omitted = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var declaration in declarations)
        {
            if (declaration is RecordDeclarationSyntax { ParameterList: { } parameters })
            {
                foreach (var parameter in parameters.Parameters)
                {
                    if (parameter.Identifier.IsMissing)
                    {
                        continue;
                    }

                    var paramName = parameter.Identifier.ValueText;
                    actualProperties[paramName] = parameter.Type?.ToString() ?? "";

                    if (!expectedSet.Contains(paramName))
                    {
                        omitted.Add(paramName);
                    }
                }
            }

            foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
            {
                if (property.ExplicitInterfaceSpecifier is not null
                    || property.Identifier.IsMissing
                    || property.ExpressionBody is not null
                    || !property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                    || property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)))
                {
                    continue;
                }

                var hasSetOrInit = property.AccessorList is { Accessors: var accessors }
                    && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitAccessorDeclaration) || accessor.IsKind(SyntaxKind.SetAccessorDeclaration));

                if (!hasSetOrInit)
                {
                    continue;
                }

                var propName = property.Identifier.ValueText;
                actualProperties[propName] = property.Type.ToString();

                if (!expectedSet.Contains(propName))
                {
                    omitted.Add(propName);
                }
            }
        }

        if (omitted.Count > 0)
        {
            return $"Hand-written '{resultName}' declares {string.Join(", ", omitted)} omitted by generated outputs.";
        }

        for (var index = 0; index < resultFields.Count; index++)
        {
            var expectedField = resultFields[index];
            var expectedProp = expectedNames[index];

            if (!actualProperties.TryGetValue(expectedProp, out var actualType) || actualType.Length == 0)
            {
                continue;
            }

            if (!TypesMatchSimpleShape(actualType, expectedField.CSharpType))
            {
                return $"Hand-written '{resultName}' declares type '{actualType}' for '{expectedProp}' differing from '{expectedField.CSharpType}'.";
            }
        }

        return null;
    }

    /// <summary>Compares an on-disk C# type annotation with a generated field type by simple name and generic argument simple name.</summary>
    /// <param name="actualType">The declared type text on disk.</param>
    /// <param name="expectedType">The generated field type text.</param>
    /// <returns>True when both types share the same simple outer and generic-argument names.</returns>
    private static bool TypesMatchSimpleShape(string actualType, string expectedType)
    {
        static string NormalizeSimple(string raw)
        {
            var trimmed = raw.Trim().TrimEnd('?');

            if (trimmed.StartsWith("global::", StringComparison.Ordinal))
            {
                trimmed = trimmed["global::".Length..];
            }

            var genericAt = trimmed.IndexOf('<');

            if (genericAt >= 0 && trimmed.EndsWith('>'))
            {
                var outer = trimmed[..genericAt];
                var dot = outer.LastIndexOf('.');
                var simpleOuter = dot >= 0 ? outer[(dot + 1)..] : outer;
                var inner = NormalizeSimple(trimmed[(genericAt + 1)..^1]);
                return $"{simpleOuter}<{inner}>";
            }

            var lastDot = trimmed.LastIndexOf('.');
            return lastDot >= 0 ? trimmed[(lastDot + 1)..] : trimmed;
        }

        return string.Equals(NormalizeSimple(actualType), NormalizeSimple(expectedType), StringComparison.Ordinal);
    }

    /// <summary>The idempotency key template one command record declares, or null when it declares none in key mode.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The key template, or null.</returns>
    private static string? IdempotencyKeyTemplateOf(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            || idempotency.ValueKind != JsonValueKind.Object
            || !idempotency.TryGetProperty(RecordFields.Mode, out var mode)
            || mode.ValueKind != JsonValueKind.String
            || mode.GetString() != "key"
            || !idempotency.TryGetProperty(RecordFields.Key, out var key)
            || key.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return key.GetString() is { Length: > 0 } template ? template : null;
    }

    /// <summary>The aggregate plural folder segment and the aggregate name holding one use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The plural segment and the kebab-case aggregate name, both null when no aggregate holds the use case.</returns>
    private static (string? Segment, string? AggregateName) AggregateFolderOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? (Naming.PluralPascal(holder), holder)
                : (null, null);
    }

    /// <summary>Splits an optionally namespace-qualified type name, adding its namespace to <paramref name="usings"/> when present.</summary>
    /// <param name="qualified">The simple or namespace-qualified type name, or null.</param>
    /// <param name="usings">The target using set.</param>
    /// <returns>The simple type name, or null.</returns>
    private static string? SplitQualifiedType(string? qualified, SortedSet<string> usings)
    {
        if (string.IsNullOrWhiteSpace(qualified))
        {
            return null;
        }

        var trimmed = qualified.Trim();
        var dot = trimmed.LastIndexOf('.');
        if (dot <= 0)
        {
            return trimmed;
        }

        usings.Add(trimmed[..dot]);
        return trimmed[(dot + 1)..];
    }

    /// <summary>Builds the optional documented explicit interface Guid forwarding member for an acting-account message.</summary>
    /// <param name="actingAccountMarker">The acting-account marker interface name, or null.</param>
    /// <param name="actingAccountClaimInput">The claim input name, or null.</param>
    /// <param name="actingAccountGuidMember">The optional explicit interface member (<c>[Namespace.]Interface.Property</c>).</param>
    /// <param name="fields">The message fields.</param>
    /// <param name="parameterNames">The rendered property names.</param>
    /// <param name="usings">The target using set.</param>
    /// <returns>The documented rendered member lines, or null.</returns>
    private static IReadOnlyList<string>? ActingAccountGuidMemberLinesOf(
        string? actingAccountMarker,
        string? actingAccountClaimInput,
        string? actingAccountGuidMember,
        IReadOnlyList<MessageField> fields,
        List<string> parameterNames,
        SortedSet<string> usings)
    {
        if (string.IsNullOrWhiteSpace(actingAccountMarker)
            || string.IsNullOrWhiteSpace(actingAccountClaimInput)
            || string.IsNullOrWhiteSpace(actingAccountGuidMember))
        {
            return null;
        }

        var fieldIndex = -1;
        for (var index = 0; index < fields.Count; index++)
        {
            if (string.Equals(fields[index].Name, actingAccountClaimInput.Trim(), StringComparison.Ordinal))
            {
                fieldIndex = index;
                break;
            }
        }

        if (fieldIndex < 0)
        {
            return null;
        }

        var trimmed = actingAccountGuidMember.Trim();
        var lastDot = trimmed.LastIndexOf('.');
        if (lastDot <= 0 || lastDot == trimmed.Length - 1)
        {
            return null;
        }

        var memberName = trimmed[(lastDot + 1)..];
        var ifaceQualified = trimmed[..lastDot];
        var ifaceSimple = SplitQualifiedType(ifaceQualified, usings);
        if (string.IsNullOrWhiteSpace(ifaceSimple))
        {
            return null;
        }

        usings.Add("System");
        var propName = parameterNames[fieldIndex];
        var csharpType = fields[fieldIndex].CSharpType.TrimEnd('?');
        var expr = string.Equals(csharpType, "Guid", StringComparison.Ordinal)
            ? propName
            : $"{propName}.Value";

        var meaning = fields[fieldIndex].Meaning;
        var summary = meaning.Length > 0 && !IsBareNameMeaning(meaning.Trim(), memberName)
            ? (meaning.EndsWith('.') ? meaning : meaning + ".")
            : meaning.Length > 0
                ? $"Gets the {Humanized(fields[fieldIndex].Name)} value."
                : "The acting account identifier as a Guid.";

        return
        [
            $"/// <summary>{SyncNaming.EscapeXml(summary)}</summary>",
            $"Guid {ifaceSimple}.{memberName} => {expr};",
        ];
    }

    /// <summary>The rendered property name of every field, in field order, de-duplicated among siblings.</summary>
    /// <param name="fields">The fields of one record.</param>
    /// <returns>The parameter names in field order.</returns>
    private static List<string> ParameterNamesOf(IReadOnlyList<MessageField> fields)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>(fields.Count);

        foreach (var field in fields)
        {
            names.Add(SyncNaming.UniqueName(ScaffoldNaming.PropertyName(field.Name), taken));
        }

        return names;
    }

    /// <summary>The typed inputs of one use case record, in record order: every declared input except a derived server-only input, which the server mints instead of the caller.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="messageName">The message type name prefixing the part records of its inputs.</param>
    /// <returns>The typed inputs, with fields that state no name left out.</returns>
    internal static List<MessageField> InputFieldsOf(Record record, string messageName)
    {
        var nodes = record.Objects(RecordFields.Inputs)
            .Where(node => SyncPlan.IsTopLevelFieldName(TextOf(node, RecordFields.Name))
                && TextOf(node, RecordFields.Origin) != "derived");

        return FieldsOf(nodes, messageName, FieldContext.Input);
    }

    /// <summary>The typed outputs of one use case record, in record order: the fields of its outputs declaration, or for a command that declares none under an aggregate the identity of that aggregate, as the scaffold result states it.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="resultName">The result type name prefixing the part records of its outputs.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case holding the use case, or null for a module-level use case.</param>
    /// <returns>The typed outputs, with fields that state no name left out.</returns>
    internal static List<MessageField> ResultFieldsOf(Record record, string kind, string resultName, string? aggregateName)
    {
        var fields = DeclaredResultFieldsOf(record, kind, resultName);

        if (fields.Count > 0 || kind != "command" || aggregateName is null)
        {
            return fields;
        }

        var aggregateType = Naming.Pascal(aggregateName);

        return
        [
            new MessageField(
                Naming.Kebab(aggregateType) + "Id",
                $"The identity of the {aggregateName}.",
                aggregateType + "Id",
                "aggregate/" + aggregateName),
        ];
    }

    /// <summary>The declared typed outputs of one use case record, before the aggregate identity fallback of an empty command result applies.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="resultName">The result type name prefixing the part records of its outputs.</param>
    /// <returns>The typed declared outputs, in record order.</returns>
    private static List<MessageField> DeclaredResultFieldsOf(Record record, string kind, string resultName) =>
        FieldsOf(
            kind == "command" ? CommandOutputNodes(record) : QueryOutputNodes(record),
            resultName,
            FieldContext.Output);

    /// <summary>The output field nodes of a command record: the entries of its outputs array, in record order.</summary>
    /// <param name="record">The command record.</param>
    /// <returns>The output field nodes, or none when the record declares no outputs array.</returns>
    private static List<JsonElement> CommandOutputNodes(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            || outputs.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return outputs.EnumerateArray()
            .Where(entry => entry.ValueKind == JsonValueKind.Object
                && SyncPlan.IsTopLevelFieldName(TextOf(entry, RecordFields.Name)))
            .ToList();
    }

    /// <summary>The output field nodes of a query record: the fields of every group its outputs include declaration states, in declaration order.</summary>
    /// <param name="record">The query record.</param>
    /// <returns>The output field nodes, or none when the record declares no include groups.</returns>
    private static List<JsonElement> QueryOutputNodes(Record record)
    {
        var nodes = new List<JsonElement>();

        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            && outputs.ValueKind == JsonValueKind.Object
            && outputs.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            foreach (var group in include.EnumerateObject())
            {
                if (group.Value.ValueKind == JsonValueKind.Object
                    && group.Value.TryGetProperty(RecordFields.Fields, out var listed)
                    && listed.ValueKind == JsonValueKind.Array)
                {
                    nodes.AddRange(listed.EnumerateArray().Where(entry =>
                        entry.ValueKind == JsonValueKind.Object
                        && SyncPlan.IsTopLevelFieldName(TextOf(entry, RecordFields.Name))));
                }
            }
        }

        return nodes;
    }

    /// <summary>The result summary of one use case: the success meaning its results state, or its title with a full stop; a command that declares outputs always carries its title.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <param name="fields">The rendered result fields, decided before the aggregate identity fallback counts as a declared output.</param>
    /// <returns>The result summary text.</returns>
    private static string ResultSummaryOf(ProjectModel model, Record record, string kind, List<MessageField> fields)
    {
        var title = HeadingOf(record.Title, record.Id);

        if (kind == "command" && fields.Count > 0)
        {
            return title.EndsWith('.') ? title : title + ".";
        }

        if (SuccessMeaningOf(model, record) is { Length: > 0 } meaning)
        {
            return meaning;
        }

        return title.EndsWith('.') ? title : title + ".";
    }

    /// <summary>The success result meaning, or null when no success result states one.</summary>
    /// <param name="model">The built project model holding the result records.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The first success meaning, or null.</returns>
    private static string? SuccessMeaningOf(ProjectModel model, Record record)
    {
        foreach (var entry in record.Objects(RecordFields.Results))
        {
            if (TextOf(entry, RecordFields.Outcome) == "success" && TextOf(entry, RecordFields.Meaning) is { Length: > 0 } meaning)
            {
                return meaning;
            }

            if (TextOf(entry, RecordFields.Id) is { Length: > 0 } id
                && model.ById.TryGetValue(id, out var result)
                && TextOf(result.Raw, RecordFields.Outcome) == "success"
                && TextOf(result.Raw, RecordFields.Meaning) is { Length: > 0 } held)
            {
                return held;
            }
        }

        return null;
    }

    /// <summary>The typed fields of the field nodes, qualified by the record holding them: a scalar field as the scaffold types it, an object field as its top-level part record under the holding record name, and a list of rows as a list of its top-level part row record.</summary>
    /// <param name="nodes">The field nodes as written, in record order.</param>
    /// <param name="ownerTypeName">The type name the part records of these fields are named under, such as the message type name.</param>
    /// <param name="context">Whether the fields are inputs, outputs, or row leaves.</param>
    /// <returns>The typed fields, in record order, with fields that state no name left out.</returns>
    private static List<MessageField> FieldsOf(IEnumerable<JsonElement> nodes, string ownerTypeName, FieldContext context)
    {
        var fields = new List<MessageField>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in nodes)
        {
            if (!SyncPlan.IsTopLevelFieldName(TextOf(node, RecordFields.Name)))
            {
                continue;
            }

            fields.Add(FieldOf(node, ownerTypeName, taken, context));
        }

        return fields;
    }

    /// <summary>One typed field of an input, output or row leaf node: the part record named from the field when the node carries rows or a group, else the scalar type of the node in its context.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="ownerTypeName">The type name the part record of this field is named under.</param>
    /// <param name="taken">The part record names already taken among the sibling fields.</param>
    /// <param name="context">Whether the field is an input, an output, or a row leaf.</param>
    /// <returns>The typed field.</returns>
    private static MessageField FieldOf(JsonElement node, string ownerTypeName, HashSet<string> taken, FieldContext context)
    {
        var name = TextOf(node, RecordFields.Name);
        var type = TextOf(node, RecordFields.Type);
        var meaning = TextOf(node, RecordFields.Meaning);
        var required = RequiredOf(node, context);
        var from = TextOf(node, RecordFields.From) is { Length: > 0 } declaredFrom ? declaredFrom : null;

        if (type == "object")
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + ScaffoldNaming.PropertyName(name), taken);
            var children = FieldsOf(RowFieldsOf(node) ?? [], nestedName, FieldContext.Leaf);
            var body = nestedName;

            return new MessageField(
                name,
                meaning,
                required ? body : body + "?",
                null,
                children,
                nestedName,
                from);
        }

        if (type == "list"
            && ItemNodeOf(node) is { } item
            && RowFieldsOf(item) is { } rows)
        {
            var nestedName = SyncNaming.UniqueName(ownerTypeName + RowNameOf(name), taken);
            var children = FieldsOf(rows, nestedName, FieldContext.Leaf);

            return new MessageField(
                name,
                meaning,
                ScaffoldNaming.FieldType("list", required, nestedName),
                null,
                children,
                nestedName,
                from);
        }

        var opaque = IsHeldOpaque(node);

        return new MessageField(name, meaning, ScalarTypeOf(node, context, required), opaque ? null : IdentifiesOf(node), From: from);
    }

    /// <summary>Whether a field node states <c>held: opaque</c>, keeping its identifier as a raw <see cref="Guid" /> without cross-module typed identifier references.</summary>
    /// <param name="node">The field node as written.</param>
    /// <returns>True when the field declares <c>held: opaque</c>.</returns>
    private static bool IsHeldOpaque(JsonElement node) =>
        string.Equals(TextOf(node, "held"), "opaque", StringComparison.Ordinal);

    /// <summary>Whether a field node is required in its context: an input only when it marks required, an output or a leaf unless it marks itself optional.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="context">Whether the field is an input, an output, or a row leaf.</param>
    /// <returns>True when the field is required in its context.</returns>
    private static bool RequiredOf(JsonElement node, FieldContext context)
    {
        bool? stated = node.TryGetProperty(RecordFields.Required, out var flag)
            && flag.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? flag.ValueKind == JsonValueKind.True
                : null;

        return context == FieldContext.Input ? stated == true : stated ?? true;
    }

    /// <summary>The C# type of a scalar or scalar-list field node in its context, mapped as the scaffold maps it: nullable when optional, non-nullable when required, and identities as typed identifiers.</summary>
    /// <param name="node">The field node as written.</param>
    /// <param name="context">Whether the field is an input, an output, or a row leaf.</param>
    /// <param name="required">Whether the field is required in its context.</param>
    /// <returns>The C# type text.</returns>
    private static string ScalarTypeOf(JsonElement node, FieldContext context, bool required)
    {
        _ = context;
        var type = TextOf(node, RecordFields.Type);

        if (type == "list")
        {
            var scalarType = ItemNodeOf(node) is { } item && TextOf(item, RecordFields.Type) is { Length: > 0 } itemType
                ? ScaffoldNaming.FieldType(itemType, true)
                : "string";

            return ScaffoldNaming.FieldType("list", required, scalarType);
        }

        if (type == "id")
        {
            var id = IsHeldOpaque(node)
                ? "Guid"
                : ScaffoldNaming.IdType(TextOf(node, RecordFields.Identifies) is { Length: > 0 } identifies ? identifies : null);

            return required ? id : id + "?";
        }

        return ScaffoldNaming.FieldType(type, required);
    }

    /// <summary>The row part name of a list field, such as LoanRow for loans, with the Row suffix stated once.</summary>
    /// <param name="fieldName">The list field name as written.</param>
    /// <returns>The row record name.</returns>
    private static string RowNameOf(string fieldName) =>
        SyncNaming.AppendSuffixOnce(ScaffoldNaming.PropertyName(ScaffoldNaming.Singular(fieldName)), "Row");

    /// <summary>The identifies value behind the type of one field node: its own, or for a list the one its item names.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The identifies value, or null when the field identifies nothing.</returns>
    private static string? IdentifiesOf(JsonElement field)
    {
        if (TextOf(field, RecordFields.Identifies) is { Length: > 0 } identifies)
        {
            return identifies;
        }

        if (TextOf(field, RecordFields.Type) == "list"
            && ItemNodeOf(field) is { } item)
        {
            return IdentifiesOf(item);
        }

        return null;
    }

    /// <summary>The item node of a list field, or null when the field states none.</summary>
    /// <param name="field">The field node as written.</param>
    /// <returns>The item node, or null.</returns>
    private static JsonElement? ItemNodeOf(JsonElement field) =>
        field.ValueKind == JsonValueKind.Object
        && field.TryGetProperty(RecordFields.Items, out var items)
        && items.ValueKind == JsonValueKind.Object
            ? items
            : null;

    /// <summary>The row fields a list item node or an object node states, or null when it states no fields array.</summary>
    /// <param name="node">The list item node or object node as written.</param>
    /// <returns>The row field nodes in record order, or null.</returns>
    private static List<JsonElement>? RowFieldsOf(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object
            || !node.TryGetProperty(RecordFields.Fields, out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return fields.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList();
    }

    /// <summary>Reads one string member of a JSON object, or an empty string when it is missing or not a string.</summary>
    /// <param name="node">The JSON object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or an empty string.</returns>
    private static string TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Whether a rendered field type writes the given simple type name.</summary>
    /// <param name="typeText">The rendered C# type text.</param>
    /// <param name="simpleName">The simple type name to find.</param>
    /// <returns>True when the type text holds the name as one word.</returns>
    private static bool HoldsType(string typeText, string simpleName)
    {
        foreach (var part in typeText.Split(['<', '>', '[', ']', ' ', '.', '?'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == simpleName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The using namespaces one message or result needs, in sorted order: the framework types its fields write, the Kernel money value, and the identifier folder of each typed identifier it carries, resolved in the module its identifies value names and the Contracts or Domain segment its placement states.</summary>
    /// <param name="fields">The typed fields the message or result declares.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="targetNamespace">The sync target namespace pattern, resolving identifier folders.</param>
    /// <param name="typedIdSegment">The namespace segment holding typed identifiers, Contracts or Domain; null renders Domain.</param>
    /// <param name="model">Optional built project model resolving Kernel-hosted typed identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static SortedSet<string> UsingsOf(
        IReadOnlyList<MessageField> fields,
        string @namespace,
        string targetNamespace,
        string? typedIdSegment = null,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null)
    {
        var moduleNamespace = ModuleNamespaceOf(@namespace);
        var root = moduleNamespace.Split('.')[0];
        var segment = typedIdSegment is { Length: > 0 } ? typedIdSegment : "Domain";
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in fields)
        {
            if (HoldsType(field.CSharpType, "Guid")
                || HoldsType(field.CSharpType, "DateTimeOffset")
                || HoldsType(field.CSharpType, "DateOnly")
                || HoldsType(field.CSharpType, "TimeSpan"))
            {
                usings.Add("System");
            }

            if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
            {
                usings.Add("System.Collections.Generic");
            }

            if (HoldsType(field.CSharpType, "Money"))
            {
                usings.Add(root + ".Kernel.Values");
            }

            if (field.Identifies is { Length: > 0 } identifies
                && (identifies.StartsWith("aggregate/", StringComparison.Ordinal)
                    || identifies.StartsWith("actor/", StringComparison.Ordinal)))
            {
                var name = NameOfIdentifies(identifies);
                var idType = ScaffoldNaming.IdType(identifies);

                if (name.Length > 0 && HoldsType(field.CSharpType, idType))
                {
                    if (model is not null
                        && PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
                    {
                        usings.Add(kernelNamespace);
                    }
                    else
                    {
                        var module = ModuleOf(identifies);
                        var resolvedModuleNamespace = module.Length > 0
                            ? SyncNaming.ResolveModule(targetNamespace, module)
                            : moduleNamespace;
                        var homeModule = module.Length > 0
                            ? module
                            : Naming.Kebab(moduleNamespace.Split('.')[^1]);
                        var candidate = SyncPlan.TypedIdUsingNamespaceOf(model, typedIdTarget, homeModule, name, segment, resolvedModuleNamespace);
                        usings.Add(TypedIdUsingFor(model, typedIdTarget, homeModule, name, segment, resolvedModuleNamespace, candidate, @namespace));
                    }
                }
            }
        }

        return usings;
    }

    /// <summary>The module namespace above one message namespace: the namespace without its Application or Contracts segments.</summary>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <returns>The module namespace, or the namespace itself when it carries no Application or Contracts segment.</returns>
    private static string ModuleNamespaceOf(string @namespace)
    {
        var at = @namespace.IndexOf(".Application", StringComparison.Ordinal);

        if (at > 0)
        {
            return @namespace[..at];
        }

        at = @namespace.IndexOf(".Contracts.", StringComparison.Ordinal);

        return at > 0 ? @namespace[..at] : @namespace;
    }

    /// <summary>The name segment of an identifies value, without its entry fragment and its module segment.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/lending.copy or aggregate/lending.loan#line-item.</param>
    /// <returns>The name in kebab-case, or an empty string when it names none.</returns>
    private static string NameOfIdentifies(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var fragment = tail.IndexOf('#');

        if (fragment >= 0)
        {
            tail = tail[..fragment];
        }

        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>The module segment of an identifies value: its home in aggregate/&lt;module&gt;.&lt;name&gt;, or an empty string when it names none.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/spending.expense.</param>
    /// <returns>The module name in kebab-case, or an empty string when it names none.</returns>
    private static string ModuleOf(string identifies)
    {
        var slash = identifies.LastIndexOf('/');
        var tail = slash >= 0 ? identifies[(slash + 1)..] : identifies;
        var dot = tail.IndexOf('.');

        return dot > 0 ? tail[..dot] : "";
    }
}

/// <summary>The use-case message part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated use-case command, query, and result message files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectUseCaseMessages(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        UseCaseMessagesRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
