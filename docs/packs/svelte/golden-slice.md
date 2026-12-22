# Svelte Golden Slice

**Stack:** svelte

**Concern:** frontend-ui

A new Svelte frontend starts from small working blueprints that cover every screen shape with real data and proof. This page is for teams who clone the matching blueprint for each new job instead of inventing a second structure. A route outside the shared UI Registry items splits the product before it grows.

## Concepts

### What the Blueprint Set Contains

Six blueprints cover every recurring screen shape with real routes, real data, and browser proof, and every later route clones its matching blueprint. The table below names each blueprint with the shapes it calibrates.

| Blueprint | Shapes it calibrates |
|:---|:---|
| Home and Landing | home, landing |
| List Detail and Form | list, detail, form |
| Workbench | workbench |
| Tabbed Home and Workbench | home and workbench with tabbed views |
| Report and Chart | report with chart and table fallback |
| Settings Auth and Error | settings, auth, outcome |

The table above names each blueprint with the screen shapes it proves first. Each blueprint ships verified across light and dark themes with desktop and mobile widths, so cloning copies proven structure instead of a sketch.

### How Data Flows Through the Slice

The expense list loader prefetches its entries into the query cache before the page draws, and the page reads back the key the loader filled. The expense record loader prefetches one entry by identifier, and its tabs share that cached entry instead of fetching again.

A submit on the record invalidates the list key, so the list shows the new state on return. Hovering a list row preloads the record cache, so the target draws from data it holds. The expense list prefetches its entries in its loader and reads them back over the same key in its page.

### How the Slice Is Proved

Static gates run first with strict types, model checks, contract drift checks, dead export reports, and the twenty-two lint rules, so broken identifiers and boundaries fail before a browser opens. A structural sweep then loads key routes with seeded data and a frozen clock, checking for page errors, failed requests, serious accessibility violations, the seven DOM invariants covering headings, overflow, nested cards, leaked raw text, locale, overlay dismissal, and unintended inner vertical scrollbar, and the eleven route-health codes.

A filmstrip renders changed routes for rapid human review while flow journeys drive complete tasks such as submitting an expense and updating settings, so people judge the look and the suite proves the work.

## Standards

None.

## Conventions

None.
