# UI Audit

## Name

`litespec ui audit` runs the runtime health sweep over each route of a running application in a browser and reports the defects the rendered pages show.

## Synopsis

```bash
litespec ui audit --base-url <url> [--root <folder>] [--routes <file>] [--widths <list>] [--schemes <list>] [--states <list>] [--storage-state <file>] [--out <dir>] [--fail-on blocking|none] [--browser <path>]
```

## Description

The model check reads records and code, but some defects only show in the running page: an uncaught exception, a failed request, an accessibility violation, two headings where one belongs, or a dialog that keeps focus after it closes. The audit visits each route at each width in each scheme, runs one health script after the page loads and settles, and writes a screenshot per page with a JSON report of the findings. Run it against a running build of the application before reporting a screen done.

The audit checks three groups with no pixel comparison. The browser channel reports uncaught page exceptions, console errors, and failed same-origin requests. The `axe-core` ruleset reports critical and serious violations. Six structural invariants hold on every route state: exactly one visible `h1`, zero horizontal overflow, zero card-in-card nesting, zero leaked raw text, a document language matching the expected locale, and `Escape` closing open dialogs and sheets with scroll unlock and focus restore.

Without `--routes`, the routes come from the screen records: the `route` of every screen, skipping routes with parameters (a path holding `{`, `}`, `[`, `]`, `:`, or `*`, which the audit cannot fill). With `--routes`, the routes come from the named file instead, a YAML or JSON list of entries with a `path` and an optional `name`:

```yaml
- path: /expenses
  name: Expense list
- path: /expenses/new
```

Each route loads at each width with each scheme emulated, so the defaults visit every route four times. Widths default to 390 and 1440 pixels (phone and laptop) at a viewport height of 900 pixels; schemes default to light and dark through color-scheme emulation. `--states` repeats the sweep once per application state: `anonymous`, `authenticated`, and `no-workspace`. `--storage-state` takes a Playwright storage state file, so signed-in pages audit in their signed-in state.

Each finding carries a code, the subject (the screen id, or the routes file name), and one present-tense fact. One finding per code, route, scheme, selector, and message prints, with the widths that showed it merged into one entry:

```text
/expenses [light 390,1440] [card-nesting-invalid] A card surface sits inside another card surface. (section > div:nth-of-type(2))
```

The audit codes are:

| Code | Meaning | Fix |
|:---|:---|:---|
| `page-exception-unhandled` | The page throws an exception it never catches while it loads. | Fix the code that throws, or catch the failure and show its problem state. |
| `page-console-error` | The page writes a console error while it loads and settles. | Fix the call the error names, or catch the failure and show its problem state. |
| `page-request-failed` | A fetch or XHR request the page makes to its own origin answers 5xx or fails at the network level while the page loads and settles. | Fix the endpoint the finding names, or catch the failure and show its problem state. |
| `page-accessibility-failed` | The `axe-core` ruleset reports a critical or serious violation on the rendered page. | Fix the violation the finding names, following the `axe-core` rule documentation. |
| `heading-missing` | A settled route state shows no visible `h1`. | Give each route state one visible `h1`. |
| `heading-duplicate` | A settled route state shows more than one visible `h1`. | Keep one visible `h1` per route state. |
| `horizontal-overflow` | The page scrolls horizontally at the audited width. | Keep the page content inside the viewport width. |
| `card-nesting-invalid` | A card surface sits inside another card surface. | Remove the inner surface, and separate regions with spacing or a divider. |
| `raw-text-leak` | The visible text holds a raw i18n key, a raw UUID, `undefined`, `NaN`, or `[object Object]`. | Show the name the reader knows; never show the code. |
| `default-locale-mismatch` | The document language differs from the expected locale. | Set the document language from the active locale. |
| `overlay-escape-failed` | `Escape` leaves an open dialog or sheet open. | Close the dialog or sheet on `Escape`. |
| `overlay-scroll-locked` | The body scroll stays locked after the dialog or sheet closes. | Unlock the body scroll when the dialog or sheet closes. |
| `overlay-focus-lost` | Focus does not return to the invoking control after the dialog or sheet closes. | Restore focus to the invoking control on close. |
| `focus-visible-missing` | A keyboard-focusable element shows no visible focus indicator while focused. | Show a visible focus indicator on every focusable element while it is focused. |

`audit.json` in the output folder holds the base URL, the routes, the widths, the schemes, every finding, and the screenshot file names. Screenshots follow the capture pattern `{route}--{scheme}--{width}.png`, with the route slugged and the root route named `home`, so `expenses-new--light--390.png` shows `/expenses/new` at phone width in the light scheme.

The audit also writes the route-suite check result beside the report: `route-suite.json` under the project's `paths.checkResults` folder (`.litespec/proof/checks/` by default), holding `check`, `passed`, and `value` as `schemas/check-result.schema.yaml` states it.

`passed` is true when the audit reports no findings across every route it visited; `--fail-on none` keeps the exit code zero but still records `passed` false when findings exist. The model check reads the file like any other check result, so a passing audit run measures every requirement naming `route-suite`.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <folder>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--base-url <url>` | none, required | The running application to visit, such as `http://localhost:4173`. |
| `--routes <file>` | the screen records | A YAML or JSON file listing the routes: entries with a `path` and an optional `name`. |
| `--widths <list>` | `390,1440` | Comma list of viewport widths in pixels. |
| `--schemes <list>` | `light,dark` | Comma list of `light` and `dark`, run through color-scheme emulation. |
| `--states <list>` | none | Comma list of `anonymous`, `authenticated`, and `no-workspace`; runs one pass per state. |
| `--storage-state <file>` | none | A Playwright storage state file for signed-in pages. |
| `--out <dir>` | `ui-audit` in the working directory | The folder receiving the screenshots and `audit.json`. |
| `--fail-on <mode>` | `blocking` | One of `blocking` or `none`: exit 1 on any finding, or always pass. |
| `--browser <path>` | the installed browser | The browser executable to audit with. Without it, the audit uses the installed Chrome, then Edge, then Chromium. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The audit ran with no finding, `--fail-on none` was passed, or no routes were found. |
| `1` | A finding was reported with `--fail-on blocking`, no browser was available, or a page could not be audited. |
| `2` | The arguments are wrong, a named file is missing or invalid, or the root or the project file is missing or invalid. |

## Examples

Audit every screen route of the running application:

```bash
litespec ui audit --root ../consumer --base-url http://localhost:4173
```

Audit one route file at laptop width only, keeping the report beside the build:

```bash
litespec ui audit --root ../consumer --base-url http://localhost:4173 --routes routes.yaml --widths 1440 --out ../consumer/ui-audit
```

Audit signed-in pages with a stored session, without failing the run:

```bash
litespec ui audit --root ../consumer --base-url http://localhost:4173 --storage-state storage.json --fail-on none
```

## Underneath

The command finds the browser as Chrome, then Edge, then Chromium, or takes the `--browser` executable, reporting when none is available. Install Google Chrome, Microsoft Edge, or Chromium, or pass `--browser <path>`. On Windows the search covers Program Files and LocalAppData, on macOS /Applications, and on Linux the PATH.

Each page loads in a fresh target with its viewport and emulated scheme until the load event plus a quiet network, the embedded health script reads the exceptions, requests, accessibility tree, and structure back as findings, and a full-page screenshot lands in the output folder. The report merges identical findings across widths and writes `audit.json` beside the screenshots. The command then writes `route-suite.json` into `paths.checkResults` with the run outcome. Nothing beneath this command is separately runnable.
