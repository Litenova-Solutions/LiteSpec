using AwesomeAssertions;
using AwesomeAssertions.Execution;
using System.Text.Json;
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

    /// <summary>A typed identifier round-trips through the store JSON as its bare GUID.</summary>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact]
    public void Typed_identifier_round_trips_through_store_json()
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
    }

    /// <summary>A stored check-in loads without its constructor and holds no staged events.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void Stored_check_in_loads_with_initialized_domain_events()
    {
        using var scope = new AssertionScope();
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        var id = HealthCheckId.From(Guid.CreateVersion7());
        var recordedAt = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);
        var stored = HealthCheck.Record(id, recordedAt, "Morning check-in.");
        var json = JsonSerializer.Serialize(stored, options);

        // Act
        var loaded = JsonSerializer.Deserialize<HealthCheck>(json, options);

        // Assert
        loaded.Should().NotBeNull();
        loaded.Id.Should().Be(id);
        loaded.RecordedAt.Should().Be(recordedAt);
        loaded.Note.Should().Be("Morning check-in.");
        loaded.State.Code.Should().Be(HealthCheckRecordedState.RecordedCode);
        loaded.StagedDomainEvents.Should().BeEmpty();
        loaded.DrainDomainEvents().Should().BeEmpty();
    }

    /// <summary>A code-only state stores as its bare code and reads back as its sealed record.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact]
    public void Code_only_state_round_trips_as_bare_code()
    {
        using var scope = new AssertionScope();
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        HealthCheckState state = HealthCheckState.FromCode(HealthCheckRecordedState.RecordedCode);

        // Act
        var json = JsonSerializer.Serialize(state, options);
        var roundTripped = JsonSerializer.Deserialize<HealthCheckState>(json, options);

        // Assert
        json.Should().Be("\"recorded\"");
        roundTripped.Should().BeOfType<HealthCheckRecordedState>();
        roundTripped!.Code.Should().Be(HealthCheckRecordedState.RecordedCode);
    }

    /// <summary>A state record with payload properties round-trips its code and payload together.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void Payload_state_round_trips_code_and_payload()
    {
        using var scope = new AssertionScope();
        // Arrange
        var options = new JsonSerializerOptions();
        options.Converters.Add(new CodedClosedSetJsonConverterFactory(new HashSet<Type>()));
        PayloadState state = new PayloadRecordedState("retry-later");

        // Act
        var json = JsonSerializer.Serialize(state, options);
        var roundTripped = JsonSerializer.Deserialize<PayloadState>(json, options);

        // Assert
        json.Should().Contain("\"code\"");
        json.Should().Contain("retry-later");
        roundTripped.Should().BeOfType<PayloadRecordedState>();
        var payload = (PayloadRecordedState)roundTripped;
        payload.Code.Should().Be("recorded-with-reason");
        payload.Reason.Should().Be("retry-later");
    }

    /// <summary>One payload-bearing state hierarchy of the persistence round trip.</summary>
    private abstract record PayloadState
    {
        /// <summary>The stored code of the state.</summary>
        public abstract string Code { get; }

        /// <summary>Reads a state back from its stored code.</summary>
        /// <param name="code">The stored code.</param>
        /// <returns>The state the code names.</returns>
        /// <exception cref="ArgumentException">The code names no payload state.</exception>
        public static PayloadState FromCode(string code) =>
            code switch
            {
                "recorded-with-reason" => new PayloadRecordedState("retry-later"),
                _ => throw new ArgumentException($"The payload state '{code}' is unknown.", nameof(code)),
            };
    }

    /// <summary>The payload-bearing recorded state: its code plus the reason it carries.</summary>
    /// <param name="Reason">The reason the state carries.</param>
    private sealed record PayloadRecordedState(string Reason) : PayloadState
    {
        /// <inheritdoc />
        public override string Code => "recorded-with-reason";
    }
}
