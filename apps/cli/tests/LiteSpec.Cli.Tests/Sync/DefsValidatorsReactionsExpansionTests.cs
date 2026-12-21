using LiteSpec.Cli.Model;
using LiteSpec.Cli.Scaffold;
using LiteSpec.Cli.Model.Records;
using LiteSpec.Cli.Sync;
using LiteSpec.Cli.Tests.Model;
using LiteSpec.Cli.Tests.Model.Checks;
using LiteSpec.Cli.Tests.Support;
using Record = LiteSpec.Cli.Model.Records.Record;

namespace LiteSpec.Cli.Tests.Sync;

public sealed class DefsValidatorsReactionsExpansionTests
{
    [Fact]
    public void DottedHoldAndIdempotencyKeysRenderMemberPaths()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case",
            "use-case/lending.book-room",
            Path.Combine(temp.Path, "book-room.yaml"),
            """{"title": "Book Room", "kind": "command", "access": {"grant": "permission/book-room", "tenant": "own"}, "inputs": [{"name": "bookingDate", "meaning": "Date.", "type": "date-time"}, {"name": "business", "meaning": "Business.", "type": "id", "identifies": "aggregate/lending.business"}], "idempotency": {"mode": "key", "key": "{bookingDate.Year}:{business.Value}"}, "consistency": {"mode": "atomic", "holdMode": "exclusive", "holdKey": "{bookingDate.Year}:{business.Value}"}}""");

        var text = PipelineDefinitionsRenderer.RenderDotnet(
            record,
            "BookRoomCommand",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Definitions",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Inputs");

        Assert.Contains("command.BookingDate.Year", text);
        Assert.Contains("command.Business.Value", text);
    }

    [Fact]
    public void CallerKindsRenderPolicyWrappers()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case",
            "use-case/lending.book-room",
            Path.Combine(temp.Path, "book-room.yaml"),
            """{"title": "Book Room", "kind": "command", "access": {"grant": "permission/book-room", "tenant": "own", "callerKinds": ["person", "service"], "deniedCallerKinds": ["device"]}}""");

        var text = PipelineDefinitionsRenderer.RenderDotnet(
            record,
            "BookRoomCommand",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Definitions",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Inputs");

        Assert.Contains("AccessPolicies.CallerKinds(", text);
        Assert.Contains("AccessPolicies.DenyCallerKinds(", text);
    }

    [Fact]
    public void AuditOutputsTargetRendersWithTargetFromResult()
    {
        using var temp = TestCli.Temp("sync");
        var record = TestModel.Record(
            "use-case",
            "use-case/lending.book-room",
            Path.Combine(temp.Path, "book-room.yaml"),
            """{"title": "Book Room", "kind": "command", "access": {"grant": "permission/book-room", "tenant": "own"}, "audit": {"level": "required", "target": {"from": "outputs", "field": "bookingId"}}}""");

        var text = PipelineDefinitionsRenderer.RenderDotnet(
            record,
            "BookRoomCommand",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Definitions",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Inputs");

        Assert.Contains("WithTargetFromResult<BookRoomCommand, BookRoomCommandResult>", text);
    }

    [Fact]
    public void ReactionHandlerRendersOnRefusalCatchAndNotificationDispatcher()
    {
        var trigger = new ReactionDispatchRenderer.ResolvedTrigger(
            "domain-event/lending.room-booked",
            "RoomBooked",
            "Library.Lending.Domain.Loans.Events",
            "OnRoomBooked",
            new List<ReactionDispatchRenderer.TriggerField>
            {
                new("tenantId", "TenantId", "id", "aggregate/lending.tenant", true),
            });
        var command = new ReactionDispatchRenderer.ResolvedCommand(
            "use-case/lending.book-room",
            "lending",
            "BookRoomCommand",
            "Library.Lending.Application.UseCases.Loans.BookRoom.Inputs",
            "positional",
            new List<ScaffoldPlan.ScaffoldInput>(),
            true,
            "{bookingId}",
            true);
        var effect = new ReactionDispatchRenderer.MappedEffectPair(
            new ReactionDispatchRenderer.MappedDispatch(command, new List<string>(), null, null),
            new ReactionDispatchRenderer.MappedDispatch(command, new List<string>(), null, null));
        var spec = new ReactionDispatchRenderer.ReactionHandlerSpec(
            "reaction/lending.book-room-handler",
            "Book room handler.",
            "lending",
            "BookRoomOnRoomBookedEventHandler",
            "Library.Lending.Application.Reactions.OnRoomBooked",
            "Library",
            trigger,
            new List<ReactionDispatchRenderer.MappedEffectPair> { effect },
            false,
            false,
            NotificationDispatchers: new List<string> { "RoomBookedNotificationDispatcher" });

        var text = ReactionDispatchRenderer.RenderReactionDotnet(spec);

        Assert.Contains("catch (LiteBusMessageDeniedException)", text);
        Assert.Contains("internal sealed class BookRoomOnRoomBookedEventHandler", text);
        Assert.DoesNotContain("partial", text);
        Assert.Contains("RoomBookedNotificationDispatcher", text);
    }

    [Fact]
    public void ValidatorsSuppressorPathIsActualFile()
    {
        using var temp = ModelFixture.Prepare("small");
        File.AppendAllText(
            Path.Combine(temp.Path, ".litespec", "project.yaml"),
            """
            sync:
            - kind: validators
              stack: dotnet
              path: apps/api/src/Modules/Library.{Module}
              namespace: Library.{Module}
            """);

        var useCaseFolder = Path.Combine(
            temp.Path,
            "apps",
            "api",
            "src",
            "Modules",
            "Library.Lending",
            "Application",
            "UseCases",
            "Loans",
            "BorrowCopy");
        Directory.CreateDirectory(useCaseFolder);

        // Deliberately non-canonical file and type names: the hand-written validator
        // implements ICommandValidator<BorrowCopyCommand> from HandBorrowCopyValidator.cs,
        // so a fabricated BorrowCopyCommandValidator.cs path would name no file on disk.
        var suppressorFile = Path.Combine(useCaseFolder, "HandBorrowCopyValidator.cs");
        File.WriteAllText(
            suppressorFile,
            """
            using LiteBus.Commands.Abstractions;

            namespace Library.Lending.Application.UseCases.Loans.BorrowCopy;

            internal sealed class HandBorrowCopyValidator : ICommandValidator<BorrowCopyCommand>
            {
            }
            """);

        var model = ModelBuilder.Build(TestModel.Config(temp.Path));
        var audit = new List<SyncPlan.SyncAuditEntry>();
        var plan = SyncPlan.Build(model, new SyncPlan.SyncBuildOptions(FilterKind: "validators", AuditSink: audit));

        Assert.Empty(plan.Errors);
        Assert.DoesNotContain(
            plan.Files,
            file => file.AbsolutePath.EndsWith("BorrowCopyCommandValidator.generated.cs", StringComparison.Ordinal));

        var entry = Assert.Single(
            audit,
            candidate => candidate.RecordId == "use-case/lending.borrow-copy" && candidate.Status == "suppressed");
        Assert.Equal("validators", entry.Kind);
        Assert.Equal("lending", entry.Module);
        Assert.Equal("method-decl", entry.Trigger);
        Assert.EndsWith("BorrowCopyCommandValidator.generated.cs", entry.TargetPath);
        Assert.Equal(
            "apps/api/src/Modules/Library.Lending/Application/UseCases/Loans/BorrowCopy/HandBorrowCopyValidator.cs",
            entry.SuppressorPath);
        Assert.DoesNotContain("BorrowCopyCommandValidator.cs", entry.SuppressorPath);
        Assert.False(File.Exists(Path.Combine(useCaseFolder, "BorrowCopyCommandValidator.cs")));

        var suppressorOnDisk = Path.Combine(
            temp.Path,
            entry.SuppressorPath!.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(suppressorOnDisk));
        Assert.Equal(suppressorFile, suppressorOnDisk);
    }
}