namespace LiteSpec.Cli.Audit;

/// <summary>The rendered main container width of one audited page, used to detect cross-route archetype width drift.</summary>
/// <param name="Route">The route path the width was measured on.</param>
/// <param name="Archetype">The declared or detected page archetype.</param>
/// <param name="Scheme">The color scheme the width was measured in.</param>
/// <param name="Width">The viewport width the width was measured at.</param>
/// <param name="State">The audited session state, or null when no state pass was selected.</param>
/// <param name="MainWidth">The rendered main content width, in pixels.</param>
sealed record AuditMainWidth(string Route, string Archetype, string Scheme, int Width, string? State, int MainWidth);
