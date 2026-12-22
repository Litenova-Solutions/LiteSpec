using System.Collections.Concurrent;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Code;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Readers.Dotnet.Backend;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static LiteSpec.Cli.Model.Checks.RecordEntries;

namespace LiteSpec.Cli.Model.Checks.Implementation.Handlers;

/// <summary>The message field checks: every command or query type carries the fields its use case input names or implies, and every result type carries the fields its output names or implies.</summary>
/// <follows>litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification</follows>
/// <follows>litespec/core/use-cases#type-every-output-field</follows>
/// <follows>litespec/core/language#resolve-every-identifier-citation</follows>
internal static class MessageFieldChecks
{
    /// <summary>Reads message, result and helper types from the backend source: the trees the model already parsed, one declaration index per file, safe to read from parallel checks.</summary>
    internal sealed class MessageSource
    {
        /// <summary>The loaded project model that names the backend roots.</summary>
        readonly ProjectModel model;

        /// <summary>The backend roots the type files are searched under.</summary>
        readonly IReadOnlyList<string> roots;

        /// <summary>The parsed trees by file path, shared by parallel checks.</summary>
        readonly ConcurrentDictionary<string, SyntaxTree> trees = new(StringComparer.Ordinal);

        /// <summary>Every type declaration by file and simple type name, built once per file.</summary>
        readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<TypeDeclarationSyntax>>> declarationsByFile =
            new(StringComparer.Ordinal);

        /// <summary>The files that failed to read or parse.</summary>
        readonly ConcurrentDictionary<string, byte> unreadable = new(StringComparer.Ordinal);

        /// <summary>The declaring files by type stem, built on first use.</summary>
        readonly Lazy<Dictionary<string, IReadOnlyList<string>>> files;

        /// <summary>Initializes a new instance of the <see cref="MessageSource" /> class.</summary>
        /// <param name="model">The loaded project model that names the backend roots.</param>
        internal MessageSource(ProjectModel model)
        {
            this.model = model;
            roots = SourceRoots.BackendRoots(model.Config);
            files = new Lazy<Dictionary<string, IReadOnlyList<string>>>(BuildFilesIndex, LazyThreadSafetyMode.ExecutionAndPublication);
        }

        /// <summary>The primary file declaring the type, or null when missing or ambiguous across non-partial declarations.</summary>
        /// <param name="typeName">The simple type name.</param>
        /// <param name="hintFile">A file in the folder the type sits beside.</param>
        /// <returns>The primary declaring file, or null.</returns>
        internal string? FileOf(string typeName, string hintFile) =>
            FilesOf(typeName, hintFile) is { Count: > 0 } found ? found[0] : null;

        /// <summary>Every file declaring the type: the same folder as the hint first (including partial generated companions), then the backend roots by file stem.</summary>
        /// <param name="typeName">The simple type name.</param>
        /// <param name="hintFile">A file in the folder the type sits beside.</param>
        /// <returns>The declaring files in deterministic order, or empty when missing or ambiguous across non-partial declarations.</returns>
        internal IReadOnlyList<string> FilesOf(string typeName, string hintFile)
        {
            if (typeName.Length == 0)
            {
                return [];
            }

            var beside = new List<string>();

            if (Path.GetDirectoryName(hintFile) is { } folder)
            {
                foreach (var suffix in new[] { ".cs", ".generated.cs" })
                {
                    var candidate = Path.Combine(folder, typeName + suffix);

                    if (File.Exists(candidate) && TypesIn(candidate, typeName).Count > 0)
                    {
                        beside.Add(candidate);
                    }
                }
            }

            files.Value.TryGetValue(typeName, out var indexed);

            if (beside.Count > 0)
            {
                var besideParts = beside.SelectMany(file => TypesIn(file, typeName)).ToList();

                if (!besideParts.Any(part => IsPartial(part.Declared)) || indexed is null || indexed.Count <= beside.Count)
                {
                    return beside;
                }

                var namespaces = NamespacesOf(besideParts);
                var merged = new List<string>(beside);
                var seen = new HashSet<string>(beside, StringComparer.OrdinalIgnoreCase);

                foreach (var candidate in indexed)
                {
                    if (seen.Contains(candidate))
                    {
                        continue;
                    }

                    var candidateParts = TypesIn(candidate, typeName);

                    if (candidateParts.Count > 0
                        && candidateParts.All(part => IsPartial(part.Declared))
                        && (namespaces.Count == 0 || NamespacesOf(candidateParts).Overlaps(namespaces)))
                    {
                        merged.Add(candidate);
                        seen.Add(candidate);
                    }
                }

                return merged;
            }

            if (indexed is null || indexed.Count == 0)
            {
                return [];
            }

            if (indexed.Count == 1)
            {
                return indexed;
            }

            if (SameDirectory(indexed))
            {
                return indexed;
            }

            if (Path.GetDirectoryName(hintFile) is { } hintFolder)
            {
                var underHint = indexed
                    .Where(file => IsUnderFolder(file, hintFolder))
                    .ToList();

                if (underHint.Count == 1 || (underHint.Count > 1 && SameDirectory(underHint)))
                {
                    return underHint;
                }
            }

            var allParts = indexed.SelectMany(file => TypesIn(file, typeName)).ToList();

            if (allParts.Count > 0
                && allParts.All(part => IsPartial(part.Declared))
                && NamespacesOf(allParts).Count <= 1)
            {
                return indexed;
            }

            return [];
        }

