using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LiteSpec.Cli.Sync;

/// <summary>
///     Runs the blocking sync-plan self-check over rendered <c>*.generated.cs</c> files and
///     chunked <c>fuse check &lt;paths&gt; --brief</c> verification over generated C# files
///     written by <c>litespec sync --verify</c>.
/// </summary>
/// <follows>litespec/core/model#sync-record-determined-code-from-the-records</follows>
internal static class SyncVerifyRunner
{
    /// <summary>The default character budget per <c>fuse check</c> invocation to stay well below OS command-line limits.</summary>
    internal const int DefaultMaxCommandLength = 16_000;

    /// <summary>The program name invoked for post-sync verification.</summary>
    const string FuseProgram = "fuse";

    /// <summary>The longest time one <c>fuse check</c> invocation may run before it is killed and reported as failed.</summary>
    static readonly TimeSpan FuseTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Test hook replacing the real process runner inside <see cref="Verify"/> when no
    ///     explicit runner is given, so CLI end-to-end tests can inject a fake without a
    ///     <c>fuse</c> executable on PATH.
    /// </summary>
    internal static readonly AsyncLocal<ProcessRunner?> TestRunner = new();

    /// <summary>Delegate executing an external process for testability.</summary>
    /// <param name="fileName">The executable name to launch.</param>
    /// <param name="arguments">The argument list passed to the executable.</param>
    /// <param name="workingDirectory">The working directory for the process.</param>
    /// <returns>The exit code, standard output, and standard error.</returns>
    internal delegate (int ExitCode, string Stdout, string Stderr) ProcessRunner(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory);

    /// <summary>The outcome of running post-sync Fuse verification.</summary>
    /// <param name="Passed">True when verification passed or no generated C# files needed checking.</param>
    /// <param name="FuseUnavailable">True when the <c>fuse</c> executable could not be found on PATH.</param>
    /// <param name="ChunksRun">The number of <c>fuse check</c> invocations executed.</param>
    /// <param name="Output">Combined standard output across chunks.</param>
    /// <param name="Error">Combined standard error or diagnostic message across chunks.</param>
    internal sealed record Result(
        bool Passed,
        bool FuseUnavailable,
        int ChunksRun,
        string Output,
        string Error);

    /// <summary>The self-check code reported when a rendered file lacks the unified <c>// &lt;auto-generated/&gt;</c> header line.</summary>
    internal const string SelfCheckMissingHeaderCode = "missing-auto-generated-header";

    /// <summary>The self-check code reported when a rendered file lacks a <c>#nullable enable</c> directive.</summary>
    internal const string SelfCheckMissingNullableCode = "missing-nullable-enable";

    /// <summary>The self-check code reported when a rendered file declares a nested type.</summary>
    internal const string SelfCheckNestedTypeCode = "nested-type";

    /// <summary>The self-check code reported when a rendered file declares more than one top-level type.</summary>
    internal const string SelfCheckMultipleTopLevelTypesCode = "multiple-top-level-types";

    /// <summary>The self-check code reported when a rendered file's primary top-level type name differs from the file stem.</summary>
    internal const string SelfCheckPrimaryTypeNameCode = "primary-type-name-mismatch";

    /// <summary>The self-check code reported when a rendered file carries a placeholder <c>{TypeName}.</c> summary.</summary>
    internal const string SelfCheckPlaceholderSummaryCode = "placeholder-summary";

    /// <summary>The self-check code reported when a rendered file carries no trace mark.</summary>
    internal const string SelfCheckMissingTraceCode = "missing-trace-mark";

    /// <summary>The self-check code reported when a changed generated file cannot be read from disk during <see cref="Verify"/>.</summary>
    internal const string SelfCheckUnreadableFileCode = "unreadable-file";

    /// <summary>Matches one XML tag inside a documentation comment summary body.</summary>
    private static readonly Regex SummaryTagRegex = new("<[^>]+>", RegexOptions.Compiled);

    /// <summary>Runs the self-check over every rendered file and returns one error per violation, in file order. Files check in parallel into per-file slots and merge in file order, so the result matches the sequential pass exactly.</summary>
    /// <param name="files">The rendered files of one sync plan.</param>
    /// <param name="root">The optional consumer root used to report file paths relative to it.</param>
    /// <returns>The self-check errors, empty when every rendered generated file passes.</returns>
    internal static IReadOnlyList<string> SelfCheckFiles(IReadOnlyList<SyncPlan.SyncedFile> files, string? root = null)
    {
        ArgumentNullException.ThrowIfNull(files);

        var perFile = new IReadOnlyList<string>[files.Count];

        Parallel.For(
            0,
            files.Count,
            index =>
            {
                var file = files[index];
                perFile[index] = SelfCheckFile(DisplayPath(file.AbsolutePath, root), file.Content);
            });

        var errors = new List<string>();

        foreach (var fileErrors in perFile)
        {
            errors.AddRange(fileErrors);
        }

        return errors;
    }

    /// <summary>
    ///     Runs the blocking self-check over one rendered file: a <c>*.generated.cs</c> file must
    ///     contain the unified <c>// &lt;auto-generated/&gt;</c> header line and a
    ///     <c>#nullable enable</c> directive, declare zero nested types, carry no
    ///     <c>{TypeName}.</c> placeholder summary, and carry at least one
    ///     <c>&lt;implements&gt;</c>, <c>&lt;follows&gt;</c>, or <c>&lt;proves&gt;</c> trace mark.
    ///     Files that are not rendered generated C# files pass without errors.
    /// </summary>
    /// <param name="absolutePath">The rendered file path, used in error messages and to decide whether the file is a generated C# file.</param>
    /// <param name="content">The rendered file text.</param>
    /// <returns>The self-check errors for the file, empty when the file passes or is out of scope.</returns>
    internal static IReadOnlyList<string> SelfCheckFile(string absolutePath, string content)
    {
        ArgumentNullException.ThrowIfNull(absolutePath);
        ArgumentNullException.ThrowIfNull(content);

        if (!absolutePath.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var errors = new List<string>();
        var text = content.TrimStart('\uFEFF');
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        if (!lines.Any(line => string.Equals(line.Trim(), "// <auto-generated/>", StringComparison.Ordinal)))
        {
            errors.Add(SelfCheckError(
                SelfCheckMissingHeaderCode,
                absolutePath,
                "rendered file does not contain the unified '// <auto-generated/>' header line"));
        }

        if (!lines.Any(line => string.Equals(line.Trim(), "#nullable enable", StringComparison.Ordinal)))
        {
            errors.Add(SelfCheckError(
                SelfCheckMissingNullableCode,
                absolutePath,
                "rendered file does not contain a '#nullable enable' directive"));
        }

        var tree = CSharpSyntaxTree.ParseText(
            text,
            new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse)
                .WithPreprocessorSymbols("DEBUG"),
            path: absolutePath);
        var root = tree.GetCompilationUnitRoot();

        foreach (var declaration in root.DescendantNodes().OfType<MemberDeclarationSyntax>().OrderBy(node => node.SpanStart))
        {
            var isTypeDeclaration = declaration is TypeDeclarationSyntax or EnumDeclarationSyntax or DelegateDeclarationSyntax;

            if (isTypeDeclaration
                && declaration.Ancestors().Any(ancestor => ancestor is TypeDeclarationSyntax or EnumDeclarationSyntax or DelegateDeclarationSyntax))
            {
                var outerName = declaration.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault(ancestor => ancestor is TypeDeclarationSyntax or EnumDeclarationSyntax or DelegateDeclarationSyntax) is { } outer
                    ? TypeNameOf(outer)
                    : "unknown";
                errors.Add(SelfCheckError(
                    SelfCheckNestedTypeCode,
                    absolutePath,
                    $"nested type '{TypeNameOf(declaration)}' inside '{outerName}' is not allowed; hoist it to its own file"));
            }

            var summary = SummaryTextOf(declaration.GetLeadingTrivia());
            var declaredName = DeclaredNameOf(declaration);
            var enclosingTypeName = EnclosingTypeNameOf(declaration);

            if (summary is null)
            {
                if (isTypeDeclaration)
                {
                    errors.Add(SelfCheckError(
                        SelfCheckPlaceholderSummaryCode,
                        absolutePath,
                        $"type '{TypeNameOf(declaration)}' carries no summary"));
                }

                continue;
            }

            if (summary.Length == 0
                || IsNamePlaceholder(summary, declaredName)
                || IsNamePlaceholder(summary, enclosingTypeName))
            {
                var kind = isTypeDeclaration ? "type" : "member";
                var displayName = declaredName.Length > 0 ? declaredName : enclosingTypeName;
                errors.Add(SelfCheckError(
                    SelfCheckPlaceholderSummaryCode,
                    absolutePath,
                    $"{kind} '{displayName}' carries the placeholder summary '{summary}'"));
            }
        }

        if (!HasTraceMark(root))
        {
            errors.Add(SelfCheckError(
                SelfCheckMissingTraceCode,
                absolutePath,
                "rendered file carries no '<implements>', '<follows>', or '<proves>' trace mark"));
        }

        CheckTopLevelTypes(absolutePath, root, errors);

        return errors;
    }

