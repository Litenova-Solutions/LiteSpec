using System.Text.Json;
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
///     Renders the strictly optional per-slice message context and context loader.
///     <c>IMessageContextLoader&lt;{Message}, {UseCase}Context&gt;</c> is reserved for
///     two genuine cases only: a read snapshot shared across two or more LiteBus
///     pipeline stages, such as an authorization or policy check and the handler, or a
///     complex multi-aggregate or cross-module read snapshot that keeps a command
///     handler focused on its write transition. An ordinary single-aggregate command
///     or query MUST NOT introduce a boilerplate <c>{UseCase}Context</c> and
///     <c>{UseCase}ContextLoader</c> pair just to move repository reads out of the
///     handler; the handler injects its repositories or readers directly instead.
///     Generation therefore renders the pair only for a use case whose <c>reads</c>
///     name an aggregate outside its <c>writes</c> and whose hand-written shape has
///     not already opted out: one sealed class <c>{UseCase}Context</c> carrying one
///     read-only property per read aggregate and one sealed class
///     <c>{UseCase}ContextLoader</c> implementing
///     <c>IMessageContextLoader&lt;{Message}, {UseCase}Context&gt;</c> so LiteBus
///     8.3.0 loads the context at <c>PreStage.ContextLoad</c>, after holds and
///     parsing, inside its single use-case folder under
///     <c>Application/UseCases/{Aggregates}/{Stem}/</c> or
///     <c>Application/UseCases/Module/{Stem}/</c>. Legacy shared
///     <c>Application/Contexts/</c> folders are retired and forbidden
///     (<c>code-placement-drift</c>), and no shared contexts folder is ever written.
///     A command whose record sets
///     <c>customHandler: true</c> generates no context or loader file because the hand-written
///     handler owns its loading, and a hand-written context or loader type skips generation
///     cleanly with no suppressed audit entry. A hand-written message handler that does not
///     reference the generated context type likewise skips generation, and a query that
///     reads an aggregate without an identifying input or a bindable loader generates no
///     context or loader file and records no error. A read of an aggregate owned by another
///     module is skipped with no error, because a module loads cross-module data through
///     contracts and ports rather than the other module's Domain types or repositories, so
///     a use case whose reads are all in other modules generates no context or loader file.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ContextLoadersRenderer
{
    /// <summary>The top-level record field declaring that a hand-written handler owns the use case loading: <c>customHandler: true</c>.</summary>
    private const string CustomHandlerField = "customHandler";

    /// <summary>One aggregate a use case reads beyond the aggregate it writes, resolved for loading into its context.</summary>
    /// <param name="AggregateId">The read aggregate identifier, such as <c>aggregate/lending.copy</c>.</param>
    /// <param name="RootName">The aggregate root type name, such as <c>Copy</c>.</param>
    /// <param name="PropertyName">The context property carrying the loaded aggregate, such as <c>Copy</c>.</param>
    /// <param name="DomainNamespace">The namespace declaring the aggregate root and its repository interface, or the owner Contracts namespace declaring the snapshot type and its reader for a snapshot read.</param>
    /// <param name="InputPropertyName">The message property carrying the aggregate identity, such as <c>CopyId</c>.</param>
    /// <param name="Required">Whether the identifying input is required.</param>
    /// <param name="MethodName">The repository loader method the declared <c>I{Root}Repository</c> interface resolves, such as <c>GetByIdAsync</c> or <c>FindByIdAsync</c>.</param>
    /// <param name="Arguments">The loader call arguments in declaration order: each <c>message.{Property}</c> for a bound composite input, <c>{identity}</c> for the identifying input, or <c>cancellationToken</c>; null renders the plain <c>GetByIdAsync(id, cancellationToken)</c> call.</param>
    /// <param name="NullableReturn">Whether the loader returns a nullable aggregate that a required read must guard against absence.</param>
    /// <param name="Purpose">The structured read purpose the record declares (<c>snapshot</c>, <c>guard</c> or <c>lookup</c>), or null for a plain string read.</param>
    /// <param name="ReaderType">The owner-side snapshot reader type, such as <c>IOrderSummaryReader</c>, for a snapshot read; null for a repository read.</param>
    public sealed record ContextReadSpec(
        string AggregateId,
        string RootName,
        string PropertyName,
        string DomainNamespace,
        string InputPropertyName,
        bool Required,
        string MethodName = "GetByIdAsync",
        IReadOnlyList<string>? Arguments = null,
        bool NullableReturn = false,
        string? Purpose = null,
        string? ReaderType = null);

    /// <summary>One <c>GetByIdAsync</c> or <c>FindByIdAsync</c> signature a repository interface declares.</summary>
    /// <param name="Name">The loader method name.</param>
    /// <param name="Parameters">The declared parameters in order, each with its type text and name.</param>
    /// <param name="IdentityIndex">The index of the aggregate identity parameter, or -1 when none carries the typed identity.</param>
    /// <param name="NullableReturn">Whether the inner task result type is nullable.</param>
    private sealed record RepositoryLoaderMethod(
        string Name,
        IReadOnlyList<(string Type, string Name)> Parameters,
        int IdentityIndex,
        bool NullableReturn);

    /// <summary>Resolved context loader generation specification for one command or query use case.</summary>
    /// <param name="UseCaseId">The use case record identifier.</param>
    /// <param name="Title">The use case title.</param>
    /// <param name="Kind">The use case kind: <c>command</c> or <c>query</c>.</param>
    /// <param name="MessageName">The inbound message type name.</param>
    /// <param name="ContextTypeName">The context class type name (<c>{UseCase}Context</c>).</param>
    /// <param name="LoaderTypeName">The context loader class name (<c>{UseCase}ContextLoader</c>).</param>
    /// <param name="AppNamespace">The Application use-case namespace.</param>
    /// <param name="InputsNamespace">The namespace declaring the inbound message.</param>
    /// <param name="Reads">The read aggregates loaded into the context, in declaration order.</param>
    public sealed record ContextLoaderSpec(
        string UseCaseId,
        string Title,
        string Kind,
        string MessageName,
        string ContextTypeName,
        string LoaderTypeName,
        string AppNamespace,
        string InputsNamespace,
        IReadOnlyList<ContextReadSpec> Reads);

    /// <summary>
    ///     Collects generated <c>{UseCase}Context.generated.cs</c> and
    ///     <c>{UseCase}ContextLoader.generated.cs</c> files for every command or query
    ///     use case that reads an aggregate beyond the aggregate it writes, respecting
    ///     hand-written context or loader types and
    ///     <see cref="SyncPlan.SyncBuildOptions.DeletedPaths"/>. A <c>customHandler: true</c>
    ///     record skips cleanly with no suppressed audit entry, even under
    ///     <see cref="SyncPlan.SyncBuildOptions.BypassSuppression"/>; a hand-written context
    ///     or loader type, and a hand-written message handler that does not reference the
    ///     generated context type, suppress generation with one suppressed audit entry per
    ///     file unless suppression is bypassed.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated <c>context-loaders</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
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

            if (!SyncPlan.MatchesModuleFilter(module) || !SyncPlan.MatchesRecordFilter(record.Id))
            {
                continue;
            }

            // The hand-written custom handler owns its loading, so generation emits no
            // context or loader file for it and records no suppressed audit entry.
            if (record.Flag(CustomHandlerField))
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, kind);
            var contextTypeName = stem + "Context";
            var loaderTypeName = stem + "ContextLoader";
            var segment = AggregateSegmentOf(model, record);
            var layerSegment = segment ?? "Module";
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = $"{moduleNamespace}.Application.UseCases.{layerSegment}.{stem}";
            var (inputsNamespace, _) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", layerSegment, stem);

            var declaredMessage = SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true);

            if (declaredMessage is not null)
            {
                messageName = declaredMessage.Value.TypeName;
                inputsNamespace = declaredMessage.Value.Namespace;
            }

            var contextPath = Path.Combine(useCaseFolder, $"{contextTypeName}.generated.cs");
            var loaderPath = Path.Combine(useCaseFolder, $"{loaderTypeName}.generated.cs");
            var contextSuppressor = FindHandWrittenContextType(useCaseFolder, contextTypeName, loaderTypeName, out var contextTrigger);
            var moduleLoaderSuppressor = contextSuppressor is not null
                ? null
                : HasHandWrittenModuleContextLoader(moduleFolder, messageName);

            // A hand-written context or loader is the sanctioned custom loader slot for a
            // complex load, so generation records one suppressed audit entry per file and
            // skips read resolution, unless suppression is bypassed. Files passed as
            // deleted during adoption are already ignored by the lookup, so adoption still
            // renders replacements.
            if ((contextSuppressor is not null || moduleLoaderSuppressor is not null)
                && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                var suppressorPath = contextSuppressor ?? moduleLoaderSuppressor!;
                var trigger = contextSuppressor is not null ? contextTrigger ?? "non-partial-type" : "interface-impl";
                RecordContextSuppressedAudit(model, target.Kind, module, record.Id, contextPath, suppressorPath, trigger, $"Hand-written {Path.GetFileName(suppressorPath)} suppresses the generated {contextTypeName}.");
                RecordContextSuppressedAudit(model, target.Kind, module, record.Id, loaderPath, suppressorPath, trigger, $"Hand-written {Path.GetFileName(suppressorPath)} suppresses the generated {loaderTypeName}.");
                continue;
            }

            // A hand-written message handler that does not reference the generated
            // context type loads its own data, so generation records one suppressed
            // audit entry per file and skips it, unless suppression is bypassed.
            if (HasHandWrittenHandlerWithoutContext(useCaseFolder, messageName, contextTypeName)
                && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                var handlerPath = Path.Combine(useCaseFolder, $"{messageName}Handler.cs");
                RecordContextSuppressedAudit(model, target.Kind, module, record.Id, contextPath, handlerPath, "file-name", $"Hand-written {messageName}Handler loads its own data and suppresses the generated {contextTypeName}.");
                RecordContextSuppressedAudit(model, target.Kind, module, record.Id, loaderPath, handlerPath, "file-name", $"Hand-written {messageName}Handler loads its own data and suppresses the generated {loaderTypeName}.");
                continue;
            }

            if (!SyncPlan.UseCaseMessageExists(model, record, module, moduleFolder, contractsFolder, messageName, includeGeneratedOnDisk: true))
            {
                continue;
            }

            var reads = ReadSpecsOf(model, target, record, kind, module, errors, out var unresolved);

            if (unresolved || reads.Count == 0)
            {
                continue;
            }

            var spec = new ContextLoaderSpec(
                record.Id,
                record.Title,
                kind,
                messageName,
                contextTypeName,
                loaderTypeName,
                appNamespace,
                inputsNamespace,
                reads);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(useCaseFolder, $"{contextTypeName}.generated.cs"),
                RenderContextDotnet(spec)));
            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(useCaseFolder, $"{loaderTypeName}.generated.cs"),
                RenderContextLoaderDotnet(spec)));
        }
    }

    /// <summary>Renders the sealed read-only <c>{UseCase}Context</c> class carrying one documented property per read aggregate.</summary>
    /// <param name="spec">The resolved context loader specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderContextDotnet(ContextLoaderSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var title = spec.Title.Length > 0 ? spec.Title : spec.UseCaseId;
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            spec.ContextTypeName,
            $"The read-only context {title} loads before its handler runs.",
            [SyncNaming.ImplementsLine(spec.UseCaseId, "context")],
            ContextPropertiesOf(spec),
            Remarks: "Loaded by the LiteBus IMessageContextLoader the scanner registers for the use case message."));

        var candidates = spec.Reads.Select(read => read.DomainNamespace).ToList();
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), spec.AppNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>The documented properties of the generated context class: one property per read in declaration order, each property name deduped among its siblings and each constructor parameter in camelCase.</summary>
    /// <param name="spec">The resolved context loader specification.</param>
    /// <returns>The data class properties, in declaration order.</returns>
    private static List<SyncNaming.DataClassProperty> ContextPropertiesOf(ContextLoaderSpec spec)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var properties = new List<SyncNaming.DataClassProperty>(spec.Reads.Count);

        foreach (var read in spec.Reads)
        {
            var propertyName = SyncNaming.UniqueName(read.PropertyName, taken);
            var parameterName = SyncNaming.Camel(propertyName);

            if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
            {
                parameterName = "_" + parameterName;
            }

            parameterName = SyncNaming.EscapeIdentifier(parameterName);
            var meaning = read.Required
                ? $"The {read.RootName} the {spec.MessageName} identifies."
                : $"The {read.RootName} the {spec.MessageName} identifies, when present.";
            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                TypeOf(read),
                meaning));
        }

        return properties;
    }

    /// <summary>Renders the sealed <c>{UseCase}ContextLoader</c> implementing <c>IMessageContextLoader</c> at LiteBus 8.3.0 <c>PreStage.ContextLoad</c>.</summary>
    /// <param name="spec">The resolved context loader specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderContextLoaderDotnet(ContextLoaderSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var classLines = new List<string>();
        var title = spec.Title.Length > 0 ? spec.Title : spec.UseCaseId;
        classLines.AddRange(SyncNaming.XmlDocLines($"Loads the read-only {spec.ContextTypeName} of {title} at PreStage.ContextLoad, after holds and parsing.", ""));
        classLines.Add("/// <remarks>");
        classLines.Add("/// LiteBus discovers this loader when its scanner registers every");
        classLines.Add("/// IMessageContextLoader implementation in the application assemblies, so no");
        classLines.Add("/// explicit registration call is required. It runs at PreStage.ContextLoad,");
        classLines.Add("/// after holds and parsing, and hands its context to the handler.");
        classLines.Add("/// </remarks>");
        classLines.Add(SyncNaming.ImplementsLine(spec.UseCaseId, "context"));
        classLines.Add($"internal sealed class {spec.LoaderTypeName} : IMessageContextLoader<{spec.MessageName}, {spec.ContextTypeName}>");
        classLines.Add("{");

        foreach (var read in spec.Reads)
        {
            classLines.Add($"    /// <summary>The {read.RootName} {StoreNounOf(read)} the loader reads the context aggregate from.</summary>");
            classLines.Add($"    private readonly {StoreTypeOf(read)} {FieldOf(read)};");
            classLines.Add("");
        }

        if (spec.Reads.Count > 0)
        {
            classLines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{SyncNaming.EscapeXml(spec.LoaderTypeName)}\"/> class.</summary>");

            foreach (var read in spec.Reads)
            {
                classLines.Add($"    /// <param name=\"{ParameterOf(read)}\">The {read.RootName} {StoreNounOf(read)} the loader reads the context aggregate from.</param>");
            }

            var parameters = string.Join(", ", spec.Reads.Select(read => $"{StoreTypeOf(read)} {ParameterOf(read)}"));
            classLines.Add($"    public {spec.LoaderTypeName}({parameters})");
            classLines.Add("    {");

            foreach (var read in spec.Reads)
            {
                classLines.Add($"        {FieldOf(read)} = {ParameterOf(read)};");
            }

            classLines.Add("    }");
            classLines.Add("");
        }

        classLines.Add("    /// <inheritdoc />");
        classLines.Add($"    public async Task<{spec.ContextTypeName}> LoadAsync({spec.MessageName} message, CancellationToken cancellationToken)");
        classLines.Add("    {");
        classLines.Add("        ArgumentNullException.ThrowIfNull(message);");

        foreach (var read in spec.Reads)
        {
            var variable = VariableOf(read);

            if (read.Required)
            {
                classLines.Add($"        var {variable} = await {FieldOf(read)}.{read.MethodName}({LoadArgumentsOf(read, $"message.{read.InputPropertyName}")}).ConfigureAwait(false);");

                if (read.NullableReturn)
                {
                    classLines.Add($"        if ({variable} is null)");
                    classLines.Add("        {");
                    classLines.Add($"            throw new InvalidOperationException(\"The {read.RootName} the {spec.MessageName} identifies was not found.\");");
                    classLines.Add("        }");
                }
            }
            else
            {
                classLines.Add($"        {read.RootName}? {variable} = null;");
                classLines.Add($"        if (message.{read.InputPropertyName} is {{ }} {variable}Id)");
                classLines.Add("        {");
                classLines.Add($"            {variable} = await {FieldOf(read)}.{read.MethodName}({LoadArgumentsOf(read, $"{variable}Id")}).ConfigureAwait(false);");
                classLines.Add("        }");
            }
        }

        var arguments = string.Join(", ", spec.Reads.Select(read => VariableOf(read)));
        classLines.Add("");
        classLines.Add($"        return new {spec.ContextTypeName}({arguments});");
        classLines.Add("    }");
        classLines.Add("}");

        var candidates = new List<string>
        {
            "LiteBus.Messaging.Abstractions",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
        };
        candidates.AddRange(spec.Reads.Select(read => read.DomainNamespace));
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), spec.AppNamespace);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            lines.Add("");
        }

        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(classLines);

        return SyncNaming.JoinLines(lines);
    }

    /// <summary>The context property type of one read: the aggregate root, nullable when its identifying input is optional.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <returns>The rendered C# type text.</returns>
    private static string TypeOf(ContextReadSpec read) => read.Required ? read.RootName : read.RootName + "?";

    /// <summary>The loader call arguments of one read: the resolved signature arguments with the identity placeholder replaced by the identifying argument, or the plain identity and cancellation token when no signature was resolved.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <param name="identityArgument">The identifying argument expression for this read.</param>
    /// <returns>The comma-separated call arguments.</returns>
    private static string LoadArgumentsOf(ContextReadSpec read, string identityArgument) =>
        read.Arguments is null
            ? $"{identityArgument}, cancellationToken"
            : string.Join(", ", read.Arguments.Select(argument => argument == "{identity}" ? identityArgument : argument));

    /// <summary>The loader local variable of one read, escaped when the camelCase name is a C# reserved keyword.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <returns>The camelCase variable name, escaped when it is a reserved keyword.</returns>
    private static string VariableOf(ContextReadSpec read) => SyncNaming.EscapeIdentifier(SyncNaming.Camel(read.PropertyName));

    /// <summary>The loader store type of one read: its snapshot reader type, else its repository interface.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <returns>The injected store type name.</returns>
    private static string StoreTypeOf(ContextReadSpec read) => read.ReaderType ?? $"I{read.RootName}Repository";

    /// <summary>The loader store noun of one read for documentation: reader for a snapshot read, store otherwise.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <returns>The documentation noun.</returns>
    private static string StoreNounOf(ContextReadSpec read) => read.ReaderType is not null ? "reader" : "store";

    /// <summary>The loader repository field of one read.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <returns>The private field name.</returns>
    private static string FieldOf(ContextReadSpec read) => "_" + VariableOf(read).TrimStart('@') + (read.ReaderType is not null ? "Reader" : "Repository");

    /// <summary>The loader constructor parameter of one read.</summary>
    /// <param name="read">The resolved read specification.</param>
    /// <returns>The constructor parameter name.</returns>
    private static string ParameterOf(ContextReadSpec read) => VariableOf(read).TrimStart('@') + (read.ReaderType is not null ? "Reader" : "Repository");

    /// <summary>Reads the aggregates one use case reads beyond the aggregates it writes, resolving each to its repository namespace and identifying input. Plain string reads and structured reads with a <c>guard</c> or <c>lookup</c> purpose load through the owner repository exactly as before. A structured read with purpose <c>snapshot</c> loads through the owner-side <c>I{Pascal}Reader</c> in the owner Contracts namespace, including across modules, and exposes the snapshot on the context. A query read with no identifying input or bindable loader resolves nothing and records no error, because a query that lists or scans an aggregate declares no single-aggregate identity. A non-snapshot read of an aggregate owned by another module resolves nothing and records no error.</summary>
    /// <param name="model">The built project model, resolving each read aggregate's module folder.</param>
    /// <param name="target">The validated <c>context-loaders</c> sync target.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="kind">The use case kind: <c>command</c> or <c>query</c>.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="errors">The error list receiving unresolvable read errors.</param>
    /// <param name="unresolved">True when one read cannot load and the use case emits no context.</param>
    /// <returns>The resolved reads in declaration order.</returns>
    private static List<ContextReadSpec> ReadSpecsOf(
        ProjectModel model,
        SyncTarget target,
        Record record,
        string kind,
        string module,
        List<string> errors,
        out bool unresolved)
    {
        unresolved = false;
        var isQuery = string.Equals(kind, "query", StringComparison.Ordinal);
        var writes = new HashSet<string>(
            record.Ids(RecordFields.Writes).Select(id => SyncNaming.StripFragment(id)),
            StringComparer.Ordinal);
        var reads = new List<ContextReadSpec>();
        var takenProperties = new HashSet<string>(StringComparer.Ordinal);

        foreach (var (readId, purpose) in ReadEntriesOf(record))
        {
            var baseId = SyncNaming.StripFragment(readId);
            var isSnapshot = string.Equals(purpose, "snapshot", StringComparison.Ordinal);

            if (writes.Contains(baseId))
            {
                continue;
            }

            string? readModule;
            string sourceName;

            if (SyncNaming.TrySplitAggregateIdentifies(baseId, out readModule, out var aggregateName) && aggregateName.Length > 0)
            {
                sourceName = aggregateName;
            }
            else if (isSnapshot
                && Identifiers.TrySplit(baseId, out var sourcePrefix, out var sourceModule, out var readModelName)
                && string.Equals(sourcePrefix, "read-model", StringComparison.Ordinal)
                && readModelName.Length > 0)
            {
                readModule = sourceModule;
                sourceName = readModelName;
            }
            else
            {
                continue;
            }

            // A non-snapshot read of an aggregate owned by another module loads through
            // that module's contracts and ports, never through its Domain types or
            // repository, so the generated context skips it with no error. A snapshot
            // read crosses modules through the owner-side reader instead.
            if (!isSnapshot
                && readModule is not null
                && !string.Equals(readModule, module, StringComparison.Ordinal))
            {
                continue;
            }

            var identifyingInput = IdentifyingInputOf(record, baseId)
                ?? (isSnapshot ? IdentifyingInputForSnapshotOf(record, sourceName) : null);

            if (identifyingInput is null)
            {
                // A query that lists or scans the aggregate declares no single-aggregate
                // identity, so it resolves no loader for this read and records no error.
                if (!isQuery)
                {
                    errors.Add($"Use case '{record.Id}' reads {baseId} without an identifying input; context-loaders cannot load its context.");
                }

                unresolved = true;
                continue;
            }

            var rootName = Naming.Pascal(sourceName);
            var homeModule = readModule ?? module;
            var moduleNamespace = TrimLayerSuffix(SyncNaming.ResolveModule(target.Namespace, homeModule));

            if (isSnapshot)
            {
                var contractsNamespace = $"{moduleNamespace}.Contracts.{SyncNaming.PluralPascal(sourceName)}";
                reads.Add(new ContextReadSpec(
                    baseId,
                    rootName,
                    SyncNaming.UniqueName(rootName, takenProperties),
                    contractsNamespace,
                    ScaffoldNaming.PropertyName(identifyingInput.Value.Name),
                    identifyingInput.Value.Required,
                    "FindByIdAsync",
                    null,
                    true,
                    "snapshot",
                    $"I{rootName}Reader"));
                continue;
            }

            var domainNamespace = $"{moduleNamespace}.Domain.{SyncNaming.PluralPascal(sourceName)}";
            var domainFolder = Path.Combine(
                SyncPlan.ResolveDotnetFolder(model.Config.Root, target, homeModule),
                "Domain",
                SyncNaming.PluralPascal(sourceName));
            var (methodName, arguments, nullableReturn, loaderResolved) = ResolveLoaderCall(
                domainFolder, rootName, record, identifyingInput.Value.Name, baseId, isQuery, errors);

            if (!loaderResolved)
            {
                unresolved = true;
                continue;
            }

            reads.Add(new ContextReadSpec(
                baseId,
                rootName,
                SyncNaming.UniqueName(rootName, takenProperties),
                domainNamespace,
                ScaffoldNaming.PropertyName(identifyingInput.Value.Name),
                identifyingInput.Value.Required,
                methodName,
                arguments,
                nullableReturn,
                purpose));
        }

        return reads;
    }

    /// <summary>The read entries of one use case record in declaration order: each entry identifier with its structured purpose, or null purpose for a plain string entry.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The read entries as written.</returns>
    private static List<(string Id, string? Purpose)> ReadEntriesOf(Record record)
    {
        var entries = new List<(string Id, string? Purpose)>();

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Reads, out var reads))
        {
            return entries;
        }

        if (reads.ValueKind == JsonValueKind.String && reads.GetString() is { Length: > 0 } single)
        {
            entries.Add((single, null));
            return entries;
        }

        if (reads.ValueKind != JsonValueKind.Array)
        {
            return entries;
        }

        foreach (var entry in reads.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } id)
            {
                entries.Add((id, null));
            }
            else if (entry.ValueKind == JsonValueKind.Object
                && SyncPlan.EntryText(entry, RecordFields.Source) is { Length: > 0 } source)
            {
                var purpose = SyncPlan.EntryText(entry, RecordFields.Purpose);

                entries.Add((source, purpose.Length > 0 ? purpose : null));
            }
        }

        return entries;
    }

    /// <summary>The identifying input of one snapshot read: the input identifying the read-model key aggregate, or the input named for the snapshot identity when no input identifies the read-model itself.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="sourceName">The snapshot source name in kebab-case.</param>
    /// <returns>The identifying input name and required flag, or null when none binds.</returns>
    private static (string Name, bool Required)? IdentifyingInputForSnapshotOf(Record record, string sourceName)
    {
        var identityProperty = Naming.Pascal(sourceName) + "Id";

        foreach (var node in record.Objects(RecordFields.Inputs))
        {
            var name = TextOf(node, RecordFields.Name);

            if (!SyncPlan.IsTopLevelFieldName(name)
                || string.Equals(TextOf(node, RecordFields.Origin), "derived", StringComparison.Ordinal))
            {
                continue;
            }

            var identifies = TextOf(node, RecordFields.Identifies);
            var namesSource = identifies is { Length: > 0 }
                && Identifiers.TrySplit(SyncNaming.StripFragment(identifies), out var identifiesPrefix, out _, out var identifiesName)
                && (string.Equals(identifiesPrefix, "read-model", StringComparison.Ordinal)
                    || string.Equals(identifiesPrefix, "aggregate", StringComparison.Ordinal))
                && string.Equals(identifiesName, sourceName, StringComparison.Ordinal);
            var namesIdentity = string.Equals(ScaffoldNaming.PropertyName(name!), identityProperty, StringComparison.Ordinal);

            if (namesSource || namesIdentity)
            {
                var required = node.ValueKind == JsonValueKind.Object
                    && node.TryGetProperty(RecordFields.Required, out var flag)
                    && flag.ValueKind == JsonValueKind.True;

                return (name!, required);
            }
        }

        return null;
    }

    /// <summary>Resolves the repository loader call one read loads through: the <c>GetByIdAsync</c> or <c>FindByIdAsync</c> signature the declared <c>I{Root}Repository</c> interface in the aggregate Domain folder resolves against the use case inputs, preferring <c>GetByIdAsync</c> and then the plainest signature, or the plain <c>GetByIdAsync(id, cancellationToken)</c> convention when no interface stands on disk. A declared interface with no bindable loader resolves nothing, recording a sync error for a command and no error for a query.</summary>
    /// <param name="domainFolder">The Domain folder of the read aggregate.</param>
    /// <param name="rootName">The aggregate root type name.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="identifyingInputName">The identifying input name as written.</param>
    /// <param name="aggregateId">The read aggregate identifier.</param>
    /// <param name="isQuery">Whether the use case is a query, whose read resolves nothing without an error when no loader binds.</param>
    /// <param name="errors">The error list receiving an unbindable loader refusal.</param>
    /// <returns>The loader method name, its call arguments or null for the plain convention, whether it returns nullable, and whether the read resolved.</returns>
    private static (string MethodName, IReadOnlyList<string>? Arguments, bool NullableReturn, bool Resolved) ResolveLoaderCall(
        string domainFolder,
        string rootName,
        Record record,
        string identifyingInputName,
        string aggregateId,
        bool isQuery,
        List<string> errors)
    {
        var loaders = RepositoryLoaderMethodsOf(domainFolder, rootName, out var interfaceDeclared);

        if (!interfaceDeclared)
        {
            return ("GetByIdAsync", null, false, true);
        }

        var identityProperty = ScaffoldNaming.PropertyName(identifyingInputName);
        var inputProperties = InputPropertiesOf(record);
        var candidates = loaders
            .Where(loader => loader.IdentityIndex >= 0)
            .Select(loader => BindLoaderMethod(loader, identityProperty, inputProperties))
            .ToList();
        var bound = candidates
            .Where(candidate => candidate.Arguments is not null)
            .OrderBy(candidate => candidate.Loader.Name == "GetByIdAsync" ? 0 : 1)
            .ThenBy(candidate => candidate.CompositeCount)
            .FirstOrDefault();

        if (bound.Arguments is null)
        {
            // A query read with no bindable loader resolves nothing and records no error.
            if (!isQuery)
            {
                errors.Add($"Use case '{record.Id}' reads {aggregateId} through I{rootName}Repository, which declares no GetByIdAsync or FindByIdAsync loader bindable from its inputs; context-loaders cannot load its context.");
            }

            return ("GetByIdAsync", null, false, false);
        }

        return (bound.Loader.Name, bound.Arguments, bound.Loader.NullableReturn, true);
    }

    /// <summary>Attempts to bind every parameter of one repository loader signature against the use case inputs: the identity parameter takes the identifying input property, a cancellation token passes through, and each other parameter takes the input property matching its name.</summary>
    /// <param name="loader">The repository loader signature.</param>
    /// <param name="identityProperty">The PascalCase property of the identifying input.</param>
    /// <param name="inputProperties">Every declared input property in record order.</param>
    /// <returns>The bound loader, its call arguments or null when a parameter fails to bind, and the composite parameter count.</returns>
    private static (RepositoryLoaderMethod Loader, List<string>? Arguments, int CompositeCount) BindLoaderMethod(
        RepositoryLoaderMethod loader,
        string identityProperty,
        IReadOnlyList<string> inputProperties)
    {
        var arguments = new List<string>();
        var compositeCount = 0;

        for (var index = 0; index < loader.Parameters.Count; index++)
        {
            var parameter = loader.Parameters[index];

            if (string.Equals(NormalizeLoaderType(parameter.Type), "CancellationToken", StringComparison.Ordinal))
            {
                arguments.Add("cancellationToken");
                continue;
            }

            if (index == loader.IdentityIndex)
            {
                arguments.Add("{identity}");
                continue;
            }

            compositeCount++;
            var paramPascal = Naming.Pascal(parameter.Name);
            var match = inputProperties.FirstOrDefault(property =>
                !string.Equals(property, identityProperty, StringComparison.Ordinal)
                && (string.Equals(property, paramPascal, StringComparison.Ordinal)
                    || string.Equals(property + "Id", paramPascal, StringComparison.Ordinal)
                    || string.Equals(property, paramPascal + "Id", StringComparison.Ordinal)));

            if (match is null)
            {
                return (loader, null, compositeCount);
            }

            arguments.Add("message." + match);
        }

        return (loader, arguments, compositeCount);
    }

    /// <summary>The PascalCase property names of every top-level caller input of a use case record, in record order.</summary>
    /// <param name="record">The use case record.</param>
    /// <returns>The input property names.</returns>
    private static List<string> InputPropertiesOf(Record record)
    {
        var properties = new List<string>();

        foreach (var node in record.Objects(RecordFields.Inputs))
        {
            var name = TextOf(node, RecordFields.Name);

            if (!SyncPlan.IsTopLevelFieldName(name)
                || string.Equals(TextOf(node, RecordFields.Origin), "derived", StringComparison.Ordinal))
            {
                continue;
            }

            properties.Add(ScaffoldNaming.PropertyName(name!));
        }

        return properties;
    }

    /// <summary>The <c>GetByIdAsync</c> and <c>FindByIdAsync</c> signatures the repository interface of one aggregate declares in its Domain folder.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="rootName">The aggregate root type name.</param>
    /// <param name="interfaceDeclared">Whether an <c>I{Root}Repository</c> interface declaration stands in the folder.</param>
    /// <returns>The loader signatures in declaration order.</returns>
    private static List<RepositoryLoaderMethod> RepositoryLoaderMethodsOf(string domainFolder, string rootName, out bool interfaceDeclared)
    {
        interfaceDeclared = false;
        var loaders = new List<RepositoryLoaderMethod>();

        if (!Directory.Exists(domainFolder))
        {
            return loaders;
        }

        var interfaceName = "I" + rootName + "Repository";
        var identityType = rootName + "Id";

        foreach (var file in Directory.EnumerateFiles(domainFolder, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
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

            foreach (var declaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, interfaceName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                interfaceDeclared = true;

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (method.Identifier.ValueText is not ("GetByIdAsync" or "FindByIdAsync"))
                    {
                        continue;
                    }

                    var parameters = method.ParameterList.Parameters
                        .Select(parameter => (Type: parameter.Type?.ToString() ?? "", Name: parameter.Identifier.ValueText))
                        .ToList();
                    var identityIndex = -1;

                    for (var index = 0; index < parameters.Count; index++)
                    {
                        if (string.Equals(NormalizeLoaderType(parameters[index].Type), identityType, StringComparison.OrdinalIgnoreCase))
                        {
                            identityIndex = index;
                            break;
                        }
                    }

                    loaders.Add(new RepositoryLoaderMethod(
                        method.Identifier.ValueText,
                        parameters,
                        identityIndex,
                        HasNullableTaskReturn(method.ReturnType)));
                }
            }
        }

        return loaders;
    }

    /// <summary>Whether a repository loader return type wraps a nullable aggregate (<c>Task&lt;T?&gt;</c> or <c>ValueTask&lt;T?&gt;</c>).</summary>
    /// <param name="returnType">The loader method return type syntax.</param>
    /// <returns>True when the inner awaited type is nullable.</returns>
    private static bool HasNullableTaskReturn(Microsoft.CodeAnalysis.CSharp.Syntax.TypeSyntax returnType) =>
        returnType is Microsoft.CodeAnalysis.CSharp.Syntax.GenericNameSyntax generic
        && generic.TypeArgumentList.Arguments.Count == 1
        && generic.TypeArgumentList.Arguments[0] is Microsoft.CodeAnalysis.CSharp.Syntax.NullableTypeSyntax;

    /// <summary>The simple type name of one loader parameter type text: the last dotted segment without a nullable suffix or global qualifier.</summary>
    /// <param name="typeText">The rendered parameter type text.</param>
    /// <returns>The simple type name.</returns>
    private static string NormalizeLoaderType(string typeText)
    {
        var trimmed = typeText.Trim().TrimEnd('?');
        var alias = trimmed.LastIndexOf("::", StringComparison.Ordinal);
        var unqualified = alias >= 0 ? trimmed[(alias + 2)..] : trimmed;
        var dot = unqualified.LastIndexOf('.');

        return dot >= 0 ? unqualified[(dot + 1)..] : unqualified;
    }

    /// <summary>The identifying input of one read aggregate: its name as written and whether the record requires it, or null when no caller input identifies the aggregate.</summary>
    /// <param name="record">The use case record.</param>
    /// <param name="aggregateId">The read aggregate identifier without any fragment suffix.</param>
    /// <returns>The input name and required flag, or null.</returns>
    private static (string Name, bool Required)? IdentifyingInputOf(Record record, string aggregateId)
    {
        foreach (var node in record.Objects(RecordFields.Inputs))
        {
            var name = TextOf(node, RecordFields.Name);

            if (!SyncPlan.IsTopLevelFieldName(name)
                || string.Equals(TextOf(node, RecordFields.Origin), "derived", StringComparison.Ordinal))
            {
                continue;
            }

            if (TextOf(node, RecordFields.Identifies) is { Length: > 0 } identifies
                && string.Equals(SyncNaming.StripFragment(identifies), aggregateId, StringComparison.Ordinal))
            {
                var required = node.ValueKind == JsonValueKind.Object
                    && node.TryGetProperty(RecordFields.Required, out var flag)
                    && flag.ValueKind == JsonValueKind.True;

                return (name!, required);
            }
        }

        return null;
    }

    /// <summary>Finds a hand-written context or context loader type in the use-case folder.</summary>
    /// <param name="useCaseFolder">The absolute use-case folder path.</param>
    /// <param name="contextTypeName">The expected generated context type name.</param>
    /// <param name="loaderTypeName">The expected generated loader type name.</param>
    /// <param name="trigger">The suppression trigger when a hand-written type is found, or null.</param>
    /// <returns>The suppressing file path, or null when no hand-written context type stands there.</returns>
    private static string? FindHandWrittenContextType(
        string useCaseFolder,
        string contextTypeName,
        string loaderTypeName,
        out string? trigger)
    {
        trigger = null;

        if (!Directory.Exists(useCaseFolder))
        {
            return null;
        }

        foreach (var file in Directory.EnumerateFiles(useCaseFolder, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || SyncPlan.IsDeletedPath(file))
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

                if (string.Equals(type.Identifier.ValueText, contextTypeName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(type.Identifier.ValueText, loaderTypeName, StringComparison.OrdinalIgnoreCase))
                {
                    trigger = type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
                        ? "partial-companion"
                        : "non-partial-type";
                    return file;
                }
            }
        }

        return null;
    }

    /// <summary>Finds a hand-written loader under <c>Application/Contexts</c> that already implements a LiteBus context loader for <paramref name="messageName"/>.</summary>
    /// <param name="moduleFolder">The owning module folder path.</param>
    /// <param name="messageName">The inbound message type name.</param>
    /// <returns>The suppressing file path, or null when no non-generated context loader in the module's shared Contexts folder handles <paramref name="messageName"/>.</returns>
    private static string? HasHandWrittenModuleContextLoader(string moduleFolder, string messageName)
    {
        var contextsFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "Contexts");

        if (!Directory.Exists(contextsFolder))
        {
            return null;
        }

        foreach (var file in Directory.EnumerateFiles(contextsFolder, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || SyncPlan.IsDeletedPath(file))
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

            if (!text.Contains(messageName, StringComparison.Ordinal))
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();

            foreach (var type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (type.Parent is TypeDeclarationSyntax || type.BaseList is null)
                {
                    continue;
                }

                foreach (var baseType in type.BaseList.Types)
                {
                    var generic = baseType.Type as GenericNameSyntax
                        ?? (baseType.Type as QualifiedNameSyntax)?.Right as GenericNameSyntax;

                    if (generic is null
                        || generic.TypeArgumentList.Arguments.Count < 1
                        || generic.Identifier.ValueText is not ("IMessageContextLoader" or "ICommandContextLoader" or "IQueryContextLoader"))
                    {
                        continue;
                    }

                    var firstArg = generic.TypeArgumentList.Arguments[0];
                    var argName = firstArg switch
                    {
                        IdentifierNameSyntax id => id.Identifier.ValueText,
                        QualifiedNameSyntax q => q.Right.Identifier.ValueText,
                        AliasQualifiedNameSyntax a => a.Name.Identifier.ValueText,
                        _ => null,
                    };

                    if (string.Equals(argName, messageName, StringComparison.Ordinal))
                    {
                        return file;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Records one suppressed audit entry for a context or context loader file a hand-written file replaces.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The use case record identifier.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="suppressorPath">The absolute hand-written suppressor path.</param>
    /// <param name="trigger">The suppression trigger identifier.</param>
    /// <param name="reason">The suppression reason.</param>
    private static void RecordContextSuppressedAudit(ProjectModel model, string kind, string module, string recordId, string targetPath, string suppressorPath, string trigger, string reason) =>
        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            kind,
            module,
            recordId,
            Path.GetRelativePath(model.Config.Root, targetPath).Replace('\\', '/'),
            "suppressed",
            Path.GetRelativePath(model.Config.Root, suppressorPath).Replace('\\', '/'),
            trigger,
            reason));

    /// <summary>Whether a hand-written message handler in the use-case folder handles its own loading without the generated context type.</summary>
    /// <param name="useCaseFolder">The absolute use-case folder path.</param>
    /// <param name="messageName">The inbound message type name.</param>
    /// <param name="contextTypeName">The expected generated context type name.</param>
    /// <returns>True when a hand-written handler file stands in the folder and does not reference the context type.</returns>
    private static bool HasHandWrittenHandlerWithoutContext(
        string useCaseFolder,
        string messageName,
        string contextTypeName)
    {
        var handlerPath = Path.Combine(useCaseFolder, $"{messageName}Handler.cs");

        if (!File.Exists(handlerPath) || SyncPlan.IsDeletedPath(handlerPath))
        {
            return false;
        }

        string text;
        try
        {
            text = File.ReadAllText(handlerPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(text).GetRoot();

        return !root.DescendantNodes().OfType<IdentifierNameSyntax>()
            .Any(identifier => string.Equals(identifier.Identifier.ValueText, contextTypeName, StringComparison.Ordinal));
    }

    /// <summary>Trims a trailing <c>.Contracts</c> segment from a resolved module namespace pattern.</summary>
    /// <param name="resolved">The resolved namespace string.</param>
    /// <returns>The namespace without a trailing <c>.Contracts</c> segment.</returns>
    private static string TrimLayerSuffix(string resolved) =>
        resolved.EndsWith(".Contracts", StringComparison.Ordinal)
            ? resolved[..^".Contracts".Length]
            : resolved;

    /// <summary>The plural aggregate folder segment of a use case, or null for a module-level use case.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <returns>The PascalCase plural aggregate folder segment, or null.</returns>
    private static string? AggregateSegmentOf(ProjectModel model, Record record)
    {
        var aggregate = UseCaseQueries.AggregateOf(model, record);

        return aggregate is not null
            && Identifiers.TrySplit(aggregate.Id, out _, out _, out var holder)
            && holder.Length > 0
                ? Naming.PluralPascal(holder)
                : null;
    }

    /// <summary>Reads an optional string property or returns null.</summary>
    /// <param name="node">The JSON element to inspect.</param>
    /// <param name="name">The property name to read.</param>
    /// <returns>The string value if present, or null.</returns>
    private static string? TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>The per-slice context loaders part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated per-slice message context and context loader files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectContextLoaders(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ContextLoadersRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
