namespace __NAMESPACE__.Kernel.Domain;

/// <summary>
///     Base type for every business rule rejection. Concrete subclasses own both their
///     stable refusal code and plain business message without carrying transport details.
/// </summary>
public abstract class DomainException : Exception
{
    /// <summary>
    ///     Initializes the domain exception with its business message.
    /// </summary>
    /// <param name="message">The violated rule in business language.</param>
    protected DomainException(string message)
        : base(ValidateMessage(message))
    {
    }

    /// <summary>
    ///     Stable caller-safe refusal code in <c>{module}.{reason}</c> format.
    /// </summary>
    public abstract string Code { get; }

    private static string ValidateMessage(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return message;
    }
}
