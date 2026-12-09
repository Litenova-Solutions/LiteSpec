namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>Finds the pipeline definition files of a use case: in its Definitions folder, or beside its handler.</summary>
/// <follows>litespec/core/backend-application#use-this-use-case-layout</follows>
internal static class DefinitionFiles
{
    /// <summary>The optional subfolder of an Application use case folder that holds its pipeline definitions.</summary>
    const string DefinitionsFolder = "Definitions";

    /// <summary>Returns the path of a definition file: the Definitions subfolder copy when it exists, otherwise the path beside the handler.</summary>
    /// <param name="useCaseFolder">The Application use case folder that holds the handler.</param>
    /// <param name="definition">The definition type name, such as SubmitExpenseCommandAuditDefinition.</param>
    /// <returns>The file path to read; it may not exist.</returns>
    public static string Locate(string useCaseFolder, string definition)
    {
        var nested = Path.Combine(useCaseFolder, DefinitionsFolder, definition + ".cs");
        return File.Exists(nested) ? nested : Path.Combine(useCaseFolder, definition + ".cs");
    }

    /// <summary>Lists the definition files matching a pattern in the use case folder and its Definitions subfolder.</summary>
    /// <param name="useCaseFolder">The Application use case folder that holds the handler.</param>
    /// <param name="pattern">The file name pattern, such as *AuditDefinition.cs.</param>
    /// <returns>The matching files.</returns>
    public static string[] List(string useCaseFolder, string pattern)
    {
        var nested = Path.Combine(useCaseFolder, DefinitionsFolder);
        var beside = Directory.GetFiles(useCaseFolder, pattern);
        return Directory.Exists(nested) ? [.. beside, .. Directory.GetFiles(nested, pattern)] : beside;
    }
}
