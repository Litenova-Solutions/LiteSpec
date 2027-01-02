# Workspace Daemon (`litespec daemon`)

`litespec daemon` runs a resident background workspace process over a local Unix domain socket (`.litespec/.serve.sock`) so repeated `litespec check` and `litespec hook` invocations answer from a warm, file-watched snapshot in under 150 ms instead of rebuilding the model cold.

## Subcommands

```bash
litespec daemon start [--root <consumer>] [--module <module>]
litespec daemon status [--root <consumer>]
litespec daemon stop [--root <consumer>]
```

## Module-Scoped Mode

In large monorepos, pass `--module <name>` (for example `litespec daemon start --module spending`) to scope backend parsing and file watchers to one active module while keeping full `.litespec/` record graph validation instant.

## Lifecycle

- `start` spawns the background listener, builds the initial snapshot once, watches `.litespec/`, backend modules, hosts, tests, and configured frontends, and ignores churn under `bin/`, `obj/`, `node_modules/`, `.svelte-kit/`, `.vite/`, and `.git/`.
- `status` prints whether the daemon is running, its socket path, generation counter, and active module scope.
- `stop` shuts down the listener cleanly and removes the socket file.
