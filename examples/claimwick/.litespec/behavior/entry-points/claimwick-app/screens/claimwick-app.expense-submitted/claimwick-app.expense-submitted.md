# Expense Submitted

The expense submitted page confirms that one expense was filed and names the next step. The employee sees the description and amount back, so they can tell at a glance that the right expense went in.

## Task

The page frames one heading that says the expense was submitted, then the description, the amount with its currency and the state, which is Submitted until a manager decides it. Two links follow: one opens the expense record and one returns to the expense list. The page reads the expense through the list query, scoped to the identifier the route names.

## States

- Loading: The confirmation shows as placeholders while the expense loads.
- Missing: The page says the expense does not exist and links back to the list.
- Failed: The page says the expense could not be loaded and offers to try again.

## Example

Ava submits the train fare, EUR 48.90 with its receipt, and lands on the confirmation. It shows the expense as Submitted, and she follows the link to the expense record to watch it.
