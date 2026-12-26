namespace LiteSpec.Cli.Model.Ui;

/// <summary>
///     The controlled web UI validator: the in-process <see cref="Validate"/> the consumer pass calls,
///     covering the shared package, stylesheets, i18n dictionaries, and route coverage.
/// </summary>
/// <follows>litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-ui-registry-items</follows>
/// <follows>litespec/packs/svelte/structure#group-the-web-frame-by-capability</follows>
/// <follows>litespec/core/ui-verification#run-route-health-on-every-route</follows>
static class UiValidator
{
    /// <summary>
    ///     Validates the consumer at <paramref name="consumerRoot"/> in-process.
    ///     Never writes to the console and never exits the process.
    /// </summary>
    /// <param name="consumerRoot">The consumer root to validate.</param>
    /// <returns>The collected report.</returns>
    public static UiReport Validate(string consumerRoot) => new UiSession(consumerRoot).Execute();
}
