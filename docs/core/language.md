# Record Language

**Stack:** any

**Concern:** records

A project names fields, records, identifiers, finding codes, and tool names. This page states the grammar for those names: the form each field name, text kind, value, record name, identifier, and finding code takes. Authors and agents apply these forms to each record field, value, identifier, finding code, and tool name.

## Concepts

### Word Classes and Canonical Vocabulary

Each field name belongs to one of fifteen word classes. The class decides the name's form, and the reading test tells whether a name belongs to its class. One grammar covers each field with no list of exceptions, and each class answers one question about the field. The same canonical word carries context-specific values and shapes per record type: `states` holds lifecycle states on `aggregate` and UI states on `screen`, `scope` holds coverage on `constraint` and key scope on `idempotency`, and `fields` holds typed members on events, read models, and object shapes.

| Class | Exact Form | Value Shape | Canonical Words | Rejected Synonyms | Examples |
|:---|:---|:---|:---|:---|:---|
| 1. Identity | Fixed nouns | String ID or Title Case text | `type`, `id`, `title`, `name`, `summary` | `label`, `heading`, `desc` | `type: use-case`, `id: use-case/books.create-business` |
| 2. Classification | Single canonical noun | Closed-set enum string | `kind`, `mode`, `level`, `trust`, `reach`, `classification` | `form`, `subtype`, `shape`, `strategy`, `policyType` | `use-case.kind: command`, `idempotency.mode: key` |
| 3. Structure and Child Collections | Typed plural nouns | Array of objects or child entries | `inputs`, `outputs`, `fields`, `states`, `transitions`, `steps`, `results`, `scenarios`, `refusals`, `permissions`, `rows`, `parts`, `parameters`, `options`, `operations`, `branches` | `records`, `carries`, `payload`, `input`, `output`, `displayStates`, `rowShape`, `params` | `use-case.inputs`, `use-case.results`, `domain-event.fields`, `screen.states` |
| 4. Forward Link | Active present-tense verb | Typed ID or array of typed IDs | `fulfills`, `advances`, `solves`, `serves`, `governs`, `raises`, `reads`, `writes`, `offers`, `leadsTo`, `calls`, `sends`, `runs`, `translates`, `compensates`, `waives`, `dependsOn`, `identifies`, `exercises`, `affects`, `holds`, `allows`, `requires` | `binds`, `answers`, `commands`, `of` | `use-case.raises`, `rule.governs`, `screen.offers` |
| 5. Authority and Inverse Link | `basedOn`, `<participle>By`, or `via` | Typed ID or array of typed IDs | `basedOn`, `triggeredBy`, `movedBy`, `enforcedBy`, `releasedBy`, `removedBy`, `erasedBy`, `verifiedBy`, `computedBy`, `decidedBy`, `keyedBy`, `setBy`, `closedBy`, `widenedBy`, `boundBy`, `via` | `basis`, `cites`, `through`, `arrivesThrough`, `reachedThrough`, `deliveredThrough` | `rule.basedOn`, `reaction.triggeredBy`, `use-case.via` |
| 6. Role Link | Singular role noun | Single typed ID | `actor`, `audience`, `result`, `refusal`, `fallback`, `runbook`, `host`, `aggregate`, `consentRule`, `setting`, `term`, `party` | `requiresConsent`, `recentSignIn`, `partyOf` | `scenario.result`, `rule.refusal`, `person.party` |
| 7. Data Type and Constraints | Plain technical nouns | Enum or typed scalar or object | `type`, `items`, `fields`, `choices`, `bounds`, `minLength`, `maxLength`, `minItems`, `unique`, `matches`, `unit`, `default`, `contentTypes`, `maxSize` | `valueType`, `many`, `rowShape`, `range` | `type: list` with `items: { type: text }`, `type: object` with `fields:` holding two or more scalar fields, `setting.type: duration` |
| 8. Condition | `<verb/participle/adjective>When` (or `condition` in exception) | Present-tense clause without leading "when" | `startedWhen`, `finishedWhen`, `frozenWhen`, `skippedWhen`, `suppressedWhen`, `reopenedWhen`, `exitWhen`, `visibleWhen`, `runsWhen`, `reauthenticateWhen` | `exit`, `reauthenticationTriggers`, `if*` | `waiver.exitWhen`, `entry-point.reauthenticateWhen` |
| 9. Reason | `reason`, `rationale`, or `<participle>Because` | Clause without leading "because" | `reason`, `rationale`, `appliesBecause`, `exemptBecause` | `why`, `justification` | `audit.exemptBecause`, `waiver.reason` |
| 10. Dates and Durations | `*On`, `*From`/`*To`, `*Window`/`*Timeout`/`*Delay`/`duration` | ISO 8601 `YYYY-MM-DD` or `P...`/`PT...` | `readOn`, `publishedOn`, `expiresOn`, `heldOn`, `liftedOn`, `observedOn`, `occursOn`, `effectiveFrom`, `effectiveTo`, `today`, `timeout`, `idleTimeout`, `lifetime`, `recentSignInWindow`, `duration`, `period`, `initialDelay`, `maxDelay`, `within`, `every`, `after` | Bare `date` on recorded facts, free-text durations | `waiver.expiresOn`, `externalOperation.timeout: PT5S` |
| 11. Time Zone | Exact camelCase | IANA zone string | `timeZone` | `timezone`, `tz` | `schedule.timeZone`, `cast.timeZone` |
| 12. Booleans | Bare present-tense predicate | `true` or `false` | `applies`, `required`, `secret`, `dated`, `recorded`, `retryable`, `belongsToTeam`, `inclusive` | `is*`, `has*` | `constraint.applies: true`, `refusal.retryable: false` |
| 13. Prose and Localized Copy | Plain singular or plural noun | Sentence or localized map | `statement`, `meaning`, `summary`, `conclusion`, `context`, `consequences`, `impact`, `task`, `message`, `translations`, `obligations`, `responsibilities`, `openQuestions`, `excludes` | `sentence`, `sentences`, `openPoints`, `exposure`, `background` | `result.message`, `result.translations.nl` |
| 14. Scope and Boundaries | Canonical noun | String or structured scope | `scope`, `boundary`, `covers`, `excludes`, `paths` | `coverage`, `keyScope` | `constraint.scope`, `role.scope`, `idempotency.scope` |
| 15. Mechanics and Policies | Canonical nouns | Structured object or enum | `access`, `audit`, `idempotency`, `consistency`, `conflicts`, `paging`, `schedule`, `retry`, `onFailure`, `deadLetter`, `erasure`, `freshness`, `tracksState`, `direction` | `settles`, `failureBehavior`, `action` | `reaction.tracksState`, `integration-event.direction` |

