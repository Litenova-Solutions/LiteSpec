using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the read model the records declare: one flat sealed record per
///     read model, public in the module's ReadModels folder when a keyed
///     cross-module reader exposes it and when emitted into a separate
///     Contracts project, internal otherwise, carrying the typed fields its
///     record states, with the typed identifier of the aggregate it is keyed by
///     as its identity when no declared field already carries that identity, one
///     composite key struct in its own file when the record keys the model by a
///     tuple of fields,
///     that composite key as the <c>Id</c> identity of a tuple-keyed model, and a
///     <c>Version</c> concurrency property when the closed EF Core binding
///     requires one. Under that binding the document is instead a sealed class
///     with private setters and an <c>ApplyUpdate</c> method for in-place
///     projection updates.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ReadModelsRenderer
{
    /// <summary>One flat read-model document the records determine for a read-model record.</summary>
    /// <param name="RecordId">The read-model identifier the document implements.</param>
    /// <param name="Name">The read-model name in kebab-case, the name segment of its record identifier.</param>
    /// <param name="Summary">The meaning the read-model record states.</param>
    /// <param name="Fields">The typed fields the read-model record declares, in record order.</param>
    /// <param name="KeyType">The typed identifier type of the aggregate the model is keyed by, or null when it is keyed by a tuple or by nothing.</param>
    /// <param name="KeyNamespace">The namespace the key identifier type lives in, or null when the key type needs no using directive.</param>
    /// <param name="KeyFields">The composite key parts of a tuple key, in declaration order; empty for an aggregate key.</param>
    /// <param name="RequiresVersion">Whether the closed EF Core binding requires a <c>Version</c> concurrency property on the document.</param>
    /// <param name="UseClassStyle">Whether the document renders as a sealed class with private setters for EF Core projection updates, instead of a positional record.</param>
    public sealed record ReadModel(
        string RecordId,
        string Name,
        string Summary,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields,
        string? KeyType,
        string? KeyNamespace,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> KeyFields,
        bool RequiresVersion = false,
        bool UseClassStyle = false);

    /// <summary>
    ///     Renders one read model as C#: a sealed record with one positional parameter
    ///     per declared field in record order, public when the model is keyed because
    ///     its cross-module reader interface is public and internal otherwise, the
    ///     keyed aggregate's typed identifier first when no declared field already
    ///     carries it, the composite key as <c>Id</c> first on a tuple-keyed model, and a
    ///     <c>Version</c> parameter last when the dialect requires one. The composite
    ///     key struct of a tuple-keyed model renders into its own file through
    ///     <see cref="RenderKeyDotnet" />. With
    ///     <see cref="ReadModel.UseClassStyle" /> the document renders as a sealed
    ///     class with one private-set property per parameter and a
    ///     constructor taking every parameter, for EF Core projection updates. An
    ///     object field or a list of multi-field rows renders as a typed nested
    ///     record inside the document.
    /// </summary>
    /// <param name="model">The read model, its fields and its key.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its ReadModels and plural folders.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="target">Optional sync target resolving typed identifier placement.</param>
    /// <param name="isPublic">Whether to emit public visibility for a separate Contracts project; a keyed model is public regardless, because its reader interface is public.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(
        ReadModel model,
        string @namespace,
        ProjectModel? projectModel = null,
        SyncTarget? target = null,
        bool isPublic = false)
    {
        var pascal = SyncNaming.ModulePascal(model.Name);
        var visibility = VisibilityOf(model, @namespace, projectModel, isPublic);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        usings.UnionWith(projectModel is not null && target is not null
            ? SyncPlan.FieldUsingsOf(model.Fields, @namespace, projectModel, target)
            : SyncPlan.FieldUsingsOf(model.Fields, @namespace));

        if (model.KeyNamespace is { Length: > 0 })
        {
            usings.Add(model.KeyNamespace);
        }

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
        lines.AddRange(SyncNaming.XmlDocLines(model.Summary.Length > 0 ? model.Summary : model.RecordId, ""));
        lines.Add(SyncNaming.ImplementsLine(model.RecordId));

        var parameters = ParametersOf(model);

        if (model.UseClassStyle)
        {
            RenderClass(lines, model, pascal, parameters, visibility);
            return string.Join('\n', lines) + "\n";
        }

        if (parameters.Count == 0)
        {
            lines.Add($"{visibility} sealed record {pascal};");
            return string.Join('\n', lines) + "\n";
        }

        var hasNested = model.Fields.Any(field => field.NestedFields is not null);

        lines.Add($"{visibility} sealed record {pascal}(");

        for (var index = 0; index < parameters.Count; index++)
        {
            var parameter = parameters[index];
            var suffix = index + 1 < parameters.Count ? "," : hasNested ? ")" : ");";

            lines.Add($"    {parameter.Type} {parameter.Name}{suffix}");
        }

        if (hasNested)
        {
            lines.Add("{");
            SyncPlan.AddNestedFieldRecords(lines, model.Fields, "    ", pascal, visibility);
            lines.Add("}");
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the composite key struct of a tuple-keyed read model as C#: one
    ///     <c>readonly record struct</c> holding only the tuple key parts, in the
    ///     document's folder and namespace, carrying the document's visibility. The
    ///     caller emits it beside the document file only when the model declares
    ///     tuple key parts.
    /// </summary>
    /// <param name="model">The read model, its fields and its key.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its ReadModels and plural folders.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="target">Optional sync target resolving typed identifier placement.</param>
    /// <param name="isPublic">Whether to emit public visibility for a separate Contracts project; a keyed model is public regardless, because its reader interface is public.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderKeyDotnet(
        ReadModel model,
        string @namespace,
        ProjectModel? projectModel = null,
        SyncTarget? target = null,
        bool isPublic = false)
    {
        var pascal = SyncNaming.ModulePascal(model.Name);
        var visibility = VisibilityOf(model, @namespace, projectModel, isPublic);
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        usings.UnionWith(projectModel is not null && target is not null
            ? SyncPlan.FieldUsingsOf(model.KeyFields, @namespace, projectModel, target)
            : SyncPlan.FieldUsingsOf(model.KeyFields, @namespace));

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
        lines.Add($"/// <summary>The composite key of the {SyncNaming.EscapeXml(Naming.Kebab(model.Name))} read model.</summary>");
        lines.Add($"{visibility} readonly record struct {pascal}Key(");

        var keyTaken = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < model.KeyFields.Count; index++)
        {
            var field = model.KeyFields[index];
            var parameter = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), keyTaken);
            var comma = index + 1 < model.KeyFields.Count ? "," : ");";

            lines.Add($"    {field.CSharpType} {parameter}{comma}");
        }

        if (model.KeyFields.Count == 0)
        {
            lines[^1] = $"{visibility} readonly record struct {pascal}Key();";
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The visibility of one read-model document and its composite key: public when the model is keyed because its cross-module reader interface is public or when a Contracts placement applies, and internal otherwise. A keyed model is returned by the public cross-module reader interface in the Contracts namespace, so the document, its composite key struct, and its nested records must be public too; an internal document behind a public interface does not compile. An unkeyed model gets no reader, so it stays internal unless a Contracts placement applies.</summary>
    /// <param name="model">The read model being judged.</param>
    /// <param name="namespace">The C# namespace of the synced record.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="isPublic">Whether to emit public visibility for a separate Contracts project.</param>
    /// <returns>The accessibility modifier (<c>public</c> or <c>internal</c>).</returns>
    private static string VisibilityOf(ReadModel model, string @namespace, ProjectModel? projectModel, bool isPublic)
    {
        var emitPublic = isPublic
            || @namespace.Contains(".Contracts.", StringComparison.Ordinal)
            || model.KeyType is not null
            || model.KeyFields.Count > 0
            || (projectModel is not null
                && Identifiers.TrySplit(model.RecordId, out _, out var home, out var rmName)
                && SyncPlan.HasSeparateContractsProject(projectModel, home ?? rmName));

        return emitPublic ? "public" : "internal";
    }

    /// <summary>Adds the sealed class form of one read model: a constructor taking every parameter, one private-set property per parameter, and an <c>ApplyUpdate</c> method so an EF Core projection mutates a tracked instance in place.</summary>
    /// <param name="lines">The output lines to append the class declaration to.</param>
    /// <param name="model">The read model being rendered.</param>
    /// <param name="pascal">The PascalCase document type name.</param>
    /// <param name="parameters">The document parameters in declaration order.</param>
    /// <param name="visibility">The accessibility modifier (<c>public</c> or <c>internal</c>).</param>
    private static void RenderClass(
        List<string> lines,
        ReadModel model,
        string pascal,
        List<(string Type, string Name)> parameters,
        string visibility)
    {
        var hasNested = model.Fields.Any(field => field.NestedFields is not null);
        var hasSyntheticId = model.KeyFields.Count > 0
            || (model.KeyType is not null && !CarriesKey(model));
        var updateParameters = hasSyntheticId && parameters.Count > 0
            ? parameters.Skip(1).ToList()
            : parameters;

        lines.Add($"{visibility} sealed class {pascal}");
        lines.Add("{");

        if (parameters.Count > 0)
        {
            lines.Add($"    {visibility} {pascal}(");

            for (var index = 0; index < parameters.Count; index++)
            {
                var parameter = parameters[index];
                var comma = index + 1 < parameters.Count ? "," : ")";

                lines.Add($"        {parameter.Type} {CamelOf(parameter.Name)}{comma}");
            }

            lines.Add("    {");

            foreach (var parameter in parameters)
            {
                lines.Add($"        {parameter.Name} = {CamelOf(parameter.Name)};");
            }

            lines.Add("    }");
        }

        if (updateParameters.Count > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>Applies updated field values and concurrency version to the tracked read-model instance.</summary>");
            lines.Add($"    {visibility} void ApplyUpdate(");

            for (var index = 0; index < updateParameters.Count; index++)
            {
                var parameter = updateParameters[index];
                var comma = index + 1 < updateParameters.Count ? "," : ")";

                lines.Add($"        {parameter.Type} {CamelOf(parameter.Name)}{comma}");
            }

            lines.Add("    {");

            foreach (var parameter in updateParameters)
            {
                lines.Add($"        {parameter.Name} = {CamelOf(parameter.Name)};");
            }

            lines.Add("    }");
        }

        foreach (var parameter in parameters)
        {
            lines.Add("");
            lines.Add($"    /// <summary>The {SyncNaming.EscapeXml(Naming.Kebab(parameter.Name))} of the {SyncNaming.EscapeXml(Naming.Kebab(model.Name))}.</summary>");
            lines.Add($"    public {parameter.Type} {parameter.Name} {{ get; private set; }}");
        }

        if (hasNested)
        {
            lines.Add("");
            SyncPlan.AddNestedFieldRecords(lines, model.Fields, "    ", pascal, visibility);
        }

        lines.Add("}");
    }

    /// <summary>The camelCase parameter name of one PascalCase document parameter.</summary>
    /// <param name="name">The PascalCase parameter name.</param>
    /// <returns>The camelCase form of the name.</returns>
    private static string CamelOf(string name) =>
        name.Length > 0 && char.IsLetter(name[0])
            ? char.ToLowerInvariant(name[0]) + name[1..]
            : name;

    /// <summary>The positional parameters of one read-model document: the composite key as Id first on a tuple-keyed model, the keyed aggregate's typed identifier as Id first when the record keys the model by an aggregate and no declared field already carries that identity, then one parameter per declared field in record order, and the <c>Version</c> concurrency property last when the dialect requires one and no declared field already carries it.</summary>
    /// <param name="model">The read model being rendered.</param>
    /// <returns>The parameters in declaration order, with unique names.</returns>
    internal static List<(string Type, string Name)> ParametersOf(ReadModel model)
    {
        var parameters = new List<(string Type, string Name)>();
        var taken = new HashSet<string>(StringComparer.Ordinal);

        if (model.KeyFields.Count > 0)
        {
            parameters.Add((SyncNaming.ModulePascal(model.Name) + "Key", SyncNaming.UniqueName("Id", taken)));
        }
        else if (model.KeyType is not null && !CarriesKey(model))
        {
            parameters.Add((model.KeyType, SyncNaming.UniqueName("Id", taken)));
        }

        foreach (var field in model.Fields)
        {
            parameters.Add((field.CSharpType, SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken)));
        }

        if (HasSyntheticVersion(model))
        {
            parameters.Add(("int", SyncNaming.UniqueName("Version", taken)));
        }

        return parameters;
    }

    /// <summary>Whether a declared field already carries the keyed aggregate's identity, by its typed identifier type or by the name Id.</summary>
    /// <param name="model">The read model being judged.</param>
    /// <returns>True when a declared field carries the identity; otherwise false.</returns>
    internal static bool CarriesKey(ReadModel model) =>
        model.KeyType is not null
        && model.Fields.Any(field => string.Equals(field.CSharpType, model.KeyType, StringComparison.Ordinal)
            || string.Equals(SyncNaming.SanitizeConstName(field.Name), "Id", StringComparison.Ordinal));

    /// <summary>Whether the closed EF Core binding requires a synthetic <c>Version</c> property, meaning no declared field already carries that name.</summary>
    /// <param name="model">The read model being judged.</param>
    /// <returns>True when a synthetic Version parameter is emitted; otherwise false.</returns>
    internal static bool HasSyntheticVersion(ReadModel model) =>
        model.RequiresVersion
        && !model.Fields.Any(field =>
            string.Equals(SyncNaming.SanitizeConstName(field.Name), "Version", StringComparison.Ordinal));

    /// <summary>Whether the project selects the closed sqlite and EF Core binding, by the target's <c>efcore</c> dialect or by the configured ORM when the target states none.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <returns>True when EF Core persistence is selected; otherwise false.</returns>
    internal static bool UsesEfCore(ProjectModel model, SyncTarget target) =>
        string.Equals(target.PersistenceDialect, "efcore", StringComparison.OrdinalIgnoreCase)
        || (string.IsNullOrEmpty(target.PersistenceDialect)
            && string.Equals(model.Config.DotnetPersistenceOrm, "efcore", StringComparison.OrdinalIgnoreCase));

    /// <summary>The key of one read-model record: the typed identifier of the aggregate it is keyed by, or the declared fields its tuple key names, in declaration order.</summary>
    /// <param name="record">The read-model record.</param>
    /// <param name="module">The kebab-case module the read model belongs to.</param>
    /// <param name="moduleNamespace">The resolved module namespace.</param>
    /// <param name="fields">The typed fields the read-model record declares.</param>
    /// <param name="projectModel">Optional project model resolving typed identifier Contracts placement.</param>
    /// <param name="target">Optional sync target resolving typed identifier placement.</param>
    /// <returns>The key type, its namespace, and the tuple key parts; each empty when the record names neither key shape.</returns>
    internal static (string? KeyType, string? KeyNamespace, List<DomainEventsRenderer.DomainEventField> KeyFields) KeyOf(
        Record record,
        string module,
        string moduleNamespace,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        ProjectModel? projectModel = null,
        SyncTarget? target = null)
    {
        string? keyType = null;
        string? keyNamespace = null;
        var keyFields = new List<DomainEventsRenderer.DomainEventField>();
        var keyedBy = record.Field(RecordFields.KeyedBy)?.Trim();

        if (keyedBy is not null
            && keyedBy.StartsWith("aggregate/", StringComparison.Ordinal)
            && Identifiers.TrySplit(keyedBy, out _, out var keyHome, out var keyName)
            && keyName.Length > 0)
        {
            keyType = SyncNaming.ModulePascal(keyName) + "Id";
            var keyModule = keyHome is { Length: > 0 } ? keyHome : module;
            keyNamespace = projectModel is not null && target is not null
                ? SyncPlan.TypedIdNamespaceOf(projectModel, target, keyModule, keyName)
                : projectModel is not null && SyncPlan.ResolveTypedIdTarget(projectModel) is { } fallbackTarget
                    ? SyncPlan.TypedIdNamespaceOf(projectModel, fallbackTarget, keyModule, keyName)
                : moduleNamespace.Split('.')[0] + "." + SyncNaming.ModulePascal(keyModule)
                    + ".Domain." + Naming.PluralPascal(keyName) + ".Identifiers";
        }
        else if (keyedBy is { Length: > 2 } && keyedBy.StartsWith('(') && keyedBy.EndsWith(')'))
        {
            foreach (var part in keyedBy[1..^1].Split(','))
            {
                var partName = part.Trim();

                if (partName.Length == 0)
                {
                    continue;
                }

                var matched = fields.FirstOrDefault(field =>
                    string.Equals(field.Name, partName, StringComparison.Ordinal)
                    || string.Equals(SyncNaming.SanitizeConstName(field.Name), SyncNaming.SanitizeConstName(partName), StringComparison.Ordinal));

                if (matched is null)
                {
                    throw new InvalidOperationException(
                        $"Read model '{record.Id}' is keyed by '{partName}', which the read model does not declare in fields.");
                }

                keyFields.Add(matched);
            }
        }

        return (keyType, keyNamespace, keyFields);
    }
}

