namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>The imports, script body and markup of one template route, before the shared skeleton wraps them.</summary>
internal sealed class RouteParts
{
    /// <summary>Gets the names the route imports from the template module, such as the labels type.</summary>
    public List<string> TemplateTypes { get; } = [];

    /// <summary>Gets the names the route imports from the shared template helpers.</summary>
    public List<string> HelperTypes { get; } = [];

    /// <summary>Gets whole import lines the route needs beyond the template, the helpers and the contracts.</summary>
    public List<string> ExtraImports { get; } = [];

    /// <summary>Gets the script lines after the contract lookup, without indentation.</summary>
    public List<string> Body { get; } = [];

    /// <summary>Gets the attributes of the template element, after contract, entry formats and labels.</summary>
    public List<string> Attributes { get; } = [];

    /// <summary>Gets a value indicating whether the template takes the screen contract as a prop.</summary>
    public bool TakesContract { get; init; } = true;

    /// <summary>Gets a value indicating whether the template takes the entry point formats as a prop.</summary>
    public bool TakesEntryFormats { get; init; } = true;
}