    /// <summary>Checks that a rendered generated C# file declares at most one primary top-level type matching its file stem.</summary>
    /// <param name="absolutePath">The rendered file path.</param>
    /// <param name="root">The parsed compilation unit.</param>
    /// <param name="errors">The list collecting self-check errors.</param>
    private static void CheckTopLevelTypes(string absolutePath, CompilationUnitSyntax root, List<string> errors)
    {
        var fileName = Path.GetFileName(absolutePath);
        const string suffix = ".generated.cs";
        var expected = fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? fileName[..^suffix.Length]
            : string.Empty;

        if (expected.Length == 0)
        {
            return;
        }

        var topLevel = new List<(string Name, int Arity)>();
        foreach (var node in root.DescendantNodes())
        {
            if (node.Parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax))
            {
                continue;
            }

            if (node is BaseTypeDeclarationSyntax typeDeclaration)
            {
                if (typeDeclaration.Modifiers.Any(m => m.IsKind(SyntaxKind.FileKeyword)))
                {
                    continue;
                }

                var arity = typeDeclaration is TypeDeclarationSyntax parameterized
                    ? parameterized.TypeParameterList?.Parameters.Count ?? 0
                    : 0;
                var name = typeDeclaration.Identifier.ValueText;
                if (name.Length > 0 && !topLevel.Contains((name, arity)))
                {
                    topLevel.Add((name, arity));
                }
            }
            else if (node is DelegateDeclarationSyntax delegateDeclaration)
            {
                if (delegateDeclaration.Modifiers.Any(m => m.IsKind(SyntaxKind.FileKeyword)))
                {
                    continue;
                }

                var arity = delegateDeclaration.TypeParameterList?.Parameters.Count ?? 0;
                var name = delegateDeclaration.Identifier.ValueText;
                if (name.Length > 0 && !topLevel.Contains((name, arity)))
                {
                    topLevel.Add((name, arity));
                }
            }
        }

        if (topLevel.Count == 0)
        {
            return;
        }

        if (!string.Equals(topLevel[0].Name, expected, StringComparison.Ordinal))
        {
            errors.Add(SelfCheckError(
                SelfCheckPrimaryTypeNameCode,
                absolutePath,
                $"primary type '{topLevel[0].Name}' does not match generated file stem '{expected}'"));
        }

