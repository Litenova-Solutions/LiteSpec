namespace LiteSpec.Cli.Audit;

/// <summary>One audited address: the route path, the subject the report names, and what the screen record offers and declares.</summary>
/// <param name="Path">The route path, such as /expenses.</param>
/// <param name="Subject">The subject the finding names: the screen id, or the routes file name.</param>
/// <param name="Offers">The use-case ids the screen record offers; the command check reads them.</param>
/// <param name="StateNames">The state names the screen record declares.</param>
sealed record AuditRoute(string Path, string Subject, IReadOnlyList<string>? Offers = null, IReadOnlyList<string>? StateNames = null)
{
    /// <summary>Gets the offered use-case ids, empty when the route has no screen record.</summary>
    public IReadOnlyList<string> OfferedIds => Offers ?? [];

    /// <summary>Gets the declared state names, empty when the route has no screen record.</summary>
    public IReadOnlyList<string> DeclaredStates => StateNames ?? [];
}
