# Focused Expense Decision

A manager clears one submitted expense by approving or refusing it. That choice is a focused decision page: approval and refusal are mutually exclusive branches with their own commands, while the expense record already holds the facts, the state, and the history.

## Context

A manager clears one submitted expense by approving or refusing it. The expense record holds the facts, the state, and the history, and the decision needs room for two opposite outcomes with their own commands.

Deciding on the record itself would share one header between approval, refusal, reimbursement, and erasure, leaving the choice no room of its own. A second address costs a link, but it gives each branch its own place.

## Options

Two shapes were weighed on the same points: deciding on the record, and deciding on a focused page.

- RecordPage: the manager decides where the facts already sit, with no second address, but two commands with opposite outcomes share one header beside reimbursement and erasure, and the choice has no room of its own.
- WorkPage: the decision has its own address with one branch on screen at a time, while the record keeps the facts, but expenses gain a second address beside the record, and the list must point at the record first.

The record option fails on room: opposite outcomes with their own commands do not fit one header. The page option accepts the second address as its cost.

## Decision

The expense decision is a `WorkPage` at its own address with approval and refusal as isolated branches.

That page is `screen/claimwick-app.expense-decision`, which names this decision in `basedOn`. The expense record stays the one place for facts, state, and history.

## Consequences

The expense decision lives at its own address with approval and refusal as isolated branches, and the expense record stays the one place for facts, state, and history.

Expenses gain a second address beside the record. The list points at the record first, and the record leads to the decision.

## Revisit Conditions

The choice reopens when managers decide from the record itself without confusion, or when the second address costs more than it carries.
