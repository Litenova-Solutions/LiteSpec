using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.Implementation.Placement;
using LiteSpec.Cli.Model.Readers.Dotnet;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Model;

namespace LiteSpec.Cli.Scaffold;

/// <summary>
///     Renders the test files <c>litespec scaffold</c> writes beside the
///     production files of one use case, reaction, job, or process: a scenario test
///     class in the integration test project, an HTTP contract test class in the acceptance
///     test project for a use case a web entry point reaches, and the reaction, job,
///     and process test classes in their trigger homes. A use-case test is written
///     under its existing test project when one exists under a declared test root,
///     and otherwise under the canonical test project folder below the first declared
///     test root, as reaction and job tests already are. A process test is written
///     only when its integration test project already exists.
/// </summary>
/// <follows>litespec/core/backend-application#organize-application-by-use-case</follows>
internal static class TestScaffoldRender
{
    /// <summary>Renders the scenario and, when a web entry point reaches it, HTTP test files of one use case.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="resolved">The resolved use case scaffold.</param>
    /// <returns>The rendered test files in write order; empty when no product names a test project.</returns>
    public static IReadOnlyList<ScaffoldPlan.ScaffoldFile> RenderUseCaseTests(ProjectModel model, ScaffoldPlan.ScaffoldedUseCase resolved)
    {
        var files = new List<ScaffoldPlan.ScaffoldFile>();
        var product = ProductOf(model, resolved.NamespaceBase);
        var record = model.ById.TryGetValue(resolved.UseCaseId, out var found) ? found : null;
        var scenarios = ScenarioIdsOf(model, record, resolved.UseCaseName);
        var moduleFolder = Naming.Pascal(resolved.Module);
        var aggregates = resolved.AggregateName is null ? null : Naming.PluralPascal(resolved.AggregateName);
        var stem = resolved.Stem;

        if (PlannedTestProject(model, ".IntegrationTests", product) is { } integrationProject)
        {
            var assembly = AssemblyOf(integrationProject);
            var segments = TestSegments(moduleFolder, aggregates, stem);
            var directory = Path.Combine([RelativeOf(model, integrationProject), .. segments]);
            var space = $"{assembly}.{moduleFolder}{(aggregates is null ? "" : $".{aggregates}")}.{stem}";
            var title = TitleOf(resolved.Title, stem + "ScenarioTests");
            var content = ScenarioFile(space, stem + "ScenarioTests", title, ProductScenarioOf(assembly), scenarios);
            files.Add(new ScaffoldPlan.ScaffoldFile(Path.Combine(directory, stem + "ScenarioTests.cs"), content));
        }

        if (resolved.WriteEndpoint && PlannedTestProject(model, ".AcceptanceTests", product) is { } acceptanceProject)
        {
            var assembly = AssemblyOf(acceptanceProject);
            var segments = TestSegments(moduleFolder, aggregates, stem);
            var directory = Path.Combine([RelativeOf(model, acceptanceProject), .. segments]);
            var space = $"{assembly}.{moduleFolder}{(aggregates is null ? "" : $".{aggregates}")}.{stem}";
            var title = TitleOf(resolved.Title, stem + "HttpTests");
            var content = HttpFile(space, stem + "HttpTests", title, ProductScenarioOf(assembly), scenarios, resolved.HttpMethod, resolved.HttpRoute);
            files.Add(new ScaffoldPlan.ScaffoldFile(Path.Combine(directory, stem + "HttpTests.cs"), content));
        }

        return files;
    }

