using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the strongly typed identifier of every aggregate the records declare: one
///     public readonly record struct per aggregate wrapping one GUID value, implementing
///     <c>ITypedId</c> for the shared identifier contract and <c>IParsable</c> for route
///     and query binding. The struct is public so a public Contracts message can name it
///     without an inconsistent accessibility error, whether it sits in the module Domain
///     Identifiers folder or in the aggregate folder of a sibling Contracts project.
///     Every factory turns away the empty GUID value, and the default struct
///     value stays unusable because the constructor is private.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class TypedIdsRenderer
{
    /// <summary>
    ///     Renders one aggregate identifier as C#: a public readonly record struct with a private
    ///     constructor over one GUID value, a <c>New</c> factory that mints a new
    ///     version 7 value, a <c>From</c> factory that turns away the empty value, the
    ///     <c>Parse</c> and <c>TryParse</c> pair the parsable contract requires with
    ///     nullability attributes, and a <c>ToString</c> that writes the value text.
    ///     The struct carries the <c>implements</c> mark of its aggregate identifier with the
    ///     <c>identifier</c> facet. Callers that know the record identifier use the overload
    ///     that takes it; this form reads the name segment when given a full identifier and
    ///     otherwise forms the mark identifier from the name alone.
    /// </summary>
    /// <param name="aggregate">The aggregate name in kebab-case, such as expense, or its full record identifier, such as aggregate/spending.expense.</param>
    /// <param name="namespace">The C# namespace of the synced struct.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string aggregate, string @namespace) =>
        RenderDotnet(AggregateIdOf(aggregate), NameOf(aggregate), @namespace);

    /// <summary>
    ///     Renders one aggregate identifier as C# under the <c>implements</c> mark of its full
    ///     aggregate record identifier with the <c>identifier</c> facet: a public readonly
    ///     record struct with a private constructor over one GUID value, a <c>New</c> factory,
    ///     a <c>From</c> factory that turns away the empty value, the <c>Parse</c> and
    ///     <c>TryParse</c> pair, and a <c>ToString</c> that writes the value text.
    /// </summary>
    /// <param name="aggregateId">The aggregate record identifier, such as aggregate/spending.expense.</param>
    /// <param name="aggregate">The aggregate name in kebab-case, the name segment of the aggregate identifier, such as expense.</param>
    /// <param name="namespace">The C# namespace of the synced struct.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string aggregateId, string aggregate, string @namespace) =>
        RenderGroupedDotnet([(SyncNaming.StripFragment(aggregateId), NameOf(aggregate))], @namespace);

    /// <summary>
    ///     Renders several aggregate identifiers as public readonly record structs in one file
    ///     under one namespace. One aggregate per file is the emitted shape; this grouped form
    ///     renders that single struct through the same lines.
    /// </summary>
    /// <param name="aggregates">The aggregate names in kebab-case, or their full record identifiers.</param>
    /// <param name="namespace">The C# namespace shared by every synced struct.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderGroupedDotnet(string[] aggregates, string @namespace) =>
        RenderGroupedDotnet(aggregates.Select(aggregate => (AggregateIdOf(aggregate), NameOf(aggregate))).ToArray(), @namespace);

    /// <summary>
    ///     Renders several aggregate identifiers as public readonly record structs in one file
    ///     under one namespace, each struct under the <c>implements</c> mark of its aggregate
    ///     record identifier with the <c>identifier</c> facet. One aggregate per file is the
    ///     emitted shape; this grouped form renders that single struct through the same lines.
    /// </summary>
    /// <param name="aggregates">The aggregate record identifiers and aggregate names, in render order.</param>
    /// <param name="namespace">The C# namespace shared by every synced struct.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderGroupedDotnet(IReadOnlyList<(string AggregateId, string Aggregate)> aggregates, string @namespace)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
            "using System;",
            "using System.Diagnostics.CodeAnalysis;",
            $"using {KernelValuesNamespace(@namespace)};",
            "",
            $"namespace {@namespace};",
            "",
        };

        var first = true;

        foreach (var (aggregateId, aggregate) in aggregates)
        {
            if (!first)
            {
                lines.Add("");
            }

            first = false;
            lines.AddRange(StructLines(aggregate, aggregateId));
        }

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The lines of one public readonly record struct over one GUID value, under the implements mark of its aggregate identifier.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case.</param>
    /// <param name="aggregateId">The aggregate record identifier, such as aggregate/spending.expense.</param>
    /// <returns>The struct lines, from its summary comment to its closing brace.</returns>
    private static List<string> StructLines(string aggregate, string aggregateId)
    {
        var name = NameOf(aggregate);
        var pascal = SyncNaming.ModulePascal(name);
        var kebab = Naming.Kebab(name);
        var article = SyncNaming.IndefiniteArticle(kebab);
        var lines = new List<string>
        {
            $"/// <summary>The identifier of the {SyncNaming.EscapeXml(kebab)} aggregate.</summary>",
            SyncNaming.ImplementsLine(aggregateId, "identifier"),
            $"public readonly record struct {pascal}Id : ITypedId, IParsable<{pascal}Id>",
            "{",
            $"    private {pascal}Id(Guid value)",
            "    {",
            "        Value = value;",
            "    }",
            "",
            "    /// <summary>The identifier value.</summary>",
            "    public Guid Value { get; }",
        };

        lines.Add("");
        lines.Add($"    /// <summary>Creates a new {SyncNaming.EscapeXml(kebab)} identifier with a new version 7 GUID value.</summary>");
        lines.Add($"    public static {pascal}Id New() => new(Guid.CreateVersion7());");

        lines.AddRange(
        [
            "",
            $"    /// <summary>Creates {article} {SyncNaming.EscapeXml(kebab)} identifier from its GUID value, turning away the empty value.</summary>",
            "    /// <param name=\"value\">The GUID value.</param>",
            "    /// <exception cref=\"ArgumentException\">The value is empty.</exception>",
            $"    public static {pascal}Id From(Guid value)",
            "    {",
            "        if (value == Guid.Empty)",
            "        {",
            $"            throw new ArgumentException(\"The {SyncNaming.EscapeLiteral(kebab)} identifier is empty.\", nameof(value));",
            "        }",
            "",
            $"        return new {pascal}Id(value);",
            "    }",
            "",
            $"    /// <summary>Parses {article} {SyncNaming.EscapeXml(kebab)} identifier from its text, for route and query binding.</summary>",
            "    /// <param name=\"value\">The identifier text.</param>",
            "    /// <param name=\"provider\">The format provider.</param>",
            $"    public static {pascal}Id Parse(string value, IFormatProvider? provider) =>",
            "        From(Guid.Parse(value));",
            "",
            $"    /// <summary>Tries to parse {article} {SyncNaming.EscapeXml(kebab)} identifier from its text, for route and query binding.</summary>",
            "    /// <param name=\"value\">The identifier text.</param>",
            "    /// <param name=\"provider\">The format provider.</param>",
            "    /// <param name=\"result\">The identifier when the text is a non-empty GUID.</param>",
            "    /// <returns>True when the text is a non-empty GUID.</returns>",
            $"    public static bool TryParse([NotNullWhen(true)] string? value, IFormatProvider? provider, [MaybeNullWhen(false)] out {pascal}Id result)",
            "    {",
            "        if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)",
            "        {",
            $"            result = new {pascal}Id(parsed);",
            "            return true;",
            "        }",
            "",
            "        result = default;",
            "        return false;",
            "    }",
            "",
            "    /// <inheritdoc />",
            "    public override string ToString() => Value.ToString();",
            "}",
        ]);

        return lines;
    }

    /// <summary>The aggregate name segment of an aggregate name or record identifier: the name segment when the value is a record identifier, otherwise the value unchanged.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case or its full record identifier, such as aggregate/spending.expense.</param>
    /// <returns>The aggregate name in kebab-case.</returns>
    private static string NameOf(string aggregate) =>
        Identifiers.TrySplit(SyncNaming.StripFragment(aggregate), out _, out _, out var name) && name.Length > 0
            ? name
            : aggregate;

    /// <summary>The aggregate record identifier of an aggregate name or record identifier: the bare identifier when the value already is one, otherwise the aggregate identifier formed from the name alone.</summary>
    /// <param name="aggregate">The aggregate name in kebab-case or its full record identifier, such as aggregate/spending.expense.</param>
    /// <returns>The aggregate record identifier for the implements mark.</returns>
    private static string AggregateIdOf(string aggregate)
    {
        var bare = SyncNaming.StripFragment(aggregate);
        return bare.Contains('/') ? bare : $"aggregate/{Naming.Kebab(NameOf(bare))}";
    }

    /// <summary>The Kernel Values namespace of a synced identifier namespace: its root segment with Kernel.Values appended, where the kernel declares ITypedId.</summary>
    /// <param name="namespace">The C# namespace of the synced struct.</param>
    /// <returns>The namespace that declares the shared typed identifier contract.</returns>
    private static string KernelValuesNamespace(string @namespace)
    {
        var root = @namespace.Split('.')[0];
        return root + ".Kernel.Values";
    }

}

