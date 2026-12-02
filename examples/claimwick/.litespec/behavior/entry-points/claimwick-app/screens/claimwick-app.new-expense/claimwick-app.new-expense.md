# New Expense

The new expense form is the page where an employee files a work expense with its amount, currency, and receipt. Every later step waits on a complete submission.

## Task

The employee enters the amount and currency, attaches the receipt, and submits. An expense above EUR 25.00 needs its receipt attached before it can be submitted. The FormPage fills its command region with use-case/spending.submit-expense, groups the amount, currency and receipt fields in one section, and returns to the expense list when the employee cancels. The screen reads `rule-table/travel.per-diem-rates` for the daily travel allowance values.

## States

- Working: The submit action shows it is working and takes no second press.
- Refused: The refusal sentence appears beside the receipt field.
- Failed: Every entered value stays in place and the page offers to try again.

## Example

Ava files the train fare from the form in one step: EUR 48.90 with the receipt attached.
