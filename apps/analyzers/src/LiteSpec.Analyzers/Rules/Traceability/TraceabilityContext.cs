using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Analyzers.Records;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;

namespace LiteSpec.Analyzers.Rules.Traceability;

/// <summary>
///     What every traceability rule needs for one compilation: the assembly name
///     that places its files, the record layers the project claims, the consumer's
///     records, the cross-file kind names, the event id of every event type marked
///     in source, and the live waivers built once so reporting a diagnostic
///     never rescans every record.
/// </summary>
/// <follows>litespec/core/system#point-code-and-tests-up-to-records</follows>
/// <follows>litespec/core/scope#claim-the-record-layers-the-project-uses</follows>
internal sealed class TraceabilityContext
{
    /// <summary>Holds the cache built for each compilation, keyed weakly so compilations stay collectable.</summary>
    private static readonly ConditionalWeakTable<Compilation, TraceabilityContext> Cache = new();

    /// <summary>The longest span, in days, a gap waiver may run from its start to its <c>expiresOn</c> date.</summary>
    private const int MaximumGapDays = 30;

    /// <summary>
    ///     The placement, naming, and analyzer finding codes no lasting waiver
    ///     holds, exactly as <see cref="Suppression" /> holds them: a perpetual
    ///     waiver never sets these aside, so a project closes the finding or
    ///     carries a dated gap waiver instead.
    /// </summary>
    private static readonly HashSet<string> LastingBanCodes = new(StringComparer.Ordinal)
    {
        "record-placement-invalid",
        "code-placement-drift",
        "shared-type-placement-wide",
        "on-failure-placement-invalid",
        "external-system-placement-wide",
        "folder-ungrouped",
        "mark-folder-drift",
        "identifier-invalid",
        "identifier-title-invalid",
        "rule-name-invalid",
        "job-name-invalid",
        "integration-event-name-invalid",
        "template-key-invalid",
        "read-model-key-invalid",
        "use-case-verb-invalid",
        "use-case-verb-unknown",
        "permission-verb-unknown",
        "analyzer-lowering-unrecorded",
    };

    /// <summary>Holds the live waivers built once for this compilation, each already passing the whole waiver discipline.</summary>
    private readonly List<LiveWaiver> live;

    /// <summary>Initializes a new instance of the <see cref="TraceabilityContext"/> class.Creates the context for one compilation.</summary>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="records">The consumer's records.</param>
    /// <param name="kinds">The cross-file kind names.</param>
    /// <param name="eventIds">The event id by simple event type name.</param>
    /// <param name="project">The assembly name, for project checks.</param>
    /// <param name="declaredLayer">The declared LiteSpecLayer build property, or null when the build sets none.</param>
    public TraceabilityContext(
        LayerClaims claims, CompilationRecords records, KindContext kinds, IReadOnlyDictionary<string, string> eventIds, string project, string? declaredLayer = null)
    {
        Claims = claims;
        Records = records;
        Kinds = kinds;
        EventIds = eventIds;
        Project = project;
        DeclaredLayer = declaredLayer;

        var today = DateTime.UtcNow.Date;

        // A waiver holds a finding only when it passes the whole discipline, exactly as
        // Suppression.Partition decides it for the CLI: one concrete known code that is
        // not a load code, and a live span for its kind.
        live = records.Index.Records
            .Where(record => record.Type == "waiver")
            .Select(waiver => new LiveWaiver(waiver))
            .Where(waiver => waiver.Code is not null && waiver.IsLive(today))
            .ToList();
    }

    /// <summary>Gets the record layers the project claims.</summary>
    public LayerClaims Claims { get; }

    /// <summary>Gets the consumer's records.</summary>
    public CompilationRecords Records { get; }

    /// <summary>Gets the cross-file kind names.</summary>
    public KindContext Kinds { get; }

    /// <summary>Gets the event id by simple event type name.</summary>
    public IReadOnlyDictionary<string, string> EventIds { get; }

    /// <summary>Gets the assembly name, for project checks.</summary>
    public string Project { get; }

    /// <summary>Gets the declared LiteSpecLayer build property, or null when the build sets none.</summary>
    public string? DeclaredLayer { get; }

