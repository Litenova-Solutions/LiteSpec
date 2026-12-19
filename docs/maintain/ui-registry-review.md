# UI Registry Review

A UI Registry item or a page template is reviewed by someone who did not write it. The reviewer checks its provenance fields, applies one rubric, and compares the screen with one sibling of the same archetype and with one named reference screen. This page states who reviews, what they check, how they answer, and when reviews happen.

## Name

The UI Registry review is a manual check of one UI Registry item or one page template. It ends in one outcome for that item or template. No command runs it.

## Synopsis

```text
Subject:    the UI Registry item or page template under review
Sibling:    one item or template of the same archetype
Reference:  one named reference screen
Answer:     the provenance result, the rubric answers, and the verdict
```

## Description

Each review has one reviewer. The reviewer did not write the item or template, and the writer does not sign off their own review.

### Provenance Fields

Each UI Registry item carries three fields in its `meta` object in `registry/registry.json`. Check each one before the rubric.

- `pattern` names the recognized pattern the item implements, such as "faceted filter" or "combobox (list autocomplete)". Where no published norm exists, the field says so, and the item is a LiteSpec convention at default strength.
- `source` names one primary source and the date it was read, such as a W3C ARIA Authoring Practices page for interaction, a WCAG page for accessibility, or a shadcn-svelte page for stock behavior.
- `departures` lists each place the item differs from the source, with what differs, why, and the evidence. An empty list means the item matches its source. A difference that is not listed is a silent departure, and the review fails it.

A missing field, a source with no date, or a departure with no evidence blocks the review. The outcome is Blocked, and the rubric is not applied until the fields are filled in.

### Review Rubric

Apply these seven questions to the screen in its states. Answer each one Pass or Finding, and give the evidence for a Finding as a file and line or a screenshot name.

1. **One task per screen.** The screen serves one job, and its copy names that job. A screen that holds two jobs fails.
2. **The primary action is obvious within seconds.** One primary action comes first in the command zone and is visible without scrolling at 390 pixels. A second primary action fails. Example: "Submit for approval" is the one primary action on an expense report, and "Save" sits beside it as a secondary action.
3. **One pattern per job across screens.** The same job uses the same pattern on every screen. A filter that is a faceted popover on one list and a select on another fails.
4. **Hierarchy and spacing.** The screen has one `h1` per state, its sections follow the spacing scale, and no section repeats the one above it.
5. **Every state is drawn.** The seven page states are loading, empty, signedOut, noBusiness, forbidden, error and ready. The item's own states, such as a pending action or a refusal, are drawn too. A state the screen does not draw fails.
6. **Each fact appears once.** A count, a total or a status appears once in each state. A status shown in a badge and again in a sentence fails.
7. **Copy names the user's goal.** A heading or a button names what the user is trying to do, in the product's own terms. Example: "Submit for approval" names the goal, and "Submit" does not.

### Comparison

Each screen is compared with two references, and the answer names both.

- One sibling of the same archetype. For a list screen, the sibling is another list screen in the same product. The comparison checks that the two use the same pattern for the same job.
- One named reference screen. The reference is a screen from the library product or from Claimwick, or the stock example the provenance `source` field cites. The answer names the screen by product and page, not by a general description.

### Answer Format

The answer has these parts, in this order:

1. The subject name, as it appears in `registry/registry.json`.
2. The provenance result: each field present or missing, and the source date.
3. The sibling and the reference screen, each named.
4. One line for each rubric question, with Pass or Finding and the evidence.
5. The verdict: Keep, Adjust, Rework, Replace With Stock, Merge, Remove, or Add. Keep means the review tried to disprove the item and could not.

### Cadence

The baseline release is 7.0.0. A review runs for each item or template changed since the 7.0.0 baseline, and for every item and template at each release. An item counts as changed when its source, its demo or its `registry.json` entry differs from the 7.0.0 baseline. A page template is reviewed when its archetype changes.

## Arguments

None.

## Options

None.

## Exit Codes

| Outcome | Meaning |
|:---|:---|
| Pass | Every provenance field is present and dated, and every rubric question passes. |
| Findings | One or more rubric questions fail. Each finding names the screen, the state, and the change that fixes it. |
| Blocked | A provenance field is missing, undated, or has a departure with no evidence. The rubric is not applied. |

## Examples

An illustrative answer for a table toolbar on a list screen:

```text
Subject: litespec-table-toolbar, on an expense list in Claimwick
Provenance: pattern, source (dated 2026-12-12), departures (4 listed)
Sibling: the approvals list in Claimwick, same archetype
Reference: the loans list in the library product
1. One task per screen: Pass
2. Primary action: Pass
3. One pattern per job: Finding, the status tabs repeat the status facet
4. Hierarchy and spacing: Pass
5. Every state drawn: Pass
6. Each fact once: Finding, the status count appears twice
7. Copy names the goal: Pass
Verdict: Adjust
```

## Underneath

Nothing beneath this review is separately runnable.
