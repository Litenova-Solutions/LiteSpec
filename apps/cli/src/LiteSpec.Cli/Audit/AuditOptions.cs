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
/// <param name="Browser">The browser executable, or null for the installed Chrome, Edge, or Chromium.</param>
/// <param name="Root">The --root value, or null for the working directory.</param>
/// <param name="States">The session states to audit in (anonymous, authenticated, no-workspace), or null when --states was omitted.</param>
/// <param name="DefaultLanguage">The default BCP 47 language tag declared on the entry point, or null.</param>
/// <param name="LanguagesByRoute">Declared default entry-point language tags keyed by route path, or null.</param>
/// <param name="Policy">The resolved UI policy the browser passes to the audit script, or null for the script defaults.</param>
/// <param name="Concurrency">How many pages the audit runs at once, or 0 for the default bound.</param>
sealed record AuditOptions(
    string BaseUrl,
    string? RoutesFile,
    IReadOnlyList<int> Widths,
    IReadOnlyList<string> Schemes,
    string? StorageState,
    string Out,
    string FailOn,
    string? Browser,
    string? Root,
    IReadOnlyList<string>? States = null,
    string? DefaultLanguage = null,
    IReadOnlyDictionary<string, string>? LanguagesByRoute = null,
    JsonObject? Policy = null,
    int Concurrency = 0)
{
    /// <summary>The viewport widths the audit uses when --widths is absent: phone and laptop.</summary>
    internal const string DefaultWidths = "390,1440";

    /// <summary>The most pages the audit runs at once, whatever --concurrency asks for.</summary>
    internal const int MaxConcurrency = 32;

    /// <summary>The color schemes the audit uses when --schemes is absent.</summary>
    internal const string DefaultSchemes = "light,dark";

    /// <summary>How the audit exits when --fail-on is absent: 1 on any finding.</summary>
    internal const string DefaultFailOn = "blocking";

    /// <summary>The folder the audit writes into when --out is absent, under the working directory.</summary>
    internal const string DefaultOut = "ui-audit";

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

        var browser = parsed.Value("--browser");

        if (browser is not null && browser.Length == 0)
        {
            return (null, "Option --browser needs a value.");
        }

        var (concurrency, concurrencyError) = ParseConcurrency(parsed.Value("--concurrency"));

        if (concurrencyError is not null)
        {
            return (null, concurrencyError);
        }

        return (new AuditOptions(
            baseUrl.TrimEnd('/'),
            routesFile,
            widths,
            schemes,
            storageState,
            parsed.Value("--out") ?? DefaultOut,
            failOn,
            browser,
            parsed.Value("--root"),
            states,
            DefaultLanguage: null,
            LanguagesByRoute: null,
            Policy: null,
            Concurrency: concurrency), null);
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

    /// <summary>Parses the --concurrency value into the requested number of pages run at once.</summary>
    /// <param name="raw">The option value, or null when --concurrency was omitted.</param>
    /// <returns>The requested concurrency (0 when omitted, for the default bound), or the usage error when it is not a positive number.</returns>
    internal static (int Concurrency, string? Error) ParseConcurrency(string? raw)
    {
        if (raw is null)
        {
            return (0, null);
        }

        var text = raw.Trim();

        if (text.Length == 0)
        {
            return (0, "Option --concurrency needs a value.");
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var concurrency) || concurrency <= 0)
        {
            return (0, $"Invalid concurrency '{text}': use a positive number.");
        }

        return (concurrency, null);
    }

    /// <summary>The number of pages the audit runs at once when --concurrency is absent: three-quarters of the processor count, between four and twenty-four.</summary>
    /// <returns>The default concurrency bound.</returns>
    internal static int DefaultConcurrency() =>
        Math.Clamp(Environment.ProcessorCount * 3 / 4, 4, 24);

    /// <summary>The number of browser processes a run spreads its pages across: one per four concurrent pages, between one and six.</summary>
    /// <param name="concurrency">The number of pages the run audits at once.</param>
    /// <returns>The browser process count: 1 for 1-4 pages, 2 for 5-8, 3 for 9-12, 4 for 13-16, 5 for 17-20, and 6 for 21 or more.</returns>
    internal static int BrowserCount(int concurrency) =>
        Math.Clamp((concurrency + 3) / 4, 1, 6);

    /// <summary>Bounds the requested concurrency for one run: the default when unset, never past the page count or the maximum.</summary>
    /// <param name="requested">The requested concurrency, or 0 or less when --concurrency was omitted.</param>
    /// <param name="jobCount">The number of pages to audit.</param>
    /// <returns>The number of pages to run at once, between 1 and the job count.</returns>
    internal static int ResolveConcurrency(int requested, int jobCount)
    {
        var wanted = requested > 0 ? requested : DefaultConcurrency();
        var cap = jobCount > 0 ? Math.Min(MaxConcurrency, jobCount) : 1;

        return Math.Clamp(wanted, 1, cap);
    }
}
