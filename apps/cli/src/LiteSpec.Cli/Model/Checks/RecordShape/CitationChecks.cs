using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using static LiteSpec.Cli.Model.Checks.FindingText;
using static LiteSpec.Cli.Model.Checks.ProseText;

namespace LiteSpec.Cli.Model.Checks.RecordShape;

/// <summary>The citation checks: every cited identifier resolves to a record or a shared provision, in record fields and code and test comments. Backticked identifiers in record fields belong to the prose check, and link targets there belong to the link check.</summary>
/// <follows>litespec/core/language#resolve-every-identifier-citation</follows>
internal static class CitationChecks
{
    /// <summary>Reports a citation resolving to no record.</summary>
    /// <param name="model">The loaded project model that holds every record and scanned comment.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings)
    {
        // Warm the by-id index before the parallel scans read it; its lazy
        // build is not safe to race.
        _ = model.ById;

        var records = model.Records;
        var recordFindings = new List<Finding>?[records.Count];

        Parallel.For(
            0,
            records.Count,
            index => recordFindings[index] = RecordCitationsOf(model, records[index]));

        foreach (var found in recordFindings)
        {
            if (found is not null)
            {
                findings.AddRange(found);
            }
        }

        var texts = new List<(string File, string Text, int StartLine)>(
            model.Code.Comments.Count + model.ScreenComments.Count + model.TestComments.Count);

        foreach (var comment in model.Code.Comments)
        {
            texts.Add((comment.File, comment.Text, comment.Line));
        }

        foreach (var comment in model.ScreenComments)
        {
            texts.Add((comment.File, comment.Text, comment.Line));
        }

        foreach (var comment in model.TestComments)
        {
            texts.Add((comment.File, comment.Text, comment.Line));
        }

        var textFindings = new List<Finding>?[texts.Count];

        Parallel.For(
            0,
            texts.Count,
            index =>
            {
                var local = new List<Finding>();
                var text = texts[index];
                CheckTextCitations(model, text.File, text.Text, text.StartLine, local);
                textFindings[index] = local;
            });

        foreach (var found in textFindings)
        {
            if (found is not null)
            {
                findings.AddRange(found);
            }
        }
    }

    /// <summary>Reports each bare citation in one record that resolves to no record or shared provision, and each old-form step citation.</summary>
    /// <param name="model">The loaded project model that holds every record.</param>
    /// <param name="record">The record whose fields are scanned for citations.</param>
    /// <returns>The findings the record raises, in cited identifier order.</returns>
    private static List<Finding> RecordCitationsOf(ProjectModel model, Record record)
    {
        var findings = new List<Finding>();

        if (record.Raw.ValueKind != JsonValueKind.Object)
        {
            return findings;
        }

        var cited = new HashSet<string>(StringComparer.Ordinal);
        var oldForm = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in record.Raw.EnumerateObject())
        {
            if (property.Name is RecordFields.Id or RecordFields.Type)
            {
                continue;
            }

            foreach (var text in StringsOf(property.Value))
            {
                // Every citation form holds a slash, so text without one cannot cite.
                if (!text.Contains('/'))
                {
                    continue;
                }

                // Backticked identifiers belong to the prose check; blanking them
                // keeps their offsets while only bare citations are collected here.
                var prose = WithoutInlineCode(text);

                if (!prose.Contains('/'))
                {
                    continue;
                }

                foreach (Match match in Identifiers.Citation.Matches(prose))
                {
                    cited.Add(Identifiers.TrimCitation(match.Value));
                }

                foreach (Match match in Identifiers.SharedCitation().Matches(prose))
                {
                    cited.Add(match.Value);
                }

                foreach (Match match in OldStepCitation.Matches(prose))
                {
                    oldForm.Add(Identifiers.TrimCitation(match.Value));
                }
            }
        }

        foreach (var id in cited.Order(StringComparer.Ordinal))
        {
            if (!Resolves(model, id))
            {
                findings.Add(new Finding("reference-unknown", $"Record '{record.Id}' cites '{id}', which no record holds.", record.File, record.Line, SubjectOf(record)));
            }
        }

        foreach (var id in oldForm.Order(StringComparer.Ordinal))
        {
            findings.Add(new Finding("reference-unknown", $"Record '{record.Id}' cites '{id}', which names a step in the old flow/name#step form; cite the step id instead.", record.File, record.Line, SubjectOf(record)));
        }

