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
///     Renders the command handlers the use case records determine: one
///     <c>internal sealed partial class {Message}Handler</c> implementing
///     <c>ICommandHandler&lt;{Message}, {Result}&gt;</c> under
///     <c>Application/UseCases/{Aggregates}/{Stem}/</c>, loading the written aggregate
///     through its repository (or creating it through the static factory a creation
///     transition names), calling the aggregate act with the command arguments,
///     staging the change, and mapping the result from the aggregate or the command.
///     A hand-written partial companion may implement the <c>OnAfterAct</c> and
///     <c>ConfigureAudit</c> sync hooks and the <c>BeforeActAsync</c> and
///     <c>AfterActAsync</c> hooks the generated file calls only when the companion
///     defines them, so no declaration-only <c>partial Task</c> method is ever emitted.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class CommandHandlersRenderer
{
    /// <summary>Resolved command handler plan for one command use case.</summary>
    /// <param name="UseCaseId">The use case record identifier.</param>
    /// <param name="Summary">The handler class summary text.</param>
    /// <param name="MessageName">The command type name, such as <c>ExtendLoanCommand</c>.</param>
    /// <param name="ResultName">The result type name, such as <c>ExtendLoanCommandResult</c>.</param>
    /// <param name="AppNamespace">The Application use-case namespace.</param>
    /// <param name="InputsNamespace">The namespace holding the command type.</param>
    /// <param name="OutputsNamespace">The namespace holding the result type.</param>
    /// <param name="DomainNamespace">The Domain namespace of the written aggregate.</param>
    /// <param name="AggregateType">The aggregate root type name, such as <c>Loan</c>.</param>
    /// <param name="AggregateName">The aggregate name in kebab-case, such as loan.</param>
    /// <param name="Variable">The aggregate local variable name, such as loan.</param>
    /// <param name="RepositoryType">The repository interface type name, such as <c>ILoanRepository</c>.</param>
    /// <param name="RepositoryField">The repository field name, such as <c>_loanRepository</c>.</param>
    /// <param name="RepositoryParameter">The repository constructor parameter name, such as loanRepository.</param>
    /// <param name="AggregateCall">The factory call of a creation, or the awaited load call of an instance act.</param>
    /// <param name="Creation">Whether the command creates the aggregate through the factory call.</param>
    /// <param name="LoadNeedsGuard">Whether the load resolves through a nullable find and needs a null guard.</param>
    /// <param name="ActArguments">The act argument expressions in record order; empty for a creation.</param>
    /// <param name="ActName">The aggregate act the handler calls.</param>
    /// <param name="Removal">Whether the handler stages a removal instead of a store.</param>
    /// <param name="Conditional">Whether the act returns bool, so staging runs only when the act reports a change.</param>
    /// <param name="ResultExpression">The result construction expression the handler returns.</param>
    /// <param name="ClockType">The injected clock type name, or null when no act argument takes a timestamp.</param>
    /// <param name="ClockField">The clock field name, or null when no clock is injected.</param>
    /// <param name="ClockUsing">The extra using the clock type needs, or null for <c>TimeProvider</c>.</param>
    /// <param name="HasBeforeAct">Whether a hand-written companion defines <c>BeforeActAsync</c>.</param>
    /// <param name="HasAfterAct">Whether a hand-written companion defines <c>AfterActAsync</c>.</param>
    /// <param name="HasAudit">Whether a hand-written companion implements <c>ConfigureAudit</c>, so the audit scope is injected.</param>
    public sealed record HandlerSpec(
        string UseCaseId,
        string Summary,
        string MessageName,
        string ResultName,
        string AppNamespace,
        string InputsNamespace,
        string OutputsNamespace,
        string DomainNamespace,
        string AggregateType,
        string AggregateName,
        string Variable,
        string RepositoryType,
        string RepositoryField,
        string RepositoryParameter,
        string AggregateCall,
        bool Creation,
        bool LoadNeedsGuard,
        IReadOnlyList<string> ActArguments,
        string ActName,
        bool Removal,
        bool Conditional,
        string ResultExpression,
        string? ClockType,
        string? ClockField,
        string? ClockUsing,
        bool HasBeforeAct,
        bool HasAfterAct,
        bool HasAudit);

    /// <summary>The use-case verbs that declare the removal of the aggregate they write, matching the repository renderers.</summary>
    private static readonly HashSet<string> DeletionVerbs = new(StringComparer.Ordinal) { "remove", "delete", "erase" };

    /// <summary>The act argument names that take the injected clock timestamp instead of a command property.</summary>
    private static readonly HashSet<string> ClockArgumentNames = new(StringComparer.Ordinal) { "HandledAt", "Now", "UtcNow", "OccurredAt" };

    /// <summary>The base type names of a hand-written message parser, whose presence keeps the handler hand-written.</summary>
    private static readonly HashSet<string> ParserTypeNames = new(StringComparer.Ordinal) { "IParsedMessage", "ICommandParser", "IQueryParser", "IMessageParser" };

    /// <summary>The most positional result fields the style budget allows before the result takes init properties.</summary>
    private const int MaxPositionalFields = 6;

    /// <summary>
    ///     Collects one generated partial command handler per command use case the records
    ///     determine: the command writes exactly the aggregate whose folder holds it, reads
    ///     nothing, declares no consistency guard or inline effect, maps every act argument
    ///     from the command (or the clock), and maps every output through the closed result
    ///     table. A hand-written non-partial handler, a hand-written <c>HandleAsync</c>, or any
    ///     type in the use-case subtree implementing the command handler contract silently
    ///     suppresses generation. Every other undetermined command reports one actionable
    ///     sync error and renders no file.
    /// </summary>
    /// <param name="model">The built project model holding the use case records.</param>
    /// <param name="target">The validated <c>command-handlers</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    /// <param name="warnings">The optional warning list for non-blocking Tier A/B shape-gate skips; defaults to <paramref name="errors" /> when null.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors,
        List<string>? warnings = null)
    {
        var shapeWarnings = warnings ?? errors;
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.UseCase && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (record.Field(RecordFields.Kind) != "command")
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out var module, out var useCaseName)
                || module is null
                || useCaseName.Length == 0)
            {
                continue;
            }

            var aggregate = UseCaseQueries.AggregateOf(model, record);

            if (aggregate is null
                || !Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggregateName)
                || aggregateName.Length == 0)
            {
                continue;
            }

            var stem = Naming.Pascal(useCaseName);
            var messageName = UseCaseMessagesRenderer.MessageNameOf(stem, "command");
            var resultName = UseCaseMessagesRenderer.ResultNameOf(stem, "command");
            var segment = Naming.PluralPascal(aggregateName);
            var aggregatePascal = Naming.Pascal(aggregateName);
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var appNamespace = $"{moduleNamespace}.Application.UseCases.{segment}.{stem}";
            var (inputsNamespace, outputsNamespace) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", segment, stem);
            var domainFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Domain", segment);
            var inspection = InspectUseCaseFolder(useCaseFolder, messageName);

            if (inspection.Suppressed)
            {
                continue;
            }

            if (inspection.HasParser)
            {
                errors.Add($"Use case '{record.Id}' has a hand-written message parser; command-handlers leaves parsed commands hand-written.");
                continue;
            }

            if (!SyncPlan.UseCaseMessageExists(model, record, module, moduleFolder, contractsFolder, messageName))
            {
                continue;
            }

            if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, messageName, ignoreCase: true) is { } declaredMessage)
            {
                messageName = declaredMessage.TypeName;
                inputsNamespace = declaredMessage.Namespace;
            }

            if (SyncPlan.FindDeclaredType(model, moduleFolder, contractsFolder, resultName, ignoreCase: true) is { } declaredResult)
            {
                resultName = declaredResult.TypeName;
                outputsNamespace = declaredResult.Namespace;
            }

            var writes = record.Ids(RecordFields.Writes);

            if (writes.Count != 1 || !string.Equals(writes[0], aggregate.Id, StringComparison.Ordinal))
            {
                shapeWarnings.Add(
                    $"Use case '{record.Id}' writes {(writes.Count == 0 ? "nothing" : string.Join(", ", writes))} but sits under aggregate '{aggregate.Id}'; command-handlers generates only commands writing exactly their aggregate.");
                continue;
            }

            var otherReads = record.Ids(RecordFields.Reads)
                .Where(read => !string.Equals(read, aggregate.Id, StringComparison.Ordinal))
                .ToList();

            if (otherReads.Count > 0)
            {
                shapeWarnings.Add($"Use case '{record.Id}' reads {string.Join(", ", otherReads)}; command-handlers generates only commands that read nothing.");
                continue;
            }

            if (HasConsistencyGuards(record))
            {
                errors.Add($"Use case '{record.Id}' declares consistency guards; command-handlers leaves guarded commands hand-written.");
                continue;
            }

            if (HasInlineEffect(record))
            {
                errors.Add($"Use case '{record.Id}' declares an inline effect; command-handlers leaves inline effects hand-written.");
                continue;
            }

            var inputs = ScaffoldPlan.ReadInputs(record)
                .Where(input => SyncPlan.IsTopLevelFieldName(input.Name)
                    && !string.Equals(input.Origin, "derived", StringComparison.Ordinal))
                .ToList();
            var inputNodes = record.Objects(RecordFields.Inputs)
                .Where(node => SyncPlan.IsTopLevelFieldName(SyncPlan.EntryText(node, RecordFields.Name))
                    && !string.Equals(SyncPlan.EntryText(node, RecordFields.Origin), "derived", StringComparison.Ordinal))
                .GroupBy(node => SyncPlan.EntryText(node, RecordFields.Name), StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            var loaders = inputs
                .Where(input => MatchesWrittenAggregate(input, aggregateName, aggregatePascal, module))
                .ToList();
            var transitions = aggregate.Transitions();
            var creationTransition = transitions.Any(transition =>
                string.Equals(transition.From.Trim(), "-", StringComparison.Ordinal)
                && string.Equals(SyncNaming.StripFragment(transition.MovedBy.Trim()), record.Id, StringComparison.Ordinal));
            var stateless = aggregate.Objects(RecordFields.States).Count == 0 && transitions.Count == 0;
            var creation = creationTransition || (stateless && loaders.Count == 0);
            ScaffoldPlan.ScaffoldInput? loader = null;

            if (!creation)
            {
                if (loaders.Count == 0)
                {
                    shapeWarnings.Add($"Use case '{record.Id}' names no input identifying {aggregatePascal}Id to load; add one or declare a creation transition moved by the use case.");
                    continue;
                }

                var callerLoaders = loaders.Where(input => input.Origin == "caller").ToList();
                var candidates = callerLoaders.Count == 1 ? callerLoaders : loaders;

                if (candidates.Count != 1)
                {
                    errors.Add($"Use case '{record.Id}' names {candidates.Count} inputs identifying {aggregatePascal}Id; keep exactly one loader input.");
                    continue;
                }

                loader = candidates[0];
            }

            var variable = char.ToLowerInvariant(aggregatePascal[0]) + aggregatePascal[1..];
            var repositoryType = "I" + aggregatePascal + "Repository";
            var repositoryField = "_" + variable + "Repository";
            string aggregateCall = "";
            var loadNeedsGuard = false;
            var excludedLoaderInputs = new HashSet<ScaffoldPlan.ScaffoldInput>(ReferenceEqualityComparer.Instance);

            if (!creation)
            {
                var load = LoadCallOf(record, domainFolder, aggregatePascal, loader!, inputs, repositoryField, errors, out loadNeedsGuard, out var boundInputs);

                if (load is null)
                {
                    continue;
                }

                aggregateCall = load;
                excludedLoaderInputs.Add(loader!);

                foreach (var boundInput in boundInputs)
                {
                    excludedLoaderInputs.Add(boundInput);
                }
            }

            var actInputs = creation ? inputs : inputs.Where(input => !excludedLoaderInputs.Contains(input)).ToList();
            var refusal = ActRefusalOf(record, actInputs, inputNodes, stem);

            if (refusal is not null)
            {
                errors.Add(refusal);
                continue;
            }

            var actSignature = InspectAggregateAct(domainFolder, aggregatePascal, stem, creation, actInputs.Count);
            var (clockType, clockField, clockExpression, clockUsing) = ClockOf(model, target, moduleNamespace, actInputs, actSignature.ClockParameterIndex >= 0);
            var actArguments = BuildActArguments(actInputs, actSignature.ClockParameterIndex, clockExpression);

            if (creation)
            {
                aggregateCall = $"{aggregatePascal}.{stem}({string.Join(", ", actArguments)})";
            }

            var messagesTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "use-case-messages" && item.Stack == "dotnet");
            var result = ResultExpressionOf(record, aggregate, module, aggregateName, aggregatePascal, variable, messageName, resultName, messagesTarget?.RecordStyle, useCaseFolder, moduleFolder, segment, stem, out var refusal2);

            if (refusal2 is not null)
            {
                errors.Add(refusal2);
                continue;
            }

            var spec = new HandlerSpec(
                record.Id,
                SummaryOf(record),
                messageName,
                resultName,
                appNamespace,
                inputsNamespace,
                outputsNamespace,
                $"{moduleNamespace}.Domain.{segment}",
                aggregatePascal,
                aggregateName,
                variable,
                repositoryType,
                repositoryField,
                variable + "Repository",
                aggregateCall,
                creation,
                loadNeedsGuard,
                creation ? [] : actArguments,
                stem,
                DeletionVerbs.Contains(useCaseName.Split('-')[0]),
                !creation && actSignature.ReturnsBool,
                result!,
                clockType,
                clockField,
                clockUsing,
                inspection.HasBeforeAct,
                inspection.HasAfterAct,
                inspection.HasAudit);

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(useCaseFolder, $"{messageName}Handler.generated.cs"),
                RenderDotnet(spec)));
        }
    }

    /// <summary>
    ///     Renders one command handler as C#: an <c>internal sealed partial class</c>
    ///     implementing <c>ICommandHandler&lt;{Message}, {Result}&gt;</c> with explicit
    ///     constructor-injected fields, calling a companion <c>BeforeActAsync</c> only when
    ///     one exists, creating or loading the aggregate, calling the act (staging inside
    ///     the act result when the act returns bool), invoking the always-declared
    ///     <c>OnAfterAct</c> hook and <c>ConfigureAudit</c> when the audit scope is injected,
    ///     calling a companion <c>AfterActAsync</c> only when one exists, and returning the
    ///     mapped result.
    /// </summary>
    /// <param name="spec">The resolved command handler specification.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderDotnet(HandlerSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "LiteBus.Auditing.Abstractions",
            "LiteBus.Commands.Abstractions",
            "System",
            "System.Threading",
            "System.Threading.Tasks",
            spec.InputsNamespace,
            spec.OutputsNamespace,
            spec.DomainNamespace,
        };

        if (spec.ClockUsing is { Length: > 0 } clockUsing)
        {
            usings.Add(clockUsing);
        }

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {spec.AppNamespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines(spec.Summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.UseCaseId));
        lines.Add($"internal sealed partial class {spec.MessageName}Handler : ICommandHandler<{spec.MessageName}, {spec.ResultName}>");
        lines.Add("{");
        lines.Add($"    /// <summary>The {spec.AggregateName} store the handler loads and stages.</summary>");
        lines.Add($"    private readonly {spec.RepositoryType} {spec.RepositoryField};");

        if (spec.ClockType is not null && spec.ClockField is not null)
        {
            lines.Add("");
            lines.Add($"    /// <summary>The {spec.ClockType} the handler stamps act timestamps from.</summary>");
            lines.Add($"    private readonly {spec.ClockType} {spec.ClockField};");
        }

        if (spec.HasAudit)
        {
            lines.Add("");
            lines.Add("    /// <summary>The audit scope the handler configures for the command.</summary>");
            lines.Add($"    private readonly IAuditScope _auditScope;");
        }

        var parameters = new List<string> { $"{spec.RepositoryType} {spec.RepositoryParameter}" };

        if (spec.ClockType is not null && spec.ClockField is not null)
        {
            parameters.Add($"{spec.ClockType} {spec.ClockField[1..]}");
        }

        if (spec.HasAudit)
        {
            parameters.Add("IAuditScope auditScope");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Initializes a new instance of the <see cref=\"{spec.MessageName}Handler\"/> class.</summary>");
        lines.Add($"    /// <param name=\"{spec.RepositoryParameter}\">The {spec.AggregateName} store the handler loads and stages.</param>");

        if (spec.ClockType is not null && spec.ClockField is not null)
        {
            lines.Add($"    /// <param name=\"{spec.ClockField[1..]}\">The {spec.ClockType} the handler stamps act timestamps from.</param>");
        }

        if (spec.HasAudit)
        {
            lines.Add("    /// <param name=\"auditScope\">The audit scope the handler configures for the command.</param>");
        }

        lines.Add($"    public {spec.MessageName}Handler({string.Join(", ", parameters)})");
        lines.Add("    {");
        lines.Add($"        {spec.RepositoryField} = {spec.RepositoryParameter};");

        if (spec.ClockField is not null)
        {
            lines.Add($"        {spec.ClockField} = {spec.ClockField[1..]};");
        }

        if (spec.HasAudit)
        {
            lines.Add("        _auditScope = auditScope;");
        }

        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Handles the message: loads or creates the aggregate, calls the act, and stages the change.</summary>");
        lines.Add("    /// <param name=\"command\">The command to handle.</param>");
        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");
        lines.Add("    /// <returns>The command result.</returns>");
        lines.Add($"    public async Task<{spec.ResultName}> HandleAsync({spec.MessageName} command, CancellationToken cancellationToken)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(command);");

        if (spec.HasBeforeAct)
        {
            lines.Add("");
            lines.Add("        await BeforeActAsync(command, cancellationToken).ConfigureAwait(false);");
        }

        lines.Add("");
        lines.Add($"        var {spec.Variable} = {spec.AggregateCall};");

        if (spec.LoadNeedsGuard)
        {
            lines.Add("");
            lines.Add($"        if ({spec.Variable} is null)");
            lines.Add("        {");
            lines.Add($"            throw new InvalidOperationException(\"The {SyncNaming.EscapeLiteral(spec.AggregateName)} was not found.\");");
            lines.Add("        }");
        }

        AppendAct(lines, spec);
        lines.Add("");
        lines.Add($"        return {spec.ResultExpression};");
        lines.Add("    }");
        lines.Add("");
        lines.Add("    /// <summary>Allows a hand-written partial companion to react after the act runs.</summary>");
        lines.Add("    /// <param name=\"command\">The command being handled.</param>");
        lines.Add($"    /// <param name=\"{spec.Variable}\">The loaded or created aggregate.</param>");
        lines.Add($"    partial void OnAfterAct({spec.MessageName} command, {spec.AggregateType} {spec.Variable});");
        lines.Add("");
        lines.Add("    /// <summary>Allows a hand-written partial companion to configure the audit scope of the command.</summary>");
        lines.Add("    /// <param name=\"command\">The command being handled.</param>");
        lines.Add($"    /// <param name=\"{spec.Variable}\">The loaded or created aggregate.</param>");
        lines.Add("    /// <param name=\"auditScope\">The audit scope to configure.</param>");
        lines.Add($"    partial void ConfigureAudit({spec.MessageName} command, {spec.AggregateType} {spec.Variable}, IAuditScope auditScope);");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Appends the act, hook, and staging lines of <c>HandleAsync</c> for one handler specification.</summary>
    /// <param name="lines">The file lines built so far.</param>
    /// <param name="spec">The resolved command handler specification.</param>
    private static void AppendAct(List<string> lines, HandlerSpec spec)
    {
        var stage = spec.Removal
            ? $"{spec.RepositoryField}.Remove({spec.Variable});"
            : $"{spec.RepositoryField}.Store({spec.Variable});";
        var hooks = new List<string> { $"OnAfterAct(command, {spec.Variable});" };

        if (spec.HasAudit)
        {
            hooks.Add($"ConfigureAudit(command, {spec.Variable}, _auditScope);");
        }

        if (spec.HasAfterAct)
        {
            hooks.Add($"await AfterActAsync(command, {spec.Variable}, cancellationToken).ConfigureAwait(false);");
        }

        lines.Add("");

        if (spec.Creation)
        {
            foreach (var hook in hooks)
            {
                lines.Add($"        {hook}");
            }

            lines.Add($"        {stage}");

            return;
        }

        var call = $"{spec.Variable}.{spec.ActName}({string.Join(", ", spec.ActArguments)})";

        if (spec.Conditional)
        {
            lines.Add($"        if ({call})");
            lines.Add("        {");

            foreach (var hook in hooks)
            {
                lines.Add($"            {hook}");
            }

            lines.Add($"            {stage}");
            lines.Add("        }");

            return;
        }

        lines.Add($"        {call};");

        foreach (var hook in hooks)
        {
            lines.Add($"        {hook}");
        }

        lines.Add($"        {stage}");
    }

    /// <summary>The refusal for one act argument the closed mapping cannot carry, or null when every argument maps.</summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="actInputs">The inputs the act call passes, in record order.</param>
    /// <param name="inputNodes">The raw input nodes by field name.</param>
    /// <param name="actName">The aggregate act the handler calls.</param>
    /// <returns>The actionable sync error, or null when the act arguments map.</returns>
    private static string? ActRefusalOf(
        Record record,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> actInputs,
        Dictionary<string, JsonElement> inputNodes,
        string actName)
    {
        foreach (var input in actInputs)
        {
            inputNodes.TryGetValue(input.Name, out var node);
            var type = node.ValueKind == JsonValueKind.Object ? SyncPlan.EntryText(node, RecordFields.Type) : input.Type;

            if (type == "file")
            {
                return $"Use case '{record.Id}' input '{input.Name}' is a file passed to {actName}; command-handlers maps only scalar act arguments.";
            }

            if (type == "object" || input.RowFields is not null)
            {
                return $"Use case '{record.Id}' input '{input.Name}' is a {(type == "object" ? "object" : "row list")} passed to {actName}; command-handlers maps only scalar act arguments.";
            }
        }

        return null;
    }

    /// <summary>The clock injection one command needs: none when neither the act inputs nor the Domain act signature declare a timestamp argument, else the configured abstraction.</summary>
    /// <param name="model">The built project model used to resolve Platform type namespaces.</param>
    /// <param name="target">The validated <c>command-handlers</c> sync target.</param>
    /// <param name="moduleNamespace">The resolved module namespace of the command.</param>
    /// <param name="actInputs">The inputs the act call passes, in record order.</param>
    /// <param name="domainHasClockParameter">Whether the Domain act or factory declares a clock parameter beyond <paramref name="actInputs" />.</param>
    /// <returns>The clock type, field, timestamp expression, and extra using; all null when no clock binds.</returns>
    private static (string? TypeName, string? FieldName, string? Expression, string? Using) ClockOf(
        ProjectModel model,
        SyncTarget target,
        string moduleNamespace,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> actInputs,
        bool domainHasClockParameter)
    {
        if (!domainHasClockParameter && !actInputs.Any(input => ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(input.Name))))
        {
            return (null, null, null, null);
        }

        var (typeName, fieldName, expression) = SyncPlan.ClockAbstractionOf(target.ClockAbstraction);
        var root = moduleNamespace.Split('.')[0];
        var usingName = target.ClockAbstraction switch
        {
            "execution-context" => "LiteBus.Messaging.Abstractions",
            "handled-clock" => PlatformTypeLocator.ResolveNamespace(model, "IHandledClock", $"{root}.Platform.Messaging"),
            _ => null,
        };

        return (typeName, fieldName, expression, usingName);
    }

    /// <summary>Builds the ordered argument expressions for the aggregate act or creation factory, substituting the clock expression for named timestamp inputs or inserting a Domain-declared clock parameter.</summary>
    /// <param name="actInputs">The command inputs forwarded to the act.</param>
    /// <param name="domainClockParameterIndex">The parameter index of a Domain-declared clock argument not present in <paramref name="actInputs" />, or -1.</param>
    /// <param name="clockExpression">The bound clock timestamp expression, or null when no clock is bound.</param>
    /// <returns>The ordered C# argument expressions.</returns>
    private static List<string> BuildActArguments(
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> actInputs,
        int domainClockParameterIndex,
        string? clockExpression)
    {
        var hasInputClock = actInputs.Any(input => ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(input.Name)));
        var arguments = actInputs
            .Select(input => ClockArgumentNames.Contains(ScaffoldNaming.PropertyName(input.Name)) && clockExpression is not null
                ? clockExpression
                : "command." + ScaffoldNaming.PropertyName(input.Name))
            .ToList();

        if (!hasInputClock && domainClockParameterIndex >= 0 && clockExpression is not null)
        {
            var insertAt = Math.Min(domainClockParameterIndex, arguments.Count);
            arguments.Insert(insertAt, clockExpression);
        }

        return arguments;
    }

    /// <summary>Whether one command input identifies the written aggregate rather than an unrelated module's aggregate of the same short name.</summary>
    /// <param name="input">The command input under test.</param>
    /// <param name="aggregateName">The written aggregate name in kebab-case.</param>
    /// <param name="aggregatePascal">The written aggregate type name in PascalCase.</param>
    /// <param name="module">The owning module name.</param>
    /// <returns>True when the input carries the typed identity of the written aggregate.</returns>
    private static bool MatchesWrittenAggregate(
        ScaffoldPlan.ScaffoldInput input,
        string aggregateName,
        string aggregatePascal,
        string module)
    {
        if (input.Type != "id")
        {
            return false;
        }

        if (SyncNaming.TrySplitAggregateIdentifies(input.Identifies, out var idModule, out var idAggregate))
        {
            return string.Equals(idAggregate, aggregateName, StringComparison.Ordinal)
                && (idModule is null || string.Equals(idModule, module, StringComparison.Ordinal));
        }

        return ScaffoldNaming.IdType(input.Identifies) == aggregatePascal + "Id";
    }

    /// <summary>
    ///     The awaited load call of one instance act: the repository interface loader the
    ///     Domain folder declares, binding composite parameters ahead of the aggregate
    ///     identity from matching command inputs, or the plain <c>GetByIdAsync</c> load when
    ///     no interface declares a loader.
    /// </summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="domainFolder">The Domain folder of the written aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="loader">The loader input identifying the written aggregate.</param>
    /// <param name="inputs">Every input of the command, in record order.</param>
    /// <param name="repositoryField">The repository field name.</param>
    /// <param name="errors">The error list receiving composite binding refusals.</param>
    /// <param name="needsGuard">Whether the chosen loader returns null for an unknown identity.</param>
    /// <param name="boundInputs">All inputs bound by the chosen loader signature.</param>
    /// <returns>The load call expression, or null when a composite parameter cannot bind.</returns>
    private static string? LoadCallOf(
        Record record,
        string domainFolder,
        string aggregatePascal,
        ScaffoldPlan.ScaffoldInput loader,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs,
        string repositoryField,
        List<string> errors,
        out bool needsGuard,
        out IReadOnlyList<ScaffoldPlan.ScaffoldInput> boundInputs)
    {
        needsGuard = false;
        boundInputs = [];
        var loaderProperty = ScaffoldNaming.PropertyName(loader.Name);
        var loaders = LoaderMethodsOf(domainFolder, aggregatePascal)
            .Where(method => method.IdentityIndex >= 0)
            .ToList();

        if (loaders.Count == 0)
        {
            boundInputs = [loader];
            return $"await {repositoryField}.GetByIdAsync(command.{loaderProperty}, cancellationToken).ConfigureAwait(false)";
        }

        var candidates = loaders
            .Select(method => BindLoaderMethod(method, loader, loaderProperty, inputs))
            .ToList();
        var bound = candidates
            .Where(candidate => candidate.Arguments is not null)
            .OrderBy(candidate => candidate.Method.Name == "GetByIdAsync" ? 0 : 1)
            .ThenByDescending(candidate => candidate.CompositeCount)
            .FirstOrDefault();

        if (bound.Arguments is not null)
        {
            needsGuard = bound.Method.Name == "FindByIdAsync" || bound.Method.NullableReturn;
            boundInputs = bound.BoundInputs;
            return $"await {repositoryField}.{bound.Method.Name}({string.Join(", ", bound.Arguments)}).ConfigureAwait(false)";
        }

        var failed = candidates
            .OrderBy(candidate => candidate.Method.Name == "GetByIdAsync" ? 0 : 1)
            .ThenBy(candidate => candidate.CompositeCount)
            .First();
        errors.Add($"Use case '{record.Id}' repository loader parameter '{failed.MissingParameter}' has no matching command input; command-handlers cannot bind composite keys.");
        return null;
    }

    /// <summary>Attempts to bind every parameter of one repository loader signature against the command inputs.</summary>
    /// <param name="method">The repository loader method signature.</param>
    /// <param name="loader">The aggregate identity loader input.</param>
    /// <param name="loaderProperty">The PascalCase property name of the loader input.</param>
    /// <param name="inputs">All declared command inputs in record order.</param>
    /// <returns>The bound call arguments (or null when a parameter fails to bind), the bound inputs, the composite key count, and any missing parameter name.</returns>
    private static (LoaderMethod Method, List<string>? Arguments, List<ScaffoldPlan.ScaffoldInput> BoundInputs, int CompositeCount, string? MissingParameter) BindLoaderMethod(
        LoaderMethod method,
        ScaffoldPlan.ScaffoldInput loader,
        string loaderProperty,
        IReadOnlyList<ScaffoldPlan.ScaffoldInput> inputs)
    {
        var arguments = new List<string>();
        var boundInputs = new List<ScaffoldPlan.ScaffoldInput>();
        var compositeCount = 0;

        for (var index = 0; index < method.Parameters.Count; index++)
        {
            var parameter = method.Parameters[index];
            var normalized = NormalizeType(parameter.Type);

            if (string.Equals(normalized, "CancellationToken", StringComparison.Ordinal))
            {
                arguments.Add("cancellationToken");
                continue;
            }

            if (index == method.IdentityIndex)
            {
                arguments.Add($"command.{loaderProperty}");
                boundInputs.Add(loader);
                continue;
            }

            compositeCount++;
            var paramNullable = parameter.Type.Trim().EndsWith('?');
            var match = inputs.FirstOrDefault(input =>
                !ReferenceEquals(input, loader)
                && string.Equals(ScaffoldNaming.PropertyName(input.Name), Naming.Pascal(parameter.Name), StringComparison.Ordinal));

            if (match is null)
            {
                match = inputs.FirstOrDefault(input =>
                {
                    if (ReferenceEquals(input, loader))
                    {
                        return false;
                    }

                    var inputType = InputTypeOf(input);
                    var inputNullable = inputType.EndsWith('?');

                    return string.Equals(inputType.TrimEnd('?'), normalized, StringComparison.Ordinal)
                        && (!inputNullable || paramNullable);
                });
            }

            if (match is null)
            {
                return (method, null, [], compositeCount, parameter.Name);
            }

            arguments.Add("command." + ScaffoldNaming.PropertyName(match.Name));
            boundInputs.Add(match);
        }

        return (method, arguments, boundInputs, compositeCount, null);
    }

    /// <summary>One repository loader signature read from the hand-written repository interface.</summary>
    /// <param name="Name">The loader method name.</param>
    /// <param name="Parameters">The declared parameters in order, each with its type text and name.</param>
    /// <param name="IdentityIndex">The index of the aggregate identity parameter, or -1 when none carries the typed identity.</param>
    /// <param name="NullableReturn">Whether the inner task result type is nullable.</param>
    private sealed record LoaderMethod(string Name, IReadOnlyList<(string Type, string Name)> Parameters, int IdentityIndex, bool NullableReturn);

    /// <summary>The result construction expression of one command, or null with a refusal when one output falls outside the closed mapping table.</summary>
    /// <param name="record">The command use case record.</param>
    /// <param name="aggregate">The written aggregate record.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="aggregateName">The aggregate name in kebab-case.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="variable">The aggregate local variable name.</param>
    /// <param name="messageName">The command type name.</param>
    /// <param name="resultName">The result type name.</param>
    /// <param name="recordStyle">The declared result record style, or null for the automatic threshold.</param>
    /// <param name="useCaseFolder">The use-case Application folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="refusal">The actionable sync error when an output does not map, or null.</param>
    /// <returns>The result construction expression, or null.</returns>
    private static string? ResultExpressionOf(
        Record record,
        Record aggregate,
        string module,
        string aggregateName,
        string aggregatePascal,
        string variable,
        string messageName,
        string resultName,
        string? recordStyle,
        string useCaseFolder,
        string moduleFolder,
        string segment,
        string stem,
        out string? refusal)
    {
        refusal = null;
        var emptyResult = HasExplicitEmptyOutputs(record)
            || HasEmptyHandWrittenResult(useCaseFolder, moduleFolder, segment, stem, resultName);

        if (emptyResult)
        {
            return $"new {resultName}()";
        }

        var outputs = UseCaseMessagesRenderer.ResultFieldsOf(record, "command", resultName, aggregateName);
        var inputFields = UseCaseMessagesRenderer.InputFieldsOf(record, messageName);
        var dataProperties = new Dictionary<string, (string BaseType, bool Nullable)>(StringComparer.Ordinal);

        foreach (var entry in aggregate.Objects(RecordFields.Data))
        {
            var name = SyncPlan.EntryText(entry, RecordFields.Name);
            var type = SyncPlan.EntryText(entry, RecordFields.Type);

            if (name.Length > 0 && type.Length > 0 && AggregateDataTypeOf(entry, type) is { } dataType)
            {
                var nullable = entry.TryGetProperty(RecordFields.Required, out var requiredFlag)
                    && requiredFlag.ValueKind == JsonValueKind.False;
                dataProperties.TryAdd(ScaffoldNaming.PropertyName(name), (dataType, nullable));
            }
        }

        var expressions = new List<string>();

        foreach (var output in outputs)
        {
            var property = ScaffoldNaming.PropertyName(output.Name);
            var identifiesWrittenAggregate = SyncNaming.TrySplitAggregateIdentifies(output.Identifies, out var idModule, out var identified)
                && string.Equals(identified, aggregateName, StringComparison.Ordinal)
                && (idModule is null || string.Equals(idModule, module, StringComparison.Ordinal));
            var matchesWrittenIdByName = output.Identifies is null
                && string.Equals(property, aggregatePascal + "Id", StringComparison.Ordinal)
                && string.Equals(output.CSharpType, aggregatePascal + "Id", StringComparison.Ordinal);

            if (identifiesWrittenAggregate || matchesWrittenIdByName)
            {
                expressions.Add($"{variable}.Id");
                continue;
            }

            if (dataProperties.TryGetValue(property, out var dataField)
                && string.Equals(dataField.BaseType, output.CSharpType.TrimEnd('?'), StringComparison.Ordinal)
                && (!dataField.Nullable || output.CSharpType.EndsWith('?')))
            {
                expressions.Add($"{variable}.{property}");
                continue;
            }

            var commandField = inputFields.FirstOrDefault(field =>
                string.Equals(ScaffoldNaming.PropertyName(field.Name), property, StringComparison.Ordinal)
                && string.Equals(field.CSharpType, output.CSharpType, StringComparison.Ordinal));

            if (commandField is not null)
            {
                expressions.Add($"command.{property}");
                continue;
            }

            refusal = $"Use case '{record.Id}' output '{output.Name}' falls outside the closed result mapping; map it from the aggregate identity, a typed aggregate data field, or a same-name same-type command input.";
            return null;
        }

        return expressions.Count == 0
            ? $"new {resultName}()"
            : ResultExpression(resultName, outputs, expressions, recordStyle);
    }

    /// <summary>Whether the command record explicitly declares an empty <c>outputs: []</c> array.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when <c>outputs</c> is present as an empty JSON array; otherwise false.</returns>
    private static bool HasExplicitEmptyOutputs(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
        && outputs.ValueKind == JsonValueKind.Array
        && outputs.GetArrayLength() == 0;

    /// <summary>Whether a hand-written result file declares the command result type with zero constructor parameters and zero public properties.</summary>
    /// <param name="useCaseFolder">The Application use-case folder.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="segment">The plural aggregate segment.</param>
    /// <param name="stem">The PascalCase use case stem.</param>
    /// <param name="resultName">The result type name.</param>
    /// <returns>True when a hand-written result type exists and carries no fields; otherwise false.</returns>
    private static bool HasEmptyHandWrittenResult(
        string useCaseFolder,
        string moduleFolder,
        string segment,
        string stem,
        string resultName)
    {
        var fileName = resultName + ".cs";
        string[] candidates =
        [
            Path.Combine(useCaseFolder, "Outputs", fileName),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(SyncPlan.ResolveContractsFolder(moduleFolder), segment, stem, "Outputs"), fileName),
            Path.Combine(SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Contracts", segment, stem, "Outputs"), fileName),
        ];

        foreach (var candidate in candidates)
        {
            if (!File.Exists(candidate))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(candidate);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text).GetRoot();
            var declaration = root.DescendantNodes()
                .OfType<TypeDeclarationSyntax>()
                .FirstOrDefault(type => string.Equals(type.Identifier.ValueText, resultName, StringComparison.OrdinalIgnoreCase));

            if (declaration is null)
            {
                continue;
            }

            var hasParams = declaration.ParameterList is { Parameters.Count: > 0 };
            var hasSettableProperties = declaration.Members
                .OfType<PropertyDeclarationSyntax>()
                .Any(property => property.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PublicKeyword))
                    && property.AccessorList is { Accessors: var accessors }
                    && accessors.Any(accessor => accessor.IsKind(SyntaxKind.InitKeyword) || accessor.IsKind(SyntaxKind.SetKeyword)));

            return !hasParams && !hasSettableProperties;
        }

        return false;
    }

    /// <summary>The non-nullable C# type of one scalar, typed-identity, or scalar-list <c>aggregate.data[]</c> entry, or null for nested objects and row lists.</summary>
    /// <param name="entry">The <c>aggregate.data[]</c> JSON element.</param>
    /// <param name="type">The declared record field type.</param>
    /// <returns>The non-nullable C# type text matching <see cref="UseCaseMessagesRenderer" />, or null when nested.</returns>
    private static string? AggregateDataTypeOf(JsonElement entry, string type)
    {
        if (type == "object")
        {
            return null;
        }

        if (type == "id")
        {
            var identifies = SyncPlan.EntryText(entry, RecordFields.Identifies);
            return ScaffoldNaming.IdType(identifies.Length > 0 ? identifies : null);
        }

        if (type == "list")
        {
            if (entry.TryGetProperty(RecordFields.Items, out var items) && items.ValueKind == JsonValueKind.Object)
            {
                if (items.TryGetProperty(RecordFields.Fields, out _))
                {
                    return null;
                }

                var itemType = SyncPlan.EntryText(items, RecordFields.Type);
                var scalar = itemType == "id"
                    ? ScaffoldNaming.IdType(SyncPlan.EntryText(items, RecordFields.Identifies) is { Length: > 0 } itemId ? itemId : null)
                    : ScaffoldNaming.FieldType(itemType.Length > 0 ? itemType : "text", true);
                return ScaffoldNaming.FieldType("list", true, scalar);
            }

            return ScaffoldNaming.FieldType("list", true, "string");
        }

        return ScaffoldNaming.FieldType(type, true);
    }

    /// <summary>The result construction matching the declared record style: positional arguments within the budget, init assignments beyond it.</summary>
    /// <param name="resultName">The result type name.</param>
    /// <param name="outputs">The declared result fields in record order.</param>
    /// <param name="expressions">The mapped value expression of each output, in record order.</param>
    /// <param name="recordStyle">The declared result record style, or null for the automatic threshold.</param>
    /// <returns>The result construction expression.</returns>
    private static string ResultExpression(
        string resultName,
        List<UseCaseMessagesRenderer.MessageField> outputs,
        List<string> expressions,
        string? recordStyle)
    {
        var initProperties = string.Equals(recordStyle, "init-properties", StringComparison.Ordinal)
            || (recordStyle is null && outputs.Count > MaxPositionalFields);

        if (initProperties)
        {
            var assignments = outputs
                .Select((output, index) => $"{ScaffoldNaming.PropertyName(output.Name)} = {expressions[index]}");

            return $"new {resultName} {{ {string.Join(", ", assignments)} }}";
        }

        return $"new {resultName}({string.Join(", ", expressions)})";
    }

    /// <summary>The C# type one input carries on the command message, with identities as typed identifiers.</summary>
    /// <param name="input">The input to type.</param>
    /// <returns>The command property type text.</returns>
    private static string InputTypeOf(ScaffoldPlan.ScaffoldInput input)
    {
        if (input.Type == "id")
        {
            var id = ScaffoldNaming.IdType(input.Identifies);

            return input.Required ? id : id + "?";
        }

        if (input.Type == "list")
        {
            var item = ScaffoldNaming.FieldType(input.ScalarItem ?? "string", true);

            return ScaffoldNaming.FieldType("list", input.Required, item);
        }

        return ScaffoldNaming.FieldType(input.Type, input.Required);
    }

    /// <summary>The simple type name of one declared parameter or field type text: the last dotted segment without a nullable suffix.</summary>
    /// <param name="typeText">The type text as written.</param>
    /// <returns>The simple type name.</returns>
    private static string NormalizeType(string typeText)
    {
        var trimmed = typeText.Trim().TrimEnd('?');
        var alias = trimmed.LastIndexOf("::", StringComparison.Ordinal);
        var unqualified = alias >= 0 ? trimmed[(alias + 2)..] : trimmed;
        var dot = unqualified.LastIndexOf('.');

        return dot >= 0 ? unqualified[(dot + 1)..] : unqualified;
    }

    /// <summary>Whether the command declares consistency guards, whose held rules keep the handler hand-written.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when <c>consistency.guards</c> names at least one aggregate.</returns>
    private static bool HasConsistencyGuards(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Consistency, out var consistency)
        && consistency.ValueKind == JsonValueKind.Object
        && consistency.TryGetProperty(RecordFields.Guards, out var guards)
        && guards.ValueKind == JsonValueKind.Array
        && guards.GetArrayLength() > 0;

    /// <summary>Whether the command declares an inline effect, whose pre-commit send keeps the handler hand-written.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>True when one effect entry times inline.</returns>
    private static bool HasInlineEffect(Record record) =>
        record.Objects(RecordFields.Effects)
            .Any(entry => string.Equals(SyncPlan.EntryText(entry, RecordFields.Timing), "inline", StringComparison.Ordinal));

    /// <summary>The handler class summary: the first step statement, else the record title, with a closing full stop.</summary>
    /// <param name="record">The command use case record.</param>
    /// <returns>The summary text.</returns>
    private static string SummaryOf(Record record)
    {
        var text = record.Objects("steps")
            .Select(step => SyncPlan.EntryText(step, "statement"))
            .FirstOrDefault(statement => statement.Length > 0)
            ?? (record.Title.Length > 0 ? record.Title : record.Id);

        return text.EndsWith('.') ? text : text + ".";
    }

    /// <summary>The hand-written facts of one use-case folder: generation suppression, companion async hook presence, the audit hook, and parser presence.</summary>
    /// <param name="Suppressed">Whether generation is silently suppressed by a hand-written handler.</param>
    /// <param name="HasBeforeAct">Whether a partial companion defines <c>BeforeActAsync</c> with a body.</param>
    /// <param name="HasAfterAct">Whether a partial companion defines <c>AfterActAsync</c> with a body.</param>
    /// <param name="HasAudit">Whether a partial companion implements <c>ConfigureAudit</c> with a body.</param>
    /// <param name="HasParser">Whether any type in the subtree implements a message parser contract.</param>
    private sealed record FolderInspection(bool Suppressed, bool HasBeforeAct, bool HasAfterAct, bool HasAudit, bool HasParser);

    /// <summary>
    ///     Inspects the non-generated C# files of one use-case subtree with Roslyn: a
    ///     non-partial handler type, a handler defining <c>HandleAsync</c>, or any type
    ///     implementing the command handler contract suppresses generation; a partial
    ///     companion defining the async hooks or the audit hook marks them for the
    ///     generated file to call; a parser type marks the command as parsed.
    /// </summary>
    /// <param name="folder">The use-case Application folder.</param>
    /// <param name="messageName">The command type name, such as <c>ExtendLoanCommand</c>.</param>
    /// <returns>The inspection facts of the folder.</returns>
    private static FolderInspection InspectUseCaseFolder(string folder, string messageName)
    {
        var suppressed = false;
        var hasBeforeAct = false;
        var hasAfterAct = false;
        var hasAudit = false;
        var hasParser = false;

        foreach (var root in CSharpRootsOf(folder, includeGenerated: false))
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                if (declaration.BaseList is not null)
                {
                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        var simple = SimpleNameOf(baseType.Type);

                        if (ParserTypeNames.Contains(simple))
                        {
                            hasParser = true;
                        }

                        if (string.Equals(simple, "ICommandHandler", StringComparison.Ordinal)
                            && GenericNameOf(baseType.Type) is { } generic
                            && generic.TypeArgumentList.Arguments.FirstOrDefault() is { } commandArgument
                            && string.Equals(SimpleNameOf(commandArgument), messageName, StringComparison.OrdinalIgnoreCase))
                        {
                            suppressed = true;
                        }
                    }
                }

                if (!string.Equals(declaration.Identifier.ValueText, messageName + "Handler", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                {
                    suppressed = true;
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    var hasBody = method.Body is not null || method.ExpressionBody is not null;
                    var parameterCount = method.ParameterList.Parameters.Count;

                    switch (method.Identifier.ValueText)
                    {
                        case "HandleAsync":
                            suppressed = true;
                            break;
                        case "BeforeActAsync" when hasBody && parameterCount == 2:
                            hasBeforeAct = true;
                            break;
                        case "AfterActAsync" when hasBody && parameterCount == 3:
                            hasAfterAct = true;
                            break;
                        case "ConfigureAudit" when hasBody && parameterCount == 3:
                            hasAudit = true;
                            break;
                    }
                }
            }
        }

        return new FolderInspection(suppressed, hasBeforeAct, hasAfterAct, hasAudit, hasParser);
    }

    /// <summary>The loader signatures the repository interface of one aggregate declares in its Domain folder.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <returns>The <c>GetByIdAsync</c> and <c>FindByIdAsync</c> signatures in declaration order.</returns>
    private static List<LoaderMethod> LoaderMethodsOf(string domainFolder, string aggregatePascal)
    {
        var loaders = new List<LoaderMethod>();
        var interfaceName = "I" + aggregatePascal + "Repository";
        var identityType = aggregatePascal + "Id";

        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var declaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, interfaceName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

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
                        if (string.Equals(NormalizeType(parameters[index].Type), identityType, StringComparison.OrdinalIgnoreCase))
                        {
                            identityIndex = index;
                            break;
                        }
                    }

                    loaders.Add(new LoaderMethod(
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
    private static bool HasNullableTaskReturn(TypeSyntax returnType) =>
        GenericNameOf(returnType) is { TypeArgumentList.Arguments.Count: 1 } generic
        && generic.TypeArgumentList.Arguments[0] is NullableTypeSyntax;

    /// <summary>Inspects the Domain aggregate's act or creation factory signature for bool return and a clock parameter not present in command inputs.</summary>
    /// <param name="domainFolder">The Domain folder of the aggregate.</param>
    /// <param name="aggregatePascal">The aggregate root type name.</param>
    /// <param name="actName">The act or creation factory method name.</param>
    /// <param name="creation">Whether the command calls a static creation factory rather than an instance act.</param>
    /// <param name="actInputCount">The number of command inputs forwarded to the act.</param>
    /// <returns>Whether the act returns bool and the parameter index of an extra Domain clock argument (or -1).</returns>
    private static (bool ReturnsBool, int ClockParameterIndex) InspectAggregateAct(
        string domainFolder,
        string aggregatePascal,
        string actName,
        bool creation,
        int actInputCount)
    {
        var returnsBool = false;
        var clockParameterIndex = -1;

        foreach (var root in CSharpRootsOf(domainFolder, includeGenerated: true))
        {
            foreach (var declaration in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, aggregatePascal, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (!string.Equals(method.Identifier.ValueText, actName, StringComparison.Ordinal)
                        || method.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.StaticKeyword)) != creation)
                    {
                        continue;
                    }

                    var returnType = NormalizeType(method.ReturnType.ToString());

                    if (!creation && returnType is "bool" or "Boolean")
                    {
                        returnsBool = true;
                    }

                    var parameters = method.ParameterList.Parameters;

                    if (clockParameterIndex < 0 && parameters.Count == actInputCount + 1)
                    {
                        for (var index = 0; index < parameters.Count; index++)
                        {
                            var parameterName = Naming.Pascal(parameters[index].Identifier.ValueText);
                            var parameterType = NormalizeType(parameters[index].Type?.ToString() ?? "");

                            if (ClockArgumentNames.Contains(parameterName) && parameterType is "DateTimeOffset" or "DateTime")
                            {
                                clockParameterIndex = index;
                                break;
                            }
                        }
                    }
                }
            }
        }

        return (returnsBool, clockParameterIndex);
    }

    /// <summary>The syntax roots of the C# files under one folder, skipping generated files unless asked to keep them.</summary>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="includeGenerated">Whether generated files take part in the scan.</param>
    /// <returns>The parsed roots in path order.</returns>
    private static List<SyntaxNode> CSharpRootsOf(string folder, bool includeGenerated)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var roots = new List<SyntaxNode>();

        IEnumerable<string> files;

        try
        {
            files = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return roots;
        }

        foreach (var file in files.OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!includeGenerated && Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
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

            roots.Add(CSharpSyntaxTree.ParseText(text).GetRoot());
        }

        return roots;
    }

    /// <summary>The simple name of one type syntax: its identifier, without namespace qualification or type arguments.</summary>
    /// <param name="type">The type syntax to name.</param>
    /// <returns>The simple type name, or an empty string when the syntax carries none.</returns>
    private static string SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        NullableTypeSyntax nullable => SimpleNameOf(nullable.ElementType),
        _ => "",
    };

    /// <summary>Unwraps a possibly namespace-qualified generic type syntax to its <see cref="GenericNameSyntax" />, or null.</summary>
    /// <param name="type">The type syntax to inspect.</param>
    /// <returns>The underlying generic name syntax, or null.</returns>
    private static GenericNameSyntax? GenericNameOf(TypeSyntax type) => type switch
    {
        GenericNameSyntax generic => generic,
        QualifiedNameSyntax qualified => GenericNameOf(qualified.Right),
        _ => null,
    };
}

/// <summary>The command handlers part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated partial command handler files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="warnings">The non-blocking warning list.</param>
    static partial void CollectCommandHandlers(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors, List<string> warnings) =>
        CommandHandlersRenderer.Collect(model, target, files, errors, warnings);
}
#pragma warning restore SA1402