    /// <summary>Renders the process test file of one process, when the integration test project exists.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="resolved">The resolved process scaffold.</param>
    /// <returns>The rendered test files in write order; empty when no integration test project exists.</returns>
    public static IReadOnlyList<ScaffoldPlan.ScaffoldFile> RenderProcessTests(ProjectModel model, ProcessScaffoldPlan.ScaffoldedProcess resolved)
    {
        if (FindTestProject(model, ".IntegrationTests", ProductOf(model, resolved.NamespaceBase)) is not { } project)
        {
            return [];
        }

        var record = model.ById.TryGetValue(resolved.ProcessId, out var found) ? found : null;
        var scenarios = ScenarioIdsOf(model, record, NameOf(resolved.ProcessId, resolved.Stem));
        var assembly = AssemblyOf(project);
        var moduleFolder = Naming.Pascal(resolved.Module);
        var directory = Path.Combine(RelativeOf(model, project), moduleFolder, "Processes", resolved.Stem);
        var space = $"{assembly}.{moduleFolder}.Processes.{resolved.Stem}";
        var className = resolved.Stem + "ProcessTests";
        var content = ScenarioFile(space, className, TitleOf(resolved.Title, className), ProductScenarioOf(assembly), scenarios);

        return [new ScaffoldPlan.ScaffoldFile(Path.Combine(directory, className + ".cs"), content)];
    }

    /// <summary>Builds the reaction test file for one reaction id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The reaction id, with or without the reaction prefix.</param>
    /// <param name="includeTests">Whether test files are included; false builds an empty plan for a valid reaction.</param>
    /// <param name="files">The rendered test files, or an empty list when tests are excluded.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    public static bool TryBuildReaction(ProjectModel model, string rawId, bool includeTests, out IReadOnlyList<ScaffoldPlan.ScaffoldFile> files, out string? error)
    {
        files = [];
        error = null;
        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"reaction/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Reaction '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Reaction)
        {
            error = $"Record '{id}' is a {record.Type}, not a reaction.";
            return false;
        }

        if (!Identifiers.TrySplit(id, out _, out var module, out var name) || module is null || name.Length == 0)
        {
            error = $"Reaction id '{id}' names no module and reaction.";
            return false;
        }

        if (!includeTests)
        {
            return true;
        }

        if (PlacementPath.TriggerHomeOf(model, record) is not { } trigger)
        {
            error = $"Reaction '{id}' names no fact in 'triggeredBy' to place its test under.";
            return false;
        }

        var project = IntegrationTestProjectOf(model, module, out error);

        if (project is null)
        {
            return false;
        }

        var assembly = AssemblyOf(project);
        var moduleFolder = Naming.Pascal(module);
        var factFolder = trigger.Name;
        var action = Naming.Pascal(name);
        var stem = action.EndsWith(factFolder, StringComparison.OrdinalIgnoreCase) ? action : action + factFolder;
        var className = stem + "ReactionTests";
        var directory = Path.Combine(RelativeOf(model, project), moduleFolder, "Reactions", factFolder);
        var space = $"{assembly}.{moduleFolder}.Reactions.{factFolder}";
        var scenarios = ScenarioIdsOf(model, record, name);
        var content = ScenarioFile(space, className, TitleOf(record.Title, className), ProductScenarioOf(assembly), scenarios);
        files = [new ScaffoldPlan.ScaffoldFile(Path.Combine(directory, className + ".cs"), content)];

        return true;
    }