        for (var i = 1; i < topLevel.Count; i++)
        {
            errors.Add(SelfCheckError(
                SelfCheckMultipleTopLevelTypesCode,
                absolutePath,
                $"additional top-level type '{topLevel[i].Name}' is not allowed in '{fileName}'; hoist it to its own file"));
        }
    }

    /// <summary>The path reported for one rendered file: relative to the consumer root when both paths are rooted, otherwise the path as given.</summary>
    /// <param name="path">The rendered file path.</param>
    /// <param name="root">The optional consumer root.</param>
    /// <returns>The display path for self-check errors.</returns>
    private static string DisplayPath(string path, string? root)
    {
        if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(path) || !Path.IsPathRooted(root))
        {
            return path;
        }

        try
        {
            var relative = Path.GetRelativePath(root, path);
            return relative.StartsWith("..", StringComparison.Ordinal) ? path : relative;
        }
        catch (ArgumentException)
        {
            return path;
        }
    }

    /// <summary>Formats one self-check error with its stable code, the file path, and the violation detail.</summary>
    /// <param name="code">The self-check code.</param>
    /// <param name="path">The rendered file path.</param>
    /// <param name="detail">The violation detail.</param>
    /// <returns>The formatted self-check error.</returns>
    private static string SelfCheckError(string code, string path, string detail) =>
        $"sync-selfcheck:{code}: {path}: {detail}";

    /// <summary>The declared name of one type declaration.</summary>
    /// <param name="declaration">The type declaration.</param>
    /// <returns>The type name without any generic parameter list.</returns>
    private static string TypeNameOf(MemberDeclarationSyntax declaration) => declaration switch
    {
        TypeDeclarationSyntax type => type.Identifier.ValueText,
        EnumDeclarationSyntax enumeration => enumeration.Identifier.ValueText,
        DelegateDeclarationSyntax @delegate => @delegate.Identifier.ValueText,
        _ => string.Empty,
    };

    /// <summary>The name one member declaration declares, for placeholder summary checks on every member kind.</summary>
    /// <param name="declaration">The member declaration.</param>
    /// <returns>The declared name, or an empty string when the declaration carries no identifier of its own.</returns>
    private static string DeclaredNameOf(MemberDeclarationSyntax declaration) => declaration switch
    {
        TypeDeclarationSyntax type => type.Identifier.ValueText,
        EnumDeclarationSyntax enumeration => enumeration.Identifier.ValueText,
        DelegateDeclarationSyntax @delegate => @delegate.Identifier.ValueText,
        PropertyDeclarationSyntax property => property.Identifier.ValueText,
        MethodDeclarationSyntax method => method.Identifier.ValueText,
        ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
        DestructorDeclarationSyntax destructor => destructor.Identifier.ValueText,
        EnumMemberDeclarationSyntax member => member.Identifier.ValueText,
        EventDeclarationSyntax @event => @event.Identifier.ValueText,
        FieldDeclarationSyntax field => field.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? string.Empty,
        EventFieldDeclarationSyntax @eventField => @eventField.Declaration.Variables.FirstOrDefault()?.Identifier.ValueText ?? string.Empty,
        _ => string.Empty,
    };

    /// <summary>The name of the nearest enclosing type declaration of one member, when it stands inside one.</summary>
    /// <param name="declaration">The member declaration.</param>
    /// <returns>The enclosing type name, or an empty string at namespace level.</returns>
    private static string EnclosingTypeNameOf(MemberDeclarationSyntax declaration)
    {
        foreach (var ancestor in declaration.Ancestors())
        {
            if (ancestor is TypeDeclarationSyntax or EnumDeclarationSyntax or DelegateDeclarationSyntax)
            {
                return TypeNameOf((MemberDeclarationSyntax)ancestor);
            }
        }

        return string.Empty;
    }

    /// <summary>Whether one summary text is nothing but the given name, with or without its closing period.</summary>
    /// <param name="summary">The normalized summary text.</param>
    /// <param name="name">The candidate placeholder name.</param>
    /// <returns>True when the summary is the bare name or the name with a period.</returns>
    private static bool IsNamePlaceholder(string summary, string name) =>
        name.Length > 0
        && (string.Equals(summary, name, StringComparison.Ordinal)
            || string.Equals(summary, name + ".", StringComparison.Ordinal));

    /// <summary>Whether the documentation comments of one syntax tree carry at least one trace mark.</summary>
    /// <param name="root">The compilation unit root.</param>
    /// <returns>True when a doc comment holds an implements, follows, or proves element.</returns>
    private static bool HasTraceMark(CompilationUnitSyntax root)
    {
        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
            {
                var text = trivia.ToFullString();
                if (text.Contains("<implements>", StringComparison.Ordinal)
                    || text.Contains("<follows>", StringComparison.Ordinal)
                    || text.Contains("<proves>", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The normalized summary text of one declaration doc comment, or null when the comment holds no summary element.</summary>
    /// <param name="leadingTrivia">The leading trivia of the declaration.</param>
    /// <returns>The summary text with tags removed and whitespace collapsed, or null.</returns>
    private static string? SummaryTextOf(SyntaxTriviaList leadingTrivia)
    {
        var documentation = DocumentationTextOf(leadingTrivia);
        var open = documentation.IndexOf("<summary>", StringComparison.OrdinalIgnoreCase);

        if (open < 0)
        {
            return null;
        }

        var bodyStart = open + "<summary>".Length;
        var close = documentation.IndexOf("</summary>", bodyStart, StringComparison.OrdinalIgnoreCase);

        if (close < 0)
        {
            return null;
        }

        var inner = documentation[bodyStart..close];
        inner = SummaryTagRegex.Replace(inner, " ");
        return string.Join(' ', inner.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The plain text of the documentation comments in one trivia list, with comment markers removed.</summary>
    /// <param name="triviaList">The trivia to read.</param>
    /// <returns>The documentation comment text, one comment block per line group.</returns>
    private static string DocumentationTextOf(IEnumerable<SyntaxTrivia> triviaList)
    {
        var builder = new StringBuilder();

        foreach (var trivia in triviaList)
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                && !trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)
                && !trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                continue;
            }

            var text = trivia.ToFullString().Trim();

            if (text.StartsWith("///", StringComparison.Ordinal))
            {
                foreach (var line in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
                {
                    var trimmed = line.TrimStart();
                    builder.Append(trimmed.StartsWith("///", StringComparison.Ordinal) ? trimmed[3..] : trimmed.TrimStart('*'));
                    builder.Append('\n');
                }
            }
            else if (text.StartsWith("/**", StringComparison.Ordinal) || text.StartsWith("/*", StringComparison.Ordinal))
            {
                var body = text.StartsWith("/**", StringComparison.Ordinal) ? text[3..] : text[2..];

                if (body.EndsWith("*/", StringComparison.Ordinal))
                {
                    body = body[..^2];
                }

                foreach (var line in body.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
                {
                    builder.Append(line.Trim().TrimStart('*'));
                    builder.Append('\n');
                }
            }
        }

        return builder.ToString();
    }

    /// <summary>Runs the self-check over the changed generated files that stand on disk, in path order.</summary>
    /// <param name="root">The consumer repository root directory.</param>
    /// <param name="paths">The changed C# paths, relative to root or absolute.</param>
    /// <returns>The self-check errors; a changed generated file that does not stand on disk is skipped.</returns>
    private static List<string> SelfCheckChangedFiles(string root, IReadOnlyList<string> paths)
    {
        var errors = new List<string>();

        foreach (var path in paths)
        {
            if (!path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fullPath = Path.IsPathRooted(path) ? path : Path.Combine(root, path);

            if (!File.Exists(fullPath))
            {
                continue;
            }

            string text;

            try
            {
                text = File.ReadAllText(fullPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                errors.Add(SelfCheckError(SelfCheckUnreadableFileCode, path, exception.Message));
                continue;
            }

            errors.AddRange(SelfCheckFile(path, text));
        }

        return errors;
    }

    /// <summary>
    ///     Verifies changed generated C# files: first the blocking self-check over the changed
    ///     <c>*.generated.cs</c> files that stand on disk, then chunked <c>fuse check --brief</c>.
    ///     A self-check failure fails verification without starting the fuse program.
    /// </summary>
    /// <param name="root">The consumer repository root directory.</param>
    /// <param name="changedCsFiles">The changed or newly written C# file paths (relative to root or absolute).</param>
    /// <param name="runner">Optional custom process runner for tests.</param>
    /// <param name="maxCommandLength">Maximum argument length per chunk invocation.</param>
    /// <returns>The verification result.</returns>
    internal static Result Verify(
        string root,
        IReadOnlyList<string> changedCsFiles,
        ProcessRunner? runner = null,
        int maxCommandLength = DefaultMaxCommandLength)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(changedCsFiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCommandLength);

        var paths = ChangedCsPaths(changedCsFiles);

        if (paths.Count == 0)
        {
            return new Result(Passed: true, FuseUnavailable: false, ChunksRun: 0, Output: string.Empty, Error: string.Empty);
        }

        var selfCheckErrors = SelfCheckChangedFiles(root, paths);

        if (selfCheckErrors.Count > 0)
        {
            return new Result(
                Passed: false,
                FuseUnavailable: false,
                ChunksRun: 0,
                Output: string.Empty,
                Error: string.Join("\n", selfCheckErrors));
        }

        var run = runner ?? TestRunner.Value ?? DefaultRunner;
        var chunks = ChunkPaths(paths, maxCommandLength);
        var output = new StringBuilder();
        var error = new StringBuilder();
        var chunksRun = 0;
        var passed = true;

        foreach (var chunk in chunks)
        {
            chunksRun++;

            (int ExitCode, string Stdout, string Stderr) invocation;
            try
            {
                invocation = run(FuseProgram, ChunkArguments(chunk), root);
            }
            catch (Exception exception) when (exception is Win32Exception or FileNotFoundException)
            {
                AppendBlock(error, UnavailableMessage(exception));
                return new Result(
                    Passed: false,
                    FuseUnavailable: true,
                    ChunksRun: chunksRun,
                    Output: output.ToString(),
                    Error: error.ToString());
            }

            AppendBlock(output, invocation.Stdout);
            AppendBlock(error, invocation.Stderr);

            if (invocation.ExitCode != 0)
            {
                passed = false;
            }
        }

        return new Result(
            Passed: passed,
            FuseUnavailable: false,
            ChunksRun: chunksRun,
            Output: output.ToString(),
            Error: error.ToString());
    }

    /// <summary>The distinct C# paths in input order, with blank and non-C# entries dropped.</summary>
    /// <param name="changedCsFiles">The changed or newly written file paths.</param>
    /// <returns>The C# paths to verify.</returns>
    static List<string> ChangedCsPaths(IReadOnlyList<string> changedCsFiles)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in changedCsFiles)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                continue;
            }

            var path = entry.Trim();

            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (seen.Add(path))
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    /// <summary>
    ///     Splits paths into chunks whose <c>fuse check &lt;paths&gt; --brief</c> command line
    ///     fits the budget. A single path longer than the budget still forms a chunk alone,
    ///     because a path cannot be split across invocations.
    /// </summary>
    /// <param name="paths">The C# paths to verify, in order.</param>
    /// <param name="maxCommandLength">Maximum command-line length per invocation.</param>
    /// <returns>The path chunks, in order.</returns>
    static List<List<string>> ChunkPaths(IReadOnlyList<string> paths, int maxCommandLength)
    {
        var overhead = FuseProgram.Length + 1 + "check".Length + 1 + "--brief".Length;
        var chunks = new List<List<string>>();
        var current = new List<string>();
        var currentLength = overhead;

        foreach (var path in paths)
        {
            var cost = 1 + QuotedLength(path);

            if (current.Count > 0 && currentLength + cost > maxCommandLength)
            {
                chunks.Add(current);
                current = [];
                currentLength = overhead;
            }

            current.Add(path);
            currentLength += cost;
        }

        if (current.Count > 0)
        {
            chunks.Add(current);
        }

        return chunks;
    }

    /// <summary>The length of a path as it appears on a command line, with quotes when it holds a space or a quote.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The command-line length of the path.</returns>
    static int QuotedLength(string path) =>
        path.Length + (path.Contains(' ') || path.Contains('"') ? 2 : 0);

    /// <summary>The <c>fuse check</c> arguments for one chunk: the chunk paths between <c>check</c> and <c>--brief</c>.</summary>
    /// <param name="chunk">The paths in the chunk.</param>
    /// <returns>The argument list for one invocation.</returns>
    static List<string> ChunkArguments(IReadOnlyList<string> chunk)
    {
        var arguments = new List<string> { "check" };
        arguments.AddRange(chunk);
        arguments.Add("--brief");
        return arguments;
    }

    /// <summary>
    ///     Diagnostic reported when the <c>fuse</c> program could not be started, naming the
    ///     manual command that verifies the changed files instead.
    /// </summary>
    /// <param name="exception">The start failure reported by the process runner.</param>
    /// <returns>The diagnostic message.</returns>
    static string UnavailableMessage(Exception exception)
    {
        const string message = "fuse is not available on PATH, so post-sync verification did not run. "
            + "Install fuse, then run 'fuse check <changed-files> --brief' on the changed files manually.";
        var detail = exception.Message.Trim();
        return detail.Length == 0 ? message : $"{message} ({detail})";
    }

    /// <summary>Appends one chunk output block, starting it on a new line when another block precedes it.</summary>
    /// <param name="buffer">The accumulated output.</param>
    /// <param name="text">The chunk output to append, or null.</param>
    static void AppendBlock(StringBuilder buffer, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (buffer.Length > 0 && buffer[^1] != '\n')
        {
            buffer.Append('\n');
        }

        buffer.Append(text);
    }

    /// <summary>
    ///     Runs the real <c>fuse</c> program through the shared process runner. The shared
    ///     runner reports a missing program as exit code 1 with an <c>is not available</c>
    ///     message instead of throwing, so that message is raised here as a
    ///     <see cref="Win32Exception"/> and reported by <see cref="Verify"/> as unavailable.
    /// </summary>
    /// <param name="fileName">The executable name to launch.</param>
    /// <param name="arguments">The argument list passed to the executable.</param>
    /// <param name="workingDirectory">The working directory for the process.</param>
    /// <returns>The exit code, standard output, and standard error.</returns>
    static (int ExitCode, string Stdout, string Stderr) DefaultRunner(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory)
    {
        var result = LiteSpec.Cli.Model.ProcessRunner.Capture(fileName, arguments, workingDirectory, FuseTimeout);

        if (result.Status != 0
            && string.Equals(result.Error.Trim(), $"{fileName} is not available.", StringComparison.Ordinal))
        {
            throw new Win32Exception($"The program '{fileName}' could not be started.");
        }

        return (result.Status, result.Stdout, result.Error);
    }
}
