using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders typed settings accessors per <c>setting</c> record under
///     <c>Application/Settings/{Pascal}SettingAccessor.generated.cs</c>, exposing the
///     declared default, configuration section and property when keyed, numeric or
///     duration range bounds, choice membership, and read-time <c>outOfRange</c>
///     enforcement (<c>refuse</c>, <c>truncate</c>, or <c>degrade</c>).
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static partial class SettingsAccessorsRenderer
{
    /// <summary>Supported setting value types from <c>schemas/record.schema.yaml</c>.</summary>
    private static readonly HashSet<string> SupportedValueTypes = new(StringComparer.Ordinal)
    {
        "integer", "duration", "money", "boolean", "text", "choice",
    };

    /// <summary>Supported <c>outOfRange</c> policies from <c>schemas/record.schema.yaml</c>.</summary>
    private static readonly HashSet<string> SupportedOutOfRangeModes = new(StringComparer.Ordinal)
    {
        "refuse", "truncate", "degrade",
    };

    /// <summary>Parsed numeric or duration bounds for a setting value.</summary>
    /// <param name="MinNumber">Minimum numeric bound (integer or decimal money amount), or null.</param>
    /// <param name="MaxNumber">Maximum numeric bound (integer or decimal money amount), or null.</param>
    /// <param name="MinDurationTicks">Minimum duration bound in ticks, or null.</param>
    /// <param name="MaxDurationTicks">Maximum duration bound in ticks, or null.</param>
    /// <param name="MinInclusive">Whether the minimum bound is inclusive.</param>
    /// <param name="MaxInclusive">Whether the maximum bound is inclusive.</param>
    internal sealed record SettingBounds(
        decimal? MinNumber,
        decimal? MaxNumber,
        long? MinDurationTicks,
        long? MaxDurationTicks,
        bool MinInclusive,
        bool MaxInclusive)
    {
        /// <summary>Gets a value indicating whether at least one lower or upper bound is present.</summary>
        public bool HasAny =>
            MinNumber is not null
            || MaxNumber is not null
            || MinDurationTicks is not null
            || MaxDurationTicks is not null;
    }

    /// <summary>Resolved specification for one setting accessor.</summary>
    /// <param name="SettingId">The setting record identifier.</param>
    /// <param name="Module">The owning module name in kebab-case.</param>
    /// <param name="Name">The setting name in kebab-case.</param>
    /// <param name="Summary">The meaning or title of the setting.</param>
    /// <param name="ValueType">One of integer, duration, money, boolean, text, or choice.</param>
    /// <param name="UseInt64">Whether an integer setting requires <c>long</c> rather than <c>int</c>.</param>
    /// <param name="HasDefault">Whether a default value is declared.</param>
    /// <param name="DefaultLiteral">The C# literal or constructor expression for the default value.</param>
    /// <param name="Unit">The optional measurement unit.</param>
    /// <param name="Choices">Allowed choice values when <paramref name="ValueType"/> is <c>choice</c>.</param>
    /// <param name="Bounds">Parsed bounds, or null when none are declared.</param>
    /// <param name="OutOfRange">The <c>outOfRange</c> behavior: refuse, truncate, or degrade.</param>
    /// <param name="SetBy">Who sets the setting: product, operator, or tenant.</param>
    /// <param name="ConfigurationPath">Optional configuration path such as <c>Spending:ReminderDelay</c>.</param>
    /// <param name="RolloutExpiresOn">Optional feature-flag rollout retirement date.</param>
    public sealed record SettingAccessorSpec(
        string SettingId,
        string Module,
        string Name,
        string Summary,
        string ValueType,
        bool UseInt64,
        bool HasDefault,
        string? DefaultLiteral,
        string? Unit,
        IReadOnlyList<string> Choices,
        SettingBounds? Bounds,
        string OutOfRange,
        string SetBy,
        string? ConfigurationPath,
        DateOnly? RolloutExpiresOn);

    /// <summary>
    ///     Collects one generated typed setting accessor per <c>setting</c> record under
    ///     <c>Application/Settings/{Pascal}SettingAccessor.generated.cs</c>. A hand-written
    ///     <c>{Pascal}SettingAccessor.cs</c> declaring the accessor type suppresses generation,
    ///     because the generated accessor is sealed.
    /// </summary>
    /// <param name="model">The built project model holding the setting records.</param>
    /// <param name="target">The validated <c>settings-accessors</c> sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The error list to append sync-time contract errors to.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        List<string> errors)
    {
        foreach (var record in model.Records
            .Where(candidate => candidate.Type == RecordTypes.Setting && !candidate.Derived)
            .OrderBy(candidate => candidate.Id, StringComparer.Ordinal))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home;

            if (string.IsNullOrWhiteSpace(module) || !SyncPlan.MatchesModuleFilter(module))
            {
                continue;
            }

            if (!TryReadSpec(record, module, name, errors, out var spec) || spec is null)
            {
                continue;
            }

            var pascal = SyncNaming.ModulePascal(name);
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);
            var settingsFolder = Path.Combine(moduleFolder, "Application", "Settings");
            var handFile = Path.Combine(settingsFolder, $"{pascal}SettingAccessor.cs");

            var generatedPath = Path.Combine(settingsFolder, $"{pascal}SettingAccessor.generated.cs");

            if (HandWrittenAccessorOverrides(handFile, $"{pascal}SettingAccessor")
                && !SyncPlan.CurrentOptions.BypassSuppression)
            {
                SyncPlan.RecordAudit(new SyncPlan.SyncAuditEntry(
                    target.Kind,
                    module,
                    record.Id,
                    Relative(model, generatedPath),
                    "suppressed",
                    Relative(model, handFile),
                    "non-partial-type",
                    $"Hand-written {pascal}SettingAccessor suppresses the generated setting accessor."));
                continue;
            }

            var moduleNamespace = SyncNaming.ResolveModule(target.Namespace, module);
            var settingsNamespace = $"{moduleNamespace}.Application.Settings";
            var rootNamespace = moduleNamespace.Split('.')[0];

            files.Add(new SyncPlan.SyncedFile(
                generatedPath,
                RenderDotnet(spec, settingsNamespace, rootNamespace)));
        }
    }

    /// <summary>
    ///     Renders one typed setting accessor class as C#, enforcing its declared
    ///     default, bounds or choice membership, and <c>outOfRange</c> policy
    ///     (<c>refuse</c>, <c>truncate</c>, or <c>degrade</c>) at read time.
    /// </summary>
    /// <param name="spec">The resolved setting accessor specification.</param>
    /// <param name="namespace">The C# namespace of the synced accessor.</param>
    /// <param name="rootNamespace">The product root namespace holding <c>Kernel.Values</c>.</param>
    /// <returns>The rendered C# file text with LF line endings.</returns>
    public static string RenderDotnet(SettingAccessorSpec spec, string @namespace, string rootNamespace)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentException.ThrowIfNullOrWhiteSpace(@namespace);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootNamespace);

        var pascal = SyncNaming.ModulePascal(spec.Name);
        var className = $"{pascal}SettingAccessor";
        var csharpType = CSharpTypeOf(spec);
        var nullableType = csharpType + "?";
        var usings = new SortedSet<string>(StringComparer.Ordinal) { "System" };

        if (spec.ValueType == "choice")
        {
            usings.Add("System.Collections.Generic");
        }

        if (spec.ValueType == "money")
        {
            usings.Add(rootNamespace + ".Kernel.Values");
        }

        var (sectionName, keyProperty) = ConfigurationSplit(spec.ConfigurationPath);
        var bindProperty = SafeBindPropertyName(keyProperty);

        var lines = new List<string>();
        lines.Add($"namespace {@namespace};");
        lines.Add("");
        var summary = spec.Summary.Length > 0
            ? spec.Summary
            : $"Typed accessor for the {SyncNaming.Kebab(spec.Name)} setting ({spec.SettingId}).";
        lines.AddRange(SyncNaming.XmlDocLines(summary, ""));
        lines.Add(SyncNaming.ImplementsLine(spec.SettingId));
        lines.Add($"internal sealed class {className}");
        lines.Add("{");
        lines.Add("    /// <summary>The setting record identifier.</summary>");
        lines.Add($"    public const string RecordId = \"{SyncNaming.EscapeLiteral(spec.SettingId)}\";");
        lines.Add("");
        lines.Add("    /// <summary>Who sets this setting: product, operator, or tenant.</summary>");
        lines.Add($"    public const string SetBy = \"{SyncNaming.EscapeLiteral(spec.SetBy)}\";");

        if (spec.Unit is { Length: > 0 } unit)
        {
            lines.Add("");
            lines.Add("    /// <summary>The unit of the setting value.</summary>");
            lines.Add($"    public const string Unit = \"{SyncNaming.EscapeLiteral(unit)}\";");
        }

        if (sectionName is not null && spec.ConfigurationPath is not null)
        {
            lines.Add("");
            lines.Add("    /// <summary>The configuration section path binding this setting.</summary>");
            lines.Add($"    public const string SectionName = \"{SyncNaming.EscapeLiteral(sectionName)}\";");
            lines.Add("");
            lines.Add("    /// <summary>The full configuration key path binding this setting.</summary>");
            lines.Add($"    public const string ConfigurationPath = \"{SyncNaming.EscapeLiteral(spec.ConfigurationPath)}\";");
        }

        if (spec.HasDefault && spec.DefaultLiteral is not null)
        {
            lines.Add("");
            lines.Add("    /// <summary>The declared default value when no override is configured.</summary>");

            if (spec.ValueType is "integer" or "boolean" or "text" or "choice")
            {
                lines.Add($"    public const {csharpType} DefaultValue = {spec.DefaultLiteral};");
            }
            else
            {
                lines.Add($"    public static readonly {csharpType} DefaultValue = {spec.DefaultLiteral};");
            }
        }

        AppendBoundsMetadata(spec, csharpType, lines);

        if (spec.ValueType == "choice" && spec.Choices.Count > 0)
        {
            var literals = string.Join(", ", spec.Choices.Select(choice => $"\"{SyncNaming.EscapeLiteral(choice)}\""));
            lines.Add("");
            lines.Add("    /// <summary>The allowed choice values declared for this setting.</summary>");
            lines.Add($"    private static readonly HashSet<string> AllowedChoices = new(StringComparer.Ordinal) {{ {literals} }};");
        }

        if (spec.RolloutExpiresOn is { } expiresOn)
        {
            lines.Add("");
            lines.Add("    /// <summary>The date on which this feature-flag rollout retires.</summary>");
            lines.Add($"    public static readonly DateOnly RolloutExpiresOn = new DateOnly({expiresOn.Year}, {expiresOn.Month}, {expiresOn.Day});");
            lines.Add("");
            lines.Add("    /// <summary>Returns whether the feature-flag rollout has expired on <paramref name=\"asOf\"/>.</summary>");
            lines.Add("    /// <param name=\"asOf\">The calendar date to check.</param>");
            lines.Add("    /// <returns>True when <paramref name=\"asOf\"/> is after <see cref=\"RolloutExpiresOn\"/>.</returns>");
            lines.Add("    public static bool IsRolloutExpired(DateOnly asOf) => asOf > RolloutExpiresOn;");
        }

        lines.Add("");
        lines.Add("    /// <summary>Gets the configured raw value before default and range resolution.</summary>");
        lines.Add($"    public {nullableType} {bindProperty} {{ get; init; }}");
        lines.Add("");
        lines.Add("    /// <summary>Reads the effective setting value, applying the declared default and out-of-range rule.</summary>");
        lines.Add("    /// <returns>The resolved setting value.</returns>");
        lines.Add($"    public {csharpType} Read() => Resolve({bindProperty});");
        lines.Add("");
        lines.Add("    /// <summary>Resolves a raw configured setting value against the declared default, bounds, and out-of-range policy.</summary>");
        lines.Add("    /// <param name=\"value\">The raw configured value, or null when unset.</param>");
        lines.Add("    /// <returns>The resolved effective value.</returns>");
        lines.Add($"    public static {csharpType} Resolve({nullableType} value)");
        lines.Add("    {");
        AppendResolveBody(spec, csharpType, lines);
        lines.Add("    }");
        lines.Add("}");

        var trimmedUsings = SyncNaming.TrimUsings(usings, string.Join('\n', lines), @namespace);

        var fileLines = new List<string>(SyncNaming.FileHeaderLines());

        foreach (var usingName in trimmedUsings)
        {
            fileLines.Add($"using {usingName};");
        }

        if (trimmedUsings.Count > 0)
        {
            fileLines.Add("");
        }

        fileLines.AddRange(lines);
        return string.Join('\n', fileLines) + "\n";
    }

    /// <summary>Emits <c>Min*</c>/<c>Max*</c> constants or static fields for bounded settings.</summary>
    /// <param name="spec">The setting accessor specification.</param>
    /// <param name="csharpType">The resolved C# value type.</param>
    /// <param name="lines">The class lines list to append to.</param>
    private static void AppendBoundsMetadata(SettingAccessorSpec spec, string csharpType, List<string> lines)
    {
        if (spec.Bounds is not { HasAny: true } bounds)
        {
            return;
        }

        if (spec.ValueType == "integer")
        {
            if (bounds.MinNumber is { } min)
            {
                lines.Add("");
                lines.Add("    /// <summary>The declared lower bound.</summary>");
                lines.Add($"    public const {csharpType} MinValue = {FormatIntegerLiteral(min, spec.UseInt64)};");
            }

            if (bounds.MaxNumber is { } max)
            {
                lines.Add("");
                lines.Add("    /// <summary>The declared upper bound.</summary>");
                lines.Add($"    public const {csharpType} MaxValue = {FormatIntegerLiteral(max, spec.UseInt64)};");
            }
        }
        else if (spec.ValueType == "duration")
        {
            if (bounds.MinDurationTicks is { } minTicks)
            {
                lines.Add("");
                lines.Add("    /// <summary>The declared minimum duration.</summary>");
                lines.Add($"    public static readonly TimeSpan MinValue = {FormatTimeSpan(minTicks)};");
            }

            if (bounds.MaxDurationTicks is { } maxTicks)
            {
                lines.Add("");
                lines.Add("    /// <summary>The declared maximum duration.</summary>");
                lines.Add($"    public static readonly TimeSpan MaxValue = {FormatTimeSpan(maxTicks)};");
            }
        }
        else if (spec.ValueType == "money")
        {
            if (bounds.MinNumber is { } min)
            {
                lines.Add("");
                lines.Add("    /// <summary>The declared minimum money amount.</summary>");
                lines.Add($"    public const decimal MinAmount = {min.ToString(CultureInfo.InvariantCulture)}m;");
            }

            if (bounds.MaxNumber is { } max)
            {
                lines.Add("");
                lines.Add("    /// <summary>The declared maximum money amount.</summary>");
                lines.Add($"    public const decimal MaxAmount = {max.ToString(CultureInfo.InvariantCulture)}m;");
            }
        }
    }

    /// <summary>Emits the body of <c>Resolve</c> enforcing <c>default</c>, bounds/choices, and <c>outOfRange</c>.</summary>
    /// <param name="spec">The setting accessor specification.</param>
    /// <param name="csharpType">The resolved C# value type.</param>
    /// <param name="lines">The method lines list to append to.</param>
    private static void AppendResolveBody(SettingAccessorSpec spec, string csharpType, List<string> lines)
    {
        if (spec.HasDefault && spec.DefaultLiteral is not null)
        {
            lines.Add("        if (value is null)");
            lines.Add("        {");
            lines.Add("            return DefaultValue;");
            lines.Add("        }");
        }
        else
        {
            lines.Add("        if (value is null)");
            lines.Add("        {");
            lines.Add($"            throw new InvalidOperationException($\"Setting '{{RecordId}}' has no configured value and no declared default.\");");
            lines.Add("        }");
        }

        lines.Add("");
        var candidateExpr = spec.ValueType is "text" or "choice" ? "value" : "value.Value";

        if (spec.ValueType == "choice" && spec.Choices.Count > 0)
        {
            lines.Add($"        if (!AllowedChoices.Contains({candidateExpr}))");
            lines.Add("        {");

            if (spec.OutOfRange is "degrade" or "truncate")
            {
                var fallback = spec.HasDefault && spec.DefaultLiteral is not null
                    ? "DefaultValue"
                    : $"\"{SyncNaming.EscapeLiteral(spec.Choices[0])}\"";
                lines.Add($"            return {fallback};");
            }
            else
            {
                lines.Add($"            throw new ArgumentOutOfRangeException(nameof(value), {candidateExpr}, $\"Setting '{{RecordId}}' value is not an allowed choice.\");");
            }

            lines.Add("        }");
            lines.Add("");
            lines.Add($"        return {candidateExpr};");
            return;
        }

        if (spec.Bounds is not { HasAny: true } bounds)
        {
            lines.Add($"        return {candidateExpr};");
            return;
        }

        if (spec.ValueType == "integer")
        {
            AppendComparableBoundsBody(
                candidateExpr,
                "MinValue",
                "MaxValue",
                bounds.MinNumber is not null,
                bounds.MaxNumber is not null,
                bounds.MinInclusive,
                bounds.MaxInclusive,
                clampedMin: bounds.MinNumber is { } minN
                    ? (bounds.MinInclusive ? "MinValue" : FormatIntegerLiteral(minN + 1m, spec.UseInt64))
                    : null,
                clampedMax: bounds.MaxNumber is { } maxN
                    ? (bounds.MaxInclusive ? "MaxValue" : FormatIntegerLiteral(maxN - 1m, spec.UseInt64))
                    : null,
                spec.HasDefault,
                spec.OutOfRange,
                isMoney: false,
                lines);
        }
        else if (spec.ValueType == "duration")
        {
            AppendComparableBoundsBody(
                candidateExpr,
                "MinValue",
                "MaxValue",
                bounds.MinDurationTicks is not null,
                bounds.MaxDurationTicks is not null,
                bounds.MinInclusive,
                bounds.MaxInclusive,
                clampedMin: bounds.MinDurationTicks is { } minT
                    ? (bounds.MinInclusive ? "MinValue" : FormatTimeSpan(minT + 1L))
                    : null,
                clampedMax: bounds.MaxDurationTicks is { } maxT
                    ? (bounds.MaxInclusive ? "MaxValue" : FormatTimeSpan(maxT - 1L))
                    : null,
                spec.HasDefault,
                spec.OutOfRange,
                isMoney: false,
                lines);
        }
        else if (spec.ValueType == "money")
        {
            var clampedMin = bounds.MinNumber is { } minM
                ? (bounds.MinInclusive
                    ? "MinAmount"
                    : FormatDecimalLiteral(minM + 0.01m))
                : null;
            var clampedMax = bounds.MaxNumber is { } maxM
                ? (bounds.MaxInclusive
                    ? "MaxAmount"
                    : FormatDecimalLiteral(maxM - 0.01m))
                : null;
            AppendComparableBoundsBody(
                candidateExpr,
                "MinAmount",
                "MaxAmount",
                bounds.MinNumber is not null,
                bounds.MaxNumber is not null,
                bounds.MinInclusive,
                bounds.MaxInclusive,
                clampedMin,
                clampedMax,
                spec.HasDefault,
                spec.OutOfRange,
                isMoney: true,
                lines);
        }
        else
        {
            lines.Add($"        return {candidateExpr};");
        }
    }

    /// <summary>Emits lower/upper bound checks with <c>refuse</c>, <c>truncate</c>, or <c>degrade</c> handling.</summary>
    /// <param name="candidateExpr">The C# expression holding the non-null candidate value.</param>
    /// <param name="minSymbol">The constant or static field name for the minimum bound.</param>
    /// <param name="maxSymbol">The constant or static field name for the maximum bound.</param>
    /// <param name="hasMin">Whether a lower bound exists.</param>
    /// <param name="hasMax">Whether an upper bound exists.</param>
    /// <param name="minInclusive">Whether the lower bound is inclusive.</param>
    /// <param name="maxInclusive">Whether the upper bound is inclusive.</param>
    /// <param name="clampedMin">The C# expression to return when truncating below min.</param>
    /// <param name="clampedMax">The C# expression to return when truncating above max.</param>
    /// <param name="hasDefault">Whether a default value is declared.</param>
    /// <param name="outOfRange">The <c>outOfRange</c> policy.</param>
    /// <param name="isMoney">Whether the candidate is a <c>Money</c> value whose <c>Amount</c> is bounded.</param>
    /// <param name="lines">The method lines list to append to.</param>
    private static void AppendComparableBoundsBody(
        string candidateExpr,
        string minSymbol,
        string maxSymbol,
        bool hasMin,
        bool hasMax,
        bool minInclusive,
        bool maxInclusive,
        string? clampedMin,
        string? clampedMax,
        bool hasDefault,
        string outOfRange,
        bool isMoney,
        List<string> lines)
    {
        var comparedExpr = isMoney ? $"{candidateExpr}.Amount" : candidateExpr;
        var minOp = minInclusive ? "<" : "<=";
        var maxOp = maxInclusive ? ">" : ">=";

        if (hasMin)
        {
            lines.Add($"        if ({comparedExpr} {minOp} {minSymbol})");
            lines.Add("        {");
            lines.Add(outOfRange switch
            {
                "truncate" => isMoney
                    ? $"            return new Money({clampedMin}, {candidateExpr}.Currency);"
                    : $"            return {clampedMin};",
                "degrade" when hasDefault => "            return DefaultValue;",
                "degrade" => isMoney
                    ? $"            return new Money({clampedMin}, {candidateExpr}.Currency);"
                    : $"            return {clampedMin};",
                _ => $"            throw new ArgumentOutOfRangeException(nameof(value), {candidateExpr}, $\"Setting '{{RecordId}}' value is below the declared range.\");",
            });
            lines.Add("        }");
            lines.Add("");
        }

        if (hasMax)
        {
            lines.Add($"        if ({comparedExpr} {maxOp} {maxSymbol})");
            lines.Add("        {");
            lines.Add(outOfRange switch
            {
                "truncate" => isMoney
                    ? $"            return new Money({clampedMax}, {candidateExpr}.Currency);"
                    : $"            return {clampedMax};",
                "degrade" when hasDefault => "            return DefaultValue;",
                "degrade" => isMoney
                    ? $"            return new Money({clampedMax}, {candidateExpr}.Currency);"
                    : $"            return {clampedMax};",
                _ => $"            throw new ArgumentOutOfRangeException(nameof(value), {candidateExpr}, $\"Setting '{{RecordId}}' value exceeds the declared range.\");",
            });
            lines.Add("        }");
            lines.Add("");
        }

        lines.Add($"        return {candidateExpr};");
    }

    /// <summary>Parses a setting record into a <see cref="SettingAccessorSpec"/>, reporting sync-time contract errors.</summary>
    /// <param name="record">The setting record.</param>
    /// <param name="module">The owning module name.</param>
    /// <param name="name">The setting kebab-case name.</param>
    /// <param name="errors">The error list receiving invalid setting declarations.</param>
    /// <param name="spec">The parsed specification when successful; otherwise null.</param>
    /// <returns>True when the setting parsed cleanly; otherwise false.</returns>
    internal static bool TryReadSpec(
        Record record,
        string module,
        string name,
        List<string> errors,
        out SettingAccessorSpec? spec)
    {
        spec = null;

        if (record.Raw.ValueKind != JsonValueKind.Object
            || !record.Raw.TryGetProperty(RecordFields.Value, out var valueNode)
            || valueNode.ValueKind != JsonValueKind.Object)
        {
            errors.Add($"Setting '{record.Id}' declares no value object.");
            return false;
        }

        var valueType = TextOf(valueNode, RecordFields.Type);

        if (valueType is not { Length: > 0 } || !SupportedValueTypes.Contains(valueType))
        {
            errors.Add($"Setting '{record.Id}' declares unsupported value type '{valueType ?? "none"}'.");
            return false;
        }

        var outOfRange = TextOf(valueNode, RecordFields.OutOfRange) ?? "refuse";

        if (!SupportedOutOfRangeModes.Contains(outOfRange))
        {
            errors.Add($"Setting '{record.Id}' declares unsupported outOfRange '{outOfRange}'; use refuse, truncate, or degrade.");
            return false;
        }

        var unit = TextOf(valueNode, RecordFields.Unit);
        var choices = SyncPlan.EntryStrings(valueNode, RecordFields.Choices);

        if (valueType == "choice" && choices.Count == 0)
        {
            errors.Add($"Setting '{record.Id}' declares value type 'choice' with no choices.");
            return false;
        }

        if (!TryReadBounds(record.Id, valueType, unit, valueNode, errors, out var bounds))
        {
            return false;
        }

        var (hasDefault, defaultLiteral, defaultNumber) = ReadDefault(record, valueType, valueNode, errors, out var defaultValid);

        if (!defaultValid)
        {
            return false;
        }

        var useInt64 = valueType == "integer"
            && ((defaultNumber is { } dn && (dn < int.MinValue || dn > int.MaxValue))
                || (bounds?.MinNumber is { } bmin && (bmin < int.MinValue || bmin > int.MaxValue))
                || (bounds?.MaxNumber is { } bmax && (bmax < int.MinValue || bmax > int.MaxValue)));

        DateOnly? rolloutExpiresOn = null;

        if (record.Raw.TryGetProperty("rollout", out var rolloutNode)
            && rolloutNode.ValueKind == JsonValueKind.Object)
        {
            if (!hasDefault
                && valueType == "boolean"
                && rolloutNode.TryGetProperty("defaultEnabled", out var defaultEnabled)
                && defaultEnabled.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                hasDefault = true;
                defaultLiteral = defaultEnabled.ValueKind == JsonValueKind.True ? "true" : "false";
            }

            if (TextOf(rolloutNode, RecordFields.ExpiresOn) is { Length: > 0 } expiresText
                && DateOnly.TryParseExact(expiresText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            {
                rolloutExpiresOn = parsedDate;
            }
        }

        var summary = record.Field(RecordFields.Meaning)
            ?? (record.Title.Length > 0
                ? record.Title + "."
                : $"Typed accessor for the {SyncNaming.Kebab(name)} setting ({record.Id}).");
        var setBy = record.Field(RecordFields.SetBy) ?? "operator";
        var configPath = record.Field(RecordFields.ConfigurationPath);

        spec = new SettingAccessorSpec(
            record.Id,
            module,
            name,
            summary,
            valueType,
            useInt64,
            hasDefault,
            defaultLiteral,
            unit,
            choices,
            bounds,
            outOfRange,
            setBy,
            configPath,
            rolloutExpiresOn);

        return true;
    }

    /// <summary>Reads <c>bounds</c> or <c>range</c> from a setting value node, validating ordering and unit conversion.</summary>
    /// <param name="settingId">The setting record identifier.</param>
    /// <param name="valueType">The declared setting value type.</param>
    /// <param name="unit">The optional measurement unit.</param>
    /// <param name="valueNode">The <c>value</c> JSON object.</param>
    /// <param name="errors">The error list receiving invalid bounds.</param>
    /// <param name="bounds">The parsed bounds, or null.</param>
    /// <returns>True when bounds parsed cleanly; otherwise false.</returns>
    private static bool TryReadBounds(
        string settingId,
        string valueType,
        string? unit,
        JsonElement valueNode,
        List<string> errors,
        out SettingBounds? bounds)
    {
        bounds = null;

        if (valueNode.TryGetProperty("bounds", out var boundsNode) && boundsNode.ValueKind == JsonValueKind.Object)
        {
            decimal? minNum = NumberOf(boundsNode, "min");
            decimal? maxNum = NumberOf(boundsNode, "max");
            var inclusive = !boundsNode.TryGetProperty("inclusive", out var incNode)
                || incNode.ValueKind != JsonValueKind.False;

            if (valueType == "duration")
            {
                long? minTicks = minNum is { } mn ? ConvertDurationUnit(settingId, mn, unit, errors) : null;
                long? maxTicks = maxNum is { } mx ? ConvertDurationUnit(settingId, mx, unit, errors) : null;

                if ((minNum is not null && minTicks is null) || (maxNum is not null && maxTicks is null))
                {
                    return false;
                }

                if (minTicks is { } t0 && maxTicks is { } t1 && (inclusive ? t0 > t1 : t0 >= t1))
                {
                    errors.Add($"Setting '{settingId}' declares bounds where min exceeds max.");
                    return false;
                }

                bounds = new SettingBounds(null, null, minTicks, maxTicks, inclusive, inclusive);
                return true;
            }

            if (minNum is { } n0 && maxNum is { } n1 && (inclusive ? n0 > n1 : n0 >= n1))
            {
                errors.Add($"Setting '{settingId}' declares bounds where min exceeds max.");
                return false;
            }

            bounds = new SettingBounds(minNum, maxNum, null, null, inclusive, inclusive);
            return true;
        }

        if (TextOf(valueNode, RecordFields.Range) is { Length: > 0 } rangeText)
        {
            return TryParseRange(settingId, valueType, unit, rangeText, errors, out bounds);
        }

        return true;
    }

    /// <summary>Parses a setting <c>range</c> text into <see cref="SettingBounds"/>.</summary>
    /// <param name="settingId">The setting record identifier.</param>
    /// <param name="valueType">The declared setting value type.</param>
    /// <param name="unit">The optional measurement unit.</param>
    /// <param name="rangeText">The raw range text.</param>
    /// <param name="errors">The error list receiving invalid range errors.</param>
    /// <param name="bounds">The parsed bounds, or null.</param>
    /// <returns>True when parsed cleanly; otherwise false.</returns>
    private static bool TryParseRange(
        string settingId,
        string valueType,
        string? unit,
        string rangeText,
        List<string> errors,
        out SettingBounds? bounds)
    {
        bounds = null;
        var trimmed = rangeText.Trim();

        if (valueType == "duration")
        {
            if (TryParseDurationRange(trimmed, out var minTicks, out var maxTicks, out var minInc, out var maxInc))
            {
                if (minTicks is { } t0 && maxTicks is { } t1 && ((minInc && maxInc) ? t0 > t1 : t0 >= t1))
                {
                    errors.Add($"Setting '{settingId}' declares range '{rangeText}' where minimum exceeds maximum.");
                    return false;
                }

                bounds = new SettingBounds(null, null, minTicks, maxTicks, minInc, maxInc);
                return true;
            }

            if (TryParseNumericRange(trimmed, out var numMin, out var numMax, out minInc, out maxInc))
            {
                long? tMin = numMin is { } mn ? ConvertDurationUnit(settingId, mn, unit, errors) : null;
                long? tMax = numMax is { } mx ? ConvertDurationUnit(settingId, mx, unit, errors) : null;

                if ((numMin is not null && tMin is null) || (numMax is not null && tMax is null))
                {
                    return false;
                }

                if (tMin is { } a && tMax is { } b && ((minInc && maxInc) ? a > b : a >= b))
                {
                    errors.Add($"Setting '{settingId}' declares range '{rangeText}' where minimum exceeds maximum.");
                    return false;
                }

                bounds = new SettingBounds(null, null, tMin, tMax, minInc, maxInc);
                return true;
            }

            errors.Add($"Setting '{settingId}' declares unparseable duration range '{rangeText}'.");
            return false;
        }

        if (valueType is "integer" or "money")
        {
            if (TryParseNumericRange(trimmed, out var numMin, out var numMax, out var minInc, out var maxInc))
            {
                if (numMin is { } a && numMax is { } b && ((minInc && maxInc) ? a > b : a >= b))
                {
                    errors.Add($"Setting '{settingId}' declares range '{rangeText}' where minimum exceeds maximum.");
                    return false;
                }

                bounds = new SettingBounds(numMin, numMax, null, null, minInc, maxInc);
                return true;
            }

            errors.Add($"Setting '{settingId}' declares unparseable numeric range '{rangeText}'.");
            return false;
        }

        return true;
    }

    /// <summary>Parses a numeric range expression such as <c>1-10</c>, <c>1..10</c>, <c>[1, 10)</c>, or <c>&gt;= 1</c>.</summary>
    /// <param name="text">The trimmed range text.</param>
    /// <param name="min">The parsed lower bound, or null.</param>
    /// <param name="max">The parsed upper bound, or null.</param>
    /// <param name="minInclusive">Whether the lower bound is inclusive.</param>
    /// <param name="maxInclusive">Whether the upper bound is inclusive.</param>
    /// <returns>True when the range matched a supported numeric pattern; otherwise false.</returns>
    private static bool TryParseNumericRange(
        string text,
        out decimal? min,
        out decimal? max,
        out bool minInclusive,
        out bool maxInclusive)
    {
        min = null;
        max = null;
        minInclusive = true;
        maxInclusive = true;

        var bracketMatch = BracketNumericRangeRegex().Match(text);

        if (bracketMatch.Success)
        {
            minInclusive = bracketMatch.Groups[1].Value == "[";
            maxInclusive = bracketMatch.Groups[4].Value == "]";
            min = decimal.Parse(bracketMatch.Groups[2].Value, CultureInfo.InvariantCulture);
            max = decimal.Parse(bracketMatch.Groups[3].Value, CultureInfo.InvariantCulture);
            return true;
        }

        var twoSideMatch = TwoSideNumericRangeRegex().Match(text);

        if (twoSideMatch.Success)
        {
            min = decimal.Parse(twoSideMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            max = decimal.Parse(twoSideMatch.Groups[2].Value, CultureInfo.InvariantCulture);
            return true;
        }

        var oneSideMatch = OneSideNumericRangeRegex().Match(text);

        if (oneSideMatch.Success)
        {
            var op = oneSideMatch.Groups[1].Value;
            var number = decimal.Parse(oneSideMatch.Groups[2].Value, CultureInfo.InvariantCulture);

            if (op is ">=" or ">")
            {
                min = number;
                minInclusive = op == ">=";
                return true;
            }

            if (op is "<=" or "<")
            {
                max = number;
                maxInclusive = op == "<=";
                return true;
            }
        }

        return false;
    }

    /// <summary>Parses an ISO 8601 duration range expression such as <c>PT1M-PT24H</c>, <c>PT5S..PT1H</c>, or <c>&gt;= PT1M</c>.</summary>
    /// <param name="text">The trimmed range text.</param>
    /// <param name="minTicks">The parsed lower bound in ticks, or null.</param>
    /// <param name="maxTicks">The parsed upper bound in ticks, or null.</param>
    /// <param name="minInclusive">Whether the lower bound is inclusive.</param>
    /// <param name="maxInclusive">Whether the upper bound is inclusive.</param>
    /// <returns>True when the range matched a supported duration pattern; otherwise false.</returns>
    private static bool TryParseDurationRange(
        string text,
        out long? minTicks,
        out long? maxTicks,
        out bool minInclusive,
        out bool maxInclusive)
    {
        minTicks = null;
        maxTicks = null;
        minInclusive = true;
        maxInclusive = true;

        var twoSide = TwoSideDurationRangeRegex().Match(text);

        if (twoSide.Success
            && TryParseIsoDurationTicks(twoSide.Groups[1].Value, out var low)
            && TryParseIsoDurationTicks(twoSide.Groups[2].Value, out var high))
        {
            minTicks = low;
            maxTicks = high;
            return true;
        }

        var oneSide = OneSideDurationRangeRegex().Match(text);

        if (oneSide.Success && TryParseIsoDurationTicks(oneSide.Groups[2].Value, out var bound))
        {
            var op = oneSide.Groups[1].Value;

            if (op is ">=" or ">")
            {
                minTicks = bound;
                minInclusive = op == ">=";
                return true;
            }

            if (op is "<=" or "<")
            {
                maxTicks = bound;
                maxInclusive = op == "<=";
                return true;
            }
        }

        return false;
    }

    /// <summary>Converts a numeric duration bound to ticks using the declared unit.</summary>
    /// <param name="settingId">The setting record identifier.</param>
    /// <param name="amount">The numeric bound value.</param>
    /// <param name="unit">The duration unit name.</param>
    /// <param name="errors">The error list receiving invalid unit or overflow errors.</param>
    /// <returns>The converted ticks, or null on error.</returns>
    private static long? ConvertDurationUnit(string settingId, decimal amount, string? unit, List<string> errors)
    {
        var normalized = (unit ?? "seconds").Trim().ToLowerInvariant();
        long multiplier;

        switch (normalized)
        {
            case "ms":
            case "millisecond":
            case "milliseconds":
                multiplier = TimeSpan.TicksPerMillisecond;
                break;
            case "s":
            case "sec":
            case "second":
            case "seconds":
                multiplier = TimeSpan.TicksPerSecond;
                break;
            case "m":
            case "min":
            case "minute":
            case "minutes":
                multiplier = TimeSpan.TicksPerMinute;
                break;
            case "h":
            case "hr":
            case "hour":
            case "hours":
                multiplier = TimeSpan.TicksPerHour;
                break;
            case "d":
            case "day":
            case "days":
                multiplier = TimeSpan.TicksPerDay;
                break;
            default:
                errors.Add($"Setting '{settingId}' uses unrecognized duration unit '{unit}' for numeric bounds.");
                return null;
        }

        var ticks = amount * multiplier;

        if (ticks < long.MinValue || ticks > long.MaxValue)
        {
            errors.Add($"Setting '{settingId}' duration bound overflows TimeSpan ticks.");
            return null;
        }

        return (long)decimal.Round(ticks);
    }

    /// <summary>Reads the declared <c>default</c> value as a C# literal expression.</summary>
    /// <param name="record">The setting record.</param>
    /// <param name="valueType">The declared setting value type.</param>
    /// <param name="valueNode">The <c>value</c> JSON object.</param>
    /// <param name="errors">The error list receiving invalid default errors.</param>
    /// <param name="valid">Outputs whether the default parsed cleanly (or was absent).</param>
    /// <returns>Whether a default exists, its C# literal, and its numeric value when applicable.</returns>
    private static (bool HasDefault, string? Literal, decimal? Number) ReadDefault(
        Record record,
        string valueType,
        JsonElement valueNode,
        List<string> errors,
        out bool valid)
    {
        valid = true;

        if (!valueNode.TryGetProperty(RecordFields.Default, out var defaultNode)
            || defaultNode.ValueKind == JsonValueKind.Null)
        {
            return (false, null, null);
        }

        switch (valueType)
        {
            case "integer":
                if (defaultNode.ValueKind == JsonValueKind.Number && defaultNode.TryGetDecimal(out var num))
                {
                    var useInt64 = num < int.MinValue || num > int.MaxValue;
                    return (true, FormatIntegerLiteral(num, useInt64), num);
                }

                errors.Add($"Setting '{record.Id}' declares a non-numeric default for an integer setting.");
                valid = false;
                return (false, null, null);

            case "duration":
                if (defaultNode.ValueKind == JsonValueKind.String
                    && defaultNode.GetString() is { Length: > 0 } iso
                    && TryParseIsoDurationTicks(iso, out var ticks))
                {
                    return (true, FormatTimeSpan(ticks), null);
                }

                errors.Add($"Setting '{record.Id}' declares an invalid ISO 8601 duration default.");
                valid = false;
                return (false, null, null);

            case "money":
                if (defaultNode.ValueKind == JsonValueKind.Object
                    && defaultNode.TryGetProperty(RecordFields.Amount, out var amountNode)
                    && amountNode.ValueKind == JsonValueKind.Number
                    && amountNode.TryGetDecimal(out var amount)
                    && TextOf(defaultNode, RecordFields.Currency) is { Length: 3 } currency)
                {
                    return (true, $"new Money({FormatDecimalLiteral(amount)}, \"{SyncNaming.EscapeLiteral(currency)}\")", amount);
                }

                errors.Add($"Setting '{record.Id}' declares an invalid money default.");
                valid = false;
                return (false, null, null);

            case "boolean":
                if (defaultNode.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    return (true, defaultNode.ValueKind == JsonValueKind.True ? "true" : "false", null);
                }

                errors.Add($"Setting '{record.Id}' declares a non-boolean default for a boolean setting.");
                valid = false;
                return (false, null, null);

            case "text":
            case "choice":
                if (defaultNode.ValueKind == JsonValueKind.String)
                {
                    return (true, $"\"{SyncNaming.EscapeLiteral(defaultNode.GetString() ?? "")}\"", null);
                }

                errors.Add($"Setting '{record.Id}' declares a non-string default for {SyncNaming.IndefiniteArticle(valueType)} {valueType} setting.");
                valid = false;
                return (false, null, null);

            default:
                return (false, null, null);
        }
    }

    /// <summary>Parses an ISO 8601 duration text such as <c>PT15M</c> or <c>P7D</c> into ticks.</summary>
    /// <param name="text">The ISO 8601 duration string.</param>
    /// <param name="ticks">The parsed duration in ticks.</param>
    /// <returns>True when the duration parsed; otherwise false.</returns>
    private static bool TryParseIsoDurationTicks(string text, out long ticks)
    {
        ticks = 0;

        if (text.Length < 2 || text[0] != 'P')
        {
            return false;
        }

        var index = 1;
        var inTime = false;
        var any = false;
        decimal total = 0;

        while (index < text.Length)
        {
            if (text[index] == 'T')
            {
                if (inTime)
                {
                    return false;
                }

                inTime = true;
                index++;
                continue;
            }

            var start = index;

            while (index < text.Length && (char.IsDigit(text[index]) || text[index] == '.'))
            {
                index++;
            }

            if (start == index || index >= text.Length
                || !decimal.TryParse(text[start..index], NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            var unit = text[index++];
            long unitTicks;

            switch (unit)
            {
                case 'W' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay * 7;
                    break;
                case 'D' when !inTime:
                    unitTicks = TimeSpan.TicksPerDay;
                    break;
                case 'H' when inTime:
                    unitTicks = TimeSpan.TicksPerHour;
                    break;
                case 'M' when inTime:
                    unitTicks = TimeSpan.TicksPerMinute;
                    break;
                case 'S' when inTime:
                    unitTicks = TimeSpan.TicksPerSecond;
                    break;
                default:
                    return false;
            }

            total += value * unitTicks;
            any = true;
        }

        if (!any || total > long.MaxValue)
        {
            return false;
        }

        ticks = (long)decimal.Round(total);
        return true;
    }

    /// <summary>Formats a tick count as the cleanest <c>TimeSpan.From*</c> expression.</summary>
    /// <param name="ticks">The duration ticks.</param>
    /// <returns>The C# <c>TimeSpan</c> expression.</returns>
    private static string FormatTimeSpan(long ticks)
    {
        if (ticks == 0)
        {
            return "TimeSpan.Zero";
        }

        if (ticks % TimeSpan.TicksPerDay == 0)
        {
            return $"TimeSpan.FromDays({ticks / TimeSpan.TicksPerDay})";
        }

        if (ticks % TimeSpan.TicksPerHour == 0)
        {
            return $"TimeSpan.FromHours({ticks / TimeSpan.TicksPerHour})";
        }

        if (ticks % TimeSpan.TicksPerMinute == 0)
        {
            return $"TimeSpan.FromMinutes({ticks / TimeSpan.TicksPerMinute})";
        }

        if (ticks % TimeSpan.TicksPerSecond == 0)
        {
            return $"TimeSpan.FromSeconds({ticks / TimeSpan.TicksPerSecond})";
        }

        if (ticks % TimeSpan.TicksPerMillisecond == 0)
        {
            return $"TimeSpan.FromMilliseconds({ticks / TimeSpan.TicksPerMillisecond})";
        }

        return $"TimeSpan.FromTicks({ticks})";
    }

    /// <summary>Formats an integer number literal as <c>int</c> or <c>long</c>.</summary>
    /// <param name="value">The numeric value.</param>
    /// <param name="useInt64">Whether to emit an <c>L</c>-suffixed <c>long</c> literal.</param>
    /// <returns>The C# integer literal.</returns>
    private static string FormatIntegerLiteral(decimal value, bool useInt64)
    {
        var truncated = (long)decimal.Truncate(value);
        return useInt64
            ? truncated.ToString(CultureInfo.InvariantCulture) + "L"
            : truncated.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Formats a decimal literal with an <c>m</c> suffix.</summary>
    /// <param name="value">The decimal value.</param>
    /// <returns>The C# decimal literal.</returns>
    private static string FormatDecimalLiteral(decimal value) =>
        value.ToString(CultureInfo.InvariantCulture) + "m";

    /// <summary>Returns the C# type for a setting value type.</summary>
    /// <param name="spec">The setting accessor specification.</param>
    /// <returns>The C# type name.</returns>
    private static string CSharpTypeOf(SettingAccessorSpec spec) => spec.ValueType switch
    {
        "integer" => spec.UseInt64 ? "long" : "int",
        "duration" => "TimeSpan",
        "money" => "Money",
        "boolean" => "bool",
        "text" => "string",
        "choice" => "string",
        _ => "string",
    };

    /// <summary>Splits a colon-joined <c>configurationPath</c> into its section prefix and property name.</summary>
    /// <param name="configurationPath">The optional colon-separated configuration key path.</param>
    /// <returns>The section prefix (or null) and the key property name.</returns>
    private static (string? SectionName, string KeyProperty) ConfigurationSplit(string? configurationPath)
    {
        if (configurationPath is not { Length: > 0 })
        {
            return (null, "Value");
        }

        var lastColon = configurationPath.LastIndexOf(':');

        if (lastColon <= 0 || lastColon >= configurationPath.Length - 1)
        {
            return (null, SyncNaming.Pascal(configurationPath));
        }

        return (configurationPath[..lastColon], configurationPath[(lastColon + 1)..]);
    }

    /// <summary>Ensures the bind property name does not collide with generated static metadata or methods.</summary>
    /// <param name="candidate">The preferred property name.</param>
    /// <returns>The safe property name.</returns>
    private static string SafeBindPropertyName(string candidate) => candidate is
        "RecordId" or "SetBy" or "Unit" or "SectionName" or "ConfigurationPath"
        or "DefaultValue" or "MinValue" or "MaxValue" or "MinAmount" or "MaxAmount"
        or "RolloutExpiresOn" or "IsRolloutExpired" or "Read" or "Resolve"
        ? candidate + "Setting"
        : candidate;

    /// <summary>Inspects a hand-written accessor file to determine whether it suppresses generation.</summary>
    /// <param name="handFile">The path to the hand-written accessor file.</param>
    /// <param name="className">The expected accessor class name.</param>
    /// <returns>True when a hand-written accessor class overrides generation.</returns>
    private static bool HandWrittenAccessorOverrides(string handFile, string className)
    {
        if (SyncPlan.IsDeletedPath(handFile) || !File.Exists(handFile))
        {
            return false;
        }

        string text;

        try
        {
            text = File.ReadAllText(handFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        var root = CSharpSyntaxTree.ParseText(text).GetRoot();

        foreach (var type in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            if (type.Parent is TypeDeclarationSyntax
                || !string.Equals(type.Identifier.ValueText, className, StringComparison.Ordinal))
            {
                continue;
            }

            return !type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword));
        }

        return false;
    }

    /// <summary>The consumer-relative form of one absolute path.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="path">The absolute path to relativize.</param>
    /// <returns>The path relative to the consumer root with forward slashes.</returns>
    private static string Relative(ProjectModel model, string path) =>
        Path.GetRelativePath(model.Config.Root, path).Replace('\\', '/');

    /// <summary>Reads an optional string property or returns null.</summary>
    /// <param name="node">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Reads an optional decimal property or returns null.</summary>
    /// <param name="node">The JSON object.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The decimal value, or null.</returns>
    private static decimal? NumberOf(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object
        && node.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDecimal(out var parsed)
            ? parsed
            : null;

    /// <summary>Matches bracketed numeric range bounds such as <c>[1, 10)</c>.</summary>
    [GeneratedRegex(@"^(\[|\()\s*(-?[0-9]+(?:\.[0-9]+)?)\s*,\s*(-?[0-9]+(?:\.[0-9]+)?)\s*(\]|\))$")]
    private static partial Regex BracketNumericRangeRegex();

    /// <summary>Matches two-sided numeric range bounds such as <c>1-10</c> or <c>1..10</c>.</summary>
    [GeneratedRegex(@"^(-?[0-9]+(?:\.[0-9]+)?)\s*(?:-|to|\.\.)\s*(-?[0-9]+(?:\.[0-9]+)?)(?:\s+[a-zA-Z]+)?$")]
    private static partial Regex TwoSideNumericRangeRegex();

    /// <summary>Matches single-sided numeric bounds such as <c>&gt;= 1</c> or <c>&lt; 100</c>.</summary>
    [GeneratedRegex(@"^(>=|<=|>|<)\s*(-?[0-9]+(?:\.[0-9]+)?)(?:\s+[a-zA-Z]+)?$")]
    private static partial Regex OneSideNumericRangeRegex();

    /// <summary>Matches two-sided ISO 8601 duration bounds such as <c>PT1M-PT24H</c>.</summary>
    [GeneratedRegex(@"^(P[0-9A-Za-z.]+)\s*(?:-|to|\.\.)\s*(P[0-9A-Za-z.]+)$")]
    private static partial Regex TwoSideDurationRangeRegex();

    /// <summary>Matches single-sided ISO 8601 duration bounds such as <c>&gt;= PT1M</c>.</summary>
    [GeneratedRegex(@"^(>=|<=|>|<)\s*(P[0-9A-Za-z.]+)$")]
    private static partial Regex OneSideDurationRangeRegex();
}

/// <summary>The typed settings accessors part of the sync plan.</summary>
#pragma warning disable SA1402 // The partial sync plan hook lives beside its renderer in this file by the wave contract.
static partial class SyncPlan
{
    /// <summary>Collects generated typed settings accessor files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="errors">The target error list.</param>
    static partial void CollectSettingsAccessors(ProjectModel model, SyncTarget target, List<SyncedFile> files, List<string> errors) =>
        SettingsAccessorsRenderer.Collect(model, target, files, errors);
}
#pragma warning restore SA1402
