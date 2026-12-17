# Health Visitor Identifier In Kernel

The HealthVisitorId identifier stands in the Kernel Values folder because the typed notification record carries the health-visitor audience from the Health module. A module Contracts home would cycle the Kernel notification contract back into the module.

## Options

- Kernel Values: the notification record reads the identifier from the Kernel with no cycle. One actor identifier stands beside the shared Kernel values.
- Module Contracts: the identifier stands with the module that sends the notice. The Kernel notification contract would name a module type and cycle.

## Choice

Kernel Values. HealthVisitorId stands in the Kernel Values folder as a public typed identifier, and the Health module notification audience uses it without a Contracts cycle.
