namespace __NAMESPACE__.Platform.Http.OpenApi;

/// <summary>The wire shape of a money amount: a decimal string, or a JSON number.</summary>
public enum MoneyAmountWire
{
    /// <summary>The amount travels as a decimal string such as <c>12.50</c>.</summary>
    String,

    /// <summary>The amount travels as a JSON number.</summary>
    Number,
}
