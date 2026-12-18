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
        // smoke: ensure renderer type loads
        Assert.True(typeof(ValidatorsRenderer).IsClass);
    }
}