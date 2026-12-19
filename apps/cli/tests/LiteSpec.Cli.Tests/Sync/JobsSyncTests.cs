using System.Text.Json;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using LiteSpec.Model;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

/// <summary>
///     Proves jobs dispatching a command use case resolve the command namespace from the
///     declared command type (falling back to the record-derived message namespace), and
///     never emit a parameterless command construction the declared type cannot accept.
/// </summary>
/// <proves>litespec/core/model#sync-record-determined-code-from-the-records</proves>
public sealed class JobsSyncTests
{
    [Fact]
    public void JobDispatchingInternalModuleCommandResolvesApplicationInputsNamespace()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: reaction-dispatch
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var commandFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "UseCases", "Module", "SweepStaleDrafts", "Inputs");
        Directory.CreateDirectory(commandFolder);
        File.WriteAllText(
            Path.Combine(commandFolder, "SweepStaleDraftsCommand.cs"),
            """
            namespace Claimwick.Spending.Application.UseCases.Module.SweepStaleDrafts.Inputs;

            internal sealed record SweepStaleDraftsCommand();
            """);

        var command = UseCaseRecord(
            temp.Path,
            "use-case/spending.sweep-stale-drafts",
            "spending",
            """
            {
              "title": "Sweep Stale Drafts",
              "kind": "command",
              "inputs": []
            }
            """);
        var job = JobRecord(
            "job/spending.sweep-stale-drafts",
            "spending",
            """
            {
              "title": "Sweep Stale Drafts",
              "kind": "scheduled",
              "schedule": { "every": "PT15M" },
              "effects": [ { "runs": "use-case/spending.sweep-stale-drafts" } ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), command, job);
        var recurringPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));
        var dispatchPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch"));

        Assert.Empty(recurringPlan.Errors);
        Assert.Empty(dispatchPlan.Errors);

        var registration = Assert.Single(recurringPlan.Files, file => file.AbsolutePath.EndsWith("SweepStaleDraftsRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Claimwick.Spending.Application.UseCases.Module.SweepStaleDrafts.Inputs;", registration.Content);
        Assert.DoesNotContain(".Contracts.", registration.Content);
        Assert.Contains("new SweepStaleDraftsCommand()", registration.Content);

        var jobFile = Assert.Single(dispatchPlan.Files, file => file.AbsolutePath.EndsWith("SweepStaleDraftsJob.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Claimwick.Spending.Application.UseCases.Module.SweepStaleDrafts.Inputs;", jobFile.Content);
        Assert.DoesNotContain(".Contracts.", jobFile.Content);
        Assert.Contains("new SweepStaleDraftsCommand()", jobFile.Content);
    }

    [Fact]
    public void JobDispatchingCommandRequiringConstructorParameterDoesNotEmitParameterlessConstruction()
    {
        using var temp = PrepareClaimwickFixture(
            """
            sync:
            - kind: use-case-messages
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: recurring-jobs
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            - kind: reaction-dispatch
              stack: dotnet
              path: apps/api/src/Modules/Claimwick.{Module}
              namespace: Claimwick.{Module}
            """);

        var commandFolder = Path.Combine(
            temp.Path, "apps", "api", "src", "Modules", "Claimwick.Spending",
            "Application", "UseCases", "Module", "PurgeStaleDrafts", "Inputs");
        Directory.CreateDirectory(commandFolder);
        File.WriteAllText(
            Path.Combine(commandFolder, "PurgeStaleDraftsCommand.cs"),
            """
            namespace Claimwick.Spending.Application.UseCases.Module.PurgeStaleDrafts.Inputs;

            internal sealed record PurgeStaleDraftsCommand(string TenantId);
            """);

        var command = UseCaseRecord(
            temp.Path,
            "use-case/spending.purge-stale-drafts",
            "spending",
            """
            {
              "title": "Purge Stale Drafts",
              "kind": "command",
              "inputs": []
            }
            """);
        var job = JobRecord(
            "job/spending.purge-stale-drafts",
            "spending",
            """
            {
              "title": "Purge Stale Drafts",
              "kind": "scheduled",
              "schedule": { "every": "PT15M" },
              "effects": [ { "runs": "use-case/spending.purge-stale-drafts" } ]
            }
            """);

        var model = TestModel.Model(TestModel.Config(temp.Path), command, job);
        var recurringPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "recurring-jobs"));
        var dispatchPlan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "reaction-dispatch"));

        Assert.Empty(recurringPlan.Errors);
        Assert.Empty(dispatchPlan.Errors);

        var registration = Assert.Single(recurringPlan.Files, file => file.AbsolutePath.EndsWith("PurgeStaleDraftsRecurringRegistration.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Claimwick.Spending.Application.UseCases.Module.PurgeStaleDrafts.Inputs;", registration.Content);
        Assert.DoesNotContain("new PurgeStaleDraftsCommand()", registration.Content);
        Assert.Contains("PurgeStaleDraftsCommand? command = null;", registration.Content);

        var jobFile = Assert.Single(dispatchPlan.Files, file => file.AbsolutePath.EndsWith("PurgeStaleDraftsJob.generated.cs", StringComparison.Ordinal));
        Assert.Contains("using Claimwick.Spending.Application.UseCases.Module.PurgeStaleDrafts.Inputs;", jobFile.Content);
        Assert.DoesNotContain("new PurgeStaleDraftsCommand()", jobFile.Content);
        Assert.Contains("PurgeStaleDraftsCommand? command = null;", jobFile.Content);
    }

    private static TempFolder PrepareClaimwickFixture(string syncYaml)
    {
        var temp = ModelFixture.Prepare("small");
        var projectFile = Path.Combine(temp.Path, ".litespec", "project.yaml");

        File.WriteAllText(
            projectFile,
            File.ReadAllText(projectFile).Replace(
                "apps/api/src/Modules/Library.Lending",
                "apps/api/src/Modules/Claimwick.Spending\n    kernel: apps/api/src/Claimwick.Kernel",
                StringComparison.Ordinal));
        Directory.CreateDirectory(Path.Combine(temp.Path, "apps", "api", "src", "Claimwick.Kernel"));
        File.AppendAllText(projectFile, "\n" + syncYaml.TrimEnd() + "\n");
        return temp;
    }

    private static Record UseCaseRecord(string root, string id, string module, string json)
    {
        var rootEl = JsonElement.Parse(json);
        var title = rootEl.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
        var leaf = Identifiers.TrySplit(id, out _, out _, out var holder) ? holder : id;
        var file = Path.Combine(root, ".litespec", "behavior", "modules", module, "use-cases", leaf, $"{leaf}.yaml");
        return new Record
        {
            Type = RecordTypes.UseCase,
            Id = id,
            Title = title,
            Module = module,
            File = file,
            Raw = rootEl,
        };
    }

    private static Record JobRecord(string id, string module, string json)
    {
        var root = JsonElement.Parse(json);
        var title = root.TryGetProperty("title", out var t) ? t.GetString() ?? id : id;
        return new Record
        {
            Type = RecordTypes.Job,
            Id = id,
            Title = title,
            Module = module,
            Raw = root,
        };
    }
}
