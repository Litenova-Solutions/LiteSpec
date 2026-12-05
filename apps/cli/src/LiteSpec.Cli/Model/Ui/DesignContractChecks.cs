using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using LiteSpec.Standards;

namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The design-contract checks of the UI validator: the contract the shared
///     package publishes, against its schema and its required sections.
/// </summary>
/// <follows>litespec/packs/svelte/ui-package#declare-one-visual-reference</follows>
/// <follows>litespec/packs/svelte/ui-package#compose-one-page-type-per-route</follows>
sealed class DesignContractChecks
{
    /// <summary>The state of the run.</summary>
    readonly UiSession session;

    /// <summary>The sections a design contract carries.</summary>
    static readonly string[] DesignSections =
    [
        "Baseline", "Tokens", "Page Types", "Vocabulary", "Motion", "Browser Support",
    ];

    /// <summary>An H2 heading of a Markdown page.</summary>
    static readonly Regex SectionHeading = new("^##\\s+(.+?)\\s*$", RegexOptions.Compiled | RegexOptions.Multiline);

    /// <summary>
    ///     Initializes a new instance of the <see cref="DesignContractChecks"/> class.
    /// </summary>
    /// <param name="session">The state of the run.</param>
    public DesignContractChecks(UiSession session)
    {
        this.session = session;
    }

    /// <summary>The H2 names a Markdown page carries, in the order they appear.</summary>
    /// <param name="raw">The page text.</param>
    /// <returns>The section names.</returns>
    static List<string> SectionNames(string raw) =>
        SectionHeading.Matches(raw).Cast<Match>().Select(match => match.Groups[1].Value.Trim()).ToList();

    // The design contract travels with the shared package, so it is read once for the
    // workspace rather than once per application. A page type it names outside the
    // closed set is a design decision, not a route-level choice.
    // (litespec/packs/svelte/ui-package#declare-one-visual-reference,
    // litespec/packs/svelte/ui-package#compose-one-page-type-per-route)
    /// <summary>
    ///     Validates the design contract the shared package publishes.
    /// </summary>
    /// <param name="package">The declared shared package.</param>
    /// <param name="platform">The package platform.</param>
    /// <param name="projectFile">The consumer project file as a full path.</param>
    public void ValidateDesignContract(JsonNode? package, string platform, string projectFile)
    {
        _ = platform;
        var contract = JsonRead.Child(package, "designContract");
        if (contract.Node is not JsonValue contractValue || !contractValue.TryGetValue<string>(out var relative))
        {
            session.Add("ui-design-contract-invalid", $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] shared package '{JsonRead.Show(JsonRead.Child(package, "name"))}': no design contract at '{JsonRead.Show(contract)}'", projectFile);
            return;
        }

        var file = session.FilePath(relative);
        var label = PathText.Relative(session.Root, file);
        if (!FileWalk.Exists(file))
        {
            session.Add("ui-design-contract-invalid", $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] shared package '{JsonRead.Show(JsonRead.Child(package, "name"))}': no design contract at '{relative}'", file);
            return;
        }

        var metadata = session.ParseMetadata(file);
        if (metadata is null)
        {
            session.Add("ui-design-contract-invalid", "[litespec/packs/svelte/ui-package#declare-one-visual-reference] design contract has no metadata block", file);
            return;
        }

        session.SchemaCheck("design-contract.schema.yaml", metadata, label, "litespec/packs/svelte/ui-package#declare-one-visual-reference", "ui-design-contract-invalid");
        var name = JsonRead.Child(package, "name");
        if (JsonRead.Truthy(name) && !JsonRead.StrictEqual(JsonRead.Child(metadata, "package"), name))
        {
            session.Add("ui-design-contract-invalid", $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] package must be '{JsonRead.Show(name)}'", file);
        }

        ValidateComponents(metadata, file);
        ValidateAreas(metadata, file);

        var present = SectionNames(File.ReadAllText(file)).ToHashSet(StringComparer.Ordinal);
        foreach (var section in DesignSections)
        {
            if (!present.Contains(section))
            {
                session.Add("ui-design-contract-invalid", $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] missing required section '{section}'", file);
            }
        }
    }

