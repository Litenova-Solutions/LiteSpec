namespace __NAMESPACE__.Health.WebApi.CheckIns.ReadCheckIns;

/// <summary>Exposes the stored check-ins under the list and read operations for the phone screens.</summary>
/// <implements>use-case/health.read-check-ins</implements>
internal sealed class ReadCheckInsEndpoint
{
    /// <summary>Gets the operation name the phone list screen calls.</summary>
    /// <returns>The list operation name.</returns>
    public string ListOperation()
    {
        return WithName("List");
    }

    /// <summary>Gets the operation name the phone detail screen calls.</summary>
    /// <returns>The read operation name.</returns>
    public string Operation()
    {
        return WithName("Read");
    }

    /// <summary>Names one operation the endpoint maps.</summary>
    /// <param name="operation">The operation name.</param>
    /// <returns>The operation name.</returns>
    private static string WithName(string operation)
    {
        return operation;
    }
}
