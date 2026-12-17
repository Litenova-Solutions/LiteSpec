# Check-In

**Stack:** svelte

**Concern:** frontend-ui

Check-In states the rules for a desk where staff admit people one code at a time, with a connection that can drop. It owns three UI Registry items, `litespec-check-in-panel`, `litespec-sync-status` and the helper module `litespec-check-in-helpers`: a panel that looks a code up by typing or by scanning, a line that states whether the desk is in sync, and the pure functions that decide an outcome and queue a check made offline. A product whose staff admit nobody at a desk does not select it.

## Activation

Activation scope: `project`.

Applicable specification kinds: None.

You select `check-in` when any of the following holds:

- Staff at a desk look a code up and admit or refuse a person, such as a member at a library branch or a visitor at a reading room.
- The desk keeps working when the connection drops and sends its checks once the connection returns.
- A device camera reads the codes that people show.

## Baseline Relationship

This extension replaces no baseline provision. The UI Registry, its manifest fields and the rule that every route composes a page template stay under the [UI Package](../ui-package.md) page. A project that selects the extension installs its items with `litespec ui registry add`, which installs an extension item only for a project that names the extension in `selectedExtensions`. The items ship in no starter, and a core UI Registry item never imports one of them.

Selecting `check-in` switches on no record type. The panel is a custom screen, so a route that draws it states the custom archetype in its screen record and renders the panel inside `PageFrame` composed with layout primitives.

### The Panel

The check-in panel takes a code by manual entry or by scanning, asks the route to look it up, and draws the outcome. The five default outcome kinds are admitted, already admitted, refused, not found and failed, and a code checked offline draws as queued. The panel accepts extensible outcome tones (`admitted`, `refused`, `decision` and `queued`) alongside the five defaults, so a route sets the tone of each outcome while its word and icon stay distinct. It lists the last eight checks and shows the sync line. The route owns the lookup, the queue and the clock. The panel receives them as props and never reads the network or the time itself.

### The Sync Line

The sync status states whether the desk is online, offline, syncing or failed, with the number of checks that wait to be sent. It offers Retry in the failed state.

### Queued Is Not Admitted

A check made while the desk is offline is a queued check in the default `offlineMode: 'queue'`. The panel draws it as queued and never as admitted, because only the server decides whether a code admits a person. A desk holding a verified offline manifest sets `offlineMode: 'manifest'` and admits locally, with the outcome labelled as offline-verified pending sync until the server confirms the entry. The queue holds a normalized code once, so scanning the same code twice offline queues one check.

## Standards

### Draw an Offline Check as Queued Until the Server Admits It

**ID:** `litespec/packs/svelte/ext/check-in#draw-an-offline-check-as-queued-until-the-server-admits-it`

**Strength:** required

**Applies to:** artifact: component

**Statement:** An unverified offline check MUST be drawn as queued and never as admitted, while a check verified against a local offline manifest is drawn as offline-verified pending sync until the server confirms it.

**Rationale:** Admitting a person before the server holds the check lets a refused person in on a code the server would have turned down, such as an expired card. Drawing the check as queued tells the staff member that the decision is still open. A desk holding a verified offline manifest already holds the server's admission list downloaded before the connection dropped, so a local admission in `offlineMode: 'manifest'` is labelled as offline-verified pending sync until the server confirms the entry at the next sync.

**Example:** With the desk offline, a member's card check reads "Queued" with the sentence "The card code is saved on this device and is sent when the desk is online. Not admitted yet.", and the sync line reads "Offline" with "1 pending". After the connection returns and the server admits the code, the same line of the recent list reads "Admitted". A desk holding a verified offline manifest draws the same offline check as a local admission labelled as offline-verified pending sync, and its sync line still counts the check as pending until the server confirms it.

**Reviewed for:** Does a check made offline without a verified manifest read as queued and never as admitted, and does a manifest desk label its local admission as offline-verified pending sync? Take the desk offline in the Preview in `queue` mode and in `manifest` mode, check a code in each, and read the result.

### Offer Manual Entry Beside Scan

