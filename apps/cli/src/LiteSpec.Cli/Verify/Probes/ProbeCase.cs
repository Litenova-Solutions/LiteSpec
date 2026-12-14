using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Verify.Probes;

/// <summary>
///     One scenario probe the verify command runs: the scenario that declares it
///     with the caller, the request template and the expected response. A probe
///     written as one request holds one step; a probe written with steps holds
///     them in run order, and the flat fields carry the final step so the
///     report and the single-step paths read the step that proves the scenario.
/// </summary>
/// <param name="ScenarioId">The scenario identifier, such as scenario/spending.submit-expense.submitting.</param>
/// <param name="OwnerId">The carrying page identifier, such as use-case/spending.submit-expense.</param>
/// <param name="File">The absolute record file path holding the scenario.</param>
/// <param name="Line">The 1-based line of the scenario entry in its file.</param>
/// <param name="As">The cast person id that calls, or null for anonymous.</param>
/// <param name="Method">The HTTP method, such as POST.</param>
/// <param name="Path">The request path template, with {name} placeholders.</param>
/// <param name="Body">The request body template, or null for none.</param>
/// <param name="Status">The expected HTTP status code.</param>
/// <param name="Refusal">The expected problem code, or null for none.</param>
/// <param name="Fields">The field checks on the response body, in declaration order.</param>
internal sealed record ProbeCase(
    string ScenarioId,
    string OwnerId,
    string File,
    int Line,
    string? As,
    string Method,
    string Path,
    JsonNode? Body,
    int Status,
    string? Refusal,
    IReadOnlyList<ProbeFieldCheck> Fields)
{
    /// <summary>Initializes a new instance of the <see cref="ProbeCase"/> class holding an explicit step list.</summary>
    /// <param name="ScenarioId">The scenario identifier.</param>
    /// <param name="OwnerId">The carrying page identifier.</param>
    /// <param name="File">The absolute record file path holding the scenario.</param>
    /// <param name="Line">The 1-based line of the scenario entry in its file.</param>
    /// <param name="As">The cast person id that calls the final step, or null for anonymous.</param>
    /// <param name="Method">The HTTP method of the final step.</param>
    /// <param name="Path">The request path template of the final step.</param>
    /// <param name="Body">The request body template of the final step, or null for none.</param>
    /// <param name="Status">The expected HTTP status code of the final step.</param>
    /// <param name="Refusal">The expected problem code of the final step, or null for none.</param>
    /// <param name="Fields">The field checks of the final step, in declaration order.</param>
    /// <param name="Steps">Every step of the probe in run order.</param>
    /// <param name="ProbeAs">The cast person id the probe itself declares beside the steps, or null when it declares none.</param>
    public ProbeCase(
        string ScenarioId,
        string OwnerId,
        string File,
        int Line,
        string? As,
        string Method,
        string Path,
        JsonNode? Body,
        int Status,
        string? Refusal,
        IReadOnlyList<ProbeFieldCheck> Fields,
        IReadOnlyList<ProbeStep> Steps,
        string? ProbeAs = null)
        : this(ScenarioId, OwnerId, File, Line, As, Method, Path, Body, Status, Refusal, Fields)
    {
        this.Steps = Steps;
        this.ProbeAs = ProbeAs;
    }

    /// <summary>Gets the steps of the probe in run order: the one step built from the flat fields, or the declared steps.</summary>
    public IReadOnlyList<ProbeStep> Steps { get; } =
        [new ProbeStep(As, Method, Path, Body, Status, Refusal, Fields, new Dictionary<string, string>(StringComparer.Ordinal))];

    /// <summary>Gets the cast person id the probe itself declares beside the steps, or null when it declares none. A step without its own as inherits this person; a step with its own as leaves this declaration standing on its own for validation.</summary>
    public string? ProbeAs { get; }
}
