# Contributing

Read `AGENTS.md` before changing this repository. It is the guide for changing the standard, the schemas, the templates, the command line, the analyzers, or the site.

## Making a Change

Write by the [LiteSpec writing and tone guidelines](WRITING.md): plain words, short sentences, the answer first, and each claim stated at the strength the reader can check.

Send every change through a branch and a pull request against `main`. Keep the branch focused: one change, with its records, code, tests, and pages together.

Prepare a release on its own branch named `release/<version>`. CI checks that branch from its first push, and the branch merges to `main` when the release ships.

The pull request that changes a record is its review: a reviewer reads the diff, not a separate document.

Report a defect or propose a change through the issue forms in [.github/ISSUE_TEMPLATE/](.github/ISSUE_TEMPLATE/). State what the product does now, what it must do instead, and which record or provision decides.

## UI Registry Changes

Follow the [UI Registry review guide](docs/maintain/ui-registry-review.md) and `litespec/packs/svelte/ui-package#verify-every-ui-registry-item-and-its-configurable-options` whenever you add or change a UI Registry item in `registry/blocks/`. Use the canonical terms **UI Registry** and **UI Registry item**, expose flexible consumer adjustments without untested props, cover every configurable variant, density, slot, and edge state in the UI Registry Preview demos, unit tests, and Playwright stress and accessibility suite across narrow and desktop viewports in light and dark themes, sync any mirrored starter copies, and visually inspect the rendered screenshots before opening a pull request.

## Verification

Run the checks in the Authoring and Verification Workflow section of [AGENTS.md](AGENTS.md#authoring-and-verification-workflow) before you submit a pull request. Name each check you skipped and why in the pull request, the same way the completion report names them.
