namespace LiteSpec.Analyzers.Rules;

/// <summary>An architecture guide page a diagnostic belongs to, and its published Rules Explorer link.</summary>
internal sealed class RuleGuide
{
    /// <summary>The release the help links point at.</summary>
    public const string Release = "7.0.0";

    /// <summary>Initializes a new instance of the <see cref="RuleGuide"/> class.</summary>
    /// <param name="docPage">The docs page path under docs/ without extension, such as <c>architecture/domain</c>.</param>
    private RuleGuide(string docPage) => DocPage = docPage;

    /// <summary>Gets the docs page path under docs/ without extension, such as <c>architecture/domain</c>.</summary>
    public string DocPage { get; }

    /// <summary>Creates the rule guide reference for one documentation page.</summary>
    /// <param name="docPage">The docs page path under docs/ without extension.</param>
    /// <returns>The rule guide reference.</returns>
    public static RuleGuide Of(string docPage) => new(docPage);

    /// <summary>Builds the published Rules Explorer URL for a diagnostic identifier.</summary>
    /// <param name="ruleId">The diagnostic identifier, such as <c>LS2104</c>.</param>
    /// <returns>The published rule URL on litespec.dev.</returns>
    public static string RuleLink(string ruleId) => $"https://litespec.dev/{Release}/rules/{ruleId.ToLowerInvariant()}/";
}
