#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using __NAMESPACE__.AcceptanceTests.Support;

namespace __NAMESPACE__.AcceptanceTests.Health.Generated;

/// <summary>The concrete scenario factory over the EF Core store: one clone of the migrated template database per probe run.</summary>
internal sealed class HealthScenarioWebApplicationFactory : TemplateCloneWebApplicationFactory<Program>
{
    /// <summary>The path of the migrated template database every factory instance clones.</summary>
    protected override string TemplateDatabasePath => Path.Combine(Directory.GetCurrentDirectory(), "__SCOPE__.db");
}

/// <summary>
///     Runs one declared scenario probe against the web host over HTTP: it acquires the factory
///     slot (one cloned template database), records the check-ins the scenario Given states,
///     substitutes the recorded identifier into the probe path, sends the declared request, and
///     reads the status, refusal code, and response fields back as the generated probe outcome.
/// </summary>
internal static class ScenarioProbeRunner
{
    /// <summary>Runs the declared probe against a fresh cloned database and returns what it received.</summary>
    /// <param name="method">The HTTP method in upper case.</param>
    /// <param name="path">The request path template, with the recorded check-in placeholder when the probe reads one check-in.</param>
    /// <param name="bodyJson">The compact JSON request body, or null when omitted.</param>
    /// <param name="seedNotes">The notes of the check-ins the scenario Given records before the probe runs.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The status, refusal code, and response fields the probe received.</returns>
    public static async Task<ScenarioProbeResult> RunAsync(string method, string path, string? bodyJson, IReadOnlyList<string> seedNotes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(seedNotes);

        await using var factory = new HealthScenarioWebApplicationFactory();
        await factory.AcquireAsync(cancellationToken).ConfigureAwait(false);
        using var client = factory.CreateClient();

        string? recordedCheckInId = null;

        foreach (var note in seedNotes)
        {
            recordedCheckInId = await RecordCheckInAsync(client, note, cancellationToken).ConfigureAwait(false);
        }

        var resolvedPath = recordedCheckInId is null ? path : path.Replace("{recordedCheckIn}", recordedCheckInId, StringComparison.Ordinal);
        using var request = new HttpRequestMessage(new HttpMethod(method), resolvedPath);

        if (bodyJson is not null)
        {
            request.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return ScenarioProbeResult.FromResponse((int)response.StatusCode, responseBody);
    }

    /// <summary>Records one check-in through the probe API and returns its identifier.</summary>
    /// <param name="client">The HTTP client of the cloned host.</param>
    /// <param name="note">The note recorded with the check-in.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The identifier the record-check-in response carried.</returns>
    /// <exception cref="InvalidOperationException">The response carried no check-in identifier.</exception>
    private static async Task<string> RecordCheckInAsync(HttpClient client, string note, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/health/check-ins")
        {
            Content = new StringContent("{\"note\":" + JsonSerializer.Serialize(note) + "}", Encoding.UTF8, "application/json"),
        };
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(body);

        return document.RootElement.GetProperty("checkInId").GetString()
            ?? throw new InvalidOperationException("The record-check-in response carried no check-in identifier.");
    }
}

/// <summary>The outcome one probe run returns: its status, its refusal code and its response fields as text.</summary>
/// <param name="Status">The HTTP status the probe run received.</param>
/// <param name="Refusal">The refusal code the probe run received, or null on success.</param>
/// <param name="Fields">The response fields the probe run received, by JSON path, as text.</param>
internal sealed record ScenarioProbeResult(int Status, string? Refusal, IReadOnlyDictionary<string, string> Fields)
{
    /// <summary>Reads one probe response body into its status, refusal code, and flattened fields.</summary>
    /// <param name="status">The HTTP status the probe run received.</param>
    /// <param name="body">The response body text.</param>
    /// <returns>The probe outcome read from the response.</returns>
    public static ScenarioProbeResult FromResponse(int status, string body)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(body))
        {
            return new ScenarioProbeResult(status, null, fields);
        }

        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return new ScenarioProbeResult(status, null, fields);
        }

        using (document)
        {
            Flatten(document.RootElement, string.Empty, fields);
        }

        return new ScenarioProbeResult(status, RefusalOf(status, fields), fields);
    }

    /// <summary>Flattens one JSON value into JSON-path fields: object members and array items by their path segments.</summary>
    /// <param name="element">The JSON value to flatten.</param>
    /// <param name="path">The JSON path of the value.</param>
    /// <param name="fields">The fields collecting the scalar leaves.</param>
    private static void Flatten(JsonElement element, string path, IDictionary<string, string> fields)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    Flatten(property.Value, path + "/" + property.Name, fields);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;

                foreach (var item in element.EnumerateArray())
                {
                    Flatten(item, path + "/" + index, fields);
                    index++;
                }

                break;
            case JsonValueKind.String:
                fields[path] = element.GetString() ?? string.Empty;
                break;
            case JsonValueKind.Number:
                fields[path] = element.GetRawText();
                break;
            case JsonValueKind.True:
                fields[path] = "true";
                break;
            case JsonValueKind.False:
                fields[path] = "false";
                break;
            default:
                break;
        }
    }

    /// <summary>Reads the refusal code of one refused probe response, or null when the response carries none.</summary>
    /// <param name="status">The HTTP status the probe run received.</param>
    /// <param name="fields">The flattened response fields.</param>
    /// <returns>The refusal code, or null on success.</returns>
    private static string? RefusalOf(int status, IReadOnlyDictionary<string, string> fields)
    {
        if (status < 400)
        {
            return null;
        }

        foreach (var key in new[] { "/code", "/refusal", "/errorCode" })
        {
            if (fields.TryGetValue(key, out var code) && code.Length > 0)
            {
                return code;
            }
        }

        foreach (var value in fields.Values)
        {
            if (LooksLikeRefusalCode(value))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Reports whether one response field value has the dotted lowercase form of a refusal code.</summary>
    /// <param name="value">The response field value.</param>
    /// <returns>True when the value reads as a refusal code.</returns>
    private static bool LooksLikeRefusalCode(string value)
    {
        if (value.Length < 3 || !char.IsLetter(value[0]))
        {
            return false;
        }

        var hasDot = false;

        foreach (var character in value)
        {
            if (character == '.')
            {
                hasDot = true;
            }
            else if (!char.IsLower(character) && !char.IsDigit(character) && character != '-')
            {
                return false;
            }
        }

        return hasDot;
    }
}

/// <summary>The hand-written companion of the list-check-ins scenario: it records two check-ins, then runs the declared list probe.</summary>
public sealed partial class ListCheckInsListingRecordedCheckInsSucceedsScenarioTests
{
    /// <summary>Arranges the declared probe run against the cloned store with the two Given check-ins recorded.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <param name="invocation">The probe run invocation this companion supplies.</param>
    partial void ArrangeProbeRun(ProbeRequest request, ref Task<ProbeOutcome>? invocation)
    {
        invocation = RunProbeAsync(request);
    }

    /// <summary>Runs the declared probe through the scenario probe runner and maps its result to this scenario outcome.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <returns>The outcome the probe run received.</returns>
    private static async Task<ProbeOutcome> RunProbeAsync(ProbeRequest request)
    {
        var result = await ScenarioProbeRunner.RunAsync(
            request.Method,
            request.Path,
            request.BodyJson,
            new[] { "Morning check-in.", "Evening check-in." }).ConfigureAwait(false);
        return new ProbeOutcome(result.Status, result.Refusal, result.Fields);
    }
}

/// <summary>The hand-written companion of the reading-a-recorded-check-in scenario: it records one check-in, then runs the declared read probe.</summary>
public sealed partial class ReadCheckInReadingARecordedCheckInSucceedsScenarioTests
{
    /// <summary>Arranges the declared probe run against the cloned store with the one Given check-in recorded.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <param name="invocation">The probe run invocation this companion supplies.</param>
    partial void ArrangeProbeRun(ProbeRequest request, ref Task<ProbeOutcome>? invocation)
    {
        invocation = RunProbeAsync(request);
    }

    /// <summary>Runs the declared probe through the scenario probe runner and maps its result to this scenario outcome.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <returns>The outcome the probe run received.</returns>
    private static async Task<ProbeOutcome> RunProbeAsync(ProbeRequest request)
    {
        var result = await ScenarioProbeRunner.RunAsync(
            request.Method,
            request.Path,
            request.BodyJson,
            new[] { "Morning check-in." }).ConfigureAwait(false);
        return new ProbeOutcome(result.Status, result.Refusal, result.Fields);
    }
}

/// <summary>The hand-written companion of the reading-an-unknown-check-in scenario: no check-in is recorded, then the declared read probe runs.</summary>
public sealed partial class ReadCheckInReadingUnknownCheckInRefusedScenarioTests
{
    /// <summary>Arranges the declared probe run against the cloned store with no check-in recorded.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <param name="invocation">The probe run invocation this companion supplies.</param>
    partial void ArrangeProbeRun(ProbeRequest request, ref Task<ProbeOutcome>? invocation)
    {
        invocation = RunProbeAsync(request);
    }

    /// <summary>Runs the declared probe through the scenario probe runner and maps its result to this scenario outcome.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <returns>The outcome the probe run received.</returns>
    private static async Task<ProbeOutcome> RunProbeAsync(ProbeRequest request)
    {
        var result = await ScenarioProbeRunner.RunAsync(
            request.Method,
            request.Path,
            request.BodyJson,
            Array.Empty<string>()).ConfigureAwait(false);
        return new ProbeOutcome(result.Status, result.Refusal, result.Fields);
    }
}

/// <summary>The hand-written companion of the recording-a-check-in scenario: the declared record probe itself records the check-in.</summary>
public sealed partial class RecordCheckInRecordingACheckInSucceedsScenarioTests
{
    /// <summary>Arranges the declared probe run against an empty cloned store.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <param name="invocation">The probe run invocation this companion supplies.</param>
    partial void ArrangeProbeRun(ProbeRequest request, ref Task<ProbeOutcome>? invocation)
    {
        invocation = RunProbeAsync(request);
    }

    /// <summary>Runs the declared probe through the scenario probe runner and maps its result to this scenario outcome.</summary>
    /// <param name="request">The declared probe request carrying actor, method, path and optional JSON body.</param>
    /// <returns>The outcome the probe run received.</returns>
    private static async Task<ProbeOutcome> RunProbeAsync(ProbeRequest request)
    {
        var result = await ScenarioProbeRunner.RunAsync(
            request.Method,
            request.Path,
            request.BodyJson,
            Array.Empty<string>()).ConfigureAwait(false);
        return new ProbeOutcome(result.Status, result.Refusal, result.Fields);
    }
}
