using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the compile-checked stored contract catalog: one entry per aggregate
///     record the model holds, naming the aggregate record and its stored type as a
///     <c>typeof(T)</c> reference. The catalog resolves no type by reflection string
///     name, so a renamed or missing aggregate type fails compilation of the catalog
///     instead of failing a harness run at runtime.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
/// <follows>litespec/core/principles#keep-one-authored-source</follows>
static class StoredContractsRenderer
{
    /// <summary>One stored contract: an aggregate record and the stored type it determines.</summary>
    /// <param name="RecordId">The aggregate record identifier.</param>
    /// <param name="TypeName">The stored aggregate type name, such as Copy.</param>
    /// <param name="NamespaceName">The namespace the stored type lives in.</param>
    /// <param name="Module">The module name in kebab-case.</param>
    public sealed record StoredContractSpec(string RecordId, string TypeName, string NamespaceName, string Module);

    /// <summary>One generated stored contract file: its file name and its C# text.</summary>
    /// <param name="FileName">The generated file name, such as StoredContractCatalog.generated.cs.</param>
    /// <param name="Content">The file text with LF line endings.</param>
    public sealed record GeneratedFile(string FileName, string Content);

    /// <summary>
    ///     Renders the stored contract entry type as C#: the unified header and the
    ///     sealed entry class holding one aggregate record identifier and the
    ///     stored type it determines.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced entry.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderEntryDotnet(string @namespace)
    {
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            "StoredContractEntry",
            "One stored contract: the aggregate record and the stored type it determines.",
            ["/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>"],
            [
                new("RecordId", "recordId", "string", "The aggregate record identifier."),
                new("StoredType", "storedType", "Type", "The stored aggregate type."),
            ]));
        var usings = SyncNaming.TrimUsings(["System"], string.Join('\n', classLines), @namespace);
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

    /// <summary>
    ///     Renders the stored contract catalog as C#: the header and one generated
    ///     static catalog class holding one entry per stored contract in record
    ///     identifier order, with the stored type list derived from the same
    ///     entries. Every type reference is a qualified <c>typeof(T)</c> in the
    ///     entry list, never a reflection string name.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced catalog.</param>
    /// <param name="contracts">The stored contracts, in any order.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderCatalogDotnet(string @namespace, IReadOnlyList<StoredContractSpec> contracts)
    {
        var planned = contracts
            .Where(contract => contract.TypeName.Length > 0 && contract.NamespaceName.Length > 0)
            .OrderBy(contract => contract.RecordId, StringComparer.Ordinal)
            .ToList();

        var body = new List<string>
        {
            "/// <summary>The compile-checked catalog of every stored aggregate type the records determine.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "public static class StoredContractCatalog",
            "{",
            "    /// <summary>Every stored contract, in aggregate record identifier order.</summary>",
        };

        if (planned.Count == 0)
        {
            body.Add("    public static readonly IReadOnlyList<StoredContractEntry> Entries = [];");
        }
        else
        {
            body.Add("    public static readonly IReadOnlyList<StoredContractEntry> Entries =");
            body.Add("    [");

            foreach (var contract in planned)
            {
                body.Add($"        new StoredContractEntry(\"{SyncNaming.EscapeLiteral(contract.RecordId)}\", typeof({QualifiedOf(contract)})),");
            }

            body.Add("    ];");
        }

        body.Add("");
        body.Add("    /// <summary>Every stored aggregate type, in aggregate record identifier order.</summary>");
        body.Add("    public static readonly IReadOnlyList<Type> StoredTypes = Entries.Select(entry => entry.StoredType).ToList();");
        body.Add("}");

        var usings = SyncNaming.TrimUsings(
            ["System", "System.Collections.Generic", "System.Linq"],
            string.Join('\n', body),
            @namespace);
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
        lines.AddRange(body);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>Renders one stored contract file set as C#: the entry file and the catalog file in the same namespace.</summary>
    /// <param name="namespace">The C# namespace of the synced file set.</param>
    /// <param name="contracts">The stored contracts, in any order.</param>
    /// <returns>The entry file and the catalog file, in that order.</returns>
    public static IReadOnlyList<GeneratedFile> RenderDotnetFiles(string @namespace, IReadOnlyList<StoredContractSpec> contracts) =>
        [
            new("StoredContractEntry.generated.cs", RenderEntryDotnet(@namespace)),
            new("StoredContractCatalog.generated.cs", RenderCatalogDotnet(@namespace, contracts)),
        ];

    /// <summary>The fully qualified type reference of one stored contract.</summary>
    /// <param name="contract">The stored contract.</param>
    /// <returns>The qualified type name.</returns>
    private static string QualifiedOf(StoredContractSpec contract) => $"{contract.NamespaceName}.{contract.TypeName}";

    /// <summary>The module namespace base of one stored contract catalog target namespace.</summary>
    /// <param name="targetNamespace">The configured sync target namespace pattern.</param>
    /// <param name="module">The module name in kebab-case.</param>
    /// <returns>The resolved module namespace prefix.</returns>
    internal static string ModuleNamespaceBaseOf(string targetNamespace, string module) =>
        SyncNaming.HasModulePlaceholder(targetNamespace)
            ? SyncNaming.ResolveModule(targetNamespace, module)
            : targetNamespace.Split('.')[0] + "." + SyncNaming.ModulePascal(module);
}

