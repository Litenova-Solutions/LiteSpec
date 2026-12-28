# Initialize a Consumer (`litespec init`)

`litespec init` creates `.litespec/project.yaml` from a shipped preset and optionally copies the Claimwick-patterned starter workspace into the repository root.

## Usage

```bash
litespec init --preset <dotnet-svelte|records> --size <small|large> [--install tool|standalone] [--root <path>] [--name <project>] [--bootstrap]
```

## Options

| Option | Meaning |
|:---|:---|
| `--preset <name>` | Required. `dotnet-svelte` configures a .NET 11 (PostgreSQL 18 + LitePersist) and Svelte 5 workspace; `records` configures a records-only repository. |
| `--size <small\|large>` | Required. Selects the repository scale (`small` or `large`). |
| `--bootstrap` | Copies the runnable `dotnet-svelte` starter solution and Svelte frontend into `--root`, fills project placeholders, and runs `litespec sync`. |
| `--name <project>` | Sets the project display name, C# root namespace, and npm scope. Defaults to the target directory name. |
| `--install <tool\|standalone>` | When `tool`, writes `.config/dotnet-tools.json` pinned to the carried LiteSpec release. |
| `--root <path>` | Target directory. Defaults to the current working directory. |

## Behavior and Exit Codes

`init` never overwrites an existing `.litespec/project.yaml`. Every `dotnet-svelte` project is configured with `provider: postgresql` and `orm: litepersist`.

- `0`: Initialized cleanly.
- `1`: Target already holds a project file or a file write failed.
- `2`: Invalid arguments or missing carried release.
