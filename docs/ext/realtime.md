# Live Delivery

**Stack:** any

**Concern:** infrastructure

Live updates reach open screens in seconds over a realtime transport the browser keeps open. This page is for teams that measured polling against an update target and accepted the cost of disconnects and missed messages. Pick the transport by direction, bound the resources, and prove recovery before the first release.

## Activation

Activation scope: `local`.

Applicable specification kinds: `use-case`, `flow`.

A use case or flow selects this extension for live updates after the team measures polling against the update target: the polling interval, the visible delay, the request cost, and the required update speed. The selection also records the accepted cost of disconnects and missed messages: how the client recovers when the connection drops or a notification never arrives.

## Baseline Relationship

This extension replaces no baseline provision. It switches on no optional record type: each pushed update is a notification record, and each resource bound is a setting record.

One-way notifications travel over server-sent events, which need no added package because the platform ships them.

### Measure First, Then Pick the Transport

Each realtime use case documents the polling baseline beside the choice: polling behavior, measured cost, update target, expected connections, and recovery behavior. A decision with no measured update requirement behind it spends connection capacity and operating attention for the look of speed. Polling stays where polling meets the target.

One-way updates from server to browser travel over server-sent events over plain HTTP, which passes through proxies and firewalls without extra negotiation. Two-way messages, server-managed groups, and transport fallback call for SignalR, built for interaction that one-way events fail to carry. The use case page records the transport choice with its expected hosted-platform support, since hosts cap connection duration, idle timeouts, and transport upgrades in different ways.

### Freshness, Access, and Recovery

A query served over realtime declares its speed on its output as `{"mode": "immediate"}`. The declaration tells each client reading the live value how current the value is.

Each connection passes authentication, and every user-scoped, tenant-scoped, or resource-scoped subscription passes its own authorization check. One valid connection opens the door; the subscription check decides which rooms the caller enters, so one tenant hears nothing from another. Access passes revalidation on token and session lifetime, closing the connection whose grant ended instead of streaming to a caller who no longer qualifies.

Each client reconnects with bounded backoff and refreshes authoritative state after a gap, replacing whatever missed notifications carried. Each client also absorbs repeats and reordering, reaching the correct state whether a notification arrives twice or two of them swap places. A client applying each notification as an absolute overwrite corrupts its state on the first duplicate.

### Bounds and Placement

Each deployment records four setting bounds: concurrent connections per host, receive message size, parallel invocations per connection, and client timeout. Each value comes from the deployment's own connection count and message size with the observation behind it. No server buffers an unbounded stream for a slow client; bounded buffering with backpressure disconnects the slow reader or slows delivery to it, so one slow reader starves nothing else.

Transport code lives at the outer boundaries: hubs or endpoints in WebApi, publication adapters in Infrastructure, and browser connections under `lib/realtime/`. Feature code reaches the connection through narrow use-case-specific functions, keeping subscription strings and payload shapes beside the feature that owns them instead of spreading raw connection calls through business code.

## Standards

### Bound Realtime Resources with Settings

**ID:** `litespec/ext/realtime#bound-realtime-resources-with-settings`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each deployment that uses realtime delivery MUST state concurrent connections per host, receive message size, parallel invocations per connection, and client timeout as setting records and bound buffering for each slow client so no stream grows without limit.

**Rationale:** An unbounded connection count, message size, or buffer lets one slow or faulty client consume host capacity that other clients need. Stating each bound as a setting record gives the deployment one place to size it from measured connection counts and message sizes, and bounded buffering with backpressure disconnects the slow reader or slows delivery to it instead of starving every other reader.

**Example:** Claimwick states its realtime limits as setting records: 500 concurrent connections per host, a 64 KB receive message size, 4 parallel invocations per connection, and a 30 second client timeout, each beside the observation that sized it.

**Reviewed for:** Does each realtime deployment state all four bounds as setting records and bound buffering for a slow client? Check the setting records beside the realtime transport configuration.

### Authorize Each Subscription and Revalidate Access

**ID:** `litespec/ext/realtime#authorize-each-subscription-and-revalidate-access`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each realtime subscription MUST pass its own authorization check when it opens and stay open only while revalidation of token and session lifetime still grants the caller access to its scope.

**Rationale:** Connection authentication proves who the caller is, not which rooms it may enter. A per-subscription check keeps one tenant from hearing another tenant's updates, and revalidation closes the subscription whose grant ended instead of streaming to a caller who no longer qualifies.

**Example:** Claimwick opens an expense-approval subscription only after checking the caller's organization scope, and closes that subscription when revalidation finds the caller's session grant ended, while the authenticated connection itself carries no scope.

**Reviewed for:** Does each subscription pass its own authorization check at subscribe time and close when revalidation ends its grant? Check the subscription authorization beside the realtime transport code.

### Reconnect with Bounded Backoff and Authoritative Refresh

**ID:** `litespec/ext/realtime#reconnect-with-bounded-backoff-and-authoritative-refresh`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each realtime client MUST reconnect with bounded backoff after a disconnect and refresh authoritative state after any gap before it applies further notifications.

**Rationale:** Immediate retry on a dropped connection turns an outage into a reconnect storm, and notifications missed during the gap leave client state stale. Bounded backoff spaces the retries, and authoritative refresh replaces whatever the missed notifications carried, so the client reaches correct state even when notifications also arrive twice or out of order.

**Example:** The library product reconnects its hold-count display with backoff capped at 30 seconds, then re-reads the authoritative hold count before it applies the next notification, so a hold placed during the disconnect still shows.

**Reviewed for:** Does each realtime client reconnect with bounded backoff and refresh authoritative state after a gap? Check the client reconnect code beside its transport configuration.

## Conventions

None.

## Dependencies

Packages: Selecting SignalR adds `@microsoft/signalr`. The project records a decision for the package and pins it in the manifest.

Related extensions: None. See the core [Durable Delivery](../core/outbox.md) page for durable staged delivery.

Guides: None.