**ID:** `litespec/packs/svelte/ext/check-in#offer-manual-entry-beside-scan`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A check-in panel MUST offer manual code entry in every browser, and draw the Scan button whenever the browser provides `BarcodeDetector` or the route supplies a camera decoder such as `jsQR` over `getUserMedia`.

**Rationale:** The barcode detector API is experimental and absent in many browsers, including iOS Safari and Firefox, so a desk that depends on scanning stops when the browser lacks it, and a Scan button that does nothing sends staff in circles. Typing a code works on every device. A route enables scanning without `BarcodeDetector` by supplying `scanSupported: true` with a camera decoder callback, such as `jsQR` over `getUserMedia`, and the panel draws the Scan button for that route as well.

**Example:** On a desk browser with no detector and no route decoder the panel shows the code field and no Scan button. On a phone with `BarcodeDetector` it shows both, and on a phone without one whose route supplies `jsQR` over `getUserMedia` it shows both as well. A denied camera shows "The camera is not available. Type the code instead." and keeps the field.

**Reviewed for:** Does the panel offer the code field in every browser and draw Scan only when the browser provides `BarcodeDetector` or the route supplies a camera decoder? Open the Preview with the detector switched off, with a route decoder supplied, and with neither.

### State Each Outcome in Words and an Icon

**ID:** `litespec/packs/svelte/ext/check-in#state-each-outcome-in-words-and-an-icon`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A check-in panel MUST draw each outcome with its own word and its own icon, so that an admitted person is never shown by color alone.

**Rationale:** A desk lit by a window or viewed by a person who cannot tell green from red loses a color-only result, and admitting the wrong person is the costly mistake. A word is read by a screen reader and an icon is seen at a glance. The tone each outcome draws with is extensible alongside the five default outcome kinds, and a changed tone never replaces the word or the icon.

**Example:** "Admitted", "Already admitted" and "Refused" each draw their own icon beside the word, and a refusal adds its reason, such as "Not admitted: the card expired on 2026-11-30". A route that supplies extensible outcome tones (`admitted`, `refused`, `decision` and `queued`) keeps the same word and icon for each outcome and changes only the tone it draws with.

**Reviewed for:** Does each outcome carry a distinct word and icon besides its color? Draw each outcome and look at it in grayscale.

### Take the Online Flag and the Clock as Arguments

**ID:** `litespec/packs/svelte/ext/check-in#take-the-online-flag-and-the-clock-as-arguments`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A check-in helper MUST take the online flag and the current instant as arguments, reading neither the network nor the clock.

**Rationale:** A function that reads the clock or the network cannot be tested for the offline path or the instant a check was queued without faking the platform. Arguments make each decision a plain function of its inputs.

**Example:** `syncSummaryOf(queue, online, syncing, failedIds)` takes the route's probe result as `online`, and `enqueueEntry(queue, entry)` stores the instant the entry already carries in `at`, which the panel builds from its `now` prop.

**Reviewed for:** Does each helper in the module take the online flag and the instant as arguments, with no read of `navigator`, `fetch` or `Date`? Read the module.

## Conventions

### Announce Only the Sync State Word

**ID:** `litespec/packs/svelte/ext/check-in#announce-only-the-sync-state-word`

**Strength:** default

**Applies to:** artifact: component

**Default:** The sync line states its word and the pending count as text, and announces only the state word through a polite status region, with the pending count drawn outside the region.

**Replacement:** A project whose staff need the count announced records that in its design notes and applies it to every desk.

**Reviewed for:** Does the status region speak only the state word, and does the count appear as text outside it? Read the rendered markup.

### Supply the Online Flag from the Route's Own Probe

**ID:** `litespec/packs/svelte/ext/check-in#supply-the-online-flag-from-the-routes-own-probe`

**Strength:** default

**Applies to:** artifact: route

**Default:** The route that draws the panel supplies the online flag from its own probe of the server, such as a lightweight request on an interval, and not from the browser's online event alone.

**Replacement:** A project whose browser reports a lost connection reliably records the event it trusts and uses it for every desk.

**Reviewed for:** Does the route set the online flag from a probe of the server it checks against? Read the route and take the server down.

## Dependencies

Packages: None.

Related extensions: None.

Guides: None.