One canonical word per structural role is used everywhere: `kind`, `mode`, `fields`, `states`, `scope`, `basedOn`, `via`, `message`, and `timeZone` take no substitute from the rejected column. Singular names hold one value or object and plural names hold arrays: `inputs`, `outputs`, `channels`, `fields`, `results`, `scenarios`. A field named after a record type holds links or child entries of that type, not prose. `*When` holds a condition clause, `*Because` holds a reason clause, `*On`, `*From`, and `*To` hold ISO 8601 dates, and `*Window`, `*Timeout`, `*Delay`, and `duration` hold ISO 8601 durations. Gherkin keeps `given`, `when`, and `then`, and CloudEvents keeps `eventType`, `source`, `subject`, and `dataschema`. The Claimwick flow `submit-an-expense` names its goal in `serves` and states each step in `statement`.

### Kinds of Text

Every piece of text a project writes falls into one of these kinds. The kind decides the form, not the record layer. The tense and voice show what the text does from its form alone: a requirement promises, a domain event reports, and a runbook step instructs.

| Kind of text | Form | Example |
|:---|:---|:---|
| What holds: requirement, rule, goal and problem statements, flow steps, result meanings | Present tense, active voice, third person, one complete sentence ending in a period, no modal words | "A room the traveller starts to book is held for them for 10 minutes." |
| What happened: domain-event and integration-event meanings | Past tense, one sentence | "The buyer placed the order." |
| A state something is in: aggregate state names, proof words | Past participle or adjective | `Held`, `Paid`, `withdrawn`, `verified`, `stale` |
| What to do: runbook steps, procedure steps | Imperative, one action per step | "Restart the payment worker." |
| A condition: `*When`, `condition`, `skippedWhen` | A clause that completes "when ...", without the word | "the application links to no domain event" |
| A reason: `rationale`, `*Because`, waiver `reason` | A clause that completes "because ...", without the word | "partners will not share the no-show risk" |
| A definition: `meaning` of a term, a field, a setting | A noun phrase starting with A, An or The, at most 25 words, no leading verb | "A confirmed reservation of one room for one stay." |
| A title | The record's name in Title Case, no period | `use-case/orders.place-order` is titled "Place Order" |
| A finding message | One present-tense sentence of fact | "Requirement 'booking.service-fee' is fulfilled by no Behavior record." |

