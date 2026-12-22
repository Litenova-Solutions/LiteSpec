using LiteSpec.Cli.Model.Records;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the permission ids the records declare: per module a C# constant class, and
///     for a TypeScript client one file with the ids as a const object and their union type.
///     The C# file lands at <c>{Module}/Application/Security/{Module}Permissions.generated.cs</c>
///     in namespace <c>{Module}</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class PermissionsRenderer
{
    /// <summary>
    ///     Renders one module's permissions as C#: a public static class with one public
    ///     const string per permission, named from the permission name in PascalCase with
    ///     the permission id as its value, and documented with the permission's meaning.
    /// </summary>
    /// <param name="module">The record module name.</param>
    /// <param name="permissions">The module's permission records.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(string module, IReadOnlyList<Record> permissions, string @namespace)
    {
        var name = SyncNaming.ModulePascal(module);
        var lines = new List<string>(SyncNaming.FileHeaderLines());

        lines.Add($"namespace {@namespace};");
        lines.Add("");
        lines.Add($"/// <summary>The permissions the {module} module declares.</summary>");
        lines.Add(SyncNaming.ImplementsLine($"module/{SyncNaming.Kebab(module)}", "wiring"));
        lines.Add("/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>");
        lines.Add($"public static class {name}Permissions");
        lines.Add("{");

        foreach (var permission in permissions.OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var key = permission.Id.StartsWith("permission/", StringComparison.Ordinal)
                ? permission.Id["permission/".Length..]
                : permission.Id;

            lines.AddRange(SyncNaming.XmlDocLines(MeaningOf(permission), "    "));
            lines.Add($"    public const string {SyncNaming.ConstName(key)} = \"{SyncNaming.EscapeLiteral(permission.Id)}\";");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     Renders every declared permission id as TypeScript: a const object of ids and their union type.
    /// </summary>
    /// <param name="permissions">Every declared permission record with its module.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderTypeScript(IReadOnlyList<(string Module, Record Permission)> permissions)
    {
        var ordered = permissions.OrderBy(entry => entry.Permission.Id, StringComparer.Ordinal).ToList();
        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "export const permissions = {",
        };

        foreach (var (module, permission) in ordered)
        {
            var key = permission.Id.StartsWith("permission/", StringComparison.Ordinal)
                ? permission.Id["permission/".Length..]
                : permission.Id;

            lines.Add($"  {SyncNaming.ModulePascal(module)}{SyncNaming.ConstName(key)}: \"{SyncNaming.EscapeLiteral(permission.Id)}\",");
        }

        lines.Add("} as const;");
        lines.Add("export type PermissionId = (typeof permissions)[keyof typeof permissions];");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The permission's meaning, or its title when it states no meaning.</summary>
    /// <param name="permission">The permission record.</param>
    /// <returns>The meaning text.</returns>
    private static string MeaningOf(Record permission) =>
        permission.Field(LiteSpec.Model.RecordFields.Meaning) ?? permission.Title;
}
