namespace LiteSpec.Cli.Model.Code;

/// <summary>One event type produced in code, from the backend read.</summary>
/// <param name="EventType">The simple name of the produced event type.</param>
/// <param name="QualifiedEventType">The namespace-qualified produced event type, resolved through the file's usings and aliases.</param>
/// <param name="File">The absolute file path of the producing call or construction.</param>
/// <param name="Line">The 1-based line of the producing call or construction.</param>
/// <param name="Kind">The producing shape: raise, translator, translate, stage, harvest, collect, outbox or bridge.</param>
sealed record CodeEventProducer(
    string EventType,
    string QualifiedEventType,
    string File,
    int Line,
    string Kind = "");
