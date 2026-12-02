---
name: litespec-domain-design
description: Design a Domain aggregate, value object hierarchy, domain service, or rulebook in a LiteSpec .NET backend. Load before adding or restructuring Domain types.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Domain Design Skill

This skill designs the Domain layer of a LiteSpec .NET backend, using the spending module of Claimwick, the expense product, in every example.

It is version-locked to the LiteSpec release that synced it into `.agents/skills/`. When the copy drifts, `litespec agent sync --check` reports it.

## Place New Behavior with Four Questions

Ask these questions in order. The first question answered with yes names the home.

1. Does one aggregate act on it? Place the behavior in a use-case folder: `Domain/Expenses/UseCases/ApproveExpense/Expense.ApproveExpense.cs`.
2. Does it guard one value or one collection? Place the invariant on that value object in `Domain/Expenses/Values/`.
3. Does it compute across aggregates with no natural owner and no stored state? Place the pure calculation in `Domain/Services/`.
4. Is it a dated constant with no behavior, such as a rate or a deadline? Place the data in `Rulebooks/` as concrete data with zero interfaces and zero dependency injection.

A behavior that answers no to every question is missing its concept. Stop and name the concept before writing code.

## Shape the Root Files

The root file `Expense.cs` holds the lifecycle, the transitions, and the business methods, and nothing else.

The identifier `ExpenseId.cs` is a small struct over one version 7 `Guid` that turns away empty values and parses route text through `IParsable<ExpenseId>`.

The repository `IExpenseRepository.cs` loads and stages one aggregate with throwing `GetByIdAsync`, nullable `FindBy...Async` where absence is normal, `Store`, and `Remove`.

Partial root files named `Expense.*.cs` appear only inside `UseCases/{UseCase}/` once `UseCases/` exists, never beside the root.

## Model Values and Closed Sets

A value object is an immutable record with no base type, no setter, and one named creation method that runs every check the type declares.

A closed set is an abstract record with one sealed case per value, and each case carries its own data instead of sharing nullable fields on the base.

A boundary turns a label into a case through `FromCode`, and an unrecognized label becomes a validation failure, never a default case.

## Raise Events and Refusals

A domain event lives in `Events/` and carries the aggregate and the fact in its name, such as `ExpenseApprovedDomainEvent`.

A refused Domain rule gets its own exception type with a stable refusal code, such as `ExpenseTitleRequiredException`, grouped under `Exceptions/{Concept}/`.

## Expose the Lifecycle Through One State

The aggregate exposes its lifecycle through one `State` property backed by an abstract state record with one sealed record per state.

Each state record carries only its own data, such as the approver and the decided time on the approved state.

The root methods own the transitions between states, and kind-specific facts sit on sealed closed-set cases instead of parallel nullable fields on the root.

## Keep Children Inside the Aggregate

A child entity lives in `Entities/` as a sealed class with its own typed identity, and the folder is omitted when the aggregate has no children.

The root creates, finds, and changes its children through business methods, with construction and mutation internal or private.

## Keep Domain Services Stateless

A stateless calculation with no natural aggregate owner lives in `Domain/Services/` and takes and returns Domain values only.

The service reads no persistence, sends no message, keeps no clock, and calls no provider; Application supplies every outside value as an argument.

The root calls the service inside its own method, or Application passes the plain service result into a root method as an input.

## Hold Each Aggregate in Six Folders

An aggregate holds `States/`, `Entities/`, `Values/`, `Events/`, `Exceptions/`, and `UseCases/` beside its root files `Expense.cs`, `ExpenseId.cs`, and `IExpenseRepository.cs`.

`Values/` and `Exceptions/` group one further level of PascalCase concept folders, such as `Values/Money/`, once they hold related entries.

An aggregate of 10 or fewer files may omit `UseCases/` and any empty grouping folder.

These folders never appear under a `Domain/` aggregate: `Policies/`, `Snapshots/`, or a type named `*Facts`, `*Spec`, or `*Queries`.

## Name Every File After Its Owner

An act on an aggregate lives in `Expense.ApproveExpense.cs` inside `UseCases/ApproveExpense/`, never in a generically named file.

An event file carries the aggregate and the fact, and an exception file carries the refused rule, each under its concept folder.

No file is named `Helper`, `Manager`, `Util`, `Common`, or `Shared`, and no folder carries those names either.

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
