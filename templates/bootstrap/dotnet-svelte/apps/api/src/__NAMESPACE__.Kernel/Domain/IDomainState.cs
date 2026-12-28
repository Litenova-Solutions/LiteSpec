namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Marker interface identifying a closed lifecycle state of an aggregate.
/// </summary>
public interface IDomainState
{
    /// <summary>
    ///     Stable lowercase code identifying the lifecycle state.
    /// </summary>
    string Code { get; }
}
