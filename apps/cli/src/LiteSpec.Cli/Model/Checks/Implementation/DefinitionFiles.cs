namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>Finds the pipeline definition files of a use case: in its Definitions folder, or beside its handler.</summary>
/// <follows>litespec/core/backend-application#use-this-use-case-layout</follows>
internal static class DefinitionFiles
{
    /// <summary>The optional subfolder of an Application use case folder that holds its pipeline definitions.</summary>
    const string DefinitionsFolder = "Definitions";

    /// <summary>Returns the path of a definition file: the Definitions subfolder copy when it exists, otherwise the path beside the handler, with the synced generated copy as the fallback in either folder when no hand-written copy exists.</summary>
    /// <param name="useCaseFolder">The Application use case folder that holds the handler.</param>
    /// <param name="definition">The definition type name, such as SubmitExpenseCommandAuditDefinition.</param>
    /// <returns>The file path to read; it may not exist.</returns>
    public static string Locate(string useCaseFolder, string definition)
    {
        var nested = Path.Combine(useCaseFolder, DefinitionsFolder, definition + ".cs");

        if (File.Exists(nested))
        {
            return nested;
        }

        var nestedGenerated = Path.Combine(useCaseFolder, DefinitionsFolder, definition + ".generated.cs");

        if (File.Exists(nestedGenerated))
        {
            return nestedGenerated;
        }

        var beside = Path.Combine(useCaseFolder, definition + ".cs");

        return File.Exists(beside) ? beside : Path.Combine(useCaseFolder, definition + ".generated.cs");
    }

    /// <summary>Lists the definition files matching a pattern in the use case folder and its Definitions subfolder, including the synced generated copies of the same pattern.</summary>
    /// <param name="useCaseFolder">The Application use case folder that holds the handler.</param>
    /// <param name="pattern">The file name pattern, such as *AuditDefinition.cs.</param>
    /// <returns>The matching files.</returns>
    public static string[] List(string useCaseFolder, string pattern)
    {
        var nested = Path.Combine(useCaseFolder, DefinitionsFolder);
        var generatedPattern = pattern.EndsWith(".cs", StringComparison.Ordinal)
            ? pattern[..^".cs".Length] + ".generated.cs"
            : null;
        var beside = Directory.GetFiles(useCaseFolder, pattern);
        var nestedFiles = Directory.Exists(nested) ? Directory.GetFiles(nested, pattern) : [];

        if (generatedPattern is not null)
        {
            beside = [.. beside, .. Directory.GetFiles(useCaseFolder, generatedPattern)];
            nestedFiles = [.. nestedFiles, .. (Directory.Exists(nested) ? Directory.GetFiles(nested, generatedPattern) : [])];
        }

        return [.. beside, .. nestedFiles];
    }
}
