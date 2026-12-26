using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;

namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>The inputs one route is rendered from: the model, the screen record, its generated contract and its page template.</summary>
/// <param name="Model">The built project model holding the use case records.</param>
/// <param name="Screen">The screen record the route implements.</param>
/// <param name="Contract">The screen contract the sync writes for the screen's frontend.</param>
/// <param name="Template">The page template the screen's archetype maps to, by component name.</param>
/// <param name="HooksModule">The import specifier of the generated use-case hooks file the screen slice wires to.</param>
/// <param name="UsesDataSlices">True when a <c>screen-data-slices</c> sync target serves this frontend and <c>slices</c> is not <c>custom</c>.</param>
/// <param name="UsesGeneratedForms">True when a <c>screen-forms</c> sync target serves this frontend and <c>forms.generated.svelte.ts</c> is generated for this screen.</param>
/// <param name="ShellComponent">The generated shell component name when <c>shell: generated</c> applies to this CRUD archetype, or null.</param>
/// <param name="ShellsImportBase">The <c>#lib/</c> folder specifier holding generated shell components.</param>
internal sealed record RouteContext(
    ProjectModel Model,
    Record Screen,
    ScreenContractsRenderer.ScreenContract Contract,
    string Template,
    string HooksModule,
    bool UsesDataSlices = false,
    bool UsesGeneratedForms = false,
    string? ShellComponent = null,
    string ShellsImportBase = "#lib/components/blocks");
