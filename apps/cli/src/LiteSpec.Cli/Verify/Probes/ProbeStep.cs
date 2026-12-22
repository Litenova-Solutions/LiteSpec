using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Verify.Probes;

/// <summary>
///     One step of a scenario probe: the caller, the request template and the
///     expected response of that step, plus the values it saves from its
///     response body for later steps.
/// </summary>
/// <param name="As">The cast person id that calls this step, or null for anonymous.</param>
/// <param name="Method">The HTTP method, such as POST.</param>
/// <param name="Path">The request path template, with {name} placeholders.</param>
/// <param name="Body">The request body template, or null for none.</param>
/// <param name="Status">The expected HTTP status code.</param>
/// <param name="Refusal">The expected problem code, or null for none.</param>
/// <param name="Fields">The field checks on the response body, in declaration order.</param>
/// <param name="Save">Each placeholder name mapped to the JSON Pointer of the response value to capture under it.</param>
internal sealed record ProbeStep(
    string? As,
    string Method,
    string Path,
    JsonNode? Body,
    int Status,
    string? Refusal,
    IReadOnlyList<ProbeFieldCheck> Fields,
    IReadOnlyDictionary<string, string> Save);
