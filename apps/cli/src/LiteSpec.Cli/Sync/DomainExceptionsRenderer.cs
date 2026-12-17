using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Configuration;
using LiteSpec.Cli.Model.Refusals;
using LiteSpec.Model;
using LiteSpec.Model.Roslyn;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Renders the refusal exception shells the records declare: one sealed partial exception
///     class per rule that names a refusal an aggregate declares, in the Domain folder of that
///     aggregate under its Exceptions subfolder. The shell carries the rule mark and the base
///     constructor wiring with the refusal meaning, and declares no Code member: the generator
///     writes the Code override from the rule's refusal into the partial part it adds, so the
///     shell stays compatible.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
static class DomainExceptionsRenderer
{
    /// <summary>One refusal exception shell a rule declares: its rule, its refusal code and meaning, its class name, its constructor strategy, and its optional base overrides.</summary>
    /// <param name="RuleId">The identifier of the rule the shell implements.</param>
    /// <param name="Code">The refusal code the rule names.</param>
    /// <param name="Meaning">What the refusal says to the caller.</param>
    /// <param name="ClassName">The exception class name: the root and the refusal name with the DomainException suffix.</param>
    /// <param name="RefusalCodesClass">The module refusal codes class the base call cites, or null to derive it from the namespace.</param>
    /// <param name="RefusalCodeConst">The refusal code constant the base call cites, or null to derive it from the code.</param>
    /// <param name="ExceptionConstructor">The constructor strategy (<c>parameterless</c>, <c>message</c>, or <c>message-and-id</c>), or null for parameterless.</param>
    /// <param name="EmitIsNotFound">Whether to emit <c>public override bool IsNotFound =&gt; true;</c>.</param>
    /// <param name="EmitIsUnprocessable">Whether to emit <c>public override bool IsUnprocessable =&gt; true;</c>.</param>
    /// <param name="RefusalCodesNamespace">The namespace holding the module refusal codes class when it differs from the exception namespace, or null.</param>
    /// <param name="BaseTakesMessageOnly">Whether the consumer's base <c>DomainException</c> declares only a one-argument message constructor.</param>
    public sealed record DomainExceptionShell(
        string RuleId,
        string Code,
        string Meaning,
        string ClassName,
        string? RefusalCodesClass = null,
        string? RefusalCodeConst = null,
        string? ExceptionConstructor = null,
        bool EmitIsNotFound = false,
        bool EmitIsUnprocessable = false,
        string? RefusalCodesNamespace = null,
        bool BaseTakesMessageOnly = false);

    /// <summary>Virtual capability and constructor shape flags declared on the consumer's base <c>DomainException</c>.</summary>
    /// <param name="HasVirtualIsNotFound">Whether <c>DomainException</c> declares a public virtual or abstract <c>IsNotFound</c> boolean property.</param>
    /// <param name="HasVirtualIsUnprocessable">Whether <c>DomainException</c> declares a public virtual or abstract <c>IsUnprocessable</c> boolean property.</param>
    /// <param name="BaseTakesMessageOnly">Whether <c>DomainException</c> declares only a one-argument constructor taking the message.</param>
    private readonly record struct BaseExceptionCapabilities(
        bool HasVirtualIsNotFound,
        bool HasVirtualIsUnprocessable,
        bool BaseTakesMessageOnly);

