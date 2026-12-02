# Derive Interface Structure from User Jobs and Work Cadences

Sitemaps follow user jobs and work cadences, and each screen, navigation group, and summary query stays bounded to the job it serves.

## Context

Products grew interfaces by copying backend modules and aggregates into navigation. Readers then searched routes named after stored records instead of the work they came to do. Settings areas gathered 8 to 15 loose sub-routes, and one decision with mutually exclusive branches broke into several pages that each repeated the same context.

Overviews told a different story. A browser paged through a full collection to compute totals and charts, so a slow load or an early stop changed the figures. The general need is an interface that puts each job where the person expects it, reveals specialist work on request, keeps one decision on one screen, and reads bounded summaries from the modules that own the facts.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Derive sitemaps from user jobs with bounded navigation, progressive disclosure, mode-scoped workbenches, and module-owned summaries | Routes answer to the person's cadence, specialists stay out of the everyday sidebar, one decision stays on one screen, and dashboards read one bounded query per owner. | The team must group settings facets, state modes on workbench screens, and add summary queries that owning modules publish. |
| Mirror backend modules and aggregates in navigation, show every navigation group by default, and split each decision branch into its own sub-route | Navigation follows the code structure, and each route stays small without a mode model. | Readers search for jobs under aggregate names, the sidebar crowds specialist items, and one decision becomes several pages with repeated context. |
| Keep a flat settings list and compute overview totals by paging every collection in the browser | No summary query or mode field is needed, and every value comes from the full list. | Page loads grow with history, totals disagree between loads when pagination stops early, and readers scroll through unrelated facets. |

## Decision

LiteSpec derives each sitemap and jobs table from flows, use cases, and work cadences. Navigation groups, route paths, and screen titles name user jobs, not backend modules or aggregates. A settings area groups facets that change on the same cadence into one bounded sub-navigation of 5 to 7 facets. Claimwick groups `Organization`, `Policies`, `Integrations`, `Members`, and `Data and Export`; approving an expense stays outside Settings. A patron in the library product opens `Borrow` and `Holds`, not routes named for stored `HoldRequests` and `LoanRecords`.

A browser entry point declares `detailLevels` in order with `detailLevelStorage`, and navigation with at most 3 groups and 10 items visible at the default level and at most 1 group added by higher levels, with 4 groups allowed in the schema. A screen reached above the default level stays a full screen record with a direct deep link. Claimwick employees see their daily and periodic work first, while a finance auditor opens the audit group at the finance level by link. Library patrons see borrowing first, while a cataloguer opens specialist tools the same way.

A `WorkPage` resolving one high-complexity decision with mutually exclusive branches declares `modes` with `name`, `label`, and `offers`. Each mode holds at most the `ui.limits.offers` commands, default 4, and renders in an isolated sub-component under 250 lines, so a cohesive workbench does not split into artificial sub-routes. A route file holds at most 350 lines.

The locked page types gain `ReportPage` for period summaries, grouped tables, charts with a table fallback, and exports. `HomePage` covers first-run onboarding with a guided setup banner or checklist when a workspace holds no operational records, and steady-state overview with `header`, `metricsRow`, `workList`, optional `summaryChart`, and optional `overviewCards`. Standard routes hold 3 flat top-level sections at most, and `HomePage` and `ReportPage` hold 5 at most, with 0 nested surfaces on every route. The app shell may offer a global command palette on `Ctrl+K` or `Cmd+K` for navigation, live record search, and primary actions without adding commands to a screen.

An overview or report screen joins bounded summary queries from their owning modules in parallel. Claimwick's HomePage joins spending's monthly-summary query with payouts' pending-count query, and its spending report joins the same owner queries for a chosen period. Neither route pages through every historical expense list in the browser. The rule holds in a single-user app with no organization and in a client-only app with no hosted sign-in: each still has jobs, occasional specialist work, and bounded overviews, so each gains the same structure without a new domain rule.

## Consequences

`litespec model check` reports `screen-command-limit` at level G for a screen or mode above the command limit and `route-line-limit` at level S for a route file above the line limit. The mode model bounds each branch without counting the branches together, and the line count pushes oversized routes back into isolated parts or facets in their own bounded area.

The optional Stage 1.5 visual mockup gate sits between sitemap approval and golden calibration. A team may approve one offline interactive HTML reference covering palette, typography, radii, light and dark modes, and key page type layouts, then promote its CSS variables into `packages/ui/src/tokens.json` before calibrating the five live golden screens. The tokens keep the mockup and the rendered screens on one visual contract.

The rule generalizes the same need across unlike products. The Claimwick expense product, the library product, a single-user app with no organization, and a client-only app with no hosted sign-in all present jobs to a person, hide specialist work, and show an overview. A need that holds for one product alone, such as a particular settings facet or summary figure, stays in that product as a project convention instead of entering the standard.

## Revisit Conditions

Reopen this when jobs no longer predict navigation, when a decision branch cannot stay under the command limit without losing cohesion, or when no owning module can publish a bounded summary for an overview.
