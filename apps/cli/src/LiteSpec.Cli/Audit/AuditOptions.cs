using System.Globalization;
using System.Text.Json.Nodes;
using LiteSpec.CommandLine;

namespace LiteSpec.Cli.Audit;

/// <summary>The parsed options of <c>litespec ui audit</c>.</summary>
/// <param name="BaseUrl">The running application the audit visits, without a trailing slash.</param>
/// <param name="RoutesFile">The routes file, or null to collect the routes from the screen records.</param>
/// <param name="Widths">The viewport widths to audit at, in pixels.</param>
/// <param name="Schemes">The color schemes to audit in: light, dark, or both.</param>
/// <param name="StorageState">The Playwright storage state for signed-in pages, or null.</param>
/// <param name="Out">The folder receiving the screenshots and the JSON report.</param>
/// <param name="FailOn">When the audit exits 1: blocking for any finding, none to always pass.</param>
/// <param name="PrimarySelector">The CSS selector marking the primary action.</param>
/// <param name="Browser">The browser executable, or null for the installed Chrome, Edge, or Chromium.</param>
/// <param name="Root">The --root value, or null for the working directory.</param>
/// <param name="States">The session states to audit in (anonymous, authenticated, no-workspace), or null when --states was omitted.</param>
/// <param name="DefaultLanguage">The default BCP 47 language tag declared on the entry point, or null.</param>
/// <param name="PageTypesByRoute">Declared screen page types keyed by route path, or null.</param>
/// <param name="LanguagesByRoute">Declared default entry-point language tags keyed by route path, or null.</param>
/// <param name="Policy">The resolved UI policy the browser passes to the audit script, or null for the script defaults.</param>
/// <param name="Sensors">The sensor set to run: consumer or gallery.</param>
sealed record AuditOptions(
    string BaseUrl,
    string? RoutesFile,
    IReadOnlyList<int> Widths,
    IReadOnlyList<string> Schemes,
    string? StorageState,
    string Out,
    string FailOn,
    string PrimarySelector,
    string? Browser,
    string? Root,
    IReadOnlyList<string>? States = null,
    string? DefaultLanguage = null,
    IReadOnlyDictionary<string, string>? PageTypesByRoute = null,
    IReadOnlyDictionary<string, string>? LanguagesByRoute = null,
    JsonObject? Policy = null,
    string Sensors = AuditOptions.DefaultSensors)
{
    /// <summary>The viewport widths the audit uses when --widths is absent: phone, laptop and wide.</summary>
    internal const string DefaultWidths = "390,1440,2560";

    /// <summary>The color schemes the audit uses when --schemes is absent.</summary>
    internal const string DefaultSchemes = "light,dark";

    /// <summary>How the audit exits when --fail-on is absent: 1 on any finding.</summary>
    internal const string DefaultFailOn = "blocking";

    /// <summary>The CSS selector the audit reads the primary action with when --primary-selector is absent.</summary>
    internal const string DefaultPrimarySelector = "[data-variant=primary]";

    /// <summary>The folder the audit writes into when --out is absent, under the working directory.</summary>
    internal const string DefaultOut = "ui-audit";

    /// <summary>The sensor set the audit runs when --sensors is absent: the consumer set the specification names.</summary>
    internal const string DefaultSensors = "consumer";

    /// <summary>The sensor set running every sensor against the package gallery.</summary>
    internal const string GallerySensors = "gallery";

    /// <summary>Gets the sensors running in the consumer set: exactly the sensors the specification names, physics, content and axe-core.</summary>
    internal static IReadOnlySet<string> ConsumerSensors { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "overlap",
        "buttonContrast",
        "routeStability",
        "rawIdentifierLeak",
        "navigationFocusContinuity",
        "casingConsistency",
        "textWrapsPerCharacter",
        "repeatedStatusText",
        "visibleFocus",
        "axeCore",
    };

    /// <summary>Whether the sensor set runs the sensor: the gallery set runs every sensor, any other set only its consumer members.</summary>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="sensors">The sensor set, or null for the default consumer set.</param>
    /// <returns>True when the set runs the sensor.</returns>
    internal static bool SensorRunsInSet(string sensor, string? sensors) =>
        string.Equals(sensors ?? DefaultSensors, GallerySensors, StringComparison.Ordinal) || ConsumerSensors.Contains(sensor);

    /// <summary>Whether a sensor runs in the consumer set.</summary>
    /// <param name="sensor">The sensor name.</param>
    /// <returns>True when the consumer set runs the sensor.</returns>
    internal static bool IsConsumerSensor(string sensor) =>
        ConsumerSensors.Contains(sensor);

    /// <summary>Parses the audit options, in usage order.</summary>
    /// <param name="parsed">The parsed command arguments.</param>
    /// <returns>The options, or the usage error when an option is missing or invalid.</returns>
    internal static (AuditOptions? Options, string? Error) Parse(CliArgs parsed)
    {
        var baseUrl = parsed.Value("--base-url");

        if (string.IsNullOrEmpty(baseUrl))
        {
            return (null, "Option --base-url needs a value.");
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return (null, $"Invalid base URL '{baseUrl}': use an absolute http or https URL.");
        }

        var (widths, widthsError) = ParseWidths(parsed.Value("--widths"));

        if (widths is null)
        {
            return (null, widthsError);
        }

        var (schemes, schemesError) = ParseSchemes(parsed.Value("--schemes"));

        if (schemes is null)
        {
            return (null, schemesError);
        }

        var (states, statesError) = ParseStates(parsed.Value("--states"));

        if (statesError is not null)
        {
            return (null, statesError);
        }

        var (sensors, sensorsError) = ParseSensors(parsed.Value("--sensors"));

        if (sensorsError is not null)
        {
            return (null, sensorsError);
        }

        var routesFile = parsed.Value("--routes");

        if (routesFile is not null && routesFile.Length == 0)
        {
            return (null, "Option --routes needs a value.");
        }

        var storageState = parsed.Value("--storage-state");

        if (storageState is not null && storageState.Length == 0)
        {
            return (null, "Option --storage-state needs a value.");
        }

        var failOn = parsed.Value("--fail-on") ?? DefaultFailOn;

        if (failOn is not ("blocking" or "none"))
        {
            return (null, $"Unknown fail-on '{failOn}'. Use blocking or none.");
        }

        var primarySelector = parsed.Value("--primary-selector") ?? DefaultPrimarySelector;

        if (primarySelector.Length == 0)
        {
            return (null, "Option --primary-selector needs a value.");
        }

        var browser = parsed.Value("--browser");

        if (browser is not null && browser.Length == 0)
        {
            return (null, "Option --browser needs a value.");
        }

        return (new AuditOptions(
            baseUrl.TrimEnd('/'),
            routesFile,
            widths,
            schemes,
            storageState,
            parsed.Value("--out") ?? DefaultOut,
            failOn,
            primarySelector,
            browser,
            parsed.Value("--root"),
            states,
            Sensors: sensors), null);
    }

    /// <summary>Parses the --widths comma list into viewport widths.</summary>
    /// <param name="raw">The option value, or null when it was not passed.</param>
    /// <returns>The widths in order, or the usage error when one is not a positive number.</returns>
    static (IReadOnlyList<int>? Widths, string? Error) ParseWidths(string? raw)
    {
        var text = raw ?? DefaultWidths;

        if (text.Length == 0)
        {
            return (null, "Option --widths needs a value.");
        }

        var widths = new List<int>();

        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var width) || width <= 0)
            {
                return (null, $"Invalid width '{part}': use a positive number.");
            }

            widths.Add(width);
        }

        return (widths, null);
    }

    /// <summary>Parses the --schemes comma list into color schemes.</summary>
    /// <param name="raw">The option value, or null when it was not passed.</param>
    /// <returns>The schemes in order, or the usage error when one is not light or dark.</returns>
    static (IReadOnlyList<string>? Schemes, string? Error) ParseSchemes(string? raw)
    {
        var text = raw ?? DefaultSchemes;

        if (text.Length == 0)
        {
            return (null, "Option --schemes needs a value.");
        }

        var schemes = new List<string>();

        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part is not ("light" or "dark"))
            {
                return (null, $"Unknown scheme '{part}'. Use light or dark.");
            }

            schemes.Add(part);
        }

        return (schemes, null);
    }

    /// <summary>Parses the --states comma list into audited session states.</summary>
    /// <param name="raw">The option value, or null when --states was omitted.</param>
    /// <returns>The distinct states in order (or null when omitted), and any usage error.</returns>
    internal static (IReadOnlyList<string>? States, string? Error) ParseStates(string? raw)
    {
        if (raw is null)
        {
            return (null, null);
        }

        if (raw.Length == 0)
        {
            return (null, "Option --states needs a value.");
        }

        var states = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var part in raw.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part is not ("anonymous" or "authenticated" or "no-workspace"))
            {
                return (null, $"Unknown state '{part}'. Use anonymous, authenticated, or no-workspace.");
            }

            if (seen.Add(part))
            {
                states.Add(part);
            }
        }

        return (states, null);
    }

    /// <summary>Parses the --sensors value into the audited sensor set.</summary>
    /// <param name="raw">The option value, or null when --sensors was omitted.</param>
    /// <returns>The sensor set and any usage error.</returns>
    internal static (string Sensors, string? Error) ParseSensors(string? raw)
    {
        if (raw is null)
        {
            return (DefaultSensors, null);
        }

        if (raw.Length == 0)
        {
            return (DefaultSensors, "Option --sensors needs a value.");
        }

        return raw is "consumer" or "gallery"
            ? (raw, null)
            : (DefaultSensors, $"Unknown sensor set '{raw}'. Use consumer or gallery.");
    }
}