/// <summary>The read-model part of the sync plan: collects one generated document file per read-model record.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated read-model document files when linked. Any hand-written read model declaring the document type in the target folder, partial or non-partial, suppresses its generated document, so the two never collide as duplicate types; the composite key file of a tuple-keyed model is suppressed independently by a hand-written type of its own name. A suppressed record is recorded on the active audit sink, and a bypassed build renders it anyway.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectReadModels(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.ReadModel && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;

            if (!MatchesModuleFilter(module) || !MatchesRecordFilter(record.Id))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var plural = Naming.PluralPascal(name);
            var pascal = SyncNaming.ModulePascal(name);
            var fields = DomainEventsRenderer.FieldsOf(record.Objects(RecordFields.Fields), pascal);
            var (keyType, keyNamespace, keyFields) = ReadModelsRenderer.KeyOf(record, module, moduleNamespace, fields, model, target);
            var usesEfCore = ReadModelsRenderer.UsesEfCore(model, target);
            var readModel = new ReadModelsRenderer.ReadModel(
                record.Id,
                name,
                record.Field(RecordFields.Summary) ?? record.Title,
                fields,
                keyType,
                keyNamespace,
                keyFields,
                RequiresVersion: usesEfCore,
                UseClassStyle: usesEfCore);
            var (folder, readModelNamespace, _, separateContracts) = ReadModelHomeOf(model, target, module, name);
            var targetPath = Path.Combine(folder, $"{pascal}.generated.cs");
            var bypass = CurrentOptions.BypassSuppression;

            if (!bypass
                && HandWrittenSuppressorOf(folder, pascal) is { } suppressor)
            {
                RecordAudit(new SyncAuditEntry(
                    target.Kind,
                    module,
                    record.Id,
                    RelativeTo(model.Config.Root, targetPath),
                    "suppressed",
                    RelativeTo(model.Config.Root, suppressor.Path),
                    suppressor.Trigger,
                    $"Hand-written read model '{pascal}' suppresses the generated document."));
            }
            else
            {
                files.Add(new SyncedFile(
                    targetPath,
                    ReadModelsRenderer.RenderDotnet(readModel, readModelNamespace, model, target, separateContracts)));
            }

            if (keyFields.Count > 0)
            {
                var keyPascal = pascal + "Key";
                var keyPath = Path.Combine(folder, $"{keyPascal}.generated.cs");

                if (!bypass
                    && HandWrittenSuppressorOf(folder, keyPascal) is { } keySuppressor)
                {
                    RecordAudit(new SyncAuditEntry(
                        target.Kind,
                        module,
                        record.Id,
                        RelativeTo(model.Config.Root, keyPath),
                        "suppressed",
                        RelativeTo(model.Config.Root, keySuppressor.Path),
                        keySuppressor.Trigger,
                        $"Hand-written composite key '{keyPascal}' suppresses the generated composite key."));
                }
                else
                {
                    files.Add(new SyncedFile(
                        keyPath,
                        ReadModelsRenderer.RenderKeyDotnet(readModel, readModelNamespace, model, target, separateContracts)));
                }
            }
        }
    }

    /// <summary>The consumer-root relative path of one absolute path, with forward slashes.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="path">The absolute path to relativize.</param>
    /// <returns>The relative path, or the path itself when it sits outside the root.</returns>
    static string RelativeTo(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);

        return Path.IsPathRooted(relative) ? path.Replace('\\', '/') : relative.Replace('\\', '/');
    }

    /// <summary>The hand-written file that suppresses one generated read-model document, if one stands in its folder: the document file name itself, or any non-generated file declaring the document type, partial or non-partial. A generated file from an earlier sync is the standard itself, not an override, and a partial hand-written companion suppresses the document like any other hand-written declaration.</summary>
    /// <param name="folder">The folder the generated document lands in.</param>
    /// <param name="pascal">The read-model type name in PascalCase.</param>
    /// <returns>The suppressor path and its trigger, or null when no hand-written file suppresses the document.</returns>
    static (string Path, string Trigger)? HandWrittenSuppressorOf(string folder, string pascal)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var named = Path.Combine(folder, pascal + ".cs");

        if (File.Exists(named))
        {
            // The document file name claims the document on its own; a partial
            // declaration of the document type in it is a companion suppressor.
            return DeclaresType(named, pascal) is true
                ? (named, "partial-companion")
                : (named, "file-name");
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.TopDirectoryOnly)
                         .OrderBy(path => path, StringComparer.Ordinal))
            {
                if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (DeclaresType(file, pascal) is { } verdict)
                {
                    return (file, verdict ? "partial-companion" : "non-partial-type");
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    /// <summary>Whether one file declares the named top-level type without <c>partial</c>: true for a non-partial declaration, false for a partial one, and null when the file declares no such type or cannot be read.</summary>
    /// <param name="file">The file to read.</param>
    /// <param name="pascal">The type name to find.</param>
    /// <returns>The partial verdict, or null.</returns>
    static bool? DeclaresType(string file, string pascal)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        bool? verdict = null;

        foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || !string.Equals(declaration.Identifier.ValueText, pascal, StringComparison.Ordinal))
            {
                continue;
            }

            var partial = declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
            verdict = partial ? verdict ?? true : false;

            if (!partial)
            {
                return false;
            }
        }

        return verdict;
    }
}
#pragma warning restore SA1402
