# Contributing

Read [AGENTS.md](AGENTS.md) before changing this repository. It maps the codebase, states the factory rules, and lists the exact build and verification commands.

## Making a Change

Write prose according to [WRITING.md](WRITING.md): plain keyboard ASCII, short present-tense sentences, Title Case headings, and concrete verifiable statements.

Send every change through a branch and pull request against `main`. Keep each change cohesive so code, analyzers, tests, schemas, and documentation stay in sync.

Report defects or propose improvements using the issue forms in [.github/ISSUE_TEMPLATE/](.github/ISSUE_TEMPLATE/).

## Verification

Run the commands in the [Authoring and Verification Workflow section of AGENTS.md](AGENTS.md#authoring-and-verification-workflow) before opening a pull request, including `litespec-maintain rules --check`, `litespec-maintain validate`, and all four `LiteSpec.*.Verification` suites.
