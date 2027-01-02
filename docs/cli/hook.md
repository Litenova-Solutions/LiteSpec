# Agent Harness Hooks (`litespec hook`)

`litespec hook` implements lightweight callbacks for coding-agent harnesses (such as Claude Code `PostToolUse` and `Stop` hooks). Both subcommands query a running `litespec daemon` or `litespec serve` socket first (2-second connect timeout) and fall back to a cold model build when no listener answers.

## Usage

```bash
litespec hook post-edit [--root <consumer>]
litespec hook pre-stop [--root <consumer>]
```

## Subcommands

- **`post-edit`:** Reads hook JSON from standard input (`tool_input.file_path`), prints the owning architecture guide, design skill, matching project conventions, live waivers, and any open findings on the edited file, capped at 40 lines.
- **`pre-stop`:** Runs `litespec check` scoped to files changed since `HEAD` and exits with code 2 if any blocking finding remains or if git cannot determine the changed file list (fail-closed).

## Automatic Registration

`litespec sync` writes the `PostToolUse` (`Edit|Write`) and `Stop` entries into `.claude/settings.json` automatically without overwriting unrelated settings.