    /// <summary>Returns the layer of the file declaring the symbol, classified exactly as the layer rules classify it.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The layer.</returns>
    public ArchitectureLayer LayerOf(ISymbol symbol)
    {
        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            return CodeMap.Classify(reference.SyntaxTree?.FilePath, Project, DeclaredLayer, Claims);
        }

        return ArchitectureLayer.None;
    }

    /// <summary>The project name the kind reader checks the symbol against: the short name of the symbol's file layer.</summary>
    /// <param name="symbol">The symbol declared by the element under inspection.</param>
    /// <returns>The project name.</returns>
    public string ProjectOf(ISymbol symbol)
    {
        switch (LayerOf(symbol))
        {
            case ArchitectureLayer.Domain: return "Domain";
            case ArchitectureLayer.Application: return "Application";
            case ArchitectureLayer.Ports: return "Ports";
            case ArchitectureLayer.Infrastructure: return "Infrastructure";
            case ArchitectureLayer.WebApi: return "WebApi";
            case ArchitectureLayer.Worker: return "Worker";
            case ArchitectureLayer.Mcp: return "Mcp";
            case ArchitectureLayer.ReadModels: return "ReadModels";
            case ArchitectureLayer.Test: return "Test";
            default: return Project;
        }
    }

    /// <summary>
    ///     Whether a live waiver covers the finding, as
    ///     <see cref="Suppression.Partition" /> decides for the CLI but from the
    ///     sets built once in the constructor. A waiver holds the one concrete
    ///     finding code its single <c>waives</c> item names, on an explicit
    ///     subject record or an exact file path, inside its live span. A
    ///     waiver finding is never held.
    /// </summary>
    /// <param name="finding">The finding to test.</param>
    /// <returns>True when the finding is known and stays silent.</returns>
    public bool IsKnown(Finding finding)
    {
        if (finding.Code is "waiver-expired" or "waiver-invalid")
        {
            return false;
        }

        var subjects = new List<string>();

        if (finding.Subject is not null)
        {
            subjects.Add(finding.Subject);

            if ((finding.Subject.StartsWith("scenario/", StringComparison.Ordinal) || finding.Subject.StartsWith("result/", StringComparison.Ordinal))
                && Identifiers.TrySplit(finding.Subject, out _, out var home, out _)
                && home is not null
                && Records.UseCaseOfHome(home) is string holder)
            {
                subjects.Add(holder);
            }
        }

        var relative = RootRelative(Records.Root, finding.Path);

        foreach (var waiver in live)
        {
            if (!string.Equals(waiver.Code, finding.Code, StringComparison.Ordinal))
            {
                continue;
            }

            if (subjects.Any(subject => waiver.Subjects.Contains(subject))
                || waiver.Paths.Contains(relative))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Builds the context for one compilation: walks every source type once
    ///     for the aggregate roots, domain exceptions, marked ports and event ids.
    /// </summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="records">The consumer's records.</param>
    /// <returns>The context.</returns>
    public static TraceabilityContext Create(Compilation compilation, CompilationRecords records) =>
        Create(compilation, LayerClaims.All, records);

    /// <summary>Builds the context for one compilation under the layers it claims.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="records">The consumer's records.</param>
    /// <param name="declaredLayer">The declared LiteSpecLayer build property, or null when the build sets none.</param>
    /// <returns>The context.</returns>
    public static TraceabilityContext Create(Compilation compilation, LayerClaims claims, CompilationRecords records, string? declaredLayer = null)
    {
        var roots = new HashSet<string>(StringComparer.Ordinal);
        var exceptions = new HashSet<string>(StringComparer.Ordinal);
        var ports = new HashSet<string>(StringComparer.Ordinal);
        var events = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var type in SourceTypes(compilation))
        {
            if (DerivesFrom(type, "AggregateRoot"))
            {
                roots.Add(type.Name);
            }

            if (DerivesFrom(type, "DomainException"))
            {
                exceptions.Add(type.Name);
            }

            foreach (var contract in type.AllInterfaces)
            {
                if (IsExternalSystemPort(contract))
                {
                    ports.Add(contract.Name);
                }
            }

            if (IsEventType(type) && !events.ContainsKey(type.Name) && EventIdOf(type) is string id)
            {
                events.Add(type.Name, id);
            }
        }

        return new TraceabilityContext(
            claims, records, new KindContext(roots, exceptions, ports), events, compilation.AssemblyName ?? string.Empty, declaredLayer);
    }

    /// <summary>Reads the cached context for the compilation, when one was built.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="context">The cached context, or null.</param>
    /// <returns>True when the compilation already has a context.</returns>
    public static bool TryGet(Compilation compilation, out TraceabilityContext? context) =>
        Cache.TryGetValue(compilation, out context);

    /// <summary>
    ///     Reads the cached context for the compilation or builds and caches it:
    ///     every traceability analyzer reuses the one walk over the source types.
    /// </summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="records">The consumer's records.</param>
    /// <returns>The compilation's context.</returns>
    public static TraceabilityContext GetOrCreate(Compilation compilation, CompilationRecords records) =>
        GetOrCreate(compilation, LayerClaims.All, records);

    /// <summary>Reads the cached context for the compilation or builds and caches it under the layers it claims.</summary>
    /// <param name="compilation">The compilation.</param>
    /// <param name="claims">The record layers the project claims.</param>
    /// <param name="records">The consumer's records.</param>
    /// <param name="declaredLayer">The declared LiteSpecLayer build property, or null when the build sets none.</param>
    /// <returns>The compilation's context.</returns>
    public static TraceabilityContext GetOrCreate(Compilation compilation, LayerClaims claims, CompilationRecords records, string? declaredLayer = null)
    {
        if (Cache.TryGetValue(compilation, out var cached)
            && cached.Claims == claims
            && cached.DeclaredLayer == declaredLayer
            && ReferenceEquals(cached.Records, records))
        {
            return cached;
        }

        var created = Create(compilation, claims, records, declaredLayer);
        var result = Cache.GetValue(compilation, _ => created);

        if (result.Claims == claims && result.DeclaredLayer == declaredLayer && ReferenceEquals(result.Records, records))
        {
            return result;
        }

        return created;
    }

    /// <summary>Returns the types.</summary>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <returns>The types, in the order this method builds them, or an empty collection when none apply.</returns>
    private static IEnumerable<INamedTypeSymbol> SourceTypes(Compilation compilation)
    {
        var stack = new Stack<INamespaceOrTypeSymbol>();
        stack.Push(compilation.Assembly.GlobalNamespace);

        while (stack.Count > 0)
        {
            var current = stack.Pop();

            foreach (var member in current.GetMembers())
            {
                if (member is INamespaceSymbol space)
                {
                    stack.Push(space);
                }
                else if (member is INamedTypeSymbol type && IsSource(type))
                {
                    yield return type;
                    stack.Push(type);
                }
            }
        }
    }

    /// <summary>Returns true when the type is source; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is source; otherwise false.</returns>
    private static bool IsSource(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.SyntaxTree.GetRoot().Language == LanguageNames.CSharp)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the derives-from condition holds; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="baseName">The base type name to compare against.</param>
    /// <returns>True when the derives-from condition holds; otherwise false.</returns>
    private static bool DerivesFrom(INamedTypeSymbol type, string baseName)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.Name == baseName)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the type is event type; otherwise false.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>True when the type is event type; otherwise false.</returns>
    private static bool IsEventType(INamedTypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Interface)
        {
            return false;
        }

        foreach (var contract in type.AllInterfaces)
        {
            if (contract.Name == "IDomainEvent")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the interface carries an external-system mark, in source or in metadata.</summary>
    /// <param name="contract">The interface contract under inspection.</param>
    /// <returns>True when the contract is external system port; otherwise false.</returns>
    private static bool IsExternalSystemPort(INamedTypeSymbol contract)
    {
        foreach (var attribute in contract.GetAttributes())
        {
            if (MarkAttributeValue(attribute) is string value
                && value.StartsWith("external-system/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var reference in contract.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is Microsoft.CodeAnalysis.CSharp.Syntax.MemberDeclarationSyntax member)
            {
                foreach (var mark in MarkReader.Read(member))
                {
                    if (mark.RecordId.StartsWith("external-system/", System.StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Returns the attribute value.</summary>
    /// <param name="attribute">The attribute type under inspection.</param>
    /// <returns>The attribute value as text, or null when none applies.</returns>
    private static string? MarkAttributeValue(AttributeData attribute)
    {
        if (!MarkVerbNames.TryParseAttributeName(attribute.AttributeClass?.Name, out _))
        {
            return null;
        }

        if (attribute.ConstructorArguments.Length > 0
            && attribute.ConstructorArguments[0].Value is string positional)
        {
            return positional.Trim();
        }

        return null;
    }

    /// <summary>The first event mark on the type, or null when it carries none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <returns>The id of as text, or null when none applies.</returns>
    private static string? EventIdOf(INamedTypeSymbol type)
    {
        foreach (var reference in type.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is Microsoft.CodeAnalysis.CSharp.Syntax.MemberDeclarationSyntax member)
            {
                foreach (var mark in MarkReader.Read(member))
                {
                    if (mark.RecordId.StartsWith("domain-event/", StringComparison.Ordinal))
                    {
                        return mark.RecordId;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>A finding's file as a forward-slash path from the project root.</summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="path">The file path as the host reports it.</param>
    /// <returns>The relative as text.</returns>
    private static string RootRelative(string root, string path)
    {
        var relative = Path.IsPathRooted(path) ? RelativeTo(root, path) : path;

        return relative.Replace('\\', '/');
    }

    /// <summary>
    ///     The path from one folder to another, with forward slashes: dot when both name
    ///     the same folder, the path itself when they share no root.
    /// </summary>
    /// <param name="root">The syntax root of the tree being searched.</param>
    /// <param name="path">The file path as the host reports it.</param>
    /// <returns>The to as text.</returns>
    private static string RelativeTo(string root, string path)
    {
        var comparison = Path.DirectorySeparatorChar == '\\'
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var from = root.Replace('\\', '/').TrimEnd('/');
        var to = path.Replace('\\', '/');

        if (!string.Equals(RootName(from), RootName(to), comparison))
        {
            return path;
        }

        var fromSegments = from.Split(['/'], StringSplitOptions.RemoveEmptyEntries);
        var toSegments = to.Split(['/'], StringSplitOptions.RemoveEmptyEntries);
        var common = 0;

        while (common < fromSegments.Length
            && common < toSegments.Length
            && string.Equals(fromSegments[common], toSegments[common], comparison))
        {
            common++;
        }

        var parts = new List<string>();

        for (var index = common; index < fromSegments.Length; index++)
        {
            parts.Add("..");
        }

        for (var index = common; index < toSegments.Length; index++)
        {
            parts.Add(toSegments[index]);
        }

        return parts.Count == 0 ? "." : string.Join("/", parts);
    }

    /// <summary>The root two paths must share: a drive, a UNC share, or the filesystem root.</summary>
    /// <param name="value">The value to convert or test.</param>
    /// <returns>The name as text.</returns>
    private static string RootName(string value)
    {
        if (value.StartsWith("//", StringComparison.Ordinal))
        {
            var segments = value.Split(['/'], StringSplitOptions.RemoveEmptyEntries);

            return segments.Length >= 2
                ? "//" + segments[0] + "/" + segments[1]
                : value;
        }

        if (value.Length >= 2 && value[1] == ':')
        {
            return value.Substring(0, 2);
        }

        return value.StartsWith("/", StringComparison.Ordinal) ? "/" : "";
    }

    /// <summary>Returns true when the iso-date condition holds; otherwise false.</summary>
    /// <param name="text">The source text the edit applies to.</param>
    /// <param name="date">The date the expiry is tested against.</param>
    /// <returns>True when the iso-date condition holds; otherwise false.</returns>
    private static bool IsoDate(string text, out DateTime date) =>
        DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>The one concrete finding code a waiver names, or null when its <c>waives</c> holds anything else, exactly as <see cref="Suppression" /> decides it.</summary>
    /// <param name="waiver">The waiver record.</param>
    /// <returns>The single known finding code the waiver names, or null when it names a provision, a page, several items, an unknown code, or a code the model needs in order to load.</returns>
    private static string? SingleCode(IRecordFields waiver)
    {
        var waives = waiver.Ids("waives");

        if (waives.Count != 1)
        {
            return null;
        }

        var item = waives[0].Trim();

        if (!FindingCodes.IsKnown(item) || FindingCodes.Load.Contains(item))
        {
            return null;
        }

        return item;
    }

    /// <summary>Whether the path names one exact file: it holds no glob character and does not end in a folder slash, exactly as <see cref="Suppression" /> decides it.</summary>
    /// <param name="path">The path text the waiver states.</param>
    /// <returns>The path with forward slashes and no leading slash, or null when the path is not one exact file.</returns>
    private static string? ExactPath(string path)
    {
        var exact = path.Trim().Replace('\\', '/').TrimStart('/');

        if (exact.Length == 0
            || exact.EndsWith("/", StringComparison.Ordinal)
            || exact.Contains('*')
            || exact.Contains('?'))
        {
            return null;
        }

        return exact;
    }

    /// <summary>A disciplined waiver, with the one code it holds, its subjects, its exact paths, and its kind dates.</summary>
    private sealed class LiveWaiver
    {
        /// <summary>Initializes a new instance of the <see cref="LiveWaiver"/> class.</summary>
        /// <param name="waiver">The waiver record.</param>
        public LiveWaiver(IRecordFields waiver)
        {
            Code = SingleCode(waiver);
            Subjects = new HashSet<string>(waiver.Ids("appliesTo"), StringComparer.Ordinal);
            Paths = new HashSet<string>(
                waiver.Ids("paths").Select(ExactPath).Where(path => path is not null).Select(path => path!),
                StringComparer.Ordinal);
            Kind = waiver.Field("kind");
            ExpiresOn = waiver.Field("expiresOn");
            Created = waiver.Field("created");
        }

        /// <summary>Gets the one finding code the waiver holds, or null when it holds no code.</summary>
        public string? Code { get; }

        /// <summary>Gets the subjects the waiver holds.</summary>
        public HashSet<string> Subjects { get; }

        /// <summary>Gets the exact file paths the waiver holds.</summary>
        public HashSet<string> Paths { get; }

        /// <summary>Gets the stated waiver kind, or null when the record states none.</summary>
        public string? Kind { get; }

        /// <summary>Gets the stated expiry date text, or null when the record states none.</summary>
        public string? ExpiresOn { get; }

        /// <summary>Gets the stated start date text, or null when the record states none.</summary>
        public string? Created { get; }

        /// <summary>
        ///     Whether the waiver holds findings on the day, exactly as
        ///     <see cref="Suppression" /> decides it. A gap waiver holds only
        ///     until its expiry date and only inside a span of at most thirty
        ///     days from its start, its <c>created</c> date when it states one
        ///     and today otherwise. A lasting waiver holds with no expiry date
        ///     except on a placement, naming, or analyzer code. A waiver with
        ///     no stated kind reads its expiry date alone, as the record shape
        ///     check reports the missing kind.
        /// </summary>
        /// <param name="today">Today's date.</param>
        /// <returns>True when the waiver holds findings today.</returns>
        public bool IsLive(DateTime today)
        {
            var expires = default(DateTime);
            var hasExpiry = ExpiresOn is not null && IsoDate(ExpiresOn, out expires);

            switch (Kind?.Trim())
            {
                case "gap":
                {
                    if (!hasExpiry || today > expires)
                    {
                        return false;
                    }

                    var anchor = Created is not null && IsoDate(Created, out var created) ? created : today;

                    if (Created is not null && IsoDate(Created, out var stated) && today < stated)
                    {
                        return false;
                    }

                    var span = (expires.Date - anchor.Date).Days;

                    return span >= 0 && span <= MaximumGapDays;
                }

                case "lasting":
                    return ExpiresOn is null && Code is not null && !LastingBanCodes.Contains(Code);

                default:
                    if (ExpiresOn is null)
                    {
                        return Code is not null && !LastingBanCodes.Contains(Code);
                    }

                    return hasExpiry && today <= expires;
            }
        }
    }
}
