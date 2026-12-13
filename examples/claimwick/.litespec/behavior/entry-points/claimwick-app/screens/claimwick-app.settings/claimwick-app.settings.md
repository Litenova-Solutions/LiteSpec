# Settings

The settings page is where a manager changes two preferences: the receipt threshold above which an expense needs its receipt, and whether they get an approval reminder for a waiting expense. Each section saves on its own, so a change to one never resets the other.

## Task

The manager enters the threshold with its currency and saves it, which sets the threshold for every expense the company submits. The manager then chooses whether to receive approval reminders, optionally gives a reason, and saves. A manager changes only their own reminder preference, and finance changes it on their behalf through the same use case. A negative threshold is refused beside the threshold field.

## States

- submitting: The save action shows it is working and takes no second press.
- refused: The refusal sentence appears beside the section it concerns.
- error: The section offers to try again and keeps every value entered.

## Example

Ben lowers the receipt threshold to EUR 10.00 after finance agrees it, then turns his approval reminders off with the reason that he covers two teams.
