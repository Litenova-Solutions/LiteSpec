using System.Collections;
using System.Reflection;
using System.Runtime.Loader;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Support;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>Proves <c>litespec sync</c> renders aggregate transition matrices from the aggregate records.</summary>
public sealed class AggregateTransitionsSyncTests
{
    /// <summary>
    ///     A multi-state aggregate renders its states, every declared transition including
    ///     creation, the exact complement of its named triggers, and an IsAllowed check
    ///     over the same rows, compiled and run as generated code.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void MultiStateAggregateMatrixCompilesAndMatchesTheDeclaration()
    {
        var matrix = AggregateTransitionsRenderer.MatrixOf(
            "application",
            ["Draft", "Submitted", "Approved", "Rejected"],
            [
                new TransitionFact("-", "Draft", "create", ""),
                new TransitionFact("Draft", "Submitted", "submit", ""),
                new TransitionFact("Submitted", "Approved", "approve", ""),
                new TransitionFact("Submitted", "Rejected", "reject", ""),
            ]);
        var text = AggregateTransitionsRenderer.RenderDotnet(matrix, "App.Tests.Transitions");

        Assert.Contains("internal static class ApplicationTransitions", text);
        Assert.DoesNotContain("AppAggregateTransitions", text);
        Assert.Contains("internal static class Application", text);
        Assert.Contains("/// <implements>aggregate/application#transitions</implements>", text);
        Assert.DoesNotContain("public static class", text, StringComparison.Ordinal);
        Assert.Contains("public static readonly IReadOnlyList<string> States = [\"draft\", \"submitted\", \"approved\", \"rejected\"];", text);
        Assert.Contains("(\"-\", \"draft\", \"create\"),", text);
        Assert.DoesNotContain("using Xunit;", text, StringComparison.Ordinal);
        Assert.DoesNotContain("TheoryData", text, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', text);

        var type = CompileMatrix(text, "App.Tests.Transitions.ApplicationTransitions");

        Assert.Equal(["draft", "submitted", "approved", "rejected"], StatesOf(type));
        Assert.Equal(
            [
                ("-", "draft", "create"),
                ("draft", "submitted", "submit"),
                ("submitted", "approved", "approve"),
                ("submitted", "rejected", "reject"),
            ],
            RowsOf(type, "AllowedTransitions"));
        Assert.Equal(
            [
                ("submitted", "", "submit"),
                ("approved", "", "submit"),
                ("rejected", "", "submit"),
                ("draft", "", "approve"),
                ("approved", "", "approve"),
                ("rejected", "", "approve"),
                ("draft", "", "reject"),
                ("approved", "", "reject"),
                ("rejected", "", "reject"),
            ],
            RowsOf(type, "DisallowedTransitions"));

        Assert.True(IsAllowed(type, "-", "draft", "create"));
        Assert.True(IsAllowed(type, "draft", "submitted", "submit"));
        Assert.False(IsAllowed(type, "approved", "submitted", "submit"));
        Assert.False(IsAllowed(type, "draft", "approved", "approve"));
        Assert.False(IsAllowed(type, "approved", "", "submit"));
        Assert.True(IsAllowed(type, "draft", "", "submit"));
        Assert.True(IsAllowed(type, "submitted", "approved", null));
        Assert.False(IsAllowed(type, "submitted", "approved", ""));
    }

    /// <summary>
    ///     A single-state aggregate with creation and self transitions renders an empty
    ///     disallowed matrix and compiles cleanly.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SingleStateAggregateWithSelfTransitionsDisallowsNothing()
    {
        var matrix = AggregateTransitionsRenderer.MatrixOf(
            "loan",
            ["Active"],
            [
                new TransitionFact("-", "Active", "create", ""),
                new TransitionFact("Active", "Active", "", ""),
                new TransitionFact("Active", "Active", "refresh", ""),
            ]);
        var text = AggregateTransitionsRenderer.RenderDotnet(matrix, "Library.Lending.Tests.Transitions");

        var type = CompileMatrix(text, "Library.Lending.Tests.Transitions.LoanTransitions");

        Assert.Equal(["active"], StatesOf(type));
        Assert.Equal(
            [
                ("-", "active", "create"),
                ("active", "active", ""),
                ("active", "active", "refresh"),
            ],
            RowsOf(type, "AllowedTransitions"));
        Assert.Empty(RowsOf(type, "DisallowedTransitions"));
        Assert.True(IsAllowed(type, "active", "active", ""));
        Assert.True(IsAllowed(type, "active", "active", "refresh"));
        Assert.False(IsAllowed(type, "active", "active", "submit"));
    }

    /// <summary>
    ///     A transition that names no trigger disallows every state that does not reach
    ///     its target without a trigger, and state texts render as kebab-case codes.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void UnnamedTransitionDisallowsStatesThatCannotReachItsTarget()
    {
        var matrix = AggregateTransitionsRenderer.MatrixOf(
            "loan",
            ["Active", "Returned", "Overdue"],
            [
                new TransitionFact("-", "Active", "use-case/lending.borrow-copy", ""),
                new TransitionFact("Active", "Overdue", "", ""),
                new TransitionFact("Active", "Returned", "use-case/lending.return-copy", ""),
                new TransitionFact("Overdue", "Returned", "use-case/lending.return-copy", ""),
            ]);

        Assert.Equal(["active", "returned", "overdue"], matrix.States);
        Assert.Equal(
            [
                new AggregateTransitionsRenderer.Row("-", "active", "use-case/lending.borrow-copy"),
                new AggregateTransitionsRenderer.Row("active", "overdue", ""),
                new AggregateTransitionsRenderer.Row("active", "returned", "use-case/lending.return-copy"),
                new AggregateTransitionsRenderer.Row("overdue", "returned", "use-case/lending.return-copy"),
            ],
            matrix.Allowed);
        Assert.Equal(
            [
                new AggregateTransitionsRenderer.Row("returned", "", "use-case/lending.return-copy"),
                new AggregateTransitionsRenderer.Row("returned", "overdue", ""),
                new AggregateTransitionsRenderer.Row("overdue", "overdue", ""),
            ],
            matrix.Disallowed);
    }

    /// <summary>The rendered file parses with no diagnostics and compiles with no errors.</summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void GeneratedTransitionsParseAndCompileCleanly()
    {
        var matrix = AggregateTransitionsRenderer.MatrixOf(
            "copy",
            ["Available", "OnLoan"],
            [
                new TransitionFact("-", "Available", "register", ""),
                new TransitionFact("Available", "OnLoan", "", ""),
            ]);
        var text = AggregateTransitionsRenderer.RenderDotnet(matrix, "Library.Lending.Tests.Transitions");
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Empty(tree.GetDiagnostics(TestContext.Current.CancellationToken));
        _ = CompileMatrix(text, "Library.Lending.Tests.Transitions.CopyTransitions");
    }

    /// <summary>
    ///     Sync writes one transition matrix file per fixture aggregate beside its states,
    ///     reports drift with --check, and clears it on the next sync.
    /// </summary>
    /// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
    [Fact]
    public void SyncWritesTransitionMatrixFilesAndReportsDrift()
    {
        using var temp = ModelFixture.Prepare("small");
        RestoreOverdueLoanState(temp.Path);
        File.Delete(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain", "Loans", "States", "LoanTransitions.generated.cs"));
        var projectPath = Path.Combine(temp.Path, ".litespec", "project.yaml");
        File.WriteAllText(
            projectPath,
            File.ReadAllText(projectPath).Replace("name: Fixture Library", "name: Library", StringComparison.Ordinal));

        var result = TestCli.Run("sync", "--root", temp.Path);

        Assert.Equal(0, result.Status);

        var folder = Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Domain");
        var file = Path.Combine(folder, "Loans", "States", "LoanTransitions.generated.cs");
        var copyFile = Path.Combine(folder, "Copies", "States", "CopyTransitions.generated.cs");
        var holdFile = Path.Combine(folder, "Holds", "States", "HoldTransitions.generated.cs");
        Assert.True(File.Exists(file), "loan transition matrix file");
        Assert.True(File.Exists(copyFile), "copy transition matrix file");
        Assert.True(File.Exists(holdFile), "hold transition matrix file");
        Assert.False(File.Exists(Path.Combine(temp.Path, "apps", "api", "src", "Modules", "Library.Lending", "Generated", "AggregateTransitions.generated.cs")), "module generated transition matrix file");
        Assert.Equal(3, Directory.GetFiles(temp.Path, "*Transitions.generated.cs", SearchOption.AllDirectories).Length);

        var text = File.ReadAllText(file);
        Assert.Contains("namespace Library.Lending.Domain.Loans.States;", text);
        Assert.Contains("internal static class LoanTransitions", text);
        Assert.Contains("/// <implements>aggregate/lending.loan#transitions</implements>", text);
        Assert.DoesNotContain("LendingAggregateTransitions", text);
        Assert.Contains("internal static class CopyTransitions", File.ReadAllText(copyFile));
        Assert.Contains("internal static class HoldTransitions", File.ReadAllText(holdFile));
        Assert.Contains("public static readonly IReadOnlyList<string> States = [\"active\", \"returned\", \"overdue\"];", text);
        Assert.Contains("(\"-\", \"active\", \"use-case/lending.borrow-copy\"),", text);
        Assert.Contains("(\"returned\", \"\", \"use-case/lending.return-copy\"),", text);
        Assert.Contains("public static bool IsAllowed(string fromState, string toState, string? movedBy = null)", text);
        Assert.EndsWith("}\n", text);

        var again = TestCli.Run("sync", "--root", temp.Path);
        Assert.Equal(0, again.Status);
        Assert.Equal(text, File.ReadAllText(file));
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);

        File.AppendAllText(file, "// drift\n");
        Assert.NotEqual(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);

        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path).Status);
        Assert.Equal(text, File.ReadAllText(file));
        Assert.Equal(0, TestCli.Run("sync", "--root", temp.Path, "--check").Status);
    }

    /// <summary>Adds the overdue state and its transitions to the temp loan aggregate, which the small fixture no longer declares, so the guarded lifecycle under test exists.</summary>
    /// <param name="root">The prepared fixture folder.</param>
    private static void RestoreOverdueLoanState(string root)
    {
        var aggregate = Path.Combine(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        var text = File.ReadAllText(aggregate);
        Assert.Contains("- name: Returned\n  meaning: The copy came back.\n", text);
        Assert.Contains("- from: Active\n  to: Returned\n", text);
        text = text.Replace(
            "- name: Returned\n  meaning: The copy came back.\n",
            "- name: Returned\n  meaning: The copy came back.\n- name: Overdue\n  meaning: The loan passed its due date.\n",
            StringComparison.Ordinal);
        text = text.Replace(
            "- from: Active\n  to: Returned\n  movedBy: use-case/lending.return-copy\n",
            "- from: Active\n  to: Overdue\n- from: Active\n  to: Returned\n  movedBy: use-case/lending.return-copy\n- from: Overdue\n  to: Returned\n  movedBy: use-case/lending.return-copy\n",
            StringComparison.Ordinal);
        File.WriteAllText(aggregate, text);
    }

    /// <summary>Compiles the rendered file and loads one top-level matrix class from the result.</summary>
    /// <param name="text">The rendered C# file text.</param>
    /// <param name="typeName">The full name of the top-level matrix class.</param>
    /// <returns>The loaded matrix class.</returns>
    static Type CompileMatrix(string text, string typeName)
    {
        var tree = CSharpSyntaxTree.ParseText(text, cancellationToken: TestContext.Current.CancellationToken);
        var references = new List<MetadataReference>();

        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

        if (!string.IsNullOrEmpty(platformAssemblies))
        {
            foreach (var path in platformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }
        }

        references.Add(MetadataReference.CreateFromFile(typeof(TheoryData<string, string, string>).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            "AggregateTransitionsProbe",
            [tree],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var stream = new MemoryStream();
        var emit = compilation.Emit(stream);
        var errors = emit.Diagnostics
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(diagnostic => diagnostic.ToString())
            .ToList();
        Assert.True(emit.Success, string.Join("\n", errors));

        var context = new ProbeContext();
        var assembly = context.LoadFromStream(new MemoryStream(stream.ToArray()));

        return assembly.GetType(typeName)!;
    }

    /// <summary>Reads the States field of one compiled matrix class.</summary>
    /// <param name="type">The compiled matrix class.</param>
    /// <returns>The declared state codes.</returns>
    static IReadOnlyList<string> StatesOf(Type type) =>
        ((IEnumerable)type.GetField("States")!.GetValue(null)!).Cast<object>().Select(value => (string)value).ToList();

    /// <summary>Reads the rows one row list method of a compiled matrix class returns.</summary>
    /// <param name="type">The compiled matrix class.</param>
    /// <param name="method">The row list method name.</param>
    /// <returns>The rows as source, target, and trigger triples.</returns>
    static List<(string From, string To, string MovedBy)> RowsOf(Type type, string method)
    {
        var data = (IEnumerable)type.GetMethod(method)!.Invoke(null, null)!;
        var rows = new List<(string From, string To, string MovedBy)>();

        foreach (var item in data)
        {
            var tuple = (System.Runtime.CompilerServices.ITuple)item!;
            rows.Add(((string)tuple[0]!, (string)tuple[1]!, (string)tuple[2]!));
        }

        return rows;
    }

    /// <summary>Reads one IsAllowed answer of a compiled matrix class.</summary>
    /// <param name="type">The compiled matrix class.</param>
    /// <param name="fromState">The source state code.</param>
    /// <param name="toState">The target state code.</param>
    /// <param name="movedBy">The trigger, or null for any trigger.</param>
    /// <returns>True when the compiled class allows the movement.</returns>
    static bool IsAllowed(Type type, string fromState, string toState, string? movedBy) =>
        (bool)type.GetMethod("IsAllowed")!.Invoke(null, [fromState, toState, movedBy])!;

    /// <summary>
    ///     The load context of one compiled matrix: assemblies the probe does not find
    ///     beside the test run fall back to the default context.
    /// </summary>
    sealed class ProbeContext : AssemblyLoadContext
    {
        /// <summary>Initializes a new instance of the <see cref="ProbeContext"/> class.</summary>
        public ProbeContext()
            : base("AggregateTransitionsProbe", isCollectible: false)
        {
        }

        /// <summary>Loads one dependency from beside the test run or the xUnit assembly.</summary>
        /// <param name="assemblyName">The assembly to load.</param>
        /// <returns>The loaded assembly, or null for the default context.</returns>
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (Default.Assemblies.Any(loaded => string.Equals(loaded.GetName().Name, assemblyName.Name, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            var directories = new[]
            {
                AppContext.BaseDirectory,
                Path.GetDirectoryName(typeof(TheoryData<string, string, string>).Assembly.Location)!,
            };

            foreach (var directory in directories)
            {
                var path = Path.Combine(directory, assemblyName.Name + ".dll");

                if (File.Exists(path))
                {
                    return LoadFromAssemblyPath(path);
                }
            }

            return null;
        }
    }
}

