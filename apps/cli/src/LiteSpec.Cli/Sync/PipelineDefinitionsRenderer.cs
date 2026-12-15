using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the pipeline definitions the use case records declare: per use case one
///     generated file per declared concern holding its authorization, audit, tenancy,
///     idempotency or hold definition class, each built from the record's access, audit,
///     idempotency and consistency facts so a record update regenerates the declarations
///     instead of leaving the scaffold-once copies stale. The file lands in the Definitions folder of the use
///     case Application folder the scaffold renders, under
///     <c>Application/UseCases/{Aggregates}/{Stem}/</c> when the use case belongs to an
///     aggregate and under <c>Application/UseCases/Module/{Stem}/</c> when it is
///     module-level. A hand-written definition class in a non-generated file of
///     the use case folder or its Definitions folder suppresses the generated class
///     of the same concern, so the two never duplicate one type.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class PipelineDefinitionsRenderer
{
    /// <summary>
    ///     Collects one generated definitions file per declared concern of a use case that declares a pipeline
    ///     position: a command or query record, under
    ///     <c>Application/UseCases/{Aggregates}/{Stem}/Definitions/</c> when an aggregate
    ///     holds the use case and under
    ///     <c>Application/UseCases/Module/{Stem}/Definitions/</c> when none does.
    ///     A concern whose definition class a non-generated C# file in the use case
    ///     folder or its Definitions folder already defines is left to that hand-written
    ///     file: no generated file renders for that concern, and when every declared
    ///     concern is hand-written, or the record declares none, no file is collected. A
    ///     generated file from an earlier sync never suppresses a concern, so it never
    ///     blocks the next render.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated pipeline-definitions sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    public static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files)
    {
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

            var declared = DeclaredConcerns(record, kind);

            if (declared.Count == 0)
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var message = stem + (kind == "command" ? "Command" : "Query");
            var segment = AggregateSegmentOf(model, record);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = segment is null
                ? $"{moduleNamespace}.Application.UseCases.Module.{stem}"
                : $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var folder = segment is null
                ? Path.Combine(moduleFolder, "Application", "UseCases", "Module", stem, "Definitions")
                : Path.Combine(moduleFolder, "Application", "UseCases", segment, stem, "Definitions");
            var handWritten = HandWrittenConcerns(message, folder);

            foreach (var concern in declared)
            {
                if (handWritten.Contains(concern))
                {
                    continue;
                }

                if (RenderConcernDotnet(record, message, concern, appNamespace + ".Definitions", appNamespace + ".Inputs") is { } content)
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(folder, message + concern + "Definition.generated.cs"),
                        content));
                }
            }
        }
    }

    /// <summary>
    ///     Renders one use case's pipeline definitions as C#: the header, the inputs
    ///     using, and one sealed definition class per position the record declares, in
    ///     authorization, audit, tenancy and idempotency order.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name, such as SubmitExpenseCommand.</param>
    /// <param name="definitionsNamespace">The C# namespace of the synced file.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(Record useCase, string message, string definitionsNamespace, string inputsNamespace) =>
        RenderDotnet(useCase, message, definitionsNamespace, inputsNamespace, new HashSet<string>(StringComparer.Ordinal));

    /// <summary>
    ///     Renders one use case's pipeline definitions as C#, omitting each concern
    ///     whose definition class a hand-written file already defines: the header, the
    ///     inputs using, and one sealed definition class per remaining declared
    ///     position, in authorization, audit, tenancy and idempotency order.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name, such as SubmitExpenseCommand.</param>
    /// <param name="definitionsNamespace">The C# namespace of the synced file.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <param name="handWrittenConcerns">The concerns whose definition class a hand-written file already defines.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(Record useCase, string message, string definitionsNamespace, string inputsNamespace, IReadOnlySet<string> handWrittenConcerns)
    {
        var blocks = new List<List<string>>();

        foreach (var (concern, render) in new (string Concern, Func<List<string>?> Render)[]
        {
            ("Authorization", () => AuthorizationBlock(useCase, message)),
            ("Audit", () => AuditBlock(useCase, message)),
            ("Tenancy", () => TenancyBlock(useCase, message)),
            ("Idempotency", () => IdempotencyBlock(useCase, message)),
            ("Hold", () => HoldBlock(useCase, message)),
        })
        {
            if (handWrittenConcerns.Contains(concern))
            {
                continue;
            }

            if (render() is { } lines)
            {
                blocks.Add(lines);
            }
        }

        var all = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
            $"using {inputsNamespace};",
            "",
            $"namespace {definitionsNamespace};",
        };

        foreach (var block in blocks)
        {
            all.Add("");
            all.AddRange(block);
        }

        return string.Join('\n', all) + "\n";
    }

    /// <summary>
    ///     Renders one pipeline definition file as C#: the header, the inputs using,
    ///     and the sealed definition class of one declared concern, or null when the
    ///     record states no such concern. The hold concern renders the hold definition
    ///     of a command that declares cross-aggregate guards.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name, such as SubmitExpenseCommand.</param>
    /// <param name="concern">The pipeline concern: Authorization, Audit, Tenancy, Idempotency or Hold.</param>
    /// <param name="definitionsNamespace">The C# namespace of the synced file.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <returns>The file text with LF line endings, or null when the record declares no such concern.</returns>
    public static string? RenderConcernDotnet(Record useCase, string message, string concern, string definitionsNamespace, string inputsNamespace)
    {
        var block = concern switch
        {
            "Authorization" => AuthorizationBlock(useCase, message),
            "Audit" => AuditBlock(useCase, message),
            "Tenancy" => TenancyBlock(useCase, message),
            "Idempotency" => IdempotencyBlock(useCase, message),
            "Hold" => HoldBlock(useCase, message),
            _ => null,
        };

        if (block is null)
        {
            return null;
        }

        var usings = new SortedSet<string>(StringComparer.Ordinal) { inputsNamespace };

        if (concern == "Hold")
        {
            usings.Add("System");
        }

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated />",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {definitionsNamespace};");
        lines.Add("");
        lines.AddRange(block);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders the hold definition from the consistency guards of a command, or null when the record declares no guard.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? HoldBlock(Record useCase, string message)
    {
        if (useCase.Field(RecordFields.Kind) != "command")
        {
            return null;
        }

        var guards = GuardsOf(useCase);

        if (guards.Count == 0)
        {
            return null;
        }

        var names = guards.Select(guard => Naming.Kebab(NameOfGuard(guard)));
        var key = string.Join("+", names);
        var lines = DefinitionDocs($"Declares an exclusive hold over {string.Join(", ", names)} for {useCase.Title}.", useCase.Id);
        lines.Add($"internal sealed class {message}HoldDefinition : IHoldDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the hold the pipeline takes for the message.</summary>");
        lines.Add($"    public HoldSpecification Hold => HoldSpecification.Exclusive(key: \"{SyncNaming.EscapeLiteral(key)}\", patience: TimeSpan.FromSeconds(30));");
        lines.Add("}");

        return lines;
    }

    /// <summary>The aggregate identifiers a use case record declares in its consistency guards.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The guarded aggregate identifiers, or none when the record guards nothing.</returns>
    private static List<string> GuardsOf(Record useCase)
    {
        if (ObjectOf(useCase.Raw, RecordFields.Consistency) is not { } consistency
            || !consistency.TryGetProperty(RecordFields.Guards, out var guards))
        {
            return [];
        }

        if (guards.ValueKind == JsonValueKind.String && guards.GetString() is { Length: > 0 } single)
        {
            return [single];
        }

        if (guards.ValueKind == JsonValueKind.Array)
        {
            return guards.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!)
                .Where(name => name.Length > 0)
                .ToList();
        }

        return [];
    }

    /// <summary>The aggregate name segment of one guard identifier, without its type or module segments.</summary>
    /// <param name="guard">The guard identifier, such as aggregate/spending.period.</param>
    /// <returns>The aggregate name in kebab-case, or an empty string when it names none.</returns>
    private static string NameOfGuard(string guard)
    {
        var slash = guard.LastIndexOf('/');
        var tail = slash >= 0 ? guard[(slash + 1)..] : guard;
        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>The folder segment holding the use case: its aggregate plural, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The aggregate plural segment, or null when no aggregate holds the use case.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>The pipeline concerns the record declares, in pipeline order.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: command or query.</param>
    /// <returns>The declared concern names; none when the record declares no pipeline position.</returns>
    private static List<string> DeclaredConcerns(Record record, string kind)
    {
        var concerns = new List<string>();
        var access = ObjectOf(record.Raw, RecordFields.Access);

        if (TextOf(access, RecordFields.Grant) is not null)
        {
            concerns.Add("Authorization");
        }

        if (record.Has(RecordFields.Audit))
        {
            concerns.Add("Audit");
        }

        if (TextOf(access, RecordFields.Tenant) is not null)
        {
            concerns.Add("Tenancy");
        }

        if (kind == "command" && TextOf(ObjectOf(record.Raw, RecordFields.Idempotency), RecordFields.Mode) is not null)
        {
            concerns.Add("Idempotency");
        }

        if (kind == "command" && GuardsOf(record).Count > 0)
        {
            concerns.Add("Hold");
        }

        return concerns;
    }

    /// <summary>The pipeline concern names a definition class carries, in pipeline order.</summary>
    private static readonly string[] Concerns = ["Authorization", "Audit", "Tenancy", "Idempotency", "Hold"];

    /// <summary>The concerns whose definition class a hand-written file already defines for the message.</summary>
    /// <param name="message">The message type name, such as SubmitExpenseCommand.</param>
    /// <param name="definitionsFolder">The Definitions folder of the use case Application folder.</param>
    /// <returns>The suppressed concern names; a generated file never suppresses a concern.</returns>
    private static HashSet<string> HandWrittenConcerns(string message, string definitionsFolder)
    {
        var suppressed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var folder in new[] { Path.GetDirectoryName(definitionsFolder), definitionsFolder })
        {
            if (folder is null || !Directory.Exists(folder))
            {
                continue;
            }

            foreach (var file in Directory.GetFiles(folder, "*.cs"))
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

                foreach (var concern in Concerns)
                {
                    if (text.Contains("class " + message + concern + "Definition", StringComparison.Ordinal))
                    {
                        suppressed.Add(concern);
                    }
                }
            }
        }

        return suppressed;
    }

    /// <summary>Renders the authorization definition from the access grant, or null when the record states none.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? AuthorizationBlock(Record useCase, string message)
    {
        var access = ObjectOf(useCase.Raw, RecordFields.Access);
        var grant = TextOf(access, RecordFields.Grant);

        if (grant is null)
        {
            return null;
        }

        var declaration = AuthorizationOf(grant);

        var lines = DefinitionDocs($"Authorizes {useCase.Title} from the {grant} grant.", useCase.Id);
        lines.Add($"internal sealed class {message}AuthorizationDefinition : IAuthorizationDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the authorization the guard evaluates for the message.</summary>");

        if (TextOf(access, RecordFields.RecentSignInWindow) is { Length: > 0 } window)
        {
            lines.Add($"    // Requires RecentSignIn window \"{SyncNaming.EscapeLiteral(window)}\"; bind via MessagePolicy.RecentSignIn in Platform AccessPolicies.");
        }

        lines.Add($"    public AuthorizationDeclaration Authorization => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>The authorization declaration for one access grant.</summary>
    /// <param name="grant">The access grant as written.</param>
    /// <returns>The declaration expression.</returns>
    private static string AuthorizationOf(string grant) => grant switch
    {
        "anonymous" => "AuthorizationDeclaration.Exempt(\"Anonymous callers reach this use case.\")",
        "system" => "AuthorizationDeclaration.Authorized(AccessPolicies.System)",
        "signed-in" => "AuthorizationDeclaration.Authorized(AccessPolicies.SignedIn)",
        _ when grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
            $"AuthorizationDeclaration.Authorized(AccessPolicies.Self(\"{SyncNaming.EscapeLiteral(grant["self(permission/".Length..^1])}\"))",
        _ when grant.StartsWith("permission/", StringComparison.Ordinal) =>
            $"AuthorizationDeclaration.Authorized(AccessPolicies.Permission(\"{SyncNaming.EscapeLiteral(grant["permission/".Length..])}\"))",
        _ => $"AuthorizationDeclaration.Exempt(\"The {SyncNaming.EscapeLiteral(grant)} grant reaches this use case.\")",
    };

    /// <summary>Renders the audit definition from the audit record, or null when the record states no audit.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? AuditBlock(Record useCase, string message)
    {
        if (!useCase.Has(RecordFields.Audit))
        {
            return null;
        }

        var audit = ObjectOf(useCase.Raw, RecordFields.Audit);
        string declaration;
        string summary;

        if (AuditExemptOf(audit, out var reason))
        {
            declaration = $"AuditDeclaration.Exempt(\"{SyncNaming.EscapeLiteral(reason)}\")";
            summary = $"Declares {useCase.Title} exempt from auditing.";
        }
        else
        {
            declaration = $"AuditDeclaration.Audited(\"{SyncNaming.EscapeLiteral(useCase.Id)}\")";
            summary = TextOf(audit, "category") is { Length: > 0 } category
                ? $"Audits {useCase.Title} under {category}."
                : $"Audits {useCase.Title}.";

            if (AuditTargetsOf(audit) is { Count: > 0 } targets)
            {
                var projector = targets.Count == 1
                    ? $"static command => command.{Naming.Pascal(targets[0])}.ToString()"
                    : $"static command => $\"{string.Join(":", targets.Select(target => $"{{command.{Naming.Pascal(target)}}}"))}\"";
                declaration += $".WithTargetFrom<{message}>({projector})";
            }
        }

        var lines = DefinitionDocs(summary, useCase.Id);
        lines.Add($"internal sealed class {message}AuditDefinition : IAuditDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the audit the pipeline records for the message.</summary>");
        lines.Add($"    public AuditDeclaration Audit => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>Whether the audit record exempts the use case: an exemptBecause, or level none.</summary>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <param name="reason">The exemption reason the record states, or none when it states level none without one.</param>
    /// <returns>True when the record exempts audit.</returns>
    private static bool AuditExemptOf(JsonElement? audit, out string reason)
    {
        reason = "none";

        if (audit is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (TextOf(audit, RecordFields.ExemptBecause) is { Length: > 0 } because)
        {
            reason = because;
            return true;
        }

        if (element.TryGetProperty(RecordFields.ExemptBecause, out _))
        {
            return true;
        }

        return element.TryGetProperty(RecordFields.Level, out var level)
            && level.ValueKind == JsonValueKind.String
            && level.GetString() == "none";
    }

    /// <summary>The audit target inputs, or null when the target comes from outputs or is absent.</summary>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <returns>The target input names, or null.</returns>
    private static List<string>? AuditTargetsOf(JsonElement? audit)
    {
        if (audit is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("target", out var target))
        {
            return null;
        }

        if (target.ValueKind == JsonValueKind.String && target.GetString() is { Length: > 0 } single)
        {
            return [single];
        }

        if (target.ValueKind == JsonValueKind.Array)
        {
            var inputs = target.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 })
                .Select(entry => entry.GetString()!)
                .ToList();

            return inputs.Count > 0 ? inputs : null;
        }

        return null;
    }

    /// <summary>Renders the tenancy definition from the access tenant reach, or null when the record states none.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? TenancyBlock(Record useCase, string message)
    {
        var access = ObjectOf(useCase.Raw, RecordFields.Access);
        var tenant = TextOf(access, RecordFields.Tenant);

        if (tenant is null)
        {
            return null;
        }

        var reason = TextOf(access, RecordFields.TenantReason);
        var declaration = tenant switch
        {
            "cross" => reason is { Length: > 0 }
                ? $"TenancyDeclaration.CrossTenant(\"{SyncNaming.EscapeLiteral(reason)}\")"
                : "TenancyDeclaration.CrossTenant(\"The record declares cross-tenant reach.\")",
            "none" => reason is { Length: > 0 }
                ? $"TenancyDeclaration.None(\"{SyncNaming.EscapeLiteral(reason)}\")"
                : "TenancyDeclaration.None(\"The record declares no tenant.\")",
            "public" => reason is { Length: > 0 }
                ? $"TenancyDeclaration.None(\"{SyncNaming.EscapeLiteral(reason)}\")"
                : "TenancyDeclaration.None(\"public request carries no tenant\")",
            _ => "TenancyDeclaration.Required()",
        };
        var summary = reason is { Length: > 0 }
            ? $"Declares the {tenant} tenant reach: {reason}."
            : $"Declares the {tenant} tenant reach for the message.";
        var lines = DefinitionDocs(summary, useCase.Id);
        lines.Add($"internal sealed class {message}TenancyDefinition : ITenancyDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the tenancy the guard enforces for the message.</summary>");
        lines.Add($"    public TenancyDeclaration Tenancy => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>Renders the idempotency definition from the idempotency record of a command, or null when it states none.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? IdempotencyBlock(Record useCase, string message)
    {
        if (useCase.Field(RecordFields.Kind) != "command")
        {
            return null;
        }

        var idempotency = ObjectOf(useCase.Raw, RecordFields.Idempotency);
        var mode = TextOf(idempotency, RecordFields.Mode);

        if (mode is null)
        {
            return null;
        }

        var reason = TextOf(idempotency, "reason") ?? TextOf(idempotency, "recognizedBy");
        string declaration = mode switch
        {
            "key" => $"IdempotencyDeclaration.KeyedBy<{message}>({KeySelector(TextOf(idempotency, "key"))})",
            _ => $"IdempotencyDeclaration.Exempt(\"{SyncNaming.EscapeLiteral(reason ?? mode)}\")",
        };
        var lines = DefinitionDocs($"Declares the {mode} idempotency of {useCase.Title}.", useCase.Id);
        lines.Add($"internal sealed class {message}IdempotencyDefinition : IIdempotencyDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the idempotency the pipeline enforces for the message.</summary>");
        lines.Add($"    public IdempotencyDeclaration Idempotency => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>The key lambda of a keyed idempotency: the key template with each placeholder read from the command.</summary>
    /// <param name="key">The key template the record states, or null.</param>
    /// <returns>The key selector expression.</returns>
    private static string KeySelector(string? key)
    {
        var template = SyncNaming.EscapeLiteral(key ?? string.Empty);
        var names = new List<string>();
        var builder = new StringBuilder();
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
            var property = Naming.Pascal(placeholder);
            names.Add(property);
            builder.Append(template[index..open]);
            builder.Append("{command.");
            builder.Append(property);
            builder.Append('}');
            index = close + 1;
        }

        if (names.Count == 1 && builder.Length == names[0].Length + "{command.}".Length)
        {
            return $"static command => command.{names[0]}.ToString()";
        }

        return $"static command => $\"{builder}\"";
    }

    /// <summary>The documentation lines every definition class opens with: its summary and the use case it implements.</summary>
    /// <param name="summary">The class summary text.</param>
    /// <param name="useCaseId">The use case identifier.</param>
    /// <returns>The documentation lines.</returns>
    private static List<string> DefinitionDocs(string summary, string useCaseId)
    {
        var lines = SyncNaming.XmlDocLines(summary, "");
        lines.Add($"/// <implements>{SyncNaming.EscapeXml(useCaseId)}</implements>");

        return lines;
    }

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read, or null.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement? entry, string name)
    {
        if (entry is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    /// <summary>Reads one object member of a JSON object, or null when it is missing or not an object.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The object value, or null.</returns>
    private static JsonElement? ObjectOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Object
            ? value
            : null;
}

#pragma warning disable SA1402
/// <summary>Collects generated use-case pipeline definition files when linked.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated use-case pipeline definition files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectPipelineDefinitions(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        PipelineDefinitionsRenderer.Collect(model, target, files);
}
#pragma warning restore SA1402
