# Designing the Standard

**Stack:** any

**Concern:** workspace

LiteSpec is a record model, a set of checks, a book, and a command-line tool that many unrelated products adopt. This page states the design rules for adding a record type, a field, a check, or a folder. It is for maintainers who shape those choices so every product writes its specification the same way.

## Concepts

### Where the Design Rules Come From

Each rule here generalizes choices LiteSpec has already made more than once. Requirements moved into their own folders because an entry in a feature file left no room to explain them; rules, settings, and domain events followed for the same reason. Long rules were split because a citation reaches one condition at a time. A rule on this page names the general lesson, so the next record type avoids learning it again.

### The Rules Already Owned Elsewhere

Most design rules are already provisions on the page that owns their subject. A maintainer designing LiteSpec reads them where they stand:

| Subject | Provisions |
|:---|:---|
| One source for each fact | `litespec/core/principles#keep-one-authored-source`, `litespec/core/model#derive-a-computed-fact-instead-of-restating-it`, `litespec/core/model#state-what-a-reader-needs-on-the-record-and-check-each-copy` |
| Facts in fields, not prose | `litespec/core/model#keep-the-whole-specification-in-the-records`, `litespec/core/writing#write-human-docs-for-the-cold-reader` |
| One parent and one home | `litespec/core/model#give-every-record-one-parent`, `litespec/core/model#place-a-record-by-its-content-and-link-it-by-its-reason`, `litespec/core/model#place-child-records-in-typed-folders` |
| Links | `litespec/core/model#write-links-on-the-record-that-points`, `litespec/core/model#point-every-link-up` |
| Names | `litespec/core/principles#take-every-name-from-the-intent-above-it`, `litespec/core/authoring#use-one-term-for-one-concept`, `litespec/core/language#read-each-field-name-in-its-record-type` |
| Values that vary | `litespec/core/domain-model#cite-varying-values-from-rule-tables`, `litespec/core/model#cite-rule-table-instead-of-literal-values` |
| Checks and their levels | `litespec/core/model#keep-shape-rules-in-the-schema`, `litespec/core/model#mark-every-check-with-its-level`, `litespec/core/principles#state-the-strength-of-every-provision` |
| Explanations | `litespec/core/writing#write-human-docs-for-the-cold-reader` |
| Tools | `litespec/core/designing#give-every-type-field-and-value-a-reader`, `litespec/core/principles#add-new-machinery-only-for-a-current-requirement`, `litespec/core/model#render-generated-regions-from-the-model` |
| Future-driven core | `litespec/core/principles#weigh-declared-directions-on-core-changes`, `litespec/core/principles#keep-varying-facts-in-data-not-hardcoded-assumptions`, `litespec/core/intent#build-nothing-from-a-direction`, `litespec/core/intent#cite-the-direction-a-decision-keeps-open` |
| Generation, layer depth and proof closure | `litespec/core/principles#generate-everything-the-records-determine`, `litespec/core/principles#enforce-every-claimed-layer-to-equal-depth`, `litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary`, `litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract`, `litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes`, `litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate` |
| Consumers and releases | `litespec/core/maintaining#derive-a-general-rule-from-a-consumer-need`, `litespec/core/maintaining#keep-consumers-out-of-litespec`, `litespec/core/authoring#exclude-cross-release-compatibility-work`, `litespec/core/maintaining#record-the-reasoning-behind-each-release` |

### A Record and an Entry

A record file holds one record at its top level. An entry is a record held in a list inside another record file: a result or a scenario in its use case, a permission in its module permission set, a refusal in its refusal set, a person in the cast. An entry completes the record or list it sits in and carries no reasoning of its own. A record that prompts "why does this exist" and grows a rationale, sources, an example, or limits is a record with its own folder, not an entry.

### The Shape a Record Type Ships With