/// <summary>The typed identifier part of the sync plan: collects the generated identifier files of the aggregate records.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated typed aggregate identifier files when linked: one public file per aggregate in the sibling Contracts project aggregate folder when the module has one, otherwise one public file per aggregate under its Domain Identifiers folder. A hand-written identifier of one aggregate suppresses only that aggregate file.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectTypedIds(ProjectModel model, SyncTarget target, List<SyncedFile> files)
    {
        var segment = TypedIdSegmentOf(TypedIdsPlacementOf(model, target));
        var eligible = new List<(string Module, string Name, string RecordId)>();

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Aggregate && !record.Derived && record.Module is not null)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module!;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);

            if (PlatformTypeLocator.ResolveKernelTypeNamespace(model, pascal + "Id") is { Length: > 0 })
            {
                continue;
            }

            eligible.Add((module, name, record.Id));
        }

        foreach (var group in eligible.GroupBy(item => item.Module, StringComparer.Ordinal))
        {
            var module = group.Key;
            var moduleFolder = ResolveDotnetFolder(model.Config.Root, target, module);
            var resolvedModule = SyncNaming.ResolveModule(target.Namespace, module);

            if (resolvedModule.EndsWith(".Contracts", StringComparison.Ordinal))
            {
                resolvedModule = resolvedModule[..^".Contracts".Length];
            }
            else if (resolvedModule.EndsWith(".Domain", StringComparison.Ordinal))
            {
                resolvedModule = resolvedModule[..^".Domain".Length];
            }

            if (HasSeparateContractsProject(moduleFolder) || HasSeparateContractsProject(model, module))
            {
                var contractsFolder = ResolveContractsFolder(moduleFolder);

                foreach (var item in group)
                {
                    var plural = Naming.PluralPascal(item.Name);
                    var pascal = SyncNaming.ModulePascal(item.Name);
                    var targetPath = Path.Combine(contractsFolder, plural, $"{pascal}Id.generated.cs");

                    if (!CurrentOptions.BypassSuppression
                        && HandWrittenTypedIdSuppressorOf(
                            model,
                            contractsFolder,
                            pascal + "Id",
                            Path.Combine(contractsFolder, plural, $"{pascal}Id.cs"),
                            Path.Combine(contractsFolder, plural, "Identifiers", $"{pascal}Id.cs")) is { } suppressor)
                    {
                        RecordAudit(new SyncAuditEntry(
                            target.Kind,
                            module,
                            item.RecordId,
                            RelativeTo(model.Config.Root, targetPath),
                            "suppressed",
                            suppressor.Path is { } suppressorPath ? RelativeTo(model.Config.Root, suppressorPath) : null,
                            suppressor.Trigger,
                            $"Hand-written typed identifier '{pascal}Id' suppresses the generated identifier file."));
                        continue;
                    }

                    files.Add(new SyncedFile(
                        targetPath,
                        TypedIdsRenderer.RenderDotnet(item.RecordId, item.Name, resolvedModule + ".Contracts")));
                }

                continue;
            }

            foreach (var item in group)
            {
                var plural = Naming.PluralPascal(item.Name);
                var pascal = SyncNaming.ModulePascal(item.Name);
                var folder = Path.Combine(moduleFolder, segment, plural, "Identifiers");
                var targetPath = Path.Combine(folder, $"{pascal}Id.generated.cs");

                if (!CurrentOptions.BypassSuppression
                    && HandWrittenTypedIdSuppressorOf(
                        model,
                        Path.Combine(moduleFolder, segment),
                        pascal + "Id",
                        Path.Combine(moduleFolder, segment, plural, "Identifiers", $"{pascal}Id.cs"),
                        Path.Combine(moduleFolder, segment, plural, $"{pascal}Id.cs")) is { } suppressor)
                {
                    RecordAudit(new SyncAuditEntry(
                        target.Kind,
                        module,
                        item.RecordId,
                        RelativeTo(model.Config.Root, targetPath),
                        "suppressed",
                        suppressor.Path is { } suppressorPath ? RelativeTo(model.Config.Root, suppressorPath) : null,
                        suppressor.Trigger,
                        $"Hand-written typed identifier '{pascal}Id' suppresses the generated identifier file."));
                    continue;
                }

                var identifierNamespace = $"{resolvedModule}.{segment}.{plural}.Identifiers";

                files.Add(new SyncedFile(
                    targetPath,
                    TypedIdsRenderer.RenderDotnet(item.RecordId, item.Name, identifierNamespace)));
            }
        }
    }

    /// <summary>The hand-written suppressor of one generated typed identifier, if one stands: a hand-written file at one candidate path, or a non-generated declaration of the type under the search root. Generated files from an earlier sync are the standard itself, not an override, and files deleted in the active adoption pass never suppress.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="searchRoot">The folder scanned for a hand-written declaration: the Contracts project folder, or the Domain segment folder of the module.</param>
    /// <param name="typeName">The typed identifier type name, such as LoanId.</param>
    /// <param name="candidatePaths">The hand-written candidate file paths of this one aggregate.</param>
    /// <returns>The suppressing file path and trigger, or null when no hand-written file suppresses the identifier.</returns>
    private static (string? Path, string Trigger)? HandWrittenTypedIdSuppressorOf(ProjectModel model, string searchRoot, string typeName, params string[] candidatePaths)
    {
        foreach (var candidate in candidatePaths)
        {
            if (File.Exists(candidate) && !IsDeletedPath(candidate))
            {
                return (candidate, "file-name");
            }
        }

        if (FindDeclaredTypeNamespace(model, searchRoot, null, typeName) is { Length: > 0 })
        {
            return DeclaredTypedIdSuppressorOf(searchRoot, typeName);
        }

        return null;
    }

    /// <summary>The suppressor of one declared typed identifier when a non-generated file under the search root declares its type: the declaring file, partial when any declaration of the type carries <c>partial</c>.</summary>
    /// <param name="searchRoot">The folder scanned for the declaration.</param>
    /// <param name="typeName">The typed identifier type name.</param>
    /// <returns>The declaring file path and trigger; a null path with a non-partial trigger when the index saw the declaration but no readable file stands.</returns>
    private static (string? Path, string Trigger) DeclaredTypedIdSuppressorOf(string searchRoot, string typeName)
    {
        string? foundPath = null;
        var partial = false;

        if (Directory.Exists(searchRoot))
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(searchRoot, "*.cs", SearchOption.AllDirectories)
                             .OrderBy(path => path, StringComparer.Ordinal))
                {
                    if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                        || IsDeletedPath(file))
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

                    foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
                    {
                        if (declaration.Parent is TypeDeclarationSyntax
                            || !string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        foundPath ??= file;
                        partial |= declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return (foundPath, partial ? "partial-companion" : "non-partial-type");
            }
        }

        return (foundPath, partial ? "partial-companion" : "non-partial-type");
    }
}
#pragma warning restore SA1402
