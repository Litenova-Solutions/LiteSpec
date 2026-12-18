# Waivers

**Stack:** any

**Concern:** records

A waiver sets one finding code aside for one project, with its reason, on the explicit records or exact files it names. It is the only record doing this: no other record sets a rule aside. This page states where waivers live, what each one holds, and how each one covers a finding. It is for the team recording accepted debt or a lasting choice, and for the reviewer checking the gap ends. The [model page](model.md) states the record types and the checks, and the [scope page](scope.md) states the record layers a project claims.

## Concepts

### What a Waiver Is

A waiver lives in `.litespec/governance/waivers/`, or in `.litespec/governance/modules/<module>/waivers/` when it covers one module. Each waiver sits in its own folder named for it, holding its record file `<name>.yaml` with an optional explanation `<name>.md` beside it.

It states what the project sets aside, why, and where the waiver applies. It binds nothing outside the records it names.

| Field | Required | Holds |
|:---|:---|:---|
| `type` | yes | `waiver` |
| `id` | yes | `waiver/<name>` |
| `title` | yes | What is set aside, in one line. |
| `kind` | yes | `gap` for work the team means to close, `lasting` for a choice the project keeps. |
| `waives` | yes | A list holding exactly one concrete finding code the tools emit. A waiver for an analyzer lowering holds the exact lowered rule identifier instead, as How the Analyzers Match a Waiver states. A provision ID, a page, or more than one item holds nothing. |
| `reason` | yes | Why the project sets the rule aside. |
| `appliesTo` or `paths` | one of them | The explicit subject record identifiers, or the exact file paths from the repository root, that the waiver covers. A path holding a glob character or naming a folder holds nothing. |
| `expiresOn` | on a gap | The date the gap closes, no more than 30 days after the waiver start. The start is the `created` date when the record states one, and the day the check runs otherwise. A lasting waiver carries no date. |
| `exitWhen` | on a gap | How the gap closes. A lasting waiver carries no exitWhen. |
| `closedBy` | on a gap | The records whose change closes the gap. A lasting waiver carries no closing records. |
| `consequences` | on a lasting waiver | What the project accepts by setting the rule aside. |

### When to Record One

The kind follows from whether the work ends. A gap waiver is work the team means to close: it carries `kind: gap` with an `expiresOn` date, an `exitWhen`, and `closedBy`, and holds until that date. The span from the waiver start to `expiresOn` is at most 30 days: a gap waiver whose expiry stands more than 30 days after its start holds nothing, so the project writes a short dated gap and renews it with a new record when the work still waits. A lasting waiver is a choice the project keeps: it carries `kind: lasting` with `consequences` and no end date, and holds for as long as its reason holds, except on a placement, naming, or analyzer finding, which no lasting waiver holds.

### How a Waiver Covers a Finding

A waiver covers a finding when all three of these hold:

- Its `waives` holds exactly one item, and that item is the finding's concrete code. A waiver naming a provision, a page, several codes, or a code no check emits holds nothing.
- The finding is on one of its `appliesTo` records, or its file path from the repository root is exactly one of its `paths` entries. A `paths` entry holding a glob character, such as `**`, or naming a folder holds nothing.
- The waiver is live under its kind: a gap waiver inside its 30-day span and not past `expiresOn`, or a lasting waiver except on a placement, naming, or analyzer finding.

A waiver naming a use case also covers the findings about the scenarios and results that use case holds. A covered finding carries the outcome `covered`: it is still reported, and the run passes.

### One Waiver per Finding

When two live waivers cover the same finding code on the same appliesTo record or the same exact path, the check reports `waiver-duplicate`. The project keeps one waiver and removes the other, so each covered finding traces to exactly one waiver.

### What No Waiver Covers

Some findings stop the model from loading, and every other result depends on them. No waiver covers these codes: `record-invalid`, `record-placement-invalid`, `identifier-invalid`, `identifier-duplicate`, and `reference-unknown`.

A waiver whose `waives` names one of them reports `waiver-invalid`. The same finding reports when a `waives` item names a finding code no check emits, when `waives` holds more than one item, or when a gap waiver spans more than 30 days. A `waiver-invalid` finding is covered at no point.

