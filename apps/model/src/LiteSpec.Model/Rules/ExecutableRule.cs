namespace LiteSpec.Model;

/// <summary>
///     One executable LiteSpec rule in the unified Rule-as-Code registry, covering both compile-time
///     Roslyn diagnostics and cross-repository CLI model checks.
/// </summary>
public sealed class ExecutableRule
{
    /// <summary>Initializes a new instance of the <see cref="ExecutableRule" /> class.</summary>
    /// <param name="id">The rule identifier (<c>LS1001</c> for Roslyn rules or kebab-case finding code for CLI checks).</param>
    /// <param name="engine">The engine that enforces the rule.</param>
    /// <param name="category">The rule category or layer grouping.</param>
    /// <param name="severity">The enforcement severity (<c>Error</c>, <c>Warning</c>, or CLI level <c>G</c>/<c>S</c>/<c>R</c>).</param>
    /// <param name="title">The concise rule title.</param>
    /// <param name="summary">What the rule detects or requires.</param>
    /// <param name="guidance">How to fix a violation.</param>
    /// <param name="hasCodeFix">Whether an automated Roslyn <c>CodeFixProvider</c> exists for this rule.</param>
    /// <param name="analyzerClass">The implementing Roslyn analyzer or generator class name, or null for CLI rules.</param>
    /// <param name="docPage">The owning documentation page under <c>docs/</c> without extension (for example <c>architecture/domain</c>), or null.</param>
    /// <param name="invalidExample">Compact code snippet illustrating a rule violation, or null.</param>
    /// <param name="validExample">Compact code snippet illustrating compliant code, or null.</param>
    public ExecutableRule(
        string id,
        RuleEngine engine,
        string category,
        string severity,
        string title,
        string summary,
        string guidance,
        bool hasCodeFix,
        string? analyzerClass = null,
        string? docPage = null,
        string? invalidExample = null,
        string? validExample = null)
    {
        Id = id;
        Engine = engine;
        Category = category;
        Severity = severity;
        Title = title;
        Summary = summary;
        Guidance = guidance;
        HasCodeFix = hasCodeFix;
        AnalyzerClass = analyzerClass;
        DocPage = docPage;
        InvalidExample = invalidExample;
        ValidExample = validExample;
    }

    /// <summary>Gets the stable rule identifier.</summary>
    public string Id { get; }

    /// <summary>Gets the enforcement engine that owns this rule.</summary>
    public RuleEngine Engine { get; }

    /// <summary>Gets the rule category or layer grouping.</summary>
    public string Category { get; }

    /// <summary>Gets the default enforcement severity or CLI check level.</summary>
    public string Severity { get; }

    /// <summary>Gets the short human-readable title.</summary>
    public string Title { get; }

    /// <summary>Gets the rule explanation.</summary>
    public string Summary { get; }

    /// <summary>Gets actionable remediation guidance.</summary>
    public string Guidance { get; }

    /// <summary>Gets a value indicating whether an IDE/CLI Roslyn code fix exists.</summary>
    public bool HasCodeFix { get; }

    /// <summary>Gets the implementing Roslyn analyzer class name when enforced by Roslyn.</summary>
    public string? AnalyzerClass { get; }

    /// <summary>Gets the owning documentation page under <c>docs/</c> without extension, or null.</summary>
    public string? DocPage { get; }

    /// <summary>Gets a compact invalid snippet illustrating a violation, or null.</summary>
    public string? InvalidExample { get; }

    /// <summary>Gets a compact valid snippet illustrating compliant code, or null.</summary>
    public string? ValidExample { get; }
}
