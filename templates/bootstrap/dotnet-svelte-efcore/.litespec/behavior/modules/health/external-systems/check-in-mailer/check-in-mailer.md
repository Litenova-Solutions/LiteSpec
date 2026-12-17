# Check-in Mailer

The check-in mailer is the outside mail service the Health module depends on to tell Ava that one of her check-ins was recorded. The product depends on it for that one send; the check-in itself is recorded and listed without it.

## Use

Health sends one typed notice per recorded check-in through the send-check-in-notice operation. The mailer stands for the visitor in flows because the message goes to her.

## Data Shared

The product sends the check-in identifier, its recorded moment, its note and the deduplication key. The mailer returns its delivery identifier. The product places no trust in the mailer beyond the delivery identifier it returns.

## Failure Handling

While the mailer is down, check-ins are still recorded and listed; only the mail notice is missing. A timeout leaves the outcome unknown, and the deduplication key stops a retry from sending the notice twice.