Gherkin fields follow the forms Gherkin sets: `given` gives the starting state (present tense, or past tense for an earlier act), `when` gives one act by a named actor (present tense), and `then` gives the observable outcome in the present tense, with no modal verb.

A result's `meaning` says what is now true (success) or what the caller is told (refusal).

Record values use the third person. Intent chapter prose (The Situation, What We Do) says "we" for the business, and no record says "you". Tutorial and how-to pages address the reader directly. Capitalized modal words belong only to LiteSpec's own provisions; a project record states a fact or a commitment as a fact. Voice, tense and person beyond this table follow the [Writing Standard](writing.md).

Quantities use standard units: dates are ISO 8601 dates, durations are ISO 8601 durations (`P7Y`, `PT10M`), and money is `{ amount, currency }` with an ISO 4217 code. Prose writes each number with its unit, as the [Writing Standard](writing.md) states.

### Value Style

Values are read far more than they are written, in records, in the book, and in tool output. Each value below takes the form its row states, so a period or a capital letter counts as part of the value, not a styling choice. The last column names the mechanical test the value meets.

| Field | Write it as | Test |
|:---|:---|:---|
| `statement` (requirement, rule) | One present-tense declarative sentence, third person, product words, ending in a period | Ends in a period; no modal word in lower case such as "should" |
| `statement` (goal) | The outcome as a present-tense fact about the world | Ends in a period |
| `statement` (direction) | The product once it has grown this way, as a present-tense fact | Ends in a period |
| `statement` (problem) | The pain as it happens today, present tense | Ends in a period |
| step `statement` | Actor first, present tense: "The traveller pays for the booking." | Starts with "The" or an actor title; ends in a period |
| `meaning` | A noun phrase starting with "A" or "An", no leading verb, at most 25 words; a domain-event or result `meaning` states its sentence in its text-kind form | Starts with A, An or The, or ends in a period for a domain event or a result; word count |
| `rationale`, `*Because` | A clause completing "because ..." | Does not start with "because" |
| `*When`, `condition` | A clause completing "when ..." | Does not start with "when" or "if" |
| `failure` | What the person sees and does next, present tense, never a code or a rule | Contains no refusal-code pattern |
| `title` | Title Case noun phrase, no period | Title Case; no final period |

### Names for Records

Each record type takes the name form its row states, in the word class that fits what the record is. A verb opens a use case, a noun phrase opens a goal, and a past participle opens a domain event, so the name shows the type without opening the record.

| Type | Name form | Example |
|:---|:---|:---|
| goal | outcome noun phrase | `more-completed-bookings` |
| direction | the way the product grows, as a noun phrase | `group-bookings` |
| problem | the pain as a short clause | `rooms-sell-out-at-checkout` |
| feature | the offer as a noun phrase | `room-hold` |
| requirement | the assertion | `room-held-during-checkout` |
| flow | the task as a verb phrase | `book-a-room` |
| constraint | the rule's subject | `total-price-display` |
| research | the evidence subject | `partner-hold-limits` |
| decision | number and subject | `0001-room-hold-length` |
| use case | verb first | `hold-room` |
| module | plural noun of the business area | `orders` |
| process | the capability as a noun phrase | `account-closure` |
| aggregate | singular noun | `order`, `ticket-resale` |
| rule | the assertion, keeping its negation word | `order.checkout-commits-with-holds`, `expense.approver-is-not-submitter` |
| domain-event | `<aggregate>.<past participle>` | `order.placed` |
| integration event | `<aggregate>-<past participle>` | `order-placed` |
| reaction | `<verb>-<what>-on-<fact>` | `issue-credit-note-on-refund-succeeded` |
| job | `<verb>-<what>`, with the verb of the use case it runs | `expire-lapsed-ticket-resales` |
| read-model | singular noun phrase for what it keeps one row per | `refundable-order` |
| aggregate state | past participle or adjective | `withdrawn`, `Listed` |
| notification | `<subject>-<event>` noun phrase | `order-confirmation` |
| setting | noun phrase naming the value | `checkout-hold-window` |
| rule-table | noun phrase naming the values the table holds | `decision-target` |
| data class | noun phrase naming the data | `buyer-contact` |
| entry point, external system | noun naming the entry point or system | `webshop`, `payout-bank` |
| external operation | verb first | `create-charge` |
| screen | `<entry-point>.<noun>` | `webshop.basket` |
| runbook | verb first, what the reader does | `clear-stuck-refunds` |
| waiver | noun phrase of what it sets aside | `retry-limit-for-payments` |
| term | the singular word itself | `booking` |

