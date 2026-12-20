# .NET Golden Slice

**Stack:** dotnet

**Concern:** application

A new .NET backend starts from one small working slice building, booting, and passing its checks in under two minutes. The slice holds one aggregate with one command and one query, written as sealed generated files from the records plus the few hand-written hook and pure-slot files the closed taxonomy allows. A team copies this shape for each new use case instead of inventing a second layout.

The slice uses `litespec sync --scaffold` for the hand-written hook and pure-slot files and `litespec sync` for every artifact the records determine (`*.generated.cs`). The [architecture page](architecture.md) states the module layout, and the [persistence page](persistence.md) states how the configured persistence binding stores each aggregate.

## Concepts

### What the Slice Contains

The slice holds a minimal health-check aggregate with one command recording a check-in and one query reading the latest entry. It includes the aggregate root with its generated state records, the two use-case folders with their generated messages, handlers, validators, contexts, definitions, and results, the generated endpoints, the generated persistence configuration and repository for the configured binding, and one probe scenario proving the round trip through the public boundary.

### How Files Are Organized

Only the optional `{Module}Module.cs` hook file, its `{Module}Module.generated.cs` partial beside it, and the project file sit at the module project root. No `Generated/` folder sits at the root: each generated module-level file sits in its explicit home in its layer folder, and no generated file takes a hand-written companion. Each use case still owns its folder under `Application/UseCases/` and its aggregate, and each file in the folder holds one thing.

```text
apps/api/src/Modules/{Product}.Health/{Product}.Health.csproj
apps/api/src/Modules/{Product}.Health/HealthModule.generated.cs
apps/api/src/Modules/{Product}.Health/Application/Startup/
  HealthModuleWiring.generated.cs
apps/api/src/Modules/{Product}.Health/Application/Telemetry/
  TelemetryWiring.generated.cs
apps/api/src/Modules/{Product}.Health/Application/Security/
  Permissions.generated.cs
apps/api/src/Modules/{Product}.Health/Application/Refusals/
  RefusalCodes.generated.cs
apps/api/src/Modules/{Product}.Health/WebApi/Refusals/
  HealthRefusalFields.generated.cs
apps/api/src/Modules/{Product}.Health/Infrastructure/Messaging/
  HealthOutboxWiring.generated.cs
  EventDecisions.generated.cs
apps/api/src/Modules/{Product}.Health/Infrastructure/Persistence/
  HealthPersistenceRegistry.generated.cs
  HealthStoreJsonConfiguration.generated.cs
apps/api/src/Modules/{Product}.Health/Domain/Checks/
  HealthCheck.cs
  HealthCheck.generated.cs
  IHealthCheckRepository.cs
  Identifiers/HealthCheckId.generated.cs
  States/HealthCheckState.generated.cs
  States/HealthCheckTransitions.generated.cs
  Values/HealthCheckNote.cs
  Policies/HealthCheckCompletenessPolicy.cs
  Events/HealthCheckRecordedDomainEvent.generated.cs
  Exceptions/HealthCheckNoteRequiredDomainException.generated.cs
  UseCases/RecordCheckIn/HealthCheck.RecordCheckIn.cs
apps/api/src/Modules/{Product}.Health/Application/UseCases/Checks/RecordCheckIn/
  RecordCheckInHandler.generated.cs
  RecordCheckInValidator.generated.cs
  RecordCheckInContext.generated.cs
  RecordCheckInContextLoader.generated.cs
  Inputs/RecordCheckInCommand.generated.cs
  Outputs/RecordCheckInResult.generated.cs
  Definitions/RecordCheckInCommandAuthorizationDefinition.generated.cs
apps/api/src/Modules/{Product}.Health/Application/UseCases/Checks/ReadCheckIn/
  ReadCheckInHandler.generated.cs
  Inputs/ReadCheckInQuery.generated.cs
  Outputs/ReadCheckInResult.generated.cs
apps/api/src/Modules/{Product}.Health/Infrastructure/Persistence/Checks/
  HealthCheckConfiguration.generated.cs
  HealthCheckRepository.generated.cs
apps/api/src/Modules/{Product}.Health/WebApi/Checks/RecordCheckIn/
  RecordCheckInEndpoint.generated.cs
  Requests/RecordCheckInRequest.generated.cs
  Responses/RecordCheckInResponse.generated.cs
apps/api/src/Modules/{Product}.Health/WebApi/Checks/ReadCheckIn/
  ReadCheckInEndpoint.generated.cs
  Requests/ReadCheckInRequest.generated.cs
  Responses/ReadCheckInResponse.generated.cs
apps/api/tests/{Product}.Health.UnitTests/Domain/Checks/HealthCheckDomainTests.cs
apps/api/tests/{Product}.AcceptanceTests/Scenarios/RecordCheckInScenarioTests.cs
```

### The Four Partial Hook Slots

The generated aggregate root declares `partial void {Act}Body(...)` for each act, and the hand-written `HealthCheck.RecordCheckIn.cs` file implements `RecordCheckInBody` with the check-in logic and the completeness rule from `HealthCheckCompletenessPolicy`. The generated validator declares `partial void ValidateCrossFieldRules(...)`, implemented in a hand-written validator file only when the use case holds a cross-field rule the records do not express; the slice validator is fully declarative, so it stays a sealed generated file with no companion. A simple handler is likewise a sealed generated file with no companion, and the hand-written `ExecuteAsync` hook exists only when the use-case record sets `customHandler: true`. The generated `HealthModule.generated.cs` declares `partial void ConfigureCustomAdapters(...)`, implemented in the optional hand-written `HealthModule.cs` only when the module wires a custom adapter; the slice wires none.

### The Four Pure Hand-Written Slots

The hand-written value object `HealthCheckNote.cs` in `Values/` and the pure single-aggregate policy `HealthCheckCompletenessPolicy.cs` in `Policies/` are the domain pure slot in this slice: business behavior with no generated record shape. The slice holds no rare multi-aggregate domain service, because its only rule belongs to the health-check aggregate and lives in the policy. It holds no read-model projection, external adapter, migration, schema upcaster, or custom UI widget, because the records determine none of them; each of those pure slots appears only in a slice whose records require it. The hand-written test files under the closed test projects are the proof pure slot in this slice.

### How Storage and Proof Work

The generated repository and configuration store the health-check aggregate through the persistence binding the project configures, with the platform serializer and converters for money, typed identifiers, and closed-set discriminators registered once. The slice records one frozen snapshot of the stored form at release time, and the build reads that snapshot through the real mapping. The frozen snapshot proves later field changes still read old rows: without it, a rename or a new value type breaks stored history and the failure appears only in production.

The probe scenario records a check-in through the endpoint and reads it back through the query, asserting the stored entry and the recorded outcome together. A slice without a probe compiles but proves nothing about the wiring between the endpoint, the handler, the store, and the read path. One probe through the public boundary shows a fresh checkout builds, boots, and serves the slice, which is the result a new consumer checks first.

### Related Reading

The [architecture page](architecture.md) states the Kernel, the Platform, and the module folders with each generated file in its explicit home, which the slice follows. The [domain page](domain.md) states the generated states, identifiers, events, exceptions, policies, and domain services the slice uses. The [persistence page](persistence.md) states the repository, the single commit, and the serializer the slice uses.

## Standards

None.

## Conventions

None.
