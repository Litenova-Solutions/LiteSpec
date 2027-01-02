# LiteSpec Completion Report

Every LiteSpec task closes with a report answering three questions: what changed, what proves it, and what stays open.

## Commands and Results

Name each exact command run with its result and state what the evidence covers. A check that passed on files the change never touched proves nothing about the change. List the warm-service tools called (`litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, `litespec_explain_rule`) with each target, plus any `sync --scaffold`, `sync`, `check --review`, or `verify` runs and what each wrote.

## Skipped Checks

Name every check skipped and its reason. A skipped check without a reason reads as a check never considered.

## Checked Rules and Guides

Name the architecture guides, executable rule diagnostics (`LSxxxx` or CLI finding codes), and waivers returned by `litespec record rules`, `litespec explain`, `dotnet build`, or `hook post-edit`, and state how each was satisfied. Cite the file and line following each rule, or cite the live waiver setting it aside together with its kind and closing records in `closedBy`.

## Verification

Name the `dotnet build`, `litespec check`, `litespec verify`, or `litespec_verify_slice` run that proves the change, the `litespec hook pre-stop` result, and anything still failing. A UI change also reports its Playwright viewport and theme results; a documentation change reports its `litespec check --review` output.

## Open Needs

Name what the task leaves open: specification gaps, tests believed wrong, and conflicts needing an owner decision. Escalate each item instead of guessing silently.