A record type is more than its schema definition. It ships with a home in the folder table, its explanation sections, its link phrases in both directions, its rows in the field table, its template, its book page, the checks that read it, and the pages that teach it. A type missing one of these teaches a consumer half a shape.

### One Contract for Generators, Templates and Analyzers

Three tools emit or judge the same consumer code: `litespec init --bootstrap`, `litespec scaffold` and `litespec sync` emit it, Roslyn analyzers and ESLint rules judge .NET and frontend code, and `litespec model check` judges records and their marks. When the three disagree on one shape, generated code fails checks the consumer did not write, or unchecked code ships because no analyzer covers the emitted shape.

Claimwick's scaffolded submit-expense endpoint, messages and handler compile cleanly and pass every analyzer and model check with no exemption, and the library's scaffolded borrow screen passes every ESLint rule. One contract covers emitted shapes across every supported stack option, and a meta-test proves each analyzer fires on the exact shape the generators emit.

### Resolved Semantics and Unknown Shapes

A blocking check that scans raw text matches comments, strings and names that merely resemble the shape it guards, and misses the shape when formatting moves it. Resolved symbols, types and abstract syntax trees name the actual declaration, call or member, so the check reports the code that runs. A file inside a claimed codebase root that no layer map or stack reader classifies has no resolved layer, and silently treating it as unlayered hides it from every layer check.

Claimwick's checks resolve the submit-expense handler's symbols instead of searching its file text for a handler name, and an unclassified file under its source root blocks with a finding that names the file. Resolved inspection covers blocking checks, and unknown shapes fail loudly instead of resolving to no layer.

### Deterministic Steps from Init to Release Gate

Bootstrap sync activation, OpenAPI contract regeneration, mechanical diagnostic fixes and mechanical release upgrades each follow fixed inputs to a fixed output. Running each step by hand lets an agent or owner skip, reorder or partially apply it, so the same starting state reaches different endings. One command per workflow runs the whole sequence or reports the step that stopped it.

Claimwick regenerates its HTTP contracts and applies a mechanical release upgrade through one command each, while the library owner approves the release itself. Automation covers deterministic steps only, and Intent, Domain behavior, UX judgment and release approval stay with the agent and owner.

## Standards

### Hold One Thing in Each Record

**ID:** `litespec/core/designing#hold-one-thing-in-each-record`

**Strength:** required

**Statement:** A record type MUST be shaped so that each record holds one thing: one condition, one commitment, one failure case, one event or one choice, so that a second thing with its own refusal, derived value, dates or proof is a second record.

**Rationale:** A citation, a scenario step, or a code mark rests on exactly the thing it depends on only when each record holds one thing. A record holding several makes each citation vague and reopens all of them when one changes. Settled by [decision/0116-write-the-design-rules-down](decision/0116-write-the-design-rules-down), which generalizes [decision/0114-one-condition-per-rule](decision/0114-one-condition-per-rule).

**Example:** A Claimwick rule that held both "an expense is reimbursed at most once" and "an expense is reimbursed only after approval" is two rules, because each has its own refusal.

**Reviewed for:** Does each record of a new or changed type hold one thing? Read the type's statement field and ask whether a second sentence carries its own refusal, value, or scenario.

### Give a Record with Its Own Reasoning Its Own Folder

**ID:** `litespec/core/designing#give-a-record-with-its-own-reasoning-its-own-folder`

**Strength:** required

**Statement:** A record type whose records carry reasoning of their own, such as a rationale, sources, an example or limits, MUST give each record its own folder holding its record file and its explanation file, and only a closed list whose entries carry no reasoning of their own MAY hold its records as entries in a set or in their parent's file.

**Rationale:** An entry has no explanation file, so its reasons end up in the parent's explanation, mixed with each other entry, or get lost. A shared file also grows with each entry, and a change to one entry rewrites the whole file and its history. Settled by [decision/0115-give-reasoned-records-their-own-folder](decision/0115-give-reasoned-records-their-own-folder), following [decision/0045-keep-each-requirement-in-its-own-folder](decision/0045-keep-each-requirement-in-its-own-folder).

