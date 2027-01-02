namespace LiteSpec.Model;

/// <summary>The enforcement engine that owns an executable LiteSpec rule.</summary>
public enum RuleEngine
{
    /// <summary>Compile-time Roslyn analyzer or source generator diagnostic (<c>LS1xxx</c> through <c>LS5xxx</c>).</summary>
    Roslyn,

    /// <summary>Cross-repository specification, coverage, or model check executed by the LiteSpec CLI.</summary>
    Cli,
}