A record name is not its title. Each title uses the form the [Writing Standard](writing.md) gives its type.

### Spelling and Fixed Names

American spelling is the project spelling for field names and enum values: `license` rather than `licence`, and `pseudonymize` rather than `pseudonymise`. Each British form is a rejected word beside its American spelling. Prose spelling follows the [Writing Standard](writing.md).

Names an outside standard fixes stay exactly as that standard spells them. Gherkin fixes `given`, `when`, and `then`, and CloudEvents fixes its attribute names; these are the only names outside the word classes.

Authored prose uses ASCII. Declared content paths carrying another language sit outside that check; documents about that content stay inside it.

### How the Project Glossary Guides Prose

The project glossary lists each term with the synonyms it rejects, the scope of each rejection, and mannered terms with the literal words to use instead. Each rejection lists in `except` the compounds where a rejected word names another concept. Terms that differ only in hyphenation, spelling variant, plurality, or a compound split resolve to one spelling: the notification `send-receiptreminder-confirmation` and the reaction `send-receipt-reminder-on-expense-submitted` pick one form. A hyphenated pair whose first part is a function word is two words side by side, not one compound split in two: `a`, `an`, `as`, `at`, `by`, `in`, `of`, `on`, `or`, `to`, and `with`. `send-on-line-notice` beside `send-online-notice` is not reported, since `on` opens no compound.

### Identifier Forms

An identifier names its record type first, then the record name, with the owning home in between when the type has one. The [Project Model](model.md) states the form each type uses, with one row per type and one example per row.

A rule home is an aggregate name or a module name. A result or scenario home is a use-case name, a step home is a flow name, and a domain-event home is an aggregate name. A reaction, job, read-model, notification, setting, or rule table takes the module that owns it as its home. An integration event has no module home.

A use-case name is unique among use cases, so a result cites only that name; an aggregate name is unique among aggregates, so a rule cites only that name. Names stay unique per record type, not across the product, so `actor/owner` and `role/owner` coexist.

A rule name keeps the negation its statement makes. A flow step identifier is `step/<flow>.<act>`, where `<act>` is the step's act as a verb phrase in kebab case, taken from the words of the step's title. A derived generic result is `result/<use-case>.forbidden` or `result/<use-case>.invalid-input`. Scenarios point at derived results, which stay unwritten as records.

### Name Rules

The name is the last segment of the identifier. Every name follows these rules:

- Write one to six lowercase words joined by hyphens.
- Place digits inside a word; a name of digits alone breaks the rules.
- Count the decision number as a word.
- Let a person choose the name; no tool builds one by stripping words from a sentence.

Names stay unique per record type, not across the product.

### Wire Codes

A wire code is a value a client reads and branches on, such as a refusal code or an audit action code. Wire codes are not identifiers: they name no record, they keep one shape, and they stay unchanged once clients read them. A renamed code breaks each deployed reader that compares the old value, and no record tells the reader the new value.

### Resolution

Resolution means every identifier citation names a record that exists. The model check fails a citation that points at no written record, so a citation points only at a record someone wrote. Shared provisions keep their published `litespec/<page>#<slug>` form.

### Finding Codes and Tool Names

A finding code has the form `<subject>-<problem>`: the subject is a record type, field or part as the glossary spells it, using `read-model`, `flow`, `part` and `atomicity`, and the problem is one of the words in the problem-word table below, each with one meaning. The form tells a reader what the finding is about and what is wrong with it without opening the message.