    /// <summary>Builds the job test file for one job id, without touching the disk.</summary>
    /// <param name="model">The built project model the files render from.</param>
    /// <param name="rawId">The job id, with or without the job prefix.</param>
    /// <param name="includeTests">Whether test files are included; false builds an empty plan for a valid job.</param>
    /// <param name="files">The rendered test files, or an empty list when tests are excluded.</param>
    /// <param name="error">Why the id cannot scaffold, or null when it can.</param>
    /// <returns>True when the plan built; otherwise false.</returns>
    public static bool TryBuildJob(ProjectModel model, string rawId, bool includeTests, out IReadOnlyList<ScaffoldPlan.ScaffoldFile> files, out string? error)
    {
        files = [];
        error = null;
        var id = rawId.Contains('/', StringComparison.Ordinal) ? rawId : $"job/{rawId}";

        if (!model.ById.TryGetValue(id, out var record) || record.Derived)
        {
            error = $"Job '{id}' not found.";
            return false;
        }

        if (record.Type != RecordTypes.Job)
        {
            error = $"Record '{id}' is a {record.Type}, not a job.";
            return false;
        }

        if (!Identifiers.TrySplit(id, out _, out var module, out var name) || module is null || name.Length == 0)
        {
            error = $"Job id '{id}' names no module and job.";
            return false;
        }

        if (!includeTests)
        {
            return true;
        }

        var project = IntegrationTestProjectOf(model, module, out error);

        if (project is null)
        {
            return false;
        }

        var assembly = AssemblyOf(project);
        var moduleFolder = Naming.Pascal(module);
        var jobFolder = Naming.Pascal(name);
        var stem = jobFolder.EndsWith("Job", StringComparison.Ordinal) ? jobFolder : jobFolder + "Job";
        var className = stem + "Tests";
        var directory = Path.Combine(RelativeOf(model, project), moduleFolder, "Jobs", jobFolder);
        var space = $"{assembly}.{moduleFolder}.Jobs.{jobFolder}";
        var scenarios = ScenarioIdsOf(model, record, name);
        var content = ScenarioFile(space, className, TitleOf(record.Title, className), ProductScenarioOf(assembly), scenarios);
        files = [new ScaffoldPlan.ScaffoldFile(Path.Combine(directory, className + ".cs"), content)];

        return true;
    }

    /// <summary>Finds an existing test project under a declared test root whose folder name ends with the suffix.</summary>
    /// <param name="model">The built project model holding the test roots.</param>
    /// <param name="suffix">The project folder suffix, such as <c>.IntegrationTests</c>.</param>
    /// <returns>The absolute test project folder, preferring the product project, or null when none exists.</returns>
    internal static string? FindTestProject(ProjectModel model, string suffix) =>
        FindTestProject(model, suffix, ProductOf(model, null));

    /// <summary>The PascalCase method name of one scenario: the slug after its home, such as MissingCopyRefused.</summary>
    /// <param name="scenarioId">The scenario identifier, such as <c>scenario/borrow-copy.missing-copy-refused</c>.</param>
    /// <returns>The slug in PascalCase, or a starter name when the identifier names no slug.</returns>
    internal static string PascalScenarioSlug(string scenarioId)
    {
        var slug = Identifiers.TrySplit(scenarioId, out _, out _, out var name) && name.Length > 0
            ? name
            : TailOf(scenarioId);

        return Naming.Pascal(slug);
    }

