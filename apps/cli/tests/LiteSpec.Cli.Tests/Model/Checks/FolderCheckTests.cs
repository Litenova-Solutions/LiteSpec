using System.Text.Json;
using LiteSpec.Cli.Model;
using LiteSpec.Cli.Model.Checks.RecordShape;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;

namespace LiteSpec.Cli.Tests.Model.Checks;

/// <summary>Proves the folder checks: every folder is one of the closed set of its layer and level, every module folder names a declared module, and every record sits in the folder and level its type allows, at tier G.</summary>
public sealed class FolderCheckTests
{
    /// <summary>Closed Intent Folders Pass.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void ClosedIntentFoldersPass()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "intent", "goals");
        DirAt(temp.Path, ".litespec", "intent", "problems", "overdue-loans-pile-up", "features", "hold-queue");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>A module record filed under intent reports a placement finding: modules are declared in Behavior.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ModuleRecordUnderIntentReportsPlacement()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", file, """{"dependsOn": []}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid" && found.Subject == "module/lending");
        Assert.Equal("Module 'module/lending' sits in 'intent/modules/lending', but modules live in 'behavior/modules/<name>/module.yaml'.", finding.Message);
    }

    /// <summary>A requirement folder directly under its feature folder, without the requirements folder, reports a placement finding.</summary>
    /// <proves>litespec/core/model#place-child-records-in-typed-folders</proves>
    [Fact]
    public void RequirementDirectlyInFeatureFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "problems", "overdue-loans-pile-up", "features", "hold-queue", "max-active-holds", "max-active-holds.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("problem", "problem/overdue-loans-pile-up", PathAt(temp.Path, ".litespec", "intent", "problems", "overdue-loans-pile-up", "overdue-loans-pile-up.yaml"), "{}"),
            TestModel.Record("feature", "feature/hold-queue", PathAt(temp.Path, ".litespec", "intent", "problems", "overdue-loans-pile-up", "features", "hold-queue", "hold-queue.yaml"), "{}"),
            TestModel.Record("requirement", "requirement/hold-queue.max-active-holds", file, "{}"));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid" && found.Subject == "requirement/hold-queue.max-active-holds");
        Assert.Equal("G", finding.Tier);
        Assert.Equal(file, finding.Path);
    }

    /// <summary>Intent Unknown Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void IntentUnknownFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var directory = DirAt(temp.Path, ".litespec", "intent", "writing");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/intent/writing' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Equal(directory, finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Null(finding.Subject);
    }

    /// <summary>Governance Known Gaps Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void GovernanceKnownGapsReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "governance", "known-gaps");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/governance/known-gaps' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Behavior Unknown Module Subfolder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void BehaviorUnknownModuleSubfolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "behavior", "modules", "lending", "widgets");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/behavior/modules/lending/widgets' is no typed folder of its module; aggregates live in 'behavior/modules/<m>/aggregates/<aggregate>/', and the other module children in their named folders.", finding.Message);
    }

    /// <summary>Behavior Aggregate Folder Passes.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void BehaviorAggregateFolderPasses()
    {
        using var temp = TestCli.Temp("checks");
        var aggregate = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        File.WriteAllText(aggregate, "type: aggregate\nid: aggregate/lending.loan\ntitle: Loan\n");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>An aggregate folder named events, in a module with aggregate folders, holds its aggregate.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void EventsAggregateFolderInModulePasses()
    {
        using var temp = TestCli.Temp("checks");
        var aggregate = PathAt(temp.Path, ".litespec", "behavior", "modules", "events", "aggregates", "events", "aggregate.yaml");
        File.WriteAllText(aggregate, "type: aggregate\nid: aggregate/events.event\ntitle: Event\n");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "events", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/events", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/events.event", aggregate, """{"states": [{"name": "Draft", "meaning": "The event is a draft."}]}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Behavior Operations Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void BehaviorOperationsFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "behavior", "operations");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/behavior/operations' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Implementation Ui Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void ImplementationUiFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "implementation", "ui");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/implementation/ui' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Type Folder Child Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void TypeFolderChildReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "intent", "goals", "archive", "notes");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/intent/goals/archive/notes' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Unknown Top Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void UnknownTopFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "product");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/product' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Proof And Generated Folders Skipped.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void ProofAndGeneratedFoldersSkipped()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "proof", "registers", "deep");
        DirAt(temp.Path, ".litespec", "model", "shards");
        DirAt(temp.Path, ".litespec", "book", "pages");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>The report folders the verify, audit and explore commands write are tool output, not records, and are skipped.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void ToolReportFoldersSkipped()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "verify");
        DirAt(temp.Path, ".litespec", "audit", "semantic");
        DirAt(temp.Path, ".litespec", "explore");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Implementation Entry Point Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void ImplementationEntryPointFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "implementation", "entry-points", "library-app");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("Folder '.litespec/implementation/entry-points' sits outside the closed folder set of its layer and level.", finding.Message);
    }

    /// <summary>Implementation Module Unknown Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void ImplementationModuleUnknownFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "implementation", "modules", "lending", "widgets");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/implementation/modules/lending/widgets' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Governance Module Unknown Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void GovernanceModuleUnknownFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "governance", "modules", "lending", "reviews");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/governance/modules/lending/reviews' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Intent Modules Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void IntentModulesFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "intent", "modules", "lending", "actors");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/intent/modules' sits outside the closed folder set of its layer and level.", finding.Message);
        Assert.Null(finding.Subject);
    }

    /// <summary>Behavior Module Events Folder Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void BehaviorModuleEventsFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "behavior", "modules", "lending", "events");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Folder '.litespec/behavior/modules/lending/events' is no typed folder of its module; aggregates live in 'behavior/modules/<m>/aggregates/<aggregate>/', and the other module children in their named folders.", finding.Message);
    }

    /// <summary>Behavior Module Events Folder Passes When Flat.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void BehaviorModuleEventsFolderPassesWhenFlat()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "behavior", "modules", "posts", "aggregates", "events");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "posts", "module.yaml");
        var aggregateFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "posts", "aggregates", "events", "aggregate.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/posts", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/posts.event", aggregateFile, """{}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>An aggregate in a singular folder reports a placement finding naming the plural folder.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void SingularAggregateFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var aggregateFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loan", "aggregate.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", aggregateFile, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
        Assert.Contains("'loans'", finding.Message);
    }

    /// <summary>An aggregate in its plural folder passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void AggregateInPluralFolderPasses()
    {
        using var temp = TestCli.Temp("checks");
        var aggregateFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", aggregateFile, """{}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>A use case under its aggregate's singular folder reports once, on the aggregate record.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void UseCaseUnderOwnedSingularFolderReportsOnce()
    {
        using var temp = TestCli.Temp("checks");
        var aggregateFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loan", "aggregate.yaml");
        var useCaseFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loan", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", aggregateFile, """{}"""),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", useCaseFile, """{"kind": "command"}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("aggregate/lending.loan", finding.Subject);
    }

    /// <summary>A use case under a singular folder its aggregate does not own reports naming the plural folder.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void UseCaseUnderUnownedSingularFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var aggregateFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        var useCaseFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loan", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", aggregateFile, """{}"""),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", useCaseFile, """{"kind": "command"}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("use-case/lending.borrow-copy", finding.Subject);
        Assert.Contains("'loans'", finding.Message);
    }

    /// <summary>Declared Module Passes.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void DeclaredModulePasses()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "behavior", "modules", "lending");
        DirAt(temp.Path, ".litespec", "implementation", "modules", "lending");
        DirAt(temp.Path, ".litespec", "governance", "modules", "lending");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Undeclared Behavior Module Reports.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void UndeclaredBehaviorModuleReports()
    {
        using var temp = TestCli.Temp("checks");
        var directory = DirAt(temp.Path, ".litespec", "behavior", "modules", "ghost");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Module folder '.litespec/behavior/modules/ghost' names no declared module.", finding.Message);
        Assert.Equal(directory, finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Null(finding.Subject);
    }

    /// <summary>Undeclared Modules Report Per Folder.</summary>
    /// <proves>litespec/core/model#give-every-record-one-parent</proves>
    [Fact]
    public void UndeclaredModulesReportPerFolder()
    {
        using var temp = TestCli.Temp("checks");
        DirAt(temp.Path, ".litespec", "implementation", "modules", "ghost");
        DirAt(temp.Path, ".litespec", "governance", "modules", "ghost");
        var model = TestModel.Model(TestModel.Config(temp.Path));

        Assert.Equal(2, Run(model).Count(found => found.Code == "record-placement-invalid"));
    }

    /// <summary>Feature At Product Level Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void FeatureAtProductLevelReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "goals", "stray-feature.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("feature", "feature/stray-feature", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal(file, finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Equal("feature/stray-feature", finding.Subject);
    }

    /// <summary>Flow Under Module Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void FlowUnderModuleReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "modules", "lending", "goals", "stray-flow.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("flow", "flow/stray-flow", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid" && found.Subject == "flow/stray-flow");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Flow 'flow/stray-flow' sits in 'intent/modules/lending/goals', but flows live in 'intent/flows/<name>/<name>.yaml'.", finding.Message);
        Assert.Equal("flow/stray-flow", finding.Subject);
    }

    /// <summary>Actor Under Module Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ActorUnderModuleReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "modules", "lending", "goals", "stray-actor.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("actor", "actor/visitor", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid" && found.Subject == "actor/visitor");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Actor 'actor/visitor' sits in 'intent/modules/lending/goals', but actors live in 'intent/actors/<name>/<name>.yaml'.", finding.Message);
        Assert.Equal("actor/visitor", finding.Subject);
    }

    /// <summary>Role Under Module Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void RoleUnderModuleReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "modules", "lending", "goals", "stray-role.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("role", "role/guest", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid" && found.Subject == "role/guest");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Role 'role/guest' sits in 'intent/modules/lending/goals', but roles live in 'intent/roles/<name>/<name>.yaml'.", finding.Message);
        Assert.Equal("role/guest", finding.Subject);
    }

    /// <summary>Requirement Outside Features Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void RequirementOutsideFeaturesReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "problems", "stray-requirement.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("requirement", "requirement/hold-queue.max-active-holds", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal(file, finding.Path);
        Assert.Equal("requirement/hold-queue.max-active-holds", finding.Subject);
    }

    /// <summary>Use Case Directly Under Module Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void UseCaseDirectlyUnderModuleReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "stray.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("use-case", "use-case/lending.stray", file, """{"kind": "command"}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Use case 'use-case/lending.stray' sits in 'behavior/modules/lending', but use cases live in 'behavior/modules/<m>/aggregates/<aggregate>/use-cases/<name>/<name>.yaml' or 'behavior/modules/<m>/use-cases/<name>/<name>.yaml'.", finding.Message);
        Assert.Equal("use-case/lending.stray", finding.Subject);
    }

    /// <summary>Use Case Placed Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void UseCasePlacedPasses()
    {
        using var temp = TestCli.Temp("checks");
        var aggregate = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        File.WriteAllText(aggregate, "type: aggregate\nid: aggregate/lending.loan\ntitle: Loan\n");
        var underAggregate = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml");
        var inTypeFolder = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "use-cases", "list-loans", "list-loans.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", aggregate, """{}"""),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", underAggregate, """{"kind": "command"}"""),
            TestModel.Record("use-case", "use-case/lending.list-loans", inTypeFolder, """{"kind": "query"}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Screen Outside Entry Points Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ScreenOutsideEntryPointsReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "loans.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("screen", "screen/library-app.loans", file, """{"route": "/loans", "job": "List the loans.", "pageType": "ListPage", "states": [{"name": "Empty", "shows": "No loans."}]}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Screen 'screen/library-app.loans' sits in 'behavior/modules/lending/reactions', but screens live in 'behavior/entry-points/<entry-point>/screens/<home>.<name>/<home>.<name>.yaml'.", finding.Message);
        Assert.Equal("screen/library-app.loans", finding.Subject);
    }

    /// <summary>Screen Placed Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ScreenPlacedPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.loans", "library-app.loans.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("screen", "screen/library-app.loans", file, """{"route": "/loans", "job": "List the loans.", "pageType": "ListPage", "states": [{"name": "Empty", "shows": "No loans."}]}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Rule In Module Yaml Reports.</summary>
    /// <proves>litespec/core/model#hold-module-rules-in-rule-folders</proves>
    [Fact]
    public void RuleInModuleYamlReports()
    {
        using var temp = TestCli.Temp("checks");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("rule", "rule/loan.stray", moduleFile, 10, """{"kind": "invariant", "statement": "A loan lasts 21 days."}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Rule 'rule/loan.stray' sits in '.litespec/behavior/modules/lending/module.yaml', but module rules live in their own folders under 'behavior/modules/<m>/rules/'.", finding.Message);
        Assert.Equal(moduleFile, finding.Path);
        Assert.Equal(10, finding.Line);
        Assert.Equal("rule/loan.stray", finding.Subject);
    }

    /// <summary>Module Holding Rules Field Reports.</summary>
    /// <proves>litespec/core/model#hold-module-rules-in-rule-folders</proves>
    [Fact]
    public void ModuleHoldingRulesFieldReports()
    {
        using var temp = TestCli.Temp("checks");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": [], "rules": ["rule/loan.stray"]}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Module 'module/lending' holds rules in '.litespec/behavior/modules/lending/module.yaml'; module rules live in their own folders under 'behavior/modules/<m>/rules/'.", finding.Message);
        Assert.Equal(moduleFile, finding.Path);
        Assert.Equal(1, finding.Line);
        Assert.Equal("module/lending", finding.Subject);
    }

    /// <summary>Rule File Directly In Rules Folder Reports.</summary>
    /// <proves>litespec/core/model#hold-module-rules-in-rule-folders</proves>
    [Fact]
    public void RuleFileDirectlyInRulesFolderReports()
    {
        using var temp = TestCli.Temp("checks");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var file = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "rules", "stray.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("rule", "rule/lending.stray", file, """{"kind": "invariant", "statement": "A loan lasts 21 days."}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Contains("rule/lending.stray", finding.Message, StringComparison.Ordinal);
        Assert.Contains("behavior/modules/lending/rules", finding.Message, StringComparison.Ordinal);
        Assert.Equal(file, finding.Path);
        Assert.Equal("rule/lending.stray", finding.Subject);
    }

    /// <summary>Rule In Its Own Folder Passes.</summary>
    /// <proves>litespec/core/model#hold-module-rules-in-rule-folders</proves>
    [Fact]
    public void RuleInItsOwnFolderPasses()
    {
        using var temp = TestCli.Temp("checks");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var file = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "rules", "stray", "stray.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("rule", "rule/lending.stray", file, """{"kind": "invariant", "statement": "A loan lasts 21 days."}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Module Placed Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ModulePlacedPasses()
    {
        using var temp = TestCli.Temp("checks");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Runbook In Behavior Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void RunbookInBehaviorReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "behavior", "rules", "clear-stuck-holds.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("runbook", "runbook/clear-stuck-holds", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Runbook 'runbook/clear-stuck-holds' sits in 'behavior/rules', but runbooks live in 'implementation/runbooks/<name>/<name>.yaml' or 'implementation/modules/<m>/runbooks/<name>/<name>.yaml'.", finding.Message);
        Assert.Equal("runbook/clear-stuck-holds", finding.Subject);
    }

    /// <summary>Runbook Placed Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void RunbookPlacedPasses()
    {
        using var temp = TestCli.Temp("checks");
        var product = PathAt(temp.Path, ".litespec", "implementation", "runbooks", "clear-stuck-holds", "clear-stuck-holds.yaml");
        var module = PathAt(temp.Path, ".litespec", "implementation", "modules", "lending", "runbooks", "lending-nightly", "lending-nightly.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("runbook", "runbook/clear-stuck-holds", product, """{}"""),
            TestModel.Record("runbook", "runbook/lending-nightly", module, """{}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Record Under Proof Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void RecordUnderProofReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "proof", "registers", "old-goal.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("goal", "goal/old-goal", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Goal 'goal/old-goal' sits in 'proof/registers', but goals live in 'intent/goals/<name>/<name>.yaml'.", finding.Message);
        Assert.Equal("goal/old-goal", finding.Subject);
    }

    /// <summary>Decision In Implementation Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void DecisionInImplementationPasses()
    {
        using var temp = TestCli.Temp("checks");
        var product = PathAt(temp.Path, ".litespec", "implementation", "decisions", "0002-render-engine", "0002-render-engine.yaml");
        var module = PathAt(temp.Path, ".litespec", "implementation", "modules", "lending", "decisions", "0003-nightly-scan", "0003-nightly-scan.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("decision", "decision/0002-render-engine", product, """{}"""),
            TestModel.Record("decision", "decision/0003-nightly-scan", module, """{}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Permission Misplaced Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void PermissionMisplacedReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "reactions", "borrow-copy.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "lending", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/lending", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("permission", "permission/borrow-copy", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Permission 'permission/borrow-copy' sits in 'behavior/modules/lending/reactions', but permissions live in 'behavior/modules/<m>/permissions.yaml'.", finding.Message);
        Assert.Equal("permission/borrow-copy", finding.Subject);
    }

    /// <summary>Flat Module Layout Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void FlatModuleLayoutReports()
    {
        using var temp = TestCli.Temp("checks");
        var aggregateFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "posts", "aggregate.yaml");
        var moduleFile = PathAt(temp.Path, ".litespec", "behavior", "modules", "posts", "module.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("module", "module/posts", moduleFile, """{"dependsOn": []}"""),
            TestModel.Record("aggregate", "aggregate/posts.posts", aggregateFile, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Aggregate 'aggregate/posts.posts' sits in 'behavior/modules/posts', but aggregates live in 'behavior/modules/<m>/aggregates/<aggregate>/aggregate.yaml'.", finding.Message);
    }

    /// <summary>Valid Layout Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ValidLayoutPasses()
    {
        using var temp = TestCli.Temp("checks");
        var root = temp.Path;
        var aggregate = PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "aggregate.yaml");
        File.WriteAllText(aggregate, "type: aggregate\nid: aggregate/lending.loan\ntitle: Loan\n");
        var model = TestModel.Model(
            TestModel.Config(root),
            TestModel.Record("product", "product/library", PathAt(root, ".litespec", "product.yaml"), """{}"""),
            TestModel.Record("goal", "goal/faster-pickup", PathAt(root, ".litespec", "intent", "goals", "faster-pickup", "faster-pickup.yaml"), """{}"""),
            TestModel.Record("problem", "problem/overdue-loans-pile-up", PathAt(root, ".litespec", "intent", "problems", "overdue-loans-pile-up", "overdue-loans-pile-up.yaml"), """{}"""),
            TestModel.Record("feature", "feature/hold-queue", PathAt(root, ".litespec", "intent", "problems", "overdue-loans-pile-up", "features", "hold-queue", "hold-queue.yaml"), """{}"""),
            TestModel.Record("requirement", "requirement/hold-queue.max-active-holds", PathAt(root, ".litespec", "intent", "problems", "overdue-loans-pile-up", "features", "hold-queue", "requirements", "max-active-holds", "max-active-holds.yaml"), """{}"""),
            TestModel.Record("constraint", "constraint/library-privacy-law", PathAt(root, ".litespec", "intent", "constraints", "library-privacy-law", "library-privacy-law.yaml"), """{}"""),
            TestModel.Record("decision", "decision/0001-loan-period", PathAt(root, ".litespec", "intent", "decisions", "0001-loan-period", "0001-loan-period.yaml"), """{}"""),
            TestModel.Record("decision", "decision/0002-render-engine", PathAt(root, ".litespec", "implementation", "decisions", "0002-render-engine", "0002-render-engine.yaml"), """{}"""),
            TestModel.Record("research", "research/loan-period-benchmarks", PathAt(root, ".litespec", "intent", "research", "loan-period-benchmarks", "loan-period-benchmarks.yaml"), """{}"""),
            TestModel.Record("flow", "flow/borrow-and-return", PathAt(root, ".litespec", "intent", "flows", "borrow-and-return", "borrow-and-return.yaml"), """{}"""),
            TestModel.Record("actor", "actor/reader", PathAt(root, ".litespec", "intent", "actors", "reader", "reader.yaml"), """{}"""),
            TestModel.Record("role", "role/reader", PathAt(root, ".litespec", "intent", "roles", "reader", "reader.yaml"), """{}"""),
            TestModel.Record("module", "module/lending", PathAt(root, ".litespec", "behavior", "modules", "lending", "module.yaml"), """{"dependsOn": []}"""),
            TestModel.Record("term", "term/loan", PathAt(root, ".litespec", "glossary.yaml"), """{}"""),
            TestModel.Record("aggregate", "aggregate/lending.loan", aggregate, """{}"""),
            TestModel.Record("use-case", "use-case/lending.borrow-copy", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"), """{}"""),
            TestModel.Record("use-case", "use-case/lending.list-loans", PathAt(root, ".litespec", "behavior", "modules", "lending", "use-cases", "list-loans", "list-loans.yaml"), """{}"""),
            TestModel.Record("result", "result/borrow-copy.borrowed", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"), """{}"""),
            TestModel.Record("scenario", "scenario/borrow-copy.borrowing-succeeds", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "use-cases", "borrow-copy", "borrow-copy.yaml"), """{}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-borrowed", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-borrowed", "loan-borrowed.yaml"), """{}"""),
            TestModel.Record("domain-event", "domain-event/loan.loan-returned", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "domain-events", "loan-returned", "loan-returned.yaml"), """{}"""),
            TestModel.Record("rule", "rule/loan.loan-period", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "rules", "loan-period", "loan-period.yaml"), """{}"""),
            TestModel.Record("rule", "rule/lending.max-renewals", PathAt(root, ".litespec", "behavior", "modules", "lending", "rules", "max-renewals", "max-renewals.yaml"), """{}"""),
            TestModel.Record("rule", "rule/pricing.rounding", PathAt(root, ".litespec", "behavior", "rules", "rounding", "rounding.yaml"), """{}"""),
            TestModel.Record("reaction", "reaction/lending.send-due-notice", PathAt(root, ".litespec", "behavior", "modules", "lending", "reactions", "send-due-notice", "send-due-notice.yaml"), """{}"""),
            TestModel.Record("job", "job/lending.scan-due", PathAt(root, ".litespec", "behavior", "modules", "lending", "jobs", "scan-due", "scan-due.yaml"), """{}"""),
            TestModel.Record("notification", "notification/lending.loan-due", PathAt(root, ".litespec", "behavior", "modules", "lending", "notifications", "loan-due", "loan-due.yaml"), """{}"""),
            TestModel.Record("setting", "setting/lending.max-renewals", PathAt(root, ".litespec", "behavior", "modules", "lending", "settings", "max-renewals", "max-renewals.yaml"), """{}"""),
            TestModel.Record("module-event", "module-event/lending.loan-borrowed", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "module-events", "loan-borrowed", "loan-borrowed.yaml"), """{}"""),
            TestModel.Record("integration-event", "integration-event/loan-borrowed", PathAt(root, ".litespec", "behavior", "modules", "lending", "aggregates", "loans", "integration-events", "loan-borrowed", "loan-borrowed.yaml"), """{}"""),
            TestModel.Record("permission", "permission/borrow-copy", PathAt(root, ".litespec", "behavior", "modules", "lending", "permissions.yaml"), """{}"""),
            TestModel.Record("entry-point", "entry-point/library-app", PathAt(root, ".litespec", "behavior", "entry-points", "library-app", "entry-point.yaml"), """{}"""),
            TestModel.Record("screen", "screen/library-app.loans", PathAt(root, ".litespec", "behavior", "entry-points", "library-app", "screens", "library-app.loans", "library-app.loans.yaml"), """{}"""),
            TestModel.Record("external-system", "external-system/text-gateway", PathAt(root, ".litespec", "behavior", "external-systems", "text-gateway", "text-gateway.yaml"), """{}"""),
            TestModel.Record("external-system", "external-system/lending-printer", PathAt(root, ".litespec", "behavior", "modules", "lending", "external-systems", "lending-printer", "lending-printer.yaml"), """{}"""),
            TestModel.Record("runbook", "runbook/clear-stuck-holds", PathAt(root, ".litespec", "implementation", "runbooks", "clear-stuck-holds", "clear-stuck-holds.yaml"), """{}"""),
            TestModel.Record("runbook", "runbook/lending-nightly", PathAt(root, ".litespec", "implementation", "modules", "lending", "runbooks", "lending-nightly", "lending-nightly.yaml"), """{}"""),
            TestModel.Record("waiver", "waiver/shelf-check-bypass", PathAt(root, ".litespec", "governance", "waivers", "shelf-check-bypass", "shelf-check-bypass.yaml"), """{"kind": "gap", "waives": ["use-case-unimplemented"], "appliesTo": ["use-case/lending.borrow-copy"], "reason": "Borrowing waits for its handler.", "closedBy": ["waiver/shelf-check-bypass"], "exitWhen": "The handler ships.", "expiresOn": "2999-01-01"}"""),
            TestModel.Record("waiver", "waiver/lending-waiver", PathAt(root, ".litespec", "governance", "modules", "lending", "waivers", "lending-waiver", "lending-waiver.yaml"), """{"kind": "gap", "waives": ["use-case-unimplemented"], "appliesTo": ["use-case/lending.borrow-copy"], "reason": "Borrowing waits for its handler.", "closedBy": ["waiver/lending-waiver"], "exitWhen": "The handler ships.", "expiresOn": "2999-01-01"}"""));

        Assert.Empty(Run(model));
    }

    /// <summary>Term Outside Glossary Reports.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void TermOutsideGlossaryReports()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "intent", "goals", "stray-term.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("term", "term/stray", file, """{}"""));

        var finding = Assert.Single(Run(model), found => found.Code == "record-placement-invalid");
        Assert.Equal("G", finding.Tier);
        Assert.Equal("Term 'term/stray' sits in 'intent/goals', but terms live in 'glossary.yaml'.", finding.Message);
        Assert.Equal("term/stray", finding.Subject);
    }

    /// <summary>Term In Glossary Passes.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void TermInGlossaryPasses()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "glossary.yaml");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("term", "term/loan", file, """{}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Record Outside Record Roots Skipped.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void RecordOutsideRecordRootsSkipped()
    {
        using var temp = TestCli.Temp("checks");
        var model = TestModel.Model(
            TestModel.Config(temp.Path),
            TestModel.Record("feature", "feature/hold-queue", Path.Combine(temp.Path, "holds.yaml"), """{}"""));

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>Derived Record Skipped.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void DerivedRecordSkipped()
    {
        using var temp = TestCli.Temp("checks");
        var file = PathAt(temp.Path, ".litespec", "proof", "register.yaml");
        using var document = JsonDocument.Parse("{}");
        var derived = new LiteSpec.Cli.Model.Records.Record
        {
            Type = "result",
            Id = "result/borrow-copy.forbidden",
            Title = "Forbidden",
            File = file,
            Line = 1,
            IsEntry = true,
            Derived = true,
            Raw = document.RootElement.Clone(),
        };
        var model = TestModel.Model(TestModel.Config(temp.Path), derived);

        Assert.DoesNotContain(Run(model), found => found.Code == "record-placement-invalid");
    }

    /// <summary>The findings the folder checks raise.</summary>
    /// <param name="model">The model to run the checks against.</param>
    /// <returns>The findings in walk and model order.</returns>
    static List<Finding> Run(ProjectModel model)
    {
        var findings = new List<Finding>();
        FolderChecks.Run(model, findings);
        return findings;
    }

    /// <summary>A record file path under the root, with its folders created.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="parts">The path parts under the root.</param>
    /// <returns>The record file path; the file itself is left unwritten.</returns>
    static string PathAt(string root, params string[] parts)
    {
        var path = Path.Combine([root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    /// <summary>A folder under the root, created.</summary>
    /// <param name="root">The consumer root folder.</param>
    /// <param name="parts">The path parts under the root.</param>
    /// <returns>The folder path.</returns>
    static string DirAt(string root, params string[] parts)
    {
        var path = Path.Combine([root, .. parts]);
        Directory.CreateDirectory(path);
        return path;
    }
}
