// The HTML filmstrip command of the __PROJECT__ web app: renders every key
// or changed route, signed in as Ava through the development sign-in against
// the Cast-seeded stack, in light and dark across the desktop, tablet and
// mobile frame widths, and writes one self-contained HTML page the reviewer
// opens to compare the frames. Screenshots are embedded in the page, so the
// file stands alone with no sibling assets. The page is a review packet for
// a person or an isolated multimodal critic, not a pixel-diff baseline.
// Usage: node tests/routes/filmstrip.mjs [route ...] [options]
//   --base-url=<address>  The running web app address. Default:
//                         PLAYWRIGHT_TEST_BASE_URL, else http://localhost:5173.
//   --out=<path>          The HTML file to write. Default:
//                         .agents/ui-preview/index.html under the project root.
//   --states=<a,b>        Screen states to render as ?litespec-state=<state>.
//                         Default: each route as served, with no state added.
//   --today=<YYYY-MM-DD>  The frozen date rendered as today. Default: the
//                         today: value in .litespec/cast.yaml; when the cast
//                         states none, the current date is used and the page
//                         says so.
//   --help                Print this usage and exit.
// Routes are paths such as /check-ins; with none given, the routes of
// route-health.spec.ts render. Unknown options and option values that are
// missing or malformed are refused with the usage on stderr and exit 2. A
// route that cannot be rendered is named in the page and on stderr, and the
// command exits 1 after writing the page.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const USAGE = `Usage: node tests/routes/filmstrip.mjs [route ...] [options]
Options:
  --base-url=<address>   The running web app address (default: PLAYWRIGHT_TEST_BASE_URL or http://localhost:5173)
  --out=<path>           The HTML file to write (default: .agents/ui-preview/index.html)
  --states=<a,b>         Screen states to add as ?litespec-state=<state> (default: none)
  --today=<YYYY-MM-DD>   The frozen date rendered as today (default: today: in .litespec/cast.yaml)
  --help                 Print this usage and exit`;

// The frame widths of the filmstrip, narrowest first: the 320px reflow check,
// the 390x844 mobile frame, the 768px tablet frame, and the desktop frames
// at 1280x900 and 1440x900. Each frame renders in light and dark.
const FRAMES = [
  { kind: "mobile", width: 320, height: 640 },
  { kind: "mobile", width: 390, height: 844 },
  { kind: "tablet", width: 768, height: 1024 },
  { kind: "desktop", width: 1280, height: 900 },
  { kind: "desktop", width: 1440, height: 900 },
];

const THEMES = ["light", "dark"];

// The routes route-health.spec.ts visits, rendered when none are named.
const DEFAULT_ROUTES = ["/", "/check-ins", "/check-ins/01900000-0000-7000-8000-000000000099"];

const DATE_PATTERN = /^\d{4}-\d{2}-\d{2}$/;

// True only for a YYYY-MM-DD value that names a real calendar date, so
// 2026-02-30 and 2026-13-01 are refused instead of rolling over.
function isRealCalendarDate(value) {
  if (!DATE_PATTERN.test(value)) return false;
  const [year, month, day] = value.split("-").map(Number);
  const date = new Date(0);
  date.setUTCFullYear(year, month - 1, day);
  date.setUTCHours(0, 0, 0, 0);
  return (
    date.getUTCFullYear() === year &&
    date.getUTCMonth() === month - 1 &&
    date.getUTCDate() === day
  );
}

// The command line choices, or a usage refusal naming the offending argument.
function parseArgs(argv) {
  const options = { routes: [], states: [], baseUrl: null, out: null, today: null, help: false };
  for (let index = 0; index < argv.length; index += 1) {
    const argument = argv[index];
    if (argument === "--") {
      options.routes.push(...argv.slice(index + 1));
      break;
    }
    if (!argument.startsWith("--")) {
      options.routes.push(argument);
      continue;
    }
    const separator = argument.indexOf("=");
    const name = separator === -1 ? argument : argument.slice(0, separator);
    let value = separator === -1 ? null : argument.slice(separator + 1);
    if (name === "--help") {
      options.help = true;
      continue;
    }
    if (!["--base-url", "--out", "--states", "--today"].includes(name)) {
      return { error: `Unknown option ${name}.` };
    }
    if (value === null || value === "") {
      value = argv[index + 1];
      index += 1;
    }
    if (value === undefined || value === "") {
      return { error: `Option ${name} needs a value.` };
    }
    if (name === "--base-url") options.baseUrl = value;
    if (name === "--out") options.out = value;
    if (name === "--today") {
      if (!isRealCalendarDate(value)) {
        return { error: `Option --today needs a real calendar date as YYYY-MM-DD, not ${value}.` };
      }
      options.today = value;
    }
    if (name === "--states") {
      options.states = value
        .split(",")
        .map((state) => state.trim())
        .filter((state) => state !== "");
    }
  }
  return { options };
}

// The project root: the folder holding .litespec/cast.yaml, found by walking
// up from this script. A starter without one resolves four folders up, from
// apps/web/tests/routes to the project folder.
function findProjectRoot(scriptDirectory) {
  let current = scriptDirectory;
  for (let level = 0; level < 12; level += 1) {
    if (existsSync(join(current, ".litespec", "cast.yaml"))) return current;
    const parent = dirname(current);
    if (parent === current) break;
    current = parent;
  }
  return resolve(scriptDirectory, "..", "..", "..", "..");
}

// The frozen today and the time zone the cast states, read without a YAML
// dependency: the two plain scalar lines at the top level of cast.yaml.
function readCastSettings(projectRoot) {
  const castPath = join(projectRoot, ".litespec", "cast.yaml");
  if (!existsSync(castPath)) return { today: null, invalidToday: null, timeZone: null };
  const text = readFileSync(castPath, "utf8");
  const statedToday = /^today:\s*"?([^"\s#]+)"?\s*(?:#.*)?$/m.exec(text)?.[1] ?? null;
  const timeZone = /^timeZone:\s*"?([A-Za-z_]+\/[A-Za-z_]+)"?\s*$/m.exec(text)?.[1] ?? null;
  if (statedToday !== null && !isRealCalendarDate(statedToday)) {
    return { today: null, invalidToday: statedToday, timeZone };
  }
  return { today: statedToday, invalidToday: null, timeZone };
}

function escapeHtml(text) {
  return text
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
}

function routeLabel(route, state) {
  return state === "" ? route : `${route} (state ${state})`;
}

function frameLabel(frame) {
  return `${frame.kind} ${frame.width}x${frame.height}`;
}

// The address of one rendered route and state on the running web app.
function routeUrl(baseUrl, route, state) {
  const url = new URL(route, baseUrl);
  if (state !== "") url.searchParams.set("litespec-state", state);
  return url.toString();
}

// The static HTML filmstrip: one section per route and state, one group per
// color scheme, and one figure per frame with its screenshot embedded as a
// data URI, so the single file is the whole review packet.
function buildFilmstripHtml({ routes, states, baseUrl, today, todaySource, timeZone, captures, failures }) {
  const sections = [];
  for (const route of routes) {
    for (const state of states) {
      const figures = [];
      for (const theme of THEMES) {
        for (const frame of FRAMES) {
          const capture = captures.get(`${route}\n${state}\n${theme}\n${frame.width}x${frame.height}`);
          if (capture === undefined) continue;
          const label = `${routeLabel(route, state)} in ${theme} at ${frameLabel(frame)}`;
          figures.push(
            `        <figure data-route="${escapeHtml(route)}" data-state="${escapeHtml(state)}" data-theme="${escapeHtml(theme)}" data-frame="${escapeHtml(frameLabel(frame))}">\n` +
              `          <img src="data:image/png;base64,${capture}" alt="${escapeHtml(label)}" width="${frame.width}" height="${frame.height}" />\n` +
              `          <figcaption>${escapeHtml(label)}</figcaption>\n` +
              `        </figure>`,
          );
        }
      }
      sections.push(
        `    <section>\n      <h2>${escapeHtml(routeLabel(route, state))}</h2>\n      <div class="frames">\n${figures.join("\n")}\n      </div>\n    </section>`,
      );
    }
  }
  const failureList =
    failures.length === 0
      ? ""
      : `\n    <section>\n      <h2>Capture failures</h2>\n      <ul>\n${failures.map((failure) => `        <li>${escapeHtml(failure)}</li>`).join("\n")}\n      </ul>\n    </section>`;
  return `<!doctype html>
<html lang="en">
  <head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Route filmstrip</title>
    <style>
      :root { color-scheme: light dark; font-family: system-ui, sans-serif; }
      body { margin: 2rem; }
      .frames { display: flex; flex-wrap: wrap; gap: 1rem; align-items: start; }
      figure { margin: 0; }
      figure img { max-width: 100%; height: auto; border: 1px solid GrayText; background: Canvas; }
      figcaption { max-width: 24rem; margin-top: 0.25rem; font-size: 0.875rem; }
      dt { font-weight: 600; }
      dd { margin: 0 0 0.25rem; }
    </style>
  </head>
  <body>
    <header>
      <h1>Route filmstrip</h1>
      <p>Every frame renders the same seeded data and frozen date. Review visual alignment, layout consistency, and zero jumping across sibling routes. This page is not a pixel-diff baseline.</p>
      <dl>
        <dt>Base address</dt>
        <dd>${escapeHtml(baseUrl)}</dd>
        <dt>Rendered today</dt>
        <dd>${escapeHtml(today)} (${escapeHtml(todaySource)})</dd>
        <dt>Time zone</dt>
        <dd>${escapeHtml(timeZone ?? "browser default")}</dd>
        <dt>Frames</dt>
        <dd>${escapeHtml(FRAMES.map(frameLabel).join(", "))} in light and dark</dd>
      </dl>
    </header>
${sections.join("\n")}${failureList}
  </body>
</html>
`;
}

// Playwright from the web app dependencies, or a refusal naming the install.
async function loadChromium() {
  for (const moduleName of ["@playwright/test", "playwright"]) {
    try {
      const loaded = await import(moduleName);
      if (loaded.chromium) return loaded.chromium;
    } catch {
      // Try the next module name; the refusal below names the remedy.
    }
  }
  console.error(
    "Playwright is not installed for this script. Run pnpm install in apps/web, then run this command again.",
  );
  process.exit(1);
}

// The offset of a time zone at an instant, as wall-clock minus UTC in
// milliseconds, read from the zone formatted parts of that instant.
function timeZoneOffsetMs(instant, timeZone) {
  const parts = new Intl.DateTimeFormat("en-US", {
    timeZone,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hourCycle: "h23",
  }).formatToParts(instant);
  const values = {};
  for (const part of parts) values[part.type] = Number(part.value);
  const wallAsUtc = Date.UTC(
    values.year,
    values.month - 1,
    values.day,
    values.hour % 24,
    values.minute,
    values.second,
  );
  return wallAsUtc - Math.floor(instant.getTime() / 1000) * 1000;
}

// Midday on the rendered today inside the target time zone, as a Date. Local
// midday keeps the frozen instant on that calendar day in every zone: noon
// UTC falls on the next day in UTC+12 to UTC+14 zones, and local midnight
// can fall in a daylight-saving gap. The offset is read twice so an instant
// beside a zone change still lands at local midday.
function zonedMidday(today, timeZone) {
  const [year, month, day] = today.split("-").map(Number);
  const middayAsUtc = Date.UTC(year, month - 1, day, 12, 0, 0);
  const firstGuess = new Date(middayAsUtc - timeZoneOffsetMs(new Date(middayAsUtc), timeZone));
  return new Date(middayAsUtc - timeZoneOffsetMs(firstGuess, timeZone));
}

// Freezes the page clock at local midday on the rendered today in the target
// time zone, so a date the page draws reads as that calendar day in every
// frame. Without a cast time zone the runtime zone stands in for the browser
// default zone the context runs in.
async function freezeToday(page, today, timeZone) {
  if (!page.clock) return;
  const zone = timeZone ?? Intl.DateTimeFormat().resolvedOptions().timeZone;
  const at = zonedMidday(today, zone);
  if (typeof page.clock.pauseAt === "function") {
    await page.clock.pauseAt(at);
  } else if (typeof page.clock.install === "function") {
    await page.clock.install({ time: at });
  }
}

// Renders one route, state, color scheme and frame to a PNG buffer. The
// caller signs the context in as Ava once; the page reuses that session.
async function captureFrame(page, baseUrl, route, state, frame, today, timeZone) {
  await page.setViewportSize({ width: frame.width, height: frame.height });
  await freezeToday(page, today, timeZone);
  await page.goto(routeUrl(baseUrl, route, state), { waitUntil: "load", timeout: 30_000 });
  await page.waitForLoadState("networkidle", { timeout: 10_000 }).catch(() => undefined);
  await page
    .locator("h1")
    .first()
    .waitFor({ state: "visible", timeout: 10_000 })
    .catch(() => undefined);
  return page.screenshot({ fullPage: true });
}

async function main() {
  const parsed = parseArgs(process.argv.slice(2));
  if (parsed.error) {
    console.error(`${parsed.error}\n\n${USAGE}`);
    process.exit(2);
  }
  const { options } = parsed;
  if (options.help) {
    console.log(USAGE);
    return;
  }

  const scriptDirectory = dirname(fileURLToPath(import.meta.url));
  const projectRoot = findProjectRoot(scriptDirectory);
  const cast = readCastSettings(projectRoot);

  if (options.today === null && cast.invalidToday !== null) {
    console.error(
      `The today: value in ${join(projectRoot, ".litespec", "cast.yaml")} is not a real calendar date: ${cast.invalidToday}.\n\n${USAGE}`,
    );
    process.exit(2);
  }

  let today = options.today ?? cast.today;
  let todaySource = options.today !== null ? "from --today" : "frozen today in .litespec/cast.yaml";
  if (today === null) {
    today = new Date().toISOString().slice(0, 10);
    todaySource = "current date; no frozen today in .litespec/cast.yaml";
    console.error(
      `No frozen today in ${join(projectRoot, ".litespec", "cast.yaml")}; rendering with the current date ${today}.`,
    );
  }

  const baseUrl =
    options.baseUrl ?? process.env.PLAYWRIGHT_TEST_BASE_URL ?? "http://localhost:5173";
  const routes = options.routes.length === 0 ? [...DEFAULT_ROUTES] : options.routes;
  const states = options.states.length === 0 ? [""] : options.states;
  const outPath =
    options.out !== null
      ? resolve(process.cwd(), options.out)
      : join(projectRoot, ".agents", "ui-preview", "index.html");

  const chromium = await loadChromium();
  const browser = await chromium.launch();
  const captures = new Map();
  const failures = [];
  let signInFailed = false;
  try {
    for (const theme of THEMES) {
      if (signInFailed) break;
      const context = await browser.newContext({
        colorScheme: theme,
        locale: "en",
        viewport: { width: FRAMES[0].width, height: FRAMES[0].height },
        ...(cast.timeZone !== null ? { timezoneId: cast.timeZone } : {}),
      });
      try {
        const page = await context.newPage();
        try {
          await page.goto(new URL("/auth/development/ava", baseUrl).toString(), {
            waitUntil: "load",
            timeout: 30_000,
          });
        } catch (error) {
          signInFailed = true;
          const failure = `sign-in as Ava at ${baseUrl}: ${error instanceof Error ? error.message : String(error)}`;
          failures.push(failure);
          console.error(failure);
          continue;
        }
        for (const route of routes) {
          for (const state of states) {
            for (const frame of FRAMES) {
              const label = `${routeLabel(route, state)} in ${theme} at ${frameLabel(frame)}`;
              try {
                const png = await captureFrame(page, baseUrl, route, state, frame, today, cast.timeZone);
                captures.set(
                  `${route}\n${state}\n${theme}\n${frame.width}x${frame.height}`,
                  png.toString("base64"),
                );
              } catch (error) {
                const failure = `${label}: ${error instanceof Error ? error.message : String(error)}`;
                failures.push(failure);
                console.error(failure);
              }
            }
          }
        }
      } finally {
        await context.close();
      }
    }
  } finally {
    await browser.close();
  }

  const html = buildFilmstripHtml({
    routes,
    states,
    baseUrl,
    today,
    todaySource,
    timeZone: cast.timeZone,
    captures,
    failures,
  });
  mkdirSync(dirname(outPath), { recursive: true });
  writeFileSync(outPath, html);
  console.log(`Wrote ${outPath} (${captures.size} frames, ${failures.length} failures).`);
  if (failures.length > 0) process.exit(1);
}

const invokedDirectly =
  process.argv[1] !== undefined &&
  import.meta.url === pathToFileURL(resolve(process.argv[1])).href;
if (invokedDirectly) {
  await main();
}
