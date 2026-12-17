using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using LiteSpec.Model;
using LiteSpec.Standards;

namespace LiteSpec.Maintain.Validate.Repository;

/// <summary>The link check: every relative link in a page resolves to a file, and every record link names a record that exists.</summary>
/// <follows>litespec/core/authoring#run-repeatable-authoring-checks</follows>
internal sealed partial class LinkValidator
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="LinkValidator"/> class.
    /// </summary>
    /// <param name="context">The shared validation context.</param>
    public LinkValidator(ValidationContext context)
    {
        Context = context;
    }

    /// <summary>Gets the shared validation context.</summary>
    private ValidationContext Context { get; }

    // A record citation as a link target: a record type, a slash, and the record
    // name. The book resolves it to the record file.
    /// <summary>The pattern of a record identifier link target.</summary>
    internal static readonly Regex RecordLinkTarget = new(
        $"^(?:{string.Join("|", RecordTypes.All.OrderBy(kind => kind, StringComparer.Ordinal).Select(Regex.Escape))})/[A-Za-z0-9][A-Za-z0-9._-]*$",
        RegexOptions.Compiled);

    /// <summary>Checks that every link and anchor in the given files resolves.</summary>
    /// <param name="files">The files to check.</param>
    internal void CheckLinks(List<string> files) => CheckLinks(files, null);

    /// <summary>Checks that every link and anchor in the given files resolves, reusing pages a caller already read.</summary>
    /// <param name="files">The files to check.</param>
    /// <param name="sharedReaders">The read pages by repository-relative path, or null to read every file here.</param>
    internal void CheckLinks(List<string> files, IReadOnlyDictionary<string, PageReader>? sharedReaders)
    {
        var root = Context.Root;
        var add = Context.Add;
        var known = RecordsValidator.OwnRecordIds(root);
        known.UnionWith(RecordsValidator.ExampleRecordIds(root));

        // A file outside the shared reads is read on first use and kept for the rest of
        // this check, so an anchor target linked from many pages parses once.
        var fallback = new ConcurrentDictionary<string, PageReader>(StringComparer.Ordinal);
        PageReader ReaderFor(string file) =>
            sharedReaders is not null && sharedReaders.TryGetValue(PathText.Relative(root, file), out var shared)
                ? shared
                : fallback.GetOrAdd(file, path => PageReader.Parse(FileText.ReadText(path)));

        // Each file's findings stay in its own slot and merge in file order afterward,
        // so the parallel reads never reorder the diagnostics.
        var slots = new List<StandardsDiagnostic>?[files.Count];
        Parallel.ForEach(Enumerable.Range(0, files.Count), index =>
        {
            var file = files[index];
            var reader = ReaderFor(file);
            var relative = PathText.Relative(root, file);
            var found = new List<StandardsDiagnostic>();
            void Refuse(int line, string code, string message) => found.Add(new StandardsDiagnostic(FileText.Slash(relative), line, code, message));

            foreach (var link in reader.Links)
            {
                var href = link.Target.Trim();
                if (AbsoluteUriPattern().IsMatch(href))
                {
                    continue;
                }

                var parts = href.Split('#');
                var targetPart = parts[0];
                var anchor = parts.Length > 1 ? parts[1] : "";

                // A link whose target is a known record identifier cites that record;
                // the book resolves it, so the file check below does not apply. An
                // unknown identifier falls through and reports as a broken link.
                if (targetPart.Length > 0 && RecordLinkTarget.IsMatch(targetPart) && known.Contains(targetPart))
                {
                    continue;
                }

                if (!TryDecodeURIComponent(targetPart, out var decoded))
                {
                    Refuse(link.Line, MaintainerDiagnostics.Codes.LinkBroken, $"link target '{href}' holds a malformed percent escape");
                    continue;
                }

                var target = targetPart.Length > 0
                    ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, decoded))
                    : file;
                if (targetPart.Length > 0 && !File.Exists(target) && !Directory.Exists(target))
                {
                    Refuse(link.Line, MaintainerDiagnostics.Codes.LinkBroken, $"link target '{href}' does not exist");
                    continue;
                }

                if (anchor.Length > 0 && (File.Exists(target) || Directory.Exists(target)) && target.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                {
                    var targetReader = ReaderFor(target);
                    if (!targetReader.Anchors.Contains(anchor))
                    {
                        Refuse(link.Line, MaintainerDiagnostics.Codes.AnchorBroken, $"anchor '#{anchor}' does not exist in '{PathText.Relative(root, target)}'");
                    }
                }
            }

            slots[index] = found;
        });

        foreach (var slot in slots)
        {
            if (slot is not null)
            {
                foreach (var diagnostic in slot)
                {
                    add(diagnostic.Relative, diagnostic.Line, diagnostic.Code, diagnostic.Message);
                }
            }
        }
    }

    /// <summary>Tries to decode a percent-escaped link target.</summary>
    /// <param name="value">The escaped target.</param>
    /// <param name="decoded">The decoded target.</param>
    /// <returns>True when the target decodes.</returns>
    internal static bool TryDecodeURIComponent(string value, out string decoded)
    {
        try
        {
            decoded = DecodeURIComponent(value);
            return true;
        }
        catch (InvalidOperationException)
        {
            decoded = value;
            return false;
        }
    }

    /// <summary>Decodes a percent-escaped link target.</summary>
    /// <param name="value">The escaped target.</param>
    /// <returns>The decoded target.</returns>
    private static string DecodeURIComponent(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] == '%' && (index + 2 > value.Length - 1 || !Uri.IsHexDigit(value[index + 1]) || !Uri.IsHexDigit(value[index + 2])))
            {
                throw new InvalidOperationException($"Malformed escape in link target '{value}'.");
            }
        }

        return Uri.UnescapeDataString(value);
    }

    /// <summary>Gets the pattern that matches an absolute link target.</summary>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(@"^(?:https?:|mailto:)")] internal static partial Regex AbsoluteUriPattern();
}
