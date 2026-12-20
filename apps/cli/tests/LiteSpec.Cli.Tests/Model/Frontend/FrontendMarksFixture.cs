using System.Text.Json.Nodes;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Frontend;

/// <summary>Copies a frontend-marks fixture consumer and checks its model in process.</summary>
static class FrontendMarksFixture
{
    /// <summary>Copies <c>Fixtures/frontend-marks-&lt;name&gt;</c> to a fresh temp folder; the caller deletes it.</summary>
    /// <param name="name">The fixture after <c>frontend-marks-</c>: <c>clean</c>, <c>missing</c>, and the rest.</param>
    /// <returns>The temp folder holding the prepared fixture.</returns>
    public static TempFolder Prepare(string name)
    {
        var temp = TestCli.Temp("frontend-marks");

        try
        {
            CopyContents(TestCli.Fixture($"frontend-marks-{name}"), temp.Path);
            return temp;
        }
        catch
        {
            temp.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Declares the generated API client on the fixture's Svelte frontend and writes the current
    ///     project schema version: the sync screen slices require a declared client contract and
    ///     generated folder, and the project schema admits only schema version 2.
    /// </summary>
    /// <param name="root">The prepared fixture folder.</param>
    public static void DeclareApiClient(string root)
    {
        var file = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(file)!.AsObject();
        project["schemaVersion"] = 2;

        if (project["frontends"] is JsonArray frontends)
        {
            foreach (var node in frontends)
            {
                if (node is JsonObject frontend && frontend["name"]?.GetValue<string>() == "web")
                {
                    frontend["client"] = new JsonObject
                    {
                        ["contract"] = "packages/api/openapi/openapi.json",
                        ["generated"] = "packages/api/src/generated",
                    };
                }
            }
        }

        File.WriteAllText(file, project.ToJsonString());
    }

    /// <summary>Builds the model for the prepared fixture.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The built model.</returns>
    public static ProjectModel Build(string root) =>
        ModelBuilder.Build(ConsumerConfig.Load(root));

    /// <summary>Builds the model for the prepared fixture and runs every check.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <returns>The reported findings.</returns>
    public static IReadOnlyList<Finding> Check(string root)
    {
        var config = ConsumerConfig.Load(root);
        var model = ModelBuilder.Build(config);

        return Checker.Check(model).Findings;
    }

    /// <summary>The findings carrying the code.</summary>
    /// <param name="findings">The findings to filter.</param>
    /// <param name="code">The finding code to keep.</param>
    /// <returns>The frontend-mark findings whose code matches, in the order reported.</returns>
    public static List<Finding> WithCode(IReadOnlyList<Finding> findings, string code) =>
        findings.Where(finding => finding.Code == code).ToList();

    static void CopyContents(string source, string target)
    {
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }

        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }
    }
}
