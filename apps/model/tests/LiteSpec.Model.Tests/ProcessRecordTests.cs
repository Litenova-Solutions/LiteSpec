using System;
using System.Collections.Generic;
using System.Linq;
using LiteSpec.Model;

namespace LiteSpec.Model.Tests;

/// <summary>Proves the process record type, its home, its fields and its links are registered.</summary>
public sealed class ProcessRecordTests
{
    /// <summary>The process is a Behavior record type with a home, and composition has no record type.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ProcessIsABehaviorRecordType()
    {
        Assert.Contains("process", RecordTypes.All);
        Assert.Equal("behavior", RecordTypes.LayerByType["process"]);
        Assert.Contains("process", RecordTypes.WithHome);
        Assert.DoesNotContain("composition", RecordTypes.All);
    }

    /// <summary>The process coordinates its participant modules, and triggers, runs and serves keep their targets.</summary>
    /// <proves>litespec/core/model#write-links-on-the-record-that-points</proves>
    [Fact]
    public void ParticipantsLinkModules()
    {
        Assert.True(RecordTypes.LinkTargets["participants"].SetEquals(["module"]));
        Assert.True(RecordTypes.LinkTargets["triggeredBy"].SetEquals(
            ["domain-event", "module-event", "integration-event"]));
        Assert.True(RecordTypes.LinkTargets["runs"].SetEquals(["use-case"]));
        Assert.True(RecordTypes.LinkTargets["serves"].SetEquals(["goal", "flow", "step"]));
    }

    /// <summary>The process is reached through its commands, not by fulfilling requirements or serving flow steps.</summary>
    /// <proves>litespec/core/model#write-links-on-the-record-that-points</proves>
    [Fact]
    public void ProcessServesNoFulfillingOrStepServingRole()
    {
        Assert.DoesNotContain("process", RecordTypes.FulfillingTypes);
        Assert.DoesNotContain("process", RecordTypes.StepServingTypes);
        Assert.DoesNotContain("process", RecordTypes.UpLinkedTypes);
    }

    /// <summary>A process lives in its own folder under its module processes folder, and a wrong folder name is reported.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ProcessHomeIsTheModuleProcessesFolder()
    {
        Assert.Contains("processes", RecordFolders.BehaviorModuleFolders);
        Assert.Equal("behavior/modules/closure/processes/account-closure/account-closure.yaml", RecordFolders.ScaffoldPath("process", "closure", "account-closure"));
        Assert.True(RecordFolders.Places("process", ["behavior", "modules", "closure", "processes", "account-closure"], "account-closure.yaml"));
        Assert.True(RecordFolders.FolderMismatch("process", ["behavior", "modules", "closure", "processes", "wrong"], "account-closure.yaml"));
    }

    /// <summary>A process holds scenarios, and its explanation opens with the trigger before the participants and steps.</summary>
    /// <proves>litespec/core/model#write-every-record-in-its-home</proves>
    [Fact]
    public void ProcessHoldsScenariosAndExplainsTriggerFirst()
    {
        Assert.Contains((RecordTypes.Process, RecordFields.Scenarios, RecordTypes.Scenario), RecordFiles.ChildLists);
        Assert.Equal(
            ["Trigger", "Participants", "Steps"],
            ExplanationSections.RequiredNames(RecordTypes.Process).Take(3).ToList());
    }
}
