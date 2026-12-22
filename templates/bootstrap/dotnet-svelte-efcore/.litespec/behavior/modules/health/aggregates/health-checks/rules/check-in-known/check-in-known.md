# Check-in Known

This rule keeps reads to stored check-ins, so an unknown identifier is refused instead of answered with an empty record.

## Rationale

`rule/health.check-in-known` is an invariant on `aggregate/health.health-check`, enforced when the repository loads a check-in for `use-case/health.read-check-in`. An unknown identifier throws, and the endpoint answers 404.

## Example

A visitor opens a check-in recorded in the morning. The store holds it, so the record shows. A stale link names an identifier the store never held, so the read is refused and the record says the check-in does not exist.

## Limits

This rule names reads only. It does not judge how a check-in is recorded.
