using System.Text.Json.Nodes;

namespace LiteSpec.Cli.Model.Configuration;

/// <summary>
///     The density profile and the sensor levels the route checks
///     read. The project file states them under <c>ui.verification</c>; anything missing or
///     outside the schema reads as its default. The project schema reports a value of the
///     wrong shape, so this reader never reports one.
/// </summary>
/// <param name="Profile">The density profile the checks read.</param>
/// <param name="ControlGapPx">The least gap between controls, in pixels.</param>
/// <param name="MinControlPx">The least control size, in pixels.</param>
/// <param name="DefaultLevel">The level the sensors the project does not override read: block or warn.</param>
/// <param name="Checks">The effective level of each geometry sensor, by sensor name.</param>
/// <param name="HeaderActionCapMax">The most actions a header holds, or null when the project states no cap.</param>
/// <param name="RouteStabilityMaxShift">The most layout shift one navigation allows before the route stability check reports.</param>
/// <param name="ExceptRoutes">The route slugs the checks skip.</param>
sealed record UiVerificationConfig(
    UiVerificationProfile Profile,
    int ControlGapPx,
    int MinControlPx,
    string DefaultLevel,
    IReadOnlyDictionary<string, string> Checks,
    int? HeaderActionCapMax,
    double RouteStabilityMaxShift,
    IReadOnlyList<string> ExceptRoutes)
{
    /// <summary>Gets the sensor names the checks read, in the order the project file documents them.</summary>
    public static IReadOnlyList<string> SensorNames { get; } =
    [
        "overlap", "svgLabelCollision", "overflowX", "buttonContrast", "minControlGap",
        "cardInCard", "formGridParity", "radiusConsistency", "breadcrumbContract", "documentPreview",
        "headerActionCap", "cursorPointer", "noDoubleBorders", "noTableBottomGap", "tabLayoutJump",
        "noUncardedContent", "destructiveActionTone", "overlayButtonOrder", "headerAnatomy",
        "casingConsistency", "routeStability", "headerGeometry", "surfaceCount", "loadingFrameStability",
        "rawIdentifierLeak", "amountTypographyConsistency", "duplicateMetricOrAction",
        "navigationFocusContinuity", "textWrapsPerCharacter", "repeatedStatusText", "sideBySideTopEdge",
    ];

    /// <summary>Gets the audit check names beyond the geometry sensors: the visible-focus and axe-core sensors and the route-health codes, including the inner vertical scrollbar invariant. A project states a level for one only when it overrides it; an unstated name reads the floor the audit policy holds.</summary>
    public static IReadOnlyList<string> AuditCheckNames { get; } =
    [
        "visibleFocus", "axeCore",
        "frame-left-edge-drift", "text-too-small", "target-too-small", "command-missing", "state-missing",
        "spacing-off-scale", "chrome-doubled", "fact-repeated", "primary-action-count", "command-zone", "card-row-height",
        "inner-vertical-scrollbar",
    ];


    /// <summary>Gets the verification of a project without <c>ui.verification</c>: the standard profile with no overrides and no waived routes.</summary>
    public static UiVerificationConfig Defaults { get; } = new(
        UiVerificationProfile.Standard, 8, 36, "block", SensorDefaults("block"), null, 0.02, []);

    /// <summary>Reads the verification from the project declaration, with the defaults for anything missing.</summary>
    /// <param name="document">The project declaration root object.</param>
    /// <returns>The verification the checks read.</returns>
    public static UiVerificationConfig Read(JsonObject document)
    {
        var verification = document["ui"] is JsonObject ui && ui["verification"] is JsonObject found ? found : null;

        if (verification is null)
        {
            return Defaults;
        }

        var profile = verification["profile"] is JsonValue profileValue
            && profileValue.TryGetValue<string>(out var stated)
            && stated is "compact" or "standard" or "spacious" or "custom"
            ? ProfileOf(stated)
            : UiVerificationProfile.Standard;

        var (controlGapPx, minControlPx, defaultLevel) = MeasuresOf(profile);
        var statedChecks = verification["checks"] is JsonObject rawChecks ? rawChecks : null;
        var resolvedChecks = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var sensor in SensorNames)
        {
            resolvedChecks[sensor] = sensor switch
            {
                "headerActionCap" => HeaderActionLevel(statedChecks, defaultLevel),
                "routeStability" => RouteStabilityLevel(statedChecks, defaultLevel),
                _ => LevelOf(statedChecks, sensor, defaultLevel),
            };
        }

        if (statedChecks is not null)
        {
            foreach (var name in AuditCheckNames)
            {
                if (statedChecks[name] is JsonValue value
                    && value.TryGetValue<string>(out var level)
                    && level is "block" or "warn" or "off")
                {
                    resolvedChecks[name] = level;
                }
            }
        }

        return new UiVerificationConfig(
            profile,
            controlGapPx,
            minControlPx,
            defaultLevel,
            resolvedChecks,
            HeaderActionCapMaxOf(statedChecks),
            RouteStabilityMaxShiftOf(statedChecks),
            ExceptRoutesOf(verification));
    }

    /// <summary>The profile the stated name selects.</summary>
    /// <param name="name">The profile name the project file states.</param>
    /// <returns>The matching profile; standard never reaches here for another name.</returns>
    private static UiVerificationProfile ProfileOf(string name) =>
        name switch
        {
            "compact" => UiVerificationProfile.Compact,
            "spacious" => UiVerificationProfile.Spacious,
            "custom" => UiVerificationProfile.Custom,
            _ => UiVerificationProfile.Standard,
        };

    /// <summary>The measures of one profile: compact reads 4px gaps, 32px controls and warn; standard reads 8px, 36px and block; spacious reads 12px, 40px and block; custom reads the standard measures, with its differences carried by its checks.</summary>
    /// <param name="profile">The density profile.</param>
    /// <returns>The control gap, the least control size and the default level.</returns>
    private static (int ControlGapPx, int MinControlPx, string DefaultLevel) MeasuresOf(UiVerificationProfile profile) =>
        profile switch
        {
            UiVerificationProfile.Compact => (4, 32, "warn"),
            UiVerificationProfile.Spacious => (12, 40, "block"),
            _ => (8, 36, "block"),
        };

    /// <summary>The level one sensor reads: the stated block, warn or off, or the fallback.</summary>
    /// <param name="checks">The stated checks object, or null.</param>
    /// <param name="sensor">The sensor name.</param>
    /// <param name="fallback">The level the sensor reads by default.</param>
    /// <returns>The stated level, or the fallback.</returns>
    private static string LevelOf(JsonObject? checks, string sensor, string fallback) =>
        checks is not null
        && checks[sensor] is JsonValue value
        && value.TryGetValue<string>(out var stated)
        && stated is "block" or "warn" or "off"
            ? stated
            : fallback;

    /// <summary>The level the header action cap reads: the stated level of either the plain or the object form, or the profile default.</summary>
    /// <param name="checks">The stated checks object, or null.</param>
    /// <param name="fallback">The level the profile reads by default.</param>
    /// <returns>The stated level, or the fallback.</returns>
    private static string HeaderActionLevel(JsonObject? checks, string fallback)
    {
        if (checks is not null && checks["headerActionCap"] is JsonObject capped)
        {
            return LevelOf(capped, "level", fallback);
        }

        return LevelOf(checks, "headerActionCap", fallback);
    }

    /// <summary>The level the route stability check reads: the stated level of either the plain or the object form, or the fallback.</summary>
    /// <param name="checks">The stated checks object, or null.</param>
    /// <param name="fallback">The level the sensor reads by default.</param>
    /// <returns>The stated level, or the fallback.</returns>
    private static string RouteStabilityLevel(JsonObject? checks, string fallback)
    {
        if (checks is not null && checks["routeStability"] is JsonObject stated)
        {
            return LevelOf(stated, "level", fallback);
        }

        return LevelOf(checks, "routeStability", fallback);
    }

    /// <summary>The most layout shift one navigation allows: the maxShift of the object form, or the default.</summary>
    /// <param name="checks">The stated checks object, or null.</param>
    /// <returns>The stated shift limit of at least zero, or 0.02.</returns>
    private static double RouteStabilityMaxShiftOf(JsonObject? checks)
    {
        if (checks is not null
            && checks["routeStability"] is JsonObject stated
            && stated["maxShift"] is JsonValue value
            && value.TryGetValue<double>(out var maxShift)
            && maxShift >= 0)
        {
            return maxShift;
        }

        return 0.02;
    }

    /// <summary>The most actions a header holds: the maxActions of the object form, or null.</summary>
    /// <param name="checks">The stated checks object, or null.</param>
    /// <returns>The stated cap of at least one, or null.</returns>
    private static int? HeaderActionCapMaxOf(JsonObject? checks)
    {
        if (checks is not null
            && checks["headerActionCap"] is JsonObject capped
            && capped["maxActions"] is JsonValue value
            && value.TryGetValue<int>(out var maxActions)
            && maxActions >= 1)
        {
            return maxActions;
        }

        return null;
    }

    /// <summary>The route slugs the checks skip, keeping the first naming of each non-empty slug.</summary>
    /// <param name="verification">The verification object holding the waivers.</param>
    /// <returns>The waived route slugs, in declaration order.</returns>
    private static List<string> ExceptRoutesOf(JsonObject verification)
    {
        var routes = new List<string>();

        if (verification["exceptRoutes"] is JsonArray waived)
        {
            foreach (var entry in waived.OfType<JsonValue>())
            {
                if (entry.TryGetValue<string>(out var route)
                    && route.Length > 0
                    && !routes.Contains(route, StringComparer.Ordinal))
                {
                    routes.Add(route);
                }
            }
        }

        return routes;
    }

    /// <summary>The checks map of a profile with no overrides: every sensor at one level.</summary>
    /// <param name="level">The level every sensor reads.</param>
    /// <returns>The level of each sensor name.</returns>
    private static Dictionary<string, string> SensorDefaults(string level)
    {
        var defaults = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var sensor in SensorNames)
        {
            defaults[sensor] = level;
        }

        return defaults;
    }
}