        return findings;
    }

    /// <summary>Reports each citation in one comment that resolves to no record or shared provision.</summary>
    /// <param name="model">The loaded project model that resolves each cited identifier.</param>
    /// <param name="file">The file that holds the comment, shown on each finding.</param>
    /// <param name="text">The code or test comment text whose citations are checked.</param>
    /// <param name="startLine">The one-based line of the comment in its file.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckTextCitations(
        ProjectModel model,
        string file,
        string text,
        int startLine,
        List<Finding> findings)
    {
        // Every citation and record link target holds a slash, so a comment
        // without one cites nothing.
        if (!text.Contains('/'))
        {
            return;
        }

        var cited = new Dictionary<string, int>(StringComparer.Ordinal);
        var starts = LineStarts(text);

        void Collect(MatchCollection matches, Func<string, string> clean)
        {
            foreach (Match match in matches)
            {
                cited.TryAdd(clean(match.Value), startLine + LineOf(starts, match.Index) - 1);
            }
        }

        var oldForm = new Dictionary<string, int>(StringComparer.Ordinal);

        void CollectOldForm(MatchCollection matches)
        {
            foreach (Match match in matches)
            {
                oldForm.TryAdd(Identifiers.TrimCitation(match.Value), startLine + LineOf(starts, match.Index) - 1);
            }
        }

        // A comment is read only here, so every link target and citation in
        // it is collected as written.
        var commentProse = text;

        if (text.Contains("]("))
        {
            CollectLinkTargets(text, starts, startLine, cited, oldForm);
            commentProse = LinkTarget.Replace(text, match => "](" + new string(' ', match.Length - 3) + ")");
        }

        if (commentProse.Contains('/'))
        {
            Collect(Identifiers.Citation.Matches(commentProse), Identifiers.TrimCitation);
            Collect(Identifiers.SharedCitation().Matches(commentProse), value => value);
            CollectOldForm(OldStepCitation.Matches(commentProse));
        }

        foreach (var entry in cited.OrderBy(left => left.Value).ThenBy(left => left.Key, StringComparer.Ordinal))
        {
            if (!Resolves(model, entry.Key))
            {
                findings.Add(new Finding("reference-unknown", $"Citation '{entry.Key}' resolves to no record.", file, entry.Value, null));
            }
        }

        foreach (var entry in oldForm.OrderBy(left => left.Value).ThenBy(left => left.Key, StringComparer.Ordinal))
        {
            findings.Add(new Finding("reference-unknown", $"Citation '{entry.Key}' names a step in the old flow/name#step form; cite the step id instead.", file, entry.Value, null));
        }
    }

    /// <summary>Collects each link target naming a record as a citation of its base identifier.</summary>
    /// <param name="text">The comment text whose link targets are collected.</param>
    /// <param name="starts">The offset of each line start in the text.</param>
    /// <param name="startLine">The one-based line of the first line of the text in its file.</param>
    /// <param name="cited">The cited identifiers with their lines, appended in place.</param>
    /// <param name="oldForm">The old-form step citations with their lines, appended in place.</param>
    private static void CollectLinkTargets(string text, int[] starts, int startLine, Dictionary<string, int> cited, Dictionary<string, int> oldForm)
    {
        // A link target naming a record cites it. Any other target is a file
        // path: a path that starts with a record type's name, such as
        // product/brief.md, is not a citation.
        foreach (Match match in LinkTarget.Matches(text))
        {
            var target = match.Value[2..^1].Trim('<', '>');

            if (LinkChecks.IsRecordTarget(target))
            {
                cited.TryAdd(Identifiers.TrimCitation(Identifiers.BaseId(target)), startLine + LineOf(starts, match.Index) - 1);

                if (Identifiers.TrySplitStep(Identifiers.TrimCitation(target), out _, out _))
                {
                    oldForm.TryAdd(Identifiers.TrimCitation(target), startLine + LineOf(starts, match.Index) - 1);
                }
            }
        }
    }

    /// <summary>Blanks inline code spans, keeping offsets and line breaks, so backticked identifiers are read only by the prose check.</summary>
    /// <param name="text">The text whose code spans are blanked.</param>
    /// <returns>The text with inline code replaced by spaces, keeping every offset and line break.</returns>
    private static string WithoutInlineCode(string text) =>
        text.Contains('`') ? InlineCode.Replace(text, match => Regex.Replace(match.Value, @"[^\r\n]", " ")) : text;

    /// <summary>Decides whether a cited identifier names a record or an admitted shared provision.</summary>
    /// <param name="model">The loaded project model that holds every record and the admitted provision identifiers.</param>
    /// <param name="id">The cited identifier under test.</param>
    /// <returns>True when the identifier resolves to a record or an admitted provision; otherwise false.</returns>
    private static bool Resolves(ProjectModel model, string id)
    {
        if (model.ById.ContainsKey(id))
        {
            return true;
        }

        if (id.StartsWith("litespec/", StringComparison.Ordinal))
        {
            return model.Provisions.Count == 0 || model.Provisions.Contains(id);
        }

        return false;
    }

    /// <summary>Yields each string held by a JSON value, descending into arrays and objects.</summary>
    /// <param name="value">The JSON value whose strings are collected.</param>
    /// <returns>Each string in document order; empty when the value holds no string.</returns>
    private static IEnumerable<string> StringsOf(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text)
        {
            yield return text;
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in value.EnumerateArray())
            {
                foreach (var nested in StringsOf(entry))
                {
                    yield return nested;
                }
            }
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                foreach (var nested in StringsOf(property.Value))
                {
                    yield return nested;
                }
            }
        }
    }

    /// <summary>Matches one step citation in the old flow/name#step form, so it is reported as old rather than resolved through its flow.</summary>
    private static readonly Regex OldStepCitation = new(@"(?<![A-Za-z0-9_./-])flow/[A-Za-z0-9][A-Za-z0-9._-]*#[A-Za-z0-9][A-Za-z0-9._-]*", RegexOptions.Compiled);

    /// <summary>Matches one Markdown link target, so file paths are blanked before citations are read.</summary>
    private static readonly Regex LinkTarget = new(@"\]\([^)\s]*\)", RegexOptions.Compiled);

    /// <summary>Matches one inline code span delimited by single backticks.</summary>
    private static readonly Regex InlineCode = new(@"`[^`\r\n]*`", RegexOptions.Compiled);
}
