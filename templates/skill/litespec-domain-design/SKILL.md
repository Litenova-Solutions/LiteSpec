---
name: litespec-domain-design
description: Design a Domain aggregate, value object hierarchy, domain service, or rulebook in a LiteSpec .NET backend. Load before adding or restructuring Domain types.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Domain Design Skill

This skill designs the Domain layer of a LiteSpec .NET backend, using the spending module of Claimwick, the expense product, in every example.

It is version-locked to the LiteSpec release that synced it into `.agents/skills/`. When the copy drifts, `litespec sync --check` reports it.

Hand-written Domain code lives only in the eight hand-written slots: the hand-written root file of slot 1, and the pure slots 5 to 8. Every other Domain file is sealed generated code that `litespec sync` owns; never hand-edit a `.generated.cs` file.

## Place New Behavior with Four Questions

Ask these questions in order. The first question answered with yes names the home.

1. Does one aggregate act on it? Place the behavior in a use-case folder: `Domain/Expenses/UseCases/ApproveExpense/Expense.ApproveExpense.cs`.
2. Does it guard one value or one collection? Place the invariant on that value object in `Domain/Expenses/Values/`.
3. Does it compute across aggregates with no natural owner and no stored state, rarely? Place the pure calculation in `Domain/Services/` under the domain service discipline below.
4. Is it a dated constant with no behavior, such as a rate or a deadline? Place the data in `Rulebooks/` as concrete data with zero interfaces and zero dependency injection.

A behavior that answers no to every question is missing its concept. Stop and name the concept before writing code.

## Shape the Root Files

The generated root file declares one `partial void {Act}Body(...)` per act. The hand-written root file `Domain/Expenses/Expense.cs` is slot 1: it holds the lifecycle, the transitions, and the implementations of those partial hooks, and nothing else.

Partial root files named `Expense.*.cs` appear only inside `UseCases/{UseCase}/` once `UseCases/` exists, never beside the root.

The identifier file is sealed generated code at `Identifiers/ExpenseId.generated.cs`: a small struct over one version 7 `Guid` that turns away empty values and parses route text through `IParsable<ExpenseId>`.

The repository is sealed generated code at `Infrastructure/Persistence/Expenses/ExpenseRepository.generated.cs`. It loads and stages one aggregate with throwing `GetByIdAsync`, nullable `FindBy...Async` where absence is normal, `Store`, and `Remove`. No hand-written companion file may stand beside it.

## Model Values and Closed Sets

A value object is an immutable record with no base type, no setter, and one named creation method that runs every check the type declares. Value objects are pure slot 5 hand-written code in `Domain/Expenses/Values/`.

A closed set is an abstract record with one sealed case per value, and each case carries its own data instead of sharing nullable fields on the base.

A boundary turns a label into a case through `FromCode`, and an unrecognized label becomes a validation failure, never a default case.

## Raise Events and Refusals

A domain event is sealed generated code in `Events/`, named for the aggregate and the fact, such as `Events/ExpenseApprovedDomainEvent.generated.cs`.

A refused Domain rule gets its own sealed generated exception type with a stable refusal code, such as `Exceptions/ExpenseTitleRequiredDomainException.generated.cs`. The root throws it; no hand-written partial companion stands beside it.

## Expose the Lifecycle Through One State

The aggregate exposes its lifecycle through one `State` property backed by the sealed generated state record at `States/ExpenseState.generated.cs`, an abstract record with one sealed record per state.

Each state record carries only its own data, such as the approver and the decided time on the approved state.

The root methods own the transitions between states, and kind-specific facts sit on sealed closed-set cases instead of parallel nullable fields on the root.

## Keep Children Inside the Aggregate

A child entity lives in `Entities/` as a sealed class with its own typed identity, and the folder is omitted when the aggregate has no children. Entities are pure slot 5 hand-written code.

The root creates, finds, and changes its children through business methods, with construction and mutation internal or private.

## Keep Domain Services Rare and Stateless

A rare stateless calculation with no natural aggregate owner lives in `Domain/Services/` as `{Concept}DomainService.cs` and takes and returns Domain values only. Policies in `Policies/{Root}{Concept}Policy.cs` are the usual home for a pure rule; a domain service is the exception.

Finding `LS1023` enforces the discipline: at most three Domain-only dependencies, zero repositories, zero `Ports/` interfaces, at most 150 lines, at most three public methods, at most five domain services per module, and never `static`. The name never stacks a service suffix twice, such as `ExpenseServiceDomainService`, and no `Domain/Services/Models/` folder exists.

The service reads no persistence, sends no message, keeps no clock, and calls no provider; Application supplies every outside value as an argument.

The root calls the service inside its own method, or Application passes the plain service result into a root method as an input.

## Hold Each Aggregate in Eight Folders

An aggregate holds `States/`, `Entities/`, `Values/`, `Identifiers/`, `Events/`, `Exceptions/`, `Policies/`, and `UseCases/` beside its hand-written root file `Expense.cs`. The `Policies/` folder holds pure slot 5 policy code.

An aggregate of 10 or fewer files may omit `UseCases/` and any empty hand-written folder.

These names never appear under a `Domain/` aggregate: `Snapshots/`, `Events/Models/`, or a type named `*Facts`, `*Spec`, or `*Queries`.

## Keep the Aggregate Inside Its Cohesion Budget

Finding `LS1028` caps one aggregate root at 500 executable lines and 25 public members, summed across all partial root files. When the root reaches the cap, split the next act into its use-case partial file or name the missing concept; never grow a second root beside it.

## Name Every File After Its Owner

An act on an aggregate lives in `Expense.ApproveExpense.cs` inside `UseCases/ApproveExpense/`, never in a generically named file.

An event file carries the aggregate and the fact, and an exception file carries the refused rule, each as its sealed generated file.

No file is named `Helper`, `Manager`, `Util`, `Common`, or `Shared`, and no folder carries those names either. Finding `LS3010` bans vague production names, including every `*Factory` class suffix outside the Kernel.

## Refuse Four Shortcuts

Each pair shows the shortcut first and the design second.

Do not instantiate a stateless class to call one procedure. BAD:

```csharp
var total = new ExpenseCalculator().Total(expense);
```

GOOD:

```csharp
var total = expense.Total();
```

Do not bypass the root with a static aggregate shortcut. BAD:

```csharp
Expense.Approve(expenseId, approverId);
```

GOOD:

```csharp
var expense = await expenses.GetByIdAsync(expenseId, cancellationToken);
expense.Approve(approverId, handledAt);
expenses.Store(expense);
```

Do not smuggle inputs through a throwaway constructor bag. BAD:

```csharp
_ = new ExpenseDraft(title, employeeId, receipt, notes, tags);
```

GOOD:

```csharp
var title = ExpenseTitle.Create(rawTitle);
var receipt = Receipt.Attach(rawReceipt);
```

Do not hide constant data behind an interface. BAD:

```csharp
public interface IApprovalThresholds { Money LimitFor(EmployeeLevel level); }
```

GOOD:

```csharp
public static class ApprovalThresholds { public static Money LimitFor(EmployeeLevel level) => ...; }
```