    /// <summary>
    ///     Renders one exception shell as C#: an internal sealed partial class deriving from the
    ///     kernel DomainException the Kernel.Domain using imports, marked with the rule it
    ///     implements, whose constructors pass the refusal code constant and the refusal
    ///     meaning or caller-supplied diagnostic details to the base. No Code member is declared,
    ///     so the generator part that adds the Code override stays compatible.
    /// </summary>
    /// <param name="shell">The shell to render.</param>
    /// <param name="namespace">The C# namespace of the synced class.</param>
    /// <returns>The file text with LF line endings.</returns>
    public static string RenderDotnet(DomainExceptionShell shell, string @namespace)
    {
        var root = @namespace.Split('.')[0];
        var usings = new SortedSet<string>(StringComparer.Ordinal) { root + ".Kernel.Domain" };

        if (!shell.BaseTakesMessageOnly
            && shell.RefusalCodesNamespace is { Length: > 0 } codesNamespace
            && !string.Equals(codesNamespace, @namespace, StringComparison.Ordinal))
        {
            usings.Add(codesNamespace);
        }

        var lines = new List<string>
        {
            SyncNaming.HeaderLine,
            "// <auto-generated/>",
            "#nullable enable",
            "",
        };

        foreach (var usingName in usings)
        {
            lines.Add($"using {usingName};");
        }

        lines.Add("");
        lines.Add($"namespace {@namespace};");
        lines.Add("");

        lines.AddRange(SyncNaming.XmlDocLines(shell.Meaning, ""));
        lines.Add($"/// <implements>{SyncNaming.EscapeXml(shell.RuleId)}</implements>");
        var codesClass = shell.RefusalCodesClass ?? RefusalCodesClassOf(@namespace, shell.Code);
        var codeConst = shell.RefusalCodeConst ?? SyncNaming.ConstName(KeyOf(shell.Code));
        var escapedCode = SyncNaming.EscapeXml(shell.Code);
        var escapedMeaning = SyncNaming.EscapeLiteral(shell.Meaning);

        string BaseCall(string messageExpression) =>
            shell.BaseTakesMessageOnly
                ? $"        : base({messageExpression})"
                : $"        : base({codesClass}.{codeConst}, {messageExpression})";

        lines.Add($"internal sealed partial class {shell.ClassName} : DomainException");
        lines.Add("{");
        lines.Add($"    /// <summary>Creates the rejection for {escapedCode}.</summary>");
        lines.Add($"    public {shell.ClassName}()");
        lines.Add(BaseCall($"\"{escapedMeaning}\""));
        lines.Add("    {");
        lines.Add("    }");

        if (shell.ExceptionConstructor is "message" or "message-and-id")
        {
            lines.Add("");
            lines.Add($"    /// <summary>Creates the rejection for {escapedCode} with a custom diagnostic message.</summary>");
            lines.Add("    /// <param name=\"message\">The diagnostic message for logs.</param>");
            lines.Add($"    public {shell.ClassName}(string message)");
            lines.Add(BaseCall("message"));
            lines.Add("    {");
            lines.Add("    }");
        }

        if (shell.ExceptionConstructor is "message-and-id")
        {
            lines.Add("");
            lines.Add($"    /// <summary>Creates the rejection for {escapedCode} with an aggregate identifier.</summary>");
            lines.Add("    /// <param name=\"id\">The aggregate identifier associated with the rejection.</param>");
            lines.Add($"    public {shell.ClassName}(object id)");
            lines.Add(BaseCall($"\"{escapedMeaning} (\" + id + \")\""));
            lines.Add("    {");
            lines.Add("    }");
            lines.Add("");
            lines.Add($"    /// <summary>Creates the rejection for {escapedCode} with a custom diagnostic message and aggregate identifier.</summary>");
            lines.Add("    /// <param name=\"message\">The diagnostic message for logs.</param>");
            lines.Add("    /// <param name=\"id\">The aggregate identifier associated with the rejection.</param>");
            lines.Add($"    public {shell.ClassName}(string message, object? id)");
            lines.Add(BaseCall("id is null ? message : message + \" (\" + id + \")\""));
            lines.Add("    {");
            lines.Add("    }");
        }

        if (shell.EmitIsNotFound)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets a value indicating whether this refusal represents a missing resource.</summary>");
            lines.Add("    public override bool IsNotFound => true;");
        }

