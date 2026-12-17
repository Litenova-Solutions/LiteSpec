using System.Text.Json;
using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Shared builders for the dependency check cases.</summary>
static class DependencyCheckSupport
{
    internal static void AssertNoDependencyFindings(CliResult check)
    {
        Assert.DoesNotContain("dependency-undeclared", check.Output);
        Assert.DoesNotContain("dependency-version-drift", check.Output);
        Assert.DoesNotContain("dependency-license-unknown", check.Output);
        Assert.DoesNotContain("admission-invalid", check.Output);
    }

    internal static void ConfigureSbom(string root)
    {
        var file = Path.Combine(root, ".litespec/project.yaml");
        var node = RecordText.Read(file)!.AsObject();
        node["paths"]!.AsObject()["sbom"] = new JsonArray(".litespec/proof/sbom");
        node["dependencies"] = new JsonObject { ["licenses"] = new JsonArray("MIT", "Apache-2.0") };
        File.WriteAllText(file, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static void ConfigureSbomPath(string root, string sbom)
    {
        ConfigureSbom(root);
        var file = Path.Combine(root, ".litespec/project.yaml");
        var node = RecordText.Read(file)!.AsObject();
        node["paths"]!.AsObject()["sbom"] = new JsonArray(sbom);
        File.WriteAllText(file, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static void WriteDecision(string root, string admitsJson)
    {
        TestRecords.Write(root, ".litespec/implementation/decisions/0099-admit-extra-package.yaml", DecisionJson("decision/0099-admit-extra-package", admitsJson));
        TestRecords.Explain(root, ".litespec/implementation/decisions/0099-admit-extra-package.md", DecisionExplanation);
    }

    internal static void WriteFollower(string root) =>
        Write(root, "apps/api/src/Modules/Library.Lending/Application/ExtraPackageAdapter.cs", FollowerFile("decision/0099-admit-extra-package", "ExtraPackageAdapter"));

    internal static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    internal const string DecisionExplanation = """
        # Admit extra package

        The project admits one package that the pins do not name.

        ## Context

        A technical choice needs a package the pins do not name.

        ## Options

        Admit the package, or write the small part of it by hand.

        ## Decision

        The project admits the package with its license and failure behavior.

        ## Consequences

        The project carries one more package to review on each update.

        ## Revisit Conditions

        The package stops receiving security fixes.
        """;

    internal static string DecisionJson(string id, string admitsJson) =>
        "{\n"
        + "  \"type\": \"decision\",\n"
        + $"  \"id\": \"{id}\",\n"
        + "  \"title\": \"Admit extra package\",\n"
        + "  \"options\": [\n"
        + "    {\"name\": \"Library\", \"pros\": \"It fits.\", \"cons\": \"It costs.\"},\n"
        + "    {\"name\": \"Hand written\", \"pros\": \"No package.\", \"cons\": \"More code.\"}\n"
        + "  ],\n"
        + "  \"choice\": \"Library\",\n"
        + "  \"consequences\": \"The package joins the bill of materials with its license.\",\n"
        + "  \"reopenedWhen\": \"The library stops fitting.\",\n"
        + "  \"basedOn\": [\"requirement/borrowing.loan-period-days\"],\n"
        + $"  \"admits\": {admitsJson}\n"
        + "}\n";

    internal static string FollowerFile(string decisionId, string className) =>
        "namespace Library.Application.Lending.Loans;\n"
        + "\n"
        + "/// <summary>Follows its admitting decision.</summary>\n"
        + $"/// <follows>{decisionId}</follows>\n"
        + $"internal sealed class {className}\n"
        + "{\n"
        + "    public string Describe(string input) => \"Admitted: \" + input;\n"
        + "}\n";

    internal static string SpdxDoc(params (string Name, string Version, string License, string Purl)[] direct)
    {
        var packages = string.Join(",\n", direct.Select((entry, index) =>
            "    {\n"
            + $"      \"SPDXID\": \"SPDXRef-Package-{index}\",\n"
            + $"      \"name\": \"{entry.Name}\",\n"
            + $"      \"versionInfo\": \"{entry.Version}\",\n"
            + "      \"supplier\": \"Organization: Test\",\n"
            + "      \"downloadLocation\": \"NOASSERTION\",\n"
            + "      \"filesAnalyzed\": false,\n"
            + $"      \"licenseConcluded\": \"{entry.License}\",\n"
            + $"      \"licenseDeclared\": \"{entry.License}\",\n"
            + "      \"copyrightText\": \"NOASSERTION\",\n"
            + "      \"externalRefs\": [\n"
            + "        {\n"
            + "          \"referenceCategory\": \"PACKAGE-MANAGER\",\n"
            + "          \"referenceType\": \"purl\",\n"
            + $"          \"referenceLocator\": \"{entry.Purl}\"\n"
            + "        }\n"
            + "      ]\n"
            + "    }"));

        var depends = string.Join(",\n", direct.Select((_, index) =>
            "    {\n"
            + "      \"spdxElementId\": \"SPDXRef-Package-Root\",\n"
            + "      \"relationshipType\": \"DEPENDS_ON\",\n"
            + $"      \"relatedSpdxElement\": \"SPDXRef-Package-{index}\"\n"
            + "    }"));

        return
            "{\n"
            + "  \"spdxVersion\": \"SPDX-2.3\",\n"
            + "  \"dataLicense\": \"CC0-1.0\",\n"
            + "  \"SPDXID\": \"SPDXRef-DOCUMENT\",\n"
            + "  \"name\": \"library-api\",\n"
            + "  \"documentNamespace\": \"https://library.example/sbom/api\",\n"
            + "  \"creationInfo\": {\"created\": \"2026-10-01T00:00:00Z\", \"creators\": [\"Tool: test\"]},\n"
            + "  \"packages\": [\n"
            + "    {\n"
            + "      \"SPDXID\": \"SPDXRef-Package-Root\",\n"
            + "      \"name\": \"Library.WebApi\",\n"
            + "      \"versionInfo\": \"1.0.0\",\n"
            + "      \"supplier\": \"Organization: Library\",\n"
            + "      \"downloadLocation\": \"NOASSERTION\",\n"
            + "      \"filesAnalyzed\": false,\n"
            + "      \"licenseConcluded\": \"NOASSERTION\",\n"
            + "      \"licenseDeclared\": \"NOASSERTION\",\n"
            + "      \"copyrightText\": \"NOASSERTION\"\n"
            + (packages.Length > 0 ? "    },\n" + packages + "\n" : "    }\n")
            + "  ],\n"
            + "  \"relationships\": [\n"
            + "    {\n"
            + "      \"spdxElementId\": \"SPDXRef-DOCUMENT\",\n"
            + "      \"relationshipType\": \"DESCRIBES\",\n"
            + "      \"relatedSpdxElement\": \"SPDXRef-Package-Root\"\n"
            + (depends.Length > 0 ? "    },\n" + depends + "\n" : "    }\n")
            + "  ]\n"
            + "}\n";
    }

    internal static string CycloneDxDoc(params (string Name, string Version, string License, bool Expression, string Purl)[] direct)
    {
        var components = string.Join(",\n", direct.Select((entry, index) =>
            "    {\n"
            + $"      \"bom-ref\": \"pkg-{index}\",\n"
            + "      \"type\": \"library\",\n"
            + $"      \"name\": \"{entry.Name}\",\n"
            + $"      \"version\": \"{entry.Version}\",\n"
            + $"      \"purl\": \"{entry.Purl}\",\n"
            + "      \"licenses\": [\n"
            + (entry.Expression ? $"        {{\"expression\": \"{entry.License}\"}}\n" : $"        {{\"license\": {{\"id\": \"{entry.License}\"}}}}\n")
            + "      ]\n"
            + "    }"));

        var depends = string.Join(", ", direct.Select((_, index) => $"\"pkg-{index}\""));

        return
            "{\n"
            + "  \"bomFormat\": \"CycloneDX\",\n"
            + "  \"specVersion\": \"1.6\",\n"
            + "  \"version\": 1,\n"
            + "  \"metadata\": {\"component\": {\"bom-ref\": \"root\", \"type\": \"application\", \"name\": \"Library.WebApi\"}},\n"
            + "  \"components\": [\n"
            + components + "\n"
            + "  ],\n"
            + "  \"dependencies\": [\n"
            + $"    {{\"ref\": \"root\", \"dependsOn\": [{depends}]}}\n"
            + "  ]\n"
            + "}\n";
    }

    internal const string CompleteAdmits = """[{"package": "nuget:UnknownLib", "layer": "Infrastructure", "license": "MIT", "location": "in-process", "onFailure": "The download fails and the page stays readable."}]""";

    internal const string IncompleteAdmits = """[{"package": "nuget:UnknownLib", "layer": "Infrastructure", "license": "MIT", "location": "in-process"}]""";

    internal const string GplAdmits = """[{"package": "nuget:UnknownLib", "layer": "Infrastructure", "license": "GPL-3.0-only", "location": "in-process", "onFailure": "The download fails and the page stays readable."}]""";
}
