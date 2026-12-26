using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the typed port, wire models, resilient HTTP client registration, adapter
///     shell, and fault-injecting port stub of every module-owned external system the
///     records declare: one singular port interface
///     <c>I{Capability}{Role}.generated.cs</c> per system in the module Ports folder,
///     with one typed send method per typed send operation, its request and response
///     records in Models, the adapter options, adapter exception, HTTP client
///     registration, and adapter in the module Infrastructure folder of the same port
///     name, its wire records in Models there, and the generated port stub in the
///     <c>Support/Ports/</c> folder of the module unit-test project. Every generated
///     type is sealed and non-partial. A system whose record states
///     <c>transport: custom</c> renders only the port, its request and response or
///     outcome models, the adapter options, and an independent port stub in
///     Support/Ports, with no wire models, adapter, registration, or adapter exception: the
///     consumer hand-writes the bespoke adapter against the port. An operation whose
///     record states <c>returns: outcomes</c> renders a discriminated outcome union
///     hierarchy the port returns instead of a flat response record. Nested
///     field records and outcome cases render as standalone top-level files in
///     the same Models folder, one primary type per file, so no generated file
///     holds a nested type. A hand-written
///     port interface or, for an HTTP JSON system, a hand-written implementation of
///     the port suppresses the whole system silently, and a hand-written adapter of the
///     generated adapter name suppresses the generated adapter file.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class ExternalSystemsRenderer
{
    /// <summary>One typed send operation of an external system: its name as written, its timeout as written and in exact ticks, its unknown-outcome handling, and its port and wire request and response fields.</summary>
    /// <param name="Name">The operation name as the record writes it, such as charge.</param>
    /// <param name="Direction">The operation direction as the record writes it: send or receive.</param>
    /// <param name="Timeout">The operation timeout as the record writes it, such as PT30S.</param>
    /// <param name="OnUnknown">How an unknown outcome is handled: dedupe-key, reconcile, or retry-safe.</param>
    /// <param name="RequestFields">The typed port request fields of the operation, in record order.</param>
    /// <param name="ResponseFields">The typed port response fields of the operation, in record order, or null when the operation declares no typed response and returns Task.</param>
    /// <param name="WireRequestFields">The typed wire request fields of the operation, in record order.</param>
    /// <param name="WireResponseFields">The typed wire response fields of the operation, in record order, or null when the operation declares no typed response.</param>
    /// <param name="TimeoutTicks">The exact length of the operation timeout in TimeSpan ticks, or 0 when no exact length renders.</param>
    /// <param name="Outcomes">The discriminated outcome cases of the operation when the record states <c>returns: outcomes</c>, or null when the operation returns a flat typed response or plain Task.</param>
    /// <param name="ScalarArguments">Whether the port method takes each scalar request field as its own argument instead of one request record.</param>
    /// <param name="Placement">Where the request fields are placed on the wire HTTP request: body, query, path, or header; body when the record states none.</param>
    /// <param name="Envelope">The JSON response wrapper property name the adapter unwraps before deserialization, or an empty string when the record states none.</param>
    /// <param name="OnStatus">The explicit HTTP status code mappings of the operation, in record order, or null when the record states none.</param>
    public sealed record ExternalOperation(
        string Name,
        string Direction,
        string Timeout,
        string OnUnknown,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> RequestFields,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? ResponseFields,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> WireRequestFields,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? WireResponseFields,
        long TimeoutTicks = 0,
        IReadOnlyList<OutcomeCase>? Outcomes = null,
        bool ScalarArguments = false,
        string Placement = "body",
        string Envelope = "",
        IReadOnlyList<ExternalStatusMapping>? OnStatus = null)
    {
        /// <summary>Gets the PascalCase form of the operation name, such as Charge for charge.</summary>
        public string Pascal => SyncNaming.ModulePascal(Name);

        /// <summary>Gets the port method name of the operation, such as ChargeAsync for charge.</summary>
        public string MethodName => Pascal + "Async";

        /// <summary>Gets the camelCase form of the operation name, such as charge.</summary>
        public string Camel => SyncNaming.Camel(Name);

        /// <summary>Gets a value indicating whether the operation declares a typed response the port returns.</summary>
        public bool HasResponse => ResponseFields is not null || Outcomes is not null;

        /// <summary>The port return type name of the operation under one external system: the outcome union base for an outcomes operation, the flat response record otherwise.</summary>
        /// <param name="systemPascal">The external-system name in PascalCase, such as TextGateway.</param>
        /// <returns>The return type name, such as TextGatewayChargeOutcome or TextGatewayChargeResponse.</returns>
        public string ResponseTypeOf(string systemPascal) =>
            Outcomes is not null
                ? systemPascal + Pascal + "Outcome"
                : systemPascal + Pascal + "Response";
    }

    /// <summary>One discriminated outcome case an operation returns: its name as written and its typed fields in record order.</summary>
    /// <param name="Name">The outcome case name as the record writes it, such as succeeded.</param>
    /// <param name="Fields">The typed fields the case carries, in record order; empty for a case with no data.</param>
    public sealed record OutcomeCase(
        string Name,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields)
    {
        /// <summary>Gets the PascalCase form of the case name, such as Succeeded for succeeded.</summary>
        public string Pascal => SyncNaming.ModulePascal(Name);
    }

    /// <summary>One explicit HTTP status mapping of an operation: the status code answered and the action the adapter takes for it, such as return-null or a refusal/&lt;refusal&gt; token.</summary>
    /// <param name="StatusCode">The HTTP status code the mapping answers, such as 404.</param>
    /// <param name="Action">The declared outcome name, return-null token, or refusal token the adapter answers with for the status code.</param>
    public sealed record ExternalStatusMapping(
        int StatusCode,
        string Action);

    /// <summary>The HTTP client authentication of one external system as the record states it under <c>httpClient.auth</c>.</summary>
    /// <param name="Scheme">The authentication scheme as written: bearer, api-key, basic, custom, or hmac.</param>
    /// <param name="Header">The header carrying the credential for a header scheme such as api-key, or null when the record states none.</param>
    /// <param name="OptionProperty">The adapter option property holding the credential when the record states one, or null to derive it from the secret setting or scheme.</param>
    /// <param name="SecretSetting">The configuration setting naming where the credential is bound from, or null when the record states none.</param>
    public sealed record HttpClientAuth(
        string Scheme,
        string? Header = null,
        string? OptionProperty = null,
        string? SecretSetting = null);

    /// <summary>The HTTP client retry settings of one external system as the record states them under <c>httpClient.retry</c>.</summary>
    /// <param name="MaxAttempts">The maximum retry attempts, or null when the record states none.</param>
    /// <param name="BackoffTicks">The exact retry backoff in TimeSpan ticks, or 0 when the record states no backoff.</param>
    /// <param name="RetryOnStatus">The HTTP status codes a retry repeats for, in record order, or null when the record states none.</param>
    public sealed record HttpClientRetry(
        int? MaxAttempts = null,
        long BackoffTicks = 0,
        IReadOnlyList<int>? RetryOnStatus = null);

    /// <summary>One module-owned external system the records determine a typed port, adapter, and port stub for.</summary>
    /// <param name="RecordId">The external-system identifier, such as external-system/text-gateway.</param>
    /// <param name="Name">The external-system name in kebab-case, such as text-gateway.</param>
    /// <param name="Module">The module name in kebab-case the system belongs to, such as lending.</param>
    /// <param name="Summary">The meaning the external-system record states.</param>
    /// <param name="Operations">The generated typed send operations of the system, in record order.</param>
    /// <param name="ClientName">The named HttpClient registration name, such as TextGateway.</param>
    /// <param name="SectionName">The configuration section binding the adapter options, such as TextGateway.</param>
    /// <param name="Resilience">The HTTP client resilience setting: standard or none.</param>
    /// <param name="Transport">The adapter transport mode the record states: http-json for the generated HTTP JSON adapter, custom for a hand-written bespoke adapter behind the generated port.</param>
    /// <param name="Auth">The HTTP client authentication the record states under <c>httpClient.auth</c>, or null when it states none.</param>
    /// <param name="Retry">The HTTP client retry settings the record states under <c>httpClient.retry</c>, or null when it states none.</param>
    public sealed record ExternalSystem(
        string RecordId,
        string Name,
        string Module,
        string Summary,
        IReadOnlyList<ExternalOperation> Operations,
        string ClientName,
        string SectionName,
        string Resilience = "standard",
        string Transport = "http-json",
        HttpClientAuth? Auth = null,
        HttpClientRetry? Retry = null)
    {
        /// <summary>Gets the PascalCase form of the system name, such as TextGateway for text-gateway.</summary>
        public string Pascal => SyncNaming.ModulePascal(Name);

        /// <summary>Gets the kebab-case form of the system name.</summary>
        public string Kebab => Naming.Kebab(Name);

        /// <summary>Gets a value indicating whether the system renders a custom port without an HTTP JSON adapter.</summary>
        public bool IsCustom => string.Equals(Transport, "custom", StringComparison.Ordinal);

        /// <summary>Gets the closed port name of the system, such as TextGateway or MailClient: the capability with a closed singular role suffix.</summary>
        public string PortName => ExternalSystemsRenderer.PortNameOf(Pascal, Transport);

        /// <summary>Gets the singular port interface name, such as ITextGateway.</summary>
        public string InterfaceName => "I" + PortName;
    }

    /// <summary>The closed singular port roles of the Ports suffix table, in declaration order.</summary>
    private static readonly string[] PortRoles =
        ["Gateway", "Client", "Store", "Reader", "Writer", "Sender", "Parser", "Renderer", "Scanner", "Registry", "Provider"];

    /// <summary>Per-model caches of scanned folder type facts, built once per source-tree snapshot so every external-system lookup in a build reuses the one scan of a folder.</summary>
    private static readonly ConditionalWeakTable<ProjectModel, FolderScanCache> ScanCachesByModel = new();

    /// <summary>The closed port name of one external system: its PascalCase name, which must spell <c>{Capability}{Role}</c> with one closed singular role suffix. A name ending in <c>Port</c>, a bare noun with no role suffix, and a plural role suffix are rejected instead of rewritten.</summary>
    /// <param name="pascal">The system name in PascalCase, such as TextGateway or MailClient.</param>
    /// <param name="transport">The adapter transport mode the record states; it does not supply a role suffix.</param>
    /// <returns>The port folder and interface stem, such as TextGateway or MailClient.</returns>
    /// <exception cref="ArgumentException">The name ends in <c>Port</c>, carries a plural role suffix, or is a bare noun with no closed singular role suffix and a capability before it.</exception>
    public static string PortNameOf(string pascal, string? transport)
    {
        ArgumentNullException.ThrowIfNull(pascal);

        if (pascal.EndsWith("Port", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Port name '{pascal}' ends in 'Port', which is forbidden; use '{{Capability}}{{Role}}' with one closed singular role ({string.Join(", ", PortRoles)}), such as 'MailClient'.",
                nameof(pascal));
        }

        foreach (var role in PortRoles)
        {
            var plural = string.Equals(role, "Registry", StringComparison.Ordinal) ? "Registries" : role + "s";

            if (pascal.Length > plural.Length && pascal.EndsWith(plural, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"Port name '{pascal}' ends in the plural suffix '{plural}', which is forbidden; use the closed singular role '{role}'.",
                    nameof(pascal));
            }
        }

        foreach (var role in PortRoles)
        {
            if (pascal.Length > role.Length && pascal.EndsWith(role, StringComparison.Ordinal))
            {
                return pascal;
            }
        }

        throw new ArgumentException(
            $"Port name '{pascal}' is a bare noun with no closed singular role suffix; use '{{Capability}}{{Role}}' with one closed singular role ({string.Join(", ", PortRoles)}), such as 'MailClient'.",
            nameof(pascal));
    }

    /// <summary>The adapter option property holding the credential of one HTTP client authentication: the stated option property, else the stated secret setting in PascalCase, else the closed property of the scheme.</summary>
    /// <param name="auth">The HTTP client authentication to name the property for.</param>
    /// <returns>The option property name, such as BearerToken or ApiKey.</returns>
    private static string AuthOptionPropertyOf(HttpClientAuth auth)
    {
        if (auth.OptionProperty is { Length: > 0 } stated)
        {
            return SyncNaming.SanitizeConstName(stated);
        }

        if (auth.SecretSetting is { Length: > 0 } secret)
        {
            return SyncNaming.SanitizeConstName(secret);
        }

        return auth.Scheme switch
        {
            "bearer" => "BearerToken",
            "api-key" => "ApiKey",
            "basic" => "BasicCredentials",
            _ => "AuthSecret",
        };
    }

    /// <summary>The header carrying the credential of one header-scheme HTTP client authentication: the stated header, else the closed default header of the scheme.</summary>
    /// <param name="auth">The HTTP client authentication to name the header for.</param>
    /// <returns>The header name, such as X-Api-Key.</returns>
    private static string AuthHeaderOf(HttpClientAuth auth)
    {
        if (auth.Header is { Length: > 0 } stated)
        {
            return stated;
        }

        return auth.Scheme switch
        {
            "api-key" => "X-Api-Key",
            "custom" or "hmac" => "X-Auth",
            _ => "Authorization",
        };
    }

    /// <summary>Refuses direct rendering of a system carrying a receive operation: a receive operation declares an inbound surface sync does not generate, so rendering it would silently invent a port stub for a call the product never sends.</summary>
    /// <param name="system">The external system about to render.</param>
    /// <exception cref="InvalidOperationException">One operation of the system declares the receive direction.</exception>
    private static void ThrowIfReceiveOperation(ExternalSystem system)
    {
        foreach (var operation in system.Operations)
        {
            if (string.Equals(operation.Direction, "receive", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"External system '{system.RecordId}' operation '{operation.Name}' is a receive operation, which sync does not render as a port method; declare its handler or webhook mapping in the record instead.");
            }
        }
    }

    /// <summary>The ISO 8601 duration shape the timeout conversion accepts, with one group per named part.</summary>
    private static readonly Regex DurationPattern = new(
        @"^P(?:(\d+(?:\.\d+)?)Y)?(?:(\d+(?:\.\d+)?)M)?(?:(\d+(?:\.\d+)?)W)?(?:(\d+(?:\.\d+)?)D)?(?:T(?:(\d+(?:\.\d+)?)H)?(?:(\d+(?:\.\d+)?)M)?(?:(\d+(?:\.\d+)?)S)?)?$",
        RegexOptions.CultureInvariant);

    /// <summary>
    ///     Renders the typed port interface of one external system as C#: a public
    ///     interface in the module Ports namespace with one method per generated typed send
    ///     operation, each carrying the implements mark of the operation it serves. An
    ///     operation with no typed response returns plain Task.
    /// </summary>
    /// <param name="system">The external system the port serves.</param>
    /// <param name="namespace">The C# namespace of the port interface.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderPortDotnet(ExternalSystem system, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(system);
        ThrowIfReceiveOperation(system);
        var pascal = system.Pascal;
        var lines = new List<string>();
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        var summary = system.Summary.Length > 0 ? system.Summary : $"The {system.Kebab} external system.";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(system.RecordId));
        lines.Add($"public interface I{system.PortName}");
        lines.Add("{");
        var emitted = 0;

        foreach (var operation in system.Operations)
        {
            emitted = BeginMember(lines, emitted);
            var responseType = operation.HasResponse ? $"Task<{operation.ResponseTypeOf(pascal)}>" : "Task";
            lines.Add($"    /// <summary>Sends the {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} operation of the {SyncNaming.EscapeXml(system.Kebab)} external system.</summary>");
            lines.Add(SyncNaming.ImplementsLine(system.RecordId, Naming.Kebab(operation.Name)));

            if (operation.ScalarArguments)
            {
                var names = ScalarParameterNamesOf(operation);

                for (var index = 0; index < operation.RequestFields.Count; index++)
                {
                    lines.Add($"    /// <param name=\"{SyncNaming.EscapeXml(names[index])}\">The {SyncNaming.EscapeXml(Naming.Kebab(operation.RequestFields[index].Name))} of the operation.</param>");
                }
            }
            else
            {
                lines.Add("    /// <param name=\"request\">The typed request of the operation.</param>");
            }

            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");

            if (operation.HasResponse)
            {
                lines.Add($"    /// <returns>The typed response of the {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} operation.</returns>");
            }

            lines.Add($"    {responseType} {operation.MethodName}({PortParametersOf(pascal, operation)});");
        }

        lines.Add("}");
        var candidates = new List<string> { "System.Threading", "System.Threading.Tasks" };

        if (system.Operations.Any(operation => !operation.ScalarArguments || operation.HasResponse))
        {
            candidates.Add(@namespace + ".Models");
        }

        var usings = SyncNaming.TrimUsings(candidates, string.Join('\n', lines), @namespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>
    ///     Renders one port or wire request or response model, or one standalone
    ///     nested part model of such a model, as C#: a public sealed class with an
    ///     explicit constructor holding one documented parameter per declared field
    ///     in record order and one documented <c>{ get; init; }</c> property per
    ///     field, carrying the <c>#model</c> trace mark of its external-system
    ///     record when that record is stated. A field carrying a nested record
    ///     renders with the standalone top-level type name of that nested record;
    ///     the nested model itself renders in its own file by a call for that
    ///     standalone type name, so this file holds exactly one top-level type.
    /// </summary>
    /// <param name="summary">The meaning the record states for the model.</param>
    /// <param name="typeName">The model type name, such as TextGatewaySendOverdueNoticeRequest.</param>
    /// <param name="fields">The typed fields the model carries, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced record, including its Models folder.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier Contracts usings; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <param name="recordId">The external-system identifier, such as external-system/text-gateway, or null when unstated.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderModelDotnet(
        string summary,
        string typeName,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null,
        string? recordId = null)
    {
        var directFields = DirectFieldsOf(fields, typeName);
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            typeName,
            summary.Length > 0 ? summary : $"The {HumanizedOf(typeName)} model.",
            recordId is { Length: > 0 } ? [SyncNaming.ImplementsLine(recordId, "model")] : [],
            PropertiesOf(directFields)));
        var candidates = model is not null
            ? SyncPlan.FieldUsingsOf(directFields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(directFields, @namespace);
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

    /// <summary>The documented properties of one generated model class: one property per field in field order, each property name deduped among its siblings, each constructor parameter in camelCase, and each meaning taken from the field or composed from its humanized name when the field states none.</summary>
    /// <param name="fields">The typed fields the class carries, in record order.</param>
    /// <returns>The data class properties, in field order.</returns>
    private static List<SyncNaming.DataClassProperty> PropertiesOf(List<DomainEventsRenderer.DomainEventField> fields)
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
                : $"The {HumanizedOf(field.Name)}.";
            properties.Add(new SyncNaming.DataClassProperty(
                propertyName,
                parameterName,
                field.CSharpType,
                meaning));
        }

        return properties;
    }

    /// <summary>The name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The field or type name as written.</param>
    /// <returns>The humanized name text.</returns>
    private static string HumanizedOf(string name)
    {
        var humanized = SyncNaming.Kebab(name).Replace('-', ' ');
        return humanized.Length > 0 ? humanized : "value";
    }

    /// <summary>The singular name as spaced lowercase words, such as kept line for keptLines, or value when no word survives.</summary>
    /// <param name="name">The field name as written.</param>
    /// <returns>The humanized singular name text.</returns>
    private static string HumanizedSingularOf(string name) => HumanizedOf(SyncNaming.Singular(name));

    /// <summary>One standalone nested record a model or outcome case field carries: its flattened top-level type name, its meaning, and its fields.</summary>
    /// <param name="TypeName">The standalone top-level type name, such as TextGatewayChargeRequestAddress.</param>
    /// <param name="Meaning">The meaning the carrying field states.</param>
    /// <param name="Fields">The fields the nested record carries, in record order.</param>
    private sealed record NestedModelPart(
        string TypeName,
        string Meaning,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> Fields);

    /// <summary>The standalone top-level type name of a nested record held by one owner type: the owner name joined to the simple nested name by the shared PascalCase seam join, such as TextGatewayChargeRequestAddress for Address held by TextGatewayChargeRequest, with a seam word stated once.</summary>
    /// <param name="ownerTypeName">The standalone type name of the holding record.</param>
    /// <param name="nestedTypeName">The simple nested type name of the carrying field, such as Address.</param>
    /// <returns>The flattened standalone type name.</returns>
    private static string StandaloneTypeNameOf(string ownerTypeName, string nestedTypeName)
    {
        var simple = nestedTypeName[(nestedTypeName.LastIndexOf('.') + 1)..];

        return SyncNaming.JoinPascalNames(ownerTypeName, simple);
    }

    /// <summary>The C# type one field renders as in its holding record: the declared type for a scalar field, and the standalone top-level type name of its nested record for an object or multi-field list field, preserving any list wrapper and nullable suffix.</summary>
    /// <param name="field">The typed field to render.</param>
    /// <param name="ownerTypeName">The standalone type name of the holding record.</param>
    /// <returns>The rendered field type text.</returns>
    private static string RenderedFieldTypeOf(DomainEventsRenderer.DomainEventField field, string ownerTypeName)
    {
        if (field.NestedFields is null || field.NestedTypeName is null)
        {
            return field.CSharpType;
        }

        var standalone = StandaloneTypeNameOf(ownerTypeName, field.NestedTypeName);
        var nullable = field.CSharpType.EndsWith('?');
        var core = nullable ? field.CSharpType[..^1] : field.CSharpType;
        var rendered = core.StartsWith("IReadOnlyList<", StringComparison.Ordinal) && core.EndsWith('>')
            ? $"IReadOnlyList<{standalone}>"
            : standalone;

        return nullable ? rendered + "?" : rendered;
    }

    /// <summary>The direct fields of one record with nested field types rewritten to their standalone top-level names and nested payloads dropped, for usings and for the record declaration itself.</summary>
    /// <param name="fields">The typed fields the record carries, in record order.</param>
    /// <param name="ownerTypeName">The standalone type name of the holding record.</param>
    /// <returns>The direct fields in record order.</returns>
    private static List<DomainEventsRenderer.DomainEventField> DirectFieldsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string ownerTypeName) =>
        fields
            .Select(field => field with
            {
                CSharpType = RenderedFieldTypeOf(field, ownerTypeName),
                NestedFields = null,
                NestedTypeName = null,
            })
            .ToList();

    /// <summary>Every standalone nested record the fields carry, in traversal order: one part per object or multi-field list field, then the parts those parts carry, each name flattened through its holding standalone type.</summary>
    /// <param name="fields">The typed fields to read.</param>
    /// <param name="ownerTypeName">The standalone type name of the holding record.</param>
    /// <returns>The nested parts in traversal order.</returns>
    private static List<NestedModelPart> NestedPartsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string ownerTypeName) =>
        NestedPartsOf(fields, ownerTypeName, ownerTypeName);

    /// <summary>Every standalone nested record the fields carry, in traversal order, flattened through the holding standalone type name.</summary>
    /// <param name="fields">The typed fields to read.</param>
    /// <param name="prefixTypeName">The standalone type name of the holding record, prefixing every nested part name.</param>
    /// <param name="ownerName">The simple name of the holding record, for the summary fallback.</param>
    /// <returns>The nested parts in traversal order.</returns>
    private static List<NestedModelPart> NestedPartsOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string prefixTypeName,
        string ownerName)
    {
        var parts = new List<NestedModelPart>();

        foreach (var field in fields)
        {
            if (field.NestedFields is null || field.NestedTypeName is null)
            {
                continue;
            }

            var standalone = StandaloneTypeNameOf(prefixTypeName, field.NestedTypeName);
            var meaning = field.Meaning is { Length: > 0 } stated ? stated : $"One {HumanizedSingularOf(field.Name)} entry carried by {ownerName}.";
            parts.Add(new NestedModelPart(standalone, meaning, field.NestedFields));
            parts.AddRange(NestedPartsOf(field.NestedFields, standalone, field.NestedTypeName));
        }

        return parts;
    }

    /// <summary>The standalone sealed case type name of one outcome case of one operation, such as TextGatewayChargeSucceededOutcome for the succeeded case of the charge operation of TextGateway.</summary>
    /// <param name="systemPascal">The external-system name in PascalCase, such as TextGateway.</param>
    /// <param name="operation">The operation whose outcome cases the case belongs to.</param>
    /// <param name="outcomeCase">The outcome case to name.</param>
    /// <returns>The standalone case type name.</returns>
    public static string OutcomeCaseTypeNameOf(string systemPascal, ExternalOperation operation, OutcomeCase outcomeCase)
    {
        ArgumentNullException.ThrowIfNull(systemPascal);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(outcomeCase);

        return $"{systemPascal}{operation.Pascal}{outcomeCase.Pascal}Outcome";
    }

    /// <summary>
    ///     Renders one operation's discriminated outcome base as C#: a public abstract
    ///     class with an internal parameterless constructor, widened from private so
    ///     the standalone sealed case classes in the same assembly can extend it. The
    ///     cases render in their own files by <c>RenderOutcomeCaseDotnet</c>, so this
    ///     file holds exactly one top-level type.
    /// </summary>
    /// <param name="system">The external system the outcome union belongs to.</param>
    /// <param name="operation">The operation whose record states the outcome cases.</param>
    /// <param name="namespace">The C# namespace of the synced outcome union, including its Models folder.</param>
    /// <param name="model">The built project model holding sync targets; the base carries no fields, so no model-derived usings render.</param>
    /// <param name="target">The active sync target; the base carries no fields, so no target-derived usings render.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderOutcomesDotnet(
        ExternalSystem system,
        ExternalOperation operation,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(operation);
        _ = model;
        _ = target;
        var baseName = operation.ResponseTypeOf(system.Pascal);
        var lines = new List<string>(SyncNaming.FileHeaderLines());
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines($"The outcome of the {Naming.Kebab(operation.Name)} operation of the {system.Kebab} external system.", ""));
        lines.Add(SyncNaming.ImplementsLine(system.RecordId, Naming.Kebab(operation.Name)));
        lines.Add($"public abstract class {baseName}");
        lines.Add("{");
        lines.Add("    /// <summary>Prevents subtypes outside the declared outcome cases from extending the closed outcome hierarchy.</summary>");
        lines.Add($"    internal {baseName}() {{ }}");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders one outcome case of one operation as C#: its own public sealed
    ///     class deriving from the outcome base, with an explicit constructor
    ///     holding one documented parameter per case field and one documented
    ///     <c>{ get; init; }</c> property per field, carrying the <c>#outcome</c>
    ///     trace mark of its external-system record. A field carrying a nested
    ///     record renders with the standalone top-level type name of that nested
    ///     record, and a case
    ///     with no fields renders parameterless. This file holds exactly one
    ///     top-level type.
    /// </summary>
    /// <param name="system">The external system the outcome case belongs to.</param>
    /// <param name="operation">The operation whose record states the outcome cases.</param>
    /// <param name="outcomeCase">The outcome case to render.</param>
    /// <param name="namespace">The C# namespace of the synced outcome case, including its Models folder.</param>
    /// <param name="model">The built project model holding sync targets, resolving typed identifier Contracts usings; null renders the Domain defaults.</param>
    /// <param name="target">The active sync target, used as a fallback when no typed-ids target is declared.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderOutcomeCaseDotnet(
        ExternalSystem system,
        ExternalOperation operation,
        OutcomeCase outcomeCase,
        string @namespace,
        ProjectModel? model = null,
        SyncTarget? target = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(outcomeCase);
        var baseName = operation.ResponseTypeOf(system.Pascal);
        var caseTypeName = OutcomeCaseTypeNameOf(system.Pascal, operation, outcomeCase);
        var directFields = DirectFieldsOf(outcomeCase.Fields, caseTypeName);
        var classLines = SyncNaming.RenderDataClass(new SyncNaming.DataClassSpec(
            "public",
            caseTypeName,
            $"The {Naming.Kebab(outcomeCase.Name)} outcome of the {Naming.Kebab(operation.Name)} operation.",
            [SyncNaming.ImplementsLine(system.RecordId, "outcome")],
            PropertiesOf(directFields),
            BaseTypes: [baseName]));
        var candidates = model is not null
            ? SyncPlan.FieldUsingsOf(directFields, @namespace, model, target)
            : SyncPlan.FieldUsingsOf(directFields, @namespace);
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

    /// <summary>The camelCase scalar parameter names of one operation's request fields, unique in field order.</summary>
    /// <param name="operation">The operation whose fields name the parameters.</param>
    /// <returns>The parameter names, one per request field.</returns>
    private static List<string> ScalarParameterNamesOf(ExternalOperation operation)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var names = new List<string>();

        foreach (var field in operation.RequestFields)
        {
            var candidate = SyncNaming.Camel(field.Name);
            names.Add(SyncNaming.UniqueName(candidate.Length > 0 ? candidate : "value", taken));
        }

        return names;
    }

    /// <summary>The port parameter list of one operation: each scalar request field as its own typed argument, or the single typed request, always followed by the cancellation token.</summary>
    /// <param name="systemPascal">The external-system name in PascalCase.</param>
    /// <param name="operation">The operation the method serves.</param>
    /// <returns>The parameter list text without the surrounding parentheses.</returns>
    private static string PortParametersOf(string systemPascal, ExternalOperation operation)
    {
        if (!operation.ScalarArguments)
        {
            return $"{systemPascal}{operation.Pascal}Request request, CancellationToken cancellationToken = default";
        }

        var names = ScalarParameterNamesOf(operation);
        var parts = new List<string>();

        for (var index = 0; index < operation.RequestFields.Count; index++)
        {
            parts.Add($"{operation.RequestFields[index].CSharpType} {names[index]}");
        }

        parts.Add("CancellationToken cancellationToken = default");
        return string.Join(", ", parts);
    }

    /// <summary>Whether one typed field renders as a scalar port argument: it carries no nested record and is no list or file value.</summary>
    /// <param name="field">The typed field under test.</param>
    /// <returns>True when the field is scalar.</returns>
    private static bool IsScalarField(DomainEventsRenderer.DomainEventField field) =>
        field.NestedFields is null
        && !field.CSharpType.StartsWith("IReadOnlyList<", StringComparison.Ordinal)
        && !string.Equals(field.CSharpType, "byte[]", StringComparison.Ordinal);

    /// <summary>
    ///     Renders the adapter options of one external system as C#: a public sealed
    ///     class holding the required base address, the configuration section
    ///     name, and the timeout default of the longest generated operation.
    /// </summary>
    /// <param name="system">The external system the options configure.</param>
    /// <param name="namespace">The C# namespace of the adapter options.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderAdapterOptionsDotnet(ExternalSystem system, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(system);
        var pascal = system.Pascal;
        var lines = new List<string>
        {
            $"namespace {@namespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines($"Configuration of the {system.Kebab} adapter.", ""));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public sealed class {pascal}AdapterOptions");
        lines.Add("{");
        lines.Add($"    /// <summary>The configuration section binding the {SyncNaming.EscapeXml(system.Kebab)} adapter options.</summary>");
        lines.Add($"    public const string SectionName = \"{SyncNaming.EscapeLiteral(system.SectionName)}\";");
        lines.Add("");
        lines.Add($"    /// <summary>The base address of the {SyncNaming.EscapeXml(system.Kebab)} external system.</summary>");
        lines.Add("    public required string BaseAddress { get; init; }");

        if (TimeoutTicksOf(system) > 0)
        {
            lines.Add("");
            lines.Add("    /// <summary>The timeout a call to the external system waits before its outcome is unknown.</summary>");
            lines.Add($"    public TimeSpan Timeout {{ get; init; }} = TimeSpan.FromTicks({TimeoutTicksOf(system)});");
        }

        if (system.Auth is { } auth)
        {
            var property = AuthOptionPropertyOf(auth);
            var header = AuthHeaderOf(auth);
            var meaning = auth.Scheme switch
            {
                "bearer" => $"The bearer token the {system.Kebab} client sends as the Authorization header.",
                "basic" => $"The credentials the {system.Kebab} client sends as the Basic Authorization header.",
                "api-key" => $"The API key the {system.Kebab} client sends in the {header} header.",
                _ => $"The credential the {system.Kebab} client sends in the {header} header.",
            };
            lines.Add("");
            lines.Add($"    /// <summary>{SyncNaming.EscapeXml(meaning)}</summary>");
            lines.Add($"    public string? {property} {{ get; init; }}");
        }

        lines.Add("}");
        var usings = SyncNaming.TrimUsings(["System"], string.Join('\n', lines), @namespace);
        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (usings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);

        return SyncNaming.JoinLines(fileLines);
    }

    /// <summary>
    ///     Renders the adapter exception of one external system as C#: a public sealed
    ///     exception carrying the operation that failed, the HTTP status code
    ///     when the system answered one, whether the outcome of the call is unknown, and
    ///     whether the caller must reconcile the unknown outcome against the system.
    /// </summary>
    /// <param name="system">The external system whose calls the exception reports.</param>
    /// <param name="namespace">The C# namespace of the adapter exception.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderAdapterExceptionDotnet(ExternalSystem system, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(system);
        var pascal = system.Pascal;
        var lines = new List<string>(SyncNaming.FileHeaderLines())
        {
            "using System;",
            "",
            $"namespace {@namespace};",
            "",
        };
        lines.AddRange(SyncNaming.XmlDocLines($"A failed call to the {system.Kebab} external system whose outcome the caller must judge.", ""));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public sealed class {pascal}AdapterException : Exception");
        lines.Add("{");
        lines.Add($"    /// <summary>Creates a new <see cref=\"{pascal}AdapterException\"/> for a failed call to the {SyncNaming.EscapeXml(system.Kebab)} external system.</summary>");
        lines.Add("    /// <param name=\"message\">The message describing the failed call.</param>");
        lines.Add("    /// <param name=\"operation\">The operation the failed call ran.</param>");
        lines.Add("    /// <param name=\"innerException\">The exception behind the failed call, or null when none stands behind it.</param>");
        lines.Add($"    public {pascal}AdapterException(string message, string operation, Exception? innerException = null)");
        lines.Add("        : base(message, innerException)");
        lines.Add("    {");
        lines.Add("        Operation = operation;");
        lines.Add("    }");
        lines.Add("");
        lines.Add($"    /// <summary>The operation of the {SyncNaming.EscapeXml(system.Kebab)} external system the failed call ran.</summary>");
        lines.Add("    public string Operation { get; init; }");
        lines.Add("");
        lines.Add("    /// <summary>The HTTP status code the external system answered, or null when it answered none.</summary>");
        lines.Add("    public int? StatusCode { get; init; }");
        lines.Add("");
        lines.Add("    /// <summary>Whether the outcome of the failed call is unknown, so the caller must not treat the call as refused.</summary>");
        lines.Add("    public bool OutcomeUnknown { get; init; }");
        lines.Add("");
        lines.Add("    /// <summary>Whether the caller must reconcile the unknown outcome against the external system before repeating the call.</summary>");
        lines.Add("    public bool RequiresReconciliation { get; init; }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the HTTP client registration of one external system as C#: a public
    ///     static class whose Add method binds the adapter options from the configured
    ///     configuration section, registers the named HttpClient with the base address
    ///     and the exact timeout of the longest generated operation, and attaches the
    ///     standard resilience handler unless the record selects none.
    /// </summary>
    /// <param name="system">The external system the registration serves.</param>
    /// <param name="namespace">The C# namespace of the registration helper.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderHttpClientRegistrationDotnet(ExternalSystem system, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(system);
        var pascal = system.Pascal;
        var resilient = !string.Equals(system.Resilience, "none", StringComparison.Ordinal) || system.Retry is not null;
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "Microsoft.Extensions.Configuration",
            "Microsoft.Extensions.DependencyInjection",
            "System",
            "System.Net.Http",
        };

        if (resilient)
        {
            usings.Add("Microsoft.Extensions.Http.Resilience");
        }

        if (system.Auth is { Scheme: "bearer" or "basic" })
        {
            usings.Add("System.Net.Http.Headers");
        }

        if (system.Auth is { Scheme: "basic" })
        {
            usings.Add("System.Text");
        }

        if (system.Retry?.RetryOnStatus is { Count: > 0 })
        {
            usings.Add("Polly");
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines($"Registers the named HttpClient of the {system.Kebab} external system.", ""));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public static class {pascal}HttpClientRegistration");
        lines.Add("{");
        lines.Add($"    /// <summary>Registers the {SyncNaming.EscapeXml(system.Kebab)} HttpClient, binding its options from the {SyncNaming.EscapeXml(system.SectionName)} configuration section.</summary>");
        lines.Add("    /// <param name=\"services\">The service collection to register the HttpClient with.</param>");
        lines.Add("    /// <param name=\"configuration\">The configuration binding the adapter options.</param>");
        lines.Add("    /// <returns>The service collection for chaining.</returns>");
        lines.Add($"    public static IServiceCollection Add{pascal}HttpClient(this IServiceCollection services, IConfiguration configuration)");
        lines.Add("    {");
        lines.Add("        ArgumentNullException.ThrowIfNull(services);");
        lines.Add("        ArgumentNullException.ThrowIfNull(configuration);");
        lines.Add($"        var options = new {pascal}AdapterOptions {{ BaseAddress = \"\" }};");
        lines.Add($"        configuration.GetSection({pascal}AdapterOptions.SectionName).Bind(options);");
        lines.Add("        services.AddSingleton(options);");
        lines.Add($"        var client = services.AddHttpClient(\"{SyncNaming.EscapeLiteral(system.ClientName)}\", httpClient =>");
        lines.Add("        {");
        lines.Add("            if (!string.IsNullOrWhiteSpace(options.BaseAddress))");
        lines.Add("            {");
        lines.Add("                httpClient.BaseAddress = new Uri(options.BaseAddress);");
        lines.Add("            }");

        if (TimeoutTicksOf(system) > 0)
        {
            lines.Add($"            httpClient.Timeout = TimeSpan.FromTicks({TimeoutTicksOf(system)});");
        }

        if (system.Auth is { } auth)
        {
            var property = AuthOptionPropertyOf(auth);
            lines.Add($"            if (!string.IsNullOrWhiteSpace(options.{property}))");

            switch (auth.Scheme)
            {
                case "bearer":
                    lines.Add("            {");
                    lines.Add($"                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(\"Bearer\", options.{property});");
                    lines.Add("            }");
                    break;
                case "basic":
                    lines.Add("            {");
                    lines.Add($"                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(\"Basic\", Convert.ToBase64String(Encoding.UTF8.GetBytes(options.{property})));");
                    lines.Add("            }");
                    break;
                default:
                    lines.Add("            {");
                    lines.Add($"                httpClient.DefaultRequestHeaders.Add(\"{SyncNaming.EscapeLiteral(AuthHeaderOf(auth))}\", options.{property});");
                    lines.Add("            }");
                    break;
            }
        }

        lines.Add("        })");
        lines.Add("        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler());");

        if (system.Retry is { } retry)
        {
            lines.Add("        client.AddStandardResilienceHandler(options =>");
            lines.Add("        {");

            if (retry.MaxAttempts is { } maxAttempts)
            {
                lines.Add($"            options.Retry.MaxRetryAttempts = {maxAttempts.ToString(CultureInfo.InvariantCulture)};");
            }

            if (retry.BackoffTicks > 0)
            {
                lines.Add($"            options.Retry.Delay = TimeSpan.FromTicks({retry.BackoffTicks.ToString(CultureInfo.InvariantCulture)});");
            }

            if (retry.RetryOnStatus is { Count: > 0 } retryStatuses)
            {
                var predicate = string.Join(" || ", retryStatuses.Select(code => $"(int)response.StatusCode == {code.ToString(CultureInfo.InvariantCulture)}"));
                lines.Add($"            options.Retry.ShouldHandle = new PredicateBuilder<HttpResponseMessage>().HandleResult(response => {predicate});");
            }

            lines.Add("        });");
        }
        else if (resilient)
        {
            lines.Add("        client.AddStandardResilienceHandler();");
        }

        lines.Add("");
        lines.Add("        return services;");
        lines.Add("    }");
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the adapter of one external system as C#: a public sealed class
    ///     implementing the port over the named HttpClient, sending one wire request per
    ///     generated operation under a linked timeout, mapping the wire response with the
    ///     web JSON defaults, and refusing an unknown outcome with the adapter exception.
    /// </summary>
    /// <param name="system">The external system the adapter serves.</param>
    /// <param name="namespace">The C# namespace of the adapter.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderAdapterDotnet(ExternalSystem system, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(system);
        ThrowIfReceiveOperation(system);
        var pascal = system.Pascal;
        var portsNamespace = PortsNamespaceOf(@namespace, system.PortName);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Net.Http",
            "System.Net.Http.Json",
            "System.Text.Json",
            "System.Threading",
            "System.Threading.Tasks",
            portsNamespace,
            portsNamespace + ".Models",
            @namespace + ".Models",
        };
        var methodLines = new List<string>();
        var emitted = 0;

        foreach (var operation in system.Operations)
        {
            emitted = BeginMember(methodLines, emitted);
            AddAdapterMethod(methodLines, system, operation, usings);
        }

        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines($"The generated adapter of the {system.Kebab} external system.", ""));
        lines.Add(SyncNaming.ImplementsLine(system.RecordId));
        lines.Add($"public sealed class {pascal}Adapter : I{system.PortName}");
        lines.Add("{");
        lines.Add("    /// <summary>The JSON options mapping wire records with the web defaults.</summary>");
        lines.Add("    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);");
        lines.Add("");
        lines.Add("    /// <summary>The HTTP client factory the adapter sends calls through.</summary>");
        lines.Add("    private readonly IHttpClientFactory _httpClientFactory;");
        lines.Add("");
        lines.Add($"    /// <summary>The adapter options holding the base address of the {SyncNaming.EscapeXml(system.Kebab)} external system.</summary>");
        lines.Add($"    private readonly {pascal}AdapterOptions _options;");
        lines.Add("");
        lines.Add($"    /// <summary>Creates a new <see cref=\"{pascal}Adapter\"/> sending through the named HttpClient.</summary>");
        lines.Add("    /// <param name=\"httpClientFactory\">The factory creating the named HttpClient the adapter sends calls through.</param>");
        lines.Add("    /// <param name=\"options\">The adapter options holding the base address.</param>");
        lines.Add($"    public {pascal}Adapter(IHttpClientFactory httpClientFactory, {pascal}AdapterOptions options)");
        lines.Add("    {");
        lines.Add("        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));");
        lines.Add("        _options = options ?? throw new ArgumentNullException(nameof(options));");
        lines.Add("    }");
        lines.Add("");
        lines.AddRange(methodLines);
        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders the port stub of one external system as C#: a public sealed test
    ///     double implementing the port, recording every request per operation,
    ///     returning the configured result, throwing the configured or next-failure
    ///     exception, refusing a call nobody arranged with an InvalidOperationException,
    ///     and rejecting an empty deduplication key of a dedupe-key operation.
    /// </summary>
    /// <param name="system">The external system the stub stands in for.</param>
    /// <param name="namespace">The C# namespace of the port stub.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderPortStubDotnet(ExternalSystem system, string @namespace)
    {
        ArgumentNullException.ThrowIfNull(system);
        ThrowIfReceiveOperation(system);
        var pascal = system.Pascal;
        var portsNamespace = PortsNamespaceOfStub(@namespace, system.PortName);
        var usings = new SortedSet<string>(StringComparer.Ordinal)
        {
            "System",
            "System.Collections.Generic",
            "System.Threading",
            "System.Threading.Tasks",
            portsNamespace,
            portsNamespace + ".Models",
        };
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.AddRange(SyncNaming.XmlDocLines($"A fault-injecting test double of the {system.Kebab} port.", ""));
        lines.Add(SyncNaming.ImplementsLine(system.RecordId));
        lines.Add($"public sealed class {pascal}PortStub : I{system.PortName}");
        lines.Add("{");
        lines.Add($"    /// <summary>Creates a new <see cref=\"{pascal}PortStub\"/> recording every request per operation.</summary>");
        lines.Add($"    public {pascal}PortStub()");
        lines.Add("    {");
        lines.Add("    }");
        lines.Add("");
        var emitted = 0;

        foreach (var operation in system.Operations)
        {
            emitted = BeginMember(lines, emitted);
            lines.Add($"    /// <summary>Every request the {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} operation received, in call order.</summary>");
            lines.Add($"    public List<{pascal}{operation.Pascal}Request> {operation.Pascal}Requests {{ get; }} = [];");

            if (operation.HasResponse)
            {
                lines.Add("");
                lines.Add($"    /// <summary>The response the {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} operation returns when arranged.</summary>");
                lines.Add($"    public {operation.ResponseTypeOf(pascal)}? {operation.Pascal}Result {{ get; set; }}");
            }

            lines.Add("");
            lines.Add($"    /// <summary>The exception the {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} operation throws on every call while set.</summary>");
            lines.Add($"    public Exception? {operation.Pascal}ExceptionToThrow {{ get; set; }}");
            lines.Add("");
            lines.Add($"    /// <summary>Arranges the next {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} call to throw instead of returning.</summary>");
            lines.Add($"    /// <param name=\"exception\">The exception the next call throws.</param>");
            lines.Add($"    public void FailNext{operation.Pascal}With(Exception exception)");
            lines.Add("    {");
            lines.Add("        ArgumentNullException.ThrowIfNull(exception);");
            lines.Add($"        _failNext{operation.Pascal}Exception = exception;");
            lines.Add("    }");
            lines.Add("");
            lines.Add($"    private Exception? _failNext{operation.Pascal}Exception;");
        }

        foreach (var operation in system.Operations)
        {
            emitted = BeginMember(lines, emitted);
            var responseType = operation.HasResponse ? $"Task<{operation.ResponseTypeOf(pascal)}>" : "Task";
            lines.Add($"    /// <summary>Records one {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} request and returns the arranged outcome.</summary>");

            if (operation.ScalarArguments)
            {
                var names = ScalarParameterNamesOf(operation);

                for (var index = 0; index < operation.RequestFields.Count; index++)
                {
                    lines.Add($"    /// <param name=\"{SyncNaming.EscapeXml(names[index])}\">The {SyncNaming.EscapeXml(Naming.Kebab(operation.RequestFields[index].Name))} of the operation.</param>");
                }
            }
            else
            {
                lines.Add("    /// <param name=\"request\">The typed request of the operation.</param>");
            }

            lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");

            if (operation.HasResponse)
            {
                lines.Add($"    /// <returns>The arranged response of the {SyncNaming.EscapeXml(Naming.Kebab(operation.Name))} operation.</returns>");
            }

            lines.Add($"    public {responseType} {operation.MethodName}({PortParametersOf(pascal, operation)})");
            lines.Add("    {");

            if (operation.ScalarArguments)
            {
                var names = ScalarParameterNamesOf(operation);
                lines.Add($"        var request = new {pascal}{operation.Pascal}Request({string.Join(", ", names)});");
            }
            else
            {
                lines.Add("        ArgumentNullException.ThrowIfNull(request);");
            }

            var dedupeProperty = DeduplicationKeyPropertyOf(operation);

            if (string.Equals(operation.OnUnknown, "dedupe-key", StringComparison.Ordinal) && dedupeProperty is not null)
            {
                lines.Add($"        if (string.IsNullOrWhiteSpace(request.{dedupeProperty}))");
                lines.Add("        {");
                lines.Add($"            throw new InvalidOperationException(\"{pascal}PortStub.{operation.MethodName} requires a nonempty deduplicationKey.\");");
                lines.Add("        }");
                lines.Add("");
            }

            lines.Add($"        {operation.Pascal}Requests.Add(request);");
            lines.Add($"        if (_failNext{operation.Pascal}Exception is {{ }} failNext)");
            lines.Add("        {");
            lines.Add($"            _failNext{operation.Pascal}Exception = null;");
            lines.Add("");
            lines.Add("            throw failNext;");
            lines.Add("        }");
            lines.Add("");
            lines.Add($"        if ({operation.Pascal}ExceptionToThrow is {{ }} exceptionToThrow)");
            lines.Add("        {");
            lines.Add("            throw exceptionToThrow;");
            lines.Add("        }");
            lines.Add("");
            lines.Add("        cancellationToken.ThrowIfCancellationRequested();");

            if (operation.HasResponse)
            {
                lines.Add($"        return Task.FromResult({operation.Pascal}Result ?? throw new InvalidOperationException(\"{pascal}PortStub.{operation.MethodName} was not arranged; set {operation.Pascal}Result or {operation.Pascal}ExceptionToThrow.\"));");
            }
            else
            {
                lines.Add("");
                lines.Add("        return Task.CompletedTask;");
            }

            lines.Add("    }");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Adds the blank line before one rendered member and counts it, so the first member follows the opening brace directly.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="emitted">The count of members already rendered.</param>
    /// <returns>The count of members rendered including the one that follows.</returns>
    private static int BeginMember(List<string> lines, int emitted)
    {
        if (emitted > 0)
        {
            lines.Add("");
        }

        return emitted + 1;
    }

    /// <summary>The longest exact operation timeout of the system in ticks, or 0 when no operation renders one.</summary>
    /// <param name="system">The external system whose operations carry the timeouts.</param>
    /// <returns>The longest operation timeout in ticks.</returns>
    private static long TimeoutTicksOf(ExternalSystem system) =>
        system.Operations.Count == 0 ? 0 : system.Operations.Max(operation => operation.TimeoutTicks);

    /// <summary>The port namespace of the namespace a generated file renders in: the module Ports namespace derived from the module segment both namespaces share.</summary>
    /// <param name="namespace">The namespace of the generated file.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The port namespace of the system.</returns>
    private static string PortsNamespaceOf(string @namespace, string portName)
    {
        var marker = @namespace.IndexOf(".Infrastructure.", StringComparison.Ordinal);

        return marker > 0
            ? @namespace[..marker] + ".Ports." + portName
            : @namespace + ".Ports." + portName;
    }

    /// <summary>The port namespace of a port stub namespace: the module namespace both namespaces share names the Ports folder of the module.</summary>
    /// <param name="namespace">The namespace of the port stub, under the unit-test project Support/Ports folder.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The port namespace of the system.</returns>
    private static string PortsNamespaceOfStub(string @namespace, string portName)
    {
        var marker = @namespace.IndexOf(".Support.Ports.", StringComparison.Ordinal);

        if (marker > 0)
        {
            var head = @namespace[..marker];
            var lastDot = head.LastIndexOf('.');

            return (lastDot > 0 ? head[..lastDot] : head) + ".Ports." + portName;
        }

        return @namespace + ".Ports." + portName;
    }

    /// <summary>The namespace of the generated port stub of one system: the module verification project Support/Ports namespace of the port.</summary>
    /// <param name="moduleNamespace">The C# namespace of the owning module.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The stub namespace.</returns>
    private static string StubNamespaceOf(string moduleNamespace, string portName) =>
        $"{moduleNamespace}.Verification.Support.Ports.{portName}";

    /// <summary>The folder of the generated port stub of one system: the Support/Ports folder of the module verification project beside the module source folder.</summary>
    /// <param name="root">The consumer root.</param>
    /// <param name="moduleFolder">The resolved folder of the system's module.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The stub folder path.</returns>
    private static string StubFolderOf(string root, string moduleFolder, string portName)
    {
        var trimmed = moduleFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var folderName = Path.GetFileName(trimmed);
        var modulesFolder = Directory.GetParent(trimmed)?.Name;

        if (string.Equals(modulesFolder, "Modules", StringComparison.Ordinal)
            && Directory.GetParent(trimmed)?.Parent is { } sourceFolder
            && Directory.GetParent(sourceFolder.FullName) is { } apiFolder)
        {
            return Path.Combine(apiFolder.FullName, "tests", folderName + ".Verification", "Support", "Ports", portName);
        }

        return Path.Combine(root, "apps", "api", "tests", folderName + ".Verification", "Support", "Ports", portName);
    }

    /// <summary>The capability stem of one closed port name: the name without its closed singular role suffix, such as Text for TextGateway.</summary>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The capability stem, or the port name when no role suffix matches.</returns>
    private static string CapabilityStemOf(string portName)
    {
        foreach (var role in PortRoles)
        {
            if (portName.Length > role.Length && portName.EndsWith(role, StringComparison.Ordinal))
            {
                return portName[..^role.Length];
            }
        }

        return portName;
    }

    /// <summary>
    ///     Whether the unit-test project the port stub folder belongs to is missing while real test
    ///     projects exist: when any project file stands under the tests folder of the stub folder,
    ///     the module unit-test project file of the stub folder must exist too, so a stub never
    ///     lands in a phantom project-less folder. When no project file stands under the tests
    ///     folder at all, as in a synthetic tree, the check does not fire.
    /// </summary>
    /// <param name="stubFolder">The folder of the generated port stub of one system.</param>
    /// <returns>True when real test projects exist but the module unit-test project file does not.</returns>
    private static bool PortStubProjectMissing(string stubFolder)
    {
        var portsFolder = Directory.GetParent(stubFolder)?.FullName;
        var supportFolder = portsFolder is null ? null : Directory.GetParent(portsFolder)?.FullName;
        var projectFolder = supportFolder is null ? null : Directory.GetParent(supportFolder)?.FullName;
        var testsFolder = projectFolder is null ? null : Directory.GetParent(projectFolder)?.FullName;

        if (projectFolder is null || testsFolder is null || !Directory.Exists(testsFolder))
        {
            return false;
        }

        string[] projects;

        try
        {
            projects = Directory.GetFiles(testsFolder, "*.csproj", SearchOption.AllDirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        if (projects.Length == 0)
        {
            return false;
        }

        var projectName = Path.GetFileName(projectFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        return !File.Exists(Path.Combine(projectFolder, projectName + ".csproj"));
    }

    /// <summary>Adds one generated adapter operation: the linked timeout, the request hook and default wire message, the send and web-JSON response mapping, and the unknown-outcome refusals of a cancellation or a failed request.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="system">The external system the adapter serves.</param>
    /// <param name="operation">The operation the method sends.</param>
    /// <param name="usings">The sorted using set to augment with System.Linq when nested list mapping is emitted.</param>
    private static void AddAdapterMethod(List<string> lines, ExternalSystem system, ExternalOperation operation, SortedSet<string> usings)
    {
        var pascal = system.Pascal;
        var opPascal = operation.Pascal;
        var opKebab = Naming.Kebab(operation.Name);
        var reconcile = string.Equals(operation.OnUnknown, "reconcile", StringComparison.Ordinal) ? "true" : "false";
        var responseType = operation.HasResponse ? $"Task<{operation.ResponseTypeOf(pascal)}>" : "Task";
        lines.Add($"    /// <summary>Sends the {SyncNaming.EscapeXml(opKebab)} operation of the {SyncNaming.EscapeXml(system.Kebab)} external system.</summary>");
        lines.Add(SyncNaming.ImplementsLine(system.RecordId, opKebab));

        if (operation.ScalarArguments)
        {
            var names = ScalarParameterNamesOf(operation);

            for (var index = 0; index < operation.RequestFields.Count; index++)
            {
                lines.Add($"    /// <param name=\"{SyncNaming.EscapeXml(names[index])}\">The {SyncNaming.EscapeXml(Naming.Kebab(operation.RequestFields[index].Name))} of the operation.</param>");
            }
        }
        else
        {
            lines.Add("    /// <param name=\"request\">The typed request of the operation.</param>");
        }

        lines.Add("    /// <param name=\"cancellationToken\">The token to cancel the operation.</param>");

        if (operation.HasResponse)
        {
            lines.Add($"    /// <returns>The typed response of the {SyncNaming.EscapeXml(opKebab)} operation.</returns>");
        }

        lines.Add($"    /// <exception cref=\"{pascal}AdapterException\">The call outcome is unknown after a cancellation or a failed request.</exception>");
        lines.Add($"    public async {responseType} {operation.MethodName}({PortParametersOf(pascal, operation)})");
        lines.Add("    {");

        if (operation.ScalarArguments)
        {
            var names = ScalarParameterNamesOf(operation);
            lines.Add($"        var request = new {pascal}{opPascal}Request({string.Join(", ", names)});");
        }
        else
        {
            lines.Add("        ArgumentNullException.ThrowIfNull(request);");
        }
        lines.Add("        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);");

        if (operation.TimeoutTicks > 0)
        {
            lines.Add($"        timeout.CancelAfter(TimeSpan.FromTicks({operation.TimeoutTicks}));");
        }

        var placement = string.Equals(operation.Placement, "route", StringComparison.Ordinal) ? "path" : operation.Placement;

        if (string.Equals(placement, "query", StringComparison.Ordinal))
        {
            var parts = WireValuePartsOf(operation, "query");
            lines.Add($"        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(_options.BaseAddress + \"?\" + string.Join(\"&\", new[] {{ {string.Join(", ", parts)} }})));");
        }
        else if (string.Equals(placement, "path", StringComparison.Ordinal))
        {
            var parts = WireValuePartsOf(operation, "path");
            lines.Add($"        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(_options.BaseAddress.TrimEnd('/') + \"/\" + string.Join(\"/\", new[] {{ {string.Join(", ", parts)} }})));");
        }
        else if (string.Equals(placement, "header", StringComparison.Ordinal))
        {
            lines.Add("        using var message = new HttpRequestMessage(HttpMethod.Post, _options.BaseAddress);");

            var taken = new HashSet<string>(StringComparer.Ordinal);

            foreach (var field in operation.RequestFields)
            {
                var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
                lines.Add($"        message.Headers.Add(\"{SyncNaming.EscapeLiteral(Naming.Kebab(field.Name))}\", Convert.ToString(request.{SyncNaming.EscapeIdentifier(property)}, System.Globalization.CultureInfo.InvariantCulture) ?? \"\");");
            }
        }
        else
        {
            lines.Add("        using var message = new HttpRequestMessage(HttpMethod.Post, _options.BaseAddress)");
            lines.Add("        {");
            lines.Add($"            Content = JsonContent.Create(new {pascal}{opPascal}WireRequest({MappingOf(operation.RequestFields, "request", operation.WireRequestFields, $"{pascal}{opPascal}WireRequest", usings)}), options: WebJsonOptions),");
            lines.Add("        };");
        }
        lines.Add("        try");
        lines.Add("        {");
        lines.Add($"            var client = _httpClientFactory.CreateClient(\"{SyncNaming.EscapeLiteral(system.ClientName)}\");");
        lines.Add("            using var response = await client.SendAsync(message, timeout.Token).ConfigureAwait(false);");
        AddOnStatusMappings(lines, system, operation);

        if (operation.HasResponse)
        {
            if (operation.Envelope is { Length: > 0 } envelope)
            {
                lines.Add("            var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(WebJsonOptions, timeout.Token).ConfigureAwait(false);");
                lines.Add($"            var wireResponse = envelope.ValueKind == JsonValueKind.Object && envelope.TryGetProperty(\"{SyncNaming.EscapeLiteral(envelope)}\", out var payload) ? payload.Deserialize<{pascal}{opPascal}WireResponse>(WebJsonOptions) : envelope.Deserialize<{pascal}{opPascal}WireResponse>(WebJsonOptions);");
            }
            else
            {
                lines.Add($"            var wireResponse = await response.Content.ReadFromJsonAsync<{pascal}{opPascal}WireResponse>(WebJsonOptions, timeout.Token).ConfigureAwait(false);");
            }
            lines.Add($"            return wireResponse is null");
            lines.Add($"                ? throw new {pascal}AdapterException(\"The {SyncNaming.EscapeLiteral(opKebab)} operation answered no response.\", \"{SyncNaming.EscapeLiteral(opKebab)}\")");
            lines.Add("                {");
            lines.Add("                    OutcomeUnknown = true,");
            lines.Add($"                    RequiresReconciliation = {reconcile},");
            lines.Add("                }");

            if (operation.Outcomes is { } outcomeCases)
            {
                lines.Add("                : wireResponse.Outcome switch");
                lines.Add("                {");

                foreach (var outcomeCase in outcomeCases)
                {
                    var caseCode = Naming.Kebab(outcomeCase.Name);
                    var caseTypeName = OutcomeCaseTypeNameOf(pascal, operation, outcomeCase);
                    lines.Add($"                    \"{SyncNaming.EscapeLiteral(caseCode)}\" => new {caseTypeName}({MappingOf(outcomeCase.Fields, "wireResponse", outcomeCase.Fields, caseTypeName, usings)}),");
                }

                lines.Add($"                    _ => throw new {pascal}AdapterException(\"The {SyncNaming.EscapeLiteral(opKebab)} operation answered an unknown outcome.\", \"{SyncNaming.EscapeLiteral(opKebab)}\")");
                lines.Add("                    {");
                lines.Add("                        OutcomeUnknown = true,");
                lines.Add($"                        RequiresReconciliation = {reconcile},");
                lines.Add("                    },");
                lines.Add("                };");
            }
            else
            {
                lines.Add($"                : new {pascal}{opPascal}Response({MappingOf(operation.WireResponseFields ?? [], "wireResponse", operation.ResponseFields, $"{pascal}{opPascal}Response", usings)});");
            }
        }

        lines.Add("        }");
        lines.Add("        catch (OperationCanceledException exception)");
        lines.Add("        {");
        lines.Add($"            throw new {pascal}AdapterException(\"The {SyncNaming.EscapeLiteral(opKebab)} operation outcome is unknown.\", \"{SyncNaming.EscapeLiteral(opKebab)}\", exception)");
        lines.Add("            {");
        lines.Add("                OutcomeUnknown = true,");
        lines.Add($"                RequiresReconciliation = {reconcile},");
        lines.Add("            };");
        lines.Add("        }");
        lines.Add("        catch (HttpRequestException exception)");
        lines.Add("        {");
        lines.Add($"            throw new {pascal}AdapterException(\"The {SyncNaming.EscapeLiteral(opKebab)} operation outcome is unknown.\", \"{SyncNaming.EscapeLiteral(opKebab)}\", exception)");
        lines.Add("            {");
        lines.Add("                OutcomeUnknown = true,");
        lines.Add($"                RequiresReconciliation = {reconcile},");
        lines.Add("                StatusCode = exception.StatusCode is { } status ? (int)status : null,");
        lines.Add("            };");
        lines.Add("        }");
        lines.Add("    }");
    }

    /// <summary>The wire value parts placing every request field of one operation in the query string or the route path: one escaped &lt;name&gt;=&lt;value&gt; part per field for a query, one escaped value part per field for a path, in record order.</summary>
    /// <param name="operation">The operation whose request fields are placed.</param>
    /// <param name="placement">The placement the parts serve: query or path.</param>
    /// <returns>The generated expression parts, in field order.</returns>
    private static List<string> WireValuePartsOf(ExternalOperation operation, string placement)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var parts = new List<string>();

        foreach (var field in operation.RequestFields)
        {
            var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var value = $"Uri.EscapeDataString(Convert.ToString(request.{SyncNaming.EscapeIdentifier(property)}, System.Globalization.CultureInfo.InvariantCulture) ?? \"\")";
            parts.Add(string.Equals(placement, "query", StringComparison.Ordinal)
                ? $"\"{SyncNaming.EscapeLiteral(SyncNaming.Camel(field.Name))}=\" + {value}"
                : value);
        }

        return parts;
    }

    /// <summary>Adds the explicit status mappings of one operation after the response arrives: a return-null mapping returns, a mapping naming a declared outcome case returns that case with default field values, and every other mapping throws the adapter exception with the answered status code. Unmapped statuses keep the success check that follows.</summary>
    /// <param name="lines">The file lines being built.</param>
    /// <param name="system">The external system the operation belongs to.</param>
    /// <param name="operation">The operation whose status mappings render.</param>
    private static void AddOnStatusMappings(List<string> lines, ExternalSystem system, ExternalOperation operation)
    {
        var pascal = system.Pascal;
        var opKebab = Naming.Kebab(operation.Name);

        if (operation.OnStatus is { Count: > 0 } mappings)
        {
            foreach (var mapping in mappings)
            {
                var code = mapping.StatusCode.ToString(CultureInfo.InvariantCulture);
                lines.Add($"            if ((int)response.StatusCode == {code})");
                lines.Add("            {");

                if (string.Equals(mapping.Action, "return-null", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add(operation.HasResponse ? "                return null;" : "                return;");
                }
                else if (operation.Outcomes is { } cases
                    && cases.FirstOrDefault(candidate => string.Equals(Naming.Kebab(candidate.Name), Naming.Kebab(mapping.Action), StringComparison.Ordinal)) is { } outcomeCase)
                {
                    var caseTypeName = OutcomeCaseTypeNameOf(pascal, operation, outcomeCase);
                    var arguments = string.Join(", ", outcomeCase.Fields.Select(field => DefaultValueOf(field.CSharpType)));
                    lines.Add($"                return new {caseTypeName}({arguments});");
                }
                else
                {
                    lines.Add($"                throw new {pascal}AdapterException(\"The {SyncNaming.EscapeLiteral(opKebab)} operation answered status {code} ({SyncNaming.EscapeLiteral(mapping.Action)}).\", \"{SyncNaming.EscapeLiteral(opKebab)}\")");
                    lines.Add("                {");
                    lines.Add($"                    StatusCode = {code},");
                    lines.Add("                };");
                }

                lines.Add("            }");
            }
        }

        lines.Add("            response.EnsureSuccessStatusCode();");
    }

    /// <summary>The default constructor argument of one outcome case field answered by a status mapping: default for a value type or nullable field, and the null-forgiving default for a reference field.</summary>
    /// <param name="csharpType">The field type as written.</param>
    /// <returns>The default argument expression.</returns>
    private static string DefaultValueOf(string csharpType)
    {
        var core = csharpType.TrimEnd('?');
        var valueTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "bool", "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "float", "double",
            "decimal", "char", "DateTime", "DateOnly", "TimeOnly", "Guid", "TimeSpan", "Money",
        };

        return csharpType.EndsWith('?') || valueTypes.Contains(core) || core.EndsWith("Id", StringComparison.Ordinal)
            ? "default"
            : "default!";
    }

    /// <summary>The positional property accesses mapping one record onto the record of the same field order: each source property in field order, comma-separated.</summary>
    /// <param name="fields">The fields of the source record, in record order.</param>
    /// <param name="source">The source value name, such as request or wireResponse.</param>
    /// <param name="targetFields">Optional target record fields for recursively mapping nested wire and port models.</param>
    /// <param name="targetOwnerTypeName">Optional standalone target type name used to derive flattened nested model names at arbitrary depth.</param>
    /// <param name="usings">Optional using set augmented with System.Linq when mapping nested lists.</param>
    /// <param name="depth">Nesting depth used to name lambda item variables uniquely.</param>
    /// <returns>The comma-separated property accesses, or an empty string for a fieldless record.</returns>
    private static string MappingOf(
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string source,
        IReadOnlyList<DomainEventsRenderer.DomainEventField>? targetFields = null,
        string? targetOwnerTypeName = null,
        SortedSet<string>? usings = null,
        int depth = 0)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var accesses = new List<string>();

        for (var index = 0; index < fields.Count; index++)
        {
            var field = fields[index];
            var target = targetFields is not null && index < targetFields.Count ? targetFields[index] : null;
            var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);
            var expr = $"{source}.{property}";

            if (target is not null
                && targetOwnerTypeName is { Length: > 0 }
                && field.NestedFields is { Count: > 0 } sourceNested
                && target.NestedFields is { Count: > 0 } targetNested
                && target.NestedTypeName is { Length: > 0 } targetNestedName)
            {
                var standalone = StandaloneTypeNameOf(targetOwnerTypeName, targetNestedName);
                var isNullable = target.CSharpType.EndsWith('?');
                var rawTargetType = isNullable ? target.CSharpType[..^1] : target.CSharpType;
                var itemVar = depth == 0 ? "item" : $"item{depth}";

                if (rawTargetType.StartsWith("IReadOnlyList<", StringComparison.Ordinal) && rawTargetType.EndsWith('>'))
                {
                    usings?.Add("System.Linq");
                    var inner = MappingOf(sourceNested, itemVar, targetNested, standalone, usings, depth + 1);
                    expr = isNullable
                        ? $"{expr}?.Select({itemVar} => new {standalone}({inner})).ToList()"
                        : $"{expr}.Select({itemVar} => new {standalone}({inner})).ToList()";
                }
                else
                {
                    var inner = MappingOf(sourceNested, isNullable ? itemVar : expr, targetNested, standalone, usings, depth + 1);
                    expr = isNullable
                        ? $"{expr} is {{ }} {itemVar} ? new {standalone}({inner}) : null"
                        : $"new {standalone}({inner})";
                }
            }

            accesses.Add(expr);
        }

        return string.Join(", ", accesses);
    }

    /// <summary>The property name of the deduplication key field of one operation request, or null when the request declares none.</summary>
    /// <param name="operation">The operation whose request fields are read.</param>
    /// <returns>The deduplication key property name, or null.</returns>
    private static string? DeduplicationKeyPropertyOf(ExternalOperation operation)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);

        foreach (var field in operation.RequestFields)
        {
            var property = SyncNaming.UniqueName(SyncNaming.SanitizeConstName(field.Name), taken);

            if (string.Equals(property, "DeduplicationKey", StringComparison.OrdinalIgnoreCase))
            {
                return property;
            }
        }

        return null;
    }

    /// <summary>
    ///     Collects the generated port, model, options, exception, registration, adapter,
    ///     wire model, and port stub files of every module-owned external-system record:
    ///     receive operations never generate a port method, and a typed receive operation
    ///     with no declared handler mapping, an untyped send operation,
    ///     a duplicate operation name, a year or month timeout, and a dedupe-key operation
    ///     without a deduplicationKey field each record a sync error while typed siblings
    ///     still generate. Two systems of one module that map to the same port interface or the
    ///     same capability stem record a sync error and the later system generates nothing, and a
    ///     port stub whose module unit-test project file is missing while other test projects stand
    ///     under the tests folder does not generate. A custom-transport system emits no wire model, adapter,
    ///     registration, or adapter exception, takes scalar port arguments when every
    ///     request field is scalar, and emits its port stub in Support/Ports
    ///     independently of any hand-written adapter. A product-level system outside every module folder and a
    ///     system a hand-written port or HTTP JSON implementation already serves are
    ///     skipped silently with every file they would have rendered, unless the active
    ///     build bypasses suppression, in which case an audit entry records each skip.
    ///     A hand-written model, outcome base, outcome case, or nested record file
    ///     suppresses only its own generated file.
    /// </summary>
    /// <param name="model">The built project model holding the external-system records.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    internal static void Collect(ProjectModel model, SyncTarget target, List<SyncPlan.SyncedFile> files, List<string> errors)
    {
        var bypassSuppression = SyncPlan.CurrentOptions.BypassSuppression;
        var (scanCache, scanSnapshot) = GetScanCache(model);
        var portOwners = new Dictionary<string, string>(StringComparer.Ordinal);
        var stemOwners = new Dictionary<string, (string PortName, string RecordId)>(StringComparer.Ordinal);

        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.ExternalSystem && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);

            if (record.Module is null || !SyncPlan.MatchesModuleFilter(record.Module))
            {
                continue;
            }

            var transport = (record.Field(RecordFields.Transport) ?? "").Trim();

            if (transport.Length == 0)
            {
                transport = "http-json";
            }

            if (transport is not ("http-json" or "custom"))
            {
                errors.Add($"External system '{record.Id}' declares transport '{transport}', which is not http-json or custom, so no files generate for it.");
                continue;
            }

            var isCustom = string.Equals(transport, "custom", StringComparison.Ordinal);
            string portName;

            try
            {
                portName = PortNameOf(pascal, transport);
            }
            catch (ArgumentException exception)
            {
                errors.Add($"External system '{record.Id}' declares an invalid port name: {exception.Message} So no files generate for it.");
                continue;
            }

            var module = record.Module;
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var operations = TypedOperationsOf(record, pascal, errors, isCustom);
            ValidateErasure(record, operations, errors);

            if (operations.Count == 0)
            {
                continue;
            }

            var stem = CapabilityStemOf(portName);
            var portKey = module + "|" + portName;
            var stemKey = module + "|" + stem;

            if (portOwners.TryGetValue(portKey, out var portOwner))
            {
                errors.Add($"External system '{record.Id}' maps to port interface 'I{portName}' in module '{module}', which external system '{portOwner}' already declares, so no files generate for it.");
                continue;
            }

            if (stemOwners.TryGetValue(stemKey, out var stemOwner))
            {
                errors.Add($"External system '{record.Id}' maps to port capability stem '{stem}' in module '{module}', which port '{stemOwner.PortName}' of external system '{stemOwner.RecordId}' already declares, so no files generate for it.");
                continue;
            }

            portOwners.Add(portKey, record.Id);
            stemOwners.Add(stemKey, (portName, record.Id));

            var (clientName, sectionName, resilience, auth, retry) = HttpClientOf(record, pascal, errors);
            var (adapterExists, adapterFile) = HandWrittenAdapterFacts(
                scanCache,
                scanSnapshot,
                Path.Combine(moduleFolder, "Infrastructure", portName),
                pascal + "Adapter");
            var system = new ExternalSystem(
                record.Id,
                name,
                module,
                record.Field(RecordFields.Summary) ?? record.Title,
                operations,
                clientName,
                sectionName,
                resilience,
                transport,
                Auth: auth,
                Retry: retry);
            var suppressor = isCustom
                ? HandWrittenInterfaceFacts(scanCache, scanSnapshot, moduleFolder, portName)
                : HandWrittenPortFacts(scanCache, scanSnapshot, moduleFolder, portName);
            var emitPortSet = !suppressor.Suppressed || bypassSuppression;
            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var portsNamespace = moduleNamespace + ".Ports." + portName;
            var infrastructureNamespace = moduleNamespace + ".Infrastructure." + portName;
            var portsFolder = Path.Combine(moduleFolder, "Ports", portName);
            var infrastructureFolder = Path.Combine(moduleFolder, "Infrastructure", portName);

            if (!emitPortSet)
            {
                RecordAudit(
                    model,
                    target.Kind,
                    module,
                    record.Id,
                    Path.Combine(portsFolder, $"I{portName}.generated.cs"),
                    "suppressed",
                    suppressor.File,
                    suppressor.Trigger,
                    $"Hand-written port of {record.Id} suppresses generation.");
                RecordSuppressedPortSiblings(
                    model,
                    target.Kind,
                    module,
                    system,
                    pascal,
                    portName,
                    isCustom,
                    operations,
                    moduleFolder,
                    portsFolder,
                    infrastructureFolder,
                    suppressor.File,
                    suppressor.Trigger);
            }

            if (emitPortSet)
            {
                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(portsFolder, $"I{portName}.generated.cs"),
                    RenderPortDotnet(system, portsNamespace)));

                var portsModelsFolder = Path.Combine(portsFolder, "Models");
                var infrastructureModelsFolder = Path.Combine(infrastructureFolder, "Models");

                foreach (var operation in operations)
                {
                    var opPascal = operation.Pascal;
                    var opKebab = Naming.Kebab(operation.Name);
                    AddModelFiles(
                        files,
                        model,
                        target,
                        module,
                        record.Id,
                        portsModelsFolder,
                        $"{pascal}{opPascal}Request",
                        $"The request of the {opKebab} operation of the {system.Kebab} external system.",
                        operation.RequestFields,
                        portsNamespace + ".Models",
                        bypassSuppression);

                    if (operation.Outcomes is not null)
                    {
                        AddOutcomeFiles(
                            files,
                            model,
                            target,
                            module,
                            record.Id,
                            portsModelsFolder,
                            system,
                            operation,
                            portsNamespace + ".Models",
                            bypassSuppression);
                    }
                    else if (operation.ResponseFields is not null)
                    {
                        AddModelFiles(
                            files,
                            model,
                            target,
                            module,
                            record.Id,
                            portsModelsFolder,
                            $"{pascal}{opPascal}Response",
                            $"The response of the {opKebab} operation of the {system.Kebab} external system.",
                            operation.ResponseFields,
                            portsNamespace + ".Models",
                            bypassSuppression);
                    }

                    if (!isCustom)
                    {
                        AddModelFiles(
                            files,
                            model,
                            target,
                            module,
                            record.Id,
                            infrastructureModelsFolder,
                            $"{pascal}{opPascal}WireRequest",
                            $"The wire request of the {opKebab} operation of the {system.Kebab} external system.",
                            operation.WireRequestFields,
                            infrastructureNamespace + ".Models",
                            bypassSuppression);

                        if (operation.WireResponseFields is not null)
                        {
                            AddModelFiles(
                                files,
                                model,
                                target,
                                module,
                                record.Id,
                                infrastructureModelsFolder,
                                $"{pascal}{opPascal}WireResponse",
                                $"The wire response of the {opKebab} operation of the {system.Kebab} external system.",
                                operation.WireResponseFields,
                                infrastructureNamespace + ".Models",
                                bypassSuppression);
                        }
                    }
                }

                files.Add(new SyncPlan.SyncedFile(
                    Path.Combine(infrastructureFolder, $"{pascal}AdapterOptions.generated.cs"),
                    RenderAdapterOptionsDotnet(system, infrastructureNamespace)));

                if (!isCustom)
                {
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(infrastructureFolder, $"{pascal}AdapterException.generated.cs"),
                        RenderAdapterExceptionDotnet(system, infrastructureNamespace)));
                    files.Add(new SyncPlan.SyncedFile(
                        Path.Combine(infrastructureFolder, $"{pascal}HttpClientRegistration.generated.cs"),
                        RenderHttpClientRegistrationDotnet(system, infrastructureNamespace)));

                    if (!adapterExists || bypassSuppression)
                    {
                        files.Add(new SyncPlan.SyncedFile(
                            Path.Combine(infrastructureFolder, $"{pascal}Adapter.generated.cs"),
                            RenderAdapterDotnet(system, infrastructureNamespace)));
                    }
                    else
                    {
                        RecordAudit(
                            model,
                            target.Kind,
                            module,
                            record.Id,
                            Path.Combine(infrastructureFolder, $"{pascal}Adapter.generated.cs"),
                            "suppressed",
                            adapterFile,
                            "file-name",
                            $"Hand-written {pascal}Adapter suppresses the generated adapter.");
                    }
                }
            }

            if (emitPortSet || isCustom)
            {
                var stubFolder = StubFolderOf(model.Config.Root, moduleFolder, portName);
                var stubPath = Path.Combine(stubFolder, $"{pascal}PortStub.generated.cs");
                var handStub = Path.Combine(stubFolder, $"{pascal}PortStub.cs");

                if (!PortStubProjectMissing(stubFolder))
                {
                    if (File.Exists(handStub) && !SyncPlan.IsDeletedPath(handStub) && !bypassSuppression)
                    {
                        RecordAudit(
                            model,
                            target.Kind,
                            module,
                            record.Id,
                            stubPath,
                            "suppressed",
                            handStub,
                            "file-name",
                            $"Hand-written {pascal}PortStub suppresses the generated port stub.");
                    }
                    else
                    {
                        files.Add(new SyncPlan.SyncedFile(
                            stubPath,
                            RenderPortStubDotnet(system, StubNamespaceOf(moduleNamespace, portName))));
                    }
                }
            }
        }
    }

    /// <summary>Records one suppressed sibling file of a suppressed port set in the active sync audit sink, naming the hand-written port suppressor.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The external-system identifier.</param>
    /// <param name="folder">The folder the suppressed generated file lands in.</param>
    /// <param name="typeName">The standalone type name, matching the generated file stem.</param>
    /// <param name="suppressorFile">The absolute hand-written port suppressor path.</param>
    /// <param name="suppressorTrigger">The suppression trigger of the port suppressor.</param>
    private static void RecordSuppressedSibling(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string folder,
        string typeName,
        string? suppressorFile,
        string? suppressorTrigger) =>
        RecordAudit(
            model,
            kind,
            module,
            recordId,
            Path.Combine(folder, typeName + ".generated.cs"),
            "suppressed",
            suppressorFile,
            suppressorTrigger,
            $"Hand-written port suppresses the generated {typeName}.");

    /// <summary>Records the suppressed entries of one model and of every nested part file the model fields carry, in the same Models folder.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The external-system identifier.</param>
    /// <param name="folder">The Models folder the generated files land in.</param>
    /// <param name="typeName">The model type name.</param>
    /// <param name="fields">The typed fields the model carries, in record order.</param>
    /// <param name="suppressorFile">The absolute hand-written port suppressor path.</param>
    /// <param name="suppressorTrigger">The suppression trigger of the port suppressor.</param>
    private static void RecordSuppressedModelSiblings(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string folder,
        string typeName,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string? suppressorFile,
        string? suppressorTrigger)
    {
        RecordSuppressedSibling(model, kind, module, recordId, folder, typeName, suppressorFile, suppressorTrigger);

        foreach (var part in NestedPartsOf(fields, typeName))
        {
            RecordSuppressedSibling(model, kind, module, recordId, folder, part.TypeName, suppressorFile, suppressorTrigger);
        }
    }

    /// <summary>Records a suppressed audit entry for every sibling file the port set would have generated when a hand-written port suppresses the set: the operation models, the wire models, the adapter options, and on a non-custom transport the adapter exception, the HTTP client registration, the adapter, and the port stub.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="system">The external system whose port set is suppressed.</param>
    /// <param name="pascal">The system name in PascalCase.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <param name="isCustom">Whether the system renders with custom transport, which generates no wire models, adapter, or stub suppression entry.</param>
    /// <param name="operations">The generated typed send operations of the system.</param>
    /// <param name="moduleFolder">The resolved folder of the system's module.</param>
    /// <param name="portsFolder">The Ports folder of the port.</param>
    /// <param name="infrastructureFolder">The Infrastructure folder of the port.</param>
    /// <param name="suppressorFile">The absolute hand-written port suppressor path.</param>
    /// <param name="suppressorTrigger">The suppression trigger of the port suppressor.</param>
    private static void RecordSuppressedPortSiblings(
        ProjectModel model,
        string kind,
        string module,
        ExternalSystem system,
        string pascal,
        string portName,
        bool isCustom,
        IReadOnlyList<ExternalOperation> operations,
        string moduleFolder,
        string portsFolder,
        string infrastructureFolder,
        string? suppressorFile,
        string? suppressorTrigger)
    {
        var portsModelsFolder = Path.Combine(portsFolder, "Models");
        var infrastructureModelsFolder = Path.Combine(infrastructureFolder, "Models");

        foreach (var operation in operations)
        {
            var opPascal = operation.Pascal;
            RecordSuppressedModelSiblings(
                model, kind, module, system.RecordId, portsModelsFolder,
                $"{pascal}{opPascal}Request", operation.RequestFields, suppressorFile, suppressorTrigger);

            if (operation.Outcomes is not null)
            {
                RecordSuppressedSibling(
                    model, kind, module, system.RecordId, portsModelsFolder,
                    operation.ResponseTypeOf(system.Pascal), suppressorFile, suppressorTrigger);

                foreach (var outcomeCase in operation.Outcomes)
                {
                    RecordSuppressedModelSiblings(
                        model, kind, module, system.RecordId, portsModelsFolder,
                        OutcomeCaseTypeNameOf(system.Pascal, operation, outcomeCase), outcomeCase.Fields, suppressorFile, suppressorTrigger);
                }
            }
            else if (operation.ResponseFields is not null)
            {
                RecordSuppressedModelSiblings(
                    model, kind, module, system.RecordId, portsModelsFolder,
                    $"{pascal}{opPascal}Response", operation.ResponseFields, suppressorFile, suppressorTrigger);
            }

            if (!isCustom)
            {
                RecordSuppressedModelSiblings(
                    model, kind, module, system.RecordId, infrastructureModelsFolder,
                    $"{pascal}{opPascal}WireRequest", operation.WireRequestFields, suppressorFile, suppressorTrigger);

                if (operation.WireResponseFields is not null)
                {
                    RecordSuppressedModelSiblings(
                        model, kind, module, system.RecordId, infrastructureModelsFolder,
                        $"{pascal}{opPascal}WireResponse", operation.WireResponseFields, suppressorFile, suppressorTrigger);
                }
            }
        }

        RecordSuppressedSibling(
            model, kind, module, system.RecordId, infrastructureFolder,
            $"{pascal}AdapterOptions", suppressorFile, suppressorTrigger);

        if (!isCustom)
        {
            RecordSuppressedSibling(
                model, kind, module, system.RecordId, infrastructureFolder,
                $"{pascal}AdapterException", suppressorFile, suppressorTrigger);
            RecordSuppressedSibling(
                model, kind, module, system.RecordId, infrastructureFolder,
                $"{pascal}HttpClientRegistration", suppressorFile, suppressorTrigger);
            RecordSuppressedSibling(
                model, kind, module, system.RecordId, infrastructureFolder,
                $"{pascal}Adapter", suppressorFile, suppressorTrigger);

            var stubFolder = StubFolderOf(model.Config.Root, moduleFolder, portName);

            if (!PortStubProjectMissing(stubFolder))
            {
                RecordSuppressedSibling(
                    model, kind, module, system.RecordId, stubFolder,
                    $"{pascal}PortStub", suppressorFile, suppressorTrigger);
            }
        }
    }

    /// <summary>Adds one generated single-type file unless a hand-written file of the same type name stands in the same folder, in which case only that generated file is suppressed and the suppression is audited.</summary>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The external-system identifier.</param>
    /// <param name="folder">The Models folder the generated file lands in.</param>
    /// <param name="typeName">The standalone type name, matching the generated file stem.</param>
    /// <param name="content">The generated file text with LF line endings.</param>
    /// <param name="bypassSuppression">When true, render the file even when a hand-written file of the same name exists.</param>
    private static void AddGeneratedFile(
        List<SyncPlan.SyncedFile> files,
        ProjectModel model,
        SyncTarget target,
        string module,
        string recordId,
        string folder,
        string typeName,
        string content,
        bool bypassSuppression)
    {
        var handWrittenPath = Path.Combine(folder, typeName + ".cs");
        var generatedPath = Path.Combine(folder, typeName + ".generated.cs");

        if (!bypassSuppression && File.Exists(handWrittenPath) && !SyncPlan.IsDeletedPath(handWrittenPath))
        {
            RecordAudit(
                model,
                target.Kind,
                module,
                recordId,
                generatedPath,
                "suppressed",
                handWrittenPath,
                "file-name",
                $"Hand-written {typeName} suppresses the generated {typeName}.");
            return;
        }

        files.Add(new SyncPlan.SyncedFile(generatedPath, content));
    }

    /// <summary>Adds the generated file of one model and one standalone generated file per nested record the model fields carry, recursively, in the same Models folder and namespace, each suppressed only by its own hand-written file.</summary>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The external-system identifier.</param>
    /// <param name="folder">The Models folder the generated files land in.</param>
    /// <param name="typeName">The model type name, such as TextGatewayChargeRequest.</param>
    /// <param name="summary">The meaning the record states for the model.</param>
    /// <param name="fields">The typed fields the model carries, in record order.</param>
    /// <param name="namespace">The C# namespace of the synced models, including the Models folder.</param>
    /// <param name="bypassSuppression">When true, render files even when hand-written files of the same names exist.</param>
    private static void AddModelFiles(
        List<SyncPlan.SyncedFile> files,
        ProjectModel model,
        SyncTarget target,
        string module,
        string recordId,
        string folder,
        string typeName,
        string summary,
        IReadOnlyList<DomainEventsRenderer.DomainEventField> fields,
        string @namespace,
        bool bypassSuppression)
    {
        AddGeneratedFile(
            files,
            model,
            target,
            module,
            recordId,
            folder,
            typeName,
            RenderModelDotnet(summary, typeName, fields, @namespace, model, target, recordId),
            bypassSuppression);

        foreach (var part in NestedPartsOf(fields, typeName))
        {
            AddGeneratedFile(
                files,
                model,
                target,
                module,
                recordId,
                folder,
                part.TypeName,
                RenderModelDotnet(part.Meaning, part.TypeName, part.Fields, @namespace, model, target, recordId),
                bypassSuppression);
        }
    }

    /// <summary>Adds the generated outcome base file, one standalone generated file per outcome case, and one standalone generated file per nested payload record of each case, in the same Models folder and namespace, each suppressed only by its own hand-written file.</summary>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The external-system identifier.</param>
    /// <param name="folder">The Models folder the generated files land in.</param>
    /// <param name="system">The external system the outcome union belongs to.</param>
    /// <param name="operation">The operation whose record states the outcome cases.</param>
    /// <param name="namespace">The C# namespace of the synced outcome models, including the Models folder.</param>
    /// <param name="bypassSuppression">When true, render files even when hand-written files of the same names exist.</param>
    private static void AddOutcomeFiles(
        List<SyncPlan.SyncedFile> files,
        ProjectModel model,
        SyncTarget target,
        string module,
        string recordId,
        string folder,
        ExternalSystem system,
        ExternalOperation operation,
        string @namespace,
        bool bypassSuppression)
    {
        var baseTypeName = operation.ResponseTypeOf(system.Pascal);
        AddGeneratedFile(
            files,
            model,
            target,
            module,
            recordId,
            folder,
            baseTypeName,
            RenderOutcomesDotnet(system, operation, @namespace, model, target),
            bypassSuppression);

        foreach (var outcomeCase in operation.Outcomes ?? [])
        {
            var caseTypeName = OutcomeCaseTypeNameOf(system.Pascal, operation, outcomeCase);
            AddGeneratedFile(
                files,
                model,
                target,
                module,
                recordId,
                folder,
                caseTypeName,
                RenderOutcomeCaseDotnet(system, operation, outcomeCase, @namespace, model, target),
                bypassSuppression);

            foreach (var part in NestedPartsOf(outcomeCase.Fields, caseTypeName))
            {
                AddGeneratedFile(
                    files,
                    model,
                    target,
                    module,
                    recordId,
                    folder,
                    part.TypeName,
                    RenderModelDotnet(part.Meaning, part.TypeName, part.Fields, @namespace, model, target, recordId),
                    bypassSuppression);
            }
        }
    }

    /// <summary>The generated typed send operations of one external-system record, in record order: receive operations generate no port method, a typed receive operation with no handler mapping records a sync error, and each untyped send operation, duplicate normalized operation name, inexact timeout, and dedupe-key operation without a deduplicationKey field records a sync error and generates no method.</summary>
    /// <param name="record">The external-system record holding the operations.</param>
    /// <param name="pascal">The system name in PascalCase.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="isCustom">Whether the system renders with custom transport, which takes scalar port arguments.</param>
    /// <returns>The generated typed send operations.</returns>
    private static List<ExternalOperation> TypedOperationsOf(Record record, string pascal, List<string> errors, bool isCustom = false)
    {
        var operations = new List<ExternalOperation>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in record.Objects(RecordFields.Operations))
        {
            var name = TextOf(entry, RecordFields.Name);

            if (name.Length == 0)
            {
                continue;
            }

            var opPascal = SyncNaming.ModulePascal(name);

            if (!seen.Add(opPascal))
            {
                errors.Add($"External system '{record.Id}' declares the operation name '{name}' more than once after normalization to '{opPascal}', so only the first operation generates.");
                continue;
            }

            var isReceive = string.Equals(TextOf(entry, RecordFields.Direction), "receive", StringComparison.Ordinal)
                || string.Equals(TextOf(entry, RecordFields.Kind), "receive", StringComparison.Ordinal);

            if (isReceive)
            {
                ReportUnhandledReceive(record, entry, name, errors);
                continue;
            }

            if (!string.Equals(TextOf(entry, RecordFields.Direction), "send", StringComparison.Ordinal))
            {
                continue;
            }

            var requestNodes = ArrayOf(entry, "request");
            var hasProseResponse = entry.TryGetProperty("response", out var responseNode)
                && responseNode.ValueKind == JsonValueKind.String;
            var requestFields = DomainEventsRenderer.FieldsOf(requestNodes, pascal + opPascal + "Request");
            var outcomes = OutcomesOf(entry, record.Id, pascal, opPascal, name, errors, out var outcomesInvalid, out var outcomeCaseNodes);

            if (outcomesInvalid)
            {
                continue;
            }

            var responseNodesForCheck = ArrayOf(entry, "response");

            if (outcomes is not null && (hasProseResponse || responseNodesForCheck.Count > 0))
            {
                errors.Add($"External system '{record.Id}' operation '{name}' declares both returns outcomes and a response, so no port method can be generated for it.");
                continue;
            }

            if (requestFields.Count == 0 || (hasProseResponse && outcomes is null))
            {
                errors.Add($"External system '{record.Id}' operation '{name}' is a send operation without typed request and response fields, so no port method can be generated for it.");
                continue;
            }

            var timeout = TextOf(entry, RecordFields.Timeout);

            if (!TryParseDurationTicks(timeout, out var ticks, out var yearOrMonth))
            {
                errors.Add(yearOrMonth
                    ? $"External system '{record.Id}' operation '{name}' timeout '{timeout}' names a year or month, which has no exact TimeSpan length."
                    : $"External system '{record.Id}' operation '{name}' timeout '{timeout}' is not a valid ISO 8601 duration with an exact TimeSpan length.");
                continue;
            }

            var onUnknown = TextOf(entry, RecordFields.OnUnknown);
            var probe = new ExternalOperation(name, "send", timeout, onUnknown, requestFields, null, requestFields, null, ticks);

            if (string.Equals(onUnknown, "dedupe-key", StringComparison.Ordinal) && DeduplicationKeyPropertyOf(probe) is null)
            {
                errors.Add($"External system '{record.Id}' operation '{name}' handles an unknown outcome as dedupe-key but declares no deduplicationKey request field.");
                continue;
            }

            var responseNodes = ArrayOf(entry, "response");
            var hasTypedResponse = responseNodes.Count > 0;
            var scalarArguments = isCustom && requestFields.Count > 0 && requestFields.All(IsScalarField);
            List<DomainEventsRenderer.DomainEventField>? wireResponseFields = null;

            if (outcomes is not null)
            {
                wireResponseFields = WireOutcomeFieldsOf(outcomeCaseNodes, pascal + opPascal + "WireResponse", record.Id, name, errors, out var wireInvalid);

                if (wireInvalid)
                {
                    continue;
                }
            }
            else if (hasTypedResponse)
            {
                wireResponseFields = DomainEventsRenderer.FieldsOf(responseNodes, pascal + opPascal + "WireResponse");
            }

            if (!TryPlacementOf(entry, record.Id, name, errors, out var placement))
            {
                continue;
            }

            var envelope = TextOf(entry, RecordFields.Envelope);

            if (envelope.Length > 0 && !EnvelopePattern.IsMatch(envelope))
            {
                errors.Add($"External system '{record.Id}' operation '{name}' declares envelope '{envelope}', which is not a JSON property name, so no port method can be generated for it.");
                continue;
            }

            var onStatus = OnStatusOf(entry, record.Id, name, errors, out var onStatusInvalid);

            if (onStatusInvalid)
            {
                continue;
            }

            operations.Add(new ExternalOperation(
                name,
                "send",
                timeout,
                onUnknown,
                requestFields,
                outcomes is null && hasTypedResponse ? DomainEventsRenderer.FieldsOf(responseNodes, pascal + opPascal + "Response") : null,
                DomainEventsRenderer.FieldsOf(requestNodes, pascal + opPascal + "WireRequest"),
                wireResponseFields,
                ticks,
                outcomes,
                scalarArguments,
                placement,
                envelope,
                onStatus));
        }

        return operations;
    }

    /// <summary>The JSON property name shape an envelope states: a letter or underscore followed by letters, digits, underscores, or hyphens.</summary>
    private static readonly Regex EnvelopePattern = new(
        @"^[A-Za-z_][A-Za-z0-9_-]*$",
        RegexOptions.CultureInvariant);

    /// <summary>The handler or webhook mapping member names a receive operation can declare to name the surface that handles its arrivals.</summary>
    private static readonly string[] ReceiveHandlerMembers =
        ["handler", "handledBy", "webhook", "via", "entryPoint", "integrationEvent", "consumedBy", "customHandler"];

    /// <summary>Records a sync error for one receive operation that declares a typed payload shape but names no handler or webhook mapping: sync generates no inbound surface for it, so collecting it silently would lose the operation. A receive operation with no typed payload is a declarative arrival the port never sends, and a receive operation naming a handler mapping is handled outside the port; both generate nothing and record no error.</summary>
    /// <param name="record">The external-system record holding the operation.</param>
    /// <param name="entry">The operation entry object.</param>
    /// <param name="name">The operation name as written.</param>
    /// <param name="errors">The target error list.</param>
    private static void ReportUnhandledReceive(Record record, JsonElement entry, string name, List<string> errors)
    {
        var declaresHandler = ReceiveHandlerMembers.Any(member =>
            entry.TryGetProperty(member, out var value)
            && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            && !(value.ValueKind == JsonValueKind.String && (value.GetString() ?? "").Length == 0)
            && !(value.ValueKind == JsonValueKind.False));

        if (declaresHandler)
        {
            return;
        }

        var declaresTypedShape = ArrayOf(entry, "request").Count > 0
            || ArrayOf(entry, "response").Count > 0
            || (entry.TryGetProperty("returns", out var returns) && returns.ValueKind == JsonValueKind.Object)
            || TextOf(entry, RecordFields.Placement).Length > 0
            || TextOf(entry, RecordFields.Envelope).Length > 0
            || (entry.TryGetProperty(RecordFields.OnStatus, out var onStatus) && onStatus.ValueKind == JsonValueKind.Object);

        if (declaresTypedShape)
        {
            errors.Add($"External system '{record.Id}' operation '{name}' is a receive operation with typed fields but no declared handler or webhook mapping, so sync cannot generate its inbound surface; declare a handler mapping on the operation or remove its typed fields.");
        }
    }

    /// <summary>The wire placement of one operation: the stated placement normalized, with route read as path, or body when the record states none. An unknown placement records a sync error and refuses the operation.</summary>
    /// <param name="entry">The operation entry object.</param>
    /// <param name="recordId">The external-system identifier, for the error text.</param>
    /// <param name="name">The operation name as written.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="placement">The normalized placement when the read succeeds.</param>
    /// <returns>True when the placement generates; otherwise false.</returns>
    private static bool TryPlacementOf(JsonElement entry, string recordId, string name, List<string> errors, out string placement)
    {
        var stated = TextOf(entry, RecordFields.Placement).Trim();
        placement = "body";

        if (stated.Length == 0)
        {
            return true;
        }

        if (string.Equals(stated, "route", StringComparison.Ordinal))
        {
            placement = "path";
            return true;
        }

        if (stated is "body" or "query" or "path" or "header")
        {
            placement = stated;
            return true;
        }

        errors.Add($"External system '{recordId}' operation '{name}' declares placement '{stated}', which is not body, query, path, or header, so no port method can be generated for it.");
        return false;
    }

    /// <summary>The explicit HTTP status mappings of one operation entry, in record order. A mapping whose key is not a status code or whose action is empty records a sync error and refuses the operation.</summary>
    /// <param name="entry">The operation entry object.</param>
    /// <param name="recordId">The external-system identifier, for the error text.</param>
    /// <param name="name">The operation name as written.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="invalid">Whether a stated mapping refuses generation.</param>
    /// <returns>The status mappings in record order, or null when the record states none.</returns>
    private static List<ExternalStatusMapping>? OnStatusOf(JsonElement entry, string recordId, string name, List<string> errors, out bool invalid)
    {
        invalid = false;

        if (entry.ValueKind != JsonValueKind.Object
            || !entry.TryGetProperty(RecordFields.OnStatus, out var onStatus)
            || onStatus.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var mappings = new List<ExternalStatusMapping>();

        foreach (var member in onStatus.EnumerateObject())
        {
            var action = member.Value.ValueKind == JsonValueKind.String ? member.Value.GetString() ?? "" : "";

            if (!int.TryParse(member.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code) || code < 100 || code > 599 || action.Length == 0)
            {
                errors.Add($"External system '{recordId}' operation '{name}' declares onStatus mapping '{member.Name}': '{action}', which is not an HTTP status code with a declared action, so no port method can be generated for it.");
                invalid = true;
                return null;
            }

            mappings.Add(new ExternalStatusMapping(code, action));
        }

        return mappings.Count > 0 ? mappings : null;
    }

    /// <summary>The discriminated outcome cases of one operation entry when the record states <c>returns: outcomes</c>, or null when it states none: a returns object of another kind, a case list with no cases, and duplicate normalized case names each record a sync error and refuse the operation.</summary>
    /// <param name="entry">The operation entry object.</param>
    /// <param name="recordId">The external-system identifier, for the error text.</param>
    /// <param name="pascal">The system name in PascalCase.</param>
    /// <param name="opPascal">The operation name in PascalCase.</param>
    /// <param name="name">The operation name as written.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="invalid">Whether the entry declared an outcomes return that refuses generation.</param>
    /// <param name="caseNodes">The outcome case entry objects, in record order, for wire field derivation; empty when no outcomes return is declared.</param>
    /// <returns>The outcome cases in record order, or null.</returns>
    private static List<OutcomeCase>? OutcomesOf(
        JsonElement entry,
        string recordId,
        string pascal,
        string opPascal,
        string name,
        List<string> errors,
        out bool invalid,
        out List<JsonElement> caseNodes)
    {
        invalid = false;
        caseNodes = [];

        if (entry.ValueKind != JsonValueKind.Object
            || !entry.TryGetProperty("returns", out var returns)
            || returns.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!string.Equals(TextOf(returns, RecordFields.Kind), "outcomes", StringComparison.Ordinal))
        {
            errors.Add($"External system '{recordId}' operation '{name}' declares a returns kind other than outcomes, so no port method can be generated for it.");
            invalid = true;
            return null;
        }

        caseNodes = ArrayOf(returns, "cases");
        var caseNodesList = caseNodes;

        if (caseNodesList.Count == 0)
        {
            errors.Add($"External system '{recordId}' operation '{name}' declares returns outcomes with no cases, so no port method can be generated for it.");
            invalid = true;
            return null;
        }

        var cases = new List<OutcomeCase>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var baseName = pascal + opPascal + "Outcome";

        foreach (var caseNode in caseNodesList)
        {
            var caseName = TextOf(caseNode, RecordFields.Name);

            if (caseName.Length == 0)
            {
                continue;
            }

            var casePascal = SyncNaming.ModulePascal(caseName);

            if (!seen.Add(casePascal))
            {
                errors.Add($"External system '{recordId}' operation '{name}' declares the outcome case '{caseName}' more than once after normalization to '{casePascal}', so no port method can be generated for it.");
                invalid = true;
                return null;
            }

            var fieldNodes = ArrayOf(caseNode, RecordFields.Fields);
            cases.Add(new OutcomeCase(
                caseName,
                DomainEventsRenderer.FieldsOf(fieldNodes, baseName + "." + casePascal)));
        }

        if (cases.Count == 0)
        {
            errors.Add($"External system '{recordId}' operation '{name}' declares returns outcomes with no named cases, so no port method can be generated for it.");
            invalid = true;
            return null;
        }

        return cases;
    }

    /// <summary>The flat wire response fields of an outcomes operation: the outcome discriminator first, then every case field once in first-appearance order. Two cases carrying one field name with different types refuse the operation.</summary>
    /// <param name="caseNodes">The outcome case entry objects, in record order.</param>
    /// <param name="wireTypeName">The wire response type name the nested wire records qualify through.</param>
    /// <param name="recordId">The external-system identifier, for the error text.</param>
    /// <param name="name">The operation name as written.</param>
    /// <param name="errors">The target error list.</param>
    /// <param name="invalid">Whether a conflicting field name refused the operation.</param>
    /// <returns>The wire response fields.</returns>
    private static List<DomainEventsRenderer.DomainEventField> WireOutcomeFieldsOf(
        IReadOnlyList<JsonElement> caseNodes,
        string wireTypeName,
        string recordId,
        string name,
        List<string> errors,
        out bool invalid)
    {
        invalid = false;
        var unionNodes = new List<JsonElement>();
        var seenTypes = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var caseNode in caseNodes)
        {
            foreach (var node in ArrayOf(caseNode, RecordFields.Fields))
            {
                var fieldName = TextOf(node, RecordFields.Name);

                if (fieldName.Length == 0)
                {
                    continue;
                }

                var key = Naming.Kebab(fieldName);
                var shape = TextOf(node, RecordFields.Type) + "|" + TextOf(node, RecordFields.Identifies);

                if (seenTypes.TryGetValue(key, out var existingShape))
                {
                    if (!string.Equals(existingShape, shape, StringComparison.Ordinal))
                    {
                        errors.Add($"External system '{recordId}' operation '{name}' outcome cases declare field '{fieldName}' with conflicting types, so no port method can be generated for it.");
                        invalid = true;
                        return [];
                    }

                    continue;
                }

                seenTypes.Add(key, shape);
                unionNodes.Add(node);
            }
        }

        var fields = new List<DomainEventsRenderer.DomainEventField> { new("outcome", "string") };
        fields.AddRange(DomainEventsRenderer.FieldsOf(unionNodes, wireTypeName));
        return fields;
    }

    /// <summary>Records a sync error when the erasure of one external system routes through a call that names no generated typed send operation of the system.</summary>
    /// <param name="record">The external-system record holding the erasure.</param>
    /// <param name="operations">The generated typed send operations of the system.</param>
    /// <param name="errors">The target error list.</param>
    private static void ValidateErasure(Record record, IReadOnlyList<ExternalOperation> operations, List<string> errors)
    {
        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Erasure, out var erasure)
            || erasure.ValueKind != JsonValueKind.Object
            || !string.Equals(TextOf(erasure, RecordFields.Mode), "call", StringComparison.Ordinal))
        {
            return;
        }

        var operationRef = TextOf(erasure, RecordFields.Operation);
        var valid = false;
        var facetAt = operationRef.IndexOf('#');

        if (facetAt > 0 && facetAt + 1 < operationRef.Length
            && string.Equals(operationRef[..facetAt], record.Id, StringComparison.Ordinal))
        {
            var facet = operationRef[(facetAt + 1)..];
            valid = operations.Any(operation =>
                string.Equals(operation.Name, facet, StringComparison.Ordinal)
                || string.Equals(operation.Pascal, SyncNaming.ModulePascal(facet), StringComparison.Ordinal));
        }

        if (!valid)
        {
            errors.Add($"External system '{record.Id}' erasure mode call names operation '{operationRef}', which is not a generated typed send operation of this system.");
        }
    }

    /// <summary>The named HttpClient registration settings of one external-system record: the client name, the configuration section, the resilience setting, the stated authentication, and the stated retry settings, each defaulted from the system name or absent.</summary>
    /// <param name="record">The external-system record holding the optional httpClient object.</param>
    /// <param name="pascal">The system name in PascalCase.</param>
    /// <param name="errors">The target error list.</param>
    /// <returns>The client name, section name, resilience setting, authentication, and retry settings.</returns>
    private static (string ClientName, string SectionName, string Resilience, HttpClientAuth? Auth, HttpClientRetry? Retry) HttpClientOf(Record record, string pascal, List<string> errors)
    {
        var clientName = pascal;
        var sectionName = pascal;
        var resilience = "standard";
        HttpClientAuth? auth = null;
        HttpClientRetry? retry = null;

        if (record.Raw.ValueKind == JsonValueKind.Object
            && record.Raw.TryGetProperty("httpClient", out var httpClient)
            && httpClient.ValueKind == JsonValueKind.Object)
        {
            if (TextOf(httpClient, RecordFields.Name) is { Length: > 0 } named)
            {
                clientName = named;
            }

            if (TextOf(httpClient, "sectionName") is { Length: > 0 } section)
            {
                sectionName = section;
            }

            if (TextOf(httpClient, "resilience") is { Length: > 0 } setting)
            {
                resilience = setting;
            }

            auth = AuthOf(httpClient, record.Id, errors);
            retry = RetryOf(httpClient, record.Id, errors);
        }

        return (clientName, sectionName, resilience, auth, retry);
    }

    /// <summary>The HTTP client authentication one record states under <c>httpClient.auth</c>: the scheme, the stated header, the stated option property, and the stated secret setting. An unknown scheme records a sync error and generates no authentication.</summary>
    /// <param name="httpClient">The httpClient object of the record.</param>
    /// <param name="recordId">The external-system identifier, for the error text.</param>
    /// <param name="errors">The target error list.</param>
    /// <returns>The authentication, or null when the record states none or an unknown scheme.</returns>
    private static HttpClientAuth? AuthOf(JsonElement httpClient, string recordId, List<string> errors)
    {
        if (httpClient.ValueKind != JsonValueKind.Object
            || !httpClient.TryGetProperty(RecordFields.Auth, out var auth)
            || auth.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var scheme = TextOf(auth, "scheme").Trim();

        if (scheme is not ("bearer" or "api-key" or "basic" or "custom" or "hmac"))
        {
            errors.Add($"External system '{recordId}' declares httpClient.auth scheme '{scheme}', which is not bearer, api-key, basic, custom, or hmac, so no authentication generates for it.");
            return null;
        }

        var header = TextOf(auth, "header");
        var optionProperty = TextOf(auth, "optionProperty");
        var secretSetting = TextOf(auth, "secretSetting");

        return new HttpClientAuth(
            scheme,
            header.Length > 0 ? header : null,
            optionProperty.Length > 0 ? optionProperty : null,
            secretSetting.Length > 0 ? secretSetting : null);
    }

    /// <summary>The HTTP client retry settings one record states under <c>httpClient.retry</c>: the maximum attempts, the backoff from backoffMs or baseDelay in exact ticks, and the status codes a retry repeats for. An unreadable attempts count or backoff records a sync error and generates no retry settings.</summary>
    /// <param name="httpClient">The httpClient object of the record.</param>
    /// <param name="recordId">The external-system identifier, for the error text.</param>
    /// <param name="errors">The target error list.</param>
    /// <returns>The retry settings, or null when the record states none or an unreadable value.</returns>
    private static HttpClientRetry? RetryOf(JsonElement httpClient, string recordId, List<string> errors)
    {
        if (httpClient.ValueKind != JsonValueKind.Object
            || !httpClient.TryGetProperty(RecordFields.Retry, out var retry)
            || retry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        int? maxAttempts = null;

        if (retry.TryGetProperty(RecordFields.MaxAttempts, out var attemptsNode))
        {
            var attemptsText = attemptsNode.ValueKind == JsonValueKind.Number
                ? attemptsNode.GetRawText()
                : attemptsNode.ValueKind == JsonValueKind.String ? attemptsNode.GetString() ?? "" : "";

            if (!int.TryParse(attemptsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var attempts) || attempts < 1)
            {
                errors.Add($"External system '{recordId}' declares httpClient.retry maxAttempts '{attemptsText}', which is not a positive integer, so no retry settings generate for it.");
                return null;
            }

            maxAttempts = attempts;
        }

        long backoffTicks = 0;

        if (retry.TryGetProperty("backoffMs", out var backoffNode))
        {
            var backoffText = backoffNode.ValueKind == JsonValueKind.Number
                ? backoffNode.GetRawText()
                : backoffNode.ValueKind == JsonValueKind.String ? backoffNode.GetString() ?? "" : "";

            if (!decimal.TryParse(backoffText, NumberStyles.Number, CultureInfo.InvariantCulture, out var milliseconds) || milliseconds < 0)
            {
                errors.Add($"External system '{recordId}' declares httpClient.retry backoffMs '{backoffText}', which is not a nonnegative number, so no retry settings generate for it.");
                return null;
            }

            backoffTicks = (long)(milliseconds * (TimeSpan.TicksPerSecond / 1000m));
        }
        else if (TextOf(retry, "baseDelay") is { Length: > 0 } baseDelay)
        {
            if (!TryParseDurationTicks(baseDelay, out backoffTicks, out _))
            {
                errors.Add($"External system '{recordId}' declares httpClient.retry baseDelay '{baseDelay}', which is not a valid ISO 8601 duration with an exact TimeSpan length, so no retry settings generate for it.");
                return null;
            }
        }

        List<int>? retryOnStatus = null;

        foreach (var memberName in new[] { "retryOnStatus", "retryOnStatusCodes" })
        {
            if (!retry.TryGetProperty(memberName, out var statusNode) || statusNode.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            retryOnStatus = [];

            foreach (var item in statusNode.EnumerateArray())
            {
                var codeText = item.ValueKind == JsonValueKind.Number
                    ? item.GetRawText()
                    : item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : "";

                if (int.TryParse(codeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code) && code >= 100 && code <= 599)
                {
                    retryOnStatus.Add(code);
                }
            }

            break;
        }

        if (maxAttempts is null && backoffTicks == 0 && retryOnStatus is not { Count: > 0 })
        {
            return null;
        }

        return new HttpClientRetry(maxAttempts, backoffTicks, retryOnStatus);
    }

    /// <summary>Converts one ISO 8601 duration to exact TimeSpan ticks: weeks, days, hours, minutes, and seconds convert exactly, while a year or month part has no exact length and refuses.</summary>
    /// <param name="text">The duration as the record writes it, such as PT30S.</param>
    /// <param name="ticks">The exact length in ticks when the conversion succeeds.</param>
    /// <param name="yearOrMonth">Whether the duration names a year or month part.</param>
    /// <returns>True when the duration converts to exact ticks; otherwise false.</returns>
    private static bool TryParseDurationTicks(string text, out long ticks, out bool yearOrMonth)
    {
        ticks = 0;
        yearOrMonth = false;
        var match = DurationPattern.Match(text.Trim());

        if (!match.Success)
        {
            return false;
        }

        var anyPart = false;

        for (var group = 1; group <= 7; group++)
        {
            anyPart |= match.Groups[group].Success;
        }

        if (!anyPart)
        {
            return false;
        }

        if (match.Groups[1].Success || match.Groups[2].Success)
        {
            yearOrMonth = true;
            return false;
        }

        try
        {
            var weeks = PartOf(match, 3);
            var days = PartOf(match, 4);
            var hours = PartOf(match, 5);
            var minutes = PartOf(match, 6);
            var seconds = PartOf(match, 7);
            var totalSeconds = (((weeks * 7) + days) * 24 + hours) * 60;
            totalSeconds = ((totalSeconds + minutes) * 60) + seconds;
            ticks = checked((long)(totalSeconds * TimeSpan.TicksPerSecond));
            return true;
        }
        catch (Exception exception) when (exception is OverflowException or FormatException)
        {
            ticks = 0;
            return false;
        }
    }

    /// <summary>One numeric part of a matched ISO 8601 duration, or zero when the part is absent.</summary>
    /// <param name="match">The matched duration.</param>
    /// <param name="group">The group number of the part.</param>
    /// <returns>The part value.</returns>
    private static decimal PartOf(Match match, int group) =>
        match.Groups[group].Success
            ? decimal.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture)
            : 0m;

    /// <summary>Holds the per-model folder scan caches: the normalized source-tree snapshot and the scanned type facts of each folder, built once per snapshot so every external-system lookup reuses them.</summary>
    private sealed class FolderScanCache
    {
        /// <summary>Gets the gate guarding snapshot rebuilds.</summary>
        public object Gate { get; } = new();

        /// <summary>Gets or sets the normalized source-tree snapshot, replaced when the model's source trees change.</summary>
        public FolderScanSnapshot? Snapshot { get; set; }

        /// <summary>Gets the scanned type facts of each folder by scan key, built once per folder per snapshot.</summary>
        public ConcurrentDictionary<string, List<ScannedFileFact>> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The normalized source-tree snapshot of one model: its lookup by normalized path and its entries in ordinal key order.</summary>
    /// <param name="SourceTrees">The source-tree set the snapshot was built from.</param>
    /// <param name="SourceTreeCount">The source-tree count when the snapshot was built.</param>
    /// <param name="TreeLookup">Every source tree by normalized file path, the first entry in ordinal key order winning a shared path.</param>
    /// <param name="SortedEntries">Every distinct normalized source path with its tree, in ordinal key order.</param>
    private sealed record FolderScanSnapshot(
        IReadOnlyDictionary<string, SyntaxTree> SourceTrees,
        int SourceTreeCount,
        Dictionary<string, SyntaxTree> TreeLookup,
        List<FolderScanEntry> SortedEntries);

    /// <summary>One distinct normalized source path of a model, in ordinal key order.</summary>
    /// <param name="NormalizedPath">The file path normalized like the other source-tree lookups: the full path when fully qualified, else the separator-replaced key.</param>
    /// <param name="Tree">The parsed syntax tree of the file.</param>
    /// <param name="IsFullyQualified">Whether the original key was fully qualified, so the normalized path is a full path.</param>
    private sealed record FolderScanEntry(
        string NormalizedPath,
        SyntaxTree Tree,
        bool IsFullyQualified);

    /// <summary>The scanned type facts of one non-generated source file: its path, its file name, and its top-level type declarations.</summary>
    /// <param name="File">The file path as the scan reported it.</param>
    /// <param name="FileName">The file name of the scanned file.</param>
    /// <param name="Types">The top-level type declarations of the file, in declaration order.</param>
    private sealed record ScannedFileFact(
        string File,
        string FileName,
        List<ScannedTypeFact> Types);

    /// <summary>One top-level type declaration of a scanned file: its simple name, whether it is an interface, and the simple names of its base types.</summary>
    /// <param name="Name">The simple type name as declared.</param>
    /// <param name="IsInterface">Whether the declaration is an interface.</param>
    /// <param name="BaseNames">The simple names of the declared base types, in declaration order.</param>
    private sealed record ScannedTypeFact(
        string Name,
        bool IsInterface,
        string[] BaseNames);

    /// <summary>Hand-written port suppression facts: whether a hand-written port serves the system, the file that proves it, and the audit trigger naming how it suppresses.</summary>
    /// <param name="Suppressed">Whether generation suppresses.</param>
    /// <param name="File">The absolute suppressor file path, or null.</param>
    /// <param name="Trigger">The audit trigger: file-name or interface-impl.</param>
    private sealed record PortSuppressionFacts(bool Suppressed, string? File, string? Trigger);

    /// <summary>
    ///     Whether a hand-written port already serves the system inside its module: a
    ///     non-generated interface file of the port name, a hand-written interface of the
    ///     port name in any file, or a hand-written type implementing the port. A generated file from
    ///     an earlier sync is the standard itself, not an override, so it never suppresses
    ///     the next render.
    /// </summary>
    /// <param name="cache">The folder scan cache of the model.</param>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="moduleFolder">The resolved folder of the system's module.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The suppression facts of the system.</returns>
    private static PortSuppressionFacts HandWrittenPortFacts(FolderScanCache cache, FolderScanSnapshot snapshot, string moduleFolder, string portName) =>
        HandWrittenPortFacts(cache, snapshot, moduleFolder, portName, includeImplementations: true);

    /// <summary>
    ///     Whether a hand-written port interface already serves the system inside its
    ///     module, ignoring implementations: a custom-transport system expects a
    ///     hand-written adapter implementing the port, so only the interface suppresses.
    /// </summary>
    /// <param name="cache">The folder scan cache of the model.</param>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="moduleFolder">The resolved folder of the system's module.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <returns>The suppression facts of the system.</returns>
    private static PortSuppressionFacts HandWrittenInterfaceFacts(FolderScanCache cache, FolderScanSnapshot snapshot, string moduleFolder, string portName) =>
        HandWrittenPortFacts(cache, snapshot, moduleFolder, portName, includeImplementations: false);

    /// <summary>The hand-written port suppression facts of one system, optionally counting hand-written implementations, from the one cached scan of the module folder.</summary>
    /// <param name="cache">The folder scan cache of the model.</param>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="moduleFolder">The resolved folder of the system's module.</param>
    /// <param name="portName">The closed port name of the system.</param>
    /// <param name="includeImplementations">Whether a hand-written implementation of the port also suppresses.</param>
    /// <returns>The suppression facts of the system.</returns>
    private static PortSuppressionFacts HandWrittenPortFacts(FolderScanCache cache, FolderScanSnapshot snapshot, string moduleFolder, string portName, bool includeImplementations)
    {
        var interfaceName = "I" + portName;

        foreach (var fact in FolderScanOf(cache, snapshot, moduleFolder, recursive: true))
        {
            if (string.Equals(fact.FileName, interfaceName + ".cs", StringComparison.OrdinalIgnoreCase))
            {
                return new PortSuppressionFacts(true, fact.File, "file-name");
            }

            foreach (var type in fact.Types)
            {
                if (type.IsInterface && type.Name == interfaceName)
                {
                    return new PortSuppressionFacts(true, fact.File, "interface-impl");
                }

                if (!includeImplementations)
                {
                    continue;
                }

                if (type.BaseNames.Contains(interfaceName))
                {
                    return new PortSuppressionFacts(true, fact.File, "interface-impl");
                }
            }
        }

        return new PortSuppressionFacts(false, null, null);
    }

    /// <summary>The folder scan cache and normalized source-tree snapshot of one model, held across collects unless the model has no parsed source trees or the active build deleted paths, so a build never reuses scans of files it deleted or of a disk-only synthetic model.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The cache and snapshot the collect scans folders through.</returns>
    private static (FolderScanCache Cache, FolderScanSnapshot Snapshot) GetScanCache(ProjectModel model)
    {
        if (model.SourceTrees.Count == 0 || SyncPlan.CurrentOptions.DeletedPaths is { Count: > 0 })
        {
            var fresh = new FolderScanCache();

            return (fresh, EnsureSnapshot(model, fresh));
        }

        var cache = ScanCachesByModel.GetOrCreateValue(model);

        return (cache, EnsureSnapshot(model, cache));
    }

    /// <summary>The normalized source-tree snapshot of one model, rebuilt only when the model takes a new source-tree set or a new count.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="cache">The folder scan cache holding the snapshot.</param>
    /// <returns>The snapshot of the model's source trees.</returns>
    private static FolderScanSnapshot EnsureSnapshot(ProjectModel model, FolderScanCache cache)
    {
        lock (cache.Gate)
        {
            if (cache.Snapshot is { } held
                && ReferenceEquals(held.SourceTrees, model.SourceTrees)
                && held.SourceTreeCount == model.SourceTrees.Count)
            {
                return held;
            }

            var treeLookup = new Dictionary<string, SyntaxTree>(StringComparer.OrdinalIgnoreCase);
            var sortedEntries = new List<FolderScanEntry>(model.SourceTrees.Count);

            foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var isFullyQualified = Path.IsPathFullyQualified(file);
                var normalized = isFullyQualified
                    ? Path.GetFullPath(file)
                    : file.Replace('/', Path.DirectorySeparatorChar);

                if (treeLookup.TryAdd(normalized, tree))
                {
                    sortedEntries.Add(new FolderScanEntry(normalized, tree, isFullyQualified));
                }
            }

            var snapshot = new FolderScanSnapshot(model.SourceTrees, model.SourceTrees.Count, treeLookup, sortedEntries);
            cache.Snapshot = snapshot;
            cache.Folders.Clear();

            return snapshot;
        }
    }

    /// <summary>The scanned type facts of one folder, built once per cache by walking the folder on disk in enumeration order and then the model's source trees under the folder the walk did not inspect.</summary>
    /// <param name="cache">The folder scan cache of the model.</param>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="recursive">Whether the scan walks subfolders or only the folder itself.</param>
    /// <returns>The non-generated scanned files of the folder, in inspection order.</returns>
    private static List<ScannedFileFact> FolderScanOf(FolderScanCache cache, FolderScanSnapshot snapshot, string folder, bool recursive)
    {
        var key = (recursive ? "recursive\0" : "top-level\0") + folder;
        return cache.Folders.GetOrAdd(key, _ => BuildFolderScan(snapshot, folder, recursive));
    }

    /// <summary>Scans one folder once: the files its disk walk enumerates, reusing the model's parsed tree of each file it holds instead of reading and parsing the file again, then the model's source trees under the folder the walk did not inspect.</summary>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="folder">The folder to scan.</param>
    /// <param name="recursive">Whether the scan walks subfolders or only the folder itself.</param>
    /// <returns>The non-generated scanned files of the folder, in inspection order.</returns>
    private static List<ScannedFileFact> BuildFolderScan(FolderScanSnapshot snapshot, string folder, bool recursive)
    {
        var facts = new List<ScannedFileFact>();
        var inspectedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(folder))
        {
            IEnumerable<string> files;

            try
            {
                files = recursive
                    ? Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
                    : Directory.GetFiles(folder, "*.cs");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                files = [];
            }

            foreach (var file in files)
            {
                if (recursive && IsBuildOutputPath(file, folder))
                {
                    continue;
                }

                var fileName = Path.GetFileName(file);

                if (fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (SyncPlan.IsDeletedPath(file))
                {
                    continue;
                }

                var normalized = Path.GetFullPath(file);

                if (!inspectedFiles.Add(normalized))
                {
                    continue;
                }

                SyntaxTree? tree;

                if (snapshot.TreeLookup.TryGetValue(normalized, out var cachedTree))
                {
                    tree = cachedTree;
                }
                else
                {
                    string text;

                    try
                    {
                        text = File.ReadAllText(file);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        facts.Add(new ScannedFileFact(file, fileName, []));
                        continue;
                    }

                    tree = CSharpSyntaxTree.ParseText(text);
                }

                facts.Add(new ScannedFileFact(file, fileName, TypesOf(tree)));
            }
        }

        foreach (var entry in snapshot.SortedEntries)
        {
            if (!entry.IsFullyQualified
                || inspectedFiles.Contains(entry.NormalizedPath)
                || !IsUnderFolder(folder, entry.NormalizedPath)
                || SyncPlan.IsDeletedPath(entry.NormalizedPath)
                || (!recursive && !IsDirectChildOfFolder(folder, entry.NormalizedPath)))
            {
                continue;
            }

            if (recursive && IsBuildOutputPath(entry.NormalizedPath, folder))
            {
                continue;
            }

            var fileName = Path.GetFileName(entry.NormalizedPath);

            if (fileName.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            inspectedFiles.Add(entry.NormalizedPath);
            facts.Add(new ScannedFileFact(entry.NormalizedPath, fileName, TypesOf(entry.Tree)));
        }

        return facts;
    }

    /// <summary>The top-level type facts of one syntax tree: each non-nested declaration with its simple name, whether it is an interface, and the simple names of its base types.</summary>
    /// <param name="tree">The syntax tree to inspect.</param>
    /// <returns>The top-level type facts in declaration order.</returns>
    private static List<ScannedTypeFact> TypesOf(SyntaxTree tree)
    {
        var types = new List<ScannedTypeFact>();

        foreach (var type in tree.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
        {
            if (type.Parent is TypeDeclarationSyntax)
            {
                continue;
            }

            var baseNames = type.BaseList?.Types.Select(baseType => SimpleNameOf(baseType.Type)).ToArray() ?? [];
            types.Add(new ScannedTypeFact(type.Identifier.ValueText, type is InterfaceDeclarationSyntax, baseNames));
        }

        return types;
    }

    /// <summary>Whether a fully qualified candidate path lies under a fully qualified folder root.</summary>
    /// <param name="folder">The folder root path.</param>
    /// <param name="file">The candidate file path.</param>
    /// <returns>True when the file sits under the folder; otherwise false.</returns>
    private static bool IsUnderFolder(string folder, string file)
    {
        if (!Path.IsPathFullyQualified(folder) || !Path.IsPathFullyQualified(file))
        {
            return false;
        }

        var normalizedFolder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedFile = Path.GetFullPath(file);

        return normalizedFile.StartsWith(normalizedFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether a fully qualified candidate path sits directly in the folder, with no subfolder segment.</summary>
    /// <param name="folder">The folder path.</param>
    /// <param name="file">The candidate file path.</param>
    /// <returns>True when the file's directory is the folder; otherwise false.</returns>
    private static bool IsDirectChildOfFolder(string folder, string file)
    {
        var normalizedFolder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var parent = Path.GetDirectoryName(Path.GetFullPath(file)) ?? "";

        return string.Equals(parent, normalizedFolder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether one scanned file sits under a <c>bin</c> or <c>obj</c> build-output folder of the module folder, so generated build output never counts as a hand-written port.</summary>
    /// <param name="file">The scanned file path.</param>
    /// <param name="moduleFolder">The resolved folder of the system's module.</param>
    /// <returns>True when any folder segment of the module-relative path is <c>bin</c> or <c>obj</c>; otherwise false.</returns>
    private static bool IsBuildOutputPath(string file, string moduleFolder)
    {
        var relative = Path.GetRelativePath(moduleFolder, file);
        var segments = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return segments.Any(segment =>
            string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Records one audit entry for an external-systems file when the active build carries an audit sink.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="kind">The sync target kind.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="recordId">The external-system identifier.</param>
    /// <param name="absoluteTargetPath">The absolute generated file path.</param>
    /// <param name="status">One of generated, suppressed, shape-refused, or unconfigured.</param>
    /// <param name="absoluteSuppressorPath">The absolute hand-written suppressor path, or null.</param>
    /// <param name="trigger">The suppression trigger.</param>
    /// <param name="reason">Optional detail explaining the status.</param>
    private static void RecordAudit(
        ProjectModel model,
        string kind,
        string module,
        string recordId,
        string absoluteTargetPath,
        string status,
        string? absoluteSuppressorPath,
        string? trigger,
        string? reason = null)
    {
        if (SyncPlan.CurrentOptions.AuditSink is null)
        {
            return;
        }

        SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
            kind,
            module,
            recordId,
            RelativePathOf(model, absoluteTargetPath),
            status,
            absoluteSuppressorPath is null ? null : RelativePathOf(model, absoluteSuppressorPath),
            trigger,
            reason));
    }

    /// <summary>The consumer-root-relative path of one absolute path with forward slashes, as audit entries state it.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="absolutePath">The absolute file path.</param>
    /// <returns>The relative path with forward slashes.</returns>
    private static string RelativePathOf(ProjectModel model, string absolutePath) =>
        Path.GetRelativePath(model.Config.Root, absolutePath).Replace('\\', '/');

    /// <summary>
    ///     Whether a hand-written adapter class of the generated adapter name stands in
    ///     its adapter folder: any non-generated declaration of that class name, partial
    ///     or not, because the generated adapter is sealed and non-partial.
    /// </summary>
    /// <param name="cache">The folder scan cache of the model.</param>
    /// <param name="snapshot">The normalized source-tree snapshot of the model.</param>
    /// <param name="folder">The Infrastructure folder of the system the generated file lands in.</param>
    /// <param name="className">The generated adapter class name, such as TextGatewayAdapter.</param>
    /// <returns>Whether a hand-written adapter stands in the folder, and its file when one does.</returns>
    private static (bool Exists, string? File) HandWrittenAdapterFacts(FolderScanCache cache, FolderScanSnapshot snapshot, string folder, string className)
    {
        foreach (var fact in FolderScanOf(cache, snapshot, folder, recursive: false))
        {
            foreach (var type in fact.Types)
            {
                if (type.Name == className)
                {
                    return (true, fact.File);
                }
            }
        }

        return (false, null);
    }

    /// <summary>The simple name of one base type syntax: its identifier, its generic name, or the right side of a qualified name.</summary>
    /// <param name="type">The base type syntax.</param>
    /// <returns>The simple type name, or an empty string.</returns>
    private static string SimpleNameOf(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        _ => "",
    };

    /// <summary>The object entries of one array member of a JSON object, in order; empty when the member is absent or not an array.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The object entries of the array.</returns>
    private static List<JsonElement> ArrayOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).ToList()
            : [];

    /// <summary>Reads one string member of a JSON object, or an empty string when it is missing or not a string.</summary>
    /// <param name="entry">The JSON object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or an empty string.</returns>
    private static string TextOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}

/// <summary>The external-systems part of the sync plan: the files the external-systems target renders.</summary>
// The renderer and the sync plan part it implements share one file, one per sync kind.
#pragma warning disable SA1402
static partial class SyncPlan
{
    /// <summary>Collects generated external-system ports, clients, adapters, and port stubs when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectExternalSystems(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        ExternalSystemsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