| Problem | Meaning | Example |
|:---|:---|:---|
| `missing` | a required thing is absent | `use-case-scenario-missing` |
| `unknown` | a name matches nothing declared | `link-unknown` |
| `unresolved` | a name matches a declared thing that is out of reach from where it is cited | `screen-slot-unresolved` |
| `undeclared` | used without a declaration | `erasure-undeclared` |
| `unrecorded` | true in code but written in no record | `behavior-unrecorded` |
| `unimplemented` | declared but built nowhere | `use-case-unimplemented` |
| `unreached` | built but reached by no flow | `use-case-unreached` |
| `unreachable` | a screen no other screen leads to | `screen-unreachable` |
| `unverified` | a use case holds scenarios with no passing proof | `use-case-unverified` |
| `drift` | the built thing differs from its record | `setting-key-drift` |
| `invalid` | a value breaks its form | `record-invalid` |
| `duplicate` | the same thing is declared twice | `identifier-duplicate` |
| `expired` | the date passed | `waiver-expired` |
| `orphaned` | a file stands without its partner | `explanation-orphaned` |
| `bare` | a reference bypasses its declared key | `source-link-bare` |
| `unused` | a declared thing is cited nowhere | `source-unused` |
| `unlisted` | a citing thing is missing from the list that names it | `constraint-effect-unlisted` |
| `uncited` | a named thing does not cite back | `constraint-effect-uncited` |
| `unchanged` | a value still holds what its template wrote | `template-value-unchanged` |
| `break` | a contract the base published no longer holds | `contract-break` |
| `foreign` | a link reaches into another module where only its own module belongs | `reaction-trigger-foreign` |
| `uncarried` | a published field is carried by no field of its source | `event-field-uncarried` |
| `unexercised` | a rule is shown by no scenario that shows it | `scenario-rule-unexercised` |
| `unhandled` | a declared trigger is answered by no handler | `reaction-trigger-unhandled` |
| `unbacked` | a fixed section whose backing fields are all empty or absent | `explanation-section-unbacked` |
| `unreserved` | a cast person's email sits on a domain no reserved test domain covers | `cast-identity-unreserved` |
| `vague` | a statement uses a word that names no act | `statement-word-vague` |
| `wide` | a record sits higher than every record that uses it | `external-system-placement-wide` |
| `written` | a thing the model derives is written by hand | `refusal-generic-written` |
| `alias` | a retired name used where the glossary term exists | `wording-alias` |
| `failed` | a limit the subject did not meet, or a request it made that did not succeed | `design-token-limit-failed` |
| `dead-end` | a screen that leads nowhere and offers no use case | `screen-dead-end` |
| `unselected` | an extension the project does not select | `field-extension-unselected` |
| `shown` | a state the reader should not meet is on screen | `page-error-shown` |
| `small` | a rendered size below the minimum its rule sets | `text-too-small` |
| `scale` | a spacing value off the spacing scale | `spacing-off-scale` |
| `doubled` | a framed region inside another framed region | `chrome-doubled` |
| `repeated` | the same figure shown in two regions of one state | `fact-repeated` |
| `count` | more of a thing in one view than its rule allows | `primary-action-count` |
| `zone` | offered commands spread over more than one region | `command-zone` |
| `height` | cards in one grid row of differing heights | `card-row-height` |

A finding message states one present-tense fact: it opens with the subject title and its quoted identifier and says what is true, not what to do. What to do appears in the finding table on the [model command page](../tools/model.md), in its own column. Analyzer diagnostics keep their `LS` numbers and follow the same message rule.

Subcommands are verbs (`check`, `format`, `render`, `query`). Flags are kebab-case: a mode flag names its mode (`--release`, `--staged`, `--dry-run`), and a value flag names its value (`--since <ref>`). Exit codes are 0 for clean, 1 for blocking, and 2 for bad arguments.

Book labels come from the Links table's reads-as phrases and the glossary only.

## Standards

### Name Each Field by Its Word Class

**ID:** `litespec/core/language#name-each-field-by-its-word-class`

**Strength:** required

**Statement:** Every record field MUST use the name its word class gives it in the word-class table.

**Rationale:** One grammar means a reader who learned `serves` on a flow reads `serves` on a use case the same way. Each class answers one question about the field: whether it identifies, links, classifies, narrates, conditions, or reasons. Only names an outside standard fixes stand outside this grammar. Settled by [decision/0006-one-field-naming-grammar](decision/0006-one-field-naming-grammar) on the evidence in [research/field-naming-evidence](research/field-naming-evidence) and [research/cross-layer-trace-evidence](research/cross-layer-trace-evidence).

**Example:** The Claimwick flow `submit-an-expense` names its goal in `serves` and states each step in `statement`.

**Reviewed for:** Does every field use the name its word class gives it? Check the field names the change adds against the word-class table.

### Read Each Field Name in Its Record Type

**ID:** `litespec/core/language#read-each-field-name-in-its-record-type`

**Strength:** required

