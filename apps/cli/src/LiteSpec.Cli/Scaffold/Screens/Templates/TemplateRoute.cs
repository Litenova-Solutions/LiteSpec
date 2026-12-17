using System.Text;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>
///     The parts every template route has: the module mark, the template import, the contract lookup, the
///     labels, the offered commands, the state copy and the page title. An archetype renderer only fills
///     what its template takes, so the route itself holds no placeholder copy.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class TemplateRoute
{
    /// <summary>The folder every page template is imported from.</summary>
    internal const string BlocksImport = "#lib/components/blocks/";

    /// <summary>The generated glue the route reads its contract and entry point formats from.</summary>
    internal const string ContractsImport = "#lib/app/screen-contracts.generated.ts";

    /// <summary>The shared helpers the templates type their state and command shapes with.</summary>
    internal const string HelpersImport = "#lib/components/blocks/template-helpers.js";

    /// <summary>The unsaved-changes wiring: the route asks the template before SvelteKit leaves the page.</summary>
    internal const string DraftRef = "draftPage";

    /// <summary>The sentence each display state says, from the state's own meaning, keyed by state token.</summary>
    private static readonly Dictionary<string, string> StateSentences = new(StringComparer.Ordinal)
    {
        ["loading"] = "Loading this page.",
        ["empty"] = "Nothing to show yet.",
        ["first-use"] = "Nothing here yet.",
        ["no-results"] = "Nothing matches these filters.",
        ["not-found"] = "This item could not be found.",
        ["forbidden"] = "You cannot see this page.",
        ["error"] = "This page could not be loaded.",
        ["submitting"] = "Saving your changes.",
        ["refused"] = "The change was refused.",
    };

    /// <summary>The fixed list of state tokens a route can draw, in the order the state copy is written.</summary>
    private static readonly string[] StateOrder =
    [
        "loading", "empty", "first-use", "no-results", "not-found", "forbidden", "error", "submitting", "refused",
    ];

    /// <summary>Renders the full page file of one template route.</summary>
    /// <param name="context">The route inputs.</param>
    /// <param name="parts">The template route parts the archetype renderer built.</param>
    /// <returns>The page file text with LF line endings.</returns>
    internal static string Compose(RouteContext context, RouteParts parts)
    {
        var lines = new List<string>();
        lines.AddRange(MarkLines(context.Screen.Id));
        lines.Add("<script lang=\"ts\">");
        lines.Add($"  import {context.Template}, {{ {string.Join(", ", parts.TemplateTypes.Select(type => "type " + type))} }} from \"{BlocksImport}{context.Template}.svelte\";");

        if (parts.HelperTypes.Count > 0)
        {
            lines.Add($"  import type {{ {string.Join(", ", parts.HelperTypes.Distinct(StringComparer.Ordinal))} }} from \"{HelpersImport}\";");
        }

        var contractNames = new List<string>();

        if (parts.TakesContract)
        {
            contractNames.Add("screens");
        }

        if (parts.TakesEntryFormats)
        {
            contractNames.Add("entryPointFormats");
        }

        if (contractNames.Count > 0)
        {
            lines.Add($"  import {{ {string.Join(", ", contractNames)} }} from \"{ContractsImport}\";");
        }

        foreach (var import in parts.ExtraImports)
        {
            lines.Add("  " + import);
        }

        lines.Add("");

        if (parts.TakesContract)
        {
            lines.Add($"  const contract = screens[\"{SyncNaming.EscapeLiteral(context.Screen.Id)}\"];");
            lines.Add("");
        }

        foreach (var line in parts.Body)
        {
            lines.Add(line.Length == 0 ? "" : "  " + line);
        }

        lines.Add("</script>");
        lines.Add("");

        var attributes = new List<string>();

        if (parts.TakesContract)
        {
            attributes.Add("{contract}");
        }

        if (parts.TakesEntryFormats)
        {
            attributes.Add("entryFormats={entryPointFormats}");
        }

        attributes.Add("{labels}");
        attributes.AddRange(parts.Attributes);
        lines.Add($"<{context.Template} {string.Join(' ', attributes)} />");
        lines.AddRange(ProofHookLines(context));

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>The module script marking the route file with the screen record it implements.</summary>
    /// <param name="screenId">The screen identifier.</param>
    /// <returns>The module script lines with a trailing blank line.</returns>
    internal static List<string> MarkLines(string screenId) =>
    [
        "<script module lang=\"ts\">",
        "  import type { LiteSpecMark } from \"#lib/app/litespec-records.ts\";",
        "",
        $"  export const litespec = {{ implements: \"{screenId}\" }} as const satisfies LiteSpecMark;",
        "</script>",
        "",
    ];

    /// <summary>
    ///     The dev/test-only proof hook lines of one route: hidden marker elements carrying
    ///     the screen, each offered command and each contract field name, rendered only in a
    ///     dev or test build so production markup stays clean and browser proof locates the screen,
    ///     its actions and its fields by their record names.
    /// </summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The marker lines guarded by the Vite dev/test check.</returns>
    internal static List<string> ProofHookLines(RouteContext context)
    {
        var lines = new List<string>
        {
            "{#if import.meta.env.DEV || import.meta.env.MODE === \"test\"}",
            $"  <span hidden data-litespec-screen=\"{SyncNaming.EscapeLiteral(context.Screen.Id)}\"></span>",
        };

        foreach (var offered in context.Contract.Offers.Where(offered => IsCommand(context, offered)))
        {
            lines.Add($"  <span hidden data-litespec-action=\"{SyncNaming.EscapeLiteral(offered)}\"></span>");
        }

        foreach (var field in ProofFieldNamesOf(context))
        {
            lines.Add($"  <span hidden data-litespec-field=\"{SyncNaming.EscapeLiteral(field)}\"></span>");
        }

        lines.Add("{/if}");

        return lines;
    }

    /// <summary>The field names the contract of one screen carries, each once in contract order: columns, filters, facts and form fields with their nested fields.</summary>
    /// <param name="context">The route inputs.</param>
    /// <returns>The distinct field names.</returns>
    private static List<string> ProofFieldNamesOf(RouteContext context)
    {
        var names = new List<string>();
        var contract = context.Contract;

        void Add(string name)
        {
            if (name.Length > 0 && !names.Contains(name, StringComparer.Ordinal))
            {
                names.Add(name);
            }
        }

        void AddFields(IEnumerable<ScreenContractsRenderer.ScreenFormField> fields)
        {
            foreach (var field in fields)
            {
                Add(field.Name);

                if (field.Fields is { } nested)
                {
                    AddFields(nested);
                }

                if (field.Item is { } item)
                {
                    AddFields([item]);
                }
            }
        }

        if (contract.Columns is not null)
        {
            foreach (var column in contract.Columns)
            {
                Add(column.Name);
            }
        }

        if (contract.List is not null)
        {
            foreach (var filter in contract.List.Filters)
            {
                Add(filter.Name);
            }

            if (contract.List.Inputs is not null)
            {
                AddFields(contract.List.Inputs);
            }
        }

        if (contract.Detail is not null)
        {
            foreach (var fact in contract.Detail.Facts)
            {
                Add(fact.Name);
            }
        }

        if (contract.Form is not null)
        {
            AddFields(contract.Form.Fields);
        }

        if (contract.Forms is not null)
        {
            foreach (var form in contract.Forms)
            {
                AddFields(form.Fields);
            }
        }

        if (contract.Settings is not null)
        {
            foreach (var section in contract.Settings.Sections)
            {
                AddFields(section.Fields);
            }
        }

        if (contract.Report is not null)
        {
            AddFields(contract.Report.Parameters);

            foreach (var column in contract.Report.Columns)
            {
                Add(column.Name);
            }
        }

        if (contract.Reports is not null)
        {
            foreach (var report in contract.Reports)
            {
                AddFields(report.Parameters);

                foreach (var column in report.Columns)
                {
                    Add(column.Name);
                }
            }
        }

        if (contract.Workbench is not null)
        {
            if (contract.Workbench.Detail is { } workbenchDetail)
            {
                foreach (var fact in workbenchDetail.Facts)
                {
                    Add(fact.Name);
                }
            }

            foreach (var decision in contract.Workbench.Decisions)
            {
                AddFields(decision.Fields);
            }
        }

        return names;
    }

    /// <summary>The sentence a display state says, from the table of state sentences.</summary>
    /// <param name="state">The state token.</param>
    /// <returns>The sentence, or the token written as words when the table names no sentence.</returns>
    internal static string StateSentence(string state) =>
        StateSentences.TryGetValue(state, out var sentence) ? sentence : Words(state) + ".";

    /// <summary>The state copy entries of a labels object: one entry for each state token, in table order.</summary>
    /// <param name="states">The state tokens the contract declares, plus any the route draws.</param>
    /// <returns>The entries, each written as a property of the states object.</returns>
    internal static List<string> StateEntries(IEnumerable<string> states)
    {
        var tokens = states.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var entries = new List<string>();

        foreach (var state in StateOrder.Where(tokens.Contains))
        {
            entries.Add($"{Key(state)}: {{ title: {Str(StateSentence(state))} }},");
        }

        return entries;
    }

    /// <summary>The display state a route draws when its data holds no rows: the first empty state the contract declares, else ready.</summary>
    /// <param name="states">The state tokens the contract declares.</param>
    /// <param name="preferred">The empty states to try, in preference order.</param>
    /// <returns>The token, as a string literal.</returns>
    internal static string EmptyStateOf(IEnumerable<string> states, params string[] preferred)
    {
        var declared = states.ToHashSet(StringComparer.Ordinal);
        return preferred.Where(declared.Contains).FirstOrDefault() ?? "ready";
    }

    /// <summary>Adds the commands the page offers outside its template's own forms, with the first one primary.</summary>
    /// <param name="parts">The route parts receiving the commands.</param>
    /// <param name="context">The route inputs holding the offers.</param>
    /// <param name="embedded">The use case ids the template draws inside its own form or decisions.</param>
    internal static void AddCommands(RouteParts parts, RouteContext context, IEnumerable<string> embedded)
    {
        var excluded = embedded.ToHashSet(StringComparer.Ordinal);
        var commands = new List<(string Id, string Title)>();

        foreach (var offered in context.Contract.Offers)
        {
            if (excluded.Contains(offered) || !IsCommand(context, offered))
            {
                continue;
            }

            commands.Add((offered, TitleOf(context, offered)));
        }

        if (commands.Count == 0)
        {
            return;
        }

        parts.HelperTypes.Add("TemplateCommand");
        parts.Body.Add("");
        parts.Body.Add("const commands: TemplateCommand[] = [");

        for (var index = 0; index < commands.Count; index++)
        {
            var (id, title) = commands[index];
            var primary = index == 0 ? ", primary: true" : "";
            parts.Body.Add($"  {{ id: {Str(id)}, label: {Str(title)}{primary} }},");
        }

        parts.Body.Add("];");
        parts.Attributes.Add("{commands}");
    }

    /// <summary>Whether a use case id names a command, the kind that changes state, rather than a query.</summary>
    /// <param name="context">The route inputs holding the model.</param>
    /// <param name="useCaseId">The use case id.</param>
    /// <returns>True when the model holds the id as a command use case.</returns>
    internal static bool IsCommand(RouteContext context, string useCaseId) =>
        context.Model.ById.TryGetValue(useCaseId, out var useCase)
        && useCase.Type == RecordTypes.UseCase
        && useCase.Field(RecordFields.Kind) == "command";

    /// <summary>The first offered query, which supplies the rows or the record a route fills from.</summary>
    /// <param name="context">The route inputs holding the offers.</param>
    /// <returns>The use case id, or null when the screen offers no query.</returns>
    internal static string? DataUseCaseOf(RouteContext context) =>
        context.Contract.Offers.Where(offered => !IsCommand(context, offered)).FirstOrDefault();

    /// <summary>The title of a use case record, or the id written as words when the model holds no record of it.</summary>
    /// <param name="context">The route inputs holding the model.</param>
    /// <param name="useCaseId">The use case id.</param>
    /// <returns>The use case title.</returns>
    internal static string TitleOf(RouteContext context, string useCaseId) =>
        context.Model.ById.TryGetValue(useCaseId, out var useCase) && useCase.Title.Length > 0
            ? useCase.Title
            : Words(useCaseId[(useCaseId.LastIndexOf('/') + 1)..]);

    /// <summary>Adds the leave-confirmation labels of a form-like page: the question, its consequence and its two answers.</summary>
    /// <param name="parts">The route parts receiving the labels.</param>
    internal static void AddLeaveLabels(RouteParts parts)
    {
        parts.Body.Add("  leave: {");
        parts.Body.Add("    title: \"Leave without saving?\",");
        parts.Body.Add("    description: \"Your changes will be lost.\",");
        parts.Body.Add("    stay: \"Stay\",");
        parts.Body.Add("    leave: \"Leave\",");
        parts.Body.Add("  },");
    }

    /// <summary>The label entries of the form fields, by field name and by the path of each nested field.</summary>
    /// <param name="fields">The fields the contract names, in record order.</param>
    /// <param name="prefix">The path of the parent field, with its trailing dot, or empty at the top.</param>
    /// <returns>One entry for each field and each nested field.</returns>
    internal static IEnumerable<string> FieldEntries(IEnumerable<ScreenContractsRenderer.ScreenFormField> fields, string prefix = "")
    {
        foreach (var field in fields)
        {
            var path = prefix + field.Name;
            yield return $"{Key(path)}: {{ label: {Str(Words(field.Name))} }},";

            if (field.Fields is { } nested)
            {
                foreach (var entry in FieldEntries(nested, path + "."))
                {
                    yield return entry;
                }
            }
        }
    }

    /// <summary>
    ///     Adds the route-bound values of the commands a route submits: a table of the route parameter each
    ///     route-bound field takes, by command. A route-bound field is never drawn, so the route fills it from the
    ///     address in the submitted values. Adds nothing when no command has a route-bound field.
    /// </summary>
    /// <param name="parts">The route parts receiving the table.</param>
    /// <param name="commands">The commands the route submits, each with its fields.</param>
    /// <returns>True when the table was added.</returns>
    internal static bool AddRouteBoundValues(RouteParts parts, IEnumerable<ScreenContractsRenderer.ScreenCommand> commands)
    {
        var bound = commands
            .Select(command => (command.Command, Fields: command.Fields.Where(field => field.FromRoute is not null).ToList()))
            .Where(entry => entry.Fields.Count > 0)
            .ToList();

        if (bound.Count == 0)
        {
            return false;
        }

        parts.ExtraImports.Add("import { page } from \"$app/state\";");
        parts.Body.Add("// The route fills each route-bound field of a command from the address.");
        parts.Body.Add("const fromRoute: Record<string, FormValues> = {");

        foreach (var (command, fields) in bound)
        {
            var values = fields.Select(field => $"{Key(field.Name)}: page.params.{field.FromRoute}");
            parts.Body.Add($"  {Str(command)}: {{ {string.Join(", ", values)} }},");
        }

        parts.Body.Add("};");
        parts.Body.Add("");
        return true;
    }

    /// <summary>Adds the unsaved-changes wiring of a form-like route: the page is asked before SvelteKit leaves it.</summary>
    /// <param name="parts">The route parts receiving the wiring.</param>
    internal static void AddLeaveGuard(RouteParts parts)
    {
        parts.ExtraImports.Add("import { beforeNavigate, goto } from \"$app/navigation\";");
        parts.Body.Add("let leaving = false;");
        parts.Body.Add($"let {DraftRef}: {{ guard: (proceed: () => void) => void }} | undefined = $state();");
        parts.Body.Add("");
        parts.Body.Add("beforeNavigate((navigation) => {");
        parts.Body.Add($"  if (leaving || navigation.willUnload || navigation.to === null || !{DraftRef}) return;");
        parts.Body.Add("  const target = navigation.to.url;");
        parts.Body.Add("  navigation.cancel();");
        parts.Body.Add($"  {DraftRef}.guard(() => {{");
        parts.Body.Add("    leaving = true;");
        parts.Body.Add("    void goto(target).finally(() => {");
        parts.Body.Add("      leaving = false;");
        parts.Body.Add("    });");
        parts.Body.Add("  });");
        parts.Body.Add("});");
        parts.Attributes.Add($"bind:this={{{DraftRef}}}");
    }

    /// <summary>A TypeScript property key: the bare name when it is an identifier, else a quoted string.</summary>
    /// <param name="name">The key text.</param>
    /// <returns>The key as written in an object literal.</returns>
    internal static string Key(string name) =>
        Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant) ? name : Str(name);

    /// <summary>A double-quoted TypeScript string literal of the text.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The literal.</returns>
    internal static string Str(string text) => $"\"{SyncNaming.EscapeLiteral(text)}\"";

    /// <summary>A field or identifier name written as words: submittedAt becomes Submitted at.</summary>
    /// <param name="name">The field name.</param>
    /// <returns>The words, with the first letter capitalized.</returns>
    internal static string Words(string name)
    {
        var builder = new StringBuilder();

        foreach (var character in name)
        {
            if (character is '-' or '_' or '.')
            {
                builder.Append(' ');
                continue;
            }

            if (char.IsUpper(character) && builder.Length > 0 && builder[^1] != ' ')
            {
                builder.Append(' ');
            }

            builder.Append(char.ToLowerInvariant(character));
        }

        var text = builder.ToString().Trim();
        return text.Length == 0 ? name : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