        /// <summary>Every declaration of the type in the file, for partial types in every part.</summary>
        /// <param name="file">The file to read.</param>
        /// <param name="typeName">The simple type name.</param>
        /// <returns>Each declaration with its tree, or an empty list when the file does not read or declares none.</returns>
        internal IReadOnlyList<(SyntaxTree Tree, TypeDeclarationSyntax Declared)> TypesIn(string file, string typeName)
        {
            if (unreadable.ContainsKey(file))
            {
                return [];
            }

            var byName = declarationsByFile.GetOrAdd(file, BuildDeclarations);

            return byName.TryGetValue(typeName, out var found)
                ? [.. found.Select(declared => (trees[file], declared))]
                : [];
        }

        /// <summary>Every type declaration of one file by simple type name, read from the shared parsed tree of the file.</summary>
        /// <param name="file">The file to read.</param>
        /// <returns>Each declaration by simple type name, or an empty map when the file does not read.</returns>
        Dictionary<string, IReadOnlyList<TypeDeclarationSyntax>> BuildDeclarations(string file)
        {
            var parsed = SyntaxTreeCache.GetOrParse(model, file);

            if (parsed is null)
            {
                unreadable.TryAdd(file, 0);

                return new Dictionary<string, IReadOnlyList<TypeDeclarationSyntax>>(StringComparer.Ordinal);
            }

            var tree = trees.GetOrAdd(file, parsed);

            return tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>()
                .GroupBy(declared => declared.Identifier.ValueText, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<TypeDeclarationSyntax>)[.. group],
                    StringComparer.Ordinal);
        }

        /// <summary>The result type the handler returns: the second type argument of its command or query handler interface, or its Handle return type.</summary>
        /// <param name="handler">The handler whose result type is wanted.</param>
        /// <returns>The simple result type name, or null when the handler file does not read or the handler returns none.</returns>
        internal string? ResultTypeOf(CodeHandler handler)
        {
            if (handler.Class.Length == 0)
            {
                return null;
            }

            var parts = TypesIn(handler.File, handler.Class);

            if (parts.Count == 0)
            {
                return null;
            }

            foreach (var (_, declared) in parts)
            {
                if (declared.BaseList is not null)
                {
                    foreach (var entry in declared.BaseList.Types)
                    {
                        if (HandlerResultOf(entry.Type) is { } fromFace)
                        {
                            return fromFace;
                        }
                    }
                }
            }

            foreach (var (_, declared) in parts)
            {
                foreach (var method in declared.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (method.Identifier.ValueText is "Handle" or "HandleAsync"
                        && HandleResultOf(method.ReturnType) is { } fromReturn)
                    {
                        return fromReturn;
                    }
                }
            }

            return null;
        }

        /// <summary>Indexes the backend file names by type stem, grouping hand-written and generated partial parts together.</summary>
        /// <returns>The declaring files by type stem.</returns>
        Dictionary<string, IReadOnlyList<string>> BuildFilesIndex()
        {
            var index = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            if (model.SourceTrees.Count > 0)
            {
                foreach (var file in model.SourceTrees.Keys.Order(StringComparer.Ordinal))
                {
                    AddToIndex(index, file);
                }

                return index.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal);
            }

            foreach (var root in roots)
            {
                List<string> found;

                try
                {
                    found = [.. SourceTree.Files(root, ".cs")];
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var file in found.Order(StringComparer.Ordinal))
                {
                    AddToIndex(index, file);
                }
            }