**Statement:** Every field name MUST use its canonical word for its structural role and read naturally in its record type's context, with the context-specific value shape the FieldCatalog states for its record type.

**Rationale:** A reader meets a field inside one record, so each name reads naturally where it stands. The same canonical word carries context-specific values and shapes per record type: `states` holds lifecycle states on `aggregate` and UI states on `screen`, `scope` holds coverage on `constraint` and key scope on `idempotency`, and `fields` holds typed members on events, read models, and object shapes. The FieldCatalog registers every field per `(RecordType, FieldName)` with its word class, shape, and meaning, while retired synonyms such as `coverage`, `displayStates`, `keyScope`, `valueType`, `basis`, `payload`, `rowShape`, and `records` fail validation.

A name that names a record type, such as `rules`, always holds links to that type. A Claimwick constraint states its legal rules in `obligations`, because `rules` holds links to rule records. This provision supersedes the global single-shape choice that locked one shape per name, settled by [decision/0123-name-fields-in-record-context](../intent/decisions/0123-name-fields-in-record-context/0123-name-fields-in-record-context.md).

**Example:** A module states what its area covers in `covers` and what it does not cover in `excludes`. An actor states the acts the product holds it to in `responsibilities`, the one record type that carries that name. A setting names its configuration path in `configurationPath`, and a research source carries its label in `name`.

**Checked by:** `litespec-maintain validate` reports `FIELD_NAME_SHAPE` for a field named after a record type that holds anything but links to that type, for a link verb that holds no links, and for a date name that holds no date; reports strict camelCase, abbreviation, and American spelling breaks; reports `is*` and `has*` prefixes on booleans; reports `*When` and `*Because` fields holding non-strings, `*On`, `effectiveFrom`, and `effectiveTo` fields holding non-`isoDate` values, and `*Timeout`, `*Window`, `*Delay`, and `duration` fields holding non-durations; and reports a retired synonym (`coverage`, `displayStates`, `keyScope`, `valueType`, `basis`, `payload`, `rowShape`, `records`) and a field outside the contextual FieldCatalog registered per `(RecordType, FieldName)`.

### Name a Boolean as a Predicate

**ID:** `litespec/core/language#name-a-boolean-as-a-predicate`

**Strength:** required

**Statement:** Every boolean field MUST read as a present-tense predicate that is true about the record when the value is true.

**Rationale:** A boolean without a prefix is a fact about the record: `applies` says the constraint applies, and `recorded` says the entry is recorded. An `is` or `has` prefix adds a word that repeats what the value already says. The predicate form keeps each boolean readable in a sentence about its record.

**Example:** Claimwick marks an applying constraint with `applies: true` instead of `isApplicable: true`.

**Reviewed for:** Does every boolean field read as a predicate with no `is` or `has` prefix? Check the boolean fields the change adds.

### Name Each Date by What It Marks

**ID:** `litespec/core/language#name-each-date-by-what-it-marks`

**Strength:** required

**Statement:** Every date field MUST end in `On` for a recorded date or carry a name that states what the date does.

**Rationale:** A recorded date says when something happened or until when it holds: `readOn` says when an outside source was read, and `expiresOn` says when a waiver ends. `effectiveFrom` opens a validity span. The shape shows which dates record the world and which open a span.

**Example:** A Claimwick constraint carries `readOn` on each source with the date the source was read, and a waiver carries `expiresOn` with the date it ends.

**Checked by:** `litespec-maintain validate` emits no `FIELD_NAME_SHAPE` diagnostic for a date field.

### Write Each Value in the Value Style

**ID:** `litespec/core/language#write-each-value-in-the-value-style`

**Strength:** required

**Statement:** Every `statement`, `meaning`, `rationale`, `*Because`, `*When`, `condition`, `failure`, and `title` value MUST use the value style the value-style table states.

**Rationale:** Values are read far more than they are written, in records, in the book, and in tool output. One written form per value means a period or a capital letter counts as part of the value, not a styling choice. The value-style table ends each row with the mechanical test the value meets. Settled by [decision/0011-one-grammar-for-names-and-values](decision/0011-one-grammar-for-names-and-values) on the evidence in [research/naming-grammar-evidence](research/naming-grammar-evidence).

**Example:** A Claimwick flow step states "The traveller pays for the booking."

**Reviewed for:** Does every statement, meaning, rationale, condition, failure, and title value use its row's style? Check the values the change adds against the value-style table.

### Write in American English

