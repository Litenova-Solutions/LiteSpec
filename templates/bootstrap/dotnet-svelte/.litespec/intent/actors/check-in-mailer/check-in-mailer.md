# Check-in Mailer

The check-in mailer is the outside mail service that sends the check-in recorded message to the visitor. The Health module depends on it for that one send.

## Responsibilities

- The mailer sends the check-in recorded message to the visitor.

## Knowledge

- The product assumes the mailer accepts a typed notice with its deduplication key and returns a delivery identifier.
