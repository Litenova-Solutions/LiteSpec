namespace __NAMESPACE__.Kernel.Values;

/// <summary>
///     A business identity backed by a single non-empty UUID.
/// </summary>
public interface ITypedId
{
    /// <summary>
    ///     Underlying UUID value.
    /// </summary>
    Guid Value { get; }
}
