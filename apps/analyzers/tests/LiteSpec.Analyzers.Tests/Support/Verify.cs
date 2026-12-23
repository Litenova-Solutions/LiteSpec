using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace LiteSpec.Analyzers.Tests.Support;

/// <summary>
///     Runs one analyzer over C# sources and compares its diagnostics with the spans the
///     sources mark. A marked span reads <c>{|LS1002:Status|}</c>: the diagnostic ID, then
///     the exact text the diagnostic must cover. A span may name its severity:
///     <c>{|LS5004:Warning:use-case/spending.submit-expense|}</c>.
/// </summary>
internal static partial class Verify
{
    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    /// <summary>A referenced assembly the main compilation reads as metadata, built from sources and emitted to an in-memory image, or to a file when an emit path is stated so a rule can read the assembly's folder.</summary>
    /// <param name="AssemblyName">The assembly name.</param>
    /// <param name="Files">The source files, each with its path and text. Referenced sources carry no marked spans.</param>
    /// <param name="ReferenceNames">The names of earlier assemblies this one references, or null for none.</param>
    /// <param name="EmitPath">The file path the emitted image is written to, or null to keep the image in memory.</param>
    internal sealed record ReferencedAssembly(
        string AssemblyName,
        IReadOnlyList<(string Path, string Source)> Files,
        IReadOnlyList<string>? ReferenceNames = null,
        string? EmitPath = null);