**Example:** A Claimwick rule sits at `aggregates/expenses/rules/reimbursed-once/reimbursed-once.yaml` with its explanation beside it, while the refusal codes the spending module raises stay as entries in its `refusals.yaml`.

**Reviewed for:** Does a new or changed record type that carries a rationale, sources or examples have a named home in the folder table, and does each type left as an entry carry no reasoning of its own? Read `RecordFolders.cs` and the type's schema definition.

### Shape Each Record Type for Its Next Field

**ID:** `litespec/core/designing#shape-each-record-type-for-its-next-field`

**Strength:** advisory

**Statement:** A record type SHOULD be shaped so that adding a field, a link or an explanation section to it changes one record's file, never a whole set of records in one file.

**Deviation:** A closed list whose entries carry no reasoning of their own, such as permissions, refusal codes or cast entries, stays in one file, because its entries grow by count and not by depth.

**Rationale:** LiteSpec keeps adding facts to its record types. A type held in sets makes each addition lengthen each set for each consumer, and a type held one per file lets the record grow where it lives.

**Example:** Adding an optional `limits` explanation section to Claimwick's rules touched only the rules that have limits to state.

**Reviewed for:** Would adding a field to the type change one record's file or a shared one? Read the type's home in `RecordFolders.cs`.

### Give Every Type, Field and Value a Reader

**ID:** `litespec/core/designing#give-every-type-field-and-value-a-reader`

**Strength:** required

**Statement:** A new record type, field or enumeration value MUST have a reader (a check, the book, a command or a citing record), carry no shape an existing type already carries, and go in the same change that removes its last reader.

**Rationale:** A shape nothing reads teaches consumers to write facts no tool holds them to, and a second shape for one concept makes them choose between two answers. Settled by [decision/0025-remove-fields-nothing-reads](decision/0025-remove-fields-nothing-reads) and [decision/0076-remove-shapes-nothing-needs](decision/0076-remove-shapes-nothing-needs).

**Example:** A `priority` field on Claimwick's requirements that no check, book page or citing record reads is not added; a field the book shows on the requirement page is.

**Reviewed for:** Which check, book page, command or citing record reads each new type, field and value, and does an existing type already carry it? Search the tools for the field name.

### Deliver Each Record Type Complete

**ID:** `litespec/core/designing#deliver-each-record-type-complete`

**Strength:** required

**Statement:** A change that adds a record type or moves it to another home MUST ship, in the same change, its schema definition, its home in the folder table, its explanation sections, its link phrases, its field-table rows, its template, its book placement, the checks that read it, and the pages that teach it.

**Rationale:** A type that ships part of its shape teaches consumers a half: a schema with no home, or a home with no template. Each missing part is a question each consumer answers alone. Settled by [decision/0116-write-the-design-rules-down](decision/0116-write-the-design-rules-down).

**Example:** The rule type's move into its own folders shipped the `rulePage` schema definition, its homes, its Rationale, Example and Limits sections, the `rule.yaml` and `rule.md` templates, Claimwick's rules split into folders, and the pages that describe them.

**Reviewed for:** Does the change that adds or moves a record type touch every part this provision lists? Walk the list against the diff.

### Change Every Instance of a Shape in One Change

**ID:** `litespec/core/designing#change-every-instance-of-a-shape-in-one-change`

**Strength:** required

**Statement:** A change to a shape, such as a field, a folder, a section or a name, MUST change every instance of it in LiteSpec in the same change (the schema, the tools, the templates, the test fixtures and the pages) and add a check or a validator where one is cheap and sure, so the old shape cannot come back.

**Rationale:** A shape changed in some places and not others leaves two answers to one question, and the next maintainer copies whichever one is found first. LiteSpec ships no compatibility path, so the change is whole or it is not made. Settled by [decision/0116-write-the-design-rules-down](decision/0116-write-the-design-rules-down).

