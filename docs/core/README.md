# Overview

The Core pages state what every LiteSpec project shares: the principles, the record layers, the records holding Intent and Behavior, and the rules for agents, writing, and releases. Read them in the order below when starting a project, then load the pages each task touches alone.

## Reading Order

- [System](system.md): what LiteSpec coordinates and the parts it joins together.
- [Scope](scope.md): the one size, one shape, and stacks each project selects.
- [Stacks](stacks.md): what selecting a stack applies, and what each stack folder holds.
- [Provision Scopes](scopes.md): the stack, layer, artifact, and strength each provision carries, and the scope block each page declares.
- [Principles](principles.md): the founding rules settling choices no narrower page covers.
- [Model](model.md): the record types, their links, and what the builder computes.
- [Waivers](waivers.md): the one record setting a provision, a page, or a finding code aside, with its kind, its reason and, for a gap, its expiry and closing records.
- [Layers](layers.md): the four record layers and the translation rules between them.
- [Intent](intent.md): where and in what form a project states its business intent.
- [Behavior](behavior.md): the overview of the five Behavior pages and the mapping from records to design.
- [Domain Model](domain-model.md): the modules, glossary, aggregates, rules, and domain events inside the bounded context.
- [Use Cases](use-cases.md): the commands, queries, results, scenarios, and settings.
- [Automation](automation.md): the reactions and jobs running without a request.
- [Edges and Screens](edges.md): the integration events, notifications, entry points, screens, and external systems.
- [Backend Architecture](backend-architecture.md): the module layout, the direction references point, and the modules, aggregates, and use cases inside each layer.
- [Backend Domain](backend-domain.md): aggregates, lifecycles, closed value sets, and repositories, and what Domain leaves out.
- [Backend Application](backend-application.md): use-case coordination, pipeline stages, ports, reactions, and jobs.
- [Backend Persistence](backend-persistence.md): repositories, the read session, the one commit per command, and the obligations on stored data.
- [HTTP API](backend-api.md): endpoints, routes, errors, collection paging, and the generated OpenAPI contract.
- [Rulebooks](rulebooks.md): the rulebooks, their models, and the rule tables each area reads through.
- [Backend Testing](testing.md): the test suites each project size keeps and what each suite runs with.
- [Privacy and Retention](privacy.md): the data classes with their erasure positions and retention.
- [Access](access.md): the actors, roles, permissions, entry points, and external systems governing who does what and how callers reach the product.
- [Audit Trail](audit.md): tamper-resistant evidence of who attempted what in data another party owns.
- [Multitenancy](tenancy.md): tenant isolation across authorization, storage, jobs, and recovery for one shared deployment.
- [Concurrency and Idempotency](concurrency.md): conflicting writes, caller versions, client keys, and fingerprints.
- [External Integrations](integrations.md): provider isolation, failure mapping, and boundary tests for use cases calling outside systems.
- [Durable Delivery](outbox.md): one-transaction commits with dispatched messages where delivery survives process failure.
- [Scheduled Jobs and Reports](jobs.md): recurring, delayed, and heavy work, and the reports too heavy for a request.
- [Data Lifecycle](lifecycle.md): retention, deletion, archival, and restore behavior for records with a lifetime duty.
- [Localization](locale.md): locales, catalogs, and formatting for a product shipping in more than one locale.
- [User Interface Information Architecture](ui-ia.md): the sitemap, the route decomposition table, the screen budgets, navigation, and the audience-scoped detail levels.
- [User Interface Screen Archetypes](ui-page-types.md): the closed archetype values a screen names, the behavioral job each value matches, and the `custom` value for an intent no listed archetype describes.
- [User Interface Patterns and Stack Registries](ui-patterns.md): the eight behavioral pattern categories, the multi-option decision guides, and the stack UI Registry opt-out boundary.
- [User Interface Content Rules](ui-content.md): task-critical facts on the page, each fact once, help beside its subject, one locale, one color per series, and consistent copy casing.
- [User Interface Verification](ui-verification.md): the three-tier verification pyramid, the instant static gates, the Playwright browser sweep, and the cast-seeded filmstrip review.
- [Agent](agent.md): how agents select context, resolve standards, and report completion.
- [Authoring](authoring.md): page styles, provision contracts, identifiers, and prose style; what `litespec-maintain validate` checks.
- [Record Language](language.md): the grammar for every field name, value, record name, finding code, and tool name a project writes or reads.
- [Writing](writing.md): the prose standard for every record value, title, explanation file, documentation page, comment, changelog, and decision record a project writes.
- [Maintaining](maintaining.md): the maintainer manual for provision lifecycle, renames, citations, and releases.
- [Designing](designing.md): the design rules for LiteSpec itself: one thing per record, a folder for a record with its own reasoning, a reader for every shape, and a shape changed everywhere at once.
- [Evolution](evolution.md): safe changes to aggregate JSON, web routes, permissions, and growing modules after launch.
- [Release](release.md): what a release ships and what its evidence shows.
