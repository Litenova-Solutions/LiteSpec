using AwesomeAssertions;
using AwesomeAssertions.Execution;
using System.Text.Json;
using __NAMESPACE__.Health;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Health.Domain.HealthChecks.States;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Health.UnitTests.Health.HealthChecks.RecordCheckIn;

/// <summary>
/// Domain tests of recording a Health check-in through the aggregate act.
/// </summary>
public sealed class RecordCheckInDomainTests
{
    /// <summary>Recording a check-in stores it in the recorded state and raises the recorded event.</summary>
    /// <proves>scenario/record-check-in.recording-a-check-in-succeeds</proves>
    [Fact]
    public void Recording_a_check_in_succeeds()
    {
        using var scope = new AssertionScope();
        // Arrange
        var id = HealthCheckId.From(Guid.CreateVersion7());
        var recordedAt = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);

        // Act
        var checkIn = HealthCheck.Record(id, recordedAt, "Morning check-in.");

        // Assert
        checkIn.Id.Should().Be(id);
        checkIn.RecordedAt.Should().Be(recordedAt);
        checkIn.Note.Should().Be("Morning check-in.");
        checkIn.State.Code.Should().Be(HealthCheckRecordedState.RecordedCode);
        checkIn.StagedDomainEvents.Should().ContainSingle();
        var domainEvent = checkIn.StagedDomainEvents.Single();
        domainEvent.Should().BeOfType<HealthCheckCheckInRecordedDomainEvent>();
    }

    /// <summary>A typed identifier round-trips through the store JSON as its bare GUID, and the empty GUID is refused.</summary>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact]
    public void A_typed_identifier_round_trips_through_the_store_json()
    {
        using var scope = new AssertionScope();
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        var id = HealthCheckId.From(Guid.Parse("0190a000-0000-7000-8000-000000000001"));

        // Act
        var json = JsonSerializer.Serialize(id, options);
        var roundTripped = JsonSerializer.Deserialize<HealthCheckId>(json, options);

        // Assert
        json.Should().Be($"\"{id.Value}\"");
        roundTripped.Should().Be(id);
        Action act = () => JsonSerializer.Deserialize<HealthCheckId>("\"00000000-0000-0000-0000-000000000000\"", options);
        act.Should().Throw<JsonException>();
    }

    /// <summary>A code-only state round-trips through the store JSON as its bare code string.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact]
    public void A_code_only_state_round_trips_as_its_bare_code()
    {
        using var scope = new AssertionScope();
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        HealthCheckState state = new HealthCheckRecordedState();

        // Act
        var json = JsonSerializer.Serialize<HealthCheckState>(state, options);
        var roundTripped = JsonSerializer.Deserialize<HealthCheckState>(json, options);

        // Assert
        json.Should().Be("\"recorded\"");
        roundTripped.Should().BeOfType<HealthCheckRecordedState>();
    }

    /// <summary>A payload-bearing state round-trips through the store JSON with its payload preserved.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void A_payload_state_round_trips_with_its_payload()
    {
        using var scope = new AssertionScope();
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        PayloadState state = new PayloadState.DetailedPayloadState("Needs review.");

        // Act
        var json = JsonSerializer.Serialize<PayloadState>(state, options);
        var roundTripped = JsonSerializer.Deserialize<PayloadState>(json, options);

        // Assert
        roundTripped.Should().Be(state);
        roundTripped.Should().BeOfType<PayloadState.DetailedPayloadState>();
        ((PayloadState.DetailedPayloadState)roundTripped!).Reason.Should().Be("Needs review.");
    }

    /// <summary>The health-check transition matrix declares the recorded creation and disallows nothing else.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void The_health_check_transition_matrix_declares_the_recorded_creation()
    {
        using var scope = new AssertionScope();
        // Arrange
        const string from = "-";

        // Act
        var allowed = HealthAggregateTransitions.HealthCheck.AllowedTransitions();

        // Assert
        allowed.Should().ContainSingle();
        var row = allowed.Single();
        row.From.Should().Be(from);
        row.To.Should().Be("recorded");
        row.MovedBy.Should().Be("use-case/health.record-check-in");
        HealthAggregateTransitions.HealthCheck.IsAllowed("-", "recorded", "use-case/health.record-check-in").Should().BeTrue();
        HealthAggregateTransitions.HealthCheck.DisallowedTransitions().Should().BeEmpty();
        HealthAggregateTransitions.HealthCheck.DisallowedTransitionRefusals().Should().BeEmpty();
    }

    /// <summary>A payload-bearing closed set used only by the serialization test.</summary>
    private abstract record PayloadState
    {
        /// <summary>The stable code the payload state carries.</summary>
        public abstract string Code { get; }

        /// <summary>Reads a payload state back from its stored code.</summary>
        /// <param name="code">The stored code.</param>
        /// <returns>The payload state the code names.</returns>
        /// <exception cref="ArgumentException">The code names no payload state.</exception>
        public static PayloadState FromCode(string code) =>
            code switch
            {
                DetailedPayloadState.DetailedCode => new DetailedPayloadState("Recorded."),
                _ => throw new ArgumentException($"The payload state '{code}' is unknown.", nameof(code)),
            };

        /// <summary>The detailed payload state: its code plus a reason payload.</summary>
        /// <param name="Reason">The reason payload the state carries.</param>
        public sealed record DetailedPayloadState(string Reason) : PayloadState
        {
            /// <summary>The stored code of the detailed payload state.</summary>
            public const string DetailedCode = "detailed";

            /// <inheritdoc />
            public override string Code => DetailedCode;
        }
    }
}
