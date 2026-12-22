using System.Runtime.CompilerServices;
using System.Text.Json;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the typed notifications the records declare: one sealed
///     notification class per notification carrying its typed parameters, its
///     audience and its locale, its compile-checked deduplication key builder, and
///     its typed dispatcher over the configured messenger interface that formats
///     the template values without reflection, plus the module-level registry of
///     expected templates and the structured journal assertions over captured
///     envelopes. Every generated type is sealed and non-partial with no
///     hand-written companion allowed.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class NotificationsRenderer
{
    /// <summary>The <c>typedParameters</c> field name as notification records write it.</summary>
    private const string TypedParametersField = "typedParameters";

    /// <summary>Per-model cache of the notification type index, built once from the model's source trees and the C# files under its root.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, NotificationTypeIndex> TypeIndexByModel = new();

    /// <summary>
    ///     The notification type index of one <see cref="ProjectModel" />: every declared
    ///     type namespace by simple type name, and every interface name declared in a
    ///     platform file, collected in one scan of the model's source trees and the
    ///     C# files under <see cref="ConsumerConfig.Root" /> that the walk does not skip.
    /// </summary>
    private sealed class NotificationTypeIndex
    {
        /// <summary>Gets the gate guarding index rebuilds.</summary>
        public object Gate { get; } = new();

        /// <summary>Gets or sets the source-tree set the index was built from.</summary>
        public IReadOnlyDictionary<string, SyntaxTree>? SourceTrees { get; set; }

        /// <summary>Gets or sets the source-tree count when the index was built.</summary>
        public int SourceCount { get; set; } = -1;

        /// <summary>Gets or sets the consumer root the disk scan was built from.</summary>
        public string? Root { get; set; }

        /// <summary>Gets or sets every declared type namespace by simple type name, in scan order: source trees in ordinal key order, then disk files in walk order.</summary>
        public Dictionary<string, List<(string Namespace, string FileOrFolder)>> TypesByName { get; set; } = [];

        /// <summary>Gets or sets the interface names declared in platform source trees and platform files under the root.</summary>
        public HashSet<string> PlatformInterfaces { get; set; } = [];
    }

    /// <summary>One typed notification parameter: its name and record type as written, its C# rendering, and its unique property name.</summary>
    /// <param name="Name">The parameter name as the record writes it, such as loanId.</param>
    /// <param name="RecordType">The parameter type as the record writes it, such as date-time.</param>
    /// <param name="CSharpType">The C# type the parameter renders as, such as LoanId or DateTimeOffset.</param>
    /// <param name="Identifies">The identifies value behind a typed identifier parameter, or null.</param>
    /// <param name="Required">Whether the record marks the parameter required; an absent mark reads as required.</param>
    /// <param name="PropertyName">The unique PascalCase property name the rendered record carries.</param>
    /// <param name="Meaning">The meaning the parameter record states, or null when it states none.</param>
    public sealed record NotificationParameter(
        string Name,
        string RecordType,
        string CSharpType,
        string? Identifies,
        bool Required,
        string PropertyName,
        string? Meaning = null);

    /// <summary>
    ///     One notification the records determine: its typed parameters in
    ///     <c>typedParameters</c> order, the actor identifier type of its single
    ///     audience actor, and the literal template key, channels, consent rule,
    ///     locale and deduplication key its dispatcher sends.
    /// </summary>
    /// <param name="RecordId">The notification identifier the files implement.</param>
    /// <param name="Name">The notification name in kebab-case, the name segment of its record identifier.</param>
    /// <param name="Summary">The meaning the notification record states.</param>
    /// <param name="Parameters">The typed parameters in <c>typedParameters</c> order.</param>
    /// <param name="ActorTypeName">The audience actor identifier type name, such as ReaderId.</param>
    /// <param name="Locale">The locale the notification declares.</param>
    /// <param name="TemplateKey">The message template key the dispatcher sends.</param>
    /// <param name="Channels">The delivery channels the notification declares, such as email.</param>
    /// <param name="ConsentRule">The consent rule identifier, or null when the notification declares none.</param>
    /// <param name="DeduplicationKeyTemplate">The deduplication key template with its validated placeholders.</param>
    /// <param name="ActorTypeNamespace">The resolved C# namespace of <paramref name="ActorTypeName" />, or null when the audience uses <c>string</c> or relies on the default Kernel Values namespace.</param>
    public sealed record NotificationSpec(
        string RecordId,
        string Name,
        string Summary,
        IReadOnlyList<NotificationParameter> Parameters,
        string ActorTypeName,
        string Locale,
        string TemplateKey,
        IReadOnlyList<string> Channels,
        string? ConsentRule,
        string DeduplicationKeyTemplate,
        string? ActorTypeNamespace = null);

    /// <summary>One expected template of the module registry: its template key, its required parameter names, and its channels.</summary>
    /// <param name="TemplateKey">The declared template key.</param>
    /// <param name="RequiredParameters">The required parameter names in <c>typedParameters</c> order.</param>
    /// <param name="Channels">The delivery channels the notification declares.</param>
    /// <param name="IsSms">Whether the notification declares the <c>sms</c> channel.</param>
    public sealed record RegistryEntry(
        string TemplateKey,
        IReadOnlyList<string> RequiredParameters,
        IReadOnlyList<string> Channels,
        bool IsSms);

    /// <summary>The notification record type name of one notification name, such as LoanDueReminderNotification.</summary>
    /// <param name="name">The notification name in kebab-case.</param>
    /// <returns>The notification type name.</returns>
    internal static string TypeNameOf(string name) => SyncNaming.JoinPascalNames(SyncNaming.ModulePascal(name), "Notification");

    /// <summary>
    ///     Renders one notification as C#: an internal sealed class with an
    ///     explicit constructor holding one documented parameter per typed
    ///     parameter in <c>typedParameters</c> order, the audience and the locale
    ///     last, one documented <c>{ get; init; }</c> property per member, and
    ///     the <c>implements</c> mark of its record identifier. The class is a
    ///     pure data carrier: the zero-reflection template formatting lives on
    ///     the dispatcher that sends the notification.
    /// </summary>
    /// <param name="spec">The notification being rendered.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Application, Notifications and notification folders.</param>
    /// <param name="model">The built project model holding sync targets and aggregate records, or null to use Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderNotificationDotnet(
        NotificationSpec spec,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null)
    {
        var typeName = TypeNameOf(spec.Name);
        var root = @namespace.Split('.')[0];
        var fields = spec.Parameters
            .Select(parameter => new DomainEventsRenderer.DomainEventField(
                parameter.Name,
                parameter.CSharpType,
                parameter.Identifies))
            .ToList();
        var properties = spec.Parameters
            .Select(parameter => new SyncNaming.DataClassProperty(
                parameter.PropertyName,
                ParameterNameOf(parameter.PropertyName),
                parameter.CSharpType,
                MeaningOf(parameter)))
            .Append(new SyncNaming.DataClassProperty(
                "Audience",
                "audience",
                $"IReadOnlyList<{spec.ActorTypeName}>",
                "The audience actors the notification is sent to."))
            .Append(new SyncNaming.DataClassProperty(
                "Locale",
                "locale",
                "string",
                "The locale the notification template renders in."))
            .ToList();
        var summary = spec.Summary.Length > 0 ? spec.Summary : $"One {Humanized(spec.Name)} notification.";
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            typeName,
            summary,
            [
                SyncNaming.ImplementsLine(spec.RecordId),
                "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            ],
            properties));

        var candidates = new List<string> { "System.Collections.Generic" };

        if (spec.ActorTypeNamespace is { Length: > 0 } actorNamespace)
        {
            candidates.Add(actorNamespace);
        }
        else if (model is null && !string.Equals(spec.ActorTypeName, "string", StringComparison.Ordinal))
        {
            candidates.Add(root + ".Kernel.Values");
        }

        candidates.AddRange(model is not null
            ? SyncPlan.FieldUsingsOf(fields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(fields, @namespace));
        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', classLines), @namespace);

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

    /// <summary>The camelCase constructor parameter name of one notification property, escaped when it is a C# keyword and prefixed when it opens with a digit.</summary>
    /// <param name="propertyName">The PascalCase property name.</param>
    /// <returns>The constructor parameter name.</returns>
    private static string ParameterNameOf(string propertyName)
    {
        var parameterName = SyncNaming.Camel(propertyName);

        if (parameterName.Length == 0 || char.IsDigit(parameterName[0]))
        {
            parameterName = "_" + parameterName;
        }

        return SyncNaming.EscapeIdentifier(parameterName);
    }

    /// <summary>The documented meaning of one notification property: the meaning its parameter states, or a composed sentence from its humanized name when it states none.</summary>
    /// <param name="parameter">The typed parameter behind the property.</param>
    /// <returns>The property meaning text.</returns>
    private static string MeaningOf(NotificationParameter parameter) =>
        parameter.Meaning is { Length: > 0 } meaning ? meaning : $"The {Humanized(parameter.Name)}.";

    /// <summary>The name as spaced lowercase words, such as loan due reminder for loan-due-reminder, or value when no word survives.</summary>
    /// <param name="name">The notification or parameter name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string Humanized(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>
    ///     Renders the deduplication key builder of one notification as C#: an
    ///     internal static class whose <c>Of</c> method interpolates the validated
    ///     placeholders of the declared key template with the same per-type
    ///     formatter the dispatcher <c>ToTemplateValues</c> method uses.
    /// </summary>
    /// <param name="spec">The notification being rendered.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Application, Notifications and notification folders.</param>
    /// <param name="includeOf">Whether the generated class defines <c>Of</c>.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDeduplicationKeyDotnet(NotificationSpec spec, string @namespace, bool includeOf = true)
    {
        var typeName = TypeNameOf(spec.Name);
        var body = new List<string>();
        body.AddRange(SyncNaming.XmlDocLines($"The deduplication key builder of {typeName}.", ""));
        body.Add(SyncNaming.ImplementsLine(spec.RecordId));
        body.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        body.Add($"internal static class {typeName}DeduplicationKey");
        body.Add("{");

        if (includeOf)
        {
            body.Add("    /// <summary>Builds the deduplication key of the notification from its validated parameters.</summary>");
            body.Add($"    /// <param name=\"notification\">The {SyncNaming.EscapeXml(typeName)} whose parameters the key interpolates.</param>");
            body.Add("    /// <returns>The deduplication key.</returns>");
            body.Add($"    public static string Of({typeName} notification) =>");
            body.Add($"        {InterpolatedKeyOf(spec)};");
        }

        body.Add("}");
        var candidates = new List<string>();

        if (spec.Parameters.Any(NeedsCulture))
        {
            candidates.Add("System.Globalization");
        }

        if (spec.Parameters.Any(parameter => parameter.RecordType == "list"))
        {
            candidates.Add("System.Linq");
        }

        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', body), @namespace);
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

    /// <summary>The interpolated string literal of one deduplication key template: literal segments escaped, each placeholder replaced by its parameter formatted through <c>notification</c>.</summary>
    /// <param name="spec">The notification whose template is interpolated.</param>
    /// <returns>The interpolated string literal text.</returns>
    private static string InterpolatedKeyOf(NotificationSpec spec)
    {
        var template = spec.DeduplicationKeyTemplate;
        var built = new System.Text.StringBuilder("$\"");
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                built.Append(EscapeLiteralSegment(template[index..]));
                break;
            }

            built.Append(EscapeLiteralSegment(template[index..open]));
            var close = template.IndexOf('}', open);

            if (close < 0)
            {
                throw new InvalidOperationException(
                    $"Notification '{spec.RecordId}' deduplicationKey '{template}' has an unclosed placeholder.");
            }

            var placeholder = template[(open + 1)..close];
            var parameter = spec.Parameters.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, placeholder, StringComparison.Ordinal));

            if (parameter is null)
            {
                throw new InvalidOperationException(
                    $"Notification '{spec.RecordId}' deduplicationKey placeholder '{{{placeholder}}}' names no typed parameter.");
            }

            built.Append('{');
            built.Append(FormatExpression(parameter, $"notification.{parameter.PropertyName}"));
            built.Append('}');
            index = close + 1;
        }

        built.Append('"');
        return built.ToString();
    }

    /// <summary>Escapes one literal segment of a deduplication key template for an interpolated string: quotes and backslashes escaped, braces doubled.</summary>
    /// <param name="segment">The literal segment as written.</param>
    /// <returns>The escaped segment.</returns>
    private static string EscapeLiteralSegment(string segment) =>
        segment.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("{", "{{", StringComparison.Ordinal)
            .Replace("}", "}}", StringComparison.Ordinal);

    /// <summary>The placeholder names of a deduplication key template in order, or null when a placeholder is unclosed.</summary>
    /// <param name="template">The deduplication key template as written.</param>
    /// <returns>The placeholder names, or null when the template leaves a placeholder unclosed.</returns>
    private static List<string>? PlaceholderNamesOf(string template)
    {
        var names = new List<string>();
        var index = 0;

        while (index < template.Length)
        {
            var open = template.IndexOf('{', index);

            if (open < 0)
            {
                break;
            }

            var close = template.IndexOf('}', open);

            if (close < 0)
            {
                return null;
            }

            names.Add(template[(open + 1)..close]);
            index = close + 1;
        }

        return names;
    }

    /// <summary>
    ///     Renders the typed dispatcher of one notification as C#: an internal
    ///     sealed class injecting the configured messenger interface, building the
    ///     platform envelope from the literal template key, channels, consent rule,
    ///     locale, deduplication key, audience and template values, and sending it.
    ///     The dispatcher also carries the static template-value formatter the
    ///     notification class itself does not declare.
    /// </summary>
    /// <param name="spec">The notification being rendered.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Application, Notifications and notification folders.</param>
    /// <param name="rootNamespace">The product root namespace segment, naming the platform messaging namespace.</param>
    /// <param name="messengerInterface">The configured messenger interface type name, such as IMessenger.</param>
    /// <param name="includeSendAsync">Whether the generated class defines <c>SendAsync</c>.</param>
    /// <param name="model">The built project model used to resolve Platform type namespaces, or null to use default namespaces.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDispatcherDotnet(
        NotificationSpec spec,
        string @namespace,
        string rootNamespace,
        string messengerInterface,
        bool includeSendAsync = true,
        ProjectModel? model = null)
    {
        var typeName = TypeNameOf(spec.Name);
        var defaultMessagingNamespace = rootNamespace + ".Platform.Messaging";
        var qualified = messengerInterface.Contains('.', StringComparison.Ordinal);
        var messengerNamespace = qualified
            ? StripGlobalPrefix(messengerInterface[..messengerInterface.LastIndexOf('.')])
            : model is not null
                ? PlatformTypeLocator.ResolveNamespace(model, messengerInterface, defaultMessagingNamespace)
                : defaultMessagingNamespace;
        var envelopeNamespace = model is not null
            ? PlatformTypeLocator.ResolveNamespace(model, "NotificationEnvelope", defaultMessagingNamespace)
            : defaultMessagingNamespace;
        var body = new List<string>();
        body.AddRange(SyncNaming.XmlDocLines($"The dispatcher of {typeName}.", ""));
        body.Add(SyncNaming.ImplementsLine(spec.RecordId));
        body.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        body.Add($"internal sealed class {typeName}Dispatcher");
        body.Add("{");
        body.Add($"    private readonly {messengerInterface} _messenger;");
        body.Add("");
        body.Add("    /// <summary>Creates the dispatcher over the configured messenger.</summary>");
        body.Add($"    /// <param name=\"messenger\">The {SyncNaming.EscapeXml(messengerInterface)} that sends the envelope.</param>");
        body.Add($"    internal {typeName}Dispatcher({messengerInterface} messenger)");
        body.Add("    {");
        body.Add("        _messenger = messenger;");
        body.Add("    }");

        if (includeSendAsync)
        {
            var channels = spec.Channels.Count == 0
                ? "Array.Empty<string>()"
                : $"new[] {{ {string.Join(", ", spec.Channels.Select(channel => $"\"{SyncNaming.EscapeLiteral(channel)}\""))} }}";
            var consent = spec.ConsentRule is { Length: > 0 } rule
                ? $"\"{SyncNaming.EscapeLiteral(rule)}\""
                : "null";

            body.Add("");
            body.Add($"    /// <summary>Sends the {SyncNaming.EscapeXml(typeName)}.</summary>");
            body.Add($"    /// <param name=\"notification\">The {SyncNaming.EscapeXml(typeName)} to send.</param>");
            body.Add("    /// <param name=\"cancellationToken\">The token to cancel the send.</param>");
            body.Add("    /// <returns>The task of the send.</returns>");
            body.Add($"    internal async Task SendAsync({typeName} notification, CancellationToken cancellationToken = default)");
            body.Add("    {");
            body.Add("        ArgumentNullException.ThrowIfNull(notification);");
            body.Add("");
            var audienceExpression = string.Equals(spec.ActorTypeName, "string", StringComparison.Ordinal)
                ? "notification.Audience.ToArray()"
                : "notification.Audience.Select(audience => audience.Value.ToString()).ToArray()";

            body.Add("        var envelope = new NotificationEnvelope(");
            body.Add($"            TemplateKey: \"{SyncNaming.EscapeLiteral(spec.TemplateKey)}\",");
            body.Add($"            Channels: {channels},");
            body.Add($"            ConsentRule: {consent},");
            body.Add($"            Locale: \"{SyncNaming.EscapeLiteral(spec.Locale)}\",");
            body.Add($"            DeduplicationKey: {typeName}DeduplicationKey.Of(notification),");
            body.Add($"            Audience: {audienceExpression},");
            body.Add("            Parameters: ToTemplateValues(notification));");
            body.Add("");
            body.Add("        await _messenger.SendAsync(envelope, cancellationToken).ConfigureAwait(false);");
            body.Add("    }");
            body.Add("");
            body.Add("    /// <summary>Formats every parameter of the notification as a template value, without reflection.</summary>");
            body.Add($"    /// <param name=\"notification\">The {SyncNaming.EscapeXml(typeName)} whose parameters are formatted.</param>");
            body.Add("    /// <returns>The template values by parameter name.</returns>");

            if (spec.Parameters.Count == 0)
            {
                body.Add($"    internal static IReadOnlyDictionary<string, string> ToTemplateValues({typeName} notification) => new Dictionary<string, string>();");
            }
            else
            {
                body.Add($"    internal static IReadOnlyDictionary<string, string> ToTemplateValues({typeName} notification) =>");
                body.Add("        new Dictionary<string, string>");
                body.Add("        {");

                for (var index = 0; index < spec.Parameters.Count; index++)
                {
                    var parameter = spec.Parameters[index];
                    var comma = index + 1 < spec.Parameters.Count ? "," : "";

                    body.Add($"            [\"{SyncNaming.EscapeLiteral(parameter.Name)}\"] = {FormatExpression(parameter, $"notification.{parameter.PropertyName}")}{comma}");
                }

                body.Add("        };");
            }
        }

        body.Add("}");
        var candidates = new List<string>
        {
            "System",
            "System.Collections.Generic",
            "System.Linq",
            "System.Threading",
            "System.Threading.Tasks",
        };

        if (includeSendAsync)
        {
            candidates.Add(envelopeNamespace);

            if (spec.Parameters.Any(NeedsCulture))
            {
                candidates.Add("System.Globalization");
            }
        }

        if (messengerNamespace.Length > 0)
        {
            candidates.Add(messengerNamespace);
        }

        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', body), @namespace);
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

    /// <summary>
    ///     Renders the module-level notification registry as C#: the expected
    ///     templates of one module, each with its required parameter names and its
    ///     channels, and the template keys of the notifications that declare the
    ///     <c>sms</c> channel. The expected-template class itself renders into its
    ///     own standalone file through <see cref="RenderExpectedTemplateDotnet" />,
    ///     so this file holds the single <c>NotificationRegistry</c> type and no
    ///     nested type. The file carries a follows mark because it lists many
    ///     records at once.
    /// </summary>
    /// <param name="entries">The expected templates of one module in record order.</param>
    /// <param name="namespace">The C# namespace of the synced file, the module Notifications folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderRegistryDotnet(IReadOnlyList<RegistryEntry> entries, string @namespace)
    {
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
            "using System.Collections.Generic;",
            "",
            $"namespace {@namespace};",
            "",
            "/// <summary>The module-level registry of the notification templates the module declares.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "internal static class NotificationRegistry",
            "{",
            "    /// <summary>Gets every notification template the module expects.</summary>",
            "    internal static IReadOnlyList<NotificationExpectedTemplate> ExpectedTemplates { get; } =",
        };

        if (entries.Count == 0)
        {
            lines[^1] += " [];";
        }
        else
        {
            lines.Add("    [");

            foreach (var entry in entries)
            {
                lines.Add(
                    $"        new(\"{SyncNaming.EscapeLiteral(entry.TemplateKey)}\", {StringListLiteral(entry.RequiredParameters)}, {StringListLiteral(entry.Channels)}),");
            }

            lines.Add("    ];");
        }

        lines.Add("");
        lines.Add("    /// <summary>Gets the template keys of the notifications that declare the sms channel.</summary>");
        lines.Add("    internal static IReadOnlyList<string> SmsKindTemplateKeys { get; } =");

        var smsKeys = entries.Where(entry => entry.IsSms).Select(entry => entry.TemplateKey).ToList();

        if (smsKeys.Count == 0)
        {
            lines[^1] += " [];";
        }
        else
        {
            lines.Add("    [");

            foreach (var key in smsKeys)
            {
                lines.Add($"        \"{SyncNaming.EscapeLiteral(key)}\",");
            }

            lines.Add("    ];");
        }

        lines.Add("}");
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the standalone expected-template class of one module registry
    ///     as C#: one sealed class with an explicit constructor carrying the
    ///     template key, the required parameter names, and the channels of one
    ///     expected template, each as a documented <c>{ get; init; }</c>
    ///     property. The class renders beside
    ///     <c>NotificationRegistry.generated.cs</c> in the same module
    ///     Notifications namespace and carries internal visibility.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced file, the module Notifications folder.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderExpectedTemplateDotnet(string @namespace)
    {
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "internal",
            "NotificationExpectedTemplate",
            "One expected notification template: its template key, its required parameter names, and its channels.",
            ["/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>"],
            [
                new SyncNaming.DataClassProperty("TemplateKey", "templateKey", "string", "The declared template key."),
                new SyncNaming.DataClassProperty("RequiredParameters", "requiredParameters", "IReadOnlyList<string>", "The required parameter names."),
                new SyncNaming.DataClassProperty("Channels", "channels", "IReadOnlyList<string>", "The delivery channels."),
            ]));
        var usings = SyncNaming.TrimUsings(["System.Collections.Generic"], string.Join('\n', classLines), @namespace);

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

    /// <summary>The collection expression literal of one string list as written in a generated registry entry.</summary>
    /// <param name="values">The literal values in order.</param>
    /// <returns>The literal text, such as <c>["email", "sms"]</c>.</returns>
    private static string StringListLiteral(IReadOnlyList<string> values) =>
        values.Count == 0
            ? "[]"
            : $"[{string.Join(", ", values.Select(value => $"\"{SyncNaming.EscapeLiteral(value)}\""))}]";

    /// <summary>
    ///     Renders the structured journal assertions of one module as C#:
    ///     strongly typed assertions over captured platform envelopes by template
    ///     key, by deduplication key, and by parameter value, thrown as
    ///     <see cref="InvalidOperationException" /> on a mismatch so integration
    ///     tests assert the journal instead of scraping rendered prose.
    /// </summary>
    /// <param name="namespace">The C# namespace of the synced file, the module Notifications folder.</param>
    /// <param name="rootNamespace">The product root namespace segment, naming the platform messaging namespace.</param>
    /// <param name="model">The built project model used to resolve Platform type namespaces, or null to use default namespaces.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderJournalAssertionsDotnet(string @namespace, string rootNamespace, ProjectModel? model = null)
    {
        var defaultMessagingNamespace = rootNamespace + ".Platform.Messaging";
        var envelopeNamespace = model is not null
            ? PlatformTypeLocator.ResolveNamespace(model, "NotificationEnvelope", defaultMessagingNamespace)
            : defaultMessagingNamespace;
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            envelopeNamespace,
        };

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
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange([
            "/// <summary>Structured assertions over the notification envelopes a test captured.</summary>",
            "/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>",
            "internal static class NotificationJournalAssertions",
            "{",
            "    /// <summary>Asserts exactly one captured envelope carries the template key and the deduplication key.</summary>",
            "    /// <param name=\"sent\">The captured envelopes in send order.</param>",
            "    /// <param name=\"templateKey\">The expected template key.</param>",
            "    /// <param name=\"deduplicationKey\">The expected deduplication key.</param>",
            "    /// <exception cref=\"InvalidOperationException\">The journal holds a different count of matching envelopes.</exception>",
            "    public static void AssertSentExactlyOnce(IReadOnlyList<NotificationEnvelope> sent, string templateKey, string deduplicationKey)",
            "    {",
            "        var matches = 0;",
            "",
            "        foreach (var envelope in sent)",
            "        {",
            "            if (string.Equals(envelope.TemplateKey, templateKey, StringComparison.Ordinal)",
            "                && string.Equals(envelope.DeduplicationKey, deduplicationKey, StringComparison.Ordinal))",
            "            {",
            "                matches++;",
            "            }",
            "        }",
            "",
            "        if (matches != 1)",
            "        {",
            "            throw new InvalidOperationException($\"Expected exactly one notification with template '{templateKey}' and deduplication key '{deduplicationKey}', but found {matches}.\");",
            "        }",
            "    }",
            "",
            "    /// <summary>Asserts no captured envelope carries the template key.</summary>",
            "    /// <param name=\"sent\">The captured envelopes in send order.</param>",
            "    /// <param name=\"templateKey\">The template key that must not appear.</param>",
            "    /// <exception cref=\"InvalidOperationException\">The journal holds an envelope with the template key.</exception>",
            "    public static void AssertNotSent(IReadOnlyList<NotificationEnvelope> sent, string templateKey)",
            "    {",
            "        foreach (var envelope in sent)",
            "        {",
            "            if (string.Equals(envelope.TemplateKey, templateKey, StringComparison.Ordinal))",
            "            {",
            "                throw new InvalidOperationException($\"Expected no notification with template '{templateKey}', but found one with deduplication key '{envelope.DeduplicationKey}'.\");",
            "            }",
            "        }",
            "    }",
            "",
            "    /// <summary>Asserts the single captured envelope with the template key and deduplication key carries the expected parameter value.</summary>",
            "    /// <param name=\"sent\">The captured envelopes in send order.</param>",
            "    /// <param name=\"templateKey\">The expected template key.</param>",
            "    /// <param name=\"deduplicationKey\">The expected deduplication key.</param>",
            "    /// <param name=\"parameterKey\">The template parameter name.</param>",
            "    /// <param name=\"expectedValue\">The expected formatted parameter value.</param>",
            "    /// <exception cref=\"InvalidOperationException\">The journal holds no matching envelope, or the parameter differs.</exception>",
            "    public static void AssertParameter(IReadOnlyList<NotificationEnvelope> sent, string templateKey, string deduplicationKey, string parameterKey, string expectedValue)",
            "    {",
            "        AssertSentExactlyOnce(sent, templateKey, deduplicationKey);",
            "",
            "        foreach (var envelope in sent)",
            "        {",
            "            if (!string.Equals(envelope.TemplateKey, templateKey, StringComparison.Ordinal)",
            "                || !string.Equals(envelope.DeduplicationKey, deduplicationKey, StringComparison.Ordinal))",
            "            {",
            "                continue;",
            "            }",
            "",
            "            if (!envelope.Parameters.TryGetValue(parameterKey, out var actual))",
            "            {",
            "                throw new InvalidOperationException($\"Notification '{templateKey}' carries no parameter '{parameterKey}'.\");",
            "            }",
            "",
            "            if (!string.Equals(actual, expectedValue, StringComparison.Ordinal))",
            "            {",
            "                throw new InvalidOperationException($\"Notification '{templateKey}' parameter '{parameterKey}' is '{actual}', expected '{expectedValue}'.\");",
            "            }",
            "",
            "            return;",
            "        }",
            "    }",
            "}",
        ]);

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Strips a leading <c>global::</c> alias qualifier from a namespace prefix.</summary>
    /// <param name="namespaceName">The namespace prefix.</param>
    /// <returns>The namespace without <c>global::</c>.</returns>
    private static string StripGlobalPrefix(string namespaceName) =>
        namespaceName.StartsWith("global::", StringComparison.Ordinal)
            ? namespaceName["global::".Length..]
            : namespaceName;

    /// <summary>The zero-reflection template formatting expression of one typed parameter read through one access expression.</summary>
    /// <param name="parameter">The parameter being formatted.</param>
    /// <param name="access">The access expression reading the parameter, such as its property name or <c>notification.LoanId</c>.</param>
    /// <returns>The C# expression formatting the value as a template string.</returns>
    internal static string FormatExpression(NotificationParameter parameter, string access)
    {
        var nullable = parameter.CSharpType.EndsWith('?');
        var type = nullable ? parameter.CSharpType[..^1] : parameter.CSharpType;

        return parameter.RecordType switch
        {
            "text" or "email" or "choice" => nullable ? $"{access} ?? \"\"" : access,
            "integer" or "decimal" => nullable
                ? $"{access}?.ToString(CultureInfo.InvariantCulture) ?? \"\""
                : $"{access}.ToString(CultureInfo.InvariantCulture)",
            "boolean" => nullable
                ? $"{access} is null ? \"\" : {access}.Value ? \"true\" : \"false\""
                : $"{access} ? \"true\" : \"false\"",
            "date" => nullable
                ? $"{access}?.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture) ?? \"\""
                : $"{access}.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture)",
            "date-time" => nullable
                ? $"{access}?.ToString(\"O\", CultureInfo.InvariantCulture) ?? \"\""
                : $"{access}.ToString(\"O\", CultureInfo.InvariantCulture)",
            "duration" => nullable
                ? $"{access}?.Ticks.ToString(CultureInfo.InvariantCulture) ?? \"\""
                : $"{access}.Ticks.ToString(CultureInfo.InvariantCulture)",
            "money" => nullable
                ? $"{access} is null ? \"\" : {access}.Value.ToString()"
                : $"{access}.ToString()",
            "id" => FormatIdExpression(type, access, nullable),
            "list" => FormatListExpression(type, access, nullable),
            _ => access,
        };
    }

    /// <summary>The formatting expression of one typed identifier parameter: through its GUID value for a typed identifier, directly for a bare GUID.</summary>
    /// <param name="type">The unwrapped C# type of the parameter.</param>
    /// <param name="access">The access expression reading the parameter.</param>
    /// <param name="nullable">Whether the parameter is optional.</param>
    /// <returns>The C# formatting expression.</returns>
    private static string FormatIdExpression(string type, string access, bool nullable) =>
        type == "Guid"
            ? nullable ? $"{access}?.ToString() ?? \"\"" : $"{access}.ToString()"
            : nullable ? $"{access}?.Value.ToString() ?? \"\"" : $"{access}.Value.ToString()";

    /// <summary>The formatting expression of one list parameter: its items formatted one by one and joined with commas.</summary>
    /// <param name="type">The unwrapped C# type of the parameter, a read-only list of its item type.</param>
    /// <param name="access">The access expression reading the parameter.</param>
    /// <param name="nullable">Whether the parameter is optional.</param>
    /// <returns>The C# formatting expression.</returns>
    private static string FormatListExpression(string type, string access, bool nullable)
    {
        var itemType = ItemTypeOf(type);
        var joined = $"string.Join(\",\", {access}.Select(item => {FormatItemExpression(itemType, "item")}))";

        return nullable ? $"{access} is null ? \"\" : {joined}" : joined;
    }

    /// <summary>The formatting expression of one list item by its C# type.</summary>
    /// <param name="itemType">The C# item type text.</param>
    /// <param name="access">The access expression reading the item.</param>
    /// <returns>The C# formatting expression.</returns>
    private static string FormatItemExpression(string itemType, string access) => itemType switch
    {
        "string" => access,
        "int" or "decimal" => $"{access}.ToString(CultureInfo.InvariantCulture)",
        "bool" => $"{access} ? \"true\" : \"false\"",
        "DateOnly" => $"{access}.ToString(\"yyyy-MM-dd\", CultureInfo.InvariantCulture)",
        "DateTimeOffset" => $"{access}.ToString(\"O\", CultureInfo.InvariantCulture)",
        "TimeSpan" => $"{access}.Ticks.ToString(CultureInfo.InvariantCulture)",
        "Guid" or "Money" => $"{access}.ToString()",
        _ => itemType.EndsWith("Id", StringComparison.Ordinal) ? $"{access}.Value.ToString()" : access,
    };

    /// <summary>The item type text inside one read-only list type text, or string when the text names no item type.</summary>
    /// <param name="type">The C# type text of the list parameter.</param>
    /// <returns>The item type text.</returns>
    private static string ItemTypeOf(string type)
    {
        var open = type.IndexOf('<');
        var close = type.LastIndexOf('>');

        return open >= 0 && close > open + 1 ? type[(open + 1)..close] : "string";
    }

    /// <summary>Whether formatting one parameter reads <c>CultureInfo</c> and so needs the globalization using.</summary>
    /// <param name="parameter">The parameter being judged.</param>
    /// <returns>True when its formatting expression names <c>CultureInfo</c>; otherwise false.</returns>
    private static bool NeedsCulture(NotificationParameter parameter) => parameter.RecordType switch
    {
        "integer" or "decimal" or "date" or "date-time" or "duration" => true,
        "list" => ItemTypeOf(parameter.CSharpType.TrimEnd('?')) is "int" or "decimal" or "DateOnly" or "DateTimeOffset" or "TimeSpan",
        _ => false,
    };

    /// <summary>
    ///     Builds the specification of one notification record, reporting one error
    ///     and nothing else when the record cannot generate: no
    ///     <c>typedParameters</c>, names diverging from <c>parameters</c> or from
    ///     <c>message.parameters</c>, a deduplication placeholder naming an unknown
    ///     or optional parameter, no template key, a <c>via</c> naming no external
    ///     system, or an audience mixing actor types.
    /// </summary>
    /// <param name="record">The notification record.</param>
    /// <param name="model">The built project model holding the external system records.</param>
    /// <param name="errors">The error list receiving the refusal.</param>
    /// <param name="spec">The built specification, or null when the record refuses.</param>
    /// <param name="target">The active sync target used to resolve module folders and typed identifier placement.</param>
    /// <returns>True when the specification built; otherwise false.</returns>
    internal static bool TryBuildSpec(
        Record record,
        ProjectModel model,
        List<string> errors,
        out NotificationSpec? spec,
        SyncTarget? target = null)
    {
        spec = null;
        var message = MessageOf(record);
        var nodes = TryObjectsOf(record.Raw, TypedParametersField)
            ?? (message is { } messageElement ? TryObjectsOf(messageElement, TypedParametersField) : null);

        if (nodes is null)
        {
            errors.Add($"Notification '{record.Id}' declares no typedParameters; add typedParameters matching parameters to generate the notification.");
            return false;
        }

        var typeName = TypeNameOf(SpecNameOf(record));
        var fields = DomainEventsRenderer.FieldsOf(nodes, typeName);
        var taken = new HashSet<string>(StringComparer.Ordinal) { "Audience", "Locale" };
        var parameters = new List<NotificationParameter>();

        foreach (var (node, field) in nodes.Zip(fields))
        {
            var recordType = TextOf(node, RecordFields.Type);

            if (recordType is not ("text" or "email" or "choice" or "integer" or "decimal" or "money" or "boolean" or "date" or "date-time" or "duration" or "id" or "list"))
            {
                errors.Add($"Notification '{record.Id}' parameter '{field.Name}' has type '{recordType}', which a notification parameter cannot carry.");
                return false;
            }

            var required = !node.TryGetProperty(RecordFields.Required, out var requiredValue)
                || requiredValue.ValueKind != JsonValueKind.False;
            parameters.Add(new NotificationParameter(
                field.Name,
                recordType,
                field.CSharpType,
                field.Identifies,
                required,
                SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken),
                field.Meaning));
        }

        var names = parameters.Select(parameter => parameter.Name).ToList();
        var declared = record.Strings(RecordFields.Parameters);

        if (!names.SequenceEqual(declared))
        {
            errors.Add($"Notification '{record.Id}' typedParameters ({string.Join(", ", names)}) diverge from parameters ({string.Join(", ", declared)}).");
            return false;
        }

        if (message is { } declaredMessage
            && StringsOf(declaredMessage, RecordFields.Parameters) is { } messageParameters
            && !names.SequenceEqual(messageParameters))
        {
            errors.Add($"Notification '{record.Id}' typedParameters ({string.Join(", ", names)}) diverge from message.parameters ({string.Join(", ", messageParameters)}).");
            return false;
        }

        var templateKey = TemplateKeyOf(record, message);

        if (templateKey is null)
        {
            errors.Add($"Notification '{record.Id}' declares no message.templateKey and no kebab-case template key.");
            return false;
        }

        var via = record.Field(RecordFields.Via);

        if (via is not { Length: > 0 }
            || !model.Records.Any(candidate => candidate.Type == RecordTypes.ExternalSystem && string.Equals(candidate.Id, via, StringComparison.Ordinal)))
        {
            errors.Add(via is { Length: > 0 }
                ? $"Notification '{record.Id}' declares via '{via}', which names no external-system record."
                : $"Notification '{record.Id}' declares no via external system.");
            return false;
        }

        if (ResolveActorType(record, model, target, errors) is not { } resolvedActor)
        {
            return false;
        }

        var (actorTypeName, actorTypeNamespace) = resolvedActor;

        var deduplicationTemplate = record.Field(RecordFields.DeduplicationKey) ?? "";

        if (PlaceholderNamesOf(deduplicationTemplate) is not { } placeholders)
        {
            errors.Add($"Notification '{record.Id}' deduplicationKey '{deduplicationTemplate}' has an unclosed placeholder.");
            return false;
        }

        foreach (var placeholder in placeholders)
        {
            var parameter = parameters.FirstOrDefault(candidate =>
                string.Equals(candidate.Name, placeholder, StringComparison.Ordinal));

            if (parameter is null)
            {
                errors.Add($"Notification '{record.Id}' deduplicationKey placeholder '{{{placeholder}}}' names no typed parameter.");
                return false;
            }

            if (!parameter.Required)
            {
                errors.Add($"Notification '{record.Id}' deduplicationKey placeholder '{{{placeholder}}}' names the optional parameter '{placeholder}'.");
                return false;
            }
        }

        spec = new NotificationSpec(
            record.Id,
            SpecNameOf(record),
            record.Field(RecordFields.Summary) ?? record.Title,
            parameters,
            actorTypeName,
            record.Field(RecordFields.Locale) ?? "",
            templateKey,
            record.Strings(RecordFields.Channels),
            record.Field(RecordFields.ConsentRule),
            deduplicationTemplate,
            actorTypeNamespace);
        return true;
    }

    /// <summary>The kebab-case name segment of one notification record identifier.</summary>
    /// <param name="record">The notification record.</param>
    /// <returns>The name segment, or the record identifier when it splits to no name.</returns>
    private static string SpecNameOf(Record record) =>
        Identifiers.TrySplit(record.Id, out _, out _, out var name) && name.Length > 0 ? name : record.Id;

    /// <summary>The message object of one notification record, or null when it declares none.</summary>
    /// <param name="record">The notification record.</param>
    /// <returns>The message object, or null.</returns>
    private static JsonElement? MessageOf(Record record) =>
        record.Raw.ValueKind == JsonValueKind.Object
        && record.Raw.TryGetProperty(RecordFields.Message, out var message)
        && message.ValueKind == JsonValueKind.Object
            ? message
            : null;

    /// <summary>The template key of one notification record: its message template key when declared, else its kebab-case template key.</summary>
    /// <param name="record">The notification record.</param>
    /// <param name="message">The message object of the record, or null.</param>
    /// <returns>The template key, or null when neither form exists.</returns>
    private static string? TemplateKeyOf(Record record, JsonElement? message)
    {
        if (message is { } element
            && element.TryGetProperty(RecordFields.TemplateKey, out var templateKey)
            && templateKey.ValueKind == JsonValueKind.String
            && templateKey.GetString() is { Length: > 0 } declared)
        {
            return declared;
        }

        var template = record.Field(RecordFields.Template);

        return template is { Length: > 0 } && IsKebabCase(template) ? template : null;
    }

    /// <summary>Whether one template key is kebab-case: lowercase words joined by single hyphens.</summary>
    /// <param name="key">The template key as written.</param>
    /// <returns>True when the key is kebab-case; otherwise false.</returns>
    private static bool IsKebabCase(string key)
    {
        if (key.Length == 0 || key.StartsWith('-') || key.EndsWith('-'))
        {
            return false;
        }

        var previousHyphen = false;

        foreach (var character in key)
        {
            if (character == '-')
            {
                if (previousHyphen)
                {
                    return false;
                }

                previousHyphen = true;
            }
            else if (character is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                previousHyphen = false;
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Resolves the audience actor type and namespace for one notification: validates
    ///     a single actor audience, searches declared C# typed IDs (and configured
    ///     <c>typed-ids</c> aggregates) in Kernel, the owning module, and referenced
    ///     <c>.Contracts</c> projects, and falls back to <c>string</c> when no accessible
    ///     typed ID exists.
    /// </summary>
    /// <param name="record">The notification record.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active sync target, or null when built directly.</param>
    /// <param name="errors">The error list receiving audience validation refusals.</param>
    /// <returns>The resolved C# type name and optional namespace, or null when the audience refuses.</returns>
    private static (string TypeName, string? Namespace)? ResolveActorType(
        Record record,
        ProjectModel model,
        SyncTarget? target,
        List<string> errors)
    {
        var audience = record.Ids(RecordFields.Audience);

        if (audience.Count == 0)
        {
            errors.Add($"Notification '{record.Id}' declares no audience actor.");
            return null;
        }

        string? actorName = null;

        foreach (var entry in audience)
        {
            if (!entry.StartsWith("actor/", StringComparison.Ordinal) || entry.Length <= "actor/".Length)
            {
                errors.Add($"Notification '{record.Id}' audience entry '{entry}' names no actor; the audience mixes incompatible actor types.");
                return null;
            }

            var name = entry["actor/".Length..];

            if (actorName is null)
            {
                actorName = name;
            }
            else if (!string.Equals(actorName, name, StringComparison.Ordinal))
            {
                errors.Add($"Notification '{record.Id}' audience mixes incompatible actor types '{actorName}' and '{name}'.");
                return null;
            }
        }

        var candidateType = SyncNaming.ModulePascal(actorName!) + "Id";
        var effectiveTarget = target ?? model.Config.Sync.FirstOrDefault(item => item.Kind == "notifications" && item.Stack == "dotnet");
        Identifiers.TrySplit(record.Id, out _, out var home, out var recordName);
        var module = record.Module ?? home ?? recordName;
        var modulePascal = SyncNaming.ModulePascal(module);
        var rootNamespace = effectiveTarget is { Namespace.Length: > 0 }
            ? effectiveTarget.Namespace.Split('.')[0]
            : "";
        var moduleFolder = effectiveTarget is not null && module.Length > 0
            ? SyncPlan.ResolveDotnetFolder(model.Config.Root, effectiveTarget, module)
            : "";
        var moduleRefs = moduleFolder.Length > 0 ? SyncPlan.ReferencedProjectsOf(moduleFolder) : null;
        var candidates = CollectTypedIdCandidates(model, effectiveTarget, candidateType);

        var bestTier = int.MaxValue;
        string? bestNamespace = null;

        foreach (var (ns, fileOrProject) in candidates)
        {
            var tier = AccessibilityTierOf(model.Config, ns, fileOrProject, rootNamespace, modulePascal, moduleFolder, moduleRefs);

            if (tier < bestTier || (tier == bestTier && string.CompareOrdinal(ns, bestNamespace) < 0))
            {
                bestTier = tier;
                bestNamespace = ns;
            }
        }

        return bestNamespace is not null
            ? (candidateType, bestNamespace)
            : ("string", null);
    }

    /// <summary>Collects all declared <c>{Actor}Id</c> type namespaces from <see cref="ProjectModel.SourceTrees" /> and C# source files under the consumer root through the model's notification type index, and configured <c>typed-ids</c> aggregates.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The active or fallback sync target.</param>
    /// <param name="typeName">The candidate typed identifier name, such as <c>OrganizerId</c>.</param>
    /// <returns>Pairs of declared namespace and source file or project folder path.</returns>
    private static List<(string Namespace, string FileOrFolder)> CollectTypedIdCandidates(
        ProjectModel model,
        SyncTarget? target,
        string typeName)
    {
        var results = new List<(string Namespace, string FileOrFolder)>();

        if (GetTypeIndex(model).TypesByName.TryGetValue(typeName, out var declared))
        {
            results.AddRange(declared);
        }

        var typedIdsTarget = model.Config.Sync.FirstOrDefault(item => item.Kind == "typed-ids" && item.Stack == "dotnet");

        if (typedIdsTarget is not null)
        {
            var effective = target ?? typedIdsTarget;
            var placement = SyncPlan.TypedIdsPlacementOf(model, effective);

            foreach (var aggregate in model.Records
                .Where(candidate => candidate.Type == RecordTypes.Aggregate && !candidate.Derived && candidate.Module is not null)
                .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
            {
                if (!Identifiers.TrySplit(aggregate.Id, out _, out _, out var aggName) || aggName.Length == 0)
                {
                    continue;
                }

                if (!string.Equals(SyncNaming.ModulePascal(aggName) + "Id", typeName, StringComparison.Ordinal))
                {
                    continue;
                }

                var aggModule = aggregate.Module!;
                var ns = SyncPlan.TypedIdNamespaceOf(model, effective, aggModule, aggName);
                var aggFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, effective, aggModule);
                var targetFolder = placement == "contracts"
                    ? SyncPlan.ResolveContractsFolder(aggFolder)
                    : Path.Combine(aggFolder, "Domain");
                results.Add((ns, targetFolder));
            }
        }

        return results;
    }

    /// <summary>Ranks a typed-ID candidate's accessibility for a notification module: 0 for Kernel, 1 for same module, 2 for accessible Contracts, and <see cref="int.MaxValue" /> when inaccessible.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="namespace">The declared namespace of the candidate typed identifier.</param>
    /// <param name="fileOrFolder">The source file or target folder path of the candidate.</param>
    /// <param name="rootNamespace">The product root namespace segment.</param>
    /// <param name="modulePascal">The PascalCase name of the notification's owning module.</param>
    /// <param name="moduleFolder">The resolved directory of the notification's owning module.</param>
    /// <param name="moduleRefs">The resolved project references of the owning module, or null when no <c>.csproj</c> exists.</param>
    /// <returns>The accessibility tier (0, 1, or 2), or <see cref="int.MaxValue" /> when inaccessible.</returns>
    private static int AccessibilityTierOf(
        ConsumerConfig config,
        string @namespace,
        string fileOrFolder,
        string rootNamespace,
        string modulePascal,
        string moduleFolder,
        (HashSet<string> Directories, HashSet<string> ProjectNames)? moduleRefs)
    {
        if (HasNamespaceSegment(@namespace, "Kernel")
            || (config.KernelRoot.Length > 0 && IsUnderDirectory(config.KernelRoot, fileOrFolder))
            || HasFolderNamed(fileOrFolder, "Kernel", ".Kernel"))
        {
            return 0;
        }

        if (modulePascal.Length > 0
            && (HasNamespaceSegment(@namespace, modulePascal)
                || (moduleFolder.Length > 0
                    && (IsUnderDirectory(moduleFolder, fileOrFolder)
                        || IsUnderDirectory(SyncPlan.ResolveContractsFolder(moduleFolder), fileOrFolder)))))
        {
            if (rootNamespace.Length == 0 || @namespace.StartsWith(rootNamespace + ".", StringComparison.Ordinal) || HasNamespaceSegment(@namespace, modulePascal))
            {
                return 1;
            }
        }

        if (HasNamespaceSegment(@namespace, "Contracts") || HasFolderNamed(fileOrFolder, "Contracts", ".Contracts"))
        {
            if (moduleRefs is null)
            {
                return 2;
            }

            if (IsReferencedByModule(fileOrFolder, @namespace, moduleRefs.Value))
            {
                return 2;
            }
        }

        return int.MaxValue;
    }

    /// <summary>Whether a candidate file or folder belongs to a project referenced by the module's <c>.csproj</c>.</summary>
    /// <param name="fileOrFolder">The candidate source file or project directory path.</param>
    /// <param name="namespace">The declared namespace of the candidate typed identifier.</param>
    /// <param name="moduleRefs">The resolved project references of the owning module.</param>
    /// <returns>True when the candidate belongs to a referenced project; otherwise false.</returns>
    private static bool IsReferencedByModule(
        string fileOrFolder,
        string @namespace,
        (HashSet<string> Directories, HashSet<string> ProjectNames) moduleRefs)
    {
        if (Path.IsPathFullyQualified(fileOrFolder))
        {
            var normalized = Path.GetFullPath(fileOrFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            foreach (var dir in moduleRefs.Directories)
            {
                if (string.Equals(normalized, dir, StringComparison.OrdinalIgnoreCase)
                    || normalized.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        var segments = @namespace.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var contractsIndex = Array.FindIndex(segments, segment => string.Equals(segment, "Contracts", StringComparison.Ordinal));

        if (contractsIndex >= 1)
        {
            var prefix = string.Join('.', segments[..(contractsIndex + 1)]);

            if (moduleRefs.ProjectNames.Contains(prefix))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Gets or builds the notification type index of one model, rebuilding it when the model's source-tree set, its count, or its root changes.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The notification type index of the model.</returns>
    private static NotificationTypeIndex GetTypeIndex(ProjectModel model)
    {
        if (model.SourceTrees.Count == 0)
        {
            return BuildTypeIndex(model);
        }

        var index = TypeIndexByModel.GetOrCreateValue(model);
        var sourceTrees = model.SourceTrees;
        var root = model.Config.Root;

        if (!ReferenceEquals(index.SourceTrees, sourceTrees)
            || index.SourceCount != sourceTrees.Count
            || !string.Equals(index.Root, root, StringComparison.Ordinal))
        {
            lock (index.Gate)
            {
                if (!ReferenceEquals(index.SourceTrees, sourceTrees)
                    || index.SourceCount != sourceTrees.Count
                    || !string.Equals(index.Root, root, StringComparison.Ordinal))
                {
                    var built = BuildTypeIndex(model);
                    index.SourceTrees = built.SourceTrees;
                    index.SourceCount = built.SourceCount;
                    index.Root = built.Root;
                    index.TypesByName = built.TypesByName;
                    index.PlatformInterfaces = built.PlatformInterfaces;
                }
            }
        }

        return index;
    }

    /// <summary>Builds the notification type index of one model in one scan: source trees in ordinal key order, then disk files in walk order.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The built notification type index.</returns>
    private static NotificationTypeIndex BuildTypeIndex(ProjectModel model)
    {
        var typesByName = new Dictionary<string, List<(string Namespace, string FileOrFolder)>>(StringComparer.Ordinal);
        var platformInterfaces = new HashSet<string>(StringComparer.Ordinal);
        var checkedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var normalized = Path.IsPathFullyQualified(file)
                ? Path.GetFullPath(file)
                : file.Replace('/', Path.DirectorySeparatorChar);
            checkedFiles.Add(normalized);

            if (IsPlatformPath(file))
            {
                CollectInterfaceNames(tree, platformInterfaces);
            }

            if (!IsIgnoredSourcePath(model.Config, file))
            {
                AddDeclaredTypes(tree, normalized, typesByName);
            }
        }

        if (model.Config.Root.Length > 0 && Directory.Exists(model.Config.Root))
        {
            foreach (var file in SourceTree.Files(model.Config.Root, ".cs"))
            {
                var full = Path.GetFullPath(file);
                var isPlatform = IsPlatformPath(file);
                var isChecked = checkedFiles.Contains(full);
                var isIgnored = IsIgnoredSourcePath(model.Config, full);

                if (!isPlatform && (isChecked || isIgnored))
                {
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

                var tree = CSharpSyntaxTree.ParseText(text);

                if (isPlatform)
                {
                    CollectInterfaceNames(tree, platformInterfaces);
                }

                if (!isChecked && !isIgnored)
                {
                    AddDeclaredTypes(tree, full, typesByName);
                }
            }
        }

        return new NotificationTypeIndex
        {
            SourceTrees = model.SourceTrees,
            SourceCount = model.SourceTrees.Count,
            Root = model.Config.Root,
            TypesByName = typesByName,
            PlatformInterfaces = platformInterfaces,
        };
    }

    /// <summary>Adds the declared type namespaces of one tree to the index: the first namespaced declaration of each type name in the file, in declaration order.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <param name="filePath">The declaring file path recorded with each namespace.</param>
    /// <param name="typesByName">The index receiving the declarations, by simple type name.</param>
    private static void AddDeclaredTypes(
        SyntaxTree tree,
        string filePath,
        Dictionary<string, List<(string Namespace, string FileOrFolder)>> typesByName)
    {
        var addedInFile = new HashSet<string>(StringComparer.Ordinal);

        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (declaration.Parent is TypeDeclarationSyntax
                || DeclaredNamespaceOf(declaration) is not { } declaredNamespace)
            {
                continue;
            }

            var name = declaration.Identifier.ValueText;

            if (!addedInFile.Add(name))
            {
                continue;
            }

            if (!typesByName.TryGetValue(name, out var declarations))
            {
                declarations = [];
                typesByName.Add(name, declarations);
            }

            declarations.Add((declaredNamespace, filePath));
        }
    }

    /// <summary>Gets the declared namespace of a top-level type declaration, or null when no namespace declares it.</summary>
    /// <param name="declaration">The type declaration to inspect.</param>
    /// <returns>The declared namespace, or null when the declaration stands in no namespace.</returns>
    private static string? DeclaredNamespaceOf(TypeDeclarationSyntax declaration)
    {
        var parts = declaration.Ancestors()
            .OfType<BaseNamespaceDeclarationSyntax>()
            .Select(space => space.Name.ToString())
            .Reverse()
            .Where(name => name.Length > 0)
            .ToList();

        return parts.Count > 0 ? string.Join('.', parts) : null;
    }

    /// <summary>Adds every interface name one tree declares to a platform interface set.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <param name="interfaceNames">The set receiving the declared interface names.</param>
    private static void CollectInterfaceNames(SyntaxTree tree, HashSet<string> interfaceNames)
    {
        foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<InterfaceDeclarationSyntax>())
        {
            interfaceNames.Add(declaration.Identifier.ValueText);
        }
    }

    /// <summary>Whether a source file path lies in build outputs, hidden metadata, or test roots that cannot supply production types.</summary>
    /// <param name="config">The consumer configuration.</param>
    /// <param name="file">The candidate source file path.</param>
    /// <returns>True when the path should be excluded from production type scanning; otherwise false.</returns>
    private static bool IsIgnoredSourcePath(ConsumerConfig config, string file)
    {
        if (Path.IsPathFullyQualified(file))
        {
            foreach (var testRoot in config.TestRoots)
            {
                if (testRoot.Length > 0 && IsUnderDirectory(testRoot, file))
                {
                    return true;
                }
            }
        }

        var relative = config.Root.Length > 0 && Path.IsPathFullyQualified(file)
            ? Path.GetRelativePath(config.Root, file)
            : file;

        return relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "node_modules", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, ".git", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, ".litespec", StringComparison.OrdinalIgnoreCase)
                || string.Equals(segment, "tests", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a dotted namespace contains an exact segment.</summary>
    /// <param name="namespace">The dotted namespace to inspect.</param>
    /// <param name="segment">The exact segment name to match.</param>
    /// <returns>True when any segment matches; otherwise false.</returns>
    private static bool HasNamespaceSegment(string @namespace, string segment) =>
        @namespace.Split('.', StringSplitOptions.RemoveEmptyEntries)
            .Any(part => string.Equals(part, segment, StringComparison.Ordinal));

    /// <summary>Whether a file path contains a folder segment equal to <paramref name="exact" /> or ending with <paramref name="suffix" />.</summary>
    /// <param name="fileOrFolder">The path to inspect.</param>
    /// <param name="exact">The exact folder segment to match.</param>
    /// <param name="suffix">The folder suffix to match.</param>
    /// <returns>True when any path segment matches; otherwise false.</returns>
    private static bool HasFolderNamed(string fileOrFolder, string exact, string suffix) =>
        fileOrFolder.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, exact, StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether <paramref name="candidate" /> equals or sits inside <paramref name="directory" />.</summary>
    /// <param name="directory">The parent directory path.</param>
    /// <param name="candidate">The candidate file or directory path.</param>
    /// <returns>True when <paramref name="candidate" /> is equal to or under <paramref name="directory" />; otherwise false.</returns>
    private static bool IsUnderDirectory(string directory, string candidate)
    {
        if (!Path.IsPathFullyQualified(candidate))
        {
            return false;
        }

        var normalizedDir = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedCandidate = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return string.Equals(normalizedCandidate, normalizedDir, StringComparison.OrdinalIgnoreCase)
            || normalizedCandidate.StartsWith(normalizedDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a hand-written non-generated type of one name stands in a folder, so generation of that sealed type is suppressed.</summary>
    /// <param name="folder">The folder scanned for hand-written companions.</param>
    /// <param name="typeName">The type name under consideration.</param>
    /// <returns>True when a hand-written type of that name exists.</returns>
    internal static bool HasNonPartialType(string folder, string typeName) =>
        NonPartialNamesakePathOf(folder, typeName) is not null;

    /// <summary>The hand-written file declaring a non-partial type of one name in a folder, so generation of that sealed type is suppressed.</summary>
    /// <param name="folder">The folder scanned for hand-written companions.</param>
    /// <param name="typeName">The type name under consideration.</param>
    /// <returns>The namesake file path, or null when no non-partial hand-written type of that name stands there.</returns>
    internal static string? NonPartialNamesakePathOf(string folder, string typeName)
    {
        foreach (var file in HandWrittenFilesOf(folder))
        {
            foreach (var declaration in TypeDeclarationsOf(file))
            {
                if (string.Equals(declaration.Identifier.ValueText, typeName, StringComparison.Ordinal)
                    && !declaration.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                {
                    return file;
                }
            }
        }

        return null;
    }

    /// <summary>The hand-written file suppressing one generated type in a folder, when one stands: a non-partial declaration, or a partial declaration carrying a generated member. A partial declaration without a generated member does not suppress the sealed generated type.</summary>
    /// <param name="folder">The folder scanned for hand-written companions.</param>
    /// <param name="typeName">The generated type name under consideration.</param>
    /// <param name="generatedMembers">The member names the generated type declares.</param>
    /// <returns>The suppressor file and trigger, or null when generation proceeds.</returns>
    internal static (string File, string Trigger)? SuppressorOf(string folder, string typeName, IReadOnlyList<string> generatedMembers)
    {
        var memberSet = new HashSet<string>(generatedMembers, StringComparer.Ordinal);

        foreach (var file in HandWrittenFilesOf(folder))
        {
            foreach (var type in TypeDeclarationsOf(file))
            {
                if (!string.Equals(type.Identifier.ValueText, typeName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                {
                    return (file, "non-partial-type");
                }

                if (type.Members.Any(member => MemberNameOf(member) is { } memberName && memberSet.Contains(memberName)))
                {
                    return (file, "method-decl");
                }
            }
        }

        return null;
    }

    /// <summary>The declared name of one type member, when it carries one.</summary>
    /// <param name="member">The member syntax node.</param>
    /// <returns>The member name, or null.</returns>
    private static string? MemberNameOf(MemberDeclarationSyntax member) => member switch
    {
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        PropertyDeclarationSyntax property => property.Identifier.ValueText,
        EventDeclarationSyntax eventDeclaration => eventDeclaration.Identifier.ValueText,
        FieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText,
        _ => null,
    };

    /// <summary>Whether any hand-written partial companion file in a folder defines one method on one partial type.</summary>
    /// <param name="folder">The folder scanned for hand-written companions.</param>
    /// <param name="typeName">The partial type name under consideration.</param>
    /// <param name="methodName">The method name under consideration.</param>
    /// <returns>True when a hand-written partial companion defines the method.</returns>
    internal static bool CompanionDefinesMethod(string folder, string typeName, string methodName)
    {
        foreach (var file in HandWrittenFilesOf(folder))
        {
            foreach (var type in TypeDeclarationsOf(file))
            {
                if (!string.Equals(type.Identifier.ValueText, typeName, StringComparison.Ordinal)
                    || !type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)))
                {
                    continue;
                }

                if (type.Members.OfType<MethodDeclarationSyntax>()
                    .Any(method => string.Equals(method.Identifier.ValueText, methodName, StringComparison.Ordinal)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The hand-written C# files of one folder in path order, without generated files.</summary>
    /// <param name="folder">The folder to scan.</param>
    /// <returns>The hand-written file paths; empty when the folder does not exist.</returns>
    private static List<string> HandWrittenFilesOf(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        try
        {
            return Directory.GetFiles(folder, "*.cs")
                .Where(file => !Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                .Where(file => !SyncPlan.IsDeletedPath(file))
                .OrderBy(file => file, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The top-level type declarations of one C# file, read through Roslyn.</summary>
    /// <param name="file">The file to parse.</param>
    /// <returns>The type declarations; empty when the file cannot be read.</returns>
    private static List<TypeDeclarationSyntax> TypeDeclarationsOf(string file)
    {
        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        return CSharpSyntaxTree.ParseText(text).GetRoot()
            .DescendantNodes().OfType<TypeDeclarationSyntax>()
            .Where(declaration => declaration.Parent is not TypeDeclarationSyntax)
            .ToList();
    }

    /// <summary>Whether the messenger interface is declared in the consumer platform code: in a platform source tree of the model, or in a platform file under the consumer root.</summary>
    /// <param name="model">The built project model holding the source trees.</param>
    /// <param name="typeName">The messenger interface type name without any namespace.</param>
    /// <returns>True when a platform interface of that name exists; otherwise false.</returns>
    internal static bool MessengerPresent(ProjectModel model, string typeName) =>
        GetTypeIndex(model).PlatformInterfaces.Contains(typeName);

    /// <summary>Whether one file path sits under a platform project folder.</summary>
    /// <param name="file">The file path to judge.</param>
    /// <returns>True when a folder segment is the platform folder or ends with it; otherwise false.</returns>
    private static bool IsPlatformPath(string file) =>
        file.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => string.Equals(segment, "Platform", StringComparison.OrdinalIgnoreCase)
                || segment.EndsWith(".Platform", StringComparison.OrdinalIgnoreCase));

    /// <summary>The object entries of one array member of a JSON object, or null when the member is absent or not an array.</summary>
    /// <param name="element">The JSON object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>Each object entry of the array, in order, or null when the member is absent or not an array.</returns>
    private static List<JsonElement>? TryObjectsOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object).ToList()
            : null;

    /// <summary>The string entries of one array member of a JSON object, or null when the member is absent or not an array.</summary>
    /// <param name="element">The JSON object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string entries in order, or null.</returns>
    private static List<string>? StringsOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
                .Where(entry => entry.ValueKind == JsonValueKind.String)
                .Select(entry => entry.GetString()!).ToList()
            : null;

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
}

/// <summary>The notification part of the sync plan: collects the generated notification, deduplication key, dispatcher, registry and journal assertion files.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Records one suppressed audit entry for a notification file a hand-written file replaces.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="recordId">The notification record identifier, or an empty string for a module-level file.</param>
    /// <param name="targetPath">The absolute generated file path.</param>
    /// <param name="suppressorPath">The absolute hand-written suppressor path.</param>
    /// <param name="trigger">The suppression trigger identifier.</param>
    /// <param name="reason">The suppression reason.</param>
    static void RecordSuppressedNotificationAudit(ProjectModel model, string kind, string module, string recordId, string targetPath, string suppressorPath, string trigger, string reason) =>
        RecordAudit(new SyncAuditEntry(
            kind,
            module,
            recordId,
            Path.GetRelativePath(model.Config.Root, targetPath).Replace('\\', '/'),
            "suppressed",
            Path.GetRelativePath(model.Config.Root, suppressorPath).Replace('\\', '/'),
            trigger,
            reason));

    /// <summary>
    ///     Collects generated typed notification files when linked: the notification
    ///     class, its deduplication key builder and its dispatcher per notification
    ///     record, the module registry of expected templates with its standalone
    ///     expected-template class file, and the journal
    ///     assertions when a port stub path is configured. A notification whose
    ///     record refuses reports one error and emits nothing; a hand-written
    ///     notification suppresses its three files and records one suppressed
    ///     audit entry per suppressed file; a missing
    ///     messenger interface still emits the class and the key builder while
    ///     reporting one error for the suppressed dispatchers.
    /// </summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectNotifications(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors)
    {
        const string messenger = "IMessenger";
        var messengerType = messenger.Contains('.', StringComparison.Ordinal)
            ? messenger[(messenger.LastIndexOf('.') + 1)..]
            : messenger;
        var messengerPresent = NotificationsRenderer.MessengerPresent(model, messengerType);
        var messengerErrorReported = false;
        var journalConfigured = true;
        var entriesByModule = new SortedDictionary<string, List<NotificationsRenderer.RegistryEntry>>(StringComparer.Ordinal);

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Notification && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;

            if (!MatchesModuleFilter(module))
            {
                continue;
            }
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var pascal = SyncNaming.ModulePascal(name);
            var typeName = NotificationsRenderer.TypeNameOf(name);

            if (!NotificationsRenderer.TryBuildSpec(record, model, errors, out var spec, target) || spec is null)
            {
                continue;
            }

            var entry = new NotificationsRenderer.RegistryEntry(
                spec.TemplateKey,
                spec.Parameters.Where(parameter => parameter.Required).Select(parameter => parameter.Name).ToList(),
                spec.Channels,
                spec.Channels.Contains("sms", StringComparer.Ordinal));

            if (!entriesByModule.TryGetValue(module, out var entries))
            {
                entries = [];
                entriesByModule.Add(module, entries);
            }

            entries.Add(entry);

            var folder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Application",
                "Notifications",
                pascal);
            var notificationNamespace = moduleNamespace + ".Application.Notifications." + pascal;

            var notificationPath = Path.Combine(folder, $"{typeName}.generated.cs");

            if (NotificationsRenderer.SuppressorOf(folder, typeName, []) is { } notificationSuppressor
                && !CurrentOptions.BypassSuppression)
            {
                RecordSuppressedNotificationAudit(model, target.Kind, module, record.Id, notificationPath, notificationSuppressor.File, notificationSuppressor.Trigger, $"Hand-written {typeName} suppresses the generated notification.");
                continue;
            }

            files.Add(new SyncedFile(
                notificationPath,
                NotificationsRenderer.RenderNotificationDotnet(spec, notificationNamespace, model, target)));

            var keyPath = Path.Combine(folder, $"{typeName}DeduplicationKey.generated.cs");

            if (NotificationsRenderer.SuppressorOf(folder, typeName + "DeduplicationKey", ["Of"]) is { } keySuppressor
                && !CurrentOptions.BypassSuppression)
            {
                RecordSuppressedNotificationAudit(model, target.Kind, module, record.Id, keyPath, keySuppressor.File, keySuppressor.Trigger, $"Hand-written {typeName}DeduplicationKey suppresses the generated deduplication key builder.");
            }
            else
            {
                files.Add(new SyncedFile(
                    keyPath,
                    NotificationsRenderer.RenderDeduplicationKeyDotnet(spec, notificationNamespace)));
            }

            if (!messengerPresent)
            {
                if (!messengerErrorReported)
                {
                    errors.Add($"Sync target 'notifications' messengerInterface '{messengerType}' is absent from the Platform code model; notification dispatchers were not emitted.");
                    messengerErrorReported = true;
                }

                continue;
            }

            var dispatcherPath = Path.Combine(folder, $"{typeName}Dispatcher.generated.cs");

            if (NotificationsRenderer.SuppressorOf(folder, typeName + "Dispatcher", ["SendAsync"]) is { } dispatcherSuppressor
                && !CurrentOptions.BypassSuppression)
            {
                RecordSuppressedNotificationAudit(model, target.Kind, module, record.Id, dispatcherPath, dispatcherSuppressor.File, dispatcherSuppressor.Trigger, $"Hand-written {typeName}Dispatcher suppresses the generated dispatcher.");
                continue;
            }

            files.Add(new SyncedFile(
                dispatcherPath,
                NotificationsRenderer.RenderDispatcherDotnet(
                    spec,
                    notificationNamespace,
                    moduleNamespace.Split('.')[0],
                    messenger,
                    includeSendAsync: true,
                    model)));
        }

        foreach (var (module, entries) in entriesByModule)
        {
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var notificationsFolder = Path.Combine(
                ResolveDotnetFolder(model.Config.Root, target, module),
                "Application",
                "Notifications");
            var notificationsNamespace = moduleNamespace + ".Application.Notifications";

            files.Add(new SyncedFile(
                Path.Combine(notificationsFolder, "NotificationRegistry.generated.cs"),
                NotificationsRenderer.RenderRegistryDotnet(entries, notificationsNamespace)));

            var expectedTemplatePath = Path.Combine(notificationsFolder, "NotificationExpectedTemplate.generated.cs");

            if (NotificationsRenderer.SuppressorOf(notificationsFolder, "NotificationExpectedTemplate", []) is { } expectedSuppressor
                && !CurrentOptions.BypassSuppression)
            {
                RecordSuppressedNotificationAudit(model, target.Kind, module, "", expectedTemplatePath, expectedSuppressor.File, expectedSuppressor.Trigger, "Hand-written NotificationExpectedTemplate suppresses the generated expected-template file.");
            }
            else
            {
                files.Add(new SyncedFile(
                    expectedTemplatePath,
                    NotificationsRenderer.RenderExpectedTemplateDotnet(notificationsNamespace)));
            }

            if (journalConfigured)
            {
                files.Add(new SyncedFile(
                    Path.Combine(notificationsFolder, "NotificationJournalAssertions.generated.cs"),
                    NotificationsRenderer.RenderJournalAssertionsDotnet(
                        notificationsNamespace,
                        moduleNamespace.Split('.')[0],
                        model)));
            }
        }
    }
}
#pragma warning restore SA1402
