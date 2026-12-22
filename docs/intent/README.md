# Overview

The Intent records hold the research and decisions behind LiteSpec's provisions, in the shapes a consumer uses. They concern LiteSpec maintainers and consumers who want the reasoning behind a provision. They inform the provisions and settle nothing themselves: the provision remains the only obligation, and these records are never selected or applied as contract.

## Version 7 Direction

LiteSpec 7.0.0 is a closed-world agentic software factory. `litespec sync` emits non-partial `sealed` generated files (`*.generated.cs`, `*.generated.ts`, `*.generated.svelte`) outside 4 explicit partial hook slots and 4 pure hand-written slots.

Field names read in their record type, so each record uses the words its readers already use. Screens organize around jobs with locked page shapes, and each route proves itself in a browser.

Stacks ship as isolated packs for `dotnet` and `svelte`. Everyday capabilities live in Core, and four extensions (`delivery`, `ai-mcp`, `realtime`, `public-surfaces`) stay optional. Agents meet the standard through one under-60-line universal `AGENTS.md`, `.agents/rules/`, a 4-tool MCP surface, deterministic hooks, and independent verification.

## Research and Decisions

- Research (`research/`): the fourteen research records behind this release.
  - [Intent Hierarchy Evidence](research/intent-hierarchy-evidence/intent-hierarchy-evidence.md): which Intent links LiteSpec requires and checks, and the outside comparison and measured consumer counts behind strict requirement citations.
  - [Field Naming Evidence](research/field-naming-evidence/field-naming-evidence.md): where one field name carries two concepts.
  - [Established Traceability Practice](research/established-traceability-practice/established-traceability-practice.md): what established practice requires of hierarchy.
  - [Research Conclusion Evidence](research/research-conclusion-evidence/research-conclusion-evidence.md): where a research conclusion lives.
  - [Comparable Rationale Practice](research/comparable-rationale-practice/comparable-rationale-practice.md): how comparable projects keep rationale beside rules.
  - [Naming Grammar Evidence](research/naming-grammar-evidence/naming-grammar-evidence.md): the 248-field inventory, the collisions, and the word classes behind one record language.
  - [Lower Layers Practice](research/lower-layers-practice/lower-layers-practice.md): the outside review and the measured consumer counts behind waivers, automations, typed contracts, and proof.
  - [Record Format Evidence](research/record-format-evidence/record-format-evidence.md): the format comparison and the measured consumer counts behind records in YAML.
  - [Native Command Line Evidence](research/native-command-line-evidence/native-command-line-evidence.md): the trial build, the distribution runs, and the timings behind the native command line.
  - [Schema Evaluator Evidence](research/schema-evaluator-evidence/schema-evaluator-evidence.md): the license terms, the library survey, and the message comparison behind LiteSpec's own schema evaluator.
  - [YAML Format Evidence](research/yaml-format-evidence/yaml-format-evidence.md): whether editors check a YAML file against its schema.
  - [Agent Testing Evidence](research/agent-testing-evidence/agent-testing-evidence.md): how agent-written tests fail and what guards them.
  - [Cross-Module Coupling Practice](research/cross-module-coupling-practice/cross-module-coupling-practice.md): the slice, event, and port practice and the measured consumer counts behind module boundaries.
  - [Agent Delivery Empirical Evidence](research/agent-delivery-empirical-evidence/agent-delivery-empirical-evidence.md): the 2025 to 2026 studies and reports behind LiteSpec 7.0.0 agent delivery: universal `AGENTS.md`, `.agents/rules/`, a 4-tool MCP surface, deterministic hooks, and independent verification.
- Decisions (`decisions/`): the baseline decision record for LiteSpec 7.0.0 (pre-7.0.0 decision history remains in git history).
  - [Establish the LiteSpec 7.0.0 Closed-World Agentic Factory Baseline](decisions/0001-v7-closed-world-agentic-factory/0001-v7-closed-world-agentic-factory.md): resets LiteSpec 7.0.0 to a closed-world agentic software factory with sealed generation, 8 closed hand-written slots, closed placement whitelists, 8 CLI commands, 4 MCP tools, and one universal `AGENTS.md`.