**Example:** When rule sets were removed, the schema, the folder table, the scaffolder, the templates, Claimwick, each test fixture and each page that showed a rule-set file changed together, and the schema rejects a rule-set file.

**Reviewed for:** Does a search of the repository for the old shape's name return nothing after the change? Run `git grep` for the old field, folder or type name.

### State Each Deviation from a Design Rule

**ID:** `litespec/core/designing#state-each-deviation-from-a-design-rule`

**Strength:** required

**Statement:** A change that sets a design rule aside MUST say so in the decision record behind it, naming the provision and why the rule does not fit.

**Rationale:** A rule broken without a word teaches the next maintainer that the rule holds loosely. A stated deviation keeps the rule and records its known exception.

**Example:** A decision that keeps Claimwick's refusal codes in one refusal set names `litespec/core/designing#give-a-record-with-its-own-reasoning-its-own-folder` and states that a refusal code carries no reasoning of its own.

**Reviewed for:** Does each decision behind a change that departs from a rule on this page name the rule and the reason? Read the decision's Decision section.

### Update a Design Rule That Keeps Bending

**ID:** `litespec/core/designing#update-a-design-rule-that-keeps-bending`

**Strength:** advisory

**Statement:** When two changes have set the same design rule aside, the next change SHOULD amend the rule on this page, or record why it still holds, rather than set it aside a third time.

**Deviation:** A rule set aside for two unrelated reasons, each recorded, may stand until a third reason shows the pattern.

**Rationale:** A rule bent again and again describes design LiteSpec has left behind. Amending it keeps this page true; recording why it holds keeps the exceptions from becoming the rule.

**Example:** If two decisions each keep a reasoned record type as entries, the next maintainer amends the folder rule to name the case, or records why both were exceptions.

**Reviewed for:** Has this rule been set aside by earlier decisions? Search `docs/intent/decisions/` for the provision ID.

### Build Extensible Mechanisms and Populate Values on Demand

**ID:** `litespec/core/designing#build-extensible-mechanisms-and-populate-values-on-demand`

**Strength:** required

**Statement:** A LiteSpec mechanism that varies across consumers MUST expose a general closed-option structure that accepts new values additively without breaking existing consumers, ship only the option values exercised by current consumers, and keep structural capabilities on their owning records rather than mixed into visual or formatting options.

**Rationale:** Hardcoding one fixed visual or structural choice forces consumers to fork shared packages or work around checks, while shipping speculative option values before any consumer exercises them leaves unverified branches that rot and violate `litespec/core/designing#give-every-type-field-and-value-a-reader`. Building the general closed-option mechanism once and populating only the values real consumers exercise keeps every shipped option proven while letting future consumers arrive by adding a closed value or extension additively. Separating structural capabilities (such as entry-point regions or extensions) from visual style options keeps combinations orthogonal and bounded. Settled by [decision/0135-future-driven-core](decision/0135-future-driven-core).

**Example:** A closed style block in a design contract defines orthogonal axes applied through root attributes and verified by token floors, shipping only the surface and header values current products render in the gallery and adding further closed values through a decision when another product needs them, while an entry-point region stays declared on the entry-point record.

**Reviewed for:** Does a new LiteSpec mechanism allow future consumers to grow additively by adding closed values or extensions, ship no unexercised speculative values, and keep structural capabilities on their owning records? Inspect the schema, package options, and gallery fixtures.

### Keep Generators, Templates, and Analyzers on One Contract

**ID:** `litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract`

**Strength:** required

**Statement:** Every artifact emitted by `litespec init --bootstrap`, `litespec scaffold`, and `litespec sync` across every supported stack option MUST compile cleanly and pass every Roslyn analyzer, ESLint rule, and `litespec model check` with zero silent exemptions.

