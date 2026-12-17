using LiteSpec.Cli.Tests.Support;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Writes the shared explanations, phrase actors and cast records the term phrase tests run against.</summary>
static class TermPhraseSupport
{
    /// <summary>Writes three actor records carrying the same summary sentence, so the phrase it names counts as repeated product vocabulary.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="stem">The actor name stem keeping the three records distinct.</param>
    /// <param name="sentence">The summary sentence each record carries.</param>
    public static void WritePhraseActors(string root, string stem, string sentence)
    {
        foreach (var name in new[] { $"{stem}-one", $"{stem}-two", $"{stem}-three" })
        {
            TestRecords.Write(
                root,
                $".litespec/intent/actors/{name}.yaml",
                $$"""
                {
                  "type": "actor",
                  "id": "actor/{{name}}",
                  "title": "Assistant {{name}}",
                  "summary": "{{sentence}}",
                  "kind": "person",
                  "belongsToTeam": false,
                  "holds": ["role/librarian"]
                }
                """);
        }
    }

    /// <summary>Writes the same explanation body to the three shared records.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="markdown">The explanation Markdown.</param>
    public static void ExplainShared(string root, string markdown)
    {
        TestRecords.Explain(root, ".litespec/intent/actors/librarian/librarian.md", markdown);
        TestRecords.Explain(root, ".litespec/intent/actors/reader/reader.md", markdown);
        TestRecords.Explain(root, ".litespec/intent/problems/overdue-loans-pile-up/overdue-loans-pile-up.md", markdown);
    }

    /// <summary>A cast with no entries, which the cast explanation tests use.</summary>
    public const string FixtureCast = """
        type: cast
        id: cast/fixture
        title: Fixture Cast
        """;

    /// <summary>Writes the cast record the term check reads for cast names, and its explanation when one is given.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    /// <param name="yaml">The cast record YAML.</param>
    /// <param name="explanation">The cast explanation Markdown, or null for none.</param>
    public static void WriteCast(string root, string yaml, string? explanation = null)
    {
        var path = Path.Combine(root, ".litespec", "cast.yaml");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, yaml);

        if (explanation is not null)
        {
            File.WriteAllText(Path.ChangeExtension(path, ".md"), explanation);
        }
    }
}
