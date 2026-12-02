using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Model.Ui;

namespace LiteSpec.Cli.Sync.Screens;

/// <summary>
///     One page type's route renderer: the page file and the load file a screen of the page
///     type generates. The registry finds the renderer by page type name. The contract takes
///     the screen record and the built model so each renderer resolves its own slot record;
///     the pure slot render beside it stays testable over hand-built slot values.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal interface IScreenRouteRenderer
{
    /// <summary>Gets the page type name the renderer writes, such as ListPage.</summary>
    string PageType { get; }

    /// <summary>Renders the route of one screen: its page file and its load file.</summary>
    /// <param name="screen">The screen record holding the page type slots.</param>
    /// <param name="model">The built project model holding the use cases and screens the slots name.</param>
    /// <param name="type">The page type definition the screen follows.</param>
    /// <param name="frontend">The frontend paths the route reads.</param>
    /// <returns>The two rendered files with their frontend-relative paths.</returns>
    GeneratedRoute Render(Record screen, ProjectModel model, PageTypeDefinition type, FrontendInfo frontend);
}