    /// <summary>Asserts the analyzer reports exactly the marked spans in one file.</summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="path">The file path, whose layer folder places the file, such as Shop.Spending/Domain/Source.cs.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="outputKind">The output kind of the compilation.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static Task AnalyzerAsync<TAnalyzer>(
        string source,
        string assemblyName = "Shop.Spending",
        string path = "Source.cs",
        bool documentationFile = true,
        OutputKind outputKind = OutputKind.DynamicallyLinkedLibrary)
        where TAnalyzer : DiagnosticAnalyzer, new() =>
        AnalyzerAsync<TAnalyzer>([(path, source)], assemblyName, documentationFile, outputKind);

    /// <summary>
    ///     Asserts the analyzer reports exactly the marked spans across several files.
    ///     <paramref name="documentationFile"/> false parses as a build without a documentation
    ///     file does, where <c>///</c> lines are ordinary comments.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="outputKind">The output kind of the compilation.</param>
    /// <param name="preprocessorSymbols">The preprocessor symbols the sources parse with, such as DEBUG, or null for none.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static Task AnalyzerAsync<TAnalyzer>(
        IReadOnlyList<(string Path, string Source)> files,
        string assemblyName = "Shop.Spending",
        bool documentationFile = true,
        OutputKind outputKind = OutputKind.DynamicallyLinkedLibrary,
        IReadOnlyList<string>? preprocessorSymbols = null)
        where TAnalyzer : DiagnosticAnalyzer, new() =>
        AnalyzerWithRecordsAsync<TAnalyzer>(files, [], assemblyName, documentationFile, null, outputKind, preprocessorSymbols);

    /// <summary>
    ///     Asserts the analyzer reports exactly the marked spans with the additional files
    ///     in reach: the project file and the record pages. <paramref name="editorconfig"/>
    ///     carries <c>dotnet_diagnostic</c> severity lines the analyzer config answers.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="editorconfig">The editorconfig text with diagnostic severity lines, or null for none.</param>
    /// <param name="outputKind">The output kind of the compilation.</param>
    /// <param name="preprocessorSymbols">The preprocessor symbols the sources parse with, such as DEBUG, or null for none.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static Task AnalyzerWithRecordsAsync<TAnalyzer>(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<(string Path, string Source)> additionalFiles,
        string assemblyName = "Shop.Spending",
        bool documentationFile = true,
        string? editorconfig = null,
        OutputKind outputKind = OutputKind.DynamicallyLinkedLibrary,
        IReadOnlyList<string>? preprocessorSymbols = null)
        where TAnalyzer : DiagnosticAnalyzer, new() =>
        RunAnalyzerAsync<TAnalyzer>(files, References, additionalFiles, assemblyName, documentationFile, editorconfig, outputKind, preprocessorSymbols);

    /// <summary>
    ///     Asserts the analyzer reports exactly the marked spans with the referenced assemblies
    ///     in reach as metadata: each entry compiles from its sources and is emitted to an
    ///     in-memory image, referencing the base class library and the earlier entries its
    ///     <see cref="ReferencedAssembly.ReferenceNames"/> names. The main compilation
    ///     references every entry. Referenced sources carry no marked spans.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="referencedAssemblies">The referenced assemblies in dependency order.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="outputKind">The output kind of the compilation.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static Task AnalyzerWithMetadataAsync<TAnalyzer>(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<ReferencedAssembly> referencedAssemblies,
        string assemblyName = "Shop.Spending",
        bool documentationFile = true,
        OutputKind outputKind = OutputKind.DynamicallyLinkedLibrary)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        var images = new Dictionary<string, MetadataReference>(StringComparer.Ordinal);
        foreach (var referenced in referencedAssemblies)
        {
            var referencedTrees = referenced.Files
                .Select(file => ParseTree(file.Path, file.Source, documentationFile, preprocessorSymbols: null))
                .ToList();
            var referencedReferences = References.Concat(
                (referenced.ReferenceNames ?? []).Select(name =>
                {
                    Assert.True(images.TryGetValue(name, out var image), $"No earlier assembly names '{name}'.");
                    return image!;
                })).ToImmutableArray();
            var referencedCompilation = CSharpCompilation.Create(
                referenced.AssemblyName,
                referencedTrees,
                referencedReferences,
                new CSharpCompilationOptions(outputKind, nullableContextOptions: NullableContextOptions.Enable));

            var referencedErrors = referencedCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            Assert.True(referencedErrors.Count == 0, "The referenced source does not compile:\n" + string.Join("\n", referencedErrors));

            using var stream = new MemoryStream();
            var emitted = referencedCompilation.Emit(stream);
            Assert.True(emitted.Success, "The referenced source does not emit:\n" + string.Join("\n", emitted.Diagnostics));

            if (referenced.EmitPath is { } emitPath)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(emitPath)!);
                File.WriteAllBytes(emitPath, stream.ToArray());
                images[referenced.AssemblyName] = MetadataReference.CreateFromFile(emitPath);
            }
            else
            {
                images[referenced.AssemblyName] = MetadataReference.CreateFromImage(stream.ToArray());
            }
        }

        return RunAnalyzerAsync<TAnalyzer>(
            files,
            References.AddRange(images.Values),
            [],
            assemblyName,
            documentationFile,
            editorconfig: null,
            outputKind,
            preprocessorSymbols: null);
    }

    /// <summary>
    ///     Asserts the analyzer reports exactly the marked spans over one compilation with
    ///     the references in reach.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="references">The metadata references the compilation reads.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="editorconfig">The editorconfig text with diagnostic severity lines, or null for none.</param>
    /// <param name="outputKind">The output kind of the compilation.</param>
    /// <param name="preprocessorSymbols">The preprocessor symbols the sources parse with, such as DEBUG, or null for none.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    private static async Task RunAnalyzerAsync<TAnalyzer>(
        IReadOnlyList<(string Path, string Source)> files,
        ImmutableArray<MetadataReference> references,
        IReadOnlyList<(string Path, string Source)> additionalFiles,
        string assemblyName,
        bool documentationFile,
        string? editorconfig,
        OutputKind outputKind,
        IReadOnlyList<string>? preprocessorSymbols)
        where TAnalyzer : DiagnosticAnalyzer, new()
    {
        var expected = new List<string>();
        var trees = new List<SyntaxTree>();
        var withSeverity = files.Any(file => DeclaresSeverity(file.Source));
        foreach (var (path, marked) in files)
        {
            var (text, spans) = ParseMarkup(marked);
            var tree = ParseTree(path, text, documentationFile, preprocessorSymbols);
            trees.Add(tree);
            expected.AddRange(spans.Select(span => Describe(span.Id, span.Severity, tree.GetLineSpan(span.Span), withSeverity)));
        }

        var compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            references,
            new CSharpCompilationOptions(outputKind, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions(CompilerSeverities(editorconfig)));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var additional = additionalFiles
            .Select(file => (AdditionalText)new TestAdditionalText(file.Path, file.Source))
            .ToImmutableArray();
        var options = new AnalyzerOptions(additional, new GlobalOptionsProvider(editorconfig));
        var diagnostics = await compilation
            .WithAnalyzers([new TAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);

        var actual = diagnostics
            .Select(d => Describe(d.Id, d.Severity.ToString(), d.Location.GetLineSpan(), withSeverity))
            .ToList();
        expected.Sort(StringComparer.Ordinal);
        actual.Sort(StringComparer.Ordinal);
        Assert.Equal(expected, actual);
    }

    /// <summary>
    ///     Asserts the code fix turns the source into the fixed source: the analyzer's first
    ///     diagnostic in the source, the fix action titled <paramref name="actionTitle"/>
    ///     (or the only action), applied once.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFix">The code fix provider under test.</typeparam>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <param name="fixedSource">The expected source text after the fix applies.</param>
    /// <param name="actionTitle">The title of the fix action to apply, or null to use the only action.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="path">The file path, whose layer folder places the file, such as Shop.Spending/Domain/Source.cs.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="expectedActionCount">The number of fix actions the provider must offer, or null to skip the count.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static Task CodeFixAsync<TAnalyzer, TFix>(
        string source,
        string fixedSource,
        string? actionTitle = null,
        IReadOnlyList<(string Path, string Source)>? additionalFiles = null,
        string assemblyName = "Shop.Spending",
        string path = "Source.cs",
        bool documentationFile = true,
        int? expectedActionCount = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFix : CodeFixProvider, new() =>
        CodeFixFilesAsync<TAnalyzer, TFix>(
            [(path, source)], [(path, fixedSource)], actionTitle,
            additionalFiles, assemblyName, documentationFile, expectedActionCount);

    /// <summary>
    ///     Asserts the code fix turns the sources into the fixed sources, applying the
    ///     titled action (or the only action) to the first diagnostic.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFix">The code fix provider under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="fixedFiles">The expected files after the fix applies, each with its path and text.</param>
    /// <param name="actionTitle">The title of the fix action to apply, or null to use the only action.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="expectedActionCount">The number of fix actions the provider must offer, or null to skip the count.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static async Task CodeFixFilesAsync<TAnalyzer, TFix>(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<(string Path, string Source)> fixedFiles,
        string? actionTitle,
        IReadOnlyList<(string Path, string Source)>? additionalFiles,
        string assemblyName = "Shop.Spending",
        bool documentationFile = true,
        int? expectedActionCount = null)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFix : CodeFixProvider, new()
    {
        using var workspace = TestWorkspace(files, additionalFiles ?? [], assemblyName, documentationFile);
        var project = workspace.CurrentSolution.Projects.Single();
        var compilation = await project.GetCompilationAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(compilation);

        var errors = compilation!.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The test source does not compile:\n" + string.Join("\n", errors));

        var options = new AnalyzerOptions(
            (additionalFiles ?? []).Select(file => (AdditionalText)new TestAdditionalText(file.Path, file.Source)).ToImmutableArray(),
            new GlobalOptionsProvider(null));
        var diagnostics = (await compilation
            .WithAnalyzers([new TAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken))
            .Where(d => d.Location.IsInSource)
            .ToList();
        Assert.NotEmpty(diagnostics);

        var provider = new TFix();
        var diagnostic = diagnostics.First(d => provider.FixableDiagnosticIds.Contains(d.Id));
        var document = project.Solution.GetDocument(diagnostic.Location.SourceTree);
        Assert.NotNull(document);

        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(
            document!, diagnostic, (action, _) => actions.Add(action), TestContext.Current.CancellationToken));
        Assert.NotEmpty(actions);

        if (expectedActionCount is not null)
        {
            Assert.Equal(expectedActionCount, actions.Count);
        }

        var action = actionTitle is null ? actions.Single() : actions.Single(a => a.Title == actionTitle);

        var changed = await ApplyAsync(action, TestContext.Current.CancellationToken);
        var expected = fixedFiles.ToDictionary(file => file.Path, file => file.Source, StringComparer.Ordinal);

        foreach (var file in files)
        {
            var changedDocument = changed.GetDocumentIdsWithFilePath(file.Path)
                    .Select(changed.GetDocument)
                    .FirstOrDefault(found => found is not null)
                ?? changed.Projects.SelectMany(project => project.Documents)
                    .First(found => found.Name == Path.GetFileName(file.Path));
            var changedText = await changedDocument.GetTextAsync(TestContext.Current.CancellationToken);
            Assert.True(expected.TryGetValue(file.Path, out var fixedSource), $"No fixed source for {file.Path}.");
            Assert.Equal(fixedSource, changedText.ToString());
        }
    }

    /// <summary>
    ///     Asserts the code fix turns the source into the fixed source and the fixed
    ///     compilation has no errors with the generator running: the target relies on
    ///     the generated attribute, with no stub in the test source.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFix">The code fix provider under test.</typeparam>
    /// <param name="source">The C# source text to run the analyzer over.</param>
    /// <param name="fixedSource">The expected source text after the fix applies.</param>
    /// <param name="actionTitle">The title of the fix action to apply, or null to use the only action.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="path">The file path, whose layer folder places the file, such as Shop.Spending/Domain/Source.cs.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static async Task CodeFixWithGeneratorAsync<TAnalyzer, TFix>(
        string source,
        string fixedSource,
        string? actionTitle,
        IReadOnlyList<(string Path, string Source)> additionalFiles,
        string assemblyName = "Shop.Spending",
        string path = "Source.cs")
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFix : CodeFixProvider, new()
    {
        await CodeFixFilesAsync<TAnalyzer, TFix>(
            [(path, source)], [(path, fixedSource)], actionTitle,
            additionalFiles, assemblyName);

        using var workspace = TestWorkspace([(path, fixedSource)], additionalFiles, assemblyName, true);
        var project = workspace.CurrentSolution.Projects.Single();
        var compilation = await project.GetCompilationAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(compilation);

        var driver = GeneratorVerify.CreateDriver(
            additionalFiles.Select(file => (file.Path, file.Source)).ToList());
        var result = GeneratorVerify.RunToResult(driver, compilation!);
        var errors = compilation!.AddSyntaxTrees(result.GeneratedTrees).GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, "The fixed source does not compile with the generator:\n" + string.Join("\n", errors));
    }

    /// <summary>Reads the fix action titles in the order the provider offers them.</summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFix">The code fix provider under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <returns>A task whose result lists the fix action titles in the order the provider offers them.</returns>
    public static async Task<IReadOnlyList<string>> CodeFixActionTitlesAsync<TAnalyzer, TFix>(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<(string Path, string Source)> additionalFiles,
        string assemblyName = "Shop.Spending")
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFix : CodeFixProvider, new()
    {
        using var workspace = TestWorkspace(files, additionalFiles, assemblyName, true);
        var project = workspace.CurrentSolution.Projects.Single();
        var compilation = await project.GetCompilationAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(compilation);

        var options = new AnalyzerOptions(
            additionalFiles.Select(file => (AdditionalText)new TestAdditionalText(file.Path, file.Source)).ToImmutableArray(),
            new GlobalOptionsProvider(null));
        var diagnostics = (await compilation!
            .WithAnalyzers([new TAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken))
            .Where(d => d.Location.IsInSource)
            .ToList();
        Assert.NotEmpty(diagnostics);

        var provider = new TFix();
        var diagnostic = diagnostics.First(d => provider.FixableDiagnosticIds.Contains(d.Id));
        var document = project.Solution.GetDocument(diagnostic.Location.SourceTree);
        Assert.NotNull(document);

        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(
            document!, diagnostic, (action, _) => actions.Add(action), TestContext.Current.CancellationToken));

        return actions.Select(action => action.Title).ToList();
    }

    /// <summary>
    ///     Asserts Fix All turns the sources into the fixed sources across the solution,
    ///     applying the fix with the equivalence key.
    /// </summary>
    /// <typeparam name="TAnalyzer">The analyzer under test.</typeparam>
    /// <typeparam name="TFix">The code fix provider under test.</typeparam>
    /// <param name="files">The source files, each with its path and text.</param>
    /// <param name="fixedFiles">The expected files after the fix applies, each with its path and text.</param>
    /// <param name="additionalFiles">The additional files, each with its path and text.</param>
    /// <param name="equivalenceKey">The equivalence key that groups the fix under Fix All.</param>
    /// <param name="assemblyName">The assembly name the test source compiles under.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <returns>A task that completes when the assertion finishes.</returns>
    public static async Task CodeFixAllAsync<TAnalyzer, TFix>(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<(string Path, string Source)> fixedFiles,
        IReadOnlyList<(string Path, string Source)> additionalFiles,
        string equivalenceKey,
        string assemblyName = "Shop.Spending",
        bool documentationFile = true)
        where TAnalyzer : DiagnosticAnalyzer, new()
        where TFix : CodeFixProvider, new()
    {
        using var workspace = TestWorkspace(files, additionalFiles, assemblyName, documentationFile);
        var project = workspace.CurrentSolution.Projects.Single();
        var compilation = await project.GetCompilationAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(compilation);

        var options = new AnalyzerOptions(
            additionalFiles.Select(file => (AdditionalText)new TestAdditionalText(file.Path, file.Source)).ToImmutableArray(),
            new GlobalOptionsProvider(null));
        var diagnostics = (await compilation!
            .WithAnalyzers([new TAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken))
            .Where(d => d.Location.IsInSource)
            .ToList();

        var provider = new TFix();
        var fixAll = provider.GetFixAllProvider();
        Assert.NotNull(fixAll);

        var ids = provider.FixableDiagnosticIds.ToImmutableHashSet(StringComparer.Ordinal);
        var triggered = diagnostics.Where(d => ids.Contains(d.Id)).ToList();
        Assert.NotEmpty(triggered);

        var document = project.Solution.GetDocument(triggered[0].Location.SourceTree);
        Assert.NotNull(document);

        var fixAllContext = new FixAllContext(
            document!, provider, FixAllScope.Solution, equivalenceKey, ids, new FixedDiagnostics(triggered),
            TestContext.Current.CancellationToken);
        var action = await fixAll!.GetFixAsync(fixAllContext);
        Assert.NotNull(action);

        var changed = await ApplyAsync(action!, TestContext.Current.CancellationToken);
        var expected = fixedFiles.ToDictionary(file => file.Path, file => file.Source, StringComparer.Ordinal);

        foreach (var file in files)
        {
            var changedDocument = changed.GetDocumentIdsWithFilePath(file.Path)
                    .Select(changed.GetDocument)
                    .FirstOrDefault(found => found is not null)
                ?? changed.Projects.SelectMany(project => project.Documents)
                    .First(found => found.Name == Path.GetFileName(file.Path));
            var changedText = await changedDocument.GetTextAsync(TestContext.Current.CancellationToken);
            Assert.True(expected.TryGetValue(file.Path, out var fixedSource), $"No fixed source for {file.Path}.");
            Assert.Equal(fixedSource, changedText.ToString());
        }
    }

    private static AdhocWorkspace TestWorkspace(
        IReadOnlyList<(string Path, string Source)> files,
        IReadOnlyList<(string Path, string Source)> additionalFiles,
        string assemblyName,
        bool documentationFile)
    {
        var workspace = new AdhocWorkspace();
        var parseOptions = new CSharpParseOptions(
            LanguageVersion.Latest, documentationFile ? DocumentationMode.Parse : DocumentationMode.None);
        var project = workspace
            .AddProject(ProjectInfo.Create(
                ProjectId.CreateNewId(), VersionStamp.Create(), assemblyName, assemblyName,
                LanguageNames.CSharp, parseOptions: parseOptions))
            .WithCompilationOptions(new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .AddMetadataReferences(References);

        foreach (var (path, source) in files)
        {
            project = project.AddDocument(Path.GetFileName(path), SourceText.From(source, Encoding.UTF8), filePath: path).Project;
        }

        foreach (var (path, source) in additionalFiles)
        {
            project = project.AddAdditionalDocument(
                Path.GetFileName(path), SourceText.From(source, Encoding.UTF8), filePath: path).Project;
        }

        workspace.TryApplyChanges(project.Solution);
        return workspace;
    }

    private static async Task<Solution> ApplyAsync(CodeAction action, CancellationToken cancellationToken)
    {
        var operations = await action.GetOperationsAsync(cancellationToken);
        var applied = operations.OfType<ApplyChangesOperation>().Single();
        return applied.ChangedSolution;
    }

    private static string Describe(string id, string? severity, FileLinePositionSpan span, bool withSeverity)
    {
        var position = $"{span.Path}({span.StartLinePosition.Line + 1},{span.StartLinePosition.Character + 1})-({span.EndLinePosition.Line + 1},{span.EndLinePosition.Character + 1})";

        return withSeverity ? $"{id} {severity} {position}" : $"{id} {position}";
    }

    private static bool DeclaresSeverity(string marked)
    {
        foreach (Match match in Markup().Matches(marked))
        {
            if (SplitSeverity(match.Groups["text"].Value).Severity is not null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Parses one source text into a syntax tree at its path.</summary>
    /// <param name="path">The file path, whose layer folder places the file.</param>
    /// <param name="text">The C# source text to parse.</param>
    /// <param name="documentationFile">Whether the source parses with a documentation file, so doc comments parse as documentation.</param>
    /// <param name="preprocessorSymbols">The preprocessor symbols the source parses with, such as DEBUG, or null for none.</param>
    /// <returns>The syntax tree.</returns>
    private static SyntaxTree ParseTree(string path, string text, bool documentationFile, IReadOnlyList<string>? preprocessorSymbols)
    {
        var parseOptions = new CSharpParseOptions(
            LanguageVersion.Latest,
            documentationFile ? DocumentationMode.Parse : DocumentationMode.None,
            preprocessorSymbols: preprocessorSymbols);
        return CSharpSyntaxTree.ParseText(SourceText.From(text, Encoding.UTF8), parseOptions, path);
    }

    private static (string Text, List<(string Id, string? Severity, TextSpan Span)> Spans) ParseMarkup(string marked)
    {
        var text = new StringBuilder();
        var spans = new List<(string Id, string? Severity, TextSpan Span)>();
        var last = 0;
        foreach (Match match in Markup().Matches(marked))
        {
            text.Append(marked, last, match.Index - last);
            var start = text.Length;
            var (severity, content) = SplitSeverity(match.Groups["text"].Value);
            text.Append(content);
            spans.Add((match.Groups["id"].Value, severity, TextSpan.FromBounds(start, text.Length)));
            last = match.Index + match.Length;
        }

        text.Append(marked, last, marked.Length - last);
        return (text.ToString(), spans);
    }

    private static (string? Severity, string Content) SplitSeverity(string text)
    {
        foreach (var severity in new[] { "Error", "Warning", "Info", "Hidden" })
        {
            if (text.StartsWith(severity + ":", StringComparison.Ordinal))
            {
                return (severity, text.Substring(severity.Length + 1));
            }
        }

        return (null, text);
    }

    [GeneratedRegex(@"\{\|(?<id>LS\d{4}):(?<text>.*?)\|\}", RegexOptions.Singleline)]
    private static partial Regex Markup();

    /// <summary>The running .NET's own assemblies, enough to compile any BCL-only test source.</summary>
    /// <returns>The metadata references of the running .NET assemblies.</returns>
    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        return [.. paths
            .Where(path => Path.GetFileName(path) is var name
                && (name.StartsWith("System.", StringComparison.Ordinal) || name is "System.dll" or "netstandard.dll" or "mscorlib.dll"))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))];
    }

    /// <summary>
    ///     The rule severities an .editorconfig sets, as the compiler applies them to every reported
    ///     diagnostic, whatever severity the analyzer reported it with.
    /// </summary>
    /// <param name="editorconfig">The editorconfig text with diagnostic severity lines, or null for none.</param>
    /// <returns>The diagnostic severities by identifier.</returns>
    private static ImmutableDictionary<string, ReportDiagnostic> CompilerSeverities(string? editorconfig)
    {
        var severities = ImmutableDictionary.CreateBuilder<string, ReportDiagnostic>(StringComparer.OrdinalIgnoreCase);

        foreach (var line in (editorconfig ?? string.Empty).Split('\n'))
        {
            var match = Regex.Match(line.Trim(), @"^dotnet_diagnostic\.(?<id>[A-Za-z0-9]+)\.severity\s*=\s*(?<value>[a-z]+)");

            if (match.Success)
            {
                severities[match.Groups["id"].Value] = match.Groups["value"].Value switch
                {
                    "error" => ReportDiagnostic.Error,
                    "warning" => ReportDiagnostic.Warn,
                    "suggestion" => ReportDiagnostic.Info,
                    "silent" => ReportDiagnostic.Hidden,
                    "none" => ReportDiagnostic.Suppress,
                    _ => ReportDiagnostic.Default,
                };
            }
        }

        return severities.ToImmutable();
    }

    private sealed class GlobalOptionsProvider : AnalyzerConfigOptionsProvider
    {
        public GlobalOptionsProvider(string? editorconfig)
        {
            GlobalOptions = new Options(ParseEditorconfig(editorconfig ?? string.Empty));
        }

        public override AnalyzerConfigOptions GlobalOptions { get; }

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

        private static ImmutableDictionary<string, string> ParseEditorconfig(string editorconfig)
        {
            var severities = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var line in editorconfig.Split('\n'))
            {
                var trimmed = line.Trim().TrimEnd('\r');
                var key = "dotnet_diagnostic.";
                var infix = ".severity";

                if (trimmed.StartsWith(key, StringComparison.OrdinalIgnoreCase))
                {
                    var rest = trimmed.Substring(key.Length);
                    var dot = rest.IndexOf(infix, StringComparison.OrdinalIgnoreCase);

                    if (dot > 0)
                    {
                        var id = rest.Substring(0, dot).Trim();
                        var equals = rest.IndexOf('=', dot + infix.Length);

                        if (equals >= 0)
                        {
                            severities["dotnet_diagnostic." + id + ".severity"] = rest.Substring(equals + 1).Trim();
                        }
                    }
                }
            }

            return severities.ToImmutable();
        }

        private sealed class Options : AnalyzerConfigOptions
        {
            private readonly ImmutableDictionary<string, string> severities;

            public Options(ImmutableDictionary<string, string> severities)
            {
                this.severities = severities;
            }

            public override bool TryGetValue(string key, out string value)
            {
                if (severities.TryGetValue(key, out var severity))
                {
                    value = severity;
                    return true;
                }

                value = string.Empty;
                return false;
            }
        }
    }

    /// <summary>An additional file by path and text, for record pages and the project file.</summary>
    private sealed class TestAdditionalText : AdditionalText
    {
        private readonly SourceText text;

        public TestAdditionalText(string path, string source)
        {
            Path = path;
            text = SourceText.From(source, Encoding.UTF8);
        }

        public override string Path { get; }

        public override SourceText? GetText(CancellationToken cancellationToken = default) => text;
    }

    /// <summary>Hands a fix-all run the diagnostics the analyzer reported, per document or project.</summary>
    private sealed class FixedDiagnostics : FixAllContext.DiagnosticProvider
    {
        private readonly IReadOnlyList<Diagnostic> diagnostics;

        public FixedDiagnostics(IReadOnlyList<Diagnostic> diagnostics)
        {
            this.diagnostics = diagnostics;
        }

        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        {
            var tree = await document.GetSyntaxTreeAsync(cancellationToken);
            return diagnostics.Where(diagnostic => diagnostic.Location.SourceTree == tree).ToList();
        }

        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics.Where(diagnostic => !diagnostic.Location.IsInSource).ToList());

        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            Task.FromResult<IEnumerable<Diagnostic>>(diagnostics);
    }
}
