# Use Plain Labels Beside Canonical Glossary Terms

Products need one exact vocabulary for records, types, and contracts and a readable vocabulary for people who do not know the domain. One glossary term carries both wordings.

## Context

Products need one exact vocabulary for records, types, and contracts and a readable vocabulary for people who do not know the domain. A rewrite of a technical term on a screen leaves the record, the domain type, and the API contract with no shared name for the concept.

Keeping only the exact term leaves non-specialist readers with words they do not know. The general need is one concept with two wordings tied to the same glossary term. The entry point's `voice` says which audience the screens address, so the audience chooses the wording without a second vocabulary.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Keep canonical terms in records and code and add optional plain labels on glossary terms for default screens | The model, the contracts, and screens at a higher detail level keep one exact term. A declared plain label covers the words a non-specialist reads, and the word check still reports an undeclared synonym. | A glossary term carries up to two strings per language, and a term with no plain label shows its canonical wording on every screen. |
| Replace the canonical term with the everyday word wherever a screen shows it | Each concept carries one string, and a reader sees the same word in the record and on the screen. | Records, domain types, and contracts lose the exact term, so checks and specialist readers work from a different word from the one the product stores. |
| Keep a separate screen catalog of plain words with no link to glossary terms | Translators edit product copy without opening the glossary. | Nothing ties a plain word to its concept, so the word check reports it as an unapproved alias and a reader cannot follow it to a rule. |

## Decision

The glossary term schema takes optional `plainLabels`, an object keyed by two-letter language codes with non-empty strings, beside the canonical `term` and `labels`. `RecordFields.PlainLabels` reads the field, and the book renders its label as `Plain labels`.

`UiBlueprintChecks.ShieldMatches` adds every declared plain label to the word-check shields. `wording-alias` then passes on declared plain wording and still reports unlisted synonyms.

Records under `.litespec/`, domain types, API contracts, and screens at a higher detail level keep the canonical term. Screens at the default detail level use `plainLabels` when the entry point's `voice` addresses a non-specialist audience, and the active language selects the string.

## Consequences

Claimwick keeps `reimbursement voucher` in finance audit records and shows `Travel claim` on the employee screen. The library product keeps `loan ledger` in its records and shows `Borrowed books` to patrons. Each plain label names the same glossary term as the canonical wording.

The rule holds for Claimwick, for the library product, for a single-user app with no organization, and for a client-only app that resolves both wordings from its bundle. None needs an organization or a hosted account to keep one canonical term and show one plain label.

## Revisit Conditions

Reopen this when a product needs an audience wording a plain label cannot carry, or when a plain label needs its own record field to state proof of use.