    /// <summary>Finds an existing test project, preferring the folder named for the product and the suffix.</summary>
    /// <param name="model">The built project model holding the test roots.</param>
    /// <param name="suffix">The project folder suffix, such as <c>.IntegrationTests</c>.</param>
    /// <param name="product">The product name starting the preferred folder name, or empty for no preference.</param>
    /// <returns>The absolute test project folder, or null when no child folder ends with the suffix.</returns>
    private static string? FindTestProject(ProjectModel model, string suffix, string product)
    {
        string? fallback = null;

        foreach (var root in model.Config.TestRoots)
        {
            if (root.Length == 0 || !Directory.Exists(root))
            {
                continue;
            }

            foreach (var child in ChildFolders(root))
            {
                var name = Path.GetFileName(child);

                if (product.Length > 0 && string.Equals(name, product + suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                if (fallback is null && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    fallback = child;
                }
            }
        }

        return fallback;
    }

    /// <summary>The child folders of one folder in ordinal order, or an empty list when the folder cannot be read.</summary>
    /// <param name="folder">The folder to read.</param>
    /// <returns>The child folders in ordinal order.</returns>
    private static List<string> ChildFolders(string folder)
    {
        try
        {
            return Directory.EnumerateDirectories(folder).OrderBy(child => child, StringComparer.Ordinal).ToList();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>The integration test project of one module: the existing project, or its folder under the first test root.</summary>
    /// <param name="model">The built project model holding the test roots.</param>
    /// <param name="module">The record module name.</param>
    /// <param name="error">Why no project can be named, or null when one was.</param>
    /// <returns>The absolute integration test project folder, or null when no test root or product names one.</returns>
    private static string? IntegrationTestProjectOf(ProjectModel model, string module, out string? error)
    {
        error = null;
        var product = ProductOf(model, null);

        if (product.Length == 0 && ScaffoldPlan.ModuleProjectOf(model, module) is { } moduleProject)
        {
            product = FirstSegment(FolderNameOf(moduleProject));
        }

        if (FindTestProject(model, ".IntegrationTests", product) is { } existing)
        {
            return existing;
        }

        if (model.Config.TestRoots.Count == 0 || model.Config.TestRoots[0].Length == 0)
        {
            error = $"No test root declared for module '{module}': declare one in paths.testRoots.";
            return null;
        }

        if (product.Length == 0)
        {
            error = $"Cannot determine the integration test project for module '{module}'.";
            return null;
        }

        return Path.Combine(model.Config.TestRoots[0], product + ".IntegrationTests");
    }

    /// <summary>Finds an existing test project, or plans the canonical test project folder when none exists yet.</summary>
    /// <param name="model">The built project model holding the test roots.</param>
    /// <param name="suffix">The project folder suffix, such as <c>.IntegrationTests</c>.</param>
    /// <param name="product">The product name starting the folder name.</param>
    /// <returns>The absolute test project folder under the first test root, or under the canonical test root when none is declared, or null when no product names one.</returns>
    private static string? PlannedTestProject(ProjectModel model, string suffix, string product)
    {
        if (FindTestProject(model, suffix, product) is { } existing)
        {
            return existing;
        }

        var resolvedProduct = product.Length > 0 ? product : ProductOf(model, null);

        if (resolvedProduct.Length == 0)
        {
            return null;
        }

        var root = model.Config.TestRoots.Count > 0 && model.Config.TestRoots[0].Length > 0
            ? model.Config.TestRoots[0]
            : Path.Combine(model.Config.Root, "apps", "api", "tests");

        return Path.Combine(root, resolvedProduct + suffix);
    }

    /// <summary>The product name starting a namespace base or the configured roots, such as Library for Library.Lending.</summary>
    /// <param name="model">The built project model holding the consumer configuration.</param>
    /// <param name="namespaceBase">The namespace root from a module project folder name, or null.</param>
    /// <returns>The product name, or an empty string when no root names one.</returns>
    private static string ProductOf(ProjectModel model, string? namespaceBase)
    {
        if (!string.IsNullOrEmpty(namespaceBase))
        {
            return FirstSegment(namespaceBase);
        }

        var product = SourceRoots.ProductName(model.Config);

        return product.Length > 0 ? product : "";
    }

    /// <summary>The first dot segment of a dotted folder or namespace name.</summary>
    /// <param name="name">The dotted name.</param>
    /// <returns>The first segment, or the name when it holds no dot.</returns>
    private static string FirstSegment(string name)
    {
        var dot = name.IndexOf('.', StringComparison.Ordinal);

        return dot > 0 ? name[..dot] : name;
    }

    /// <summary>The scenario identifiers one record declares, in declaration order and without repeats.</summary>
    /// <param name="model">The built project model holding the scenario entry records.</param>
    /// <param name="record">The parent record, or null when only its home name is known.</param>
    /// <param name="homeName">The parent name a standalone scenario identifier carries as its home.</param>
    /// <returns>The declared scenario identifiers.</returns>
    private static List<string> ScenarioIdsOf(ProjectModel model, Record? record, string homeName)
    {
        var ids = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void Add(string? id)
        {
            if (id is { Length: > 0 } && seen.Add(id))
            {
                ids.Add(id);
            }
        }

        if (record is not null)
        {
            foreach (var scenario in model.Records)
            {
                if (scenario.Type == RecordTypes.Scenario && string.Equals(scenario.PageId, record.Id, StringComparison.Ordinal))
                {
                    Add(scenario.Id);
                }
            }

            foreach (var entry in record.Objects(RecordFields.Scenarios))
            {
                Add(TextOf(entry, RecordFields.Id));
            }
        }

        foreach (var scenario in model.Records)
        {
            if (scenario.Type == RecordTypes.Scenario
                && Identifiers.TrySplit(scenario.Id, out _, out var home, out _)
                && string.Equals(home, homeName, StringComparison.Ordinal))
            {
                Add(scenario.Id);
            }
        }

        return ids;
    }

    /// <summary>The name segment of an identifier, or a fallback when the identifier names none.</summary>
    /// <param name="id">The identifier to read.</param>
    /// <param name="fallback">The name to use when the identifier names none.</param>
    /// <returns>The name segment.</returns>
    private static string NameOf(string id, string fallback) =>
        Identifiers.TrySplit(id, out _, out _, out var name) && name.Length > 0 ? name : fallback;

    /// <summary>The tail of an identifier after its last dot or slash, for a slug the split cannot read.</summary>
    /// <param name="id">The identifier to read.</param>
    /// <returns>The tail segment, or the identifier.</returns>
    private static string TailOf(string id)
    {
        var at = Math.Max(id.LastIndexOf('.', StringComparison.Ordinal), id.LastIndexOf('/', StringComparison.Ordinal));

        return at >= 0 && at + 1 < id.Length ? id[(at + 1)..] : id;
    }

    /// <summary>The folder name of a project folder path.</summary>
    /// <param name="folder">The absolute folder path.</param>
    /// <returns>The last folder segment.</returns>
    private static string FolderNameOf(string folder) =>
        Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    /// <summary>The assembly name of a test project folder: its folder name.</summary>
    /// <param name="project">The absolute test project folder.</param>
    /// <returns>The folder name.</returns>
    private static string AssemblyOf(string project) => FolderNameOf(project);

    /// <summary>The consumer-relative path of a test project folder.</summary>
    /// <param name="model">The built project model holding the consumer root.</param>
    /// <param name="project">The absolute test project folder.</param>
    /// <returns>The relative folder path.</returns>
    private static string RelativeOf(ProjectModel model, string project) =>
        Path.GetRelativePath(model.Config.Root, project);

    /// <summary>The scenario entry type name for a product: the product segment with the Scenario suffix.</summary>
    /// <param name="assembly">The test project assembly name.</param>
    /// <returns>The scenario type name.</returns>
    private static string ProductScenarioOf(string assembly)
    {
        var product = FirstSegment(assembly);

        return product.Length > 0 ? product + "Scenario" : "TestScenario";
    }

    /// <summary>The folder segments of one use-case test: its module, its aggregate when it has one, and its stem.</summary>
    /// <param name="moduleFolder">The module folder in PascalCase.</param>
    /// <param name="aggregates">The plural aggregate folder, or null for a module-level use case.</param>
    /// <param name="stem">The use case stem in PascalCase.</param>
    /// <returns>The folder segments in path order.</returns>
    private static List<string> TestSegments(string moduleFolder, string? aggregates, string stem)
    {
        var segments = new List<string> { moduleFolder };

        if (aggregates is not null)
        {
            segments.Add(aggregates);
        }

        segments.Add(stem);

        return segments;
    }

    /// <summary>The class summary title: the record title, or the class name when the record states none.</summary>
    /// <param name="title">The record title.</param>
    /// <param name="fallback">The fallback name.</param>
    /// <returns>The title to write.</returns>
    private static string TitleOf(string? title, string fallback) =>
        string.IsNullOrWhiteSpace(title) ? fallback : title.Trim();

    /// <summary>Renders one scenario test class: one fact per declared scenario, or one starter fact when none is declared.</summary>
    /// <param name="space">The namespace of the test class.</param>
    /// <param name="className">The test class name.</param>
    /// <param name="title">The class summary title.</param>
    /// <param name="scenarioType">The scenario entry type name the acts run against.</param>
    /// <param name="scenarios">The declared scenario identifiers.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string ScenarioFile(string space, string className, string title, string scenarioType, List<string> scenarios)
    {
        var lines = new List<string>
        {
            "using AwesomeAssertions;",
            "using System.Threading.Tasks;",
            "using Xunit;",
            "",
            $"namespace {space};",
            "",
            $"/// <summary>{title}.</summary>",
            $"public sealed class {className}",
            "{",
        };
        var used = new HashSet<string>(StringComparer.Ordinal);

        if (scenarios.Count == 0)
        {
            lines.AddRange(ScenarioMethod(null, "SucceedsWithValidInput", scenarioType, used));
        }
        else
        {
            foreach (var scenario in scenarios)
            {
                lines.AddRange(ScenarioMethod(scenario, PascalScenarioSlug(scenario), scenarioType, used));
            }
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Renders one HTTP contract test class: one fact per declared scenario, or one starter fact when none is declared.</summary>
    /// <param name="space">The namespace of the test class.</param>
    /// <param name="className">The test class name.</param>
    /// <param name="title">The class summary title.</param>
    /// <param name="scenarioType">The scenario entry type name the acts run against.</param>
    /// <param name="scenarios">The declared scenario identifiers.</param>
    /// <param name="httpMethod">The endpoint HTTP method as written in the record.</param>
    /// <param name="httpRoute">The endpoint route as written in the record.</param>
    /// <returns>The file text with LF line endings.</returns>
    private static string HttpFile(string space, string className, string title, string scenarioType, List<string> scenarios, string httpMethod, string httpRoute)
    {
        var lines = new List<string>
        {
            "using AwesomeAssertions;",
            "using System.Net;",
            "using System.Net.Http;",
            "using System.Threading.Tasks;",
            "using Xunit;",
            "",
            $"namespace {space};",
            "",
            $"/// <summary>{title}.</summary>",
            $"public sealed class {className}",
            "{",
        };
        var used = new HashSet<string>(StringComparer.Ordinal);

        if (scenarios.Count == 0)
        {
            lines.AddRange(HttpMethodLines(null, "SucceedsWithValidInput", scenarioType, httpMethod, httpRoute, used));
        }
        else
        {
            foreach (var scenario in scenarios)
            {
                lines.AddRange(HttpMethodLines(scenario, PascalScenarioSlug(scenario), scenarioType, httpMethod, httpRoute, used));
            }
        }

        lines.Add("}");

        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Writes one scenario fact: its proves mark, then the Arrange, Act, and Assert phases in order.</summary>
    /// <param name="scenarioId">The scenario the fact proves, or null for the starter fact.</param>
    /// <param name="methodName">The method name before uniqueness is applied.</param>
    /// <param name="scenarioType">The scenario entry type name the acts run against.</param>
    /// <param name="used">The method names already written in the class.</param>
    /// <returns>The method lines.</returns>
    private static List<string> ScenarioMethod(string? scenarioId, string methodName, string scenarioType, HashSet<string> used)
    {
        var lines = MethodHeader(scenarioId, UniqueMethodName(methodName, used));
        lines.Add("    {");
        lines.Add($"        var scenario = new {scenarioType}();");
        lines.Add("        await ScenarioRunner.RunAsync(scenario.World, scenario.Outbox, async context =>");
        lines.Add("        {");
        lines.Add("            // Arrange");
        lines.Add("            await context.Given(given => given.World.SeedAsync());");
        lines.Add("");
        lines.Add("            // Act");
        lines.Add("            var outcome = await context.When(when => when.World.SendAsync());");
        lines.Add("");
        lines.Add("            // Assert");
        lines.Add("            await context.Then(async then =>");
        lines.Add("            {");
        lines.Add("                await then.World.AssertOutcomeAsync(outcome);");
        lines.Add("                outcome.Should().NotBeNull();");
        lines.Add("            });");
        lines.Add("        });");
        lines.Add("    }");

        return lines;
    }

    /// <summary>Writes one HTTP fact: its proves mark, then the Arrange, Act, and Assert phases of one ScenarioRunner run in order.</summary>
    /// <param name="scenarioId">The scenario the fact proves, or null for the starter fact.</param>
    /// <param name="methodName">The method name before uniqueness is applied.</param>
    /// <param name="scenarioType">The scenario entry type name the acts run against.</param>
    /// <param name="httpMethod">The endpoint HTTP method as written in the record.</param>
    /// <param name="httpRoute">The endpoint route as written in the record.</param>
    /// <param name="used">The method names already written in the class.</param>
    /// <returns>The method lines.</returns>
    private static List<string> HttpMethodLines(string? scenarioId, string methodName, string scenarioType, string httpMethod, string httpRoute, HashSet<string> used)
    {
        var lines = MethodHeader(scenarioId, UniqueMethodName(methodName, used));
        lines.Add("    {");
        lines.Add($"        var scenario = new {scenarioType}();");
        lines.Add("        await ScenarioRunner.RunAsync(scenario.World, scenario.Outbox, async context =>");
        lines.Add("        {");
        lines.Add("            // Arrange");
        lines.Add("            await context.Given(given => given.World.SeedAsync());");
        lines.Add("");
        lines.Add("            // Act");
        lines.Add($"            var outcome = await context.When(when => when.World.SendHttpAsync({HttpMethodName(httpMethod)}, \"{ScaffoldNaming.Escape(httpRoute)}\"));");
        lines.Add("");
        lines.Add("            // Assert");
        lines.Add("            await context.Then(async then =>");
        lines.Add("            {");
        lines.Add("                await then.World.AssertOutcomeAsync(outcome);");
        lines.Add("                outcome.Should().NotBeNull();");
        lines.Add("                outcome.StatusCode.Should().Be(HttpStatusCode.OK);");
        lines.Add("            });");
        lines.Add("        });");
        lines.Add("    }");

        return lines;
    }

    /// <summary>Writes the summary, proves mark, fact attribute, and signature of one test method.</summary>
    /// <param name="scenarioId">The scenario the fact proves, or null for the starter fact.</param>
    /// <param name="methodName">The unique method name.</param>
    /// <returns>The header lines.</returns>
    private static List<string> MethodHeader(string? scenarioId, string methodName)
    {
        var lines = new List<string>();

        if (scenarioId is { Length: > 0 })
        {
            lines.Add($"    /// <summary>Proves <c>{scenarioId}</c>.</summary>");
            lines.Add($"    /// <proves>{scenarioId}</proves>");
        }
        else
        {
            lines.Add("    /// <summary>Succeeds with valid input.</summary>");
        }

        lines.Add("    [Fact]");
        lines.Add($"    public async Task {methodName}()");

        return lines;
    }

    /// <summary>Makes a method name unique in its class and a valid identifier start.</summary>
    /// <param name="name">The method name as derived.</param>
    /// <param name="used">The method names already written in the class.</param>
    /// <returns>The unique method name, recorded in the used set.</returns>
    private static string UniqueMethodName(string name, HashSet<string> used)
    {
        var candidate = name.Length > 0 && (char.IsLetter(name[0]) || name[0] == '_') ? name : "Scenario" + name;

        if (candidate.Length == 0)
        {
            candidate = "SucceedsWithValidInput";
        }

        var unique = candidate;
        var suffix = 2;

        while (!used.Add(unique))
        {
            unique = candidate + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            suffix++;
        }

        return unique;
    }

    /// <summary>The HttpMethod expression of one record method name.</summary>
    /// <param name="httpMethod">The method as written in the record.</param>
    /// <returns>The HttpMethod member name.</returns>
    private static string HttpMethodName(string httpMethod) =>
        httpMethod.Trim().ToUpperInvariant() switch
        {
            "POST" => "HttpMethod.Post",
            "PUT" => "HttpMethod.Put",
            "PATCH" => "HttpMethod.Patch",
            "DELETE" => "HttpMethod.Delete",
            _ => "HttpMethod.Get",
        };

    /// <summary>Reads one string member of a JSON object, or null when it is missing or not a string.</summary>
    /// <param name="entry">The object to read.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The string value, or null.</returns>
    private static string? TextOf(JsonElement entry, string name) =>
        entry.ValueKind == JsonValueKind.Object
        && entry.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