**ID:** `litespec/core/language#write-in-american-english`

**Strength:** required

**Statement:** Every field name and enum value MUST use American spelling.

**Rationale:** One spelling per word keeps each term defined once and checked once: `license` in one record and `licence` in another splits each search and each listing. American spelling is the project spelling for field names and enum values; prose spelling follows the [Writing Standard](writing.md). Each British form is a rejected word beside its American spelling.

**Example:** Claimwick writes `license` and `pseudonymize` in field names, values, and prose.

**Reviewed for:** Does any word use British spelling? Check the field names, enum values, and prose the change adds.

### Keep Names an Outside Standard Fixes

**ID:** `litespec/core/language#keep-names-an-outside-standard-fixes`

**Strength:** required

**Statement:** Every name an outside standard fixes MUST stay exactly as that standard spells it.

**Rationale:** A name an outside standard fixes belongs to that standard: renaming `given` to fit the word classes breaks each Gherkin reader. The grammar stays complete by exempting exactly these names instead of adding a list of exceptions. Gherkin and CloudEvents names are the only exemptions.

**Example:** A Claimwick scenario keeps `given`, `when`, and `then`, which the word-class table gives no class.

**Reviewed for:** Was any fixed name renamed to fit the grammar? Check the Gherkin fields and CloudEvents attributes the change touches.

### Name Each Finding Code by Subject and Problem

**ID:** `litespec/core/language#name-each-finding-code-by-subject-and-problem`

**Strength:** required

**Statement:** Every finding code MUST read as `<subject>-<problem>` with the problem drawn from the problem-word table.

**Rationale:** A code in subject-problem form tells a reader what the finding is about and what is wrong with it without opening the message. A closed set of problem words, each with one meaning, keeps codes comparable across tools: one word for absent, one for expired, and no synonyms. The problem-word table lists each word with its meaning and an example.

**Example:** A use case with no scenario takes the code `use-case-scenario-missing`.

**Reviewed for:** Does every finding code read as subject-problem with a problem word from the table? Check the finding codes the change adds against the problem-word table.

### Write Each Finding Message as a Fact

**ID:** `litespec/core/language#write-each-finding-message-as-a-fact`

**Strength:** required

**Statement:** Every finding message MUST state one present-tense fact that opens with the subject title and its quoted identifier.

**Rationale:** A message that states a fact reads the same in the terminal and the book: both show what is true. Advice belongs in the finding table on the [model command page](../tools/model.md), where it is written once beside the code instead of repeated in each occurrence. Analyzer diagnostics keep their `LS` numbers and follow the same message rule.

**Example:** A flow step with no serving use case reports `Flow step 'step/book-a-room.confirm-booking' is served by no use case.`

**Reviewed for:** Does every finding message state one present-tense fact opening with the subject and identifier? Check the messages the change adds.

### Name Commands as Verbs and Flags by What They Set

**ID:** `litespec/core/language#name-commands-as-verbs-and-flags-by-what-they-set`

**Strength:** required

**Statement:** Every subcommand MUST read as a verb and every flag as the mode or value it sets.

**Rationale:** A verb names what the command does, so `check` names an action without reading its arguments. A flag that names its mode or value reads the same way at each call site, and kebab-case keeps multiword flags writable without quotes. Stable exit codes let scripts distinguish a clean run, a blocking finding, and bad arguments.

**Example:** The release check runs as `litespec model check --release` and exits 1 on a blocking finding.

**Reviewed for:** Does every subcommand read as a verb and every flag as its mode or value? Check the commands and flags the change adds.

### Use Every Identifier Once

**ID:** `litespec/core/language#use-every-identifier-once`

**Strength:** required

**Statement:** A record identifier MUST name exactly one record.

**Rationale:** An identifier used twice names two records at once, so each citation of it points to both records. One use per identifier keeps each citation single-valued.

**Example:** Two records named `use-case/spending.submit-expense` leave the model check reporting the duplicate on the second record.

**Checked by:** `litespec model check` reports `identifier-duplicate` for an identifier used twice.

### Keep Wire Codes Stable

**ID:** `litespec/core/language#keep-wire-codes-stable`

**Strength:** required

**Statement:** A wire code MUST stay unchanged once clients read it.

**Rationale:** Wire codes travel to deployed clients, which branch on their exact values. Renaming a code that clients already read breaks each deployed reader that compares the old value, with no record the reader opens to learn the new one.

