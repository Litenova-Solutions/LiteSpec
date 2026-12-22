using System.Text.Json;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Verify.Probes;
using LiteSpec.Model;

namespace LiteSpec.Cli.Model.Checks.Proof;

/// <summary>
///     The probe contract checks: a scenario probe under a use case that declares an HTTP method
///     or route invokes that method on a declared route, so the probe proves the use case it names
///     instead of a nearby read.
/// </summary>
/// <follows>litespec/quality/testing#prove-each-scenario-through-the-public-boundary</follows>
/// <follows>litespec/core/model#compute-proof-statuses-in-the-builder</follows>
internal static class ProbeContractChecks
{
    /// <summary>Reports probe-verb-drift, probe-path-unknown, and probe-assertion-vague for every scenario probe of a use case declaring an HTTP method or route.</summary>
    /// <param name="model">The loaded project model that holds every record, each scanned endpoint, and the scenario probes.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        foreach (var probe in ProbeCollector.Collect(model, null, out _))
        {
            // An incomplete probe carries no method, path, or status to judge: the collector names
            // the gap through InvalidReasonOf, and the record schema reports the missing member.
            if (ProbeCollector.InvalidReasonOf(probe) is not null)
            {
                continue;
            }

            if (UseCaseOf(model, probe) is not { } useCase)
            {
                continue;
            }

            var declaredMethod = DeclaredMethod(useCase);
            var declaredRoutes = DeclaredRoutes(model, useCase);

            CheckVerb(probe, useCase, declaredMethod, findings);
            CheckPath(probe, useCase, declaredRoutes, findings);
            CheckVagueAssertion(model, probe, useCase, findings);
        }
    }

    /// <summary>Reports a probe whose HTTP method disagrees with the method its use case declares.</summary>
    /// <param name="probe">The scenario probe under inspection.</param>
    /// <param name="useCase">The use case the probe scenario sits under.</param>
    /// <param name="declaredMethod">The HTTP method the use case declares, uppercased, or an empty string when it declares none.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckVerb(ProbeCase probe, Record useCase, string declaredMethod, List<Finding> findings)
    {
        if (declaredMethod.Length == 0)
        {
            return;
        }

        if (probe.Steps.Count == 1)
        {
            var method = NormalizedMethod(probe.Steps[0].Method);

            if (!string.Equals(method, declaredMethod, StringComparison.Ordinal))
            {
                findings.Add(new Finding(
                    "probe-verb-drift",
                    $"Probe '{probe.ScenarioId}' uses HTTP method '{method}' but use case '{useCase.Id}' declares '{declaredMethod}'.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }

            return;
        }

        if (!probe.Steps.Any(step => string.Equals(NormalizedMethod(step.Method), declaredMethod, StringComparison.Ordinal)))
        {
            findings.Add(new Finding(
                "probe-verb-drift",
                $"Probe '{probe.ScenarioId}' never uses HTTP method '{declaredMethod}' declared by use case '{useCase.Id}'.",
                probe.File,
                probe.Line,
                probe.ScenarioId));
        }
    }

    /// <summary>Reports a probe whose path matches no route its use case declares.</summary>
    /// <param name="probe">The scenario probe under inspection.</param>
    /// <param name="useCase">The use case the probe scenario sits under.</param>
    /// <param name="declaredRoutes">Every route the use case declares: its HTTP route and each endpoint route naming it.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckPath(ProbeCase probe, Record useCase, List<string> declaredRoutes, List<Finding> findings)
    {
        if (declaredRoutes.Count == 0)
        {
            return;
        }

        if (probe.Steps.Count == 1)
        {
            var step = probe.Steps[0];

            if (!declaredRoutes.Any(route => RouteMatches(step.Path, route)))
            {
                findings.Add(new Finding(
                    "probe-path-unknown",
                    $"Probe '{probe.ScenarioId}' targets path '{step.Path}' but use case '{useCase.Id}' declares no matching route.",
                    probe.File,
                    probe.Line,
                    probe.ScenarioId));
            }

            return;
        }

        if (!probe.Steps.Any(step => declaredRoutes.Any(route => RouteMatches(step.Path, route))))
        {
            findings.Add(new Finding(
                "probe-path-unknown",
                $"Probe '{probe.ScenarioId}' never targets a route declared by use case '{useCase.Id}'.",
                probe.File,
                probe.Line,
                probe.ScenarioId));
        }
    }

    /// <summary>
    ///     Reports a success probe that asserts only its HTTP status: the expected status is a
    ///     success status, no step carries a fields check, and the use case's success result
    ///     declares output fields a fields check could assert.
    /// </summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="probe">The scenario probe under inspection.</param>
    /// <param name="useCase">The use case the probe scenario sits under.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckVagueAssertion(ProjectModel model, ProbeCase probe, Record useCase, List<Finding> findings)
    {
        if (probe.Status is < 200 or >= 300)
        {
            return;
        }

        if (probe.Fields.Count > 0 || probe.Steps.Any(step => step.Fields.Count > 0))
        {
            return;
        }

        if (!SuccessResultDeclaresFields(model, useCase))
        {
            return;
        }

        findings.Add(new Finding(
            "probe-assertion-vague",
            $"Probe '{probe.ScenarioId}' asserts only HTTP status {probe.Status} while use case '{useCase.Id}' declares output fields; assert response fields in the probe's expect.fields.",
            probe.File,
            probe.Line,
            probe.ScenarioId));
    }

    /// <summary>Whether a use case's success result declares output fields, on the result record or on the use case outputs.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="useCase">The use case record under inspection.</param>
    /// <returns>True when a success result or the use case outputs declare a non-empty fields list; otherwise false.</returns>
    private static bool SuccessResultDeclaresFields(ProjectModel model, Record useCase)
    {
        if (useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Outputs, out var outputs)
            && DeclaresFields(outputs))
        {
            return true;
        }

        return Identifiers.TrySplit(useCase.Id, out _, out _, out var name)
            && name is not null
            && model.RecordsByHome[name].Any(record =>
                record.Type == RecordTypes.Result
                && record.Field(RecordFields.Outcome) == "success"
                && DeclaresFields(record.Raw));
    }

    /// <summary>Whether a JSON value declares a non-empty fields list anywhere inside it.</summary>
    /// <param name="value">The JSON value to search.</param>
    /// <returns>True when a non-empty fields array appears inside the value.</returns>
    private static bool DeclaresFields(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (value.TryGetProperty(RecordFields.Fields, out var fields)
                && fields.ValueKind == JsonValueKind.Array
                && fields.GetArrayLength() > 0)
            {
                return true;
            }

            return value.EnumerateObject().Any(property => DeclaresFields(property.Value));
        }

        return value.ValueKind == JsonValueKind.Array
            && value.EnumerateArray().Any(DeclaresFields);
    }

    /// <summary>The use case a scenario probe sits under, from its carrying page or from its scenario home.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="probe">The scenario probe under inspection.</param>
    /// <returns>The carrying use case record, or null when no use case holds the scenario.</returns>
    private static Record? UseCaseOf(ProjectModel model, ProbeCase probe)
    {
        if (probe.OwnerId.Length > 0
            && model.ById.TryGetValue(probe.OwnerId, out var owner)
            && owner.Type == RecordTypes.UseCase)
        {
            return owner;
        }

        return Identifiers.TrySplit(probe.ScenarioId, out _, out var home, out _)
            && home is not null
            ? ModelBuilder.UseCaseOf(model, home)
            : null;
    }

    /// <summary>The HTTP method a use case declares in its http object, uppercased, or an empty string when it declares none.</summary>
    /// <param name="useCase">The use case record under inspection.</param>
    /// <returns>The declared HTTP method, or an empty string.</returns>
    private static string DeclaredMethod(Record useCase)
    {
        if (useCase.Raw.ValueKind != JsonValueKind.Object
            || !useCase.Raw.TryGetProperty(RecordFields.Http, out var http)
            || http.ValueKind != JsonValueKind.Object
            || !http.TryGetProperty(RecordFields.Method, out var method)
            || method.ValueKind != JsonValueKind.String)
        {
            return "";
        }

        return NormalizedMethod(method.GetString() ?? "");
    }

    /// <summary>Every route a use case declares: its HTTP route plus the route of each scanned endpoint naming it.</summary>
    /// <param name="model">The loaded project model that holds every scanned endpoint.</param>
    /// <param name="useCase">The use case record under inspection.</param>
    /// <returns>The declared routes, each as written, without empty entries.</returns>
    private static List<string> DeclaredRoutes(ProjectModel model, Record useCase)
    {
        var routes = new List<string>();

        if (useCase.Raw.ValueKind == JsonValueKind.Object
            && useCase.Raw.TryGetProperty(RecordFields.Http, out var http)
            && http.ValueKind == JsonValueKind.Object
            && http.TryGetProperty(RecordFields.Route, out var route)
            && route.ValueKind == JsonValueKind.String
            && route.GetString() is { Length: > 0 } declared)
        {
            routes.Add(declared);
        }

        foreach (var endpoint in model.Code.Endpoints)
        {
            if (string.Equals(endpoint.UseCaseId, useCase.Id, StringComparison.Ordinal)
                && endpoint.Route.Length > 0
                && !routes.Contains(endpoint.Route, StringComparer.Ordinal))
            {
                routes.Add(endpoint.Route);
            }
        }

        return routes;
    }

    /// <summary>An HTTP method as written, trimmed and uppercased for comparison.</summary>
    /// <param name="method">The HTTP method to normalize.</param>
    /// <returns>The normalized HTTP method.</returns>
    private static string NormalizedMethod(string method) => method.Trim().ToUpperInvariant();

    /// <summary>Whether a probe path matches one declared route after query strings and parameter names are set aside.</summary>
    /// <param name="probePath">The probe path template, with {name} placeholders and any query string.</param>
    /// <param name="declaredRoute">The declared route template, with {name} placeholders and any inline constraints.</param>
    /// <returns>True when both name the same segments: literal segments equal apart from case, and a declared parameter segment holding any one probe segment.</returns>
    private static bool RouteMatches(string probePath, string declaredRoute)
    {
        var probeSegments = SegmentsOf(probePath);
        var declaredSegments = SegmentsOf(declaredRoute);

        if (probeSegments.Count != declaredSegments.Count)
        {
            return false;
        }

        for (var index = 0; index < probeSegments.Count; index++)
        {
            if (IsParameterSegment(declaredSegments[index]))
            {
                continue;
            }

            if (!string.Equals(probeSegments[index], declaredSegments[index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The path segments of one route or probe path: the query string and fragment removed, empty segments dropped.</summary>
    /// <param name="path">The path to split.</param>
    /// <returns>The non-empty path segments in order.</returns>
    private static IReadOnlyList<string> SegmentsOf(string path)
    {
        var end = path.Length;
        var query = path.IndexOf('?');

        if (query >= 0)
        {
            end = Math.Min(end, query);
        }

        var fragment = path.IndexOf('#');

        if (fragment >= 0)
        {
            end = Math.Min(end, fragment);
        }

        return
        [
            .. path[..end].Split('/', StringSplitOptions.RemoveEmptyEntries),
        ];
    }

    /// <summary>Whether one route segment is a parameter placeholder, such as {expenseId}, {id:guid}, or [id].</summary>
    /// <param name="segment">The route segment to test.</param>
    /// <returns>True when the segment is a parameter placeholder.</returns>
    private static bool IsParameterSegment(string segment) =>
        segment.Length > 1
        && ((segment[0] == '{' && segment[^1] == '}')
            || (segment[0] == '[' && segment[^1] == ']'));
}