            return index.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value, StringComparer.Ordinal);
        }

        /// <summary>Places one file in the stem index, keeping hand-written files ahead of generated companions.</summary>
        /// <param name="index">The index being built.</param>
        /// <param name="file">The file to place.</param>
        static void AddToIndex(Dictionary<string, List<string>> index, string file)
        {
            var fileName = Path.GetFileName(file);
            string stem;

            if (fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                stem = fileName[..^".generated.cs".Length];
            }
            else if (fileName.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                stem = fileName[..^".cs".Length];
            }
            else
            {
                return;
            }

            if (stem.Length == 0)
            {
                return;
            }

            if (!index.TryGetValue(stem, out var held))
            {
                held = [];
                index[stem] = held;
            }

            if (!held.Contains(file, StringComparer.OrdinalIgnoreCase))
            {
                held.Add(file);
            }
        }

        /// <summary>Whether every file in the list sits directly in the same folder.</summary>
        /// <param name="candidates">The candidate file paths.</param>
        /// <returns>True when all paths share one directory.</returns>
        static bool SameDirectory(IReadOnlyList<string> candidates)
        {
            var firstDir = Path.GetDirectoryName(candidates[0]);

            for (var index = 1; index < candidates.Count; index++)
            {
                if (!string.Equals(Path.GetDirectoryName(candidates[index]), firstDir, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Whether a file sits inside the given folder subtree.</summary>
        /// <param name="file">The file path to test.</param>
        /// <param name="folder">The ancestor folder path.</param>
        /// <returns>True when the file lies under the folder.</returns>
        static bool IsUnderFolder(string file, string folder)
        {
            var relative = Path.GetRelativePath(folder, file);
            return !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
        }

        /// <summary>Whether a type declaration carries the partial modifier.</summary>
        /// <param name="declared">The type declaration.</param>
        /// <returns>True when declared partial.</returns>
        static bool IsPartial(TypeDeclarationSyntax declared) =>
            declared.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));

        /// <summary>The distinct namespace names enclosing the given type declarations.</summary>
        /// <param name="parts">The type declarations with their trees.</param>
        /// <returns>The non-empty namespace names.</returns>
        static HashSet<string> NamespacesOf(IReadOnlyList<(SyntaxTree Tree, TypeDeclarationSyntax Declared)> parts)
        {
            var namespaces = new HashSet<string>(StringComparer.Ordinal);

            foreach (var (_, declared) in parts)
            {
                var names = new Stack<string>();
                for (var node = declared.Parent; node is not null; node = node.Parent)
                {
                    if (node is BaseNamespaceDeclarationSyntax ns)
                    {
                        names.Push(ns.Name.ToString());
                    }
                }

                if (names.Count > 0)
                {
                    namespaces.Add(string.Join(".", names));
                }
            }

            return namespaces;
        }

        /// <summary>The result type a handler interface names: the second type argument of ICommandHandler or IQueryHandler.</summary>
        /// <param name="type">The base type as written.</param>
        /// <returns>The simple result type name, or null when the base is no handler interface.</returns>
        static string? HandlerResultOf(TypeSyntax type)
        {
            var name = type switch
            {
                GenericNameSyntax generic => generic,
                QualifiedNameSyntax qualified => qualified.Right as GenericNameSyntax,
                _ => null,
            };

            if (name is null
                || name.Identifier.ValueText is not ("ICommandHandler" or "IQueryHandler")
                || name.TypeArgumentList.Arguments.Count != 2)
            {
                return null;
            }

            return SimpleName(name.TypeArgumentList.Arguments[1]);
        }

        /// <summary>The result type a Handle method returns: the task argument without nullability.</summary>
        /// <param name="type">The return type as written.</param>
        /// <returns>The simple result type name, or null when the method returns none.</returns>
        static string? HandleResultOf(TypeSyntax type)
        {
            var inner = type;

            if (inner is NullableTypeSyntax nullable)
            {
                inner = nullable.ElementType;
            }

            if (inner is GenericNameSyntax task
                && task.Identifier.ValueText is ("Task" or "ValueTask")
                && task.TypeArgumentList.Arguments.Count == 1)
            {
                inner = task.TypeArgumentList.Arguments[0];

                if (inner is NullableTypeSyntax element)
                {
                    inner = element.ElementType;
                }

                if (inner is GenericNameSyntax box
                    && box.Identifier.ValueText == "Nullable"
                    && box.TypeArgumentList.Arguments.Count == 1)
                {
                    inner = box.TypeArgumentList.Arguments[0];
                }
            }
            else if (inner is not GenericNameSyntax)
            {
                return null;
            }

            return SimpleName(inner);
        }

        /// <summary>Reads the simple name of a type as written, without qualification or generic arguments.</summary>
        /// <param name="type">The type as written.</param>
        /// <returns>The simple name, or null when the type has none.</returns>
        static string? SimpleName(TypeSyntax type) => type switch
        {
            IdentifierNameSyntax plain => plain.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            NullableTypeSyntax nullable => SimpleName(nullable.ElementType),
            ArrayTypeSyntax array => SimpleName(array.ElementType),
            _ => null,
        };
    }

    /// <summary>Reports each message whose properties drift from its use case input, and each result type drifting from its output.</summary>
    /// <param name="model">The loaded project model that holds every record and the scanned code.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        var source = new MessageSource(model);
        var tenant = TenantTerm(model, findings);
        var handlers = model.Code.Handlers;

        // Each handler is judged into its own list in parallel, and the lists join in
        // handler order, so the findings match the sequential walk exactly.
        var slots = new List<Finding>[handlers.Count];

        Parallel.For(0, handlers.Count, index =>
        {
            var own = new List<Finding>();
            var handler = handlers[index];

            if (handler.MessageType.Length > 0
                && model.ById.TryGetValue(handler.UseCaseId, out var useCase)
                && useCase.Type == RecordTypes.UseCase)
            {
                CheckInput(source, tenant, handler, useCase, own);
                CheckOutput(source, handler, useCase, own);
            }

            slots[index] = own;
        });

        foreach (var slot in slots)
        {
            findings.AddRange(slot);
        }
    }

    /// <summary>The tenant term the tenancy block of project.yaml names, or empty when the project declares none or no record holds it.</summary>
    /// <param name="model">The loaded project model that holds every record and the project configuration.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    /// <returns>The tenant term id, or empty.</returns>
    static string TenantTerm(ProjectModel model, List<Finding> findings)
    {
        var tenant = model.Config.TenancyTenantTerm;

        if (tenant.Length == 0)
        {
            return "";
        }

        if (!model.ById.ContainsKey(tenant))
        {
            findings.Add(new Finding(
                "reference-unknown",
                $"The tenancy block of project.yaml names tenant term '{tenant}', which no record holds.",
                ConsumerRoot.ProjectFile(model.Config.Root),
                1,
                null));

            return "";
        }

        return tenant;
    }

    /// <summary>Reports the message carrying a property its use case input neither names nor implies, or lacking one the input names.</summary>
    /// <param name="source">The backend source the message type is read from.</param>
    /// <param name="tenant">The tenant term id the tenancy block names, or empty.</param>
    /// <param name="handler">The handler whose message is compared.</param>
    /// <param name="useCase">The use case record holding the input.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckInput(MessageSource source, string tenant, CodeHandler handler, Record useCase, List<Finding> findings)
    {
        var message = handler.MessageType;
        var files = source.FilesOf(message, handler.File);

        if (files.Count == 0)
        {
            return;
        }

        var parts = files.SelectMany(file => source.TypesIn(file, message)).ToList();

        if (parts.Count == 0)
        {
            return;
        }

        var primaryFile = PrimaryFileOf(files);
        var primaryPart = parts.FirstOrDefault(part => string.Equals(part.Tree.FilePath, primaryFile, StringComparison.OrdinalIgnoreCase));

        if (primaryPart.Declared is null)
        {
            primaryPart = parts[0];
        }

        var properties = PropertiesOf(parts);
        var inputs = ContractFields(useCase, RecordFields.Inputs);
        var drift = Compare(inputs, properties, "input", implied: ImpliedMessage(useCase, tenant));
        drift.AddRange(ObjectDrift(source, message, handler.File, InputObjects(useCase), properties, "input"));

        if (drift.Count == 0)
        {
            return;
        }

        findings.Add(new Finding(
            "input-field-drift",
            $"Use case '{useCase.Id}' message '{message}' drifts from its declared input: {string.Join("; ", drift)}.",
            primaryFile,
            LineOf(primaryPart),
            useCase.Id));
    }

    /// <summary>Reports the result type carrying a property its use case output neither names nor implies, or lacking one the output names.</summary>
    /// <param name="source">The backend source the result type is read from.</param>
    /// <param name="handler">The handler whose result type is compared.</param>
    /// <param name="useCase">The use case record holding the output.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    static void CheckOutput(MessageSource source, CodeHandler handler, Record useCase, List<Finding> findings)
    {
        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Outputs, out var output))
        {
            return;
        }

        if (source.ResultTypeOf(handler) is not { } result)
        {
            return;
        }

        var files = source.FilesOf(result, handler.File);

        if (files.Count == 0)
        {
            return;
        }

        var parts = files.SelectMany(file => source.TypesIn(file, result)).ToList();

        if (parts.Count == 0)
        {
            return;
        }

        var primaryFile = PrimaryFileOf(files);
        var primaryPart = parts.FirstOrDefault(part => string.Equals(part.Tree.FilePath, primaryFile, StringComparison.OrdinalIgnoreCase));

        if (primaryPart.Declared is null)
        {
            primaryPart = parts[0];
        }

        var properties = PropertiesOf(parts);
        List<string> drift;

        if (output.ValueKind == JsonValueKind.Array)
        {
            drift = Compare(FieldsOf(output), properties, "output field", implied: ImpliedResult(useCase));
            drift.AddRange(ObjectDrift(source, result, handler.File, ObjectsOf(output), properties, "output field"));
        }
        else if (output.ValueKind == JsonValueKind.Object
            && output.TryGetProperty(RecordFields.Include, out var include)
            && include.ValueKind == JsonValueKind.Object)
        {
            var groups = include.EnumerateObject()
                .Where(group => group.Value.ValueKind == JsonValueKind.Object)
                .Select(group => (group.Name, Fields: FieldsIn(group.Value), Objects: ObjectsIn(group.Value)))
                .ToList();

            if (groups.Count == 0)
            {
                return;
            }

            if (groups.Count == 1)
            {
                drift = Compare(groups[0].Fields, properties, "output field", implied: ImpliedResult(useCase));
                drift.AddRange(ObjectDrift(source, result, handler.File, groups[0].Objects, properties, "output field"));
            }
            else if (!TryNestedDrift(source, handler.File, groups, properties, out drift))
            {
                return;
            }
        }
        else
        {
            return;
        }

        if (drift.Count == 0)
        {
            return;
        }

        findings.Add(new Finding(
            "output-field-drift",
            $"Use case '{useCase.Id}' result '{result}' drifts from its declared output: {string.Join("; ", drift)}.",
            primaryFile,
            LineOf(primaryPart),
            useCase.Id));
    }

    /// <summary>The message properties the use case implies through its other sections, never restated in input: the idempotency key, the paging cursor and limit, and the tenant identifier.</summary>
    /// <param name="useCase">The use case record holding the sections.</param>
    /// <param name="tenant">The tenant term id the tenancy selection names, or empty.</param>
    /// <returns>The implied property names.</returns>
    static HashSet<string> ImpliedMessage(Record useCase, string tenant)
    {
        var implied = new HashSet<string>(StringComparer.Ordinal);

        if (useCase.Raw.ValueKind != JsonValueKind.Object)
        {
            return implied;
        }

        if (useCase.Raw.TryGetProperty(RecordFields.Idempotency, out var idempotency)
            && Str(idempotency, RecordFields.Mode) == "key")
        {
            implied.Add("IdempotencyKey");
        }

        if (Paged(useCase))
        {
            implied.Add("Cursor");
            implied.Add("Limit");

            if (useCase.Raw.TryGetProperty(RecordFields.Paging, out var paging)
                && paging.ValueKind == JsonValueKind.Object
                && paging.TryGetProperty(RecordFields.Offset, out _))
            {
                implied.Add("Offset");
            }
        }

        if (tenant.Length > 0
            && useCase.Raw.TryGetProperty(RecordFields.Access, out var access)
            && Str(access, RecordFields.Tenant) is "own" or "all"
            && Identifiers.TrySplit(tenant, out _, out _, out var name)
            && name.Length > 0)
        {
            var term = Naming.Pascal(name);
            implied.Add(term);
            implied.Add(term + "Id");
        }

        return implied;
    }

    /// <summary>The result properties the use case implies through its other sections, never restated in output: the next page cursor.</summary>
    /// <param name="useCase">The use case record holding the sections.</param>
    /// <returns>The implied property names.</returns>
    static HashSet<string> ImpliedResult(Record useCase) =>
        Paged(useCase) ? ["NextCursor"] : [];

    /// <summary>Whether the use case pages its rows: it declares paging with a mode other than none.</summary>
    /// <param name="useCase">The use case record holding the paging.</param>
    /// <returns>True when the use case pages its rows.</returns>
    static bool Paged(Record useCase) =>
        useCase.Raw.ValueKind == JsonValueKind.Object
        && useCase.Raw.TryGetProperty(RecordFields.Paging, out var paging)
        && Str(paging, RecordFields.Mode) is { Length: > 0 } mode
        && mode != "none";

    /// <summary>One declared contract field: its name, type, optional target record, and whether its origin allows omitting it from the message.</summary>
    /// <param name="Name">The field name as written.</param>
    /// <param name="Type">The record field type.</param>
    /// <param name="Identifies">The record the field identifies, or null.</param>
    /// <param name="OptionalOnMessage">True when origin is <c>derived</c> or <c>claim</c>, so omitting the property from the message is valid while carrying it still matches.</param>
    private sealed record ContractField(string Name, string Type, string? Identifies, bool OptionalOnMessage);

    /// <summary>Compares each output group with its nested type, when the result holds one property per group.</summary>
    /// <param name="source">The backend source each nested type is read from.</param>
    /// <param name="hintFile">The result file the nested types are searched beside.</param>
    /// <param name="groups">The output groups with their fields.</param>
    /// <param name="properties">The result properties by name with their types as written.</param>
    /// <param name="drift">The drift clauses across the groups.</param>
    /// <returns>True when the result maps onto the groups with certainty; otherwise false, and the output is left unchecked.</returns>
    static bool TryNestedDrift(
        MessageSource source,
        string hintFile,
        List<(string Name, List<ContractField> Fields, List<DeclaredObject> Objects)> groups,
        Dictionary<string, string> properties,
        out List<string> drift)
    {
        drift = [];

        if (properties.Count != groups.Count)
        {
            return false;
        }

        var nested = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (name, _, _) in groups)
        {
            var expected = Naming.Pascal(name);

            if (!properties.TryGetValue(expected, out var type))
            {
                return false;
            }

            nested[name] = type;
        }

        foreach (var (name, fields, objects) in groups)
        {
            var type = NestedName(nested[name]);

            if (type is null)
            {
                continue;
            }

            var files = source.FilesOf(type, hintFile);
            var declarations = files.SelectMany(file => source.TypesIn(file, type)).ToList();

            if (declarations.Count == 0)
            {
                continue;
            }

            var nestedProperties = PropertiesOf(declarations);
            drift.AddRange(Compare(fields, nestedProperties, "output field", name));
            drift.AddRange(ObjectDrift(source, type, PrimaryFileOf(files), objects, nestedProperties, "output field"));
        }

        return true;
    }

    /// <summary>The nested type a group property holds: its simple name, or null for a generic or missing type.</summary>
    /// <param name="type">The property type as written.</param>
    /// <returns>The simple nested type name, or null.</returns>
    static string? NestedName(string type)
    {
        var name = type.Trim().TrimEnd('?', '!');

        if (name.Length == 0 || name.Contains('<'))
        {
            return null;
        }

        var dot = name.LastIndexOf('.');

        return dot >= 0 ? name[(dot + 1)..] : name;
    }

    /// <summary>Compares declared fields with carried properties: the missing, the extra and the mistyped, in order.</summary>
    /// <param name="fields">The declared fields with their record types.</param>
    /// <param name="properties">The carried properties by name with their types as written.</param>
    /// <param name="label">The field label each clause names.</param>
    /// <param name="part">The output group the fields belong to, or empty for a flat shape.</param>
    /// <param name="implied">The property names the record implies through its other sections, never reported as extra.</param>
    /// <returns>The drift clauses, in field then property order.</returns>
    static List<string> Compare(
        List<ContractField> fields, Dictionary<string, string> properties, string label, string part = "", HashSet<string>? implied = null)
    {
        var drift = new List<string>();
        var consumed = new HashSet<string>(StringComparer.Ordinal);
        var mistyped = new List<string>();

        foreach (var field in fields)
        {
            var shown = part.Length == 0 ? field.Name : part + "." + field.Name;

            if (!MatchField(field.Name, field.Type, field.Identifies, properties, consumed))
            {
                if (!field.OptionalOnMessage)
                {
                    drift.Add($"no property for {label} '{shown}'");
                }
            }
            else if (MismatchOf(field.Name, shown, field.Type, field.Identifies, properties, consumed, label) is { } mismatch)
            {
                mistyped.Add(mismatch);
            }
        }

        foreach (var property in properties.Keys.Order(StringComparer.Ordinal))
        {
            if (!consumed.Contains(property) && implied?.Contains(property) != true)
            {
                drift.Add(part.Length == 0
                    ? $"extra property '{property}'"
                    : $"extra property '{property}' in part '{part}'");
            }
        }

        drift.AddRange(mistyped.Order(StringComparer.Ordinal));

        return drift;
    }

    /// <summary>Matches one declared field against the carried properties, consuming what it matches.</summary>
    /// <param name="name">The declared field name.</param>
    /// <param name="type">The declared record type.</param>
    /// <param name="identifies">The record the field identifies, or null when it identifies none.</param>
    /// <param name="properties">The carried properties by name with their types as written.</param>
    /// <param name="consumed">The property names matched so far.</param>
    /// <returns>True when a property matches the field.</returns>
    static bool MatchField(string name, string type, string? identifies, Dictionary<string, string> properties, HashSet<string> consumed)
    {
        var expected = Naming.Pascal(name);

        if (properties.ContainsKey(expected))
        {
            consumed.Add(expected);

            // A money field may ride as an amount with its currency beside it: the pair
            // answers the field together, as ChangeReceiptThreshold carries Threshold with Currency.
            if (type == "money"
                && properties.TryGetValue("Currency", out var currency)
                && IsText(currency)
                && IsDecimal(properties[expected]))
            {
                consumed.Add("Currency");
            }

            return true;
        }

        // The renderer derives the property name from the declared name alone, so an
        // id field naming its record may also ride as the identity name: expense
        // rides as ExpenseId, and a field whose declared name is an alias for the
        // record it identifies rides under that record's name. An identity name
        // counts only paired with its matching typed identifier type, or Guid for
        // a plain id, so a text property named ExpenseId never answers the field.
        foreach (var candidate in IdentityCandidates(name, type, identifies))
        {
            if (properties.TryGetValue(candidate, out var carried)
                && IsMatchingTypedId(candidate, carried, type, identifies))
            {
                consumed.Add(candidate);
                return true;
            }
        }

        return false;
    }

    /// <summary>The identity property names one declared field also matches: its PascalCase name with the identity suffix, and the bare and identity names of the record it identifies.</summary>
    /// <param name="name">The declared field name.</param>
    /// <param name="type">The declared record type.</param>
    /// <param name="identifies">The record the field identifies, or null when it identifies none.</param>
    /// <returns>The candidate property names, in preference order, without duplicates.</returns>
    static List<string> IdentityCandidates(string name, string type, string? identifies)
    {
        var candidates = new List<string>();
        var expected = Naming.Pascal(name);

        if (!expected.EndsWith("Id", StringComparison.Ordinal))
        {
            candidates.Add(expected + "Id");
        }

        if (IdentifiedNameOf(identifies) is { } identifiedName)
        {
            var bare = Naming.Pascal(identifiedName);

            if (!string.Equals(bare, expected, StringComparison.Ordinal))
            {
                candidates.Add(bare);
            }

            if (!bare.EndsWith("Id", StringComparison.Ordinal) && !candidates.Contains(bare + "Id", StringComparer.Ordinal))
            {
                candidates.Add(bare + "Id");
            }
        }

        return candidates;
    }

    /// <summary>Whether a carried property type is the matching typed identifier for one identity candidate name.</summary>
    /// <param name="candidate">The identity property name under test.</param>
    /// <param name="carriedType">The carried property type as written.</param>
    /// <param name="type">The declared record type.</param>
    /// <param name="identifies">The record the field identifies, or null when it identifies none.</param>
    /// <returns>True when the carried type is the candidate's typed identifier, or Guid for a plain id field; otherwise false.</returns>
    static bool IsMatchingTypedId(string candidate, string carriedType, string type, string? identifies)
    {
        var actual = SimpleType(carriedType);

        if (candidate.EndsWith("Id", StringComparison.Ordinal))
        {
            return string.Equals(actual, candidate, StringComparison.Ordinal)
                || (actual == "Guid" && (type == "id" || identifies is { Length: > 0 }));
        }

        // The bare name of the identified record, typed by that record's identity.
        return string.Equals(actual, candidate + "Id", StringComparison.Ordinal);
    }

    /// <summary>The name segment of an identifies value: the record name after its module segment, without its entry fragment.</summary>
    /// <param name="identifies">The identifies value, such as aggregate/lending.loan or aggregate/lending.loan#line-item, or null.</param>
    /// <returns>The record name in kebab-case, or null when the value names no aggregate or actor.</returns>
    static string? IdentifiedNameOf(string? identifies)
    {
        if (identifies is not { Length: > 0 } value
            || (!value.StartsWith("aggregate/", StringComparison.Ordinal)
                && !value.StartsWith("actor/", StringComparison.Ordinal)))
        {
            return null;
        }

        var slash = value.LastIndexOf('/');
        var tail = slash >= 0 ? value[(slash + 1)..] : value;
        var fragment = tail.IndexOf('#');

        if (fragment >= 0)
        {
            tail = tail[..fragment];
        }

        var dot = tail.LastIndexOf('.');
        var name = dot >= 0 ? tail[(dot + 1)..] : tail;

        return name.Length > 0 ? name : null;
    }

    /// <summary>The type clause for a matched field whose property type misses its declared type, or null when the pair is uncertain or matches.</summary>
    /// <param name="name">The declared field name.</param>
    /// <param name="shown">The field name the clause shows, qualified by its group when nested.</param>
    /// <param name="type">The declared record type.</param>
    /// <param name="identifies">The record the field identifies, or null when it identifies none.</param>
    /// <param name="properties">The carried properties by name with their types as written.</param>
    /// <param name="consumed">The property names matched so far.</param>
    /// <param name="label">The field label the clause names.</param>
    /// <returns>The mistyped clause, or null.</returns>
    static string? MismatchOf(
        string name, string shown, string type, string? identifies, Dictionary<string, string> properties, HashSet<string> consumed, string label)
    {
        string? property = null;

        foreach (var candidate in Candidates(name, type, identifies))
        {
            if (consumed.Contains(candidate))
            {
                property = candidate;
                break;
            }
        }

        if (property is null)
        {
            return null;
        }

        var actual = SimpleType(properties[property]);

        var matches = type switch
        {
            "text" => IsText(properties[property]),
            "date" => actual == "DateOnly",
            "decimal" or "money" => IsDecimal(properties[property]) || IsMoney(properties[property]),
            "boolean" => actual is "bool" or "Boolean",
            _ => true,
        };

        if (matches)
        {
            return null;
        }

        return $"property '{property}' is '{actual}' for {label} '{shown}' of type '{type}'";
    }

    /// <summary>The property names one declared field matches: its PascalCase name first, then its identity names, as the renderer and the identity pairing derive them.</summary>
    /// <param name="name">The declared field name.</param>
    /// <param name="type">The declared record type.</param>
    /// <param name="identifies">The record the field identifies, or null when it identifies none.</param>
    /// <returns>The candidate property names.</returns>
    static List<string> Candidates(string name, string type, string? identifies)
    {
        var candidates = new List<string> { Naming.Pascal(name) };
        candidates.AddRange(IdentityCandidates(name, type, identifies));

        return candidates;
    }

    /// <summary>The declared fields of a contract array: each entry with a name, with its type.</summary>
    /// <param name="record">The record holding the array.</param>
    /// <param name="field">The array field name.</param>
    /// <returns>The declared fields with their record types, in written order.</returns>
    static List<ContractField> ContractFields(Record record, string field)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(field, out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return FieldsOf(array);
    }

    /// <summary>The declared fields of one output group.</summary>
    /// <param name="group">The output group object.</param>
    /// <returns>The declared fields with their record types, in written order.</returns>
    static List<ContractField> FieldsIn(JsonElement group)
    {
        if (!group.TryGetProperty(RecordFields.Fields, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return FieldsOf(array);
    }

    /// <summary>The declared fields of a contract array element.</summary>
    /// <param name="array">The contract array.</param>
    /// <returns>The declared fields with their record types, in written order.</returns>
    static List<ContractField> FieldsOf(JsonElement array)
    {
        var fields = new List<ContractField>();

        foreach (var entry in array.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty(RecordFields.Name, out var name)
                || name.ValueKind != JsonValueKind.String
                || name.GetString() is not { Length: > 0 } text)
            {
                continue;
            }

            var type = entry.TryGetProperty(RecordFields.Type, out var kind)
                && kind.ValueKind == JsonValueKind.String
                    ? kind.GetString() ?? ""
                    : "";
            var identifies = entry.TryGetProperty(RecordFields.Identifies, out var identified)
                && identified.ValueKind == JsonValueKind.String
                    ? identified.GetString()
                    : null;
            var origin = entry.TryGetProperty(RecordFields.Origin, out var originElement)
                && originElement.ValueKind == JsonValueKind.String
                    ? originElement.GetString()
                    : null;

            fields.Add(new ContractField(
                text,
                type,
                identifies is { Length: > 0 } ? identifies : null,
                origin is "derived" or "claim"));
        }

        return fields;
    }

    /// <summary>One declared object field: its name, whether the group is always present, and its inner fields.</summary>
    /// <param name="Name">The object field name as written.</param>
    /// <param name="Required">Whether the group is always present.</param>
    /// <param name="Inner">The inner fields with their record types, in written order.</param>
    private sealed record DeclaredObject(string Name, bool Required, List<ContractField> Inner);

    /// <summary>The declared object fields of a use case input array.</summary>
    /// <param name="record">The record holding the input array.</param>
    /// <returns>The declared object fields in written order.</returns>
    static List<DeclaredObject> InputObjects(Record record)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Inputs, out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return ObjectsOf(array);
    }

    /// <summary>The declared object fields of one output group.</summary>
    /// <param name="group">The output group object.</param>
    /// <returns>The declared object fields in written order.</returns>
    static List<DeclaredObject> ObjectsIn(JsonElement group)
    {
        if (!group.TryGetProperty(RecordFields.Fields, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return ObjectsOf(array);
    }

    /// <summary>The declared object fields of a contract array: each entry of type object with its inner fields.</summary>
    /// <param name="array">The contract array.</param>
    /// <returns>The declared object fields in written order.</returns>
    static List<DeclaredObject> ObjectsOf(JsonElement array)
    {
        var objects = new List<DeclaredObject>();

        foreach (var entry in array.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || Str(entry, RecordFields.Name) is not { Length: > 0 } name
                || Str(entry, RecordFields.Type) != "object"
                || !entry.TryGetProperty(RecordFields.Fields, out var owned)
                || owned.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var required = !entry.TryGetProperty(RecordFields.Required, out var flag) || flag.ValueKind == JsonValueKind.True;
            objects.Add(new DeclaredObject(name, required, FieldsOf(owned)));
        }

        return objects;
    }

    /// <summary>Compares each declared object field with the nested record its property holds: the property type names the nested record of the holding type and the field, an optional object maps to a nullable property, and the nested record carries one property per inner field.</summary>
    /// <param name="source">The backend source each nested type is read from.</param>
    /// <param name="owner">The holding type name the nested record names first.</param>
    /// <param name="hintFile">The file the nested types are searched beside.</param>
    /// <param name="objects">The declared object fields.</param>
    /// <param name="properties">The carried properties by name with their types as written.</param>
    /// <param name="label">The field label each clause names.</param>
    /// <returns>The drift clauses, in declared order.</returns>
    static List<string> ObjectDrift(
        MessageSource source,
        string owner,
        string hintFile,
        List<DeclaredObject> objects,
        Dictionary<string, string> properties,
        string label)
    {
        var drift = new List<string>();

        foreach (var declared in objects)
        {
            var property = Naming.Pascal(declared.Name);

            if (!properties.TryGetValue(property, out var actual))
            {
                continue;
            }

            var expected = owner + property;
            var simple = NestedName(actual);

            if (simple is null || !string.Equals(simple, expected, StringComparison.Ordinal))
            {
                drift.Add($"property '{property}' is '{SimpleType(actual)}' for {label} '{declared.Name}' of type 'object'");
                continue;
            }

            var nullable = actual.Trim().TrimEnd('!', ' ').EndsWith('?');
            var optional = !declared.Required;

            if (optional == !nullable)
            {
                drift.Add($"property '{property}' is '{actual.Trim()}' for {label} '{declared.Name}' of type 'object'");
                continue;
            }

            var files = source.FilesOf(simple, hintFile);
            var declarations = files.SelectMany(file => source.TypesIn(file, simple)).ToList();

            if (declarations.Count == 0)
            {
                continue;
            }

            drift.AddRange(Compare(declared.Inner, PropertiesOf(declarations), label, declared.Name));
        }

        return drift;
    }

    /// <summary>Selects the primary declaring file for reporting: a hand-written file before a generated companion.</summary>
    /// <param name="files">The non-empty list of declaring files.</param>
    /// <returns>The primary file path.</returns>
    static string PrimaryFileOf(IReadOnlyList<string> files)
    {
        foreach (var file in files)
        {
            if (!file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                return file;
            }
        }

        return files[0];
    }

    /// <summary>The carried properties by name with their types as written, across every part of a partial type.</summary>
    /// <param name="parts">Each declaration of the type with its tree.</param>
    /// <returns>The carried properties by name.</returns>
    static Dictionary<string, string> PropertiesOf(IReadOnlyList<(SyntaxTree Tree, TypeDeclarationSyntax Declared)> parts)
    {
        var properties = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (_, declared) in parts)
        {
            foreach (var property in MessageProperties.Of(declared))
            {
                properties.TryAdd(property.Name, property.Type);
            }
        }

        return properties;
    }

    /// <summary>The 1-based line a type declaration starts on.</summary>
    /// <param name="part">The declaration with its tree.</param>
    /// <returns>The 1-based line of the declaration.</returns>
    static int LineOf((SyntaxTree Tree, TypeDeclarationSyntax Declared) part) =>
        part.Tree.GetLineSpan(part.Declared.Span).StartLinePosition.Line + 1;

    /// <summary>Whether the type as written is a string.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>True for string or String, with or without nullability.</returns>
    static bool IsText(string type) => SimpleType(type) is "string" or "String";

    /// <summary>Whether the type as written is a decimal.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>True for decimal or Decimal, with or without nullability.</returns>
    static bool IsDecimal(string type) => SimpleType(type) is "decimal" or "Decimal";

    /// <summary>Whether the type as written is a money type.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>True when the simple name ends with Money.</returns>
    static bool IsMoney(string type) => SimpleType(type).EndsWith("Money", StringComparison.Ordinal);

    /// <summary>Reads the simple name of a type as written, without qualification, generic arguments or nullability.</summary>
    /// <param name="type">The type as written.</param>
    /// <returns>The simple name.</returns>
    static string SimpleType(string type)
    {
        var name = type.Trim().TrimEnd('?', '!');

        if (name.StartsWith("global::", StringComparison.Ordinal))
        {
            name = name["global::".Length..];
        }

        var generic = name.IndexOf('<');

        if (generic >= 0)
        {
            name = name[..generic];
        }

        var dot = name.LastIndexOf('.');

        return dot >= 0 ? name[(dot + 1)..] : name;
    }
}
