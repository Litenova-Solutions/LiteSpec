# Overview

Reference pages list the exact values the rules point to: the meaning of each term, the page behind each provision ID, and the fields of each project file. You open them to look one value up in the middle of other work, instead of reading them in order. They add no rules of their own; each rule stays on the standards page the value cites.

## Terms and Provisions

- [Glossary](glossary.md): what each LiteSpec term means, with one term per concept.
- [Provisions](provisions.md): every provision ID, each naming one rule, with its heading, owning page, and mark.
- [Finding Codes](finding-codes.md): every finding code the tools emit, with its level, layer, trace, meaning, and fix.
- [Executable Rules](rules.md): every compiled Roslyn analyzer rule and CLI finding code, generated directly from executable C# rules.

## Files and Contracts

- [Project File](project-file.md): every field of `.litespec/project.yaml`, and what reads each one.
- [Release Manifest](manifest.md): every field of `litespec.manifest.yaml`, and the versions it pins.
- [Record Folders](folders.md): where each record type lives: its folder and file.
- [Formats](formats.md): each file format, who writes it, its envelope, the schema and command that check it, and the record schema v7 primitives for input fields, pipeline policies, event visibility, job kind, the shared refusal namespace, and handover-ready generated source code.
- [Published URLs](published-urls.md): every URL the site serves, for agents and people.

## Decisions and Obligations

- [Decision Records](decision-records.md): where each decision record lives, what it holds, and how it changes.
- [Audit Obligations](audit-obligations.md): the external obligations the audit extension satisfies.