        if (shell.EmitIsUnprocessable)
        {
            lines.Add("");
            lines.Add("    /// <summary>Gets a value indicating whether this refusal represents an unprocessable request.</summary>");
            lines.Add("    public override bool IsUnprocessable => true;");
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>
    ///     The exception class name of a refusal: the singular aggregate root and the refusal
    ///     name in PascalCase with the DomainException suffix, the refusal name alone when it
    ///     already opens with the root, such as LoanNotActiveDomainException for
    ///     loan-not-active. A plural aggregate folder name passed as the root, such as loans,
    ///     reads in the singular, so the class never opens with the folder name.
    /// </summary>
    /// <param name="root">The aggregate root name, in either number.</param>
    /// <param name="refusalName">The refusal name after its module home.</param>
    /// <returns>The class name.</returns>
    public static string NameOf(string root, string refusalName)
    {
        var refusal = SyncNaming.ConstName(refusalName);
        var prefix = SyncNaming.ConstName(SingularKebab(root));

        var named = prefix.Length == 0 || refusal.StartsWith(prefix, StringComparison.Ordinal)
            ? refusal
            : prefix + refusal;

        return named + "DomainException";
    }

    /// <summary>The refusal key of one refusal code: the part after its module home, or the code itself when it names none.</summary>
    /// <param name="code">The refusal code, such as lending.loan-not-active.</param>
    /// <returns>The refusal key, such as loan-not-active.</returns>
    private static string KeyOf(string code) =>
        code.Contains('.', StringComparison.Ordinal)
            ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
            : code;

    /// <summary>The module refusal codes class name of one exception namespace: the module segment before its Domain segment with the RefusalCodes suffix, or the PascalCase module home of the code when the namespace names no Domain segment.</summary>
    /// <param name="namespace">The C# namespace of the synced exception class.</param>
    /// <param name="code">The refusal code the exception carries.</param>
    /// <returns>The refusal codes class name, such as LendingRefusalCodes.</returns>
    private static string RefusalCodesClassOf(string @namespace, string code)
    {
        var segments = @namespace.Split('.');
        var domain = Array.IndexOf(segments, "Domain");

        if (domain > 0)
        {
            return segments[domain - 1] + "RefusalCodes";
        }

        var home = code.Contains('.', StringComparison.Ordinal)
            ? code[..code.IndexOf('.', StringComparison.Ordinal)]
            : code;

        return SyncNaming.ModulePascal(home) + "RefusalCodes";
    }

    /// <summary>The singular kebab-case form of an aggregate name in either number: loans reads loan, people reads person, policies reads policy, and charts-of-accounts reads chart-of-accounts.</summary>
    /// <param name="name">The aggregate name as written, such as the plural folder loans.</param>
    /// <returns>The singular aggregate name in kebab case, or an empty string when it names none.</returns>
    private static string SingularKebab(string name)
    {
        var words = Naming.Kebab(name).Split('-', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            return string.Empty;
        }

        var of = Array.IndexOf(words, "of");
        var at = of > 0 ? of - 1 : words.Length - 1;
        words[at] = SingularWord(words[at]);

        return string.Join("-", words);
    }

    /// <summary>The singular of one lowercase word, by the rules the folder names follow.</summary>
    /// <param name="word">The lowercase word.</param>
    /// <returns>The singular word.</returns>
    private static string SingularWord(string word)
    {
        if (word == "people")
        {
            return "person";
        }

        // A word that keeps one form in both numbers, such as the settings of a loan desk, stays.
        if (word is "settings" or "series" or "news")
        {
            return word;
        }

        if (word.Length > 3 && word.EndsWith("ies", StringComparison.Ordinal))
        {
            return word[..^3] + "y";
        }

        if (word.Length > 4
            && (word.EndsWith("sses", StringComparison.Ordinal)
                || word.EndsWith("shes", StringComparison.Ordinal)
                || word.EndsWith("ches", StringComparison.Ordinal)
                || word.EndsWith("xes", StringComparison.Ordinal)
                || word.EndsWith("zes", StringComparison.Ordinal)))
        {
            return word[..^2];
        }

        if (word.Length > 1 && word.EndsWith('s') && !word.EndsWith("ss", StringComparison.Ordinal))
        {
            return word[..^1];
        }

        return word;
    }

    /// <summary>Hand-written domain exception facts indexed across one module folder.</summary>
    /// <param name="ExceptionsByClass">Class declarations found in hand-written <c>*DomainException.cs</c> files with their file path.</param>
    /// <param name="MarkedRules">Rule identifiers marked by hand-written <c>*DomainException.cs</c> files in the module.</param>
    /// <param name="StringLiterals">Dotted string literals appearing in hand-written <c>*DomainException.cs</c> files in the module.</param>
    /// <param name="MemberAccesses">Member access expressions (<c>Type.Member</c>) appearing in hand-written <c>*DomainException.cs</c> files in the module.</param>
    private sealed record ModuleHandWrittenExceptions(
        List<(string ClassName, string File)> ExceptionsByClass,
        HashSet<string> MarkedRules,
        HashSet<string> StringLiterals,
        HashSet<string> MemberAccesses);

    /// <summary>Resolves the singular aggregate root name in kebab-case from declared aggregate records or the aggregate folder name.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="module">The owning module name in kebab-case.</param>
    /// <param name="aggregateFolder">The aggregate folder name from the refusal set.</param>
    /// <returns>The singular aggregate root name in kebab-case.</returns>
    private static string AggregateRootKebab(ProjectModel model, string module, string aggregateFolder)
    {
        var fallback = SingularKebab(aggregateFolder);

        foreach (var record in model.Records)
        {
            if (record.Type != RecordTypes.Aggregate || record.Derived)
            {
                continue;
            }

            if (record.Module is { Length: > 0 } recordModule
                && !string.Equals(Naming.Kebab(recordModule), Naming.Kebab(module), StringComparison.Ordinal))
            {
                continue;
            }

            if (!Identifiers.TrySplit(record.Id, out _, out _, out var name) || name.Length == 0)
            {
                continue;
            }

            var kebab = Naming.Kebab(name);

            if (string.Equals(kebab, fallback, StringComparison.Ordinal)
                || string.Equals(Naming.Plural(kebab), Naming.Kebab(aggregateFolder), StringComparison.Ordinal))
            {
                return kebab;
            }
        }

        return fallback;
    }

    /// <summary>Indexes hand-written <c>*DomainException.cs</c> files across a module folder from both the loaded code model and disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="moduleFolder">The resolved module folder on disk.</param>
    /// <returns>The indexed hand-written exceptions for the module.</returns>
    private static ModuleHandWrittenExceptions IndexHandWrittenExceptions(ProjectModel model, string moduleFolder)
    {
        var byClass = new List<(string ClassName, string File)>();
        var markedRules = new HashSet<string>(StringComparer.Ordinal);
        var stringLiterals = new HashSet<string>(StringComparer.Ordinal);
        var memberAccesses = new HashSet<string>(StringComparer.Ordinal);

        foreach (var type in model.Code.DomainTypes)
        {
            if (!Path.GetFileName(type.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && IsUnderFolder(type.File, moduleFolder))
            {
                byClass.Add((type.Name, type.File));
            }
        }

        foreach (var element in model.Code.Elements)
        {
            if (Path.GetFileName(element.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || !IsUnderFolder(element.File, moduleFolder)
                || (element.Kind != CodeKind.RuleException
                    && !Path.GetFileName(element.File).EndsWith("DomainException.cs", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            foreach (var mark in element.Marks)
            {
                if (mark.Verb != MarkVerb.Follows && mark.RecordId.StartsWith("rule/", StringComparison.Ordinal))
                {
                    markedRules.Add(mark.RecordId);
                }
            }

            if (element.RuntimeValue is { Length: > 0 } code)
            {
                stringLiterals.Add(code);
            }
        }

        foreach (var literal in model.Code.Literals)
        {
            if (literal.Declares
                && !Path.GetFileName(literal.File).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                && Path.GetFileName(literal.File).EndsWith("DomainException.cs", StringComparison.OrdinalIgnoreCase)
                && IsUnderFolder(literal.File, moduleFolder))
            {
                stringLiterals.Add(literal.Value);
            }
        }

        foreach (var file in EnumerateHandWrittenDomainExceptions(moduleFolder))
        {
            string text;

            try
            {
                text = File.ReadAllText(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(text, path: file).GetRoot();

            foreach (var declaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                byClass.Add((declaration.Identifier.ValueText, file));

                foreach (var mark in MarkReader.Read(declaration))
                {
                    if (mark.Verb != MarkVerb.Follows && mark.RecordId.StartsWith("rule/", StringComparison.Ordinal))
                    {
                        markedRules.Add(mark.RecordId);
                    }
                }
            }

            foreach (var literal in root.DescendantNodes().OfType<LiteralExpressionSyntax>())
            {
                if (literal.IsKind(SyntaxKind.StringLiteralExpression)
                    && literal.Token.Value is string value
                    && value.Contains('.', StringComparison.Ordinal))
                {
                    stringLiterals.Add(value);
                }
            }

            foreach (var member in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            {
                var qualified = member.ToString();

                if (qualified.Contains('.', StringComparison.Ordinal))
                {
                    memberAccesses.Add(qualified);
                }
            }
        }

        return new ModuleHandWrittenExceptions(byClass, markedRules, stringLiterals, memberAccesses);
    }

    /// <summary>Enumerates non-generated <c>*DomainException.cs</c> files under a module folder, skipping build and tool directories.</summary>
    /// <param name="moduleFolder">The module folder root.</param>
    /// <returns>The matching hand-written exception file paths.</returns>
    private static IEnumerable<string> EnumerateHandWrittenDomainExceptions(string moduleFolder)
    {
        if (moduleFolder.Length == 0 || !Directory.Exists(moduleFolder))
        {
            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(moduleFolder);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            string[] subdirectories;

            try
            {
                subdirectories = Directory.GetDirectories(current);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var directory in subdirectories)
            {
                var name = Path.GetFileName(directory);

                if (name is "bin" or "obj" or ".git" or ".litespec" or "node_modules")
                {
                    continue;
                }

                pending.Push(directory);
            }

            string[] files;

            try
            {
                files = Directory.GetFiles(current, "*DomainException.cs");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (!Path.GetFileName(file).EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
                {
                    yield return file;
                }
            }
        }
    }

    /// <summary>Whether a hand-written non-generated exception class in the module already claims the shell's class name in Exceptions, its refusal code, or its rule mark.</summary>
    /// <param name="handWritten">The indexed hand-written exceptions for the module.</param>
    /// <param name="exceptionsFolder">The Exceptions folder the generated shell belongs in.</param>
    /// <param name="shell">The shell candidate to render.</param>
    /// <returns>True when a hand-written exception already exists for the shell, so no duplicate file is written.</returns>
    private static bool HasHandWrittenException(
        ModuleHandWrittenExceptions handWritten,
        string exceptionsFolder,
        DomainExceptionShell shell)
    {
        if (handWritten.ExceptionsByClass.Any(entry =>
            string.Equals(entry.ClassName, shell.ClassName, StringComparison.Ordinal)
            && IsUnderFolder(entry.File, exceptionsFolder)))
        {
            return true;
        }

        if (handWritten.MarkedRules.Contains(shell.RuleId) || handWritten.StringLiterals.Contains(shell.Code))
        {
            return true;
        }

        if (!shell.BaseTakesMessageOnly
            && shell.RefusalCodesClass is { Length: > 0 } codesClass
            && shell.RefusalCodeConst is { Length: > 0 } codeConst)
        {
            var expectedRef = $"{codesClass}.{codeConst}";

            if (handWritten.MemberAccesses.Any(access =>
                string.Equals(access, expectedRef, StringComparison.Ordinal)
                || access.EndsWith("." + expectedRef, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a file sits under a folder.</summary>
    /// <param name="file">The file path under test.</param>
    /// <param name="folder">The folder path.</param>
    /// <returns>True when the file path lies under the folder path.</returns>
    private static bool IsUnderFolder(string file, string folder)
    {
        var root = Path.GetFullPath(folder);
        var prefix = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;

        return Path.GetFullPath(file).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    ///     Collects one shell file for each rule that names a refusal its aggregate declares:
    ///     one shell per refusal code, in the declaring aggregate's Exceptions folder under the
    ///     module folder the target resolves. Rules naming no refusal, a refusal no set records,
    ///     or a module-level refusal with no aggregate folder write no shell.
    /// </summary>
    /// <param name="model">The built project model holding the rule records and the refusal sets.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    /// <param name="refusalCategories">Optional refusal category map keyed by refusal code.</param>
    internal static void Collect(
        ProjectModel model,
        SyncTarget target,
        List<SyncPlan.SyncedFile> files,
        IReadOnlyDictionary<string, string>? refusalCategories = null)
    {
        var refusals = new Dictionary<string, RefusalEntry>(StringComparer.Ordinal);

        foreach (var entry in model.RefusalSets)
        {
            refusals.TryAdd(entry.Code, entry);
        }

        var categories = LoadCategories(model, refusals.Values, refusalCategories);
        var baseCapabilities = DetectBaseCapabilities(model);
        var refusalCodesTarget = model.Config.Sync.FirstOrDefault(item =>
            item.Kind == "refusal-codes" && item.Stack == "dotnet");
        var constNamesByModule = model.RefusalSets
            .GroupBy(entry => entry.Module, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => RefusalCodesRenderer.ConstNamesOf([.. group]),
                StringComparer.Ordinal);

        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        var shells = new List<(string Module, string Plural, DomainExceptionShell Shell)>();

        foreach (var record in model.Records
            .Where(record => record.Type == RecordTypes.Rule && !record.Derived)
            .OrderBy(record => record.Id, StringComparer.Ordinal))
        {
            var code = RefusalCode.Of(record);

            if (code is null
                || !seenCodes.Add(code)
                || !refusals.TryGetValue(code, out var entry)
                || entry.Aggregate is not { Length: > 0 } aggregate)
            {
                continue;
            }

            var singular = AggregateRootKebab(model, entry.Module, aggregate);
            var refusalName = code.Contains('.', StringComparison.Ordinal)
                ? code[(code.IndexOf('.', StringComparison.Ordinal) + 1)..]
                : code;

            var codesClass = SyncNaming.ModulePascal(entry.Module) + "RefusalCodes";
            var codeConst = constNamesByModule.TryGetValue(entry.Module, out var names)
                && names.TryGetValue(code, out var named)
                    ? named
                    : SyncNaming.ConstName(refusalName);
            var refusalCodesNamespace = refusalCodesTarget is { Namespace.Length: > 0 }
                ? SyncNaming.ResolveModule(refusalCodesTarget.Namespace, entry.Module)
                : null;
            var category = CategoryOf(entry, categories);
            var emitIsNotFound = baseCapabilities.HasVirtualIsNotFound && category == "not-found";
            var emitIsUnprocessable = baseCapabilities.HasVirtualIsUnprocessable
                && category is "precondition" or "invalid-input";

            shells.Add((entry.Module, Naming.PluralPascal(singular), new DomainExceptionShell(
                record.Id,
                code,
                entry.Meaning,
                NameOf(singular, refusalName),
                codesClass,
                codeConst,
                target.ExceptionConstructor,
                emitIsNotFound,
                emitIsUnprocessable,
                refusalCodesNamespace,
                baseCapabilities.BaseTakesMessageOnly)));
        }

        var moduleCache = new Dictionary<string, ModuleHandWrittenExceptions>(StringComparer.Ordinal);

        foreach (var (module, plural, shell) in shells
            .OrderBy(candidate => candidate.Module, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Plural, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.Shell.ClassName, StringComparer.Ordinal))
        {
            var moduleFolder = SyncPlan.ResolveDotnetFolder(model.Config.Root, target, module);

            if (!moduleCache.TryGetValue(moduleFolder, out var handWritten))
            {
                handWritten = IndexHandWrittenExceptions(model, moduleFolder);
                moduleCache[moduleFolder] = handWritten;
            }

            var folder = Path.Combine(
                moduleFolder,
                "Domain",
                plural,
                "Exceptions");
            var @namespace = SyncNaming.ResolveModule(target.Namespace, module)
                + ".Domain." + plural + ".Exceptions";

            if (HasHandWrittenException(handWritten, folder, shell))
            {
                continue;
            }

            files.Add(new SyncPlan.SyncedFile(
                Path.Combine(folder, $"{shell.ClassName}.generated.cs"),
                RenderDotnet(shell, @namespace)));
        }
    }

    /// <summary>Merges pre-loaded refusal categories with any refusal set files referenced directly by entries on disk.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="entries">The declared refusal entries.</param>
    /// <param name="preloaded">Optional refusal categories pre-loaded by the sync plan.</param>
    /// <returns>The refusal category by refusal code.</returns>
    private static Dictionary<string, string> LoadCategories(
        ProjectModel model,
        IEnumerable<RefusalEntry> entries,
        IReadOnlyDictionary<string, string>? preloaded)
    {
        var categories = preloaded is not null
            ? new Dictionary<string, string>(preloaded, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        var readFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in entries)
        {
            if (categories.ContainsKey(entry.Code)
                || entry.File is not { Length: > 0 } file
                || !readFiles.Add(file)
                || !File.Exists(file))
            {
                continue;
            }

            ReadCategoriesFromFile(file, categories);
        }

        if (categories.Count == 0 && Directory.Exists(model.Config.BehaviorDocs))
        {
            var modules = Path.Combine(model.Config.BehaviorDocs, "modules");

            if (Directory.Exists(modules))
            {
                foreach (var file in Directory.EnumerateFiles(modules, "refusals.yaml", SearchOption.AllDirectories)
                    .OrderBy(candidate => candidate, StringComparer.Ordinal))
                {
                    if (readFiles.Add(file))
                    {
                        ReadCategoriesFromFile(file, categories);
                    }
                }
            }
        }

        return categories;
    }

    /// <summary>Reads refusal categories from one <c>refusals.yaml</c> file into the category map.</summary>
    /// <param name="file">The refusal set file path.</param>
    /// <param name="categories">The map to populate keyed by refusal code.</param>
    private static void ReadCategoriesFromFile(string file, Dictionary<string, string> categories)
    {
        JsonText root;

        try
        {
            root = YamlText.Parse(File.ReadAllText(file));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonTextException)
        {
            return;
        }

        if (root.Kind != JsonKind.Object
            || !root.TryGetProperty(RecordFields.Refusals, out var list)
            || list.Kind != JsonKind.Array)
        {
            return;
        }

        foreach (var item in list.Items)
        {
            if (!item.TryGetProperty(RecordFields.Id, out var idNode)
                || !item.TryGetProperty(RecordFields.Category, out var categoryNode))
            {
                continue;
            }

            var id = idNode.GetString();
            var category = categoryNode.GetString();

            if (id is { Length: > 0 }
                && category is { Length: > 0 }
                && Identifiers.TrySplit(id, out _, out var home, out var name)
                && home is { Length: > 0 }
                && name.Length > 0)
            {
                categories.TryAdd(home + "." + name, category);
            }
        }
    }

    /// <summary>Resolves the refusal category of one entry from loaded categories or its HTTP status code.</summary>
    /// <param name="entry">The refusal entry.</param>
    /// <param name="categories">The loaded category map.</param>
    /// <returns>The refusal category, or null when unknown.</returns>
    private static string? CategoryOf(RefusalEntry entry, Dictionary<string, string> categories)
    {
        if (categories.TryGetValue(entry.Code, out var category))
        {
            return category;
        }

        return entry.Status switch
        {
            404 => "not-found",
            400 => "invalid-input",
            422 => "precondition",
            _ => null,
        };
    }

    /// <summary>Inspects the consumer's <c>DomainException</c> declaration across loaded syntax trees or source files on disk for public virtual <c>IsNotFound</c> / <c>IsUnprocessable</c> properties and base constructor arity.</summary>
    /// <param name="model">The built project model.</param>
    /// <returns>The detected virtual property flags and constructor arity.</returns>
    private static BaseExceptionCapabilities DetectBaseCapabilities(ProjectModel model)
    {
        var hasVirtualIsNotFound = false;
        var hasVirtualIsUnprocessable = false;
        var hasOneArgCtor = false;
        var hasTwoArgCtor = false;

        IEnumerable<SyntaxTree> trees = model.SourceTrees.Count > 0
            ? model.SourceTrees.Values
            : ReadDomainExceptionTreesFromDisk(model.Config.Root);

        foreach (var tree in trees)
        {
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (!string.Equals(declaration.Identifier.ValueText, "DomainException", StringComparison.Ordinal)
                    || !IsKernelDomainException(declaration))
                {
                    continue;
                }

                if (declaration.ParameterList is { } primary)
                {
                    if (primary.Parameters.Count == 1)
                    {
                        hasOneArgCtor = true;
                    }
                    else if (primary.Parameters.Count == 2)
                    {
                        hasTwoArgCtor = true;
                    }
                }

                foreach (var ctor in declaration.Members.OfType<ConstructorDeclarationSyntax>())
                {
                    if (ctor.Modifiers.Any(SyntaxKind.StaticKeyword) || ctor.Modifiers.Any(SyntaxKind.PrivateKeyword))
                    {
                        continue;
                    }

                    if (ctor.ParameterList.Parameters.Count == 1)
                    {
                        hasOneArgCtor = true;
                    }
                    else if (ctor.ParameterList.Parameters.Count == 2)
                    {
                        hasTwoArgCtor = true;
                    }
                }

                foreach (var property in declaration.Members.OfType<PropertyDeclarationSyntax>())
                {
                    var isPublicOverridable = property.Modifiers.Any(SyntaxKind.PublicKeyword)
                        && (property.Modifiers.Any(SyntaxKind.VirtualKeyword) || property.Modifiers.Any(SyntaxKind.AbstractKeyword));

                    if (!isPublicOverridable)
                    {
                        continue;
                    }

                    var typeName = property.Type.ToString();

                    if (typeName is not ("bool" or "Boolean" or "System.Boolean"))
                    {
                        continue;
                    }

                    if (string.Equals(property.Identifier.ValueText, "IsNotFound", StringComparison.Ordinal))
                    {
                        hasVirtualIsNotFound = true;
                    }
                    else if (string.Equals(property.Identifier.ValueText, "IsUnprocessable", StringComparison.Ordinal))
                    {
                        hasVirtualIsUnprocessable = true;
                    }
                }
            }
        }

        return new BaseExceptionCapabilities(
            hasVirtualIsNotFound,
            hasVirtualIsUnprocessable,
            hasOneArgCtor && !hasTwoArgCtor);
    }

    /// <summary>Whether a <c>DomainException</c> class declaration represents the Kernel base exception (derives from <c>Exception</c> or lives in a <c>Kernel.Domain</c> namespace).</summary>
    /// <param name="declaration">The class declaration under inspection.</param>
    /// <returns>True when the declaration represents the Kernel base <c>DomainException</c>.</returns>
    private static bool IsKernelDomainException(ClassDeclarationSyntax declaration)
    {
        if (declaration.BaseList is { Types: var bases }
            && bases.Any(baseType => string.Equals(SimpleTypeName(baseType.Type), "Exception", StringComparison.Ordinal)))
        {
            return true;
        }

        var declaredNamespace = string.Join(
            ".",
            declaration.Ancestors()
                .OfType<BaseNamespaceDeclarationSyntax>()
                .Reverse()
                .Select(space => space.Name.ToString()));

        return string.Equals(declaredNamespace, "Kernel.Domain", StringComparison.Ordinal)
            || declaredNamespace.EndsWith(".Kernel.Domain", StringComparison.Ordinal);
    }

    /// <summary>The simple identifier of a base type syntax node, stripping namespace or alias qualifiers.</summary>
    /// <param name="type">The type syntax node.</param>
    /// <returns>The simple type name.</returns>
    private static string SimpleTypeName(TypeSyntax type) => type switch
    {
        IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
        GenericNameSyntax generic => generic.Identifier.ValueText,
        _ => type.ToString(),
    };

    /// <summary>Parses C# source files under the consumer root that mention <c>DomainException</c> when <see cref="ProjectModel.SourceTrees" /> is empty.</summary>
    /// <param name="root">The consumer root directory.</param>
    /// <returns>Parsed syntax trees containing <c>DomainException</c>.</returns>
    private static IEnumerable<SyntaxTree> ReadDomainExceptionTreesFromDisk(string root)
    {
        if (root.Length == 0 || !Directory.Exists(root))
        {
            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            string[] subdirectories;

            try
            {
                subdirectories = Directory.GetDirectories(current);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var directory in subdirectories)
            {
                var name = Path.GetFileName(directory);

                if (name is "bin" or "obj" or ".git" or ".litespec" or "node_modules")
                {
                    continue;
                }

                pending.Push(directory);
            }

            string[] files;

            try
            {
                files = Directory.GetFiles(current, "*.cs");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                string text;

                try
                {
                    text = File.ReadAllText(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (text.Contains("DomainException", StringComparison.Ordinal))
                {
                    yield return CSharpSyntaxTree.ParseText(text, path: file);
                }
            }
        }
    }
}

// The renderer and the sync plan part it implements share one file, one per sync kind.
#pragma warning disable SA1402
/// <summary>The domain exception shells part of the sync plan: the files the domain-exceptions target renders.</summary>
static partial class SyncPlan
{
    /// <summary>Collects generated domain exception shell files when linked.</summary>
    /// <param name="model">The built project model.</param>
    /// <param name="target">The validated sync target.</param>
    /// <param name="files">The output list to append generated files to.</param>
    static partial void CollectDomainExceptions(ProjectModel model, SyncTarget target, List<SyncedFile> files) =>
        DomainExceptionsRenderer.Collect(model, target, files, RefusalCategories(model));
}
#pragma warning restore SA1402
