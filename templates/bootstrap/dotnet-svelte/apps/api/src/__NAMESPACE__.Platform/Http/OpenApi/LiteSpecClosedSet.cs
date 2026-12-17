using System.Collections.Generic;

namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>One closed set the sync publishes as a named code component: its set name, module, record anchor, codes, nullability and CLR type full name.</summary>
/// <param name="Name">The declared closed-set name.</param>
/// <param name="Module">The owning module name used to disambiguate colliding component names.</param>
/// <param name="Anchor">The LiteSpec record anchor for the closed set.</param>
/// <param name="Values">The ordered wire codes of the closed set.</param>
/// <param name="Nullable">Whether references to the closed set allow <c>null</c>.</param>
/// <param name="TypeFullName">The CLR full type name of the closed set, or <c>null</c> when unbound.</param>
public sealed record LiteSpecClosedSet(
    string Name,
    string Module,
    string Anchor,
    IReadOnlyList<string> Values,
    bool Nullable,
    string? TypeFullName);
