# Smoke Testing

Run the Slim Todo Reference App smoke lane to prove that a LiteSpec change still generates, builds, and boots a small end to end application. This page is for a LiteSpec maintainer who changes the CLI, the model, the analyzers, or the templates and needs one bounded application to show the break before a consumer repository does.

The lane lives at `apps/smoke/TodoReference/` and never joins `LiteSpec.slnx`. The verify ladder runs it as the `todo-smoke` step, and each future pull request pays for it so a generator or analyzer break fails the pull request that introduced it.

## Prerequisites

Start with a built LiteSpec tree, because the first lane step reads the compiled CLI with `--no-build`. Run `dotnet build LiteSpec.slnx` once, or run the full verify ladder, which builds before it reaches the smoke lane.

Read [Testing](../quality/testing.md) for the proof rules the smoke tests follow, and [Continuous Integration](../quality/ci.md) for the gates each pull request runs.

## Procedure

1. Run the full verify ladder with `bash .agents/plans/v7-factory-hardening/verify.sh <out-dir>`. The ladder runs the `todo-smoke` step after the build, provisions, validate, and unit test steps, and writes the lane output to `<out-dir>/todo-smoke.log`.
2. To run only the smoke lane, run `bash apps/smoke/TodoReference/run-smoke.sh` from the repository root. The script changes to the repository root itself, so the working directory does not matter.
3. Read the four step headers in order. The `sync-check` step runs `dotnet run --project apps/cli/src/LiteSpec.Cli --no-build -- sync --root apps/smoke/TodoReference --check` and fails when any generated file differs from what the records produce.
4. Read the `build` step next. It runs `dotnet build apps/smoke/TodoReference/apps/api/TodoReference.slnx` and must finish with 0 warnings and 0 errors while the LiteSpec analyzers and the model bridge file stay active.
5. Read the `smoke-tests` step next. It runs `dotnet test --project apps/smoke/TodoReference/apps/api/tests/TodoReference.SmokeTests/TodoReference.SmokeTests.csproj --no-build`, which boots the host in `TodoReferenceOpenApiSmokeTests` and `TodoReferenceRuntimeSmokeTests` and enforces the size caps in `TodoSmokeBudgetTests`.
6. Read the `strict-typescript-check` step last. It runs `tsc --noEmit` against `apps/smoke/TodoReference/apps/web/tsconfig.json`, which sets `strict: true` and `noUncheckedIndexedAccess: true` over the generated scenarios and screen contracts.
7. Treat the first failing step as the result. The script stops at that step and exits nonzero, and the verify ladder marks `todo-smoke` as failed and names its log file.

## Check

Confirm the lane result by check:

- `bash apps/smoke/TodoReference/run-smoke.sh` exits 0, and all four step headers print with no error output.
- The build step reports 0 warnings and 0 errors, and the test step reports every smoke test passed.
- `TodoSmokeBudgetTests` passes, so the app stays inside the permanent hard size caps below.

### Permanent Hard Size Caps

The caps are permanent. A change that grows the app past a cap fails `TodoSmokeBudgetTests` in the same pull request, and the fix removes or consolidates app surface instead of raising a cap.

| Surface | Cap | Names at the cap |
|:---|:---|:---|
| Modules under `apps/api/src/Modules/` | 2 | `TodoReference.Tasks`, `TodoReference.Reminders` |
| Aggregates across all modules | 3 | `TodoList`, `TodoItem`, `ReminderSchedule` |
| Use cases across all modules | 8 | `CreateTodoList`, `AddTodoItem`, `CompleteTodoItem`, `ListTodoItems`, `ReadPublicTodoSummary`, `ScheduleReminder`, `SendDueReminders`, `SyncReminderInbox` |
| Hand-written `.cs` files under `apps/api/src/` | 25 | Excludes `*.generated.cs` and any file under `obj/` or `bin/` |

### Coverage Matrix

Fifteen failure classes pack into the eight use cases, so one small app covers each class once.

| Use case | Module | Classes it covers |
|:---|:---|:---|
| `CreateTodoList` | `TodoReference.Tasks` | Session-bound input kept off the HTTP request, `create-conflict` idempotency with a 409 duplicate response, runtime audit reason, recent sign-in access |
| `AddTodoItem` | `TodoReference.Tasks` | Optional `tags` collection, `priority` bounds 1 to 5, 422 status on an empty `TodoListId`, integration event with primitive fields only, `TodoListSummary` projection update |
| `CompleteTodoItem` | `TodoReference.Tasks` | State transition with persisted `CompletedAt` read from raw JSONB, empty typed identifier round trip through JSON and the outbox |
| `ListTodoItems` | `TodoReference.Tasks` | Array query binding through `[AsParameters]`, non-nullable query parameters in the OpenAPI document |
| `ReadPublicTodoSummary` | `TodoReference.Tasks` | Tenantless public access with a stated reason, system access beside the grant |
| `ScheduleReminder` | `TodoReference.Reminders` | Cross-module reaction on the integration event, dispatch through the generated command factory |
| `SendDueReminders` | `TodoReference.Reminders` | Recurring command with a single-instance pass, system execution identity, positive hold duration |
| `SyncReminderInbox` | `TodoReference.Reminders` | Fan-out worker as a hand-written `BackgroundService` over generated schedule constants |

The runtime tests boot the real host and drive the five HTTP endpoints: create list, add item, complete item, list items, and read public summary. They assert the 201, 409, and 422 responses, the anonymous public read, the reaction that stores a `ReminderSchedule`, and the recurring pass the `BackgroundPassGate` admits or suppresses. The OpenAPI tests fetch `/openapi/v1.json` and assert that `actingAccountId` stays off the request schema and that strongly typed identifiers render as `type: "string"` with `format: "uuid"`.
