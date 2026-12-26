using System.Globalization;
using System.Text;
using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.CompletionStages;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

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
        ValidateCompetingHoldKeys(model);

        var inTenantIsMethod = InTenantIsMethodOf(model);
        var auditCategorySupported = PlatformTypeLocator.HasTypeMember(model, "AuditDeclaration", "Category") != false;
        var auditTargetKindSupported = PlatformTypeLocator.HasTypeMember(model, "AuditDeclaration", "TargetKind") != false;
        var requiredAuthorizationNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, "RequiredAuthorization");
        var authorizationSubjectNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, "AuthorizationSubject");
        var scopeCheckNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, "ScopeCheck");
        var requiredSelfNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, "RequiredSelf");
        var requiredAuthorizationSupported = requiredAuthorizationNamespace is { Length: > 0 }
            && authorizationSubjectNamespace is { Length: > 0 };
        var requiredSelfSupported = requiredSelfNamespace is { Length: > 0 };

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

            var declared = DeclaredConcerns(record, kind);
            var requiredAuthorization = requiredAuthorizationSupported
                ? RequiredAuthorizationContextOf(
                    model,
                    record,
                    module,
                    SyncNaming.ResolveModule(target.Namespace, module),
                    requiredAuthorizationNamespace!,
                    authorizationSubjectNamespace!,
                    scopeCheckNamespace)
                : null;

            var requiredSelf = requiredSelfSupported
                ? RequiredSelfContextOf(record, requiredSelfNamespace!)
                : null;

            if (requiredAuthorization is not null)
            {
                var authorizationIndex = declared.IndexOf("Authorization");
                declared.Insert(authorizationIndex >= 0 ? authorizationIndex + 1 : 0, "RequiredAuthorization");
            }

            if (requiredSelf is not null)
            {
                var authorizationIndex = declared.IndexOf("Authorization");
                declared.Insert(authorizationIndex >= 0 ? authorizationIndex + 1 : 0, "RequiredSelf");
            }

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
            var (yamlInputsNamespace, yamlOutputsNamespace) = SyncPlan.MessageNamespacesOf(model, target, record, module, segment, stem);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var contractsFolder = SyncPlan.ResolveContractsFolder(moduleFolder);
            var inputsNamespace = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder, message)
                ?? yamlInputsNamespace;
            var outputsNamespace = SyncPlan.FindDeclaredTypeNamespace(model, moduleFolder, contractsFolder, ResultTypeNameOf(message))
                ?? yamlOutputsNamespace;
            var useCaseFolder = SyncPlan.ResolveCaseInsensitivePath(moduleFolder, "Application", "UseCases", segment ?? "Module", stem);
            var folder = Path.Combine(useCaseFolder, "Definitions");
            var (handWritten, suppressors) = InspectUseCaseFolder(message, folder, SyncPlan.CurrentOptions.BypassSuppression);
            var bypassSuppression = SyncPlan.CurrentOptions.BypassSuppression;
            var accessPoliciesNamespace = PlatformTypeLocator.ResolveNamespace(
                model,
                "AccessPolicies",
                SyncNaming.ResolveModule(
                    SyncPlan.AccessPoliciesNamespaceOf(target, moduleNamespace.Split('.')[0]),
                    module));
            var useLiteralPolicies = PlatformTypeLocator.HasPlatformDirectory(model) && !HasAccessPoliciesOf(model);

            var handWrittenMessageMembers = declared.Contains("Idempotency")
                ? HandWrittenMessageMembersOf(model, moduleFolder, contractsFolder, useCaseFolder, message)
                : null;

            foreach (var concern in declared)
            {
                var targetPath = Path.Combine(folder, message + concern + "Definition.generated.cs");

                if (handWritten.Contains(concern) && !bypassSuppression)
                {
                    var suppressor = suppressors.GetValueOrDefault(concern);
                    SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                        target.Kind,
                        module,
                        record.Id,
                        RelativeTo(model.Config.Root, targetPath),
                        "suppressed",
                        suppressor.Path is { } suppressorPath ? RelativeTo(model.Config.Root, suppressorPath) : null,
                        suppressor.Trigger,
                        $"Hand-written {message}{concern}Definition suppresses generation."));
                    continue;
                }

                if (RenderConcernDotnet(record, message, concern, appNamespace + ".Definitions", inputsNamespace, accessPoliciesNamespace, outputsNamespace, inTenantIsMethod, handWrittenMessageMembers, auditCategorySupported, auditTargetKindSupported, requiredAuthorization, requiredSelf, useLiteralPolicies) is { } content)
                {
                    files.Add(new SyncPlan.SyncedFile(targetPath, content));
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
    /// <param name="accessPoliciesNamespace">The namespace holding the AccessPolicies helpers, or null to derive the platform access namespace from the definitions namespace root.</param>
    /// <param name="inTenantIsMethod">Whether <c>AccessPolicies.InTenant</c> is an invocable method; when false, the constant/property form is emitted.</param>
    /// <param name="auditCategorySupported">Whether the consumer's <c>AuditDeclaration</c> exposes a category; when false, the audited declaration omits the stated category.</param>
    /// <param name="auditTargetKindSupported">Whether the consumer's <c>AuditDeclaration</c> exposes a target kind; when false, the audited declaration omits the stated target kind.</param>
    /// <param name="requiredAuthorization">The resolved target authorization context, or null to render no required authorization definition.</param>
    /// <param name="useLiteralPolicies">Whether to emit literal LiteBus message-policy keys instead of <c>AccessPolicies</c> helper calls, for a platform that declares no <c>AccessPolicies</c> class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(Record useCase, string message, string definitionsNamespace, string inputsNamespace, IReadOnlySet<string> handWrittenConcerns, string? accessPoliciesNamespace = null, bool inTenantIsMethod = true, bool auditCategorySupported = true, bool auditTargetKindSupported = true, RequiredAuthorizationContext? requiredAuthorization = null, bool useLiteralPolicies = false)
    {
        var blocks = new List<(string Concern, List<string> Lines)>();

        foreach (var (concern, render) in new (string Concern, Func<List<string>?> Render)[]
        {
            ("Authorization", () => AuthorizationBlock(useCase, message, inTenantIsMethod, useLiteralPolicies)),
            ("RequiredAuthorization", () => requiredAuthorization is null ? null : RequiredAuthorizationBlock(useCase, message, requiredAuthorization)),
            ("Audit", () => AuditBlock(useCase, message, auditCategorySupported, auditTargetKindSupported)),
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
                blocks.Add((concern, lines));
            }
        }

        var usings = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var (concern, lines) in blocks)
        {
            usings.UnionWith(UsingsOf(concern, string.Join('\n', lines), inputsNamespace, definitionsNamespace, accessPoliciesNamespace, null, requiredAuthorization));
        }

        if (blocks.Count == 0)
        {
            usings.Add(inputsNamespace);
        }

        var all = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            all.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            all.Add("");
        }

        all.Add($"namespace {definitionsNamespace};");

        foreach (var (_, lines) in blocks)
        {
            all.Add("");
            all.AddRange(lines);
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
    /// <param name="concern">The pipeline concern: Authorization, RequiredAuthorization, Audit, Tenancy, Idempotency or Hold.</param>
    /// <param name="definitionsNamespace">The C# namespace of the synced file.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <param name="accessPoliciesNamespace">The namespace holding the AccessPolicies helpers, or null to derive the platform access namespace from the definitions namespace root.</param>
    /// <param name="outputsNamespace">Optional resolved namespace holding the result type; defaults to the Outputs sibling of <paramref name="inputsNamespace" /> when null.</param>
    /// <param name="inTenantIsMethod">Whether <c>AccessPolicies.InTenant</c> is an invocable method; when false, the constant/property form is emitted.</param>
    /// <param name="handWrittenMessageMembers">Optional member names declared on a hand-written message type in source, so derived inputs explicitly carried by a hand-written command still render <c>KeyedBy</c>.</param>
    /// <param name="auditCategorySupported">Whether the consumer's <c>AuditDeclaration</c> exposes a category; when false, the audited declaration omits the stated category.</param>
    /// <param name="auditTargetKindSupported">Whether the consumer's <c>AuditDeclaration</c> exposes a target kind; when false, the audited declaration omits the stated target kind.</param>
    /// <param name="requiredAuthorization">The resolved target authorization context for the RequiredAuthorization concern, or null to render none.</param>
    /// <param name="requiredSelf">The resolved self-authorization context for the RequiredSelf concern, or null to render none.</param>
    /// <param name="useLiteralPolicies">Whether to emit literal LiteBus message-policy keys instead of <c>AccessPolicies</c> helper calls.</param>
    /// <returns>The file text with LF line endings, or null when the record declares no such concern.</returns>
    public static string? RenderConcernDotnet(Record useCase, string message, string concern, string definitionsNamespace, string inputsNamespace, string? accessPoliciesNamespace = null, string? outputsNamespace = null, bool inTenantIsMethod = true, IReadOnlySet<string>? handWrittenMessageMembers = null, bool auditCategorySupported = true, bool auditTargetKindSupported = true, RequiredAuthorizationContext? requiredAuthorization = null, RequiredSelfContext? requiredSelf = null, bool useLiteralPolicies = false)
    {
        var block = concern switch
        {
            "Authorization" => AuthorizationBlock(useCase, message, inTenantIsMethod, useLiteralPolicies),
            "RequiredAuthorization" => requiredAuthorization is null ? null : RequiredAuthorizationBlock(useCase, message, requiredAuthorization),
            "RequiredSelf" => requiredSelf is null ? null : RequiredSelfBlock(useCase, message, requiredSelf),
            "Audit" => AuditBlock(useCase, message, auditCategorySupported, auditTargetKindSupported),
            "Tenancy" => TenancyBlock(useCase, message),
            "Idempotency" => IdempotencyBlock(useCase, message, handWrittenMessageMembers),
            "Hold" => HoldBlock(useCase, message),
            _ => null,
        };

        if (block is null)
        {
            return null;
        }

        var usings = UsingsOf(concern, string.Join('\n', block), inputsNamespace, definitionsNamespace, accessPoliciesNamespace, outputsNamespace, requiredAuthorization, requiredSelf);

        var lines = new List<string>(SyncNaming.FileHeaderLines());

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

    /// <summary>The using namespaces one definition block references: the message inputs and outputs, the LiteBus namespace of its concern, the platform access policies when the block names them, and the System and System.Collections.Generic candidates, pruned by <see cref="SyncNaming.TrimUsings" /> when the block names none of their members.</summary>
    /// <param name="concern">The pipeline concern: Authorization, RequiredAuthorization, Audit, Tenancy, Idempotency or Hold.</param>
    /// <param name="blockText">The rendered block text the usings are read from.</param>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <param name="definitionsNamespace">The C# namespace of the synced file.</param>
    /// <param name="accessPoliciesNamespace">The namespace holding the AccessPolicies helpers, or null to derive the platform access namespace from the definitions namespace root.</param>
    /// <param name="explicitOutputsNamespace">Optional resolved namespace holding the result type.</param>
    /// <param name="requiredAuthorization">The resolved target authorization context for the RequiredAuthorization concern, or null.</param>
    /// <param name="requiredSelf">The resolved self-authorization context for the RequiredSelf concern, or null.</param>
    /// <returns>The using namespace names in sorted order.</returns>
    private static IReadOnlyList<string> UsingsOf(string concern, string blockText, string inputsNamespace, string definitionsNamespace, string? accessPoliciesNamespace = null, string? explicitOutputsNamespace = null, RequiredAuthorizationContext? requiredAuthorization = null, RequiredSelfContext? requiredSelf = null)
    {
        var usings = new SortedSet<string>(StringComparer.Ordinal) { inputsNamespace };
        var resolvedOutputs = explicitOutputsNamespace is { Length: > 0 }
            ? explicitOutputsNamespace
            : OutputsNamespaceOf(inputsNamespace);

        if (resolvedOutputs is { Length: > 0 })
        {
            usings.Add(resolvedOutputs);
        }

        switch (concern)
        {
            case "Authorization":
                usings.Add("LiteBus.Messaging.Abstractions");
                break;
            case "RequiredAuthorization":
                usings.Add("LiteBus.Messaging.Abstractions");
                usings.Add("System.CodeDom.Compiler");

                if (requiredAuthorization is not null)
                {
                    usings.Add(requiredAuthorization.RequiredAuthorizationNamespace);
                    usings.Add(requiredAuthorization.AuthorizationSubjectNamespace);
                    usings.Add(requiredAuthorization.AggregateTypeNamespace);

                    if (requiredAuthorization.ScopeCheckNamespace is { Length: > 0 } scopeCheckNamespace
                        && requiredAuthorization.ScopeChecks.Count > 0)
                    {
                        usings.Add(scopeCheckNamespace);
                    }

                    foreach (var scopeCheck in requiredAuthorization.ScopeChecks)
                    {
                        usings.Add(scopeCheck.Namespace);
                    }
                }

                break;
            case "RequiredSelf":
                usings.Add("LiteBus.Messaging.Abstractions");
                usings.Add("System.CodeDom.Compiler");

                if (requiredSelf is not null)
                {
                    usings.Add(requiredSelf.RequiredSelfNamespace);
                }

                break;
            case "Audit":
                usings.Add("LiteBus.Auditing.Abstractions");
                usings.Add("LiteBus.Messaging.Abstractions");
                break;
            case "Tenancy":
                usings.Add("LiteBus.Messaging.Abstractions.Tenancy");
                break;
            case "Idempotency":
            case "Hold":
                usings.Add("LiteBus.Messaging.Abstractions");
                break;
        }

        if (blockText.Contains("AccessPolicies", StringComparison.Ordinal))
        {
            usings.Add(accessPoliciesNamespace is { Length: > 0 }
                ? accessPoliciesNamespace
                : definitionsNamespace.Split('.')[0] + ".Platform.Access");
        }

        usings.Add("System");
        usings.Add("System.Collections.Generic");

        return SyncNaming.TrimUsings(usings, blockText, definitionsNamespace);
    }

    /// <summary>The outputs namespace beside an inputs namespace, or null when the inputs namespace names no Inputs folder.</summary>
    /// <param name="inputsNamespace">The C# namespace holding the message type.</param>
    /// <returns>The outputs namespace, or null.</returns>
    private static string? OutputsNamespaceOf(string inputsNamespace) =>
        inputsNamespace.EndsWith(".Inputs", StringComparison.Ordinal)
            ? inputsNamespace[..^".Inputs".Length] + ".Outputs"
            : null;

    /// <summary>Renders the hold definition of a command that declares cross-aggregate guards, a hold mode, or a hold key, or null when it declares none.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? HoldBlock(Record useCase, string message)
    {
        if (useCase.Field(RecordFields.Kind) != "command" || !DeclaresHold(useCase))
        {
            return null;
        }

        var consistency = ObjectOf(useCase.Raw, RecordFields.Consistency);
        var mode = TextOf(consistency, RecordFields.HoldMode) is { Length: > 0 } stated ? stated : "exclusive";
        var factory = mode switch
        {
            "shared" => "Shared",
            "multiple" => "Multiple",
            _ => "Exclusive",
        };
        var guards = GuardsOf(useCase);
        var inputs = InputsOf(useCase);
        var resolution = ResolveHoldTemplate(useCase, mode, guards, inputs);
        var complexKey = resolution.Complex;
        var summary = $"Declares a {mode} hold keyed by {resolution.SummaryTemplate} for {useCase.Title}.";
        var patience = PatienceOf(consistency);
        var lines = DefinitionDocs(summary, useCase.Id, "hold");
        lines.Add($"internal sealed class {message}HoldDefinition : IHoldDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the hold the pipeline takes for the message.</summary>");

        if (mode == "multiple")
        {
            lines.Add($"    public HoldDeclaration Hold => HoldDeclaration.Multiple<{message}>(static command => HoldKeysOf(command), {patience});");
            AppendMultipleHoldKeyMethods(lines, useCase, message, resolution, complexKey);
        }
        else
        {
            lines.Add($"    public HoldDeclaration Hold => HoldDeclaration.{factory}<{message}>(static command => HoldKeyOf(command), {patience});");
            AppendSingleHoldKeyMethods(lines, useCase, message, resolution, complexKey);
        }

        lines.Add("}");

        return lines;
    }

    /// <summary>Appends the single-key hold selector to a hold definition class.</summary>
    /// <param name="lines">The class lines to append to.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="resolution">The resolved hold key template of the command.</param>
    /// <param name="complexKey">Whether the stated template names inputs the command does not declare.</param>
    private static void AppendSingleHoldKeyMethods(
        List<string> lines,
        Record useCase,
        string message,
        HoldKeyResolution resolution,
        bool complexKey)
    {
        if (complexKey)
        {
            throw UnscopedHoldKey(
                useCase,
                $"its stated hold key '{resolution.Template}' names inputs the command does not declare, so the hold key cannot be resolved from the command");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Selects the hold key of one {message} from the scoped key the record resolves.</summary>");
        lines.Add($"    private static string HoldKeyOf({message} command)");
        lines.Add("    {");
        var defaultKey = HoldKeySelectorBody(resolution.Template, resolution.DeclaredInputs);
        lines.Add($"        string? key = {defaultKey};");
        lines.Add("        return key ?? string.Empty;");
        lines.Add("    }");
    }

    /// <summary>Appends the multi-key hold selector to a multiple-hold definition class.</summary>
    /// <param name="lines">The class lines to append to.</param>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="resolution">The resolved hold key templates of the command.</param>
    /// <param name="complexKey">Whether the stated template names inputs the command does not declare.</param>
    private static void AppendMultipleHoldKeyMethods(
        List<string> lines,
        Record useCase,
        string message,
        HoldKeyResolution resolution,
        bool complexKey)
    {
        if (complexKey)
        {
            throw UnscopedHoldKey(
                useCase,
                $"its stated hold key '{resolution.Template}' names inputs the command does not declare, so the hold key cannot be resolved from the command");
        }

        lines.Add("");
        lines.Add($"    /// <summary>Selects the hold keys of one {message} from the scoped keys the record resolves.</summary>");
        lines.Add($"    private static IReadOnlyList<HoldKey> HoldKeysOf({message} command)");
        lines.Add("    {");

        if (resolution.PerGuardTemplates is { Count: > 1 } perGuard)
        {
            var entries = string.Join(
                ", ",
                perGuard.Select(template => $"new({HoldKeySelectorBody(template, resolution.DeclaredInputs)}, HoldMode.Exclusive)"));
            lines.Add($"        var keys = new List<HoldKey> {{ {entries} }};");
        }
        else
        {
            lines.Add($"        string? resolved = {HoldKeySelectorBody(resolution.Template, resolution.DeclaredInputs)};");
            lines.Add("        var keys = new List<HoldKey> { new(resolved ?? string.Empty, HoldMode.Exclusive) };");
        }

        lines.Add("        return keys;");
        lines.Add("    }");
    }

    /// <summary>One declared input read for hold-key derivation and target authorization.</summary>
    /// <param name="RawName">The input name as written in the record.</param>
    /// <param name="PascalName">The input member name in PascalCase.</param>
    /// <param name="Type">The input type as written, or null.</param>
    /// <param name="Identifies">The aggregate or actor the input identifies, or null.</param>
    /// <param name="Role">The input role as written, or null.</param>
    /// <param name="Optional">Whether the record marks the input optional.</param>
    /// <param name="Origin">The input origin as written (e.g. caller, claim, derived), or null.</param>
    private sealed record InputFact(string RawName, string PascalName, string? Type, string? Identifies, string? Role, bool Optional, string? Origin = null);

    /// <summary>The resolved hold key of one command: its template, its per-guard templates for a multiple hold, and whether it names undeclared inputs.</summary>
    /// <param name="Template">The single hold key template, or the joined per-guard templates of a multiple hold.</param>
    /// <param name="PerGuardTemplates">The per-guard templates of a derived multiple hold, or null.</param>
    /// <param name="Complex">Whether the stated template names inputs the command does not declare.</param>
    /// <param name="DeclaredInputs">The declared input member names in PascalCase.</param>
    private sealed record HoldKeyResolution(
        string Template,
        List<string>? PerGuardTemplates,
        bool Complex,
        HashSet<string> DeclaredInputs)
    {
        /// <summary>Gets the template text the definition summary states.</summary>
        public string SummaryTemplate => PerGuardTemplates is { Count: > 1 } templates
            ? string.Join(", ", templates)
            : Template;
    }

    /// <summary>The declared inputs of a use case record, in declaration order.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The input facts with a name.</returns>
    private static List<InputFact> InputsOf(Record useCase)
    {
        var inputs = new List<InputFact>();

        foreach (var entry in useCase.Objects(RecordFields.Inputs))
        {
            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                inputs.Add(new InputFact(
                    name,
                    Naming.Pascal(name),
                    TextOf(entry, RecordFields.Type),
                    TextOf(entry, RecordFields.Identifies),
                    TextOf(entry, RecordFields.Role),
                    BoolOf(entry, RecordFields.Optional) || BoolMemberOf(entry, RecordFields.Required) == false,
                    TextOf(entry, RecordFields.Origin)));
            }
        }

        return inputs;
    }

    /// <summary>
    ///     Resolves the hold key template of one command from its stated
    ///     <c>consistency.holdKey</c> or from its typed identifying inputs, so the
    ///     generated hold is always scoped to a tenant or entity. A stated template
    ///     with no placeholder, or with no placeholder naming a declared input, and a
    ///     record with no identifying input resolve no segment and fail the sync with
    ///     <c>hold-key-unscoped</c> instead of rendering a global constant lock.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="mode">The hold mode as written.</param>
    /// <param name="guards">The guarded aggregate identifiers.</param>
    /// <param name="inputs">The declared inputs of the command.</param>
    /// <returns>The resolved hold key.</returns>
    /// <exception cref="InvalidOperationException">No input-derived segment resolves (hold-key-unscoped).</exception>
    private static HoldKeyResolution ResolveHoldTemplate(Record useCase, string mode, List<string> guards, List<InputFact> inputs)
    {
        var declared = new HashSet<string>(inputs.Select(input => input.PascalName), StringComparer.Ordinal);
        var consistency = ObjectOf(useCase.Raw, RecordFields.Consistency);
        var holdKey = TextOf(consistency, RecordFields.HoldKey);

        if (holdKey is { Length: > 0 })
        {
            var placeholders = PlaceholderNames(holdKey, out var malformed);

            if (placeholders.Count == 0 && !malformed)
            {
                throw UnscopedHoldKey(useCase, $"its stated hold key '{holdKey}' names no command input");
            }

            if (declared.Count > 0)
            {
                var resolved = placeholders.Count(name =>
                    name.Length > 0
                    && !name.Any(ch => !char.IsLetterOrDigit(ch) && ch is not ('-' or '_' or '.'))
                    && declared.Contains(Naming.Pascal(name.Split('.')[0])));

                if (resolved == 0)
                {
                    throw UnscopedHoldKey(useCase, $"its stated hold key '{holdKey}' resolves no declared input");
                }

                return new HoldKeyResolution(holdKey, null, malformed || resolved != placeholders.Count, declared);
            }

            return new HoldKeyResolution(holdKey, null, malformed, declared);
        }

        if (mode == "multiple" && guards.Count > 1)
        {
            var perGuard = guards
                .Select(guard => TemplateOf(useCase, PerGuardSegments(inputs, guard)))
                .ToList();

            return new HoldKeyResolution(string.Join("|", perGuard), perGuard, false, declared);
        }

        var template = TemplateOf(useCase, IdentifyingInputs(inputs, guards));

        return new HoldKeyResolution(template, null, false, declared);
    }

    /// <summary>The sync error for a hold key that resolves no input-derived segment.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="detail">The detail naming why no segment resolves.</param>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException UnscopedHoldKey(Record useCase, string detail) =>
        new(
            $"Pipeline definitions for '{useCase.Id}': hold-key-unscoped - {detail}, so the hold would lock every tenant and entity. " +
            "Declare consistency.holdKey referencing tenant or aggregate identity inputs, or declare identifying inputs " +
            "(a tenant or business scope, a year, or aggregate identifiers) so the hold key resolves from the command.");

    /// <summary>The hold key template of one segment list: its inputs as placeholders joined in canonical order.</summary>
    /// <param name="useCase">The use case record, for the unscoped error.</param>
    /// <param name="segments">The identifying inputs scoping the hold.</param>
    /// <returns>The placeholder template.</returns>
    /// <exception cref="InvalidOperationException">No identifying input scopes the hold (hold-key-unscoped).</exception>
    private static string TemplateOf(Record useCase, List<InputFact> segments)
    {
        if (segments.Count == 0)
        {
            throw UnscopedHoldKey(useCase, "it declares no identifying input");
        }

        return string.Join(":", segments.Select(segment => $"{{{segment.RawName}}}"));
    }

    /// <summary>The identifying inputs scoping one hold, in canonical order: tenant scope first, then target and guarded-aggregate inputs, then other aggregate identifiers, then the year.</summary>
    /// <param name="inputs">The declared inputs of the command.</param>
    /// <param name="guards">The guarded aggregate identifiers.</param>
    /// <returns>The identifying inputs in canonical order.</returns>
    private static List<InputFact> IdentifyingInputs(List<InputFact> inputs, List<string> guards)
    {
        var selected = new List<InputFact>();

        void Add(InputFact input)
        {
            if (!selected.Any(existing => existing.PascalName == input.PascalName))
            {
                selected.Add(input);
            }
        }

        foreach (var input in inputs.Where(IsScopeInput))
        {
            Add(input);
        }

        foreach (var input in inputs.Where(candidate => candidate.Role == "target" || IdentifiesAny(candidate, guards)))
        {
            Add(input);
        }

        foreach (var input in inputs.Where(candidate =>
            string.Equals(candidate.Type, "id", StringComparison.Ordinal)
            && candidate.Identifies?.StartsWith("aggregate/", StringComparison.Ordinal) == true))
        {
            Add(input);
        }

        foreach (var input in inputs.Where(IsYearInput))
        {
            Add(input);
        }

        return selected;
    }

    /// <summary>The identifying inputs scoping one guarded aggregate of a multiple hold: the tenant scope, the inputs identifying that guard, and the year, falling back to the canonical identifying inputs when none names that guard.</summary>
    /// <param name="inputs">The declared inputs of the command.</param>
    /// <param name="guard">The guarded aggregate identifier.</param>
    /// <returns>The identifying inputs for the guard.</returns>
    private static List<InputFact> PerGuardSegments(List<InputFact> inputs, string guard)
    {
        var selected = new List<InputFact>();

        void Add(InputFact input)
        {
            if (!selected.Any(existing => existing.PascalName == input.PascalName))
            {
                selected.Add(input);
            }
        }

        foreach (var input in inputs.Where(IsScopeInput))
        {
            Add(input);
        }

        foreach (var input in inputs.Where(candidate => IdentifiesAny(candidate, [guard])))
        {
            Add(input);
        }

        foreach (var input in inputs.Where(IsYearInput))
        {
            Add(input);
        }

        return selected.Count > 0 ? selected : IdentifyingInputs(inputs, [guard]);
    }

    /// <summary>Whether an input scopes every tenant of the hold: a declared scope role, a tenant identification, or a tenant or business name.</summary>
    /// <param name="input">The input to test.</param>
    /// <returns>True when the input is a tenant scope.</returns>
    private static bool IsScopeInput(InputFact input)
    {
        if (input.Role == "scope")
        {
            return true;
        }

        if (input.Identifies is { Length: > 0 } identifies
            && string.Equals(NameOfGuard(identifies), "tenant", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var kebab = Naming.Kebab(input.RawName);

        return kebab.Contains("tenant", StringComparison.Ordinal)
            || kebab is "business" or "business-id";
    }

    /// <summary>Whether an input names a year segment of the hold key.</summary>
    /// <param name="input">The input to test.</param>
    /// <returns>True when the input name contains a year.</returns>
    private static bool IsYearInput(InputFact input) =>
        Naming.Kebab(input.RawName).Contains("year", StringComparison.Ordinal);

    /// <summary>Whether an input identifies one of the guarded aggregates, ignoring any part suffix.</summary>
    /// <param name="input">The input to test.</param>
    /// <param name="guards">The guarded aggregate identifiers.</param>
    /// <returns>True when the input identifies a guarded aggregate.</returns>
    private static bool IdentifiesAny(InputFact input, List<string> guards)
    {
        if (input.Identifies is not { Length: > 0 } identifies)
        {
            return false;
        }

        var hash = identifies.IndexOf('#');
        var baseId = hash >= 0 ? identifies[..hash] : identifies;

        return guards.Any(guard => string.Equals(guard, baseId, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The placeholder names of one key template, in order, with malformed braces reported.</summary>
    /// <param name="key">The key template the record states.</param>
    /// <param name="malformed">True when a brace opens without closing.</param>
    /// <returns>The placeholder names as written.</returns>
    private static List<string> PlaceholderNames(string key, out bool malformed)
    {
        var names = new List<string>();
        var index = 0;
        malformed = false;

        while (index < key.Length)
        {
            var open = key.IndexOf('{', index);

            if (open < 0)
            {
                break;
            }

            var close = key.IndexOf('}', open + 1);

            if (close < 0)
            {
                malformed = true;
                break;
            }

            names.Add(key[(open + 1)..close]);
            index = close + 1;
        }

        return names;
    }

    /// <summary>
    ///     Fails the sync when the two sides of a race scenario resolve different
    ///     hold key templates: a shared reader and an exclusive writer over the same
    ///     guarded state must contend on the exact same key, or neither waits for
    ///     the other.
    /// </summary>
    /// <param name="model">The built project model holding the use case and scenario records.</param>
    /// <exception cref="InvalidOperationException">Competing commands resolve different hold key templates (hold-key-unscoped).</exception>
    private static void ValidateCompetingHoldKeys(ProjectModel model)
    {
        foreach (var scenario in model.Records.Where(record => record.Type == RecordTypes.Scenario))
        {
            foreach (var competitorId in scenario.Ids(RecordFields.CompetesWith))
            {
                var ownId = OwnUseCaseIdOf(scenario, competitorId);

                if (ownId is null)
                {
                    continue;
                }

                var own = model.Records.FirstOrDefault(record => record.Id == ownId);
                var competitor = model.Records.FirstOrDefault(record => record.Id == competitorId);

                if (own is null
                    || competitor is null
                    || own.Field(RecordFields.Kind) != "command"
                    || competitor.Field(RecordFields.Kind) != "command"
                    || !DeclaresHold(own)
                    || !DeclaresHold(competitor))
                {
                    continue;
                }

                var ownTemplate = ResolveHoldTemplate(own, HoldModeOf(own), GuardsOf(own), InputsOf(own)).Template;
                var competitorTemplate = ResolveHoldTemplate(competitor, HoldModeOf(competitor), GuardsOf(competitor), InputsOf(competitor)).Template;

                if (!string.Equals(ownTemplate, competitorTemplate, StringComparison.Ordinal))
                {
                    throw UnscopedHoldKey(
                        own,
                        $"competing commands '{ownId}' ('{ownTemplate}') and '{competitorId}' ('{competitorTemplate}') resolve different hold key templates");
                }
            }
        }
    }

    /// <summary>The hold mode a record states, defaulting to exclusive.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The hold mode as written.</returns>
    private static string HoldModeOf(Record useCase) =>
        TextOf(ObjectOf(useCase.Raw, RecordFields.Consistency), RecordFields.HoldMode) is { Length: > 0 } stated
            ? stated
            : "exclusive";

    /// <summary>The use case a scenario drives against its competitor: its module and the scenario home segment.</summary>
    /// <param name="scenario">The scenario record.</param>
    /// <param name="competitorId">The competing use case identifier.</param>
    /// <returns>The scenario use case identifier, or null when it cannot be derived.</returns>
    private static string? OwnUseCaseIdOf(Record scenario, string competitorId)
    {
        if (!Identifiers.TrySplit(scenario.Id, out _, out var home, out _) || home is not { Length: > 0 })
        {
            return null;
        }

        var module = scenario.Module;

        if (string.IsNullOrEmpty(module)
            && Identifiers.TrySplit(competitorId, out _, out var competitorModule, out _))
        {
            module = competitorModule;
        }

        return string.IsNullOrEmpty(module) ? null : $"use-case/{module}.{home}";
    }

    /// <summary>The path of one generated or suppressor file relative to the consumer root, with forward slashes.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="path">The absolute file path.</param>
    /// <returns>The relative path, or the path itself when no root is known.</returns>
    private static string RelativeTo(string? root, string path) =>
        string.IsNullOrEmpty(root)
            ? path.Replace('\\', '/')
            : Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Whether a command record declares a hold: cross-aggregate guards, a hold mode, or a hold key in its consistency.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when the record declares a hold.</returns>
    private static bool DeclaresHold(Record useCase)
    {
        if (GuardsOf(useCase).Count > 0)
        {
            return true;
        }

        var consistency = ObjectOf(useCase.Raw, RecordFields.Consistency);

        return TextOf(consistency, RecordFields.HoldMode) is { Length: > 0 }
            || TextOf(consistency, RecordFields.HoldKey) is { Length: > 0 };
    }

    /// <summary>
    ///     The hold patience expression of a consistency object: the stated positive
    ///     <c>patience</c> duration, else the stated positive <c>holdDuration</c>, else
    ///     thirty seconds. A stated duration is an ISO duration as a TimeSpan, a number
    ///     of seconds, or a TimeSpan expression emitted as written (the configurable
    ///     form a fast test profile states instead of the production wait). A zero or
    ///     negative stated duration never renders: a zero patience refuses every hold
    ///     at once, so the guard falls through to the next stated duration and finally
    ///     to the positive default.
    /// </summary>
    /// <param name="consistency">The consistency object, or null when the record states none.</param>
    /// <returns>The positive TimeSpan expression.</returns>
    private static string PatienceOf(JsonElement? consistency) =>
        PositiveDurationOf(consistency, RecordFields.Patience)
        ?? PositiveDurationOf(consistency, RecordFields.HoldDuration)
        ?? "TimeSpan.FromSeconds(30)";

    /// <summary>The positive duration expression one consistency member states: a positive number of seconds, a positive ISO duration as a TimeSpan, or a positive TimeSpan expression as written; null when the member states none or a non-positive duration.</summary>
    /// <param name="consistency">The consistency object, or null when the record states none.</param>
    /// <param name="field">The duration member name: patience or holdDuration.</param>
    /// <returns>The positive TimeSpan expression, or null.</returns>
    private static string? PositiveDurationOf(JsonElement? consistency, string field)
    {
        if (consistency is JsonElement element
            && element.TryGetProperty(field, out var stated)
            && stated.ValueKind == JsonValueKind.Number
            && stated.TryGetInt64(out var seconds)
            && seconds > 0)
        {
            return $"TimeSpan.FromSeconds({seconds})";
        }

        var text = TextOf(consistency, field)?.Trim();

        if (text is not { Length: > 0 })
        {
            return null;
        }

        if (IsoDurationTicks(text, out var ticks))
        {
            return ticks > 0 ? DurationOf(ticks) : null;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var wholeSeconds) && wholeSeconds > 0)
        {
            return $"TimeSpan.FromSeconds({wholeSeconds})";
        }

        return IsTimeSpanExpression(text) && !IsNonPositiveTimeSpanExpression(text) ? text : null;
    }

    /// <summary>Whether one TimeSpan expression states a zero or negative duration: a qualified or parenthesised <c>TimeSpan.Zero</c>, a qualified or parenthesised <c>TimeSpan.From...</c> factory call whose numeric argument is zero or negative, even when that argument itself is parenthesised, or a <c>TimeSpan</c> construction whose arguments state no positive duration.</summary>
    /// <param name="text">The TimeSpan expression as written.</param>
    /// <returns>True when the expression can only render a non-positive duration.</returns>
    private static bool IsNonPositiveTimeSpanExpression(string text)
    {
        var compact = WithoutOuterParentheses(
            new string(text.Where(ch => !char.IsWhiteSpace(ch)).ToArray()).Replace("global::", string.Empty, StringComparison.Ordinal));

        if (string.Equals(compact, "TimeSpan.Zero", StringComparison.Ordinal)
            || compact.EndsWith(".TimeSpan.Zero", StringComparison.Ordinal))
        {
            return true;
        }

        var marker = compact.IndexOf("TimeSpan.From", StringComparison.Ordinal);

        if (marker >= 0)
        {
            var factoryOpen = compact.IndexOf('(', marker);

            if (factoryOpen < 0)
            {
                return false;
            }

            var factoryClose = MatchingParenIndexOf(compact, factoryOpen);

            return factoryClose > factoryOpen + 1
                && NonPositiveNumericOf(compact[(factoryOpen + 1)..factoryClose]);
        }

        var construction = compact.IndexOf("TimeSpan(", StringComparison.Ordinal);

        if (construction < 0)
        {
            return false;
        }

        var open = construction + "TimeSpan".Length;

        if (MatchingParenIndexOf(compact, open) != compact.Length - 1)
        {
            return false;
        }

        var arguments = compact[(open + 1)..^1].Split(',');

        return arguments.Length == 1
            ? NonPositiveNumericOf(arguments[0])
            : arguments.Length > 0 && arguments.All(argument => NumericAmountOf(argument, out var amount) && amount == 0);
    }

    /// <summary>Whether one numeric argument text, possibly parenthesised or signed, states a zero or negative amount.</summary>
    /// <param name="text">The numeric argument as written.</param>
    /// <returns>True when the argument parses to an amount that is zero or negative.</returns>
    private static bool NonPositiveNumericOf(string text) =>
        NumericAmountOf(text, out var amount) && amount <= 0;

    /// <summary>The numeric amount one argument text states: its parenthesised, signed, suffixed numeric text parsed in the invariant culture.</summary>
    /// <param name="text">The numeric argument as written.</param>
    /// <param name="amount">The parsed amount, or zero when the text parses to no amount.</param>
    /// <returns>True when the text parses to a numeric amount.</returns>
    private static bool NumericAmountOf(string text, out decimal amount)
    {
        amount = 0;
        var value = WithoutOuterParentheses(text.Replace(" ", "", StringComparison.Ordinal));
        var negative = false;

        if (value.StartsWith('-'))
        {
            negative = true;
            value = WithoutOuterParentheses(value[1..]);
        }
        else if (value.StartsWith('+'))
        {
            value = WithoutOuterParentheses(value[1..]);
        }

        if (value.Length > 1 && char.IsLetter(value[^1]) && "dDmMfFlL".Contains(value[^1]))
        {
            value = value[..^1];
        }

        if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out amount))
        {
            return false;
        }

        if (negative)
        {
            amount = -amount;
        }

        return true;
    }

    /// <summary>The text with every pair of parentheses that encloses the whole text removed.</summary>
    /// <param name="text">The expression text as written.</param>
    /// <returns>The unwrapped expression text.</returns>
    private static string WithoutOuterParentheses(string text)
    {
        var value = text;

        while (value.Length >= 2
            && value[0] == '('
            && value[^1] == ')'
            && MatchingParenIndexOf(value, 0) == value.Length - 1)
        {
            value = value[1..^1];
        }

        return value;
    }

    /// <summary>The index of the closing parenthesis matching the opening parenthesis at one position, or negative one when none matches.</summary>
    /// <param name="text">The expression text as written.</param>
    /// <param name="open">The index of the opening parenthesis.</param>
    /// <returns>The matching closing parenthesis index, or negative one.</returns>
    private static int MatchingParenIndexOf(string text, int open)
    {
        if (open < 0 || open >= text.Length || text[open] != '(')
        {
            return -1;
        }

        var depth = 0;

        for (var index = open; index < text.Length; index++)
        {
            if (text[index] == '(')
            {
                depth++;
            }
            else if (text[index] == ')')
            {
                depth--;

                if (depth == 0)
                {
                    return index;
                }
            }
        }

        return -1;
    }

    /// <summary>Whether one patience text reads as a C# TimeSpan expression: a plain, qualified, or parenthesised member access or factory call with no literal, separator, or line break.</summary>
    /// <param name="text">The patience text as written.</param>
    /// <returns>True when the text is a plain dotted expression.</returns>
    private static bool IsTimeSpanExpression(string text) =>
        text.Length > 0
        && (char.IsLetter(text[0]) || text[0] == '(')
        && text.Contains('.', StringComparison.Ordinal)
        && text.All(ch => char.IsLetterOrDigit(ch) || ch is '.' or '_' or '(' or ')' or ',' or ' ' or ':' or '\t');

    /// <summary>The body expression of the hold key selector for one hold key template: the template read from the command, through the same placeholder rule as the idempotency key.</summary>
    /// <param name="holdKey">The hold key template the record states.</param>
    /// <param name="declaredInputs">The declared input member names of the command, in PascalCase.</param>
    /// <returns>The selector body expression, without the lambda.</returns>
    private static string HoldKeySelectorBody(string holdKey, HashSet<string> declaredInputs)
    {
        var selector = KeySelector(holdKey, declaredInputs);
        const string prefix = "static command => ";

        return selector.StartsWith(prefix, StringComparison.Ordinal) ? selector[prefix.Length..] : selector;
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

        if (kind == "command" && DeclaresHold(record))
        {
            concerns.Add("Hold");
        }

        return concerns;
    }

    /// <summary>The pipeline concern names a definition class carries, in pipeline order.</summary>
    private static readonly string[] Concerns = ["Authorization", "RequiredAuthorization", "Audit", "Tenancy", "Idempotency", "Hold"];

    /// <summary>
    ///     The definition interface names a hand-written definition class implements, each with the concern it
    ///     suppresses. <c>IAuditTargetDefinition</c> is deliberately absent: it is a companion of the audit
    ///     definition, so a hand-written audit target definition never suppresses the generated audit definition.
    /// </summary>
    private static readonly (string Interface, string Concern)[] DefinitionInterfaces =
    [
        ("IAuthorizationDefinition", "Authorization"),
        ("IAuditDefinition", "Audit"),
        ("ITenancyDefinition", "Tenancy"),
        ("IIdempotencyDefinition", "Idempotency"),
        ("IHoldDefinition", "Hold"),
    ];

    /// <summary>The declaration type names an <c>IMessageDefinition</c> second argument carries, each with the concern it suppresses.</summary>
    private static readonly (string Declaration, string Concern)[] MessageDefinitionDeclarations =
    [
        ("AuthorizationDeclaration", "Authorization"),
        ("RequiredAuthorization", "RequiredAuthorization"),
        ("RequiredSelf", "RequiredSelf"),
        ("AuditDeclaration", "Audit"),
        ("TenancyDeclaration", "Tenancy"),
        ("IdempotencyDeclaration", "Idempotency"),
        ("HoldDeclaration", "Hold"),
    ];

    /// <summary>
    ///     Inspects non-generated C# files in the use case subtree for hand-written pipeline definitions.
    ///     A top-level type carrying the generated definition name or any type implementing a concern's
    ///     definition interface suppresses that concern, and a hand-written partial hold definition
    ///     suppresses the sealed generated hold definition it would otherwise duplicate, unless
    ///     suppression is bypassed, in which case the sealed hold definition still renders and no
    ///     suppression is recorded for it. A file the active plan deletes suppresses nothing.
    /// </summary>
    /// <param name="message">The message type name, such as SubmitExpenseCommand.</param>
    /// <param name="definitionsFolder">The Definitions folder of the use case Application folder.</param>
    /// <param name="bypassSuppression">When true, a hand-written partial hold definition does not suppress the sealed generated hold definition.</param>
    /// <returns>The suppressed concern names and the first suppressor file and trigger of each suppressed concern.</returns>
    private static (HashSet<string> SuppressedConcerns, Dictionary<string, (string? Path, string? Trigger)> Suppressors) InspectUseCaseFolder(string message, string definitionsFolder, bool bypassSuppression)
    {
        var suppressed = new HashSet<string>(StringComparer.Ordinal);
        var suppressors = new Dictionary<string, (string? Path, string? Trigger)>(StringComparer.Ordinal);

        void Suppress(string concern, string file, string trigger)
        {
            suppressed.Add(concern);

            if (!suppressors.ContainsKey(concern))
            {
                suppressors[concern] = (file, trigger);
            }
        }

        var useCaseFolder = Path.GetDirectoryName(definitionsFolder);

        if (useCaseFolder is null || !Directory.Exists(useCaseFolder))
        {
            return (suppressed, suppressors);
        }

        try
        {
            foreach (var file in Directory.EnumerateFiles(useCaseFolder, "*.cs", SearchOption.AllDirectories))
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

                foreach (var declaration in CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                {
                    if (declaration.Parent is TypeDeclarationSyntax)
                    {
                        continue;
                    }

                    var isPartial = declaration is TypeDeclarationSyntax typeDeclaration
                        && typeDeclaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));

                    if (!isPartial)
                    {
                        foreach (var concern in Concerns)
                        {
                            if (string.Equals(declaration.Identifier.ValueText, message + concern + "Definition", StringComparison.OrdinalIgnoreCase))
                            {
                                Suppress(concern, file, "non-partial-type");
                            }
                        }
                    }

                    if (!bypassSuppression
                        && isPartial
                        && string.Equals(declaration.Identifier.ValueText, message + "HoldDefinition", StringComparison.OrdinalIgnoreCase))
                    {
                        Suppress("Hold", file, "partial-type");
                    }

                    if (declaration.BaseList is null)
                    {
                        continue;
                    }

                    foreach (var baseType in declaration.BaseList.Types)
                    {
                        if (ConcernOf(baseType.Type, message) is { } concern)
                        {
                            Suppress(concern, file, "interface-impl");
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An unreadable subtree keeps the concerns found so far; the generated files still render.
        }

        return (suppressed, suppressors);
    }

    /// <summary>The concern a base type suppresses for the message: its definition interface, or its <c>IMessageDefinition</c> declaration type, when its message argument names this message.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The suppressed concern name, or null when the base type defines no concern of this message.</returns>
    private static string? ConcernOf(TypeSyntax type, string message)
    {
        var (name, arguments) = SimpleNameOf(type);

        if (name == "IMessageDefinition" && arguments.Count >= 2 && arguments[0] == message)
        {
            foreach (var (declaration, concern) in MessageDefinitionDeclarations)
            {
                if (arguments[1] == declaration)
                {
                    return concern;
                }
            }

            return null;
        }

        if (arguments.Count > 0 && arguments[0] != message)
        {
            return null;
        }

        foreach (var (definitionInterface, concern) in DefinitionInterfaces)
        {
            if (name == definitionInterface)
            {
                return concern;
            }
        }

        return null;
    }

    /// <summary>The simple name of a type syntax and the simple names of its generic arguments: the rightmost identifier of a qualified name.</summary>
    /// <param name="type">The type syntax.</param>
    /// <returns>The simple name with its generic argument names.</returns>
    private static (string Name, List<string> Arguments) SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => (identifier.Identifier.ValueText, new List<string>()),
        GenericNameSyntax generic => (generic.Identifier.ValueText, generic.TypeArgumentList.Arguments.Select(argument => SimpleNameOf(argument).Name).ToList()),
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        AliasQualifiedNameSyntax alias => SimpleNameOf(alias.Name),
        _ => ("", new List<string>()),
    };

    /// <summary>Whether <c>AccessPolicies.InTenant</c> is an invocable method, memoized for the build pass so each target render does not rescan every source tree.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when the method form should be emitted; otherwise false.</returns>
    private static bool InTenantIsMethodOf(ProjectModel model) =>
        SyncPlan.Memoize(
            "pipeline-definitions-in-tenant-is-method",
            () => InTenantIsMethodCore(model));

    /// <summary>
    ///     Whether <c>AccessPolicies.InTenant</c> is an invocable method in the consumer's Platform
    ///     code, read from <see cref="ProjectModel.SourceTrees" /> and from Platform source files on
    ///     disk. False only when a field, constant, or property named <c>InTenant</c> is declared and
    ///     no <c>InTenant</c> method is; true when a method is declared, and true by default when no
    ///     <c>AccessPolicies</c> source declares <c>InTenant</c> at all.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when the method form should be emitted; otherwise false.</returns>
    private static bool InTenantIsMethodCore(ProjectModel model)
    {
        var hasMethod = false;
        var hasConstantForm = false;

        void InspectTree(SyntaxTree tree)
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (declaration.Parent is TypeDeclarationSyntax
                    || !string.Equals(declaration.Identifier.ValueText, "AccessPolicies", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (var method in declaration.Members.OfType<MethodDeclarationSyntax>())
                {
                    if (string.Equals(method.Identifier.ValueText, "InTenant", StringComparison.Ordinal))
                    {
                        hasMethod = true;
                    }
                }

                foreach (var field in declaration.Members.OfType<FieldDeclarationSyntax>())
                {
                    foreach (var variable in field.Declaration.Variables)
                    {
                        if (string.Equals(variable.Identifier.ValueText, "InTenant", StringComparison.Ordinal))
                        {
                            hasConstantForm = true;
                        }
                    }
                }

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    if (string.Equals(property.Identifier.ValueText, "InTenant", StringComparison.Ordinal))
                    {
                        hasConstantForm = true;
                    }
                }
            }
        }

        if (model.SourceTrees is { Count: > 0 })
        {
            foreach (var (_, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                InspectTree(tree);
            }
        }

        if (!hasMethod && !hasConstantForm)
        {
            foreach (var root in AccessPoliciesRootsOf(model))
            {
                if (hasMethod || hasConstantForm)
                {
                    break;
                }

                IEnumerable<string> diskFiles;

                try
                {
                    diskFiles = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var file in diskFiles.OrderBy(path => path, StringComparer.Ordinal))
                {
                    if (model.SourceTrees is not null && model.SourceTrees.ContainsKey(file))
                    {
                        continue;
                    }

                    var relative = Path.GetRelativePath(root, file);

                    if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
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

                    if (!text.Contains("AccessPolicies", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    InspectTree(CSharpSyntaxTree.ParseText(text));

                    if (hasMethod || hasConstantForm)
                    {
                        break;
                    }
                }
            }
        }

        return hasMethod || !hasConstantForm;
    }

    /// <summary>The existing Platform project directories to search on disk for an <c>AccessPolicies</c> declaration, in deterministic order.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The existing Platform directories.</returns>
    private static List<string> AccessPoliciesRootsOf(ProjectModel model)
    {
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfExists(string candidate)
        {
            if (candidate.Length == 0 || !Directory.Exists(candidate))
            {
                return;
            }

            var full = Path.GetFullPath(candidate);

            if (seen.Add(full))
            {
                roots.Add(full);
            }
        }

        AddIfExists(model.Config.PlatformRoot);

        if (model.Config.Root.Length > 0)
        {
            var apiSrc = Path.Combine(model.Config.Root, "apps", "api", "src");

            if (Directory.Exists(apiSrc))
            {
                try
                {
                    foreach (var dir in Directory.EnumerateDirectories(apiSrc, "*.Platform")
                        .OrderBy(path => path, StringComparer.Ordinal))
                    {
                        AddIfExists(dir);
                    }

                    AddIfExists(Path.Combine(apiSrc, "Platform"));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // Ignore unreadable source directories.
                }
            }

            AddIfExists(Path.Combine(model.Config.Root, "Platform"));
        }

        return roots;
    }

    /// <summary>Renders the authorization definition from the access grant, or null when the record states none.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="inTenantIsMethod">Whether <c>AccessPolicies.InTenant</c> is an invocable method; when false, the constant/property form is emitted.</param>
    /// <param name="useLiteralPolicies">Whether to emit literal LiteBus message-policy keys instead of <c>AccessPolicies</c> helper calls.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? AuthorizationBlock(Record useCase, string message, bool inTenantIsMethod = true, bool useLiteralPolicies = false)
    {
        var access = ObjectOf(useCase.Raw, RecordFields.Access);
        var grant = TextOf(access, RecordFields.Grant);

        if (grant is null)
        {
            return null;
        }

        var declaration = AuthorizationOf(grant, access, inTenantIsMethod, useLiteralPolicies);

        var lines = DefinitionDocs($"Authorizes {useCase.Title} from the {grant} grant.", useCase.Id, "authorization");
        lines.Add($"internal sealed class {message}AuthorizationDefinition : IAuthorizationDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the authorization the guard evaluates for the message.</summary>");
        lines.Add($"    public AuthorizationDeclaration Authorization => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>The resolved target authorization of one use case: the Platform authorizations, its primary aggregate target, and its secondary same-organizer scope checks.</summary>
    /// <param name="RequiredAuthorizationNamespace">The namespace declaring <c>RequiredAuthorization</c>.</param>
    /// <param name="AuthorizationSubjectNamespace">The namespace declaring <c>AuthorizationSubject</c>.</param>
    /// <param name="ScopeCheckNamespace">The namespace declaring <c>ScopeCheck</c>, or null when the Platform declares none.</param>
    /// <param name="AggregateTypeName">The primary target aggregate type name.</param>
    /// <param name="AggregateTypeNamespace">The namespace declaring the primary target aggregate type.</param>
    /// <param name="PrimaryPropertyName">The message property carrying the primary target identifier.</param>
    /// <param name="ScopeChecks">The resolved secondary scope checks in input declaration order.</param>
    internal sealed record RequiredAuthorizationContext(
        string RequiredAuthorizationNamespace,
        string AuthorizationSubjectNamespace,
        string? ScopeCheckNamespace,
        string AggregateTypeName,
        string AggregateTypeNamespace,
        string PrimaryPropertyName,
        IReadOnlyList<RequiredAuthorizationScopeCheck> ScopeChecks);

    /// <summary>One secondary same-organizer scope check of a target authorization.</summary>
    /// <param name="TypeName">The secondary aggregate type name.</param>
    /// <param name="Namespace">The namespace declaring the secondary aggregate type.</param>
    /// <param name="PropertyName">The message property carrying the secondary aggregate identifier.</param>
    internal sealed record RequiredAuthorizationScopeCheck(string TypeName, string Namespace, string PropertyName);

    /// <summary>The resolved self-authorization of one use case: the Platform RequiredSelf namespace and the non-claim target account property name.</summary>
    /// <param name="RequiredSelfNamespace">The namespace declaring <c>RequiredSelf</c>.</param>
    /// <param name="TargetPropertyName">The message property carrying the target user-account identifier.</param>
    internal sealed record RequiredSelfContext(string RequiredSelfNamespace, string TargetPropertyName);

    /// <summary>
    ///     Resolves the self-authorization of one use case, or null when it renders none: emits only when the use case
    ///     uses a self grant, carries a claim input identifying the acting account, and carries a separate non-claim
    ///     required input identifying the same user-account aggregate (such as AccountId).
    /// </summary>
    /// <param name="record">The use case record.</param>
    /// <param name="requiredSelfNamespace">The namespace declaring <c>RequiredSelf</c>.</param>
    /// <returns>The resolved context, or null.</returns>
    private static RequiredSelfContext? RequiredSelfContextOf(Record record, string requiredSelfNamespace)
    {
        var access = ObjectOf(record.Raw, RecordFields.Access);
        var grant = TextOf(access, RecordFields.Grant);

        if (grant is null
            || (!string.Equals(grant, "self", StringComparison.Ordinal)
                && !grant.StartsWith("self(", StringComparison.Ordinal)))
        {
            return null;
        }

        var inputs = InputsOf(record);
        var claimAccount = inputs.FirstOrDefault(input =>
            string.Equals(input.Origin, "claim", StringComparison.Ordinal)
            && IsTargetInput(input)
            && input.Identifies is { Length: > 0 });

        if (claimAccount is null)
        {
            return null;
        }

        var target = inputs.FirstOrDefault(input =>
            !string.Equals(input.Origin, "claim", StringComparison.Ordinal)
            && IsTargetInput(input)
            && string.Equals(input.Identifies, claimAccount.Identifies, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(input.PascalName, claimAccount.PascalName, StringComparison.Ordinal));

        return target is null ? null : new RequiredSelfContext(requiredSelfNamespace, target.PascalName);
    }

    /// <summary>Renders the required self definition targeting the explicit account input property.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="context">The resolved self-authorization context.</param>
    /// <returns>The class lines.</returns>
    private static List<string> RequiredSelfBlock(Record useCase, string message, RequiredSelfContext context)
    {
        var lines = DefinitionDocs($"Declares that {useCase.Title} may only be taken by the account it names.", useCase.Id, "authorization");
        lines.Add("[GeneratedCode(\"LiteSpec.Cli\", \"7.0.0\")]");
        lines.Add($"internal sealed class {message}RequiredSelfDefinition : IMessageDefinition<{message}, RequiredSelf>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the required self target the guard evaluates for the message.</summary>");
        lines.Add($"    public RequiredSelf Value => RequiredSelf.Of<{message}>(message => message.{context.TargetPropertyName}.Value);");
        lines.Add("}");

        return lines;
    }

    /// <summary>
    ///     Resolves the target authorization of one use case, or null when it renders none: a self-scoped or public use
    ///     case, a record whose target input is optional, or a record with no input identifying its target aggregate.
    ///     The primary input identifies the owning aggregate; a module-level use case takes its first same-module
    ///     aggregate input other than an organizer or tenant root. A secondary input becomes a scope check only when
    ///     its aggregate type resolves to a declared namespace, so the render never names an unresolved type.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="record">The use case record.</param>
    /// <param name="module">The kebab-case module name of the record.</param>
    /// <param name="moduleNamespace">The C# namespace root of the module.</param>
    /// <param name="requiredAuthorizationNamespace">The namespace declaring <c>RequiredAuthorization</c>.</param>
    /// <param name="authorizationSubjectNamespace">The namespace declaring <c>AuthorizationSubject</c>.</param>
    /// <param name="scopeCheckNamespace">The namespace declaring <c>ScopeCheck</c>, or null when the Platform declares none.</param>
    /// <returns>The resolved context, or null.</returns>
    private static RequiredAuthorizationContext? RequiredAuthorizationContextOf(
        ProjectModel model,
        Record record,
        string module,
        string moduleNamespace,
        string requiredAuthorizationNamespace,
        string authorizationSubjectNamespace,
        string? scopeCheckNamespace)
    {
        var access = ObjectOf(record.Raw, RecordFields.Access);
        var grant = TextOf(access, RecordFields.Grant);
        var tenant = TextOf(access, RecordFields.Tenant);

        if (TextOf(access, RecordFields.Scope) == "self"
            || grant is "public" or "self" or "system" or "anonymous"
            || grant?.StartsWith("self(", StringComparison.Ordinal) == true
            || tenant is "none" or "cross" or "cross-tenant" or "public")
        {
            return null;
        }

        var inputs = InputsOf(record);
        var owningAggregate = UseCaseQueries.AggregateOf(model, record);
        InputFact? primary = null;
        string? aggregateName = null;

        if (owningAggregate is not null)
        {
            foreach (var input in inputs)
            {
                if (IsTargetInput(input)
                    && string.Equals(input.Identifies, owningAggregate.Id, StringComparison.OrdinalIgnoreCase))
                {
                    primary = input;
                    break;
                }
            }

            if (primary is not null
                && Identifiers.TrySplit(owningAggregate.Id, out _, out _, out var holder)
                && holder.Length > 0)
            {
                aggregateName = holder;
            }
        }
        else
        {
            foreach (var input in inputs)
            {
                if (!IsTargetInput(input)
                    || !SyncNaming.TrySplitAggregateIdentifies(input.Identifies, out var home, out var name)
                    || (home is not null && !string.Equals(home, module, StringComparison.OrdinalIgnoreCase))
                    || string.Equals(name, "organizer", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(name, "tenant", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                primary = input;
                aggregateName = name;
                break;
            }
        }

        if (primary is null || aggregateName is null)
        {
            return null;
        }

        var aggregateTypeName = Naming.Pascal(aggregateName);
        var aggregateTypeNamespace = $"{moduleNamespace}.Domain.{Naming.PluralPascal(aggregateName)}";
        if (PlatformTypeLocator.ResolveAnyTypeNamespace(model, aggregateTypeName) is { Length: > 0 } localAggNs
            && localAggNs.StartsWith(moduleNamespace + ".", StringComparison.Ordinal))
        {
            aggregateTypeNamespace = localAggNs;
        }

        var scopeChecks = new List<RequiredAuthorizationScopeCheck>();

        if (scopeCheckNamespace is { Length: > 0 })
        {
            var taken = new HashSet<string>(StringComparer.Ordinal) { primary.PascalName };

            foreach (var input in inputs)
            {
                if (!IsTargetInput(input)
                    || !taken.Add(input.PascalName)
                    || !SyncNaming.TrySplitAggregateIdentifies(input.Identifies, out _, out var name))
                {
                    continue;
                }

                var typeName = Naming.Pascal(name);

                if (string.Equals(typeName, aggregateTypeName, StringComparison.Ordinal))
                {
                    continue;
                }

                var resolvedNamespace = PlatformTypeLocator.ResolveAnyTypeNamespace(model, typeName);

                if (!string.IsNullOrEmpty(resolvedNamespace)
                    && resolvedNamespace.StartsWith(moduleNamespace + ".", StringComparison.Ordinal))
                {
                    scopeChecks.Add(new RequiredAuthorizationScopeCheck(typeName, resolvedNamespace, input.PascalName));
                }
            }
        }

        return new RequiredAuthorizationContext(
            requiredAuthorizationNamespace,
            authorizationSubjectNamespace,
            scopeCheckNamespace,
            aggregateTypeName,
            aggregateTypeNamespace,
            primary.PascalName,
            scopeChecks);
    }

    /// <summary>Whether one input can carry a target selector: it is neither marked optional nor typed nullable.</summary>
    /// <param name="input">The input fact.</param>
    /// <returns>True when the input is a usable target.</returns>
    private static bool IsTargetInput(InputFact input) =>
        !input.Optional && input.Type?.EndsWith('?', StringComparison.Ordinal) != true;

    /// <summary>Renders the required authorization definition: the target record of the primary aggregate input, with one same-organizer scope check per resolved secondary input.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="context">The resolved target authorization context.</param>
    /// <returns>The class lines.</returns>
    private static List<string> RequiredAuthorizationBlock(Record useCase, string message, RequiredAuthorizationContext context)
    {
        var aggregateTarget = string.IsNullOrEmpty(context.AggregateTypeNamespace)
            ? context.AggregateTypeName
            : $"global::{context.AggregateTypeNamespace}.{context.AggregateTypeName}";
        var subject = $"AuthorizationSubject.TargetRecord<{aggregateTarget}, {message}>(message => message.{context.PrimaryPropertyName}.Value)";
        var declaration = context.ScopeChecks.Count > 0
            ? $"new() {{ Subject = {subject}, AlsoInScope = [{string.Join(", ", context.ScopeChecks.Select(scopeCheck => $"ScopeCheck.SameOrganizerAs<{(string.IsNullOrEmpty(scopeCheck.Namespace) ? scopeCheck.TypeName : $"global::{scopeCheck.Namespace}.{scopeCheck.TypeName}")}, {message}>(message => message.{scopeCheck.PropertyName}.Value)"))}] }}"
            : $"new() {{ Subject = {subject} }}";
        var lines = DefinitionDocs($"Authorizes {useCase.Title} against its {context.AggregateTypeName} target record.", useCase.Id, "authorization");
        lines.Add("/// <follows>litespec/core/backend-application#enforce-target-authorization-in-the-pipeline</follows>");
        lines.Add("[GeneratedCode(\"LiteSpec.Cli\", \"7.0.0\")]");
        lines.Add($"internal sealed class {message}RequiredAuthorizationDefinition : IMessageDefinition<{message}, RequiredAuthorization>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the required authorization the guard evaluates for the message.</summary>");
        lines.Add($"    public RequiredAuthorization Value => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>The authorization declaration for one access grant: the one-argument authorized policy of LiteBus 8.2.0, wrapped for the system identity when the record states runsAs system or orSystem true and for the module policy condition when the record states one.</summary>
    /// <param name="grant">The access grant as written.</param>
    /// <param name="access">The access object, or null when the record states none.</param>
    /// <param name="inTenantIsMethod">Whether <c>AccessPolicies.InTenant</c> is an invocable method; when false, the constant/property form is emitted.</param>
    /// <param name="useLiteralPolicies">Whether to emit literal LiteBus message-policy keys instead of <c>AccessPolicies</c> helper calls.</param>
    /// <returns>The declaration expression.</returns>
    private static string AuthorizationOf(string grant, JsonElement? access, bool inTenantIsMethod = true, bool useLiteralPolicies = false)
    {
        if (PolicyOf(grant, access, inTenantIsMethod, useLiteralPolicies) is not { } policy)
        {
            return grant == "anonymous"
                ? "AuthorizationDeclaration.Exempt(\"Anonymous callers reach this use case.\")"
                : $"AuthorizationDeclaration.Exempt(\"The {SyncNaming.EscapeLiteral(grant)} grant reaches this use case.\")";
        }

        if ((TextOf(access, RecordFields.RunsAs) == "system" || BoolOf(access, RecordFields.OrSystem))
            && grant is not ("system" or "anonymous"))
        {
            policy = useLiteralPolicies
                ? $"\"system-or({LiteralKeyContentOf(policy)})\""
                : $"AccessPolicies.SystemOr({policy})";
        }

        if (TextOf(access, RecordFields.Condition) is { Length: > 0 } condition)
        {
            policy = useLiteralPolicies
                ? $"\"when({SyncNaming.EscapeLiteral(condition)},{LiteralKeyContentOf(policy)})\""
                : $"AccessPolicies.When(\"{SyncNaming.EscapeLiteral(condition)}\", {policy})";
        }

        return $"AuthorizationDeclaration.Authorized({policy})";
    }

    /// <summary>The access policy expression of one grant, or null when the grant exempts the use case instead: a permission names its permission policy, a self permission its self policy, and a stated recent sign-in window (or a stated recentSignIn member) binds the recent sign-in form of the same policy. A permission grant whose access states <c>scope: self</c> with an <c>identityInput</c> names the self policy of that permission, as a <c>self(permission/...)</c> grant does.</summary>
    /// <param name="grant">The access grant as written.</param>
    /// <param name="access">The access object, or null when the record states none.</param>
    /// <param name="inTenantIsMethod">Whether <c>AccessPolicies.InTenant</c> is an invocable method; when false, the constant/property form is emitted.</param>
    /// <param name="useLiteralPolicies">Whether to emit the literal LiteBus message-policy key of the grant instead of an <c>AccessPolicies</c> helper call.</param>
    /// <returns>The policy expression, or null.</returns>
    private static string? PolicyOf(string grant, JsonElement? access, bool inTenantIsMethod = true, bool useLiteralPolicies = false)
    {
        var window = TextOf(access, RecordFields.RecentSignInWindow)
            ?? (TextOf(access, "recentSignIn") is { Length: > 0 } inlineWindow ? inlineWindow : null);
        var recentSignIn = BoolOf(access, "recentSignIn");
        var tenant = TextOf(access, RecordFields.Tenant);
        var selfScoped = TextOf(access, RecordFields.Scope) == "self"
            && TextOf(access, RecordFields.IdentityInput) is { Length: > 0 };

        if (useLiteralPolicies)
        {
            return LiteralPolicyOf(grant, access, window, recentSignIn, tenant, selfScoped);
        }

        var basePolicy = grant switch
        {
            "system" => "AccessPolicies.System",
            "signed-in" => window is { Length: > 0 }
                ? $"AccessPolicies.RecentSignIn({RecentSignInWindowOf(window)})"
                : recentSignIn
                    ? "AccessPolicies.RecentSignIn(TimeSpan.FromMinutes(15))"
                    : tenant == "own"
                        ? inTenantIsMethod
                            ? "AccessPolicies.InTenant(AccessPolicies.SignedIn)"
                            : "AccessPolicies.InTenant"
                        : "AccessPolicies.SignedIn",
            _ when grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                PermissionPolicyOf("SelfPermission", grant["self(permission/".Length..^1], window, recentSignIn, self: true),
            _ when grant.StartsWith("permission/", StringComparison.Ordinal) =>
                PermissionPolicyOf(selfScoped ? "SelfPermission" : "Permission", grant["permission/".Length..], window, recentSignIn, self: selfScoped),
            _ when grant.StartsWith("any(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                AnyPermissionOf(grant["any(permission/".Length..^1]),
            _ when grant.StartsWith("in-tenant(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                $"AccessPolicies.InTenant(\"{SyncNaming.EscapeLiteral(grant["in-tenant(permission/".Length..^1])}\")",
            _ => null,
        };

        if (basePolicy is null)
        {
            return null;
        }

        var callerKinds = StringArrayFrom(access, "callerKinds");
        var deniedCallerKinds = StringArrayFrom(access, "deniedCallerKinds");

        if (callerKinds.Count > 0)
        {
            basePolicy = $"AccessPolicies.CallerKinds({basePolicy}, {string.Join(", ", callerKinds.Select(kind => $"\"{SyncNaming.EscapeLiteral(kind)}\""))})";
        }

        if (deniedCallerKinds.Count > 0)
        {
            basePolicy = $"AccessPolicies.DenyCallerKinds({basePolicy}, {string.Join(", ", deniedCallerKinds.Select(kind => $"\"{SyncNaming.EscapeLiteral(kind)}\""))})";
        }

        return basePolicy;
    }

    /// <summary>The literal LiteBus message-policy expression of one grant: the quoted policy key a platform without an <c>AccessPolicies</c> class registers directly, or null when the grant exempts the use case instead.</summary>
    /// <param name="grant">The access grant as written.</param>
    /// <param name="access">The access object, or null when the record states none.</param>
    /// <param name="window">The recent sign-in window as written, or null when the record states none.</param>
    /// <param name="recentSignIn">Whether the record states a true recentSignIn member beside no window.</param>
    /// <param name="tenant">The tenant statement of the access object, such as <c>own</c>, or null.</param>
    /// <param name="selfScoped">Whether a permission grant is self-scoped by a stated scope and identity input.</param>
    /// <returns>The quoted literal policy key expression, or null.</returns>
    private static string? LiteralPolicyOf(string grant, JsonElement? access, string? window, bool recentSignIn, string? tenant, bool selfScoped)
    {
        var key = grant switch
        {
            "system" => "system",
            "record-owner" => "record-owner",
            "signed-in" => window is { Length: > 0 } || recentSignIn
                ? "recent-sign-in(signed-in)"
                : tenant == "own"
                    ? "in-tenant(signed-in)"
                    : "signed-in",
            _ when grant.StartsWith("self(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                PermissionLiteralKeyOf(grant["self(permission/".Length..^1], window, recentSignIn, self: true),
            _ when grant.StartsWith("permission/", StringComparison.Ordinal) =>
                PermissionLiteralKeyOf(grant["permission/".Length..], window, recentSignIn, selfScoped),
            _ when grant.StartsWith("any(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                AnyPermissionLiteralKeyOf(grant["any(permission/".Length..^1]),
            _ when grant.StartsWith("in-tenant(permission/", StringComparison.Ordinal) && grant.EndsWith(')') =>
                grant,
            _ => null,
        };

        if (key is null)
        {
            return null;
        }

        var callerKinds = StringArrayFrom(access, "callerKinds");

        if (callerKinds.Count > 0)
        {
            key = $"caller-kinds({key},{string.Join(",", callerKinds)})";
        }

        var deniedCallerKinds = StringArrayFrom(access, "deniedCallerKinds");

        if (deniedCallerKinds.Count > 0)
        {
            key = $"deny-caller-kinds({key},{string.Join(",", deniedCallerKinds)})";
        }

        return $"\"{SyncNaming.EscapeLiteral(key)}\"";
    }

    /// <summary>The literal policy key of one permission: its plain key, or its recent sign-in form when the record states a recent sign-in window or a true recentSignIn member.</summary>
    /// <param name="permission">The permission identifier segment, without its permission prefix.</param>
    /// <param name="window">The recent sign-in window as written, or null when the record states none.</param>
    /// <param name="recentSignIn">Whether the record states a true recentSignIn member beside no window.</param>
    /// <param name="self">Whether the permission is self-scoped.</param>
    /// <returns>The literal policy key.</returns>
    private static string PermissionLiteralKeyOf(string permission, string? window, bool recentSignIn, bool self)
    {
        var plain = self ? $"self(permission/{permission})" : $"permission/{permission}";

        return window is { Length: > 0 } || recentSignIn
            ? $"recent-sign-in({plain})"
            : plain;
    }

    /// <summary>The literal any-permission policy key of an any grant: one permission key per listed permission, in declaration order.</summary>
    /// <param name="permissions">The permission segments of the grant, comma-separated, each written as a permission identifier.</param>
    /// <returns>The literal policy key, or null when the grant lists no permission.</returns>
    private static string? AnyPermissionLiteralKeyOf(string permissions)
    {
        var keys = permissions
            .Split(',')
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .Select(part => part.StartsWith("permission/", StringComparison.Ordinal) ? part["permission/".Length..] : part)
            .Select(part => $"permission/{part}")
            .ToList();

        return keys.Count == 0 ? null : $"any-permission({string.Join(",", keys)})";
    }

    /// <summary>The key content of one quoted literal policy expression, without its surrounding quotes.</summary>
    /// <param name="expression">The quoted literal policy expression.</param>
    /// <returns>The unquoted key content.</returns>
    private static string LiteralKeyContentOf(string expression) =>
        expression.Length >= 2 && expression[0] == '"' && expression[^1] == '"'
            ? expression[1..^1]
            : expression;

    /// <summary>Whether the platform declares an <c>AccessPolicies</c> class in source trees or in the Platform folders on disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>True when an <c>AccessPolicies</c> declaration is found; otherwise false.</returns>
    private static bool HasAccessPoliciesOf(ProjectModel model)
    {
        if (PlatformTypeLocator.ResolveAnyTypeNamespace(model, "AccessPolicies") is not null)
        {
            return true;
        }

        foreach (var root in AccessPoliciesRootsOf(model))
        {
            IEnumerable<string> diskFiles;

            try
            {
                diskFiles = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in diskFiles.OrderBy(path => path, StringComparer.Ordinal))
            {
                if (model.SourceTrees is not null && model.SourceTrees.ContainsKey(file))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(root, file);

                if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)))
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

                if (!text.Contains("AccessPolicies", StringComparison.Ordinal))
                {
                    continue;
                }

                var declares = CSharpSyntaxTree.ParseText(text).GetRoot()
                    .DescendantNodes().OfType<TypeDeclarationSyntax>()
                    .Any(declaration => declaration.Parent is not TypeDeclarationSyntax
                        && string.Equals(declaration.Identifier.ValueText, "AccessPolicies", StringComparison.Ordinal));

                if (declares)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Reads one string array member of a JSON object into a list of trimmed non-empty values.</summary>
    /// <param name="entry">The entry.</param>
    /// <param name="name">The name.</param>
    /// <returns>The values.</returns>
    private static List<string> StringArrayFrom(JsonElement? entry, string name)
    {
        var values = new List<string>();

        if (entry is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var array)
            || array.ValueKind != JsonValueKind.Array)
        {
            return values;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } value)
            {
                values.Add(value);
            }
        }

        return values;
    }

    /// <summary>The policy expression of one permission: its plain form, or its recent sign-in form when the record states a recent sign-in window or a true recentSignIn member.</summary>
    /// <param name="plainForm">The plain policy factory name: Permission or SelfPermission.</param>
    /// <param name="permission">The permission identifier segment, without its permission prefix.</param>
    /// <param name="window">The recent sign-in window as written, or null when the record states none.</param>
    /// <param name="recentSignIn">Whether the record states a true recentSignIn member beside no window.</param>
    /// <param name="self">Whether the permission is self-scoped.</param>
    /// <returns>The policy expression.</returns>
    private static string PermissionPolicyOf(string plainForm, string permission, string? window, bool recentSignIn, bool self)
    {
        var escaped = SyncNaming.EscapeLiteral(permission);

        if (window is not { Length: > 0 } && !recentSignIn)
        {
            return $"AccessPolicies.{plainForm}(\"{escaped}\")";
        }

        return self
            ? $"AccessPolicies.RecentSignInSelf(\"{escaped}\")"
            : $"AccessPolicies.RecentSignIn(\"{escaped}\")";
    }

    /// <summary>The any-permission policy of an any grant: one permission policy name per listed permission, in declaration order.</summary>
    /// <param name="permissions">The permission segments of the grant, comma-separated, each written as a permission identifier.</param>
    /// <returns>The policy expression, or null when the grant lists no permission.</returns>
    private static string? AnyPermissionOf(string permissions)
    {
        var names = permissions
            .Split(',')
            .Select(part => part.Trim())
            .Where(part => part.Length > 0)
            .Select(part => part.StartsWith("permission/", StringComparison.Ordinal) ? part["permission/".Length..] : part)
            .Select(part => $"\"{SyncNaming.EscapeLiteral(part)}\"")
            .ToList();

        return names.Count == 0 ? null : $"AccessPolicies.AnyPermission({string.Join(", ", names)})";
    }

    /// <summary>The recent sign-in window argument of one window: the setting identifier it names, or the duration it states as a TimeSpan.</summary>
    /// <param name="window">The recent sign-in window as written.</param>
    /// <returns>The window argument expression.</returns>
    private static string RecentSignInWindowOf(string window) =>
        IsoDurationTicks(window, out var ticks)
            ? DurationOf(ticks)
            : $"\"{SyncNaming.EscapeLiteral(window)}\"";

    /// <summary>The TimeSpan expression of one duration in ticks, in the largest whole unit that divides it.</summary>
    /// <param name="ticks">The duration ticks.</param>
    /// <returns>The TimeSpan factory expression.</returns>
    private static string DurationOf(long ticks)
    {
        if (ticks % TimeSpan.TicksPerDay == 0)
        {
            return $"TimeSpan.FromDays({ticks / TimeSpan.TicksPerDay})";
        }

        if (ticks % TimeSpan.TicksPerHour == 0)
        {
            return $"TimeSpan.FromHours({ticks / TimeSpan.TicksPerHour})";
        }

        if (ticks % TimeSpan.TicksPerMinute == 0)
        {
            return $"TimeSpan.FromMinutes({ticks / TimeSpan.TicksPerMinute})";
        }

        if (ticks % TimeSpan.TicksPerSecond == 0)
        {
            return $"TimeSpan.FromSeconds({ticks / TimeSpan.TicksPerSecond})";
        }

        return $"TimeSpan.FromTicks({ticks})";
    }

    /// <summary>Reads one ISO 8601 duration as ticks: weeks, days and the time part, each with a whole or fractional value.</summary>
    /// <param name="text">The duration text, such as PT15M.</param>
    /// <param name="ticks">The duration ticks when the text parses.</param>
    /// <returns>True when the text is an ISO 8601 duration.</returns>
    private static bool IsoDurationTicks(string text, out long ticks)
    {
        ticks = 0;

        if (text.Length < 2 || text[0] != 'P')
        {
            return false;
        }

        var index = 1;
        var inTime = false;
        var any = false;
        decimal total = 0;

        while (index < text.Length)
        {
            if (text[index] == 'T')
            {
                if (inTime)
                {
                    return false;
                }

                inTime = true;
                index++;
                continue;
            }

            var start = index;

            while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.'))
            {
                index++;
            }

            if (start == index || index >= text.Length
                || !decimal.TryParse(text[start..index], NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            var unit = text[index++];
            long unitTicks;

            switch (unit)
            {
                case 'W' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay * 7;
                    break;
                case 'D' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay;
                    break;
                case 'H' when inTime:
                    unitTicks = TimeSpan.TicksPerHour;
                    break;
                case 'M' when inTime:
                    unitTicks = TimeSpan.TicksPerMinute;
                    break;
                case 'S' when inTime:
                    unitTicks = TimeSpan.TicksPerSecond;
                    break;
                default:
                    return false;
            }

            total += value * unitTicks;
            any = true;
        }

        if (!any || total > long.MaxValue)
        {
            return false;
        }

        ticks = (long)decimal.Round(total);
        return true;
    }

    /// <summary>Renders the audit definition from the audit record, or null when the record states no audit.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="auditCategorySupported">Whether the consumer's <c>AuditDeclaration</c> exposes a category; when false, the audited declaration omits the stated category.</param>
    /// <param name="auditTargetKindSupported">Whether the consumer's <c>AuditDeclaration</c> exposes a target kind; when false, the audited declaration omits the stated target kind.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? AuditBlock(Record useCase, string message, bool auditCategorySupported = true, bool auditTargetKindSupported = true)
    {
        if (!useCase.Has(RecordFields.Audit))
        {
            return null;
        }

        var audit = ObjectOf(useCase.Raw, RecordFields.Audit);
        string declaration;
        string summary;
        string? comment = null;

        if (AuditExemptOf(audit, out var reason))
        {
            declaration = $"AuditDeclaration.Exempt(\"{SyncNaming.EscapeLiteral(reason)}\")";
            summary = $"Declares {useCase.Title} exempt from auditing.";
        }
        else
        {
            declaration = AuditedDeclarationOf(useCase, audit, auditCategorySupported, auditTargetKindSupported);
            summary = auditCategorySupported && TextOf(audit, RecordFields.Category) is { Length: > 0 } category
                ? $"Audits {useCase.Title} under {category}."
                : $"Audits {useCase.Title}.";

            var (targets, note, projectorOverride) = AuditTargetOf(useCase, audit, message);
            comment = note;

            if (projectorOverride is { Length: > 0 })
            {
                if (projectorOverride.StartsWith("With", StringComparison.Ordinal))
                {
                    declaration += "." + projectorOverride;
                }
                else
                {
                    declaration += $".WithTargetFrom<{message}>({projectorOverride})";
                }
            }
            else if (targets is { Count: > 0 })
            {
                var projector = targets.Count == 1
                    ? $"static command => {AuditMemberTextOf(useCase, targets[0], "command")}"
                    : $"static command => $\"{string.Join(":", targets.Select(target => $"{{{AuditInterpolationTextOf(useCase, target, "command")}}}"))}\"";
                declaration += $".WithTargetFrom<{message}>({projector})";
            }

            if (AuditReasonSelectorOf(useCase, audit, message) is { Length: > 0 } reasonSelector)
            {
                declaration += "." + reasonSelector;
            }

            if (AuditPropertiesSelectorOf(useCase, audit, message) is { Length: > 0 } propertiesSelector)
            {
                declaration += "." + propertiesSelector;
            }
        }

        var lines = DefinitionDocs(summary, useCase.Id, "audit");
        lines.Add($"internal sealed class {message}AuditDefinition : IAuditDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the audit the pipeline records for the message.</summary>");

        if (comment is { Length: > 0 })
        {
            lines.Add($"    // {comment}");
        }

        lines.Add($"    public AuditDeclaration Audit => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>The audited declaration of one audit record: the use case action with its stated category and target kind, each omitted when the consumer's <c>AuditDeclaration</c> exposes no such member.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <param name="auditCategorySupported">Whether the consumer's <c>AuditDeclaration</c> exposes a category.</param>
    /// <param name="auditTargetKindSupported">Whether the consumer's <c>AuditDeclaration</c> exposes a target kind.</param>
    /// <returns>The declaration expression.</returns>
    private static string AuditedDeclarationOf(Record useCase, JsonElement? audit, bool auditCategorySupported = true, bool auditTargetKindSupported = true)
    {
        var category = auditCategorySupported ? TextOf(audit, RecordFields.Category) : null;
        var targetKind = auditTargetKindSupported ? AuditTargetKindOf(audit) : null;
        var arguments = $"\"{SyncNaming.EscapeLiteral(useCase.Id)}\"";

        if (category is { Length: > 0 } && targetKind is { Length: > 0 })
        {
            arguments += $", \"{SyncNaming.EscapeLiteral(category)}\", \"{SyncNaming.EscapeLiteral(targetKind)}\"";
        }
        else if (category is { Length: > 0 })
        {
            arguments += $", \"{SyncNaming.EscapeLiteral(category)}\"";
        }
        else if (targetKind is { Length: > 0 })
        {
            arguments += $", targetKind: \"{SyncNaming.EscapeLiteral(targetKind)}\"";
        }

        return $"AuditDeclaration.Audited({arguments})";
    }

    /// <summary>The audited entity kind the audit record states, normalized to its name segment: an aggregate identifier names its entity by the segment after its module, a bare kind names itself.</summary>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <returns>The entity kind, or null when the record states none.</returns>
    private static string? AuditTargetKindOf(JsonElement? audit)
    {
        if (TextOf(audit, RecordFields.TargetKind) is not { Length: > 0 } stated)
        {
            return null;
        }

        var tail = stated[(stated.LastIndexOf('/') + 1)..];
        var dot = tail.LastIndexOf('.');

        return dot >= 0 ? tail[(dot + 1)..] : tail;
    }

    /// <summary>The declared input member names of a use case record, in PascalCase.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The declared input member names.</returns>
    private static HashSet<string> DeclaredInputNames(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in useCase.Objects(RecordFields.Inputs))
        {
            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                names.Add(Naming.Pascal(name));
            }
        }

        return names;
    }

    /// <summary>The input member names the message record carries, in PascalCase: every top-level declared input except a derived server-only input, which the server mints instead of the caller, mirroring the message fields the use-case-messages sync renders.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The input member names on the message record.</returns>
    private static HashSet<string> MessageInputNamesOf(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in useCase.Objects(RecordFields.Inputs))
        {
            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name
                && SyncPlan.IsTopLevelFieldName(name)
                && !string.Equals(TextOf(entry, RecordFields.Origin), "derived", StringComparison.Ordinal))
            {
                names.Add(Naming.Pascal(name));
            }
        }

        return names;
    }

    /// <summary>The declared type of one input member in PascalCase, or null when the record declares no such input or states no type for it.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="member">The input member name in PascalCase.</param>
    /// <returns>The declared input type as written, or null.</returns>
    private static string? InputTypeOf(Record useCase, string member) =>
        InputsOf(useCase).FirstOrDefault(input => string.Equals(input.PascalName, member, StringComparison.Ordinal))?.Type;

    /// <summary>The declared type of one output member in PascalCase, or null when the record declares no such output or states no type for it.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="member">The output member name in PascalCase.</param>
    /// <returns>The declared output type as written, or null.</returns>
    private static string? OutputTypeOf(Record useCase, string member)
    {
        if (useCase.Field(RecordFields.Kind) == "query")
        {
            if (useCase.Raw.ValueKind == JsonValueKind.Object
                && useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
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
                        foreach (var entry in listed.EnumerateArray())
                        {
                            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name
                                && string.Equals(Naming.Pascal(name), member, StringComparison.Ordinal))
                            {
                                return TextOf(entry, RecordFields.Type);
                            }
                        }
                    }
                }
            }

            return null;
        }

        foreach (var entry in useCase.Objects(RecordFields.Outputs))
        {
            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name
                && string.Equals(Naming.Pascal(name), member, StringComparison.Ordinal))
            {
                return TextOf(entry, RecordFields.Type);
            }
        }

        return null;
    }

    /// <summary>Whether one declared type is a strongly-typed identifier type: a simple type name ending in Id, never a collection or generic type. The untyped id type and the primitive types never qualify.</summary>
    /// <param name="type">The declared type as written, or null.</param>
    /// <returns>True when the type names a typed identifier carrying a Value.</returns>
    private static bool IsTypedIdType(string? type)
    {
        if (type is null)
        {
            return false;
        }

        var trimmed = type.Trim().TrimEnd('?');

        return trimmed.EndsWith("Id", StringComparison.Ordinal)
            && !trimmed.Contains('<')
            && !trimmed.Contains('[');
    }

    /// <summary>The text expression reading one member for an audit projector: a strongly-typed identifier member reads its Value, so the audit carries the identifier text and never the wrapper text.</summary>
    /// <param name="useCase">The use case record holding the member declaration.</param>
    /// <param name="member">The member name in PascalCase.</param>
    /// <param name="prefix">The read prefix: command or message for an input member, result for an output member.</param>
    /// <returns>The member read with its ToString suffix.</returns>
    private static string AuditMemberTextOf(Record useCase, string member, string prefix)
    {
        var input = prefix == "result"
            ? null
            : InputsOf(useCase).FirstOrDefault(candidate => string.Equals(candidate.PascalName, member, StringComparison.Ordinal));
        var type = prefix == "result" ? OutputTypeOf(useCase, member) : input?.Type;
        var access = $"{prefix}.{member}";

        if (input is { Optional: true })
        {
            return IsTypedIdType(type)
                ? $"{access}?.Value.ToString() ?? string.Empty"
                : $"{access}?.ToString() ?? string.Empty";
        }

        return IsTypedIdType(type) ? $"{access}.Value.ToString()" : $"{access}.ToString()";
    }

    /// <summary>The interpolation expression reading one member inside an audit target or reason template: a strongly-typed identifier member reads its Value with ToString, so the interpolated text never carries the wrapper text; any other member reads plainly, as the interpolation itself renders its text.</summary>
    /// <param name="useCase">The use case record holding the member declaration.</param>
    /// <param name="member">The member name in PascalCase.</param>
    /// <param name="prefix">The read prefix: command or message for an input member, result for an output member.</param>
    /// <returns>The member read for one interpolation hole.</returns>
    private static string AuditInterpolationTextOf(Record useCase, string member, string prefix)
    {
        var type = prefix == "result" ? OutputTypeOf(useCase, member) : InputTypeOf(useCase, member);
        var access = $"{prefix}.{member}";

        return IsTypedIdType(type) ? $"{access}.Value.ToString()" : access;
    }

    /// <summary>The declared output member names of a use case record, in PascalCase: the names of its outputs array for a command, or of every include group field for a query.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The declared output member names.</returns>
    private static HashSet<string> DeclaredOutputNames(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        if (useCase.Field(RecordFields.Kind) == "query")
        {
            if (useCase.Raw.ValueKind == JsonValueKind.Object
                && useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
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
                        foreach (var entry in listed.EnumerateArray())
                        {
                            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name)
                            {
                                names.Add(Naming.Pascal(name));
                            }
                        }
                    }
                }
            }

            return names;
        }

        foreach (var entry in useCase.Objects(RecordFields.Outputs))
        {
            if (TextOf(entry, RecordFields.Name) is { Length: > 0 } name)
            {
                names.Add(Naming.Pascal(name));
            }
        }

        return names;
    }

    /// <summary>Whether the record states an outputs declaration at all: a command outputs entry (array, empty array or <c>none</c>) or a query outputs object.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>True when an outputs entry stands on the record.</returns>
    private static bool DeclaresOutputs(Record useCase) =>
        useCase.Raw.ValueKind == JsonValueKind.Object
        && useCase.Raw.TryGetProperty(RecordFields.Outputs, out _);

    /// <summary>The fallback output member names of a command that states no outputs: the identity of each aggregate it writes, as the scaffold result carries.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <returns>The fallback output member names.</returns>
    private static HashSet<string> FallbackOutputNames(Record useCase)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var write in useCase.Ids(RecordFields.Writes))
        {
            if (Identifiers.TrySplit(SyncNaming.StripFragment(write), out _, out _, out var leaf) && leaf.Length > 0)
            {
                names.Add(Naming.Pascal(leaf) + "Id");
            }
        }

        return names;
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

    /// <summary>
    ///     The audit target selector members, an overriding projector expression, and the note for a target
    ///     the message cannot carry: the stated targetProperty input when the record states one, else the
    ///     named inputs, validated against the declared inputs when the record declares any, or the batch
    ///     boundary input, each as PascalCase member names read off the message; an interpolated template
    ///     target and a conditional target render their projector directly; an outputs field or a per-record
    ///     aggregate names no message member and keeps the note the definition states.
    /// </summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The target member names or projector expression, or null, with the note for a target the handler records itself.</returns>
    private static (List<string>? Targets, string? Note, string? Projector) AuditTargetOf(Record useCase, JsonElement? audit, string message)
    {
        if (audit is not JsonElement element
            || element.ValueKind != JsonValueKind.Object)
        {
            return (null, null, null);
        }

        var declared = DeclaredInputNames(useCase);

        List<string>? MembersOf(List<string> raw)
        {
            var members = raw.Select(Naming.Pascal).ToList();

            if (declared.Count == 0)
            {
                return members.Count > 0 ? members : null;
            }

            var kept = members.Where(declared.Contains).ToList();

            return kept.Count > 0 ? kept : null;
        }

        if (TextOf(element, RecordFields.TargetProperty) is { Length: > 0 } targetProperty)
        {
            return (MembersOf([targetProperty]), null, null);
        }

        if (!element.TryGetProperty(RecordFields.Target, out var target))
        {
            return (null, null, null);
        }

        if (target.ValueKind == JsonValueKind.String && target.GetString() is { Length: > 0 } single)
        {
            if (single.Contains('{', StringComparison.Ordinal))
            {
                return (null, null, InterpolatedTargetProjector(useCase, single));
            }

            return (MembersOf([single]), null, null);
        }

        if (target.ValueKind == JsonValueKind.Array)
        {
            var inputs = target.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 })
                .Select(entry => entry.GetString()!)
                .ToList();

            return (MembersOf(inputs), null, null);
        }

        if (target.ValueKind == JsonValueKind.Object
            && TextOf(target, RecordFields.Kind) == "conditional"
            && TextOf(target, "when") is { Length: > 0 } when
            && TextOf(target, "then") is { Length: > 0 } then
            && TextOf(target, "else") is { Length: > 0 } otherwise)
        {
            return (null, null, ConditionalTargetProjector(useCase, when, then, otherwise, declared));
        }

        if (target.ValueKind == JsonValueKind.Object
            && TextOf(target, "from") == "outputs"
            && TextOf(target, "field") is { Length: > 0 } field)
        {
            var resultType = ResultTypeNameOf(message);
            return (null, null, $"WithTargetFromResult<{message}, {resultType}>((message, result) => {AuditMemberTextOf(useCase, Naming.Pascal(field), "result")})");
        }

        if (target.ValueKind == JsonValueKind.Object
            && TextOf(target, RecordFields.Kind) == "batch"
            && TextOf(target, "by") is { Length: > 0 } boundary)
        {
            return (MembersOf([boundary]), null, null);
        }

        if (target.ValueKind == JsonValueKind.Object
            && TextOf(target, RecordFields.Kind) == "per-record"
            && TextOf(target, "aggregate") is { Length: > 0 } aggregate)
        {
            return (null, $"The audit target is recorded per {aggregate} record through the audit scope.", null);
        }

        return (null, null, null);
    }

    /// <summary>The WithTargetFrom projector of one interpolated audit target template: each placeholder read from the command with the literal segments kept, or null when a placeholder names no declared input.</summary>
    /// <param name="useCase">The use case record holding the declared inputs.</param>
    /// <param name="template">The target template as written, such as {expenseId}:{periodCode}.</param>
    /// <returns>One projector expression, or null.</returns>
    private static string? InterpolatedTargetProjector(Record useCase, string template)
    {
        var placeholders = PlaceholderNames(template, out var malformed);

        if (malformed || placeholders.Count == 0)
        {
            return null;
        }

        var members = placeholders.Select(Naming.Pascal).ToList();
        var declared = DeclaredInputNames(useCase);

        if (declared.Count > 0 && members.Any(member => !declared.Contains(member)))
        {
            return null;
        }

        if (members.Count == 1 && string.Equals(template, $"{{{placeholders[0]}}}", StringComparison.Ordinal))
        {
            return $"static command => {AuditMemberTextOf(useCase, members[0], "command")}";
        }

        var builder = new StringBuilder();
        var index = 0;
        var at = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                builder.Append(SyncNaming.EscapeLiteral(template[index..]));
                break;
            }

            var close = template.IndexOf('}', open + 1);
            builder.Append(SyncNaming.EscapeLiteral(template[index..open]));
            builder.Append('{');
            builder.Append(AuditInterpolationTextOf(useCase, members[at++], "command"));
            builder.Append('}');
            index = close + 1;
        }

        return $"static command => $\"{builder}\"";
    }

    /// <summary>The WithTargetFrom projector of one conditional audit target: the then input when the when flag holds, else the else input, or null when a named input is not declared.</summary>
    /// <param name="useCase">The use case record holding the declared inputs.</param>
    /// <param name="when">The boolean input name as written.</param>
    /// <param name="then">The input name read when the flag holds.</param>
    /// <param name="otherwise">The input name read when the flag does not hold.</param>
    /// <param name="declared">The declared input member names in PascalCase.</param>
    /// <returns>One projector expression, or null.</returns>
    private static string? ConditionalTargetProjector(Record useCase, string when, string then, string otherwise, HashSet<string> declared)
    {
        var condition = Naming.Pascal(when);
        var thenMember = Naming.Pascal(then);
        var elseMember = Naming.Pascal(otherwise);

        if (declared.Count > 0
            && (!declared.Contains(condition) || !declared.Contains(thenMember) || !declared.Contains(elseMember)))
        {
            return null;
        }

        return $"static command => command.{condition} ? {AuditMemberTextOf(useCase, thenMember, "command")} : {AuditMemberTextOf(useCase, elseMember, "command")}";
    }

    /// <summary>The result-aware audit reason selector of one audit record: null when <c>reasonSource</c> states runtime, <c>WithReasonFrom</c> when <c>reasonSource</c> names one message property, <c>WithReasonFromResult</c> when the reason is carried by one outputs field, <c>WithReasonFrom</c> for a reason template over the inputs, or null when the record states none of them.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The selector chain segment, or null.</returns>
    private static string? AuditReasonSelectorOf(Record useCase, JsonElement? audit, string message)
    {
        if (audit is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var resultType = ResultTypeNameOf(message);

        if (TextOf(element, RecordFields.ReasonSource) is { Length: > 0 } reasonSource)
        {
            if (string.Equals(reasonSource, "runtime", StringComparison.Ordinal))
            {
                return null;
            }

            if (reasonSource.StartsWith("message.", StringComparison.Ordinal))
            {
                var member = Naming.Pascal(reasonSource["message.".Length..]);
                var declared = DeclaredInputNames(useCase);

                return declared.Count == 0 || declared.Contains(member)
                    ? $"WithReasonFrom<{message}>(static command => {AuditMemberTextOf(useCase, member, "command")})"
                    : null;
            }
        }

        if (element.TryGetProperty("reasonFromOutput", out var reasonFromOutput)
            && reasonFromOutput.ValueKind == JsonValueKind.Object
            && TextOf(reasonFromOutput, "from") == "outputs"
            && TextOf(reasonFromOutput, "field") is { Length: > 0 } field)
        {
            var member = Naming.Pascal(field);

            if (TextOf(reasonFromOutput, "template") is { Length: > 0 } template)
            {
                var placeholders = PlaceholderNames(template, out var malformed);

                if (!malformed && placeholders.Count > 0 && placeholders.All(name => string.Equals(Naming.Pascal(name), member, StringComparison.Ordinal)))
                {
                    return $"WithReasonFromResult<{message}, {resultType}>((message, result) => {InterpolatedResultProjector(useCase, template, member)})";
                }
            }

            return $"WithReasonFromResult<{message}, {resultType}>((message, result) => {AuditMemberTextOf(useCase, member, "result")})";
        }

        if (TextOf(element, "reasonTemplate") is { Length: > 0 } reasonTemplate
            && InterpolatedTargetProjector(useCase, reasonTemplate) is { Length: > 0 } projector)
        {
            return $"WithReasonFrom<{message}>({projector})";
        }

        return null;
    }

    /// <summary>The interpolated projector of one audit reason template read from the result member.</summary>
    /// <param name="useCase">The use case record holding the result member declaration.</param>
    /// <param name="template">The reason template as written.</param>
    /// <param name="member">The result member name in PascalCase.</param>
    /// <returns>The projector expression.</returns>
    private static string InterpolatedResultProjector(Record useCase, string template, string member)
    {
        var builder = new StringBuilder();
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                builder.Append(SyncNaming.EscapeLiteral(template[index..]));
                break;
            }

            var close = template.IndexOf('}', open + 1);
            builder.Append(SyncNaming.EscapeLiteral(template[index..open]));
            builder.Append('{');
            builder.Append(AuditInterpolationTextOf(useCase, member, "result"));
            builder.Append('}');
            index = close + 1;
        }

        return $"$\"{builder}\"";
    }

    /// <summary>The result-aware audit properties selector of one audit record: <c>WithPropertiesFromResult</c> projecting each stated field from the message when it names a declared input and from the result when it names a declared output, or null when the record states no properties.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="audit">The audit object, or null when the record states none.</param>
    /// <param name="message">The message type name.</param>
    /// <returns>The selector chain segment, or null.</returns>
    /// <exception cref="InvalidOperationException">A stated audit property names neither a declared input nor a declared output, so no result member carries it.</exception>
    private static string? AuditPropertiesSelectorOf(Record useCase, JsonElement? audit, string message)
    {
        if (audit is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty("properties", out var properties)
            || properties.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var declaredInputs = DeclaredInputNames(useCase);
        var declaredOutputs = DeclaredOutputNames(useCase);
        var resultMembers = declaredOutputs.Count > 0 || DeclaresOutputs(useCase)
            ? declaredOutputs
            : FallbackOutputNames(useCase);
        var verifyResult = DeclaresOutputs(useCase) || resultMembers.Count > 0;
        var entries = new List<string>();

        foreach (var entry in properties.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || entry.GetString() is not { Length: > 0 } field)
            {
                continue;
            }

            var member = Naming.Pascal(field);

            if (!declaredInputs.Contains(member) && verifyResult && !resultMembers.Contains(member))
            {
                throw new InvalidOperationException(
                    $"Audit property '{field}' of use case '{useCase.Id}' names neither a declared input nor a declared output; pipeline-definitions cannot project it from the result.");
            }

            var text = AuditMemberTextOf(useCase, member, declaredInputs.Contains(member) ? "message" : "result");
            entries.Add($"new KeyValuePair<string, string>(\"{SyncNaming.EscapeLiteral(field)}\", {text})");
        }

        if (entries.Count == 0)
        {
            return null;
        }

        var resultType = ResultTypeNameOf(message);

        return $"WithPropertiesFromResult<{message}, {resultType}>((message, result) => new[] {{ {string.Join(", ", entries)} }})";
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
            "cross" or "cross-tenant" => reason is { Length: > 0 }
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
        var lines = DefinitionDocs(summary, useCase.Id, "tenancy");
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
    /// <param name="handWrittenMessageMembers">Optional member names declared on a hand-written message type in source.</param>
    /// <returns>The class lines, or null.</returns>
    private static List<string>? IdempotencyBlock(Record useCase, string message, IReadOnlySet<string>? handWrittenMessageMembers = null)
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

        var declaration = IdempotencyDeclarationOf(useCase, message, idempotency, mode, handWrittenMessageMembers);
        var lines = DefinitionDocs($"Declares the {mode} idempotency of {useCase.Title}.", useCase.Id, "idempotency");
        lines.Add($"internal sealed class {message}IdempotencyDefinition : IIdempotencyDefinition<{message}>");
        lines.Add("{");
        lines.Add("    /// <summary>Gets the idempotency the pipeline enforces for the message.</summary>");
        lines.Add($"    public IdempotencyDeclaration Idempotency => {declaration};");
        lines.Add("}");

        return lines;
    }

    /// <summary>Reads the public property and primary-constructor parameter names declared on a hand-written command file in source, or null when no hand-written command file exists.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The owning module folder.</param>
    /// <param name="contractsFolder">The owning module's Contracts folder.</param>
    /// <param name="useCaseFolder">The resolved use-case folder.</param>
    /// <param name="message">The command type name.</param>
    /// <returns>The set of PascalCase member names on the hand-written command type, or null.</returns>
    private static HashSet<string>? HandWrittenMessageMembersOf(
        ProjectModel model,
        string moduleFolder,
        string contractsFolder,
        string useCaseFolder,
        string message)
    {
        var candidatePaths = new List<string>();
        var localInput = Path.Combine(useCaseFolder, "Inputs", message + ".cs");
        if (File.Exists(localInput) && !SyncPlan.IsDeletedPath(localInput))
        {
            candidatePaths.Add(Path.GetFullPath(localInput));
        }

        var roots = new[] { moduleFolder, contractsFolder }
            .Where(dir => !string.IsNullOrWhiteSpace(dir))
            .Select(dir => Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var treeLookup = SyncPlan.GetNormalizedSourceTrees(model).Lookup;
        var members = new HashSet<string>(StringComparer.Ordinal);

        void CollectMembers(SyntaxTree tree)
        {
            foreach (var decl in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            {
                if (!string.Equals(decl.Identifier.ValueText, message, StringComparison.Ordinal))
                {
                    continue;
                }

                if (decl is RecordDeclarationSyntax { ParameterList: { } recParams })
                {
                    foreach (var p in recParams.Parameters)
                    {
                        if (p.Identifier.ValueText.Length > 0)
                        {
                            members.Add(p.Identifier.ValueText);
                        }
                    }
                }
                else if (decl is ClassDeclarationSyntax { ParameterList: { } clsParams })
                {
                    foreach (var p in clsParams.Parameters)
                    {
                        if (p.Identifier.ValueText.Length > 0)
                        {
                            members.Add(p.Identifier.ValueText);
                        }
                    }
                }

                foreach (var prop in decl.Members.OfType<PropertyDeclarationSyntax>())
                {
                    if (prop.Identifier.ValueText.Length > 0
                        && !prop.Modifiers.Any(m => m.IsKind(SyntaxKind.StaticKeyword)))
                    {
                        members.Add(prop.Identifier.ValueText);
                    }
                }
            }
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in candidatePaths)
        {
            if (!seen.Add(path))
            {
                continue;
            }

            if (treeLookup.TryGetValue(path, out var cached))
            {
                CollectMembers(cached);
                continue;
            }

            try
            {
                CollectMembers(CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Ignore unreadable files.
            }
        }

        foreach (var (normalized, tree) in SyncPlan.GetNormalizedSourceTrees(model).SortedEntries)
        {
            if (!string.Equals(Path.GetFileName(normalized), message + ".cs", StringComparison.OrdinalIgnoreCase)
                || !roots.Any(root => normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                || SyncPlan.IsDeletedPath(normalized)
                || !seen.Add(normalized))
            {
                continue;
            }

            CollectMembers(tree);
        }

        return members.Count > 0 ? members : null;
    }

    /// <summary>The idempotency declaration of a command: the keyed declaration with its replay position, its stated release condition, and its non-default scope, the context-keyed declaration when the stated key names an input the command does not carry, or the exemption of a state, none, create-conflict or state-exempt mode.</summary>
    /// <param name="useCase">The use case record.</param>
    /// <param name="message">The message type name.</param>
    /// <param name="idempotency">The idempotency object, or null when the record states none.</param>
    /// <param name="mode">The idempotency mode as written.</param>
    /// <param name="handWrittenMessageMembers">Optional member names declared on a hand-written message type in source.</param>
    /// <returns>The declaration expression.</returns>
    /// <exception cref="InvalidOperationException">The record declares a refuses replay on a result-producing command, which LiteBus 8.2.0 cannot declare.</exception>
    private static string IdempotencyDeclarationOf(Record useCase, string message, JsonElement? idempotency, string mode, IReadOnlySet<string>? handWrittenMessageMembers = null)
    {
        if (mode is not ("key" or "keyed"))
        {
            var reason = TextOf(idempotency, "reason") ?? TextOf(idempotency, "recognizedBy");

            return $"IdempotencyDeclaration.Exempt(\"{SyncNaming.EscapeLiteral(reason ?? mode)}\")";
        }

        var replay = EffectiveReplayOf(idempotency);

        if (replay == "refuses"
            && useCase.Objects(RecordFields.Outputs).Count > 0)
        {
            throw new InvalidOperationException(
                $"Pipeline definitions for '{useCase.Id}': idempotency replay '{StatedReplayOf(idempotency)}' on a result-producing command cannot be declared; " +
                "LiteBus 8.2.0 requires ReplayResult = true for a command that returns a result. Change the record's replay to returns-first-result or acts-again, or remove its outputs.");
        }

        var key = TextOf(idempotency, "key");
        var declaredInputs = DeclaredInputNames(useCase);
        var messageInputs = MessageInputNamesOf(useCase);
        if (handWrittenMessageMembers is not null)
        {
            messageInputs.UnionWith(handWrittenMessageMembers);
        }
        var declaration = KeyReferencesMissingInput(key, declaredInputs.Count > 0, messageInputs)
            ? "IdempotencyDeclaration.KeyedByContext()"
            : $"IdempotencyDeclaration.KeyedBy<{message}>({KeySelector(key, messageInputs, declaredInputs.Count > 0)})";
        var releaseWhen = ReleaseWhenOf(idempotency);
        string? replayPart = null;

        if (releaseWhen.Count > 0)
        {
            var predicate = string.Join(" || ", releaseWhen.Select(name => $"result.{name}"));
            declaration += $".ReleaseClaimWhen<{ResultTypeNameOf(message)}>(static result => {predicate})";
        }
        else if (replay == "acts-again")
        {
            declaration += $".ReleaseClaimWhen<{ResultTypeNameOf(message)}>(static _ => true)";
        }

        switch (replay)
        {
            case "returns-first-result":
            case "acts-again":
                replayPart = "ReplayResult = true";
                break;
            case "refuses":
                replayPart = "ReplayResult = false";
                break;
        }

        var parts = new List<string>();

        if (replayPart is not null)
        {
            parts.Add(replayPart);
        }

        if (TextOf(idempotency, RecordFields.Scope) is { Length: > 0 } scope && scope != "global")
        {
            parts.Add($"Scope = \"{SyncNaming.EscapeLiteral(scope)}\"");
        }

        if (parts.Count > 0)
        {
            declaration += $" with {{ {string.Join(", ", parts)} }}";
        }

        return declaration;
    }

    /// <summary>The effective replay position of one idempotency record: the stated replay word as written, a boolean true replay as returns-first-result, and a boolean false replay as refuses; null when the record states no replay.</summary>
    /// <param name="idempotency">The idempotency object, or null when the record states none.</param>
    /// <returns>The replay position word, or null.</returns>
    private static string? EffectiveReplayOf(JsonElement? idempotency)
    {
        if (TextOf(idempotency, RecordFields.Replay) is { Length: > 0 } stated)
        {
            return stated;
        }

        return BoolMemberOf(idempotency, RecordFields.Replay) switch
        {
            true => "returns-first-result",
            false => "refuses",
            null => null,
        };
    }

    /// <summary>The replay position as the record states it, for the refuses error: the stated word, or the boolean text when the record states a boolean replay.</summary>
    /// <param name="idempotency">The idempotency object, or null when the record states none.</param>
    /// <returns>The stated replay text.</returns>
    private static string StatedReplayOf(JsonElement? idempotency) =>
        TextOf(idempotency, RecordFields.Replay)
        ?? (BoolMemberOf(idempotency, RecordFields.Replay) == false ? "false" : "refuses");

    /// <summary>The released-result property names an idempotency object states in its releaseWhen list, in PascalCase and declaration order, with nameless entries left out.</summary>
    /// <param name="idempotency">The idempotency object, or null when the record states none.</param>
    /// <returns>The result property names that release the claim when true.</returns>
    private static List<string> ReleaseWhenOf(JsonElement? idempotency)
    {
        var names = new List<string>();

        if (idempotency is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(RecordFields.ReleaseWhen, out var releaseWhen)
            || releaseWhen.ValueKind != JsonValueKind.Array)
        {
            return names;
        }

        foreach (var entry in releaseWhen.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } name)
            {
                names.Add(Naming.Pascal(name));
            }
        }

        return names;
    }

    /// <summary>The result type name of a message: its stem with the CommandResult or QueryResult suffix.</summary>
    /// <param name="message">The message type name, such as SubmitExpenseCommand.</param>
    /// <returns>The result type name.</returns>
    private static string ResultTypeNameOf(string message)
    {
        if (message.EndsWith("Command", StringComparison.Ordinal))
        {
            return message[..^"Command".Length] + "CommandResult";
        }

        if (message.EndsWith("Query", StringComparison.Ordinal))
        {
            return message[..^"Query".Length] + "QueryResult";
        }

        return message + "Result";
    }

    /// <summary>Whether one key template names an input the message record does not carry, such as a derived server-only input, so no selector can read it from the command and the declaration keys by the caller-supplied context key instead.</summary>
    /// <param name="key">The key template the record states, or null.</param>
    /// <param name="validate">Whether the record declares inputs to check the placeholders against; a record with none leaves the stated key trusted as written.</param>
    /// <param name="messageInputs">The input member names on the message record, in PascalCase.</param>
    /// <returns>True when a placeholder root names no carried input.</returns>
    private static bool KeyReferencesMissingInput(string? key, bool validate, HashSet<string> messageInputs)
    {
        if (!validate || string.IsNullOrEmpty(key))
        {
            return false;
        }

        foreach (var placeholder in PlaceholderNames(key, out _))
        {
            if (!messageInputs.Contains(Naming.Pascal(placeholder.Split('.')[0])))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The key lambda of a keyed idempotency: the key template with each placeholder read from the command, a placeholder naming no carried input staying literal when the record declares inputs.</summary>
    /// <param name="key">The key template the record states, or null.</param>
    /// <param name="messageInputs">The input member names on the message record, in PascalCase.</param>
    /// <param name="validate">Whether the record declares inputs to check the placeholders against; a record with none leaves the stated key trusted as written.</param>
    /// <returns>The key selector expression.</returns>
    private static string KeySelector(string? key, HashSet<string> messageInputs, bool validate = false)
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
            var property = string.Join(".", placeholder.Split('.').Select(segment => Naming.Pascal(segment)));
            builder.Append(template[index..open]);

            var rootProperty = property.Split('.')[0];

            if (validate && !messageInputs.Contains(rootProperty))
            {
                builder.Append("{{");
                builder.Append(placeholder);
                builder.Append("}}");
            }
            else
            {
                names.Add(property);
                builder.Append("{command.");
                builder.Append(property);
                builder.Append('}');
            }

            index = close + 1;
        }

        if (names.Count == 1 && builder.Length == names[0].Length + "{command.}".Length)
        {
            return $"static command => command.{names[0]}.ToString()";
        }

        return $"static command => $\"{builder}\"";
    }

    /// <summary>The documentation lines every definition class opens with: its summary, the host LiteBus assembly scanner discovery remarks, and the use case it implements under its concern facet.</summary>
    /// <param name="summary">The class summary text.</param>
    /// <param name="useCaseId">The use case identifier.</param>
    /// <param name="facet">The concern facet the mark carries.</param>
    /// <returns>The documentation lines.</returns>
    private static List<string> DefinitionDocs(string summary, string useCaseId, string facet)
    {
        var lines = SyncNaming.XmlDocLines(summary, "");
        lines.Add("/// <remarks>Discovered by the host LiteBus assembly scanner, which wires every Definition type in the host assembly at startup.</remarks>");
        lines.Add(SyncNaming.ImplementsLine(useCaseId, facet));

        return lines;
    }

    /// <summary>Reads one boolean member of a JSON object: a JSON true or false, or the text true or false; null when the member is absent or states another shape.</summary>
    /// <param name="entry">The object to read, or null.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The boolean value, or null.</returns>
    private static bool? BoolMemberOf(JsonElement? entry, string name)
    {
        if (entry is not JsonElement element
            || element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when string.Equals(value.GetString(), "true", StringComparison.Ordinal) => true,
            JsonValueKind.String when string.Equals(value.GetString(), "false", StringComparison.Ordinal) => false,
            _ => null,
        };
    }

    /// <summary>Whether one boolean member of a JSON object states true.</summary>
    /// <param name="entry">The object to read, or null.</param>
    /// <param name="name">The member name.</param>
    /// <returns>True when the member states true.</returns>
    private static bool BoolOf(JsonElement? entry, string name) => BoolMemberOf(entry, name) == true;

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