/// <summary>The stored contracts part of the sync plan: collects the generated stored contract files per target, one file per primary type.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated stored-contract catalog files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectStoredContracts(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors)
    {
        var specs = new List<StoredContractsRenderer.StoredContractSpec>();

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is { Length: > 0 })
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module!;
            var moduleNamespace = StoredContractsRenderer.ModuleNamespaceBaseOf(target.Namespace, module);
            var namespaceName = moduleNamespace + ".Domain." + Naming.PluralPascal(name);

            specs.Add(new StoredContractsRenderer.StoredContractSpec(
                record.Id,
                SyncNaming.ModulePascal(name),
                namespaceName,
                module));
        }

        if (specs.Count == 0)
        {
            return;
        }

        var folder = Combine(model.Config.Root, SyncNaming.ResolveModule(target.Path, "").TrimEnd('.', '/'));
        var catalogNamespace = SyncNaming.ResolveModule(target.Namespace, "").TrimEnd('.');

        // The default derived target strips its module placeholder and resolves
        // to a bare product folder. Inside a real solution that folder holds no
        // project, so the catalog belongs to no assembly: skip cleanly instead
        // of creating a stray folder. An explicitly configured target stands
        // as configured and always emits.
        if (SyncNaming.HasModulePlaceholder(target.Path) && !HasProjectFile(folder) && HasApiProjectFiles(model.Config.Root))
        {
            return;
        }

        foreach (var rendered in StoredContractsRenderer.RenderDotnetFiles(catalogNamespace, specs))
        {
            files.Add(new SyncedFile(Path.Combine(folder, rendered.FileName), rendered.Content));
        }
    }

    /// <summary>Whether the repository holds any project file under its api folder, outside build output folders.</summary>
    /// <param name="root">The consumer root.</param>
    /// <returns>True when a csproj file stands under the api folder; otherwise false.</returns>
    private static bool HasApiProjectFiles(string root)
    {
        var api = Path.Combine(root, "apps", "api");

        if (!Directory.Exists(api))
        {
            return false;
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(api, "*.csproj", SearchOption.AllDirectories))
            {
                var segments = Path.GetRelativePath(api, file).Split(
                    [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                    StringSplitOptions.RemoveEmptyEntries);

                if (!segments.Any(segment => segment is "bin" or "obj"))
                {
                    return true;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return false;
    }
}
#pragma warning restore SA1402
