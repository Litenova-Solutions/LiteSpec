namespace __NAMESPACE__.Platform.Persistence;

/// <summary>
/// The read-only face of the scoped database context. Query handlers project
/// through this surface and stage nothing; the concrete context is the
/// platform <see cref="__NAMESPACE__DbContext" />.
/// </summary>
/// <follows>litespec/packs/dotnet/persistence#store-each-aggregate-root-as-its-own-document</follows>
public interface IReadDbContext
{
    /// <summary>The queryable set of one stored type.</summary>
    /// <typeparam name="T">The stored type.</typeparam>
    /// <returns>The queryable set.</returns>
    IQueryable<T> Set<T>()
        where T : class;
}
