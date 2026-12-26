namespace LiteSpec.Cli.Model.Readers;

/// <summary>One screen link a route makes: the full path pattern it points at, with each template substitution as <c>*</c>, or the id of the screen a call through the generated contract's <c>leadsTo</c> map names.</summary>
/// <param name="Pattern">The link pattern as written, with each template substitution replaced by <c>*</c>, or a screen id that starts with <c>screen/</c>.</param>
/// <param name="File">The file holding the link, relative to the frontend root with forward slashes.</param>
/// <param name="Line">The 1-based line of the link.</param>
/// <param name="FromLayout">Whether a layout above the route makes the link, rather than the route's own files.</param>
/// <follows>litespec/packs/svelte/structure#mark-each-web-route-entry-with-its-screen</follows>
sealed record LinkFact(string Pattern, string File, int Line, bool FromLayout = false);
