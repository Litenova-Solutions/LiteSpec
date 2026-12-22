using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Xml.Linq;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     The factory part of the sync plan: the shared helpers the five factory renderers
///     read records through, namely the declared index entries of an aggregate or a read
///     model, the string, flag and string-list readers of one record entry, the using
///     namespaces a set of typed fields needs, and the nested records a field carries.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
#pragma warning disable SA1649 // The partial sync plan hook lives in its own file by the wave contract.
static partial class SyncPlan
{
    /// <summary>The field name holding the index entries an aggregate or read-model record declares.</summary>
    private const string IndexesField = "indexes";

    /// <summary>One index an aggregate or read-model record declares: its name, its ordered fields, its uniqueness, its tenant scope, its stated order and the refusal a repeated write answers.</summary>
    /// <param name="Name">The index name as the record writes it.</param>
    /// <param name="Fields">The field names the index orders by, in declaration order.</param>
    /// <param name="Unique">Whether no two rows may share the indexed fields.</param>
    /// <param name="TenantScoped">Whether the index includes the tenant, so rows of different tenants never collide on it.</param>
    /// <param name="Order">How the indexed fields order the rows, or an empty string when the record states none.</param>
    /// <param name="Refusal">The refusal identifier a unique index answers when a write repeats its fields, or an empty string when the record states none.</param>
    internal sealed record IndexEntry(
        string Name,
        IReadOnlyList<string> Fields,
        bool Unique,
        bool TenantScoped,
        string Order,
        string Refusal);

    /// <summary>The index entries an aggregate or read-model record declares, in declaration order, with nameless or fieldless entries left out.</summary>
    /// <param name="record">The aggregate or read-model record.</param>
    /// <returns>The declared index entries.</returns>
    internal static List<IndexEntry> IndexesOf(Record record)
    {
        var indexes = new List<IndexEntry>();

        foreach (var entry in record.Objects(IndexesField))
        {
            var name = EntryText(entry, RecordFields.Name);
            var fields = EntryStrings(entry, RecordFields.Fields);

            if (name.Length == 0 || fields.Count == 0)
            {
                continue;
            }

            indexes.Add(new IndexEntry(
                name,
                fields,
                EntryFlag(entry, RecordFields.Unique),
                EntryFlag(entry, "tenantScoped"),
                EntryText(entry, RecordFields.Order),
                EntryText(entry, RecordFields.Refusal)));
        }

        return indexes;
    }

    /// <summary>Reads one string member of a record entry, or an empty string when it is missing or not a string.</summary>
    /// <param name="entry">The record entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The member text, or an empty string.</returns>
    internal static string EntryText(JsonElement entry, string field) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    /// <summary>Reads one boolean member of a record entry.</summary>
    /// <param name="entry">The record entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>True when the member holds the boolean true; otherwise false.</returns>
    internal static bool EntryFlag(JsonElement entry, string field) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(field, out var value)
        && value.ValueKind == JsonValueKind.True;

    /// <summary>Reads one string array member of a record entry, in declaration order.</summary>
    /// <param name="entry">The record entry object.</param>
    /// <param name="field">The member name.</param>
    /// <returns>The string entries of the array, or an empty list.</returns>
    internal static List<string> EntryStrings(JsonElement entry, string field)
    {
        var values = new List<string>();

        if (entry.ValueKind == JsonValueKind.Object
            && entry.TryGetProperty(field, out var array)
            && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
                {
                    values.Add(text);
                }
            }
        }

