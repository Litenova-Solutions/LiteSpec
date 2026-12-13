namespace LiteSpec.Cli.Scaffold.Screens.Templates;

/// <summary>Raised when the record holds too little to draw a screen's template; the scaffold refuses the screen and names the gap.</summary>
internal sealed class ScreenRouteException(string message) : Exception(message);
