using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Sync.Screens;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens;

/// <summary>
///     The WizardPage starting route: the page file of one ordered task screen. The
///     page keeps one field value per step section field in local state, moves one
///     step at a time, and runs the command of the module entry point on the
///     closing review. Every label reads through the dictionary.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class WizardPageStartingRoute
{
    /// <summary>
    ///     The resolved slot values of one wizard screen that the starting route
    ///     reads: the command the closing review runs with the steps and fields it
    ///     shows. The renderer stays pure string templating over this record; every
    ///     record lookup lives in <see cref="From" />.
    /// </summary>
    /// <param name="Id">The screen record id.</param>
    /// <param name="ScreenName">The screen name, which the dictionary keys carry.</param>
    /// <param name="Route">The screen route.</param>
    /// <param name="Locale">The locale the route reads its dictionary in.</param>
    /// <param name="CommandModule">The module the command lives in.</param>
    /// <param name="CommandMethod">The command helper name.</param>
    /// <param name="Steps">The named steps in slot order.</param>
    /// <param name="Fields">Every section field of the screen, in slot order without repeats.</param>
    internal sealed record WizardStartingSlots(
        string Id,
        string ScreenName,
        string Route,
        string Locale,
        string CommandModule,
        string CommandMethod,
        IReadOnlyList<WizardStartingSlots.SlotWizardStep> Steps,
        IReadOnlyList<string> Fields)
    {
        /// <summary>One named step of the wizard with the field groups the step shows.</summary>
        /// <param name="Key">The camelCase step name, which the dictionary keys carry.</param>
        /// <param name="Sections">The field groups the step shows.</param>
        public sealed record SlotWizardStep(string Key, IReadOnlyList<ScreenSlotLookup.SlotSection> Sections);

        /// <summary>
        ///     Resolves the slot values of one wizard screen against the built model:
        ///     the module and helper names from the command use case with the steps
        ///     from the slots.
        /// </summary>
        /// <param name="screen">The screen record holding the page type slots.</param>
        /// <param name="model">The built project model holding the use cases the slots name.</param>
        /// <returns>The resolved slot values the renderer reads.</returns>
        public static WizardStartingSlots From(Record screen, ProjectModel model)
        {
            var slots = ScreenSlotLookup.SlotsOf(screen);
            var command = ScreenSlotLookup.TextOf(slots, "command");
            var (commandModule, commandMethod) = ScreenSlotLookup.CommandOf(command);
            var steps = StepsOf(slots);

            return new WizardStartingSlots(
                screen.Id,
                ScreenSlotLookup.NameOf(screen.Id),
                screen.Field(RecordFields.Route) ?? "",
                ScreenSlotLookup.LocaleOf(screen, model),
                commandModule,
                commandMethod,
                steps,
                FieldsOf(steps));
        }

        /// <summary>The named steps of one wizard slot: one step per entry with the field groups it shows.</summary>
        /// <param name="slots">The slots object holding the steps array.</param>
        /// <returns>The steps in slot order.</returns>
        static List<SlotWizardStep> StepsOf(JsonElement slots)
        {
            var steps = new List<SlotWizardStep>();

            if (slots.ValueKind != JsonValueKind.Object
                || !slots.TryGetProperty("steps", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return steps;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || ScreenSlotLookup.TextOf(entry, RecordFields.Name) is not { Length: > 0 } name)
                {
                    continue;
                }

                steps.Add(new SlotWizardStep(
                    ScreenSlotLookup.ToCamel(Naming.Kebab(name)),
                    SectionsOf(entry)));
            }

            return steps;
        }

        /// <summary>The field groups of one step: the authored title with the input fields it shows.</summary>
        /// <param name="node">The step entry holding the sections array.</param>
        /// <returns>The sections in slot order.</returns>
        static List<ScreenSlotLookup.SlotSection> SectionsOf(JsonElement node)
        {
            var sections = new List<ScreenSlotLookup.SlotSection>();

            if (node.ValueKind != JsonValueKind.Object
                || !node.TryGetProperty("sections", out var listed)
                || listed.ValueKind != JsonValueKind.Array)
            {
                return sections;
            }

            foreach (var entry in listed.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || ScreenSlotLookup.TextOf(entry, RecordFields.Title) is not { Length: > 0 } title
                    || !entry.TryGetProperty(RecordFields.Fields, out var fields)
                    || fields.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                var names = new List<string>();

                foreach (var field in fields.EnumerateArray())
                {
                    if (field.ValueKind == JsonValueKind.String && field.GetString() is { Length: > 0 } name)
                    {
                        names.Add(name);
                    }
                }

                sections.Add(new ScreenSlotLookup.SlotSection(title, names));
            }

            return sections;
        }

        /// <summary>Every section field of the screen: each step's sections in slot order without repeats.</summary>
        /// <param name="steps">The slot steps.</param>
        /// <returns>The field names.</returns>
        static List<string> FieldsOf(IReadOnlyList<SlotWizardStep> steps)
        {
            var fields = new List<string>();

            foreach (var step in steps)
            {
                foreach (var section in step.Sections)
                {
                    foreach (var field in section.Fields)
                    {
                        if (!fields.Contains(field, StringComparer.Ordinal))
                        {
                            fields.Add(field);
                        }
                    }
                }
            }

            return fields;
        }
    }

    /// <summary>Renders the starting page file of one wizard screen.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string RenderPage(WizardStartingSlots screen)
    {
        if (screen.CommandModule.Length == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills WizardPage without a command use case in its slots.");
        }

        if (screen.Steps.Count == 0)
        {
            throw new InvalidOperationException(
                $"Screen '{screen.Id}' fills WizardPage without a step in its slots.");
        }

        var lines = new List<string>();
        lines.AddRange(ScreenRouteMark.Lines(screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add("  import { WizardPage } from \"@litespec/ui-svelte\";");
        lines.Add($"  import {{ {screen.CommandMethod} }} from \"#lib/modules/{screen.CommandModule}/index.ts\";");
        lines.Add($"  import {{ words }} from \"#lib/app/i18n/{screen.Locale}.ts\";");
        lines.Add("");
        lines.Add($"  const screen = words.screens[\"{screen.ScreenName}\"];");
        lines.Add("");

        foreach (var field in screen.Fields)
        {
            lines.Add($"  let {field} = $state(\"\");");
        }

        if (screen.Fields.Count > 0)
        {
            lines.Add("");
        }

        lines.Add("  let failed = $state(false);");
        lines.Add("  let submitting = $state(false);");
        lines.Add("");
        lines.Add("  async function submit(): Promise<void> {");
        lines.Add("    submitting = true;");
        lines.Add("    failed = false;");
        lines.Add("    try {");
        lines.Add($"      await {screen.CommandMethod}({SubmitInput(screen)});");
        lines.Add("    } catch {");
        lines.Add("      failed = true;");
        lines.Add("    } finally {");
        lines.Add("      submitting = false;");
        lines.Add("    }");
        lines.Add("  }");
        lines.Add("");
        lines.Add("</script>");
        lines.Add("");
        lines.Add("<svelte:head>");
        lines.Add("  <title>{screen.title}</title>");
        lines.Add("  <meta name=\"robots\" content=\"noindex\" />");
        lines.Add("</svelte:head>");
        lines.Add("");
        lines.Add("<WizardPage");
        lines.Add("  title={screen.title}");
        lines.Add("  stepsLabel={screen.stepsLabel}");
        lines.Add("  steps={[");

        foreach (var step in screen.Steps)
        {
            lines.Add("    {");
            lines.Add($"      key: \"{SyncNaming.EscapeLiteral(step.Key)}\",");
            lines.Add($"      label: screen.steps.{step.Key}.label,");
            lines.Add("      sections: [");

            foreach (var section in step.Sections)
            {
                var sectionKey = ScreenSlotLookup.ToCamel(Naming.Kebab(section.Title));
                lines.Add("        {");
                lines.Add($"          title: screen.steps.{step.Key}.{sectionKey}.title,");
                lines.Add("          fields: [");

                foreach (var field in section.Fields)
                {
                    lines.Add("            {");
                    lines.Add("              kind: \"text\",");
                    lines.Add($"              id: \"{SyncNaming.EscapeLiteral(field)}\",");
                    lines.Add($"              label: screen.steps.{step.Key}.{sectionKey}.{field},");
                    lines.Add($"              value: {field},");
                    lines.Add($"              onInput: (value: string) => ({field} = value),");
                    lines.Add("            },");
                }

                lines.Add("          ],");
                lines.Add("        },");
            }

            lines.Add("      ],");
            lines.Add("    },");
        }

        lines.Add("  ]}");
        lines.Add("  backLabel={screen.back}");
        lines.Add("  continueLabel={screen.continue}");
        lines.Add("  reviewLabel={screen.reviewLabel}");
        lines.Add("  review={screen.review}");
        lines.Add("  summary={[");
        lines.AddRange(SummaryLines(screen));
        lines.Add("  ]}");
        lines.Add("  command={{ label: screen.command, onSelect: () => void submit(), disabled: submitting }}");
        lines.Add("  state={failed ? \"error\" : \"ready\"}");
        lines.Add("  errorText={screen.failed}");
        lines.Add("  onRetry={() => (failed = false)}");
        lines.Add("/>");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The submit input object of the command call: one value per section field.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The input object expression, or an empty object with no fields.</returns>
    static string SubmitInput(WizardStartingSlots screen) =>
        screen.Fields.Count == 0
            ? "{}"
            : "{ " + string.Join(", ", screen.Fields) + " }";

    /// <summary>The summary prop groups of one wizard screen: one group per step section with the field values the steps hold.</summary>
    /// <param name="screen">The resolved slot values of the screen.</param>
    /// <returns>The group entries.</returns>
    static List<string> SummaryLines(WizardStartingSlots screen)
    {
        var lines = new List<string>();

        foreach (var step in screen.Steps)
        {
            foreach (var section in step.Sections)
            {
                var sectionKey = ScreenSlotLookup.ToCamel(Naming.Kebab(section.Title));
                lines.Add("    {");
                lines.Add($"      title: screen.steps.{step.Key}.{sectionKey}.title,");
                lines.Add("      fields: [");

                foreach (var field in section.Fields)
                {
                    lines.Add($"        {{ key: \"{SyncNaming.EscapeLiteral(field)}\", label: screen.steps.{step.Key}.{sectionKey}.{field}, value: {field} }},");
                }

                lines.Add("      ],");
                lines.Add("    },");
            }
        }

        return lines;
    }
}
