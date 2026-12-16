namespace LiteSpec.Cli.Model.Readers;

/// <summary>One refusal handling site discovered in a frontend route or screen slice.</summary>
/// <param name="File">The source file path.</param>
/// <param name="Line">The one-based line number.</param>
/// <param name="UseCase">The use case identifier handled at this site.</param>
/// <param name="HandledCodes">The refusal codes explicitly handled in the switch.</param>
/// <param name="UsesSharedPresenter">Whether the site delegates to the shared refusal presenter.</param>
/// <param name="Marks">Optional frontend marks carried on the refusal handler file.</param>
/// <param name="Facet">Optional facet anchor carried on the refusal handler mark.</param>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
sealed record RefusalSwitchFact(
    string File,
    int Line,
    string UseCase,
    IReadOnlyList<string> HandledCodes,
    bool UsesSharedPresenter,
    IReadOnlyList<string>? Marks = null,
    string? Facet = null);
