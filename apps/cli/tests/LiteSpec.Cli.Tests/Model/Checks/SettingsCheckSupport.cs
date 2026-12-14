using System.Text.Json.Nodes;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Shared builders for the setting check cases.</summary>
static class SettingsCheckSupport
{
    internal static string FindingLine(string output, string code, string part) =>
        output.Split('\n').Single(candidate =>
            candidate.Contains($"[{code}]", StringComparison.Ordinal)
            && candidate.Contains(part, StringComparison.Ordinal));

    internal static void Write(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    internal static void AddTemplateStore(string root, string store)
    {
        var file = Path.Combine(root, ".litespec/project.yaml");
        var project = RecordText.Read(file)!.AsObject();
        var dotnet = (JsonObject)((JsonObject)project["stackConfig"]!)["dotnet"]!;
        dotnet["templateStore"] = store;
        File.WriteAllText(file, project.ToJsonString());
    }

    internal static string SettingJson(string id, string title, string setBy, string? path)
    {
        var pathLine = path is null ? "" : ",\n  \"configurationPath\": \"" + path + "\"";

        return "{\n"
            + "  \"type\": \"setting\",\n"
            + "  \"id\": \"" + id + "\",\n"
            + "  \"title\": \"" + title + "\",\n"
            + "  \"value\": {\n"
            + "    \"type\": \"integer\",\n"
            + "    \"default\": 5,\n"
            + "    \"range\": \"1-10\",\n"
            + "    \"unit\": \"loans\",\n"
            + "    \"outOfRange\": \"refuse\"\n"
            + "  },\n"
            + "  \"setBy\": \"" + setBy + "\"" + pathLine + ",\n"
            + "  \"fulfills\": [\n"
            + "    \"requirement/borrowing.max-active-loans\"\n"
            + "  ]\n"
            + "}\n";
    }

    internal static string NotificationJson(string id, string title, string template, params string[] parameters)
    {
        var paramsList = string.Join(", ", parameters.Select(parameter => "\"" + parameter + "\""));

        return "{\n"
            + "  \"type\": \"notification\",\n"
            + "  \"id\": \"" + id + "\",\n"
            + "  \"title\": \"" + title + "\",\n"
            + "  \"template\": \"" + template + "\",\n"
            + "  \"audience\": [\n    \"actor/reader\"\n  ],\n"
            + "  \"channels\": [\n    \"email\"\n  ],\n"
            + "  \"via\": \"external-system/text-gateway\",\n"
            + "  \"frequency\": \"once\",\n"
            + "  \"deduplicationKey\": \"loan-due per loan\",\n"
            + "  \"parameters\": [" + paramsList + "],\n"
            + "  \"locale\": \"en\",\n"
            + "  \"fulfills\": [\n    \"requirement/borrowing.max-active-loans\"\n  ]\n"
            + "}\n";
    }

    internal static string OptionsClass(string settingId, string section, params string[] properties)
    {
        var declared = string.Join("\n", properties.Select(property => "    public int " + property + " { get; init; }"));

        return "namespace Library.Application.Lending.Loans;\n\n"
            + "/// <summary>The lending settings bound from configuration.</summary>\n"
            + "/// <implements>" + settingId + "</implements>\n"
            + "public sealed class LendingOptions\n{\n"
            + "    public const string SectionName = \"" + section + "\";\n\n"
            + declared + "\n"
            + "}\n";
    }

    internal static string MethodlessHelper(string recordId, string className)
    {
        return "namespace Library.Application.Lending.Loans;\n\n"
            + "/// <summary>Lending reading state held for one use case.</summary>\n"
            + "/// <implements>" + recordId + "</implements>\n"
            + "public sealed class " + className + "\n{\n"
            + "    public string Name { get; init; } = \"\";\n"
            + "}\n";
    }

    internal static string TemplateStore(params (string Key, string Subject, string Body)[] entries)
    {
        var declared = string.Join(
            "\n",
            entries.Select(entry =>
                "        [\"" + entry.Key + "\"] = new MessageTemplate(\n"
                + "            \"" + entry.Subject + "\",\n"
                + "            \"" + entry.Body + "\"),"));

        return "using System.Collections.Generic;\n\n"
            + "namespace Library.Application.Lending;\n\n"
            + "/// <summary>One notification template: its subject and its body.</summary>\n"
            + "public sealed record MessageTemplate(string Subject, string Body);\n\n"
            + "/// <summary>The notification templates, keyed by template key.</summary>\n"
            + "public static class MessageTemplates\n{\n"
            + "    /// <summary>The templates, keyed by template key.</summary>\n"
            + "    public static readonly Dictionary<string, MessageTemplate> Templates = new()\n"
            + "    {\n"
            + declared + "\n"
            + "    };\n"
            + "}\n";
    }

    internal static string PairFormStore(params (string Key, string Text)[] entries)
    {
        var declared = string.Join(
            "\n",
            entries.Select(entry => "        { \"" + entry.Key + "\", \"" + entry.Text + "\" },"));

        return "using System.Collections.Generic;\n\n"
            + "namespace Library.Application.Lending;\n\n"
            + "/// <summary>The notification templates, keyed by template key.</summary>\n"
            + "public static class MessageTemplates\n{\n"
            + "    /// <summary>The templates, keyed by template key.</summary>\n"
            + "    public static readonly Dictionary<string, string> Templates = new()\n"
            + "    {\n"
            + declared + "\n"
            + "    };\n"
            + "}\n";
    }
}
