# Check-in Recorded Mail

Ava reads this mail message when one of her check-ins has been recorded. It tells her which check-in was recorded and when, so she can trust that the record she made is held.

## Content

The message states the check-in, the moment it was recorded and the note recorded with it, when she wrote one.

## Delivery

Health sends the message once per recorded check-in through the check-in mailer on the email channel. The deduplication key carries the check-in identifier, so a retry never sends the message twice.

## Example

Ava recorded a check-in at 2026-11-15 09:30 with the note "Morning walk". She receives a message that names that check-in, its recorded moment and its note.