        return values;
    }

    /// <summary>The using namespaces a set of typed fields needs, in sorted order: the framework namespaces their types write, the Kernel Values namespace for a Money field, and the identifier folder of each aggregate a typed identifier field identifies.</summary>
    /// <param name="fields">The typed fields a generated record carries, with their nested fields.</param>
    /// <param name="moduleNamespace">The namespace of the module the generated record belongs to, whose root segment names the Kernel.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    internal static List<string> FieldUsingsOf(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields, string moduleNamespace) =>
        FieldUsingsOf(fields, moduleNamespace, typedIdPlacement: null, targetNamespace: null, model: null);

    /// <summary>The using namespaces a set of typed fields needs, resolving typed identifier placement and namespace patterns from the built model.</summary>
    /// <param name="fields">The typed fields a generated record carries, with their nested fields.</param>
    /// <param name="moduleNamespace">The namespace of the module the generated record belongs to, whose root segment names the Kernel.</param>
    /// <param name="model">The built project model holding sync targets and aggregate records.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    internal static List<string> FieldUsingsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string moduleNamespace,
        ProjectModel model,
        SyncTarget? target = null) =>
        FieldUsingsOf(
            fields,
            moduleNamespace,
            TypedIdsPlacementOf(model, target),
            TypedIdsNamespacePatternOf(model, target),
            model,
            typedIdTarget: target);

    /// <summary>The using namespaces a set of typed fields needs, honoring explicit typed-ID placement and namespace patterns.</summary>
    /// <param name="fields">The typed fields a generated record carries, with their nested fields.</param>
    /// <param name="moduleNamespace">The namespace of the module the generated record belongs to, whose root segment names the Kernel.</param>
    /// <param name="typedIdPlacement">Optional typed-ID placement (<c>contracts</c> or <c>domain</c>).</param>
    /// <param name="targetNamespace">Optional namespace pattern containing <c>{Module}</c> or <c>{module}</c>.</param>
    /// <param name="model">Optional built project model for resolving module-less aggregate identifiers.</param>
    /// <param name="typedIdTarget">Optional active sync target resolving typed identifier placement.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    internal static List<string> FieldUsingsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string moduleNamespace,
        string? typedIdPlacement,
        string? targetNamespace,
        ProjectModel? model = null,
        SyncTarget? typedIdTarget = null)
    {
        var root = moduleNamespace.Split('.')[0];
        var segment = TypedIdSegmentOf(typedIdPlacement);
        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in AllFieldsOf(fields))
        {
            if (HoldsFieldType(field.CSharpType, "Guid")
                || HoldsFieldType(field.CSharpType, "DateTimeOffset")
                || HoldsFieldType(field.CSharpType, "DateOnly")
                || HoldsFieldType(field.CSharpType, "TimeSpan"))
            {
                usings.Add("System");
            }

            if (field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal))
            {
                usings.Add("System.Collections.Generic");
            }

            if (HoldsFieldType(field.CSharpType, "Money"))
            {
                usings.Add(root + ".Kernel.Values");
            }

            if (SyncNaming.TrySplitAggregateIdentifies(field.Identifies, out var home, out var name)
                && HoldsFieldType(field.CSharpType, SyncNaming.ModulePascal(name) + "Id"))
            {
                var idType = SyncNaming.ModulePascal(name) + "Id";

                if (model is not null
                    && PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
                {
                    usings.Add(kernelNamespace);
                    continue;
                }

                if (home is null && model is not null)
                {
                    var bare = SyncNaming.StripFragment(field.Identifies!);
                    home = model.Records
                        .FirstOrDefault(record => record.Type == RecordTypes.Aggregate
                            && string.Equals(record.Id, bare, StringComparison.Ordinal))
                        ?.Module;
                }

                if (home is { Length: > 0 })
                {
                    var ownerNamespace = ResolveTypedIdModuleNamespace(root, home, targetNamespace);
                    usings.Add(TypedIdUsingNamespaceOf(model, typedIdTarget, home, name, segment, ownerNamespace));
                }
            }
        }

        return [.. usings];
    }

    /// <summary>The canonical typed-ID placement (<c>domain</c>) in LiteSpec 7.0.0.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackTarget">Unused fallback target.</param>
    /// <returns>Always <c>domain</c>.</returns>
    internal static string TypedIdsPlacementOf(ProjectModel model, SyncTarget? fallbackTarget = null) => "domain";

    /// <summary>The namespace segment (<c>Contracts</c> or <c>Domain</c>) corresponding to a typed-ID placement value.</summary>
    /// <param name="placement">The placement option value.</param>
    /// <returns><c>Contracts</c> for <c>contracts</c>; otherwise <c>Domain</c>.</returns>
    internal static string TypedIdSegmentOf(string? placement) =>
        string.Equals(placement, "contracts", StringComparison.Ordinal) ? "Contracts" : "Domain";

    /// <summary>Whether a module uses a separate sibling <c>{Module}.Contracts</c> project directory on disk.</summary>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <returns>True when the sibling <c>.Contracts</c> directory exists; otherwise false.</returns>
    internal static bool HasSeparateContractsProject(string moduleFolder)
    {
        var trimmed = moduleFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return Directory.Exists(trimmed + ".Contracts");
    }

    /// <summary>Whether a module in the project model uses a separate <c>{Module}.Contracts</c> project directory.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The kebab-case module name.</param>
    /// <returns>True when a sibling <c>.Contracts</c> directory or configured contracts project exists for the module; otherwise false.</returns>
    internal static bool HasSeparateContractsProject(ProjectModel model, string module)
    {
        var dotnetTarget = model.Config.Sync.FirstOrDefault(item =>
            string.Equals(item.Stack, "dotnet", StringComparison.Ordinal) && item.Path.Length > 0);

        if (dotnetTarget is not null && HasSeparateContractsProject(ResolveDotnetFolder(model.Config.Root, dotnetTarget, module)))
        {
            return true;
        }

        var modulePascal = SyncNaming.ModulePascal(module);

        return model.Config.ModulesRoots.Any(root =>
            SourceRoots.IsContractsProject(root)
            && string.Equals(SourceRoots.ModuleNameOf(root), modulePascal, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Resolves the Contracts output root for a module: the sibling <c>{Module}.Contracts</c> project when it exists on disk, otherwise the <c>Contracts</c> subfolder inside the module.</summary>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <returns>The Contracts root directory path.</returns>
    internal static string ResolveContractsFolder(string moduleFolder)
    {
        var trimmed = moduleFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var sibling = trimmed + ".Contracts";
        return Directory.Exists(sibling)
            ? sibling
            : Path.Combine(moduleFolder, "Contracts");
    }

    /// <summary>
    ///     Resolves the output folder, namespace, and Contracts namespace of a read-model
    ///     document: when a separate <c>{Module}.Contracts</c> project exists, the read-model
    ///     DTO sits beside its reader interface under <c>{Module}.Contracts/{Plural}</c> in
    ///     <c>{BaseModule}.Contracts.{Plural}</c>; otherwise it sits under
    ///     <c>{Module}/ReadModels/{Plural}</c> in <c>{BaseModule}.ReadModels.{Plural}</c>.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="readModelName">The read-model name in kebab-case.</param>
    /// <returns>The resolved read-model folder, read-model namespace, Contracts namespace, and whether a separate Contracts project is used.</returns>
    internal static (string Folder, string Namespace, string ContractsNamespace, bool SeparateContracts) ReadModelHomeOf(
        ProjectModel model,
        SyncTarget target,
        string module,
        string readModelName)
    {
        var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
        var baseNamespace = moduleNamespace.EndsWith(".Contracts", StringComparison.Ordinal)
            ? moduleNamespace[..^".Contracts".Length]
            : moduleNamespace;
        var plural = Naming.PluralPascal(readModelName);
        var moduleFolder = ResolveDotnetFolder(model.Config.Root, target, module);
        var separateContracts = HasSeparateContractsProject(moduleFolder) || HasSeparateContractsProject(model, module);
        var contractsNamespace = baseNamespace + ".Contracts." + plural;
        var readModelNamespace = separateContracts
            ? contractsNamespace
            : baseNamespace + ".ReadModels." + plural;
        var folder = separateContracts
            ? Path.Combine(ResolveContractsFolder(moduleFolder), plural)
            : Path.Combine(moduleFolder, "ReadModels", plural);

        return (folder, readModelNamespace, contractsNamespace, separateContracts);
    }

    /// <summary>Whether an input or output entry name is a valid top-level property name rather than a flattened child-field documentation entry (containing <c>[</c>, <c>]</c>, or <c>.</c>).</summary>
    /// <param name="name">The field name as written in the record.</param>
    /// <returns>True when the name is non-empty and names no bracket or dot notation path; otherwise false.</returns>
    internal static bool IsTopLevelFieldName([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? name) =>
        name is { Length: > 0 }
        && !name.Contains('[', StringComparison.Ordinal)
        && !name.Contains(']', StringComparison.Ordinal)
        && !name.Contains('.', StringComparison.Ordinal);

    /// <summary>
    ///     Resolves the C# <c>Inputs</c> and <c>Outputs</c> namespaces holding a use case's
    ///     command, query and result types, matching <see cref="UseCaseMessagesRenderer"/>
    ///     placement and existing <c>Contracts</c> folders on disk.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="currentTarget">The active sync target used as a fallback when no <c>use-case-messages</c> target is declared.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="aggregateSegment">The plural PascalCase aggregate folder segment, or null for a module-level use case.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <returns>The resolved <c>Inputs</c> and <c>Outputs</c> namespaces.</returns>
    internal static (string InputsNamespace, string OutputsNamespace) MessageNamespacesOf(
        ProjectModel model,
        SyncTarget currentTarget,
        Record useCase,
        string module,
        string? aggregateSegment,
        string stem)
    {
        var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet");
        var effectiveTarget = messagesTarget ?? currentTarget;
        var moduleNamespace = SyncNaming.ResolveModule(effectiveTarget.Namespace, module);
        var segment = aggregateSegment ?? "Module";
        var isPublic = IsPublicUseCaseMessage(effectiveTarget, useCase);

        if (!isPublic && model.Config.Root is { Length: > 0 })
        {
            var moduleFolder = ResolveDotnetFolder(model.Config.Root, effectiveTarget, module);
            var contractsInputs = ResolveCaseInsensitivePath(ResolveContractsFolder(moduleFolder), segment, stem, "Inputs");
            var appInputs = ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", segment, stem, "Inputs");
            isPublic = HasCSharpFiles(contractsInputs) && !HasCSharpFiles(appInputs);
        }

        var homeNamespace = isPublic
            ? $"{moduleNamespace}.Contracts.{segment}.{stem}"
            : $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";

        return (homeNamespace + ".Inputs", homeNamespace + ".Outputs");
    }

    /// <summary>Whether <paramref name="directory" /> exists and contains at least one C# source file not marked deleted.</summary>
    /// <param name="directory">The directory to inspect.</param>
    /// <returns>True when a live C# source file sits directly inside <paramref name="directory" />.</returns>
    private static bool HasCSharpFiles(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return false;
        }

        try
        {
            return Directory.EnumerateFiles(directory, "*.cs").Any(path => !IsDeletedPath(path));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Whether a use case's messages are placed in <c>Contracts</c> rather than <c>Application.UseCases</c>, matching <see cref="UseCaseMessagesRenderer"/>.</summary>
    /// <param name="target">The effective <c>use-case-messages</c> or fallback sync target.</param>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the use case messages belong in <c>Contracts</c>; otherwise false.</returns>
    private static bool IsPublicUseCaseMessage(SyncTarget target, Record useCase) =>
        useCase.Ids(RecordFields.Via).Any(id =>
            Identifiers.TrySplit(id, out var prefix, out _, out _) && prefix == RecordTypes.Module);

    /// <summary>The configured namespace pattern of the <c>typed-ids</c> .NET target, or the fallback target's namespace.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="fallbackTarget">An optional fallback target.</param>
    /// <returns>The namespace pattern, or an empty string.</returns>
    internal static string TypedIdsNamespacePatternOf(ProjectModel model, SyncTarget? fallbackTarget = null)
    {
        var typedIds = model.Config.Sync.FirstOrDefault(item => item.Kind == "typed-ids" && item.Stack == "dotnet");

        if (typedIds is { Namespace.Length: > 0 })
        {
            return typedIds.Namespace;
        }

        return fallbackTarget?.Namespace ?? "";
    }

    /// <summary>The full identifier namespace of an aggregate in the given module.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="currentTarget">The active sync target.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="aggregateName">The aggregate name.</param>
    /// <returns>The identifier namespace.</returns>
    internal static string TypedIdNamespaceOf(ProjectModel model, SyncTarget currentTarget, string module, string aggregateName)
    {
        var idType = SyncNaming.ModulePascal(aggregateName) + "Id";

        if (PlatformTypeLocator.ResolveKernelTypeNamespace(model, idType) is { Length: > 0 } kernelNamespace)
        {
            return kernelNamespace;
        }

        var pattern = TypedIdsNamespacePatternOf(model, currentTarget);
        var root = pattern.Length > 0 ? pattern.Split('.')[0] : currentTarget.Namespace.Split('.')[0];
        var ownerNamespace = ResolveTypedIdModuleNamespace(root, module, pattern);
        var segment = TypedIdSegmentOf(TypedIdsPlacementOf(model, currentTarget));

        if (ownerNamespace.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            ownerNamespace = ownerNamespace[..^".Contracts".Length];
        }
        else if (ownerNamespace.EndsWith(".Domain", StringComparison.Ordinal))
        {
            ownerNamespace = ownerNamespace[..^".Domain".Length];
        }

        var moduleFolder = ResolveDotnetFolder(model.Config.Root, currentTarget, module);

        if (HasSeparateContractsProject(moduleFolder) || HasSeparateContractsProject(model, module))
        {
            return ownerNamespace + ".Contracts";
        }

        return $"{ownerNamespace}.{segment}.{SyncNaming.PluralPascal(aggregateName)}.Identifiers";
    }

    /// <summary>The typed identifier using namespace for one aggregate: the flat Contracts namespace when a sibling Contracts project holds the identifier, otherwise the identifier folder of the stated segment. Callers resolve Kernel-hosted identifiers first.</summary>
    /// <param name="model">The built project model, or null when no model resolves placement.</param>
    /// <param name="target">The active sync target, or null to resolve one from the model.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case.</param>
    /// <param name="segment">The namespace segment holding typed identifiers: Contracts or Domain.</param>
    /// <param name="ownerNamespace">The resolved owning module namespace.</param>
    /// <returns>The typed identifier using namespace.</returns>
    internal static string TypedIdUsingNamespaceOf(ProjectModel? model, SyncTarget? target, string module, string aggregateName, string segment, string ownerNamespace)
    {
        var ownerBase = TrimTypedIdLayerSuffix(ownerNamespace);

        if (model is not null)
        {
            var effectiveTarget = target ?? ResolveTypedIdTarget(model);

            if (effectiveTarget is not null)
            {
                var resolved = TypedIdNamespaceOf(model, effectiveTarget, module, aggregateName);

                if (resolved.EndsWith(".Contracts", StringComparison.Ordinal)
                    || string.Equals(segment, "Domain", StringComparison.Ordinal))
                {
                    return resolved;
                }
            }
        }

        return $"{ownerBase}.{segment}.{SyncNaming.PluralPascal(aggregateName)}.Identifiers";
    }

    /// <summary>The sync target resolving typed identifier placement: the configured or derived typed-ids target, otherwise the first configured or derived .NET target.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The typed identifier target, or null when the model declares no .NET target.</returns>
    internal static SyncTarget? ResolveTypedIdTarget(ProjectModel model)
    {
        var configured = model.Config.Sync.FirstOrDefault(item =>
                string.Equals(item.Kind, "typed-ids", StringComparison.Ordinal)
                && string.Equals(item.Stack, "dotnet", StringComparison.Ordinal)
                && item.Path.Length > 0)
            ?? model.Config.Sync.FirstOrDefault(item =>
                string.Equals(item.Stack, "dotnet", StringComparison.Ordinal) && item.Path.Length > 0);

        if (configured is not null)
        {
            return configured;
        }

        var derived = DeriveTargets(model.Config);

        return derived.FirstOrDefault(item => string.Equals(item.Kind, "typed-ids", StringComparison.Ordinal))
            ?? derived.FirstOrDefault(item =>
                string.Equals(item.Stack, "dotnet", StringComparison.Ordinal) && item.Path.Length > 0);
    }

    /// <summary>Trims a trailing <c>.Contracts</c> or <c>.Domain</c> segment from an owning module namespace.</summary>
    /// <param name="ownerNamespace">The resolved owning module namespace.</param>
    /// <returns>The owning module namespace without a trailing Contracts or Domain segment.</returns>
    private static string TrimTypedIdLayerSuffix(string ownerNamespace)
    {
        if (ownerNamespace.EndsWith(".Contracts", StringComparison.Ordinal))
        {
            return ownerNamespace[..^".Contracts".Length];
        }

        if (ownerNamespace.EndsWith(".Domain", StringComparison.Ordinal))
        {
            return ownerNamespace[..^".Domain".Length];
        }

        return ownerNamespace;
    }

    /// <summary>The canonical <c>AccessPolicies</c> namespace (<c>&lt;Root&gt;.Platform.Access</c>).</summary>
    /// <param name="target">The pipeline-definitions sync target.</param>
    /// <param name="rootNamespace">The product root namespace segment.</param>
    /// <returns>The resolved <c>AccessPolicies</c> namespace.</returns>
    internal static string AccessPoliciesNamespaceOf(SyncTarget target, string rootNamespace) =>
        $"{rootNamespace}.Platform.Access";

    /// <summary>Resolves the owning module namespace for a typed identifier from a target namespace pattern or product root.</summary>
    /// <param name="root">The product root namespace segment.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="targetNamespace">The optional namespace pattern holding <c>{Module}</c> or <c>{module}</c>.</param>
    /// <returns>The owning module namespace.</returns>
    private static string ResolveTypedIdModuleNamespace(string root, string module, string? targetNamespace)
    {
        if (targetNamespace is { Length: > 0 } && SyncNaming.HasModulePlaceholder(targetNamespace))
        {
            var resolved = SyncNaming.ResolveModule(targetNamespace, module);

            if (resolved.EndsWith(".Contracts", StringComparison.Ordinal))
            {
                return resolved[..^".Contracts".Length];
            }

            if (resolved.EndsWith(".Domain", StringComparison.Ordinal))
            {
                return resolved[..^".Domain".Length];
            }

            return resolved;
        }

        return root + "." + SyncNaming.ModulePascal(module);
    }

    /// <summary>Adds the hoisted nested field types of every field that carries one, in depth-first field order, separated by one blank line: each type renders as a standalone top-level sealed class at the given indentation, and the types its own fields carry follow it as siblings at the same indentation, so no generated file declares a nested type at any depth.</summary>
    /// <param name="lines">The output lines to append the hoisted types to.</param>
    /// <param name="fields">The fields of the record holding the nested types.</param>
    /// <param name="indent">The indentation of the hoisted type declarations.</param>
    /// <param name="ownerName">The simple name of the record holding the nested types, for the summary fallback.</param>
    /// <param name="visibility">The visibility the hoisted types carry, matching the holding record.</param>
    /// <param name="emitJsonAttributes">When true, emits explicit <c>JsonPropertyName</c> and <c>JsonInclude</c> attributes on every property of each hoisted type for JSONB stability.</param>
    /// <param name="recordId">The identifier of the record the hoisted types belong to, carrying their trace mark, or null when no mark is stated.</param>
    /// <param name="traceFacet">The trace mark facet of the hoisted types, such as <c>payload</c> or <c>row</c>, or null for a bare record mark.</param>
    internal static void AddNestedFieldRecords(
        List<string> lines,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string indent,
        string ownerName,
        string visibility,
        bool emitJsonAttributes = false,
        string? recordId = null,
        string? traceFacet = null)
    {
        var emitted = 0;
        AddNestedFieldRecords(lines, fields, indent, ownerName, visibility, emitJsonAttributes, recordId, traceFacet, ref emitted);
    }

    /// <summary>Adds the hoisted nested field types of a set of fields at one indentation, recursing into the types they carry at the same indentation so deeper types become siblings of their holders, never nested types inside them.</summary>
    /// <param name="lines">The output lines to append the hoisted types to.</param>
    /// <param name="fields">The fields of the record holding the nested types.</param>
    /// <param name="indent">The indentation of the hoisted type declarations.</param>
    /// <param name="ownerName">The simple name of the record holding the nested types, for the summary fallback.</param>
    /// <param name="visibility">The visibility the hoisted types carry, matching the holding record.</param>
    /// <param name="emitJsonAttributes">When true, emits explicit <c>JsonPropertyName</c> and <c>JsonInclude</c> attributes on every property of each hoisted type for JSONB stability.</param>
    /// <param name="recordId">The identifier of the record the hoisted types belong to, carrying their trace mark, or null when no mark is stated.</param>
    /// <param name="traceFacet">The trace mark facet of the hoisted types, or null for a bare record mark.</param>
    /// <param name="emitted">The count of hoisted types already emitted, updated in place so siblings stay separated by one blank line across recursion.</param>
    private static void AddNestedFieldRecords(
        List<string> lines,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string indent,
        string ownerName,
        string visibility,
        bool emitJsonAttributes,
        string? recordId,
        string? traceFacet,
        ref int emitted)
    {
        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            if (emitted++ > 0)
            {
                lines.Add("");
            }

            AddNestedFieldRecord(lines, field, indent, ownerName, visibility, emitJsonAttributes, recordId, traceFacet);
            AddNestedFieldRecords(lines, field.NestedFields, indent, field.NestedTypeName, visibility, emitJsonAttributes, recordId, traceFacet, ref emitted);
        }
    }

    /// <summary>Adds one hoisted nested field type as a standalone sealed class: its summary, its trace mark when a record is stated, an explicit constructor with one documented parameter per carried field, and one documented init property per carried field. The types its fields carry are emitted by the caller as siblings at the same indentation, never inside this type.</summary>
    /// <param name="lines">The output lines to append the hoisted type to.</param>
    /// <param name="field">The field carrying the nested type.</param>
    /// <param name="indent">The indentation of the hoisted type declaration.</param>
    /// <param name="ownerName">The simple name of the record holding the nested type, for the summary fallback.</param>
    /// <param name="visibility">The visibility the hoisted type carries, matching the holding record.</param>
    /// <param name="emitJsonAttributes">When true, emits explicit <c>JsonPropertyName</c> and <c>JsonInclude</c> attributes on every property for JSONB stability.</param>
    /// <param name="recordId">The identifier of the record the hoisted type belongs to, carrying its trace mark, or null when no mark is stated.</param>
    /// <param name="traceFacet">The trace mark facet of the hoisted type, such as <c>payload</c> or <c>row</c>, or null for a bare record mark.</param>
    private static void AddNestedFieldRecord(
        List<string> lines,
        DomainEventsRenderer.DomainEventField field,
        string indent,
        string ownerName,
        string visibility,
        bool emitJsonAttributes = false,
        string? recordId = null,
        string? traceFacet = null)
    {
        var summary = field.Meaning is { Length: > 0 } meaning
            ? meaning
            : $"One {HumanizedSingularNestedFieldName(field.Name)} entry carried by {ownerName}.";
        var children = field.NestedFields ?? [];
        IReadOnlyList<string> traceMarks = recordId is { Length: > 0 }
            ? [SyncNaming.ImplementsLine(recordId, traceFacet)]
            : [];

        lines.AddRange(SyncNaming.RenderDataClass(
            new SyncNaming.DataClassSpec(
                visibility,
                field.NestedTypeName!,
                summary,
                traceMarks,
                NestedFieldPropertiesOf(children, emitJsonAttributes)),
            indent));
    }

    /// <summary>The documented properties of one hoisted nested field type: one property per carried field in field order, each property name deduped among its siblings, each constructor parameter in camelCase, each meaning taken from the field or composed from its humanized name when the field states none, and each carried nested type named by its hoisted type name.</summary>
    /// <param name="fields">The fields the hoisted type carries, in record order.</param>
    /// <param name="emitJsonAttributes">When true, every property carries explicit <c>JsonPropertyName</c> and <c>JsonInclude</c> attributes for JSONB stability.</param>
    /// <returns>The data class properties, in field order.</returns>
    private static List<SyncNaming.DataClassProperty> NestedFieldPropertiesOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        bool emitJsonAttributes)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<SyncNaming.DataClassProperty>(fields.Count);

        foreach (var field in fields)
        {
            var propertyName = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var parameterName = SyncNaming.Camel(propertyName);

            if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
            {
                parameterName = "_" + parameterName;
            }

            parameterName = SyncNaming.EscapeIdentifier(parameterName);
            var meaning = field.Meaning is { Length: > 0 } fieldMeaning
                ? fieldMeaning
                : $"The {HumanizedNestedFieldName(field.Name)}.";
            IReadOnlyList<string>? attributes = emitJsonAttributes
                ? [$"[JsonPropertyName(\"{SyncNaming.EscapeLiteral(field.Name)}\")]", "[JsonInclude]"]
                : null;

            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                HoistedNestedTypeOf(field),
                meaning,
                attributes));
        }

        return properties;
    }

    /// <summary>The rendered type of one carried field in its hoisted holder: the hoisted type name of the nested type it carries, as a list element when the field is a list of rows and with its trailing nullable mark kept, or its declared type unchanged when it carries no nested type.</summary>
    /// <param name="field">The field to render the type of.</param>
    /// <returns>The rendered field type text.</returns>
    private static string HoistedNestedTypeOf(DomainEventsRenderer.DomainEventField field)
    {
        if (field.NestedFields is null
            || field.NestedTypeName is not { Length: > 0 } nestedName
            || !field.CSharpType.Contains(nestedName, StringComparison.Ordinal))
        {
            return field.CSharpType;
        }

        var nullable = field.CSharpType.EndsWith('?') ? "?" : "";

        return field.CSharpType.Contains("IReadOnlyList<", StringComparison.Ordinal)
            ? $"IReadOnlyList<{nestedName}>{nullable}"
            : nestedName + nullable;
    }

    /// <summary>The field name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The field name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string HumanizedNestedFieldName(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>The singular field name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The list field name as written.</param>
    /// <returns>The humanized singular name text.</returns>
    private static string HumanizedSingularNestedFieldName(string name) => HumanizedNestedFieldName(SyncNaming.Singular(name));

    /// <summary>Every field of a record, with the nested fields of each object or list row field following the field that carries them.</summary>
    /// <param name="fields">The typed fields the record declares.</param>
    /// <returns>The fields and their nested fields, in record order.</returns>
    private static IEnumerable<DomainEventsRenderer.DomainEventField> AllFieldsOf(IReadOnlyList<DomainEventsRenderer.DomainEventField> fields)
    {
        foreach (var field in fields)
        {
            yield return field;

            if (field.NestedFields is not null)
            {
                foreach (var nested in AllFieldsOf(field.NestedFields))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Whether a rendered field type writes the given simple type name.</summary>
    /// <param name="typeText">The rendered C# type text.</param>
    /// <param name="simpleName">The simple type name to find.</param>
    /// <returns>True when the type text holds the name as one word.</returns>
    internal static bool HoldsFieldType(string typeText, string simpleName)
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

    /// <summary>
    ///     Reads the <c>&lt;ProjectReference&gt;</c> targets declared by any <c>*.csproj</c>
    ///     file directly inside <paramref name="projectFolder" />, returning <c>null</c> when no
    ///     <c>.csproj</c> exists on disk there.
    /// </summary>
    /// <param name="projectFolder">The project directory to inspect.</param>
    /// <returns>The resolved referenced project directories and project names, or null when no <c>.csproj</c> exists.</returns>
    internal static (HashSet<string> Directories, HashSet<string> ProjectNames)? ReferencedProjectsOf(string projectFolder)
    {
        if (projectFolder.Length == 0 || !Directory.Exists(projectFolder))
        {
            return null;
        }

        List<string> projectFiles;

        try
        {
            projectFiles = Directory.EnumerateFiles(projectFolder, "*.csproj", SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        if (projectFiles.Count == 0)
        {
            return null;
        }

        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var projectFile in projectFiles)
        {
            XDocument document;

            try
            {
                document = XDocument.Load(projectFile);
            }
            catch (Exception exception) when (exception is System.Xml.XmlException or IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var folder = Path.GetDirectoryName(projectFile) ?? projectFile;

            foreach (var element in document.Descendants())
            {
                if (!string.Equals(element.Name.LocalName, "ProjectReference", StringComparison.Ordinal))
                {
                    continue;
                }

                var include = element.Attribute("Include")?.Value;

                if (include is not { Length: > 0 })
                {
                    continue;
                }

                try
                {
                    var fullProject = Path.GetFullPath(Path.Combine(folder, include.Replace('\\', Path.DirectorySeparatorChar)));
                    var targetDir = Path.GetDirectoryName(fullProject)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    var targetName = Path.GetFileNameWithoutExtension(fullProject);

                    if (targetDir is { Length: > 0 })
                    {
                        directories.Add(targetDir);
                    }

                    if (targetName is { Length: > 0 })
                    {
                        names.Add(targetName);
                    }
                }
                catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
                {
                    // Skip malformed ProjectReference paths.
                }
            }
        }

        return (directories, names);
    }

    /// <summary>Per-model cache of scanned non-generated and generated type declarations keyed by module and contracts folder paths.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, ConcurrentDictionary<string, ModuleTypeIndex>> ModuleTypeCache = new();

    /// <summary>Per-model cache of normalized source-tree paths, shared by the module type index and the Marten repositories renderer.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, NormalizedSourceTreesCache> NormalizedSourceTreesCacheByModel = new();

    /// <summary>A hand-written <c>[MessageContract]</c> declaration discovered in non-generated C# source files.</summary>
    /// <param name="TypeName">The simple C# type name declaring the attribute.</param>
    /// <param name="Namespace">The enclosing C# namespace.</param>
    /// <param name="Version">The declared contract version, defaulting to 1 when omitted.</param>
    internal sealed record MessageContractDeclaration(string TypeName, string Namespace, int Version);

    /// <summary>Indexed top-level C# type declarations discovered across a module folder and its contracts folder.</summary>
    /// <param name="ExactDeclared">Exact type-name to namespace map for non-generated files.</param>
    /// <param name="InsensitiveDeclared">Case-insensitive type-name to actual name and namespace map for non-generated files.</param>
    /// <param name="ExactGenerated">Exact type-name to namespace map for <c>*.generated.cs</c> files.</param>
    /// <param name="InsensitiveGenerated">Case-insensitive type-name to actual name and namespace map for <c>*.generated.cs</c> files.</param>
    /// <param name="MessageContracts">Case-insensitive contract-name to hand-written type declaration map for non-generated files.</param>
    /// <param name="DomainEvents">Case-insensitive domain-event record identifier to hand-written type name and namespace map for non-generated files.</param>
    /// <param name="ContractEvents">Case-insensitive contract-event record identifier to hand-written type name and namespace map for non-generated files carrying both <c>&lt;implements&gt;</c> and <c>[MessageContract]</c>.</param>
    /// <param name="HasCode">Whether either folder exists on disk or holds parsed source trees.</param>
    private sealed record ModuleTypeIndex(
        Dictionary<string, string> ExactDeclared,
        Dictionary<string, (string TypeName, string Namespace)> InsensitiveDeclared,
        Dictionary<string, string> ExactGenerated,
        Dictionary<string, (string TypeName, string Namespace)> InsensitiveGenerated,
        Dictionary<string, MessageContractDeclaration> MessageContracts,
        Dictionary<string, (string TypeName, string Namespace)> DomainEvents,
        Dictionary<string, (string TypeName, string Namespace)> ContractEvents,
        bool HasCode);

    /// <summary>
    ///     The normalized source-tree paths of one <see cref="ProjectModel" />: a lookup by
    ///     normalized path and the source trees in ordinal file-path order, built once per
    ///     source-tree set and shared by the module type index and the Marten repositories
    ///     renderer, so no module scan repeats the sort or the path normalization.
    /// </summary>
    internal sealed class NormalizedSourceTreesCache
    {
        /// <summary>Gets or sets the source-tree set the normalized paths were built from.</summary>
        internal IReadOnlyDictionary<string, SyntaxTree>? SourceTrees { get; set; }

        /// <summary>Gets or sets the count of the source-tree set when the normalized paths were built.</summary>
        internal int SourceCount { get; set; } = -1;

        /// <summary>Gets or sets the normalized source-tree lookup by full path, matching paths case-insensitively.</summary>
        internal Dictionary<string, SyntaxTree> Lookup { get; set; } = [];

        /// <summary>Gets or sets the normalized source-tree entries in ordinal file-path order.</summary>
        internal List<(string NormalizedPath, SyntaxTree Tree)> SortedEntries { get; set; } = [];
    }

    /// <summary>
    ///     Resolves a nested folder path from <paramref name="root" /> by matching each existing
    ///     directory segment case-insensitively when an exact-cased folder does not exist.
    /// </summary>
    /// <param name="root">The base directory path.</param>
    /// <param name="segments">The relative path segments to walk.</param>
    /// <returns>The resolved path.</returns>
    internal static string ResolveCaseInsensitivePath(string root, params string[] segments)
    {
        var current = root;

        for (var index = 0; index < segments.Length; index++)
        {
            var segment = segments[index];

            if (segment.Length == 0)
            {
                continue;
            }

            var exact = Path.Combine(current, segment);

            if (Directory.Exists(exact))
            {
                current = exact;
                continue;
            }

            if (!Directory.Exists(current))
            {
                for (var remaining = index; remaining < segments.Length; remaining++)
                {
                    if (segments[remaining].Length > 0)
                    {
                        current = Path.Combine(current, segments[remaining]);
                    }
                }

                break;
            }

            string? matched = null;

            try
            {
                matched = Directory.EnumerateDirectories(current)
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .FirstOrDefault(path => string.Equals(Path.GetFileName(path), segment, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Keep exact fallback when directory listing fails.
            }

            current = matched ?? exact;
        }

        return current;
    }

    /// <summary>
    ///     Finds the declared namespace of a hand-written <c>record</c>, <c>class</c>, <c>struct</c>,
    ///     or <c>interface</c> in non-<c>*.generated.cs</c> files under <paramref name="moduleFolder" />
    ///     or <paramref name="contractsFolder" />.
    /// </summary>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="typeName">The C# type name to locate.</param>
    /// <returns>The declared namespace when found; otherwise null.</returns>
    internal static string? FindDeclaredTypeNamespace(string moduleFolder, string? contractsFolder, string typeName) =>
        FindDeclaredTypeNamespace(model: null, moduleFolder, contractsFolder, typeName, ignoreCase: false);

    /// <summary>
    ///     Finds the declared namespace of a hand-written <c>record</c>, <c>class</c>, <c>struct</c>,
    ///     or <c>interface</c> in non-<c>*.generated.cs</c> files under <paramref name="moduleFolder" />
    ///     or <paramref name="contractsFolder" />, cached per <see cref="ProjectModel" />.
    /// </summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="typeName">The C# type name to locate.</param>
    /// <param name="ignoreCase">Whether to match <paramref name="typeName" /> case-insensitively.</param>
    /// <returns>The declared namespace when found; otherwise null.</returns>
    internal static string? FindDeclaredTypeNamespace(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string typeName,
        bool ignoreCase = false) =>
        FindDeclaredType(model, moduleFolder, contractsFolder, typeName, ignoreCase)?.Namespace;

    /// <summary>
    ///     Finds the actual declared C# type name and namespace of a hand-written type in
    ///     non-<c>*.generated.cs</c> files under <paramref name="moduleFolder" /> or
    ///     <paramref name="contractsFolder" />, cached per <see cref="ProjectModel" />.
    /// </summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="typeName">The C# type name to locate.</param>
    /// <param name="ignoreCase">Whether to match <paramref name="typeName" /> case-insensitively.</param>
    /// <returns>The actual declared type name and namespace when found; otherwise null.</returns>
    internal static (string TypeName, string Namespace)? FindDeclaredType(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string typeName,
        bool ignoreCase = false)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        if (index.ExactDeclared.TryGetValue(typeName, out var exactNs))
        {
            return (typeName, exactNs);
        }

        if (ignoreCase && index.InsensitiveDeclared.TryGetValue(typeName, out var insensitive))
        {
            return insensitive;
        }

        return null;
    }

    /// <summary>
    ///     Finds a hand-written type in non-<c>*.generated.cs</c> files under
    ///     <paramref name="contractsFolder" /> or <paramref name="moduleFolder" /> that
    ///     declares <c>[MessageContract("<paramref name="contractName" />", ...)]</c>,
    ///     matched case-insensitively and cached per <see cref="ProjectModel" />.
    /// </summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="contractName">The stable message contract name to locate.</param>
    /// <returns>The declared type name, namespace, and version when found; otherwise null.</returns>
    internal static MessageContractDeclaration? FindDeclaredMessageContract(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string contractName)
    {
        if (string.IsNullOrWhiteSpace(contractName))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        return index.MessageContracts.TryGetValue(contractName, out var declaration)
            ? declaration
            : null;
    }

    /// <summary>
    ///     Finds the declared C# type name and namespace of a hand-written contract event in
    ///     non-<c>*.generated.cs</c> files carrying both <c>[MessageContract]</c> and
    ///     <c>&lt;implements&gt;<paramref name="recordId" />&lt;/implements&gt;</c>, matched
    ///     case-insensitively and cached per <see cref="ProjectModel" />.
    /// </summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="recordId">The module-event or integration-event record identifier to locate.</param>
    /// <returns>The declared type name and namespace when found; otherwise null.</returns>
    internal static (string TypeName, string Namespace)? FindDeclaredContractEvent(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string recordId)
    {
        if (string.IsNullOrWhiteSpace(recordId))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        return index.ContractEvents.TryGetValue(recordId, out var declared)
            ? declared
            : null;
    }

    /// <summary>
    ///     Finds the declared C# type name and namespace of a hand-written domain event in
    ///     non-<c>*.generated.cs</c> files under <paramref name="moduleFolder" /> carrying
    ///     <c>&lt;implements&gt;<paramref name="recordId" />&lt;/implements&gt;</c>, matched
    ///     case-insensitively and cached per <see cref="ProjectModel" />.
    /// </summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="recordId">The domain-event record identifier to locate.</param>
    /// <returns>The declared type name and namespace when found; otherwise null.</returns>
    internal static (string TypeName, string Namespace)? FindDeclaredDomainEvent(
        ProjectModel? model,
        string moduleFolder,
        string recordId)
    {
        if (string.IsNullOrWhiteSpace(moduleFolder) || string.IsNullOrWhiteSpace(recordId))
        {
            return null;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder: null);

        return index.DomainEvents.TryGetValue(recordId, out var declared)
            ? declared
            : null;
    }

    /// <summary>
    ///     Resolves the C# type name and namespace of a <c>domain-event/*</c> record, preferring
    ///     a hand-written type in <paramref name="moduleFolder" /> declaring
    ///     <c>&lt;implements&gt;<paramref name="recordId" />&lt;/implements&gt;</c>, then a
    ///     hand-written type matching the default name, and finally <paramref name="fallbackNamespace" />.
    /// </summary>
    /// <param name="model">The optional built project model whose source trees and cache are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="recordId">The domain-event record identifier.</param>
    /// <param name="aggregate">The aggregate name segment in kebab-case.</param>
    /// <param name="eventName">The event name segment in kebab-case.</param>
    /// <param name="fallbackNamespace">The fallback namespace when no hand-written declaration exists.</param>
    /// <returns>The resolved C# type name and namespace.</returns>
    internal static (string TypeName, string Namespace) ResolveDomainEventType(
        ProjectModel? model,
        string moduleFolder,
        string recordId,
        string aggregate,
        string eventName,
        string fallbackNamespace)
    {
        if (FindDeclaredDomainEvent(model, moduleFolder, recordId) is { } declared)
        {
            return declared;
        }

        var defaultType = DomainEventsRenderer.TypeNameOf(aggregate, eventName);
        var declaredNs = FindDeclaredTypeNamespace(model, moduleFolder, ResolveContractsFolder(moduleFolder), defaultType);

        return (defaultType, declaredNs ?? fallbackNamespace);
    }

    /// <summary>Whether any <c>*.generated.cs</c> file on disk under <paramref name="moduleFolder" /> or <paramref name="contractsFolder" /> declares <paramref name="typeName" />.</summary>
    /// <param name="model">The optional built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="typeName">The C# type name to locate.</param>
    /// <param name="ignoreCase">Whether to match <paramref name="typeName" /> case-insensitively.</param>
    /// <returns>True when a generated file on disk declares the type; otherwise false.</returns>
    internal static bool HasGeneratedTypeOnDisk(
        ProjectModel? model,
        string moduleFolder,
        string? contractsFolder,
        string typeName,
        bool ignoreCase = false)
    {
        if (string.IsNullOrWhiteSpace(typeName))
        {
            return false;
        }

        var index = GetModuleTypeIndex(model, moduleFolder, contractsFolder);

        return index.ExactGenerated.ContainsKey(typeName)
            || (ignoreCase && index.InsensitiveGenerated.ContainsKey(typeName));
    }

    /// <summary>Whether the module or contracts directory exists on disk or holds parsed source trees.</summary>
    /// <param name="model">The optional built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <returns>True when source folders or source trees exist for the module; otherwise false.</returns>
    internal static bool HasModuleCode(ProjectModel? model, string moduleFolder, string? contractsFolder) =>
        GetModuleTypeIndex(model, moduleFolder, contractsFolder).HasCode;

    /// <summary>
    ///     Whether a use-case message type exists either as a hand-written type (matched
    ///     case-insensitively) or as a generated message emitted by <c>use-case-messages</c>
    ///     (and optionally already present in a <c>*.generated.cs</c> file on disk).
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="useCase">The use-case record.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <param name="messageName">The expected message type name.</param>
    /// <param name="includeGeneratedOnDisk">Whether existing <c>*.generated.cs</c> files on disk satisfy the check when <c>use-case-messages</c> is absent.</param>
    /// <returns>True when the message type exists or will be emitted; otherwise false.</returns>
    internal static bool UseCaseMessageExists(
        ProjectModel model,
        Record useCase,
        string module,
        string moduleFolder,
        string? contractsFolder,
        string messageName,
        bool includeGeneratedOnDisk = false)
    {
        if (FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true) is not null)
        {
            return true;
        }

        if (UseCaseMessagesRenderer.WillEmitMessage(model, useCase, module, messageName))
        {
            return true;
        }

        return includeGeneratedOnDisk
            && HasGeneratedTypeOnDisk(model, moduleFolder, contractsFolder, messageName, ignoreCase: true);
    }

    /// <summary>Gets the normalized source-tree paths of <paramref name="model" />, building them once per source-tree set.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The normalized source-tree lookup and entries in ordinal file-path order.</returns>
    internal static NormalizedSourceTreesCache GetNormalizedSourceTrees(ProjectModel model)
    {
        var cache = NormalizedSourceTreesCacheByModel.GetOrCreateValue(model);
        var sourceTrees = model.SourceTrees;

        if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
        {
            lock (cache)
            {
                if (!ReferenceEquals(cache.SourceTrees, sourceTrees) || cache.SourceCount != sourceTrees.Count)
                {
                    var lookup = new Dictionary<string, SyntaxTree>(sourceTrees.Count, StringComparer.OrdinalIgnoreCase);
                    var sortedEntries = new List<(string NormalizedPath, SyntaxTree Tree)>(sourceTrees.Count);

                    foreach (var (file, tree) in sourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                    {
                        var normalized = Path.IsPathFullyQualified(file)
                            ? Path.GetFullPath(file)
                            : file.Replace('/', Path.DirectorySeparatorChar);
                        lookup.TryAdd(normalized, tree);
                        sortedEntries.Add((normalized, tree));
                    }

                    cache.SourceTrees = sourceTrees;
                    cache.SourceCount = sourceTrees.Count;
                    cache.Lookup = lookup;
                    cache.SortedEntries = sortedEntries;
                }
            }
        }

        return cache;
    }

    /// <summary>Gets or builds the module type index, cached on <paramref name="model" /> when supplied.</summary>
    /// <param name="model">The optional built project model.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <returns>The scanned <see cref="ModuleTypeIndex" />.</returns>
    private static ModuleTypeIndex GetModuleTypeIndex(ProjectModel? model, string moduleFolder, string? contractsFolder)
    {
        if (model is null || CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            return BuildModuleTypeIndex(model, moduleFolder, contractsFolder);
        }

        var cache = ModuleTypeCache.GetOrCreateValue(model);
        var normalizedModule = NormalizeFolderKey(moduleFolder);
        var normalizedContracts = string.IsNullOrWhiteSpace(contractsFolder) ? "" : NormalizeFolderKey(contractsFolder);
        var key = normalizedModule + "|" + normalizedContracts;

        return cache.GetOrAdd(key, _ => BuildModuleTypeIndex(model, moduleFolder, contractsFolder));
    }

    /// <summary>Scans C# files under <paramref name="moduleFolder" /> and <paramref name="contractsFolder" /> using Roslyn.</summary>
    /// <param name="model">The optional built project model whose source trees are reused.</param>
    /// <param name="moduleFolder">The resolved module project directory.</param>
    /// <param name="contractsFolder">The optional Contracts directory.</param>
    /// <returns>The built <see cref="ModuleTypeIndex" />.</returns>
    private static ModuleTypeIndex BuildModuleTypeIndex(ProjectModel? model, string moduleFolder, string? contractsFolder)
    {
        var exactDeclared = new Dictionary<string, string>(StringComparer.Ordinal);
        var insensitiveDeclared = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);
        var exactGenerated = new Dictionary<string, string>(StringComparer.Ordinal);
        var insensitiveGenerated = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);
        var messageContracts = new Dictionary<string, MessageContractDeclaration>(StringComparer.OrdinalIgnoreCase);
        var domainEvents = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);
        var contractEvents = new Dictionary<string, (string TypeName, string Namespace)>(StringComparer.OrdinalIgnoreCase);

        var roots = new List<string>();
        var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hasCode = false;

        void AddRoot(string? candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seenRoots.Add(full))
            {
                roots.Add(full);

                if (Directory.Exists(full))
                {
                    hasCode = true;
                }
            }
        }

        AddRoot(contractsFolder);
        AddRoot(moduleFolder);

        var normalizedSourceTrees = model is null ? null : GetNormalizedSourceTrees(model);
        var treeLookup = normalizedSourceTrees?.Lookup ?? new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase);

        var inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void IndexTree(string filePath, SyntaxTree tree)
        {
            var isGenerated = Path.GetFileName(filePath).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase);
            var root = tree.GetRoot();

            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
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

                var parts = declaration.Ancestors()
                    .OfType<BaseNamespaceDeclarationSyntax>()
                    .Select(space => space.Name.ToString())
                    .Reverse()
                    .Where(part => part.Length > 0)
                    .ToList();

                if (parts.Count == 0)
                {
                    continue;
                }

                var ns = string.Join('.', parts);

                if (isGenerated)
                {
                    exactGenerated.TryAdd(name, ns);
                    insensitiveGenerated.TryAdd(name, (name, ns));
                }
                else
                {
                    exactDeclared.TryAdd(name, ns);
                    insensitiveDeclared.TryAdd(name, (name, ns));

                    var hasMessageContract = TryReadMessageContract(declaration, root, out var contractName, out var version);

                    if (hasMessageContract)
                    {
                        messageContracts.TryAdd(contractName, new MessageContractDeclaration(name, ns, version));
                    }

                    foreach (var mark in MarkReader.Read(declaration))
                    {
                        if (mark.Verb != MarkVerb.Implements || !mark.ProvesImplementation)
                        {
                            continue;
                        }

                        if (mark.RecordId.StartsWith("domain-event/", StringComparison.OrdinalIgnoreCase))
                        {
                            domainEvents.TryAdd(mark.RecordId, (name, ns));
                        }
                        else if (hasMessageContract
                            && (mark.RecordId.StartsWith("module-event/", StringComparison.OrdinalIgnoreCase)
                                || mark.RecordId.StartsWith("integration-event/", StringComparison.OrdinalIgnoreCase)))
                        {
                            contractEvents.TryAdd(mark.RecordId, (name, ns));
                        }
                    }
                }
            }
        }

        foreach (var root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                var full = Path.GetFullPath(file);

                if (IsBuildOutputUnder(root, full) || IsDeletedPath(full) || !inspectedFiles.Add(full))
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

        if (normalizedSourceTrees is not null)
        {
            var rootPrefixes = roots
                .Select(root => root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
                .ToList();

            foreach (var (normalized, tree) in normalizedSourceTrees.SortedEntries)
            {
                if (!Path.IsPathFullyQualified(normalized)
                    || !rootPrefixes.Any(prefix => normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    || IsDeletedPath(normalized))
                {
                    continue;
                }

                if (Path.IsPathFullyQualified(normalized) && !File.Exists(normalized))
                {
                    continue;
                }

                hasCode = true;

                if (!inspectedFiles.Add(normalized))
                {
                    continue;
                }

                IndexTree(normalized, tree);
            }
        }

        return new ModuleTypeIndex(exactDeclared, insensitiveDeclared, exactGenerated, insensitiveGenerated, messageContracts, domainEvents, contractEvents, hasCode);
    }

    /// <summary>Extracts a <c>[MessageContract(name, version)]</c> attribute applied to <paramref name="declaration" />.</summary>
    /// <param name="declaration">The top-level type declaration syntax.</param>
    /// <param name="root">The syntax tree root for resolving local constant references.</param>
    /// <param name="contractName">The resolved contract name.</param>
    /// <param name="version">The resolved contract version, defaulting to 1 when omitted.</param>
    /// <returns>True when a valid <c>[MessageContract]</c> attribute with a non-empty contract name was found; otherwise false.</returns>
    private static bool TryReadMessageContract(
        TypeDeclarationSyntax declaration,
        SyntaxNode root,
        out string contractName,
        out int version)
    {
        contractName = "";
        version = 1;

        foreach (var list in declaration.AttributeLists)
        {
            foreach (var attribute in list.Attributes)
            {
                if (!IsMessageContractAttribute(attribute.Name))
                {
                    continue;
                }

                var arguments = attribute.ArgumentList?.Arguments;

                if (arguments is null || arguments.Value.Count == 0)
                {
                    continue;
                }

                ExpressionSyntax? nameExpr = null;
                ExpressionSyntax? versionExpr = null;
                var positional = 0;

                foreach (var argument in arguments.Value)
                {
                    if (argument.NameEquals is not null)
                    {
                        continue;
                    }

                    if (argument.NameColon is { Name.Identifier.ValueText: var colonName })
                    {
                        if (string.Equals(colonName, "name", StringComparison.Ordinal))
                        {
                            nameExpr = argument.Expression;
                        }
                        else if (string.Equals(colonName, "version", StringComparison.Ordinal))
                        {
                            versionExpr = argument.Expression;
                        }

                        continue;
                    }

                    if (positional == 0)
                    {
                        nameExpr = argument.Expression;
                    }
                    else if (positional == 1)
                    {
                        versionExpr = argument.Expression;
                    }

                    positional++;
                }

                if (nameExpr is not null
                    && TryEvaluateStringConstant(nameExpr, declaration, root, out var resolvedName)
                    && !string.IsNullOrWhiteSpace(resolvedName))
                {
                    contractName = resolvedName;

                    if (versionExpr is not null
                        && TryEvaluateIntConstant(versionExpr, declaration, root, out var resolvedVersion))
                    {
                        version = resolvedVersion;
                    }

                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether <paramref name="name" /> refers to <c>MessageContract</c> or <c>MessageContractAttribute</c>.</summary>
    /// <param name="name">The attribute name syntax.</param>
    /// <returns>True when the simple attribute name matches <c>MessageContract</c>; otherwise false.</returns>
    private static bool IsMessageContractAttribute(NameSyntax name)
    {
        var simple = name switch
        {
            SimpleNameSyntax simpleName => simpleName.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            _ => "",
        };

        return string.Equals(simple, "MessageContract", StringComparison.Ordinal)
            || string.Equals(simple, "MessageContractAttribute", StringComparison.Ordinal);
    }

    /// <summary>Evaluates a string literal, concatenation, or local <c>const string</c> reference in syntax.</summary>
    /// <param name="expression">The attribute argument expression.</param>
    /// <param name="declaration">The enclosing type declaration.</param>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="value">The evaluated string value.</param>
    /// <returns>True when the expression resolved to a constant string; otherwise false.</returns>
    private static bool TryEvaluateStringConstant(
        ExpressionSyntax expression,
        TypeDeclarationSyntax declaration,
        SyntaxNode root,
        out string value)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                value = literal.Token.ValueText;
                return true;

            case BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression):
                if (TryEvaluateStringConstant(binary.Left, declaration, root, out var left)
                    && TryEvaluateStringConstant(binary.Right, declaration, root, out var right))
                {
                    value = left + right;
                    return true;
                }

                break;

            case IdentifierNameSyntax identifier:
                if (FindConstantInitializer(declaration, identifier.Identifier.ValueText) is { } localExpr)
                {
                    return TryEvaluateStringConstant(localExpr, declaration, root, out value);
                }

                break;

            case MemberAccessExpressionSyntax memberAccess:
                if (FindMemberConstantInitializer(root, memberAccess) is { } memberResult)
                {
                    return TryEvaluateStringConstant(memberResult.Initializer, memberResult.Owner, root, out value);
                }

                break;
        }

        value = "";
        return false;
    }

    /// <summary>Evaluates an integer literal or local <c>const int</c> reference in syntax.</summary>
    /// <param name="expression">The attribute argument expression.</param>
    /// <param name="declaration">The enclosing type declaration.</param>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="value">The evaluated integer value.</param>
    /// <returns>True when the expression resolved to a constant integer; otherwise false.</returns>
    private static bool TryEvaluateIntConstant(
        ExpressionSyntax expression,
        TypeDeclarationSyntax declaration,
        SyntaxNode root,
        out int value)
    {
        switch (expression)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.NumericLiteralExpression):
                if (literal.Token.Value is int intVal)
                {
                    value = intVal;
                    return true;
                }

                return int.TryParse(literal.Token.ValueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

            case IdentifierNameSyntax identifier:
                if (FindConstantInitializer(declaration, identifier.Identifier.ValueText) is { } localExpr)
                {
                    return TryEvaluateIntConstant(localExpr, declaration, root, out value);
                }

                break;

            case MemberAccessExpressionSyntax memberAccess:
                if (FindMemberConstantInitializer(root, memberAccess) is { } memberResult)
                {
                    return TryEvaluateIntConstant(memberResult.Initializer, memberResult.Owner, root, out value);
                }

                break;
        }

        value = 0;
        return false;
    }

    /// <summary>Finds the initializer expression of a <c>const</c> field named <paramref name="fieldName" /> inside <paramref name="declaration" />.</summary>
    /// <param name="declaration">The type declaration to search.</param>
    /// <param name="fieldName">The constant field identifier.</param>
    /// <returns>The constant initializer expression when found; otherwise null.</returns>
    private static ExpressionSyntax? FindConstantInitializer(TypeDeclarationSyntax declaration, string fieldName)
    {
        foreach (var field in declaration.Members.OfType<FieldDeclarationSyntax>())
        {
            if (!field.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.ConstKeyword)))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                if (string.Equals(variable.Identifier.ValueText, fieldName, StringComparison.Ordinal))
                {
                    return variable.Initializer?.Value;
                }
            }
        }

        return null;
    }

    /// <summary>Finds the owning type and initializer of a <c>Type.ConstField</c> access within <paramref name="root" />.</summary>
    /// <param name="root">The syntax tree root.</param>
    /// <param name="memberAccess">The member access syntax expression.</param>
    /// <returns>The owning type and initializer when resolved; otherwise null.</returns>
    private static (TypeDeclarationSyntax Owner, ExpressionSyntax Initializer)? FindMemberConstantInitializer(
        SyntaxNode root,
        MemberAccessExpressionSyntax memberAccess)
    {
        var typeName = memberAccess.Expression switch
        {
            IdentifierNameSyntax id => id.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            _ => "",
        };

        if (typeName.Length == 0)
        {
            return null;
        }

        var fieldName = memberAccess.Name.Identifier.ValueText;

        foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (string.Equals(type.Identifier.ValueText, typeName, StringComparison.Ordinal)
                && FindConstantInitializer(type, fieldName) is { } initializer)
            {
                return (type, initializer);
            }
        }

        return null;
    }

    /// <summary>Normalizes a directory path key for type-index cache lookups.</summary>
    /// <param name="folder">The directory path to normalize.</param>
    /// <returns>The normalized full path without a trailing separator.</returns>
    private static string NormalizeFolderKey(string folder) =>
        Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    /// <summary>Whether a file lies under a <c>bin</c> or <c>obj</c> build output folder beneath <paramref name="root" />.</summary>
    /// <param name="root">The root directory path.</param>
    /// <param name="file">The full file path.</param>
    /// <returns>True when any relative path segment is <c>bin</c> or <c>obj</c>; otherwise false.</returns>
    private static bool IsBuildOutputUnder(string root, string file) =>
        Path.GetRelativePath(root, file)
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));

}
#pragma warning restore SA1649
