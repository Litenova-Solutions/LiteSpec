# Keep the UI Source Lock

The `@litespec/ui-svelte` package vendors its shadcn-svelte registry output in one place. The source lock at `apps/ui-svelte/ui-source-lock.yaml` records what was taken and from where, so each update merges cleanly against upstream instead of drifting from it.

## Context

A maintainer updates the vendored registry output when upstream moves. Without a record of what was taken and from where, an update cannot tell a local change from an upstream one, and the package drifts from upstream one edit at a time. No consumer holds registry output: a consumer package keeps its design tokens file and `DESIGN.md`, and its routes compose page types and primitives from the shared package.

## Options

LiteSpec compared 3 options for keeping the lock. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Keep the lock beside the vendored output, written by the maintainer on each update | Each update names what changed against the recorded source, so upstream merges stay small and reviewable. | The maintainer writes one more file on each update. |
| Keep the lock, checked by a consumer command | No command changes in the shared package. | No consumer holds the source, so the check reads a file that never exists there, and every run passes on nothing. |
| Remove the lock | No file to keep in step with the source. | A changed primitive passes unreported, so forked output reads as unchanged. |

## Decision

The shared package keeps the lock at `apps/ui-svelte/ui-source-lock.yaml`. A LiteSpec maintainer writes it when updating the vendored source and reads it on the next update. No consumer keeps a lock, and no consumer check reads one.

## Consequences

The lock records the generator, the registry, and the digest of each vendored component from its paths. A changed digest shows in the pull request diff, and the maintainer reviews it against the recorded source. `litespec model check` reads no lock: it checks the design contract, the token stylesheet, and each frontend boundary.

## Revisit Conditions

This decision reopens when the vendored source moves out of the shared package, or when the registry output stops being vendored and becomes a direct dependency instead. Then the record of what was taken has no source to describe.
