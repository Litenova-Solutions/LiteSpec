using System.Text.Json;
using __NAMESPACE__.Health.Domain.HealthChecks;
using __NAMESPACE__.Health.Domain.HealthChecks.Events;
using __NAMESPACE__.Health.Domain.HealthChecks.Identifiers;
using __NAMESPACE__.Health.Domain.HealthChecks.States;
using __NAMESPACE__.Platform.Persistence;

namespace __NAMESPACE__.Domain.Tests.Health.HealthChecks.RecordCheckIn;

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
        // Arrange
        var id = HealthCheckId.From(Guid.CreateVersion7());
        var recordedAt = new DateTimeOffset(2026, 11, 15, 9, 0, 0, TimeSpan.Zero);

        // Act
        var checkIn = HealthCheck.Record(id, recordedAt, "Morning check-in.");

        // Assert
        Assert.Equal(id, checkIn.Id);
        Assert.Equal(recordedAt, checkIn.RecordedAt);
        Assert.Equal("Morning check-in.", checkIn.Note);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, checkIn.State.Code);
        var domainEvent = Assert.Single(checkIn.StagedDomainEvents);
        Assert.IsType<HealthCheckCheckInRecordedDomainEvent>(domainEvent);
    }

    /// <summary>A typed identifier round-trips through the store JSON as its bare GUID.</summary>
    /// <proves>litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers</proves>
    [Fact]
    public void Typed_identifier_round_trips_through_store_json()
    {
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        var id = HealthCheckId.From(Guid.Parse("0190a000-0000-7000-8000-000000000001"));

        // Act
        var json = JsonSerializer.Serialize(id, options);
        var roundTripped = JsonSerializer.Deserialize<HealthCheckId>(json, options);

        // Assert
        Assert.Equal($"\"{id.Value}\"", json);
        Assert.Equal(id, roundTripped);
    }

    /// <summary>A stored check-in loads without its constructor and holds no staged events.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void Stored_check_in_loads_with_initialized_domain_events()
    {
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
        Assert.NotNull(loaded);
        Assert.Equal(id, loaded.Id);
        Assert.Equal(recordedAt, loaded.RecordedAt);
        Assert.Equal("Morning check-in.", loaded.Note);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, loaded.State.Code);
        Assert.Empty(loaded.StagedDomainEvents);
        Assert.Empty(loaded.DrainDomainEvents());
    }

    /// <summary>A code-only state stores as its bare code and reads back as its sealed record.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums</proves>
    [Fact]
    public void Code_only_state_round_trips_as_bare_code()
    {
        // Arrange
        var options = new JsonSerializerOptions();
        StoreJson.Configure(options);
        HealthCheckState state = HealthCheckState.FromCode(HealthCheckRecordedState.RecordedCode);

        // Act
        var json = JsonSerializer.Serialize(state, options);
        var roundTripped = JsonSerializer.Deserialize<HealthCheckState>(json, options);

        // Assert
        Assert.Equal("\"recorded\"", json);
        Assert.IsType<HealthCheckRecordedState>(roundTripped);
        Assert.Equal(HealthCheckRecordedState.RecordedCode, roundTripped!.Code);
    }

    /// <summary>A state record with payload properties round-trips its code and payload together.</summary>
    /// <proves>litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records</proves>
    [Fact]
    public void Payload_state_round_trips_code_and_payload()
    {
        // Arrange
        var options = new JsonSerializerOptions();
        options.Converters.Add(new CodedClosedSetJsonConverterFactory(new HashSet<Type>()));
        PayloadState state = new PayloadRecordedState("retry-later");

        // Act
        var json = JsonSerializer.Serialize(state, options);
        var roundTripped = JsonSerializer.Deserialize<PayloadState>(json, options);

        // Assert
        Assert.Contains("\"code\"", json);
        Assert.Contains("retry-later", json);
        var payload = Assert.IsType<PayloadRecordedState>(roundTripped);
        Assert.Equal("recorded-with-reason", payload.Code);
        Assert.Equal("retry-later", payload.Reason);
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
