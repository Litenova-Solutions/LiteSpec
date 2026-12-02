# User Interface Detail Levels

**Stack:** any

**Concern:** frontend-ui

One product serves everyday readers and specialists from the same screens. This page is for teams that build browser screens for two audiences at once. A sidebar crowded with specialist work teaches the everyday reader to ignore navigation, while a specialist tool buried behind a generic home wastes the expert's time, so each entry point declares ordered detail levels with a default every audience sees. The [information architecture page](ui-ia.md) states the sitemap these levels scope, and the [verification page](ui-verification.md) states how each route is approved and checked.

## Concepts

### Audience-Scoped Levels

One entry point serves its audiences from one navigation with ordered `detailLevels`. The first level is the default every audience sees; each level carries an `id`, a `label`, and optional `audiences` listing the actors it serves. A group or item names the level that first shows it in `detailLevel`, and shows from that level up. The default level stays complete for everyday work, and each higher level adds specialist navigation and opens specialist detail in place.

Claimwick declares an everyday level for employees and a finance level for the finance audience, with the ledger navigation added at the finance level. A library declares a catalogue level for patrons and a circulation level for librarians, with hold detail added at the circulation level.

### Stored Choices

The entry point keeps the reader's choice in `detailLevelStorage`. Storing the choice with the person follows the reader to every device; storing it in the browser keeps it on one device. The stored choice changes what the reader sees, never what the product stores.

### Static Text and Rendered Text

The model check reads the text the records state: screen titles, jobs, and the shown states at the default level. Rendered component copy, tooltips, and dynamic strings sit outside the records, so a person judges them in review against the same plain-label rule.

## Standards

### Keep Required Steps on the Default Level

**ID:** `litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Every flow step MUST be served by a screen its actor reaches at the actor's default detail level: the first level whose `audiences` lists the actor, or the first level when none lists the actor.

**Rationale:** A step served only above its actor's default level hides everyday work behind specialist detail. Judging each step at its own actor's default level keeps everyday work on the everyday level: an administrator flow behind a higher level does not fail for the employee audience.

**Example:** Claimwick's employee watches each expense in the expense list at the everyday level, and the manager clears each flagged expense from the expense record the list leads to. A patron finds a held book from the catalogue at the patron default, while the librarian's circulation review stays at the librarian level.

**Checked by:** `litespec model check` reports `step-default-screen-missing` for a flow step whose actor cannot reach any serving screen at the actor's default detail level.

### Add Detail Without Removing Default Content

**ID:** `litespec/core/ui-detail-levels#add-detail-without-removing-default-content`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** A higher detail level MUST add navigation and open detail in place; it MUST NOT hide default-level content and MUST NOT change stored data.

**Rationale:** Detail that removes everyday content punishes the reader for looking closer: the sidebar loses the list the reader came from. A higher level that only adds keeps the default level a safe subset for every audience. Read-only detail at every level keeps the stored record identical whatever the reader turns on.

**Example:** Claimwick's finance level adds the Finance audit group and opens posting detail beneath the expense figures; the everyday list, approvals, and stored expenses stay identical. The library's circulation level adds hold detail beneath the loan summary without moving the catalogue.

**Reviewed for:** Does every higher level only add: default groups and items still shown, stored values identical? Open each level beside the default and compare.

### Use Plain Labels on Default-Level Screens

**ID:** `litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** At the default level of a non-specialist audience, a glossary term declaring `plainLabels` MUST appear by its plain label; codes, proper names, and opened disclosures are exempt. A term without plain labels used there is a glossary gap.

**Rationale:** A specialist term on the default level stops a non-specialist reader at the first unknown word. The plain label keeps one concept with two wordings tied to one glossary term: records, types, and contracts keep the exact term while default screens show the readable one. A term with no plain label used at the default level names a wording nobody wrote, so the check reports the gap against the term instead of the screen.

**Example:** Claimwick shows `Travel claim` on the employee screen while the record keeps the canonical term; the finance audit screen above the default keeps the specialist wording. The library shows `Borrowed books` to patrons while its records keep the catalogue term.

**Checked by:** `litespec model check` reports `term-specialist-shown` for a default-level screen naming a glossary term by its specialist wording when the term declares `plainLabels`, and `term-plain-label-missing` for a glossary term without `plainLabels` used at the default level of a non-specialist audience.

## Conventions

### Store the Detail Level with the Person

**ID:** `litespec/core/ui-detail-levels#store-the-detail-level-with-the-person`

**Strength:** default

**Applies to:** artifact: record:entry-point

**Default:** Store the detail-level choice with the person (`detailLevelStorage: person`), so the choice follows the reader to every device.

**Replacement:** A product that must keep detail choices on one device stores them in the browser (`detailLevelStorage: browser`) and states the device boundary in its entry-point explanation.

**Rationale:** A reader who turns on finance detail on a desktop and opens the phone expects the same sidebar. Person storage keeps one choice across devices; browser storage restarts the choice on each device, which suits a shared workstation better than a personal phone.

**Example:** Claimwick stores the finance choice with the person, so an auditor who turns on finance detail on a desktop keeps it on a phone.

**Reviewed for:** Does the entry point keep the choice where the audience works: with the person, or in the browser with the device boundary stated? Check the storage beside the audience's devices.

### Offer Detail in Place

**ID:** `litespec/core/ui-detail-levels#offer-detail-in-place`

**Strength:** default

**Applies to:** artifact: record:screen, route

**Default:** Offer the reason behind a figure and the detail beneath it in place on the summary screen at every level, opening that detail by default at higher levels.

**Replacement:** A product that proves in-place detail confuses its readers links the detail to its own route and states the link in the screen's `leadsTo`.

**Rationale:** A figure without its reason sends the reader hunting across routes to trust one number. In-place detail keeps evidence beside the claim; opening it by default at higher levels spends the specialist's attention where it was asked for, while the default level stays calm.

**Example:** Claimwick's expense record carries the per-diem arithmetic beside the governed total at the everyday level, and opens the posting lines beneath it at the finance level. A patron's loan summary shows the due date with the reason beside it, and the librarian level opens the circulation notes beneath.

**Reviewed for:** Does each summary figure carry its reason and detail in place, opened by default above the default level? Open each summary at both levels and compare.

## Reference Example

This informative example demonstrates `litespec/core/ui-detail-levels#keep-required-steps-on-the-default-level`, `litespec/core/ui-detail-levels#add-detail-without-removing-default-content`, and `litespec/core/ui-detail-levels#use-plain-labels-on-default-level-screens`.

Claimwick declares the everyday level for employees and the finance level for finance staff, stored with the person. The expense list serves the employee's watch step at the everyday level and shows `Travel claim`; the finance level adds the Finance audit group and opens the posting lines beneath the expense figures without moving the everyday list. A patron finds a held book from the catalogue at the patron default with `Borrowed books`, while the librarian level opens circulation notes beneath the same summary.
