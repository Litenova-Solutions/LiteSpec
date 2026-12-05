namespace LiteSpec.Cli.Audit;

/// <summary>The rendered main container geometry of one audited page, used to detect cross-route page type width drift and route geometry drift.</summary>
/// <param name="Route">The route path the width was measured on.</param>
/// <param name="PageType">The declared or detected page type.</param>
/// <param name="Scheme">The color scheme the width was measured in.</param>
/// <param name="Width">The viewport width the width was measured at.</param>
/// <param name="State">The audited session state, or null when no state pass was selected.</param>
/// <param name="MainWidth">The rendered main content width, in pixels.</param>
/// <param name="MainLeft">The rendered main content left edge, in pixels.</param>
/// <param name="HeadingLeft">The rendered heading left edge, in pixels.</param>
/// <param name="TopbarWidth">The rendered top bar width, in pixels.</param>
sealed record AuditMainWidth(string Route, string PageType, string Scheme, int Width, string? State, int MainWidth, int MainLeft = 0, int HeadingLeft = 0, int TopbarWidth = 0);
