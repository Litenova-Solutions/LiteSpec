using System.Text.Json;
using System.Text.RegularExpressions;
using LiteSpec.Cli.Files;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;
using LiteSpec.Standards;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Model.Checks.Implementation;

/// <summary>
///     The strict enforcement checks: raw storage access outside sanctioned Persistence slots,
///     consumer-side duplicate cross-module reader ports, unreasoned custom handlers, undeclared
///     external HTTP clients and duplicate named clients, unauthorized hand-written suppressors of
///     generated types, missing generated reader registrations, and hand-written endpoint verb drift.
///     The scan reads the parsed backend syntax trees the model already holds, or the backend root
///     files when no tree was parsed, and skips generated files and test files throughout.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class StrictEnforcementChecks
{
    /// <summary>The closed justification values a <c>customHandler: true</c> use case may declare in <c>customHandlerReason</c>.</summary>
    private static readonly HashSet<string> CustomHandlerReasons = new(StringComparer.Ordinal)
    {
        "multi-aggregate-coordination", "external-side-effect", "streaming-export", "complex-projection",
        "binary-document", "framework-boundary", "security-crypto",
        "multi-aggregate-tx", "external-workflow", "bespoke-projection", "streaming-io",
        "cryptographic-flow", "bespoke-policy",
    };

    /// <summary>The invocation names that execute raw SQL outside the sanctioned Persistence slots.</summary>
    private static readonly HashSet<string> RawSqlMethods = new(StringComparer.Ordinal)
    {
        "FromSqlRaw", "FromSqlInterpolated", "ExecuteSqlRaw", "ExecuteSqlInterpolated",
    };

    /// <summary>The minimal-API mapping methods whose verb a hand-written endpoint declares.</summary>
    private static readonly HashSet<string> MapMethods = new(StringComparer.Ordinal)
    {
        "MapGet", "MapPost", "MapPut", "MapPatch", "MapDelete",
    };

    /// <summary>The folder segments that state a backend layer: an owner module folder stands before the first of these.</summary>
    private static readonly HashSet<string> LayerFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Application", "Domain", "Infrastructure", "Ports", "ReadModels", "WebApi",
    };

    /// <summary>Matches a generated-services registration call in module wiring text.</summary>
    private static readonly Regex GeneratedRegistrationRegex = new(
        @"AddGenerated|Add[A-Za-z0-9]+GeneratedServices",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Reports every strict enforcement finding the model holds.</summary>
    /// <param name="model">The loaded project model that holds every record, the configuration and the parsed backend trees.</param>
    /// <returns>Every finding the seven strict enforcement rules raise, in file order within each rule.</returns>
    public static IEnumerable<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        var files = BackendFiles(model);
        CheckStorageAccess(files, findings);
        CheckReaderDuplicates(model, files, findings);
        CheckCustomHandlerReasons(model, findings);
        CheckExternalClients(model, files, findings);
        CheckSyncSuppressions(model, files, findings);
        CheckReaderRegistrations(model, files, findings);
        CheckEndpointDrift(model, files, findings);
        return findings;
    }

    /// <summary>Reports every strict enforcement finding into the list the checker hands over.</summary>
    /// <param name="model">The loaded project model that holds every record, the configuration and the parsed backend trees.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    internal static void Run(ProjectModel model, List<Finding> findings) => findings.AddRange(Run(model));

    /// <summary>Reports raw storage table literals and raw SQL execution outside the sanctioned Persistence slots.</summary>
    /// <param name="files">The scanned backend files in path order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckStorageAccess(List<FileFacts> files, List<Finding> findings)
    {
        foreach (var fact in files)
        {
            if (fact.IsGenerated || fact.IsTest || IsSanctionedPersistence(fact.Segments))
            {
                continue;
            }

            foreach (var hit in fact.RawStorageHits)
            {
                findings.Add(new Finding(
                    "storage-access-foreign",
                    $"Production code references raw storage or executes raw SQL ('{hit.Token}') outside a sanctioned Persistence slot. Move the query behind a generated repository, read-model reader, or sanctioned Platform/Infrastructure Persistence adapter.",
                    fact.File,
                    hit.Line,
                    null));
            }
        }
    }

    /// <summary>Reports consumer-side reader ports that duplicate an owner module's generated Contracts reader.</summary>
    /// <param name="model">The loaded project model that holds the read-model records.</param>
    /// <param name="files">The scanned backend files in path order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReaderDuplicates(ProjectModel model, List<FileFacts> files, List<Finding> findings)
    {
        var owners = OwnerReadersOf(model);

        if (owners.Count == 0)
        {
            return;
        }

        foreach (var fact in files)
        {
            if (fact.IsGenerated || fact.IsTest || !fact.Segments.Contains("Ports", StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var consumerModule = ModulePascalOfFile(fact.Segments);

            if (consumerModule is null)
            {
                continue;
            }

            foreach (var type in fact.Types.Where(candidate => candidate.IsInterface))
            {
                if (owners.TryGetValue(type.Name, out var owner)
                    && !string.Equals(owner.ModulePascal, consumerModule, StringComparison.OrdinalIgnoreCase))
                {
                    findings.Add(new Finding(
                        "cross-module-reader-duplicate",
                        $"Consumer module port '{type.Name}' duplicates the owner reader interface for '{owner.RecordId}'. Delete the consumer-side reader and inject the owner module's Contracts reader.",
                        fact.File,
                        type.Line,
                        owner.RecordId));
                }
            }
        }
    }

    /// <summary>Reports each <c>customHandler: true</c> use case whose <c>customHandlerReason</c> is missing or outside the closed set.</summary>
    /// <param name="model">The loaded project model that holds the use-case records.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckCustomHandlerReasons(ProjectModel model, List<Finding> findings)
    {
        foreach (var record in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (!record.Flag(RecordFields.CustomHandler))
            {
                continue;
            }

            var reason = record.Field(RecordFields.CustomHandlerReason);

            if (reason is null || reason.Trim().Length == 0 || !CustomHandlerReasons.Contains(reason.Trim()))
            {
                var shown = string.IsNullOrWhiteSpace(reason) ? "<missing>" : reason.Trim();
                findings.Add(new Finding(
                    "custom-handler-unreasoned",
                    $"Use case '{record.Id}' sets customHandler: true with customHandlerReason '{shown}', which is missing or outside the closed justification set. Declare a closed customHandlerReason, or delete the hand-written handler and adopt the generated handler.",
                    record.File,
                    record.Line,
                    record.Id));
            }
        }
    }

    /// <summary>Reports HTTP client use in a module that declares no external system, and duplicate named HTTP client registrations across backend files.</summary>
    /// <param name="model">The loaded project model that holds the records and the configuration.</param>
    /// <param name="files">The scanned backend files in path order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckExternalClients(ProjectModel model, List<FileFacts> files, List<Finding> findings)
    {
        var declaredByModule = DeclaredSystemsOf(model);
        var modulesKnown = model.Config.ModulesRoots.Count > 0;

        foreach (var fact in files)
        {
            if (fact.IsGenerated || fact.IsTest)
            {
                continue;
            }

            if (modulesKnown && !InModuleScope(model, fact.File))
            {
                continue;
            }

            var module = ModulePascalOfFile(fact.Segments);
            var declared = module is not null
                && declaredByModule.TryGetValue(module, out var systems)
                    ? systems.Count
                    : 0;

            if (declared > 0)
            {
                continue;
            }

            foreach (var usage in fact.HttpUsages)
            {
                findings.Add(new Finding(
                    "external-client-undeclared",
                    $"Production code uses '{usage.Token}' in a module that declares no external-system record. Declare an external-system record and route HTTP calls through its generated port and adapter.",
                    fact.File,
                    usage.Line,
                    null));
            }
        }

        var claimed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var fact in files.Where(candidate => candidate.IsGenerated && !candidate.IsTest))
        {
            foreach (var client in fact.NamedClients)
            {
                claimed.Add(client.Token);
            }
        }

        foreach (var fact in files.Where(candidate => !candidate.IsGenerated && !candidate.IsTest))
        {
            foreach (var client in fact.NamedClients)
            {
                if (!claimed.Add(client.Token))
                {
                    findings.Add(new Finding(
                        "external-client-undeclared",
                        $"Named HTTP client '{client.Token}' is registered more than once across backend files. Keep one registration of the name and give every other client its own name.",
                        fact.File,
                        client.Line,
                        null));
                }
            }
        }
    }

    /// <summary>Reports each non-partial hand-written type that duplicates a generated type outside the declared custom handler slot.</summary>
    /// <param name="model">The loaded project model that holds the use-case records.</param>
    /// <param name="files">The scanned backend files in path order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckSyncSuppressions(ProjectModel model, List<FileFacts> files, List<Finding> findings)
    {
        var generatedTypes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var fact in files.Where(candidate => candidate.IsGenerated))
        {
            foreach (var type in fact.Types)
            {
                generatedTypes.Add(type.Name);
            }
        }

        if (generatedTypes.Count == 0)
        {
            return;
        }

        var handlerStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (record.Flag(RecordFields.CustomHandler)
                && Identifiers.TrySplit(record.Id, out _, out _, out var name)
                && name.Length > 0)
            {
                handlerStems.Add(Naming.Pascal(name) + "Handler");
            }
        }

        foreach (var fact in files.Where(candidate => !candidate.IsGenerated && !candidate.IsTest))
        {
            var stem = StemOf(fact.File);
            var sanctioned = handlerStems.Contains(stem);

            foreach (var type in fact.Types)
            {
                if (type.IsPartial || !generatedTypes.Contains(type.Name))
                {
                    continue;
                }

                if (sanctioned && string.Equals(type.Name, stem, StringComparison.Ordinal))
                {
                    continue;
                }

                findings.Add(new Finding(
                    "sync-suppression-wide",
                    $"Hand-written file suppresses generated type '{type.Name}' outside a sanctioned partial hook or declared customHandler slot. Delete the hand-written suppressor and run `litespec sync`, or declare customHandler: true with customHandlerReason where sanctioned.",
                    fact.File,
                    type.Line,
                    null));
            }
        }
    }

    /// <summary>Reports each keyed read model whose generated reader exists with no registration in its owner module wiring.</summary>
    /// <param name="model">The loaded project model that holds the read-model records.</param>
    /// <param name="files">The scanned backend files in path order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckReaderRegistrations(ProjectModel model, List<FileFacts> files, List<Finding> findings)
    {
        foreach (var record in model.RecordsOfType(RecordTypes.ReadModel))
        {
            if (record.Field(RecordFields.KeyedBy) is not { Length: > 0 } keyedBy
                || keyedBy.Trim().Length == 0
                || !Identifiers.TrySplit(record.Id, out _, out var home, out var name)
                || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;
            var modulePascal = Naming.Pascal(module);
            var pascal = Naming.Pascal(name);
            var reader = files.FirstOrDefault(candidate => candidate.IsGenerated
                && (string.Equals(StemOf(candidate.File), $"EfCore{pascal}Reader.generated", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(StemOf(candidate.File), $"Marten{pascal}Reader.generated", StringComparison.OrdinalIgnoreCase)));

            if (reader is null)
            {
                continue;
            }

            var registered = files.Any(candidate => IsModuleWiringFile(candidate.File)
                && ModuleMatchesWiring(candidate.File, modulePascal)
                && RegistersReader(candidate.Text, pascal));

            if (!registered)
            {
                findings.Add(new Finding(
                    "reader-registration-missing",
                    $"Generated reader for '{record.Id}' has no registration in its owner module wiring. Run `litespec sync` and invoke the generated module service registration so every generated reader is wired in DI.",
                    reader.File,
                    1,
                    record.Id));
            }
        }
    }

    /// <summary>Reports each hand-written endpoint file that maps a verb other than the one its use-case record declares.</summary>
    /// <param name="model">The loaded project model that holds the use-case records.</param>
    /// <param name="files">The scanned backend files in path order.</param>
    /// <param name="findings">The list that receives each finding this check raises.</param>
    private static void CheckEndpointDrift(ProjectModel model, List<FileFacts> files, List<Finding> findings)
    {
        foreach (var record in model.RecordsOfType(RecordTypes.UseCase))
        {
            if (record.Raw.ValueKind != JsonValueKind.Object
                || !record.Raw.TryGetProperty(RecordFields.Http, out var http)
                || http.ValueKind != JsonValueKind.Object
                || !http.TryGetProperty(RecordFields.Method, out var methodNode)
                || methodNode.ValueKind != JsonValueKind.String
                || methodNode.GetString() is not { Length: > 0 } declaredMethod
                || declaredMethod.Trim().Length == 0
                || !Identifiers.TrySplit(record.Id, out _, out _, out var name)
                || name.Length == 0)
            {
                continue;
            }

            var wanted = declaredMethod.Trim();
            var pascal = Naming.Pascal(name);

            foreach (var fact in files)
            {
                if (fact.IsGenerated || fact.IsTest || !IsEndpointFileFor(fact.File, pascal))
                {
                    continue;
                }

                var drift = fact.MapVerbs.FirstOrDefault(hit =>
                    !string.Equals(hit.Token, wanted, StringComparison.OrdinalIgnoreCase));

                if (drift is not null)
                {
                    findings.Add(new Finding(
                        "endpoint-contract-drift",
                        $"Endpoint file maps HTTP '{drift.Token.ToUpperInvariant()}' while use case '{record.Id}' declares http method '{wanted}'. Align the endpoint's HTTP method with the use-case record or adopt the generated endpoint.",
                        fact.File,
                        drift.Line,
                        record.Id));
                }
            }
        }
    }

    /// <summary>The owner reader interface of every keyed read model, by interface name.</summary>
    /// <param name="model">The loaded project model that holds the read-model records.</param>
    /// <returns>The reader interface name to its owner module and record.</returns>
    private static Dictionary<string, OwnerReader> OwnerReadersOf(ProjectModel model)
    {
        var owners = new Dictionary<string, OwnerReader>(StringComparer.Ordinal);

        foreach (var record in model.RecordsOfType(RecordTypes.ReadModel))
        {
            if (record.Field(RecordFields.KeyedBy) is not { Length: > 0 } keyedBy
                || keyedBy.Trim().Length == 0
                || !Identifiers.TrySplit(record.Id, out _, out var home, out var name)
                || name.Length == 0)
            {
                continue;
            }

            var module = record.Module ?? home ?? name;
            var interfaceName = $"I{Naming.Pascal(name)}Reader";
            owners.TryAdd(interfaceName, new OwnerReader(Naming.Pascal(module), record.Id));
        }

        return owners;
    }

    /// <summary>The declared external-system names of every module, by PascalCase module name.</summary>
    /// <param name="model">The loaded project model that holds the external-system records.</param>
    /// <returns>The PascalCase module name to its declared system names.</returns>
    private static Dictionary<string, HashSet<string>> DeclaredSystemsOf(ProjectModel model)
    {
        var declared = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var record in model.RecordsOfType(RecordTypes.ExternalSystem))
        {
            if (!Identifiers.TrySplit(record.Id, out _, out var home, out var name) || name.Length == 0)
            {
                continue;
            }

            var modulePascal = Naming.Pascal(record.Module ?? home ?? name);

            if (!declared.TryGetValue(modulePascal, out var systems))
            {
                systems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                declared.Add(modulePascal, systems);
            }

            systems.Add(Naming.Pascal(name));
        }

        return declared;
    }

    /// <summary>Every backend C# file to scan: the model trees when the builder parsed them, else the backend root files.</summary>
    /// <param name="model">The loaded project model that holds the backend trees and roots.</param>
    /// <returns>The scanned file facts in path order.</returns>
    private static List<FileFacts> BackendFiles(ProjectModel model)
    {
        var facts = new List<FileFacts>();

        if (model.SourceTrees.Count > 0)
        {
            foreach (var (file, tree) in model.SourceTrees.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    facts.Add(Scan(model, file, tree.GetCompilationUnitRoot()));
                }
            }

            return facts;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in SourceRoots.BackendRoots(model.Config))
        {
            foreach (var file in SourceTree.Files(root, ".cs"))
            {
                if (!seen.Add(file))
                {
                    continue;
                }

                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                facts.Add(Scan(model, file, CSharpSyntaxTree.ParseText(text, path: file).GetCompilationUnitRoot()));
            }
        }

        facts.Sort(static (left, right) => string.CompareOrdinal(left.File, right.File));
        return facts;
    }

    /// <summary>Scans one parsed file for every fact the seven rules read.</summary>
    /// <param name="model">The loaded project model whose test roots mark test files.</param>
    /// <param name="file">The absolute file path.</param>
    /// <param name="root">The parsed compilation unit of the file.</param>
    /// <returns>The facts read from the file.</returns>
    private static FileFacts Scan(ProjectModel model, string file, CompilationUnitSyntax root)
    {
        var fact = new FileFacts
        {
            File = file,
            Text = root.ToFullString(),
            IsGenerated = file.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase),
            Segments = SegmentsOf(file),
        };
        fact.IsTest = IsTestFile(model, fact);

        foreach (var node in root.DescendantNodes())
        {
            switch (node)
            {
                case LiteralExpressionSyntax literal
                    when literal.IsKind(SyntaxKind.StringLiteralExpression)
                    && literal.Token.ValueText.Contains("mt_doc_", StringComparison.Ordinal):
                    fact.RawStorageHits.Add(new TokenHit("mt_doc_", LineOf(literal)));
                    break;
                case InterpolatedStringTextSyntax interpolated
                    when interpolated.TextToken.ValueText.Contains("mt_doc_", StringComparison.Ordinal):
                    fact.RawStorageHits.Add(new TokenHit("mt_doc_", LineOf(interpolated)));
                    break;
                case InvocationExpressionSyntax invocation:
                    ScanInvocation(fact, invocation);
                    break;
                case ObjectCreationExpressionSyntax creation:
                    ScanCreation(fact, creation);
                    break;
                case TypeDeclarationSyntax type when IsTopLevel(type):
                    fact.Types.Add(new TypeFact(
                        type.Identifier.ValueText,
                        type.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword)),
                        type is InterfaceDeclarationSyntax,
                        LineOf(type)));
                    break;
                case ParameterSyntax parameter:
                    AddHttpUsage(fact, parameter.Type, parameter);
                    break;
                case PropertyDeclarationSyntax property:
                    AddHttpUsage(fact, property.Type, property);
                    break;
                case VariableDeclarationSyntax variable:
                    AddHttpUsage(fact, variable.Type, variable);
                    break;
            }
        }

        return fact;
    }

    /// <summary>Records the raw SQL, named client and endpoint mapping facts of one invocation.</summary>
    /// <param name="fact">The facts of the file being scanned.</param>
    /// <param name="invocation">The invocation syntax node.</param>
    private static void ScanInvocation(FileFacts fact, InvocationExpressionSyntax invocation)
    {
        var name = InvocationNameOf(invocation);

        if (name is null)
        {
            return;
        }

        if (RawSqlMethods.Contains(name))
        {
            fact.RawStorageHits.Add(new TokenHit(name, LineOf(invocation)));
        }

        if (MapMethods.Contains(name))
        {
            fact.MapVerbs.Add(new TokenHit(name[3..].ToLowerInvariant(), LineOf(invocation)));
        }

        if (string.Equals(name, "AddHttpClient", StringComparison.Ordinal)
            && invocation.ArgumentList.Arguments.Count > 0
            && invocation.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            fact.NamedClients.Add(new TokenHit(literal.Token.ValueText, LineOf(invocation)));
        }
    }

    /// <summary>Records the raw storage and HTTP client facts of one object creation.</summary>
    /// <param name="fact">The facts of the file being scanned.</param>
    /// <param name="creation">The object creation syntax node.</param>
    private static void ScanCreation(FileFacts fact, ObjectCreationExpressionSyntax creation)
    {
        var typeName = SimpleNameOf(creation.Type);

        if (string.Equals(typeName, "NpgsqlCommand", StringComparison.Ordinal))
        {
            fact.RawStorageHits.Add(new TokenHit(typeName, LineOf(creation)));
        }

        if (string.Equals(typeName, "HttpClient", StringComparison.Ordinal))
        {
            fact.HttpUsages.Add(new TokenHit(typeName, LineOf(creation)));
        }
    }

    /// <summary>Records an HTTP client type use when the stated type is one of the two client types.</summary>
    /// <param name="fact">The facts of the file being scanned.</param>
    /// <param name="type">The stated type syntax, or null.</param>
    /// <param name="node">The node stating the type, for the line.</param>
    private static void AddHttpUsage(FileFacts fact, TypeSyntax? type, SyntaxNode node)
    {
        var typeName = SimpleNameOf(type);

        if (string.Equals(typeName, "HttpClient", StringComparison.Ordinal)
            || string.Equals(typeName, "IHttpClientFactory", StringComparison.Ordinal))
        {
            fact.HttpUsages.Add(new TokenHit(typeName, LineOf(node)));
        }
    }

    /// <summary>The path segments of one file path.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>The segments split on either separator.</returns>
    private static string[] SegmentsOf(string file) => file.Replace('\\', '/').Split('/');

    /// <summary>Whether one file sits in a test project: a <c>.Tests</c> folder segment or a configured test root holds it.</summary>
    /// <param name="model">The loaded project model whose test roots are read.</param>
    /// <param name="fact">The facts of the file being tested.</param>
    /// <returns>True when the file is a test file.</returns>
    private static bool IsTestFile(ProjectModel model, FileFacts fact) =>
        fact.Segments.Any(segment => segment.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase))
        || model.Config.TestRoots.Any(root => root.Length > 0 && SourceRoots.IsUnder(root, fact.File));

    /// <summary>Whether one file sits under a configured module project root.</summary>
    /// <param name="model">The loaded project model whose module roots are read.</param>
    /// <param name="file">The file path.</param>
    /// <returns>True when a module root holds the file.</returns>
    private static bool InModuleScope(ProjectModel model, string file) =>
        model.Config.ModulesRoots.Any(root => root.Length > 0 && SourceRoots.IsUnder(root, file));

    /// <summary>Whether the path stands in a sanctioned Persistence slot: an <c>Infrastructure/Persistence</c> or <c>Platform/Persistence</c> folder pair.</summary>
    /// <param name="segments">The path segments of the file.</param>
    /// <returns>True when a sanctioned folder pair holds the file.</returns>
    private static bool IsSanctionedPersistence(string[] segments)
    {
        for (var index = 0; index + 1 < segments.Length; index++)
        {
            if (string.Equals(segments[index + 1], "Persistence", StringComparison.OrdinalIgnoreCase)
                && (string.Equals(segments[index], "Infrastructure", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(segments[index], "Platform", StringComparison.OrdinalIgnoreCase)
                    || segments[index].EndsWith(".Platform", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The PascalCase module a file belongs to: the folder before its first layer folder, without its product prefix.</summary>
    /// <param name="segments">The path segments of the file.</param>
    /// <returns>The module Pascal name, or null when no layer folder names one.</returns>
    private static string? ModulePascalOfFile(string[] segments)
    {
        for (var index = 0; index < segments.Length - 1; index++)
        {
            if (LayerFolders.Contains(segments[index]))
            {
                return index == 0 ? null : NormalizeModuleFolder(segments[index - 1]);
            }
        }

        return null;
    }

    /// <summary>The PascalCase module a project folder names: a <c>.Contracts</c> suffix and any product prefix removed.</summary>
    /// <param name="segment">The folder segment to normalize.</param>
    /// <returns>The module name in PascalCase.</returns>
    private static string NormalizeModuleFolder(string segment)
    {
        var trimmed = segment.EndsWith(".Contracts", StringComparison.OrdinalIgnoreCase)
            ? segment[..^".Contracts".Length]
            : segment;
        var dot = trimmed.LastIndexOf('.');
        return Naming.Pascal(dot >= 0 && dot + 1 < trimmed.Length ? trimmed[(dot + 1)..] : trimmed);
    }

    /// <summary>The file stem of one file path: its folder-free name without the <c>.cs</c> extension.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>The stem, such as <c>BorrowCopyEndpoint</c> or <c>EfCoreBookCopyReader.generated</c>.</returns>
    private static string StemOf(string file)
    {
        var name = Path.GetFileName(file);
        return name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ? name[..^3] : name;
    }

    /// <summary>Whether one file is the hand-written endpoint file of one use case: its stem names the use case and ends with Endpoint or Endpoints.</summary>
    /// <param name="file">The file path.</param>
    /// <param name="pascal">The PascalCase use-case name.</param>
    /// <returns>True when the file is that use case's endpoint file.</returns>
    private static bool IsEndpointFileFor(string file, string pascal)
    {
        var stem = StemOf(file);
        return (stem.EndsWith("Endpoint", StringComparison.OrdinalIgnoreCase)
                || stem.EndsWith("Endpoints", StringComparison.OrdinalIgnoreCase))
            && stem.Contains(pascal, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether one file is module wiring: a <c>*Module</c>, <c>*Module.generated</c> or <c>*ModuleWiring.generated</c> file.</summary>
    /// <param name="file">The file path.</param>
    /// <returns>True when the file name matches a module wiring form.</returns>
    private static bool IsModuleWiringFile(string file)
    {
        var stem = StemOf(file);
        return stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase)
            || stem.EndsWith("Module.generated", StringComparison.OrdinalIgnoreCase)
            || stem.EndsWith("ModuleWiring.generated", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether one wiring file belongs to one module, by the prefix its stem names before Module or ModuleWiring.</summary>
    /// <param name="file">The file path.</param>
    /// <param name="modulePascal">The owner module in PascalCase, or empty when unknown.</param>
    /// <returns>True when the wiring prefix names the module, names no module, or the owner module is unknown.</returns>
    private static bool ModuleMatchesWiring(string file, string modulePascal)
    {
        if (modulePascal.Length == 0)
        {
            return true;
        }

        var stem = StemOf(file);

        if (stem.EndsWith(".generated", StringComparison.OrdinalIgnoreCase))
        {
            stem = stem[..^".generated".Length];
        }

        if (stem.EndsWith("ModuleWiring", StringComparison.OrdinalIgnoreCase))
        {
            stem = stem[..^"ModuleWiring".Length];
        }
        else if (stem.EndsWith("Module", StringComparison.OrdinalIgnoreCase))
        {
            stem = stem[..^"Module".Length];
        }

        return stem.Length == 0
            || string.Equals(Naming.Pascal(stem), modulePascal, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether wiring text registers one reader: it names the reader interface or calls a generated-services registration.</summary>
    /// <param name="text">The wiring file text.</param>
    /// <param name="pascal">The read-model name in PascalCase.</param>
    /// <returns>True when the text registers the reader.</returns>
    private static bool RegistersReader(string text, string pascal) =>
        text.Contains($"I{pascal}Reader", StringComparison.Ordinal)
        || GeneratedRegistrationRegex.IsMatch(text);

    /// <summary>Whether a type declaration stands at namespace or compilation-unit level.</summary>
    /// <param name="type">The type declaration syntax.</param>
    /// <returns>True when the type is a top-level type.</returns>
    private static bool IsTopLevel(TypeDeclarationSyntax type) =>
        type.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax;

    /// <summary>The simple name an invocation calls, or null when the invocation target holds none.</summary>
    /// <param name="invocation">The invocation syntax node.</param>
    /// <returns>The called simple name.</returns>
    private static string? InvocationNameOf(InvocationExpressionSyntax invocation) => invocation.Expression switch
    {
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax binding => binding.Name.Identifier.ValueText,
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => null,
    };

    /// <summary>The simple name a type syntax states, or an empty string when it states none.</summary>
    /// <param name="type">The type syntax, or null.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleNameOf(TypeSyntax? type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        QualifiedNameSyntax qualified => SimpleNameOf(qualified.Right),
        AliasQualifiedNameSyntax aliasQualified => SimpleNameOf(aliasQualified.Name),
        _ => string.Empty,
    };

    /// <summary>The one-based line a syntax node starts on.</summary>
    /// <param name="node">The syntax node.</param>
    /// <returns>The one-based line number.</returns>
    private static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;

    /// <summary>One token a scanned file holds with raw storage, a client name or an endpoint verb, at its line.</summary>
    /// <param name="Token">The token text: the storage marker, the client type, the client name or the verb.</param>
    /// <param name="Line">The one-based line of the token.</param>
    private sealed record TokenHit(string Token, int Line);

    /// <summary>One top-level type a scanned file declares.</summary>
    /// <param name="Name">The declared type name.</param>
    /// <param name="IsPartial">Whether the declaration carries the partial modifier.</param>
    /// <param name="IsInterface">Whether the declaration is an interface.</param>
    /// <param name="Line">The one-based line of the declaration.</param>
    private sealed record TypeFact(string Name, bool IsPartial, bool IsInterface, int Line);

    /// <summary>The owner of one generated cross-module reader interface.</summary>
    /// <param name="ModulePascal">The owner module in PascalCase.</param>
    /// <param name="RecordId">The read-model record that owns the reader.</param>
    private sealed record OwnerReader(string ModulePascal, string RecordId);

    /// <summary>What one scan of a backend file found.</summary>
    private sealed class FileFacts
    {
        /// <summary>Gets the absolute file path.</summary>
        public string File { get; init; } = "";

        /// <summary>Gets the full file text.</summary>
        public string Text { get; init; } = "";

        /// <summary>Gets a value indicating whether the file is a generated <c>*.generated.cs</c> file.</summary>
        public bool IsGenerated { get; init; }

        /// <summary>Gets or sets a value indicating whether the file sits in a test project.</summary>
        public bool IsTest { get; set; }

        /// <summary>Gets the path segments of the file.</summary>
        public string[] Segments { get; init; } = [];

        /// <summary>Gets the raw storage hits found in the file.</summary>
        public List<TokenHit> RawStorageHits { get; } = [];

        /// <summary>Gets the HTTP client type uses found in the file.</summary>
        public List<TokenHit> HttpUsages { get; } = [];

        /// <summary>Gets the named HTTP client registrations found in the file.</summary>
        public List<TokenHit> NamedClients { get; } = [];

        /// <summary>Gets the endpoint mapping verbs found in the file.</summary>
        public List<TokenHit> MapVerbs { get; } = [];

        /// <summary>Gets the top-level types the file declares.</summary>
        public List<TypeFact> Types { get; } = [];
    }
}
