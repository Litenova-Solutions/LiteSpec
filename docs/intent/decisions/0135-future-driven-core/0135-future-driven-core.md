# Future-Driven Core for Consumers and the Standard

Core models, stored data, contracts, and LiteSpec's own extensible mechanisms are shaped so declared directions arrive by adding data, closed values, or new records rather than migrating stored history or forking packages, while still building no unrequested behavior or speculative machinery.

## Context

LiteSpec enforces restraint around product directions: `litespec/core/intent#build-nothing-from-a-direction` forbids building behavior below Intent from a direction alone, `litespec/core/principles#add-new-machinery-only-for-a-current-requirement` forbids speculative packages, caches, or wrappers, and `litespec/core/intent#cite-the-direction-a-decision-keeps-open` requires citing a direction in `basedOn` when a decision keeps that direction open, under [decision/0094-record-product-directions](decision/0094-record-product-directions).

Those rules guard against premature features, but they leave the complementary discipline unstated. When early requirements exercise only one country, one currency, one time zone, one language, or one actor kind, an agent following only the restraint rules often hardcodes that single value as a constant or omits it from stored documents. When a declared direction later becomes a requirement, stored history must be migrated and core models rewritten.

LiteSpec itself faces the same tension when growing across unlike consumers. Hardcoding one fixed shape in a shared package or schema forces consumers to fork it, while shipping speculative option values before any consumer exercises them leaves unverified branches that violate `litespec/core/designing#give-every-type-field-and-value-a-reader`.

## Options

LiteSpec compared 3 options for making Future-Driven Core part of the standard. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Adopt Future-Driven Core in principles, designing, agent protocol, and `litespec rules` | Pairs restraint with forward-compatible core shapes for consumers, gives LiteSpec a clear mechanism-versus-values rule, and surfaces declared directions directly in `litespec rules` | Adds three standards and a compact `Directions:` section to `litespec rules` output on core design targets |
| Leave future-proofing guidance in each consumer's `AGENTS.md` prose | No change to LiteSpec standards or tools | Every consumer repeats the same prose, `litespec rules` never reminds agents of declared directions, and LiteSpec itself has no standard governing extensible mechanisms |
| Require every record to list touched directions in a mandatory field | Links every record to directions statically | Adds ceremony to records untouched by any direction and introduces a field with no reader on ordinary records |

## Decision

Add the `Future-Driven Core` concept and two required standards to `docs/core/principles.md`: `litespec/core/principles#weigh-declared-directions-on-core-changes` and `litespec/core/principles#keep-varying-facts-in-data-not-hardcoded-assumptions`. Together they require weighing `.litespec/intent/directions/` on every core model, stored document, contract, rulebook, or decision change, and storing varying facts as explicit data or rulebook lookups rather than single-value constants in code, while keeping `litespec/core/intent#build-nothing-from-a-direction` and `litespec/core/principles#add-new-machinery-only-for-a-current-requirement` intact.

Add `litespec/core/designing#build-extensible-mechanisms-and-populate-values-on-demand` to `docs/core/designing.md`. A LiteSpec mechanism that varies across consumers exposes a general closed-option structure accepting new values additively without breaking existing consumers, ships only the option values exercised by current consumers, and keeps structural capabilities on their owning records rather than mixed into visual or formatting options.

Add a concise direction-weighing line to `templates/consumer/project-agents.md`, and add `RulesDirections` to `litespec rules` so core design targets display the consumer's declared directions under `Directions:` directly after `Decided:`.

## Consequences

Consumers no longer carry duplicate future-proofing prose in their own `AGENTS.md`, and agents working on Domain types, Contracts, Persistence, Rulebooks, or specification records automatically see the declared directions in `litespec rules`. Claimwick's `direction/contractor-expenses` appears directly when an agent queries `litespec rules` on a Claimwick expense aggregate or decision, reminding the agent to keep submitter identity as a person rather than an employee number without adding contractor flows before a requirement cites the direction.

LiteSpec maintainers have one binding rule when introducing cross-consumer mechanisms such as rulebook dimensions, page types, or closed style options: build the extensible closed-option shape once, populate only the values current consumers prove in examples and tests, and keep capabilities such as entry-point regions on their owning records.

## Revisit Conditions

This decision reopens when a consumer needs module-scoped directions beyond product-level directions, or when static detection of hardcoded single-variant assumptions proves reliable enough to promote from judgment to a compiler or model check.