**Rationale:** Generated code that fails its own checks teaches consumers to suppress the check instead of fixing the generator, and an exemption with no record hides whole shape classes from every consumer. Passing with zero silent exemptions keeps the generator, the template and the analyzer on one shape. A meta-test proves each analyzer fires on the exact shape the generators emit, so coverage follows emission instead of a hand-written example that drifts from it.

**Example:** Claimwick's bootstrapped and scaffolded submit-expense files build with every analyzer enabled and no exemption, and the library's scaffolded borrow screen passes ESLint and model check in the same state `litespec sync` leaves it.

**Reviewed for:** Does any emitted artifact fail to compile, fail an analyzer, ESLint rule or model check, or pass only under an exemption? Build and check a bootstrapped, scaffolded and synced consumer across stack options and read each exemption beside it.

### Check Resolved Semantics and Fail Loudly on Unknown Shapes

**ID:** `litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes`

**Strength:** required

**Statement:** Blocking checks MUST inspect resolved symbols, types, and AST structure rather than raw substring scans and fail loudly on any file inside a claimed codebase root that a layer map or stack reader cannot classify, instead of silently resolving it to `None`.

**Rationale:** A substring scan matches a comment or string that names the guarded shape and misses the declaration when formatting moves it, so the check passes code it meant to block. Resolved symbols, types and AST structure describe the declaration that runs. An unclassified file inside a claimed root has no layer for placement or invariant checks to read, and a silent fallback to `None` removes it from every layer result without a finding.

**Example:** Claimwick's layer checks resolve the submit-expense endpoint's symbols and report a blocking finding for a source file no layer map classifies, instead of scanning endpoint text or treating the file as unlayered. The library's frontend reader leaves no screen file unclassified inside its claimed roots.

**Checked by:** `dotnet build` reports `LS5015` for a non-generated code file inside a claimed source or test root that resolves to no layer.

### Automate Every Deterministic Step from Init to Release Gate

**ID:** `litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate`

**Strength:** advisory

**Statement:** Deterministic consumer workflows SHOULD execute through one CLI command, covering bootstrap sync activation, OpenAPI contract regeneration, code fixes for mechanical diagnostics, and mechanical release upgrades.

**Deviation:** An agent or owner may run a step by hand only while recording why the command cannot run it; judgment work needs no deviation because it sits outside this provision.

**Rationale:** Each hand-run deterministic step can be skipped, reordered or half-applied, so the same starting state reaches different endings and the difference surfaces stages later. One command runs the sequence or stops at the step that failed, with inputs and outputs a reviewer can rerun. Agent and owner effort stays reserved for Intent, Domain behavior, UX judgment, and release approval, where judgment changes the outcome.

**Example:** Claimwick regenerates OpenAPI contracts and applies a mechanical release upgrade through single commands, and the library activates bootstrap sync through one command after init. Neither product hand-runs a regeneration step partway.

**Reviewed for:** Does any deterministic workflow - bootstrap sync activation, contract regeneration, mechanical diagnostic fix, or release upgrade - run as hand steps outside one command without a recorded reason? Walk the workflow beside the commands the CLI offers.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/designing#give-a-record-with-its-own-reasoning-its-own-folder` and `litespec/core/designing#deliver-each-record-type-complete`.

Claimwick's expense rules sat together in one rule-set file. The rule that an expense is reimbursed at most once had a statement and a refusal, but nowhere to say why finance pays once or what a second payment costs. A maintainer applies the folder rule: a rule carries a rationale, so each rule gets its own folder.

```text
spending/aggregates/expenses/rules/
  reimbursed-once/
    reimbursed-once.yaml
    reimbursed-once.md
  approved-before-reimbursement/
    approved-before-reimbursement.yaml
    approved-before-reimbursement.md
```

The maintainer then ships the type complete: the schema takes a `type: rule` file, the folder table lists the home, the explanation table lists Rationale, Example and Limits, the templates show one rule, Claimwick's rules move, and the pages that drew a rule-set file draw the folders. A search for `rule-set` returns nothing.