A lasting waiver also holds nothing on a placement, naming, or analyzer finding. The placement codes, the naming codes, and `analyzer-lowering-unrecorded` take a dated gap waiver or a fix, never a perpetual waiver.

### When a Waiver Expires

A gap waiver holds through its `expiresOn` date, and only inside a span of at most 30 days from its start: its `created` date when the record states one, and the day the check runs otherwise. A gap waiver past its start by more than 30 days holds nothing before its date arrives. After `expiresOn`, the findings it covered report again, and the check reports `waiver-expired` on the waiver, which blocks the run. To clear it, close the finding or write a new gap waiver with a new `expiresOn` date inside the span. A lasting waiver carries no `expiresOn` date and holds for as long as its reason holds, except on a placement, naming, or analyzer finding.

### How the Analyzers Match a Waiver

The analyzers run inside the compiler and read no provision index, so they match a waiver's `waives` against their own LiteSpec rule IDs alone.

The model check matches an analyzer waiver the same way, with the path added. An `analyzer-lowering-unrecorded` waiver covers a lowering only when its single `waives` item is the exact lowered rule identifier, such as `LS1001`, and one of its `paths` entries is the exact file path from the repository root that states the lowering. A waiver naming the rule on another file, or naming another rule on the same file, holds nothing. A waiver whose single `waives` item is `analyzer-lowering-unrecorded` covers the same exact path and no other path. A lasting waiver never covers an analyzer lowering, and a gap waiver covers one only inside its 30-day span.

### Replaced Defaults Are Not Waivers

A provision of Strength `default` gives way to the project's own choice, recorded where the provision's Replacement names. That record is not a waiver. [Provision Scopes](scopes.md) states the rule for each replaced default. A provision of Strength advisory asks for no record either: the project passes over it with judgment inside the bounds its text states.

## Standards

### Record Accepted Gaps as Waivers

**ID:** `litespec/core/waivers#record-accepted-gaps-as-waivers`

**Strength:** required

**Applies to:** artifact: record:waiver

**Statement:** An accepted gap MUST live as a gap waiver with an `expiresOn` date no more than 30 days after the waiver start, an `exitWhen`, and `closedBy`, naming the one finding code it sets aside.

**Rationale:** Missing work with no date is reported by nothing. A gap waiver with an `expiresOn` date turns the same missing work into a dated promise: its one named finding stays covered until the date, the `exitWhen` says how the gap closes, `closedBy` names the records whose change closes it, and `waiver-expired` reports the waiver after the date. The 30-day span keeps the promise short enough that a reader sees the end from the day the waiver is recorded, and a waiver renewed for the same gap is a new record with a new date.

**Example:** The running Claimwick example accepts that exporting expenses has no handler yet, so the gap lives as a waiver in `.litespec/governance/waivers/export-expenses-unimplemented/export-expenses-unimplemented.yaml`:

```yaml
type: waiver
id: waiver/export-expenses-unimplemented
title: Export Expenses Unimplemented
summary: Export waits for the finance file format.
kind: gap
waives:
  - use-case-unimplemented
appliesTo:
  - use-case/spending.export-expenses
reason: Export waits for the finance file format.
exitWhen: Exporting expenses has no handler yet. The gap closes when the finance file format lands and the export use case gains its handler.
expiresOn: 2027-06-01
closedBy:
  - use-case/spending.export-expenses
```

Recorded inside the 30-day span before that date, the waiver covers the `use-case-unimplemented` finding until 2027-06-01 and the run passes, which satisfies this provision.

**Checked by:** `litespec model check` reports `waiver-expired` (level G) for a waiver past its `expiresOn` date, and `waiver-invalid` (level G) for a waiver whose `waives` holds more than one item, names a finding code no check emits, names a code the model needs in order to load, or spans more than 30 days as a gap.

### Record a Project-Wide Lowering as a Waiver

**ID:** `litespec/core/waivers#record-a-project-wide-lowering-as-a-waiver`

**Strength:** required

**Applies to:** artifact: record:waiver

