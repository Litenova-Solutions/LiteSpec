# Edges and Screens

**Stack:** any
**Concern:** records

This page states how the product meets the outside: the integration events it trades, the notifications it sends, the entry points callers use, the screens people see, and the external systems it talks to. It is for agents who write edge records from Intent and for reviewers who check that every crossing of the boundary is declared. An undeclared crossing fails in production where no check looked.

## Concepts

### Integration Events

An integration event is a published fact crossing the bounded context in CloudEvents form. Its `direction` says whether the product sends or receives the fact: `send` for facts the product emits, and `receive` for facts it accepts from outside. A fact for the other modules of the same product is a module event instead, which stays inside the bounded context, as the [Automation page](automation.md#module-events) states. An integration event carries full typed `fields`, because it crosses the bounded context and needs a full contract. A module event instead selects `fields` from the domain event it translates.

Each event states how far readers trust it. With `trigger-only` trust, the event wakes the reader, and the reader returns to the source for the facts. With `fields` trust, the fields on the event are fit to act on directly. The event carries `summary` and `delivery`: what it announces and who acts on it, and how it reaches its readers.

An outbound event names exactly one domain event in `translates`: the inside fact it carries outward. The use cases whose `raises` carries that domain event publish it, so each outbound event has exactly one publishing module.

No record declares the publishing as an effect, and no user code publishes the event. The pipeline step staging raised domain events also stages each module event and each integration event translating them, built from the domain event alone.

A read model in another module copies module events or integration events, as the [Automation page](automation.md#read-models) states. Claimwick emits `integration-event/reimbursement-requested` when spending approves an expense, for example, and the payout bank settles the reimbursement from it.

Every integration event names the external system it travels in `via`. An outbound event publishes only `fields` its translated domain event carries. The record carries `compatibility`, and the explanation file beside the record restates Compatibility from `compatibility`, carries Consumers, and carries Example.

| Field | Meaning |
|:---|:---|
| `direction` | `send` or `receive`. |
| `eventType`, `source`, `subject` | The CloudEvents type, source, and what the subject identifies. |
| `fields` | `{ name, meaning, type, identifies, items, fields, required, classification }` entries, with the field types and the list shape use-case `inputs` use, as `litespec/core/use-cases#describe-every-use-case-input-with-origin-and-classification` states. A list field uses `type: list` with `items:`. An object field uses `type: object` with `fields:` holding two or more scalar entries; `required: false` on the object means the whole group is present or absent together. |
| `dataschema` | The URL the `fields` follow, optional. |
| `trust` | `trigger-only` or `fields`. |
| `correlation` | How an inbound event is matched, inbound only. |
| `translates` | The domain event it carries outward, on an outbound event; the event publishers are the use cases raising it. |
| `requires` | The permission reading it, outbound only, optional. |
| `via` | The `external-system/...` or `entry-point/...` the event travels, required. An inbound event names an `entry-point/...` of kind `webhook` or an `external-system/...` whose broker or stream the module subscribes to. |
| `compatibility` | How the event stays compatible with its consumers, required. |

### Facts Two Modules Keep

One module owns each fact, and any other module keeps a copy. The owning module publishes a module event, and the reading module keeps a read model from it, as [Automation](automation.md) states. A decision needing the owner current value is decided in the owning module instead, as `litespec/core/automation#decide-current-truth-in-the-owning-module` states.

A copy lags behind its owner: state one module derives from another module event is eventually consistent. A command refusing or gating on a derived copy decides on stale state, since the event moving the fact arrives after the command commits.

Where two modules need to agree on what arrived late, each compares timestamps the owning modules wrote themselves. Claimwick closes each month for new reimbursements. Each expense carries the approved moment spending wrote, and each close carries the moment the close was recorded. An approval stamped after the month the close recorded counts toward the next month, even where its event arrives late:

```text
close of March recorded at 2026-04-02 09:00
expense A approved at 2026-03-30 14:00 -> counted in March as closed
expense B approved at 2026-04-03 10:00 -> counted in April, although its event arrives with late March events
```

This removes the lock and the race: each arrival classifies itself against owner-written moments. Where comparing moments leaves the act unsettled, the acting module confirms with the owner before it commits, through the owner public query sent with a declared `queries` edge, as [Automation](automation.md) states.

### Boundary Checks State Receiving Preconditions

Each module refuses at its own boundary. The confirming module states the receiving module preconditions as its own rules and names the receiving rules in prose. The receiving module checks again when it acts.

The second check guards against changes between the two acts, so the pair forms two boundaries, not one rule written twice. A rule governs another module records only through a declared dependency, as `litespec/core/model#connect-across-modules-only-through-declared-dependencies` states. Without one, each module states the check at its own boundary. Claimwick's payout module confirms each transfer before calling the bank. It states its own rule that a transfer settles only a payable reimbursement, naming spending's reimbursed-once rule in prose, and spending checks the rule again when it posts the settlement.

### Notifications

A notification is one message to a person, with its template, audience, `channels`, and consent. A call to a system is not a notification: it is an outbound integration event or an external-system operation.

Each notification names the external system delivering it in `via`. Consent is recorded data, not a flag on the message: an aggregate carries it, use cases grant and withdraw it, and a rule requires it. Each claim the message makes cites the requirement behind it, so assured sentences stay carried promises.

Suppression lives on the notification in `suppressedWhen`, and the scenarios showing the message sending nothing count as full scenarios.

Claimwick's `notification/spending.receipt-reminder` sends the `receipt-reminder-manager` template to the manager. The notification carries `summary`, and Content, Delivery, and Example live in the explanation file beside the record file.

| Field | Meaning |
|:---|:---|
| `message` | `{ templateKey, parameters }` with the template key and its parameter names. The localized text lives in template files, and `translations` carries the refusal message by locale where the message refuses. |
| `audience`, `channels` | The actors addressed and the `channels`: `email`, `sms`, `push`. |
| `via` | The `external-system/...` delivering the message, required. |
| `consentRule` | The `rule/...` requiring consent for the send, where consent applies. |
| `frequency`, `deduplicationKey` | `once` or `per-attempt`, and the deduplication template over the trigger payload. |
| `suppressedWhen` | The suppression condition, optional. |
| `claims` | `{ claim, requirement }` entries for what the message says. |
| `fulfills` | The requirements carried. |

### Entry Points

An entry point is one way outside callers reach the product. Each entry point declares its `authentication`, as the [Access page](access.md) states, and names its `audience` in `actor/...` ids.

Served content is a static script or legal text with its path, content type, cache control, and versioning, listed in `servedContent` on a browser entry point. It is content served unchanged, not a use case run, so it carries no behavior.

| Kind | Meaning |
|:---|:---|
| `browser`, `api`, `webhook`, `device`, `cli`, `mcp` | A browser app, a public interface, an inbound hook, a device, a command line, or a model context channel. |

| Field | Meaning |
|:---|:---|
| `audience` | The `actor/...` ids using this entry point, required. |
| `session` | How long a session lasts, `{ lifetime, idleTimeout }` as ISO 8601 durations, where sessions apply, and in `holds` the `aggregate/...` ids whose chosen record the session keeps, such as the business a person works in. |
| `reauthenticateWhen` | When a fresh sign-in is required, one condition clause per trigger. |
| `excludes` | What the entry point leaves out, one sentence per exclusion. |

The explanation restates Audience from `audience`, Authentication from `authentication`, `session`, and `reauthenticateWhen`, and Excludes from `excludes`.

An entry point used by people states two things about its audience. Its `density` says how much each screen shows at once: `public-light` for pages showing little, `application-balanced` for screens balancing work and guidance, or `admin-dense` for screens packing dense rows. Its `voice` says in a sentence or two how the product addresses that audience.

One density and one voice per entry point keeps every screen of one audience at the same weight and in the same tone. The Claimwick employee app states `application-balanced`, for example. The optional `protocol` block belongs to the `devices` extension. The [access page](access.md) states actors, roles, and permissions.

### Screens

A screen is one page a person sees through a `browser` or `device` entry point. Its record lives at `behavior/entry-points/<entry-point>/screens/<entry-point>.<name>/<entry-point>.<name>.yaml` with the identifier `screen/<entry-point>.<name>`, such as `screen/claimwick-app.expense-list`. The folder already states its entry point, so the record writes no up-link.

It names its `route`, the route template its stack uses: a web path. It names the use cases it `offers` and the flow steps it `serves`.

An overlay with no route of its own names the screen it opens on in `host` instead. A screen carries exactly one of `route` and `host`. Its `summary` states what a person does on the page. A navigation screen offers no use case and says so in its `summary`.

A screen states what a person does there, and what the person sees follows from it. The results it shows come from the use cases it offers, its outgoing links come from its route, and the sentence shown for a refusal is joined by the refusal id. None of those are written on the screen. Intent carries no screen either: a flow step states what a person achieves, and the book adds the screen carrying the step as context.

The route entry rendering a screen carries its mark, in the form its stack page states, naming `screen/...`.

The builder computes `calls` from the route entry. It follows imports within the route's own folder, the frame, and the modules folder, so a frame helper the route reads and a module the route imports count, with every module that module composes. It collects generated-client operation calls: a query helper the client generator emits for an operation, such as its options, query key, or mutation, counts as a call to that operation. It maps each operation through the endpoint mark to its use case.

A full-page navigation to a marked endpoint route counts as a call too: an `href`, a form `action`, a `goto`, or a `window.location` write whose string or template head starts with the route's fixed prefix. So does a call from the route's layouts: each `+layout.ts` and `+layout.server.ts` above the route counts for every screen under that layout, with every frame and module file those layouts reach.

It follows neither route folders from a layout nor shared packages from either. A call a shared component makes is not the screen's offer, while a call a composed use-case module makes is. An operation resolving to two use cases is reported as a reader diagnostic instead of silently assigned to one. The builder compares the computed `calls` with `offers`: a layout call counts the use case reached and satisfies an offer, but only the route's own calls require the screen to offer them.

A flow step is exercised when a passing test proved a scenario of a use case serving the step.

The screen routing provisions for screen records, routes, offers, served steps, and refusal sentences stand on the [Information Architecture page](ui-ia.md).

### External Systems

An external system is one system outside the bounded context that the product exchanges messages with. It is named for the role the system plays, not for its vendor, and it states the vendor in `vendor`, so changing vendors changes one field and one adapter folder. It names the actor it represents in `represents`: an outside system acting in a flow is an actor of kind `system`, and the system record names that actor.

Where the integration calls the product instead of the other way around, that is still an external system: one calling through an API entry point. Claimwick's payout bank is an external system whose charge operation the spending module calls.

Each operation declares its action, timeout, response, and cache, and states its retry behavior in `retries` prose. The timeout is an ISO 8601 duration such as `PT10S`. The retry count lives on the calling edge in `onFailure.retry.maxAttempts`.

Its erasure position states how personal data leaves it: `{ "mode": "call", "operation": "external-system/<name>#<operation>" }`, `{ "mode": "event", "event": "integration-event/<name>" }`, or `{ "mode": "unsupported", "reason": "..." }`, `manual`, or `not-applicable` with its acceptance.

Its `summary` states what the system does for the product and who operates it. It names the aggregates and data classes it carries in `processes`, as `{ aggregate: aggregate/<m>.<a>, dataClass: <name> }` entries.

| Field | Meaning |
|:---|:---|
| `vendor` | The vendor behind the system, in a few words. |
| `represents` | The `actor/...` the system stands for in flow steps. |
| `operations` | `{ name, action, timeout, onTimeout, retries, response, cache, rejected, accepted, unknown }` entries; action is `send` or `receive`, `timeout` is an ISO 8601 duration, `retries` is optional prose. The outcome handling separates `rejected`, `accepted`, and `unknown`; the `unknown` case names its handling in `onUnknown` as `dedupe-key`, `reconcile`, or `retry-safe`. |
| `erasure` | `{ "mode": "call", "operation": "external-system/<name>#<operation>" }`, `{ "mode": "event", "event": "integration-event/<name>" }`, or `{ "mode": "unsupported" \| "manual" \| "not-applicable", "reason": "..." }` with `basedOn`. `unsupported` means the operator removes the data without product help, `manual` means people remove it outside the product, and `not-applicable` means the system keeps no personal data after the product sends it. |
| `processes` | The aggregates and data classes the system carries, as `{ aggregate, dataClass }` entries. |

### Where Providers Meet the Product

Each provider is recorded as an external system with its operations and its erasure path. A use case reaches the outside through a `calls` effect that names one operation the system declares. The module owns a port named for the business action, such as sending a payout, while Infrastructure holds the client, the SDK, the authentication, and the transport models.

One adapter folder groups the options class, the client, the transport models, the mappings, and the registration module. A provider change then lands in one place. The Claimwick payout provider groups its options, client, transport models, and mappings in its adapter folder.

### How Calls Leave the Product

A provider call runs from an event handler or a job after the outbox delivers the fact, with one delivery per handler. A command records its intent first and answers; the handler calls the provider after the commit, so a provider failure retries with the accepted change intact. A query changes nothing, so an inline call that fails fails that read alone.

Each client binds its base address, credentials, timeout, and policy through options validated at startup. HTTP integrations build on `HttpClientFactory` with service discovery, with no client constructed per request. Retries cover transient failures with a bound and jitter, spreading repeated calls over time.

Each provider error maps to a rejected, accepted, or unknown outcome with a project-owned result and stable diagnostics from the project catalog. Each unknown case names its `onUnknown` handling: `dedupe-key` reuses the provider key on retry, `reconcile` settles the effect out of band, and `retry-safe` repeats a call the receiver tolerates twice. API responses carry the mapped outcome, with provider bodies, credentials, headers, exception types, and account identifiers left out.

### How Messages Enter the Product

Each inbound integration event declares its trust: trigger-only wakes a read of the source, while payload is fit to act on, with the correlation that matches it. The record names the entry point or external system it travels in `via`.

A webhook arrival carries a per-message signature over the raw body, checked first, before parsing or any other check. A subscription arrival authenticates at the subscription, so the handler checks event identity, schema, size, and replay protection on each message.

Spreadsheet imports treat formula-leading values at the boundary, as the provision below states. Integration tests run against WireMock.Net or a protocol-specific local endpoint. The suite covers timeout, connection failure, transient and permanent responses, malformed payloads, rate limits, duplicate delivery, and unexpected shapes, with the timeout case exercising the unknown outcome and its `onUnknown` handling.

## Standards

### Describe Every Integration Event the Product Sends or Receives

**ID:** `litespec/core/edges#describe-every-integration-event-the-product-sends-or-receives`

**Strength:** required

**Applies to:** artifact: record:integration-event

**Statement:** Each integration event MUST declare its action, its CloudEvents identity, its typed payload, the trust its readers place in it, and the entry point or external system it travels in `via`.

**Rationale:** Without a stated action, a published fact reads both ways: an outbound notice is answered as an order, and an inbound claim is taken as authoritative. The action, the CloudEvents identity, the typed payload, the trust level, and the entry point or external system in `via` state what the fact is, how far readers follow it, and what it travels through. Each payload field carries the field types use-case inputs use, and a money field carries an amount with an ISO 4217 currency. An event names the `dataschema` URL its payload follows where one exists. An inbound event also declares its `correlation` and its arrival, while an outbound event declares its translated domain event and its optional `requires`.

**Checked by:** `litespec model check` reports `record-invalid` for an integration event without action, CloudEvents identity, typed payload, trust, or `via`.

### Publish Every Outbound Integration Event from the Event It Translates

**ID:** `litespec/core/edges#publish-every-outbound-integration-event-from-the-event-it-translates`

**Strength:** required

**Applies to:** artifact: record:integration-event, record:use-case

**Statement:** Each outbound integration event MUST name in `translates` the domain event it carries, and is published only from that domain event, by the pipeline step that stages raised events.

**Rationale:** Where a handler builds an integration event from whatever the aggregate carries after the act, it publishes state the act announced nowhere, and a second handler publishes the same event with a different payload. Deriving the event from the one domain event it translates keeps every published field a field of the announced fact. The publishing use cases then follow from `raises`, with no second declaration to drift. A publish call in user code is an edge no record declares, so the stack reader reports it.

**Example:** Claimwick's `integration-event/expense-submitted` translates `domain-event/expense.submitted`, so `use-case/spending.submit-expense`, raising that event, publishes it, and its handler publishes nothing.

**Checked by:** `litespec model check` reports `record-invalid` for an outbound integration event without `translates`, `event-field-uncarried` (level G) for a payload field its translated domain event does not carry, and `effect-undeclared` for an event a handler, event handler or job publishes itself; `dotnet build` reports `LS2022` for an event published by user code.

### Name Published Events in the Domain's Words

**ID:** `litespec/core/edges#name-published-events-in-the-domains-words`

**Strength:** required

**Applies to:** artifact: record:integration-event

**Statement:** Each outbound integration event MUST be named for the business fact, without internal words.

**Rationale:** An integrator reads the published name as the business fact. Words such as `staged`, `dispatch`, or `outbox` describe the machinery delivering it instead of the fact itself. A name carrying the fact travels across the boundary unchanged.

**Example:** Claimwick names its event `expense-reimbursement-requested` for the requested reimbursement, while `expense-reimbursement-staged` names the staging step and is reported.

**Checked by:** `litespec model check` reports `integration-event-name-invalid` (level G) for an outbound event named with an internal word.

### Name How Every Inbound Integration Event Arrives

**ID:** `litespec/core/edges#name-how-every-inbound-integration-event-arrives`

**Strength:** required

**Applies to:** artifact: record:integration-event

**Statement:** Each inbound integration event MUST name how it arrives in `via`.

**Rationale:** An inbound fact with no stated arrival is accepted anywhere: each handler invents its own intake, with its own trust decision. Naming the arrival gives each inbound fact one entry point with one authentication, where trust and correlation hold. That is either the `webhook` entry point a provider calls or the external system whose broker or stream the module subscribes to.

**Example:** Claimwick's receipt-scan-available event names the scanning provider webhook entry point in `via`, and the payout-settled event names the payout bank stream the spending module subscribes to.

**Checked by:** `litespec model check` reports `record-invalid` for an inbound integration event without `via` naming a webhook entry point or a subscribed external system.

### Describe Every Notification with Audience Channel and Consent

**ID:** `litespec/core/edges#describe-every-notification-with-audience-channel-and-consent`

**Strength:** required

**Applies to:** artifact: record:notification

**Statement:** Each notification MUST declare its template, audience, channel, consent rule, frequency, deduplication key, parameters, locale, and delivering system.

**Rationale:** A message without a declared audience and consent reaches the wrong actors, ignores consent, and repeats without control. Declaring the template with its parameters and locale, the audience, the channel, the consent rule, the frequency, the deduplication key, and the delivering system puts the message beside its promise. A notification is a message to a person. A webhook to a system is an outbound integration event.

**Checked by:** `litespec model check` reports `notification-effect-missing` for a notification no use case, reaction, or job sends, and fails a notification without its declared fields.

### Match Notification Templates to the Template Store

**ID:** `litespec/core/edges#match-notification-templates-to-the-template-store`

**Strength:** required

**Applies to:** artifact: record:notification

**Statement:** The `template` keys the notification records declare and the keys the project's template store holds MUST be the same set.

**Rationale:** The template key is the one join between a notification promise and the text a person receives. A declared key the store lacks fails at send time, and a stored template no notification declares is text nobody reviewed. A notification whose body the sender composes at send time declares `template: none` and stays out of the comparison.

**Example:** Claimwick's `notification/spending.receipt-reminder` declares `template: receipt-reminder-manager`, which the template store holds.

**Checked by:** `litespec model check` reports `template-unimplemented` (level S) for a declared key the store the stack page names lacks, and `template-unrecorded` (level S) for a stored key no notification declares, in a project whose stack configuration names a template store.

### Use Every Declared Template Parameter

**ID:** `litespec/core/edges#use-every-declared-template-parameter`

**Strength:** required

**Applies to:** artifact: record:notification

**Statement:** Every parameter a notification declares in `parameters` MUST appear as a placeholder in at least one of its template's texts.

**Rationale:** A declared parameter is part of the message promise: the order number in a confirmation, or the name in a reminder. A parameter the template uses nowhere is a promise the message keeps poorly, and it usually means someone rewrote the template without updating the record.

**Example:** Claimwick's `notification/spending.receipt-reminder` declares the parameter `submitterName`, and the `receipt-reminder-manager` template renders it as `{{SubmitterName}}`.

**Checked by:** `litespec model check` reports `template-param-drift` (level S) for a declared parameter whose placeholder, in the case the stack page states, appears in none of its template's texts.

### Name Each Template for Its Subject, Event and Audience

**ID:** `litespec/core/edges#name-each-template-for-its-subject-event-and-audience`

**Strength:** required

**Applies to:** artifact: record:notification

**Statement:** Each notification template key MUST read `<subject>-<event>-<audience>`, with the audience name the record declares in `audience`.

**Rationale:** A key naming its subject, its event, and its audience tells every reader what the message is about and who receives it. A key naming none of the three hides both.

**Example:** Claimwick's `receipt-reminder-manager` names the receipt, the reminder, and the manager audience, while `email-change-confirmation` lists no audience and is reported.

**Checked by:** `litespec model check` reports `template-key-invalid` (level G) for a template key ending in no name the notification declares in `audience`.

### Give Each Entry Point a Kind

**ID:** `litespec/core/edges#give-each-entry-point-a-kind`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** Each entry point MUST declare its kind and its `authentication`.

**Rationale:** An entry point with no kind is entered any way: a webhook is called as a page, and a device as a browser. Declaring the kind, one of `browser`, `api`, `webhook`, `device`, `cli`, or `mcp`, together with its `authentication`, states how callers arrive and how they prove themselves.

**Checked by:** `litespec model check` reports `record-invalid` for an entry point without `kind` or `authentication`.

### State the Density and Voice of Each Entry Point

**ID:** `litespec/core/edges#state-the-density-and-voice-of-each-entry-point`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** Each browser or device entry point MUST state its density in `density` and how the product addresses its audience in `voice`.

**Rationale:** Each audience reads its own screens: a public page shows little, an application screen balances work and guidance, and an admin screen packs dense rows. One density per entry point keeps every screen of one audience at the same weight, and one voice keeps the product addressing that audience the same way on each screen. Both sit on the entry point record, because the audience is what an entry point models.

**Example:** The Claimwick employee app entry point states `application-balanced` in `density`, with the `voice` "Claimwick addresses the employee plainly and names the next step on every screen."

**Checked by:** `litespec model check` reports `record-invalid` for a browser or device entry point without `density` or `voice`, and `record-invalid` for a `density` outside public-light, application-balanced, and admin-dense.

### Name Each External System for Its Role

**ID:** `litespec/core/edges#name-each-external-system-for-its-role`

**Strength:** required

**Applies to:** artifact: record:external-system

**Statement:** Each external system MUST be named for the role the system plays, never for its vendor.

**Rationale:** A record named for its vendor ties the specification to one provider: changing vendors renames the record, its identifier, and every citation. A record named for the role keeps its name while vendors change, and the vendor sits in one `vendor` field beside it.

**Example:** `external-system/identity-provider` names the role, with the vendor in `vendor`. `external-system/kinde` names the vendor and is reported.

**Checked by:** `litespec model check` reports `record-invalid` for an external system whose name equals its vendor, ignoring case and separators.

### State the Vendor of Each External System

**ID:** `litespec/core/edges#state-the-vendor-of-each-external-system`

**Strength:** required

**Applies to:** artifact: record:external-system

**Statement:** Each external system MUST state its vendor in `vendor`.

**Rationale:** The vendor is the provider behind the role: who operates the system the record names. Stated in one field, a vendor change edits that field and the one adapter folder, and every operation, erasure position, and port name stays put.

**Example:** `external-system/identity-provider` carries its provider in `vendor`.

**Checked by:** `litespec model check` reports `record-invalid` for an external system without `vendor`.

### Name the Actor Each External System Represents

**ID:** `litespec/core/edges#name-the-actor-each-external-system-represents`

**Strength:** required

**Applies to:** artifact: record:external-system

**Statement:** Each external system MUST name the actor it represents in `represents`.

**Rationale:** An outside system acting in a flow is an actor of kind `system`. Every link points from the later record to the earlier one, so the Behavior system record names its Intent actor in `represents` instead of the flow naming the system. The reverse view is gathered for `model query` and the book, stored nowhere.

**Example:** The text gateway record names the text gateway actor in `represents`, and the flow step sending the overdue notice names that actor in `actor`.

**Checked by:** `litespec model check` reports `record-invalid` for an external system without `represents`, and `reference-unknown` for a `represents` naming no written actor.

### Describe Every External System Operation

**ID:** `litespec/core/edges#describe-every-external-system-operation`

**Strength:** required

**Applies to:** artifact: record:external-system

**Statement:** Each external system MUST describe its operations with action, timeout, timeout handling, response, and cache.

**Rationale:** Without a declared shape, an outside call fails unpredictably: timeouts hang, retries double-charge, and responses fail to parse. Describing each operation with its action of `send` or `receive`, its timeout with its timeout handling, its response, and its cache states the coupling beside the system. The `retries` prose states the retry behavior in words beside `onTimeout`, while the retry count lives on the calling edge in `onFailure.retry.maxAttempts`.

**Checked by:** `litespec model check` reports `record-invalid` for an external system operation without action, timeout, timeout handling, response, or cache.

### State the Outcome of Every Outside Call

**ID:** `litespec/core/edges#state-the-outcome-of-every-outside-call`

**Strength:** required

**Applies to:** artifact: record:external-system

**Statement:** Each external-system operation MUST separate its `rejected`, `accepted`, and `unknown` outcomes, with the `unknown` case naming its handling in `onUnknown`.

**Rationale:** An outside call ending unknown is neither done nor safe to repeat: a timeout after the provider charged double-charges on retry, while a drop after no charge loses the act. Separating the three outcomes states what each ending means, and naming the unknown handling in `onUnknown` states how the product recovers: `dedupe-key` for a provider idempotency key, `reconcile` for a later comparison, or `retry-safe` for a call the receiver tolerates twice.

**Example:** Claimwick's payout-bank charge operation names `rejected` for a refused charge, `accepted` for a queued payout, and `unknown` with `onUnknown: dedupe-key` for a timeout retried with the provider key.

**Checked by:** `litespec model check` reports `record-invalid` for an external-system operation without separated `rejected`, `accepted`, and `unknown` outcomes or with an `unknown` case naming no `onUnknown` handling.

### Protect Non-Idempotent Calls

**ID:** `litespec/core/edges#protect-non-idempotent-calls`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An external client MUST NOT retry a non-idempotent provider call without provider idempotency and documented replay behavior.

**Rationale:** A payout, a shipment, or any irreversible call performed twice charges twice or ships twice. Provider idempotency plus documented replay behavior turns the retry into a repeat the provider absorbs.

**Example:** The Claimwick payout retry reuses the provider deduplication key, and the replay notes state that a repeated send-batch settles once.

**Reviewed for:** Does every retried non-idempotent provider call rest on provider idempotency and documented replay behavior? Check the retry paths.

### Verify Inbound Provider Messages

**ID:** `litespec/core/edges#verify-inbound-provider-messages`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An inbound provider handler MUST verify signature, timestamp tolerance, replay protection, content type, size, schema, and event identity before processing on a webhook arrival, and event identity, schema, size, and replay protection on a subscribed broker or stream arrival.

**Rationale:** Inbound bytes arrive from the network, where any sender reaches the endpoint. Each check guards one part of that boundary: the signature proves the sender, the timestamp and replay protection stop old copies, and content type, size, schema, and event identity stop malformed or oversized bodies. The signature runs over the raw body first, since parsing first hands an unauthenticated caller the parser.

**Example:** A Claimwick payout-bank webhook with a failed signature returns `401` with no body.

**Reviewed for:** Does every webhook inbound handler run the checks its arrival requires, and does every subscription inbound handler verify event identity, schema, size, and replay protection? Check the inbound handlers.

### Process Duplicate Messages Safely

**ID:** `litespec/core/edges#process-duplicate-messages-safely`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An inbound provider handler MUST store or process duplicate events idempotently.

**Rationale:** Providers repeat delivery after a timeout or a lost acknowledgement, so the same event arrives twice. Storage or processing that absorbs the repeat leaves one accepted effect, while a handler without that protection pays or notifies twice.

**Example:** Claimwick stores the processed event identity for each payout-bank notification and drops the second copy.

**Reviewed for:** Does every inbound provider handler leave exactly one accepted effect for a duplicate event? Check the duplicate-delivery paths.

### Reject Formula-Leading Import Values

**ID:** `litespec/core/edges#reject-formula-leading-import-values`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A CSV or spreadsheet import MUST reject or neutralize a value that begins with a formula-leading character.

**Rationale:** The formula-leading characters are the equals sign, the plus sign, the minus sign, the at sign, the tab, and the carriage return. A value that opens with one evaluates as a formula in the next tool that opens it, and the value travels through the store into later exports. [CSV injection](https://owasp.org/www-community/attacks/CSV_Injection) stops at the boundary that admits the value.

**Example:** A Claimwick member import rejects the row and names the row and the field. An import that neutralizes the value records what it changed.

**Reviewed for:** Does every CSV or spreadsheet import reject or neutralize each formula-leading value? Check the import boundaries.

## Conventions

None.
