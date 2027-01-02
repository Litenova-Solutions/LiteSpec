using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using LiteSpec.Analyzers.LayerMap;
using LiteSpec.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace LiteSpec.Analyzers.Rules.Layers.Architecture;

/// <summary>
///     LS2019: a use case folder names no type of another use case folder, the message and result of another use case
///     included, except the command or query message a handler in Application Reactions or Application Jobs names to send
///     with the input rows it carries, and except the command a reaction or job sends from a catch for the use case it
///     runs on refusal. A shared endpoint support file directly in a WebApi aggregate folder belongs to no use case
///     folder, and its presence beside a use case folder does not shorten that folder to the aggregate folder. A
///     Contracts use case folder is the folder above its <c>Inputs/</c> or <c>Outputs/</c> folder; a Contracts or
///     Domain file outside such a folder belongs to its aggregate, not to a use case named for the aggregate folder.
///     Module-wide folders directly below Application and WebApi, such as Refusals, Security, Startup, Telemetry,
///     Notifications and Settings, hold no use case, so a type declared in one is no other use case.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseIsolationAnalyzer : LayerAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.LS2019);

    /// <summary>Returns true when this analyzer applies to the layer; otherwise false.</summary>
    /// <param name="layer">The architecture layer the file belongs to.</param>
    /// <returns>True when this analyzer applies to the layer; otherwise false.</returns>
    private protected override bool AppliesTo(ArchitectureLayer layer) => layer != ArchitectureLayer.None && layer != ArchitectureLayer.Test;

    /// <summary>
    ///     Registers the analysis actions for the use case isolation analyzer rule with the compilation
    ///     context.
    /// </summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    private protected override void Register(CompilationStartAnalysisContext context)
    {
        var scope = FileScope.For(context.Compilation, context.Options, AppliesTo);
        var map = CodeMap.For(context.Compilation, context.Options);
        var keyCache = new ConcurrentDictionary<string, string?>(StringComparer.Ordinal);
        context.RegisterSyntaxNodeAction(c => AnalyzeName(c, scope, map, keyCache), SyntaxKind.IdentifierName, SyntaxKind.GenericName);
    }

    /// <summary>Analyzes the name.</summary>
    /// <param name="context">The analysis context supplied by the analyzer host for the current element or compilation.</param>
    /// <param name="scope">Whether the rule applies to each file.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="keyCache">Per-compilation cache of use case keys by file path.</param>
    private static void AnalyzeName(SyntaxNodeAnalysisContext context, FileScope scope, CodeMap map, ConcurrentDictionary<string, string?> keyCache)
    {
        var node = (SimpleNameSyntax)context.Node;
        if (!scope.AppliesTo(node.SyntaxTree))
        {
            return;
        }

        if (IsProcessOrchestration(node))
        {
            return;
        }

        var filePath = node.SyntaxTree.FilePath;
        if (string.IsNullOrEmpty(filePath)
            || keyCache.GetOrAdd(filePath, path => UseCaseKeyOf(path, map)) is not string useCase)
        {
            return;
        }

        if (!References.TryResolve(context, node, type => OtherUseCaseOf(type, useCase, map, context.Compilation, keyCache) is not null, out var name, out var type)
            || type is null
            || OtherUseCaseOf(type, useCase, map, context.Compilation, keyCache) is not string other)
        {
            return;
        }

        if (IsTriggerMessageSend(node, type, context.Compilation))
        {
            return;
        }

        if (IsRefusalRun(node, type, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            Descriptors.LS2019, node.Identifier.GetLocation(), name, CodeMap.FolderName(other)));
    }

    /// <summary>
    ///     Returns true when a handler in Application Reactions or Application Jobs names the command or query
    ///     message of another use case to send through its mediator, or a row in that use case's <c>Inputs/</c> folder
    ///     the message carries: the message and its inputs are the contract the trigger runs, while the handler,
    ///     validator and outputs of that use case stay private to it.
    /// </summary>
    /// <param name="node">The name under inspection.</param>
    /// <param name="type">The type the name resolves to.</param>
    /// <param name="compilation">The compilation whose source files declare the type.</param>
    /// <returns>True when a trigger file names another use case message or message input to send; otherwise false.</returns>
    private static bool IsTriggerMessageSend(SimpleNameSyntax node, INamedTypeSymbol type, Compilation compilation)
    {
        var path = node.SyntaxTree.FilePath.Replace('\\', '/');
        var isWebhook = path.Contains("/WebApi/Webhooks/", StringComparison.Ordinal);
        if (!isWebhook
            && !path.Contains("/Application/Reactions/", StringComparison.Ordinal)
            && !path.Contains("/Application/Jobs/", StringComparison.Ordinal))
        {
            return false;
        }

        if (type.Name.EndsWith("Command", StringComparison.Ordinal)
            || type.Name.EndsWith("Query", StringComparison.Ordinal)
            || type.Name.EndsWith("Operation", StringComparison.Ordinal)
            || IsMessageInput(type, compilation))
        {
            return true;
        }

        return isWebhook
            && (type.Name.EndsWith("CommandResult", StringComparison.Ordinal)
                || type.Name.EndsWith("QueryResult", StringComparison.Ordinal)
                || type.Name.EndsWith("OperationResult", StringComparison.Ordinal));
    }

    /// <summary>Returns true when the type is declared in the <c>Inputs/</c> folder of a use case: a row its message carries.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="compilation">The compilation whose source files declare the type.</param>
    /// <returns>True when the type is a message input row; otherwise false.</returns>
    private static bool IsMessageInput(INamedTypeSymbol type, Compilation compilation)
    {
        return CodeMap.SourceFileOf(type, compilation) is string file
            && file.Replace('\\', '/').Contains("/Inputs/", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Returns true when a reaction or job names the command message of another use case inside a catch: the run of
    ///     the use case its record names in onRefusal, which follows only a refused run that committed nothing.
    /// </summary>
    /// <param name="node">The name under inspection.</param>
    /// <param name="type">The type the name resolves to.</param>
    /// <param name="model">The semantic model of the file.</param>
    /// <param name="cancellationToken">The analysis cancellation token.</param>
    /// <returns>True when the name is the refusal run of a trigger; otherwise false.</returns>
    private static bool IsRefusalRun(SimpleNameSyntax node, INamedTypeSymbol type, SemanticModel model, System.Threading.CancellationToken cancellationToken)
    {
        if (!type.Name.EndsWith("Command", StringComparison.Ordinal))
        {
            return false;
        }

        var inCatch = false;
        TypeDeclarationSyntax? declaration = null;

        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is CatchClauseSyntax)
            {
                inCatch = true;
            }
            else if (ancestor is TypeDeclarationSyntax found)
            {
                declaration = found;
                break;
            }
        }

        return inCatch
            && declaration is not null
            && model.GetDeclaredSymbol(declaration, cancellationToken) is INamedTypeSymbol owner
            && TriggerTypes.IsReactionOrJob(owner);
    }

    /// <summary>Returns the other use case key declaring the type, or null when it declares none.</summary>
    /// <param name="type">The type under inspection.</param>
    /// <param name="useCase">The use case key holding the file under inspection.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <param name="compilation">The compilation whose types and references the check reads.</param>
    /// <param name="keyCache">Per-compilation cache of use case keys by file path.</param>
    /// <returns>The other use case key, or null when the type is declared in no other use case.</returns>
    private static string? OtherUseCaseOf(INamedTypeSymbol type, string useCase, CodeMap map, Compilation compilation, ConcurrentDictionary<string, string?> keyCache)
    {
        if (CodeMap.SourceFileOf(type, compilation) is not string file)
        {
            return null;
        }

        if (keyCache.GetOrAdd(file, path => UseCaseKeyOf(path, map)) is string other && !other.Equals(useCase, StringComparison.Ordinal))
        {
            return other;
        }

        return null;
    }

    /// <summary>
    ///     Returns the use case key holding the file, or null when the file sits in no use case folder. A WebApi
    ///     file takes its key from the two folders below WebApi, the aggregate folder and the use case folder under
    ///     it, as in WebApi/{Aggregates}/{UseCase}/ and WebApi/Module/{UseCase}/. A shared endpoint transport or
    ///     filter support file directly in a WebApi aggregate folder holds no use case folder, so it belongs to no
    ///     use case; keying it, or a sibling endpoint folder beside it, by the first folder that holds files would
    ///     stop at the aggregate folder and report every type of its own use case to that endpoint. A Contracts file
    ///     takes its key from the folder above its Inputs or Outputs folder, in a sibling Contracts project as in
    ///     {Module}.Contracts/{Aggregates}/{UseCase}/Inputs/ and in a module Contracts folder as in
    ///     Contracts/{Aggregates}/{UseCase}/Inputs/, so a Contracts use case shares its key with the WebApi and
    ///     Application folders of the same use case. A Contracts file outside an Inputs or Outputs folder, such as
    ///     an aggregate identifier directly in {Aggregates}/ or in {Aggregates}/Identifiers/, holds no use case
    ///     folder, and neither does a Domain aggregate file; keying either by its aggregate folder would name that
    ///     folder as a use case. An Application file takes its key from its aggregate and use case folders, so a
    ///     file beside the use case folder in the aggregate folder does not shorten its key to the aggregate either.
    ///     Module-wide folders directly below Application and WebApi, such as Refusals, Security, Startup and
    ///     Telemetry, hold no use case folder, so a file in one belongs to no use case; the shared map fallback
    ///     cannot name such a folder as a use case either.
    /// </summary>
    /// <param name="filePath">The file path as the host reports it, or null when the document has none.</param>
    /// <param name="map">The architectural home of every source file.</param>
    /// <returns>The use case key, or null when the file sits outside every use case folder.</returns>
    private static string? UseCaseKeyOf(string? filePath, CodeMap map)
    {
        if (string.IsNullOrEmpty(filePath))
        {
            return null;
        }

        if (map.ModuleOf(filePath) is not string module)
        {
            return null;
        }

        var unified = filePath!.Replace('\\', '/');
        var slash = unified.LastIndexOf('/');
        var folder = slash < 0 ? string.Empty : unified.Substring(0, slash);
        var segments = folder.Split('/');
        var siblingContracts = false;
        for (var index = 0; index < segments.Length; index++)
        {
            if (IsContractsProjectSegment(segments[index]))
            {
                segments[index] = segments[index].Substring(0, segments[index].Length - ".Contracts".Length);
                siblingContracts = true;
            }
        }

        var normalized = string.Join("/", segments);
        if (!normalized.StartsWith(module + "/", StringComparison.Ordinal))
        {
            return IsInModuleWideFolder(segments) ? null : map.UseCaseOf(filePath);
        }

        var rest = normalized.Substring(module.Length + 1).Split('/');
        if (siblingContracts)
        {
            if (rest.Length >= 3 && IsContractsGroupFolder(rest[2]))
            {
                return module + "/" + rest[0] + "/" + rest[1];
            }

            return rest.Length == 2 && !IsContractsAggregateSupportFolder(rest[1])
                ? module + "/" + rest[0] + "/" + rest[1]
                : null;
        }

        if (rest[0].Equals("Contracts", StringComparison.Ordinal))
        {
            if (rest.Length >= 4 && IsContractsGroupFolder(rest[3]))
            {
                return module + "/" + rest[1] + "/" + rest[2];
            }

            return rest.Length == 3 && !IsContractsAggregateSupportFolder(rest[2])
                ? module + "/" + rest[1] + "/" + rest[2]
                : null;
        }

        if (rest[0].Equals("WebApi", StringComparison.Ordinal) || rest[0].Equals("ModuleApi", StringComparison.Ordinal))
        {
            if ((rest.Length >= 2 && IsSharedApplicationFolder(rest[1]))
                || (rest.Length >= 3 && rest[2].Equals("Refusals", StringComparison.Ordinal)))
            {
                return null;
            }

            return rest.Length >= 3 ? module + "/" + rest[1] + "/" + rest[2] : null;
        }

        if (rest[0].Equals("Application", StringComparison.Ordinal))
        {
            if (rest.Length >= 2 && rest[1].Equals("UseCases", StringComparison.Ordinal))
            {
                if ((rest.Length >= 3 && IsSharedApplicationFolder(rest[2]))
                    || (rest.Length >= 4 && rest[3].Equals("Refusals", StringComparison.Ordinal)))
                {
                    return null;
                }

                return rest.Length >= 4
                    && !IsSharedApplicationFolder(rest[2])
                    && !IsApplicationGroupFolder(rest[3])
                        ? module + "/" + rest[2] + "/" + rest[3]
                        : (IsInModuleWideFolder(segments) ? null : map.UseCaseOf(filePath));
            }

            if ((rest.Length >= 2 && IsSharedApplicationFolder(rest[1]))
                || (rest.Length >= 3 && rest[2].Equals("Refusals", StringComparison.Ordinal)))
            {
                return null;
            }

            return rest.Length >= 3
                && !IsSharedApplicationFolder(rest[1])
                && !IsApplicationGroupFolder(rest[2])
                    ? module + "/" + rest[1] + "/" + rest[2]
                    : (IsInModuleWideFolder(segments) ? null : map.UseCaseOf(filePath));
        }

        return IsInModuleWideFolder(segments) ? null : map.UseCaseOf(filePath);
    }

    /// <summary>Returns true when the folder names a sibling Contracts project: it ends with .Contracts on a dotted owner name; otherwise false.</summary>
    /// <param name="segment">The folder segment under inspection.</param>
    /// <returns>True when the segment names a sibling Contracts project; otherwise false.</returns>
    private static bool IsContractsProjectSegment(string segment)
    {
        const string suffix = ".Contracts";

        return segment.Length > suffix.Length
            && segment.EndsWith(suffix, StringComparison.Ordinal)
            && segment.Substring(0, segment.Length - suffix.Length).Contains(".");
    }

    /// <summary>Returns true when the folder groups the message parts of a Contracts use case folder; otherwise false.</summary>
    /// <param name="segment">The folder segment under inspection.</param>
    /// <returns>True when the segment is Inputs or Outputs; otherwise false.</returns>
    private static bool IsContractsGroupFolder(string segment) =>
        segment.Equals("Inputs", StringComparison.Ordinal)
        || segment.Equals("Outputs", StringComparison.Ordinal);

    /// <summary>Returns true when a folder directly under a Contracts aggregate holds aggregate-wide data rather than a use case; otherwise false.</summary>
    /// <param name="segment">The folder segment under inspection.</param>
    /// <returns>True for Events, Identifiers, States, or On{Fact} folders; otherwise false.</returns>
    private static bool IsContractsAggregateSupportFolder(string segment) =>
        segment.Equals("Events", StringComparison.Ordinal)
        || segment.Equals("Identifiers", StringComparison.Ordinal)
        || segment.Equals("States", StringComparison.Ordinal)
        || (segment.Length > 2 && segment.StartsWith("On", StringComparison.Ordinal) && char.IsUpper(segment[2]));

    /// <summary>Returns true when the folder groups the message parts of an Application use case folder; otherwise false.</summary>
    /// <param name="segment">The folder segment under inspection.</param>
    /// <returns>True when the segment is Inputs, Outputs or Definitions; otherwise false.</returns>
    private static bool IsApplicationGroupFolder(string segment) =>
        IsContractsGroupFolder(segment)
        || segment.Equals("Definitions", StringComparison.Ordinal);

    /// <summary>Returns true when the folder is shared by every use case of the module and holds no use case of its own, directly below Application or WebApi; otherwise false.</summary>
    /// <param name="segment">The folder segment under inspection.</param>
    /// <returns>True when the segment names a shared module-wide folder; otherwise false.</returns>
    private static bool IsSharedApplicationFolder(string segment) =>
        segment is "Contexts" or "Notifications" or "ExternalSystems" or "ReadModels" or "Settings" or "Refusals" or "Security" or "Startup" or "Telemetry";

    /// <summary>Returns true when the folder path sits in a module-wide folder that holds no use case: a shared folder directly below Application or WebApi, a shared folder below Application/UseCases, or a Refusals folder below a WebApi or Application aggregate folder; otherwise false.</summary>
    /// <param name="segments">The folder segments of the file path under inspection.</param>
    /// <returns>True when a module-wide folder holds the file; otherwise false.</returns>
    private static bool IsInModuleWideFolder(string[] segments)
    {
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if ((segments[index].Equals("Application", StringComparison.Ordinal)
                    || segments[index].Equals("WebApi", StringComparison.Ordinal))
                && IsSharedApplicationFolder(segments[index + 1]))
            {
                return true;
            }

            if (index > 0
                && segments[index].Equals("UseCases", StringComparison.Ordinal)
                && segments[index - 1].Equals("Application", StringComparison.Ordinal)
                && IsSharedApplicationFolder(segments[index + 1]))
            {
                return true;
            }

            if (index + 2 < segments.Length
                && (segments[index].Equals("Application", StringComparison.Ordinal)
                    || segments[index].Equals("WebApi", StringComparison.Ordinal))
                && segments[index + 2].Equals("Refusals", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns true when the name sits in a process orchestration: a file under Application Processes, or a type named *ProcessOrchestrator coordinating declared process steps across use cases; otherwise false.</summary>
    /// <param name="node">The name under inspection.</param>
    /// <returns>True when the name belongs to a process orchestrator; otherwise false.</returns>
    private static bool IsProcessOrchestration(SimpleNameSyntax node)
    {
        var seenApplication = false;
        foreach (var segment in node.SyntaxTree.FilePath.Split('/', '\\'))
        {
            if (segment.Equals("Application", StringComparison.Ordinal))
            {
                seenApplication = true;
            }
            else if (seenApplication && segment.Equals("Processes", StringComparison.Ordinal))
            {
                return true;
            }
        }

        foreach (var ancestor in node.Ancestors())
        {
            if (ancestor is TypeDeclarationSyntax declaration
                && declaration.Identifier.ValueText.EndsWith("ProcessOrchestrator", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

}