    /// <summary>
    ///     Validates the optional registered component list: names stay unique and
    ///     each named fixture resolves to an existing file.
    /// </summary>
    /// <param name="metadata">The parsed design contract metadata.</param>
    /// <param name="file">The design contract file as a full path.</param>
    void ValidateComponents(JsonNode? metadata, string file)
    {
        var components = JsonRead.Child(metadata, "components");
        if (!components.Found || components.Node is not JsonArray list)
        {
            return;
        }

        var contractDir = Path.GetDirectoryName(file) ?? session.Root;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in list)
        {
            if (entry is not JsonObject)
            {
                continue;
            }

            string? name = null;
            if (JsonRead.Child(entry, "name").Node is JsonValue nameValue
                && nameValue.TryGetValue<string>(out var nameText)
                && nameText.Length > 0)
            {
                name = nameText;
                if (!seen.Add(name))
                {
                    session.Add("ui-design-contract-invalid", $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] duplicate registered component '{name}'", file);
                }
            }

            if (JsonRead.Child(entry, "fixture").Node is JsonValue fixtureValue
                && fixtureValue.TryGetValue<string>(out var fixture)
                && fixture.Length > 0)
            {
                var rootCandidate = session.FilePath(fixture);
                var contractCandidate = Path.GetFullPath(Path.Combine(contractDir, fixture));
                if (!FileWalk.Exists(rootCandidate) && !FileWalk.Exists(contractCandidate))
                {
                    session.Add("ui-design-contract-invalid", name is null
                        ? $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] fixture not found at '{fixture}'"
                        : $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] registered component '{name}' fixture not found at '{fixture}'", file);
                }
            }
        }
    }

    /// <summary>
    ///     Validates the optional domain area map: no two areas share one numeric slot.
    ///     Areas on the neutral slot may repeat.
    /// </summary>
    /// <param name="metadata">The parsed design contract metadata.</param>
    /// <param name="file">The design contract file as a full path.</param>
    void ValidateAreas(JsonNode? metadata, string file)
    {
        var areas = JsonRead.Child(metadata, "areas");
        if (!areas.Found || areas.Node is not JsonObject map)
        {
            return;
        }

        var owners = new Dictionary<int, string>();
        foreach (var property in map)
        {
            if (!TryNumericSlot(property.Value, out var slot))
            {
                continue;
            }

            if (owners.ContainsKey(slot))
            {
                session.Add("ui-design-contract-invalid", $"[litespec/packs/svelte/ui-package#declare-one-visual-reference] duplicate area slot '{slot}'", file);
            }
            else
            {
                owners[slot] = property.Key;
            }
        }
    }

    /// <summary>Reads the numeric category slot an area claims, accepting the object and direct forms.</summary>
    /// <param name="node">The area value: the area object holding a slot, or the slot itself.</param>
    /// <param name="slot">The claimed numeric slot from 1 to 8, when one is claimed.</param>
    /// <returns>True when the area claims a numeric slot; neutral and missing slots return false.</returns>
    static bool TryNumericSlot(JsonNode? node, out int slot)
    {
        slot = 0;
        JsonNode? slotNode = node is JsonObject area ? JsonRead.Child(area, "slot").Node : node;
        if (slotNode is null)
        {
            return false;
        }

        if (slotNode is JsonValue value)
        {
            if (value.TryGetValue<int>(out var number))
            {
                if (number >= 1 && number <= 8)
                {
                    slot = number;
                    return true;
                }

                return false;
            }

            if (value.TryGetValue<long>(out var wide))
            {
                if (wide >= 1 && wide <= 8)
                {
                    slot = (int)wide;
                    return true;
                }

                return false;
            }

            if (value.TryGetValue<string>(out var text))
            {
                var trimmed = text.Trim();
                if (string.Equals(trimmed, "neutral", StringComparison.Ordinal))
                {
                    return false;
                }

                if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                    && parsed >= 1 && parsed <= 8)
                {
                    slot = parsed;
                    return true;
                }
            }
        }

        return false;
    }
}