**Reviewed for:** Does any wire code in the contract break the values deployed clients branch on? Check the wire codes in the contract against the deployed clients.

### Resolve Every Identifier Citation

**ID:** `litespec/core/language#resolve-every-identifier-citation`

**Strength:** required

**Statement:** Every identifier citation MUST resolve to a written record.

**Rationale:** A citation is a promise that a record exists at the other end. A citation that names nothing sends the reader searching for a record nobody wrote, so the model check fails it.

**Checked by:** `litespec model check` reports `reference-unknown` for a citation naming no written record.

### Cite Shared Provisions in Their Published Form

**ID:** `litespec/core/language#cite-shared-provisions-in-their-published-form`

**Strength:** required

**Statement:** A shared provision citation MUST use its published identifier.

**Rationale:** A shared provision is cited across projects, so its identifier reads the same everywhere. The published `litespec/<page>#<slug>` form stays fixed, while project records use the type forms above.

**Checked by:** `litespec-maintain validate` emits no `ID_UNKNOWN_REFERENCE` diagnostic.

### Record the Project Vocabulary as Data

**ID:** `litespec/core/language#record-the-project-vocabulary-as-data`

**Strength:** required

**Statement:** A consumer MUST record each term, its rejected synonyms, the scope of each rejection, and its mannered terms in the project glossary satisfying `schemas/glossary.schema.yaml`.

**Rationale:** A glossary column headed "Avoid" helps a reader but gives a tool nothing to check. A rule held as data reaches the reader and the validator alike, so the same rejection appears in prose guidance and in diagnostics.

**Example:** A rejection carries the scope that binds it, because a word that is right in one module is wrong in another.

```json
{ "id": "term/customer", "term": "customer", "meaning": "A person or company that buys.",
  "rejected": [{ "word": "client", "scope": "^domain/modules/orders/",
    "reason": "client names the API consumer" }] }
```

**Checked by:** `litespec model check` reports `glossary-invalid` for a glossary that fails the glossary schema.

### Use the Declared Record Identifier Grammar

**ID:** `litespec/core/language#use-the-declared-record-identifier-grammar`

**Strength:** required

**Statement:** A consumer record identifier MUST use the form the Project Model states for its type, as `type/home.name` in kebab-case, with its name in the name form the record-name table gives its type and one to six lowercase hyphenated words.

**Rationale:** The type names the record kind and `home.name` names the owning module or set, so an identifier resolves with no lookup table: a reader who sees `use-case/spending.submit-expense` knows it is a use case in the spending module without opening it. If two types shared one form, a citation needs its surrounding page to make sense, and search returns the wrong records. One grammar for each record kind keeps identifiers writable by hand and checkable by tool. The [Project Model](model.md) states the form each type uses, and the Identifier Forms section above states the name rules and checks.

A name in the word class of what the record is shows the type without opening the record: a verb opens a use case, a noun phrase opens a goal, and a past participle opens a domain event. One name form per type keeps listings scannable and citations writable by hand. The record-name table lists the Intent, Behavior, and governance forms together. Settled by [decision/0077-use-the-standard-term-for-each-concept](decision/0077-use-the-standard-term-for-each-concept).

A short hyphenated name is easy to read aloud in review and stays stable when the wording of the record changes. A long name gets shortened differently at each citation, and the shortcuts become competing names for one record.

**Example:** `reaction/spending.send-receipt-reminder-on-expense-submitted` is a reaction owned by the spending module, and `step/submit-and-reimburse.attach-receipt` is the step where the employee attaches the receipt. Claimwick names the flow `submit-an-expense`, the use case `submit-expense`, and the setting `receipt-threshold`, each in one to six words. `decision/0001-receipt-threshold` counts its number as one word.

**Checked by:** `litespec model check` reports `identifier-invalid` for a record identifier outside the declared grammar.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/language#name-each-field-by-its-word-class`, `litespec/core/language#write-each-value-in-the-value-style`, `litespec/core/language#write-each-finding-message-as-a-fact` and `litespec/core/language#use-the-declared-record-identifier-grammar`.

Claimwick holds booked rooms with the use case `use-case/booking.hold-room`, which reads the setting `setting/booking.checkout-hold-window`. The requirement `requirement/room-hold.room-held-during-checkout` states "A room the traveller starts to book is held for them for 10 minutes." When no use case serves the hold step, the check reports "Requirement 'room-hold.room-held-during-checkout' is fulfilled by no Behavior record."