**Statement:** A project MUST record a waiver for every analyzer rule it lowers or switches off beyond one file, for every raise of an `LS2043` or `LS2074` budget in an `.editorconfig`, for every aggregate-root or handler size budget raise in an `.editorconfig` or `.globalconfig`, and for every `LiteSpecImplementation`, `LiteSpecProof`, or `LiteSpecLayer` property it sets in a `.csproj` file, naming the exact lowered rule identifier or property and the exact file path that states it.

**Rationale:** A lowering, a raised budget, or an MSBuild layer-claim override sets the standard aside outside the compiler. Recording it as a waiver names the exact rule or property, the exact file, the reason, and the expiry date inside the 30-day gap span, so the exception stays dated and ends on its date instead of staying without notice. A waiver naming a provision, a page, or the finding code alone sets aside every lowering of every rule, so it holds nothing.

**Example:** A project lowering LS5003 to a suggestion in its root `.editorconfig` records a gap waiver whose `waives` holds `LS5003` and whose `paths` holds `.editorconfig`, with an `expiresOn` date inside the 30-day span. The same waiver naming `src/.editorconfig`, or naming a different rule on `.editorconfig`, holds nothing.

**Checked by:** `litespec model check` reports `analyzer-lowering-unrecorded` (level S) for a lowering in `.editorconfig`, `.globalconfig`, `<NoWarn>`, `#pragma warning disable`, or `[SuppressMessage]`, for a raised `LS2043` or `LS2074` budget in `.editorconfig` or `.globalconfig`, and for a `LiteSpecImplementation`, `LiteSpecProof`, or `LiteSpecLayer` property set in a `.csproj` file, when no live waiver names the exact rule or property on the exact path.

### State the Kind of Every Waiver

**ID:** `litespec/core/waivers#state-the-kind-of-every-waiver`

**Strength:** required

**Applies to:** artifact: record:waiver

**Statement:** Every waiver MUST state its kind as `gap` or `lasting`.

**Rationale:** Whether a waiver ends is a fact the reader needs on the record: a gap ends on its `expiresOn` date, and a lasting choice holds for as long as its reason holds. Reading the kind from the presence of `expiresOn` hides that fact in an absence, and a reader fails to tell a gap with no date yet from a choice that ends at no point.

**Example:** The Claimwick waiver for the unimplemented export states `kind: gap` with its `expiresOn` date, so a reader sees the export gap ending on 2027-06-01.

**Checked by:** `litespec model check` reports `record-invalid` (level G) for a waiver with no `kind` or a `kind` outside `gap` and `lasting`.

### Name the Records That Close a Gap

**ID:** `litespec/core/waivers#name-the-records-that-close-a-gap`

**Strength:** required

**Applies to:** artifact: record:waiver

**Statement:** Every gap waiver MUST name the records whose change closes the gap in `closedBy`.

**Rationale:** An `exitWhen` says how a gap closes in prose, but prose points at no record a check verifies. Naming the closing records in `closedBy` shows the reader what to change, and lets the check report an entry pointing at no written record.

**Example:** The Claimwick waiver for the unimplemented export names `use-case/spending.export-expenses` in `closedBy`, so the gap closes when the export use case gains its handler.

**Checked by:** `litespec model check` reports `record-invalid` (level G) for a gap waiver with no `closedBy`, and `reference-unknown` (level G) for a `closedBy` entry naming no written record.

### Cover Each Finding with One Waiver

**ID:** `litespec/core/waivers#cover-each-finding-with-one-waiver`

**Strength:** required

**Applies to:** artifact: record:waiver

**Statement:** Two live waivers MUST NOT cover the same finding code on the same appliesTo record or the same exact path.

**Rationale:** Two waivers on one finding split the reason and the end date across two records: one expires while the other still holds, and no reader tells which waiver to close. One waiver per finding keeps each covered finding traced to exactly one reason and one end.

**Example:** Claimwick covers the unimplemented export with the one waiver `waiver/export-expenses-unimplemented`; a second waiver naming `use-case-unimplemented` on `use-case/spending.export-expenses` reports `waiver-duplicate`.

**Checked by:** `litespec model check` reports `waiver-duplicate` (level G) for two live waivers covering the same finding on the same appliesTo record or path.

## Conventions

None.
