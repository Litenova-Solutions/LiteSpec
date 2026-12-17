namespace LiteSpec.Cli.Model.Readers;

/// <summary>One route loader prefetch call discovered in a <c>+page.ts</c> file.</summary>
/// <param name="File">The loader file path.</param>
/// <param name="Line">The one-based line number.</param>
/// <param name="Query">The prefetched query identifier.</param>
/// <param name="HasCatch">Whether the prefetch call catches rejections.</param>
/// <follows>litespec/core/principles#enforce-every-claimed-layer-to-equal-depth</follows>
sealed record PrefetchFact(string File, int Line, string Query, bool HasCatch);
