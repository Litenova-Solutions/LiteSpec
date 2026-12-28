# Contributing

Read [AGENTS.md](AGENTS.md) before changing this repository. It maps the codebase, states the factory rules, and lists the exact build and verification commands.

## Making a Change

Write prose according to [WRITING.md](WRITING.md): plain keyboard ASCII, short present-tense sentences, Title Case headings, and concrete verifiable statements.

Send every change through a branch and pull request against `main`. Keep each change cohesive so code, analyzers, tests, schemas, and documentation stay in sync.

Report defects or propose improvements using the issue forms in [.github/ISSUE_TEMPLATE/](.github/ISSUE_TEMPLATE/).

## UI Registry Changes

Follow the UI Registry review checklist in [Validate Repository](docs/maintain/validate.md#ui-registry-review-checklist) whenever you add or edit a **UI Registry item** in `registry/blocks/`. Update `registry/registry.json` provenance metadata, cover variants and edge states in `apps/registry/` demos and Playwright accessibility suites across desktop and phone viewports in light and dark themes, and keep starter copies synchronized.

## Verification

Run the commands in the [Authoring and Verification Workflow section of AGENTS.md](AGENTS.md#authoring-and-verification-workflow) before opening a pull request, including `litespec-maintain rules --check`, `litespec-maintain validate`, and all four `LiteSpec.*.Verification` suites.
