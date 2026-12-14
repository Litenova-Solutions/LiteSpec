import playwrightPkg from "@playwright/test";
import type { Page, expect as expectType, test as testType } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import { readFileSync } from "node:fs";
import {
  MATRIX_VIEWPORTS,
  NORMAL_MODE,
  PHONE_TARGET_MIN_PX,
  TARGET_MIN_PX,
  accessibilityRows,
  applyPostLoad,
  describeRow,
  gridRows,
  stressModeRows,
  type MatrixDensity,
  type MatrixRow,
  type MatrixViewport,
  type StressMode,
} from "./stress-matrix";

const { test, expect } = playwrightPkg as unknown as {
  test: typeof testType;
  expect: typeof expectType;
};

// The component stress suite of the registry showcase: every preview the
// registry manifest names, visited in a browser under the stress matrix (the
// widths, themes, densities and stress modes in stress-matrix.ts). It asserts
// the structural invariants a block must hold in every row (the demo mounts,
// no page errors, no horizontal overflow, no unintended inner vertical
// scrollbar outside a role="region" scroll container, no clipped text under
// text spacing, no non-essential motion under reduced-motion rendering, zero
// critical or serious accessibility violations, every focused control
// uncovered, every target at its minimum size) and the interaction contracts of
// the date picker, the confirm dialog and the combobox. It names no pixel
// geometry beyond the target minimums: layout stays a human review of the
// rendered previews.

interface RegistryManifestShape {
  items: readonly { name: string; title: string }[];
}

const registryManifest = JSON.parse(
  readFileSync(new URL("../../../registry/registry.json", import.meta.url), "utf8"),
) as RegistryManifestShape;

const PREVIEW_SLUGS: readonly string[] = registryManifest.items.map((item) => item.name);

const VIEWPORTS = [
  { width: 390, height: 844 },
  { width: 768, height: 1024 },
  { width: 1280, height: 900 },
] as const;

type PreviewTheme = "light" | "dark";

interface PreviewOptions {
  theme: PreviewTheme;
  viewport: { width: number; height: number };
  // Plain callers set stress; matrix rows pass their whole mode instead.
  stress?: boolean;
  mode?: StressMode;
  density?: MatrixDensity;
}

function previewPath(slug: string, theme: PreviewTheme, mode: StressMode): string {
  const params = new URLSearchParams({
    theme,
    stress: mode.stress ? "1" : "0",
    locale: mode.locale,
  });
  return `/preview/${slug}/?${params.toString()}`;
}

async function gotoPreview(page: Page, slug: string, options: PreviewOptions): Promise<void> {
  const mode: StressMode = options.mode ?? { ...NORMAL_MODE, stress: options.stress === true };
  await page.setViewportSize(options.viewport);
  await page.emulateMedia({
    forcedColors: mode.forcedColors ? "active" : "none",
    reducedMotion: mode.reducedMotion ? "reduce" : "no-preference",
  });
  await page.goto(previewPath(slug, options.theme, mode));
  await page.waitForFunction(
    () => !document.body.innerText.includes("Loading preview"),
    null,
    { timeout: 15_000 },
  );
  await applyPostLoad(page, mode, options.density ?? "default");
  await page.waitForFunction(
    () =>
      document.getAnimations().every((animation) => {
        if (animation.playState !== "running") return true;
        const timing = animation.effect?.getComputedTiming();
        return timing?.iterations === Number.POSITIVE_INFINITY;
      }),
    null,
    { timeout: 5_000 },
  );
  const bodyText = await page.evaluate(() => document.body.innerText ?? "");
  expect(bodyText.includes("Internal Error"), `preview-error-page at ${slug}`).toBe(false);
  expect(bodyText.trim().length, `preview-empty at ${slug}`).toBeGreaterThan(0);
}

function matrixOptions(row: MatrixRow): PreviewOptions {
  return { theme: row.theme, viewport: row.viewport, mode: row.mode, density: row.density };
}

async function expectMatrixRowLayout(page: Page, slug: string, row: MatrixRow): Promise<void> {
  const where = describeRow(slug, row);
  await gotoPreview(page, slug, matrixOptions(row));
  const facts = await page.evaluate((checkClipped: boolean) => {
    const offenders: string[] = [];
    const clipped: string[] = [];
    for (const element of document.querySelectorAll<HTMLElement>("*")) {
      if (element === document.documentElement || element === document.body) continue;
      if (element.clientHeight === 0) continue;
      if (element.getAttribute("role") === "region") continue;
      if (element.closest('[role="region"]') !== null) continue;
      const style = getComputedStyle(element);
      const canScrollVertically = style.overflowY === "auto" || style.overflowY === "scroll";
      if (canScrollVertically && element.scrollHeight > element.clientHeight + 1) {
        offenders.push(
          `${element.tagName.toLowerCase()} '${(element.textContent ?? "").trim().slice(0, 40)}'`,
        );
      }
      // Clipped text is text that a fixed height cuts off. Line-clamped,
      // ellipsis-truncated and visually hidden (sr-only) text clips on purpose
      // and is left out; visually hidden text is never shown to a reader.
      const clipsVertically = style.overflowY === "hidden" || style.overflowY === "clip";
      const lineClamped = style.getPropertyValue("-webkit-line-clamp") !== "none";
      const visuallyHidden = element.classList.contains("sr-only");
      if (
        checkClipped &&
        clipsVertically &&
        !lineClamped &&
        !visuallyHidden &&
        (element.textContent ?? "").trim() !== "" &&
        element.scrollHeight > element.clientHeight + 1
      ) {
        clipped.push(
          `${element.tagName.toLowerCase()} '${(element.textContent ?? "").trim().slice(0, 40)}'`,
        );
      }
    }
    return {
      scrollWidth: document.documentElement.scrollWidth,
      innerWidth: window.innerWidth,
      dark: document.documentElement.classList.contains("dark"),
      rtl: document.documentElement.dir === "rtl",
      offenders,
      clipped,
    };
  }, row.mode.textSpacing);
  expect(facts.dark, `theme-not-applied at ${where}`).toBe(row.theme === "dark");
  expect(facts.rtl, `direction-not-applied at ${where}`).toBe(row.mode.direction === "rtl");
  expect(facts.scrollWidth > facts.innerWidth, `horizontal-overflow at ${where}`).toBe(false);
  expect(facts.offenders, `inner-vertical-scrollbar at ${where}`).toEqual([]);
  expect(facts.clipped, `clipped-text at ${where}`).toEqual([]);
}

// Walks each focusable control in turn, scrolls it into view with the browser's
// own focus scrolling (which honors scroll-padding), and asks the browser which
// element sits at its centre. A sticky header, action bar or footer that covers
// the control is a failure (WCAG 2.4.11).
async function expectFocusUncovered(page: Page, slug: string, row: MatrixRow): Promise<void> {
  const where = describeRow(slug, row);
  await gotoPreview(page, slug, matrixOptions(row));
  const covered = await page.evaluate(() => {
    // With a modal open, the page behind it cannot take focus, so only the open dialog is walked.
    const scope = document.querySelector<HTMLElement>('[role="dialog"]') ?? document.body;
    const focusables = [
      ...scope.querySelectorAll<HTMLElement>(
        'a[href], button, input:not([type="hidden"]), select, textarea, [tabindex]:not([tabindex="-1"])',
      ),
    ].filter((element) => !element.hasAttribute("disabled") && element.getClientRects().length > 0);
    const problems: string[] = [];
    for (const element of focusables.slice(0, 40)) {
      element.focus();
      const rect = element.getBoundingClientRect();
      if (rect.width === 0 || rect.height === 0) continue;
      // A control taller than the viewport has no centre that can be seen.
      if (rect.height > window.innerHeight) continue;
      const x = rect.left + rect.width / 2;
      const y = rect.top + rect.height / 2;
      if (x < 0 || y < 0 || x > window.innerWidth || y > window.innerHeight) continue;
      const hit = document.elementFromPoint(x, y);
      if (hit === null || element.contains(hit) || hit.contains(element)) continue;
      problems.push(
        `${element.tagName.toLowerCase()} '${(element.textContent ?? element.getAttribute("aria-label") ?? "").trim().slice(0, 30)}' covered by ${hit.tagName.toLowerCase()}`,
      );
    }
    return problems;
  });
  expect(covered, `focus-obscured at ${where}`).toEqual([]);
}

// Every visible control is at least 24 px in both directions, or its 24 px
// circle meets no other control (WCAG 2.5.8). Inline links in running text are
// exempt. At phone width the 44 px minimum applies.
async function expectTargetSizes(
  page: Page,
  slug: string,
  viewport: MatrixViewport,
): Promise<void> {
  const where = `${slug} at ${viewport.width}px`;
  const minimum =
    viewport.phone === true
      ? PHONE_TARGET_MIN_PX
      : TARGET_MIN_PX;
  await gotoPreview(page, slug, { theme: "light", viewport, stress: false });
  const undersized = await page.evaluate((minPx: number) => {
    const selector =
      'a[href], button, input:not([type="hidden"]), select, textarea, [role="button"], ' +
      '[role="checkbox"], [role="radio"], [role="switch"], [role="tab"], [role="combobox"]';
    const targets = [...document.querySelectorAll<HTMLElement>(selector)].filter((element) => {
      if (element.getClientRects().length === 0) return false;
      if (element.tagName === "A" && element.closest("p, li, td") !== null) return false;
      // A visually hidden control (sr-only, such as the skip link until it takes focus) is not a visible target.
      if (element.classList.contains("sr-only")) return false;
      return element.getBoundingClientRect().width > 0;
    });
    const boxes = targets.map((element) => element.getBoundingClientRect());
    const failures: string[] = [];
    targets.forEach((element, index) => {
      const box = boxes[index];
      if (box === undefined) return;
      if (box.width >= minPx && box.height >= minPx) return;
      // A checkbox, radio or switch counts the hit area of its label (a click on the label toggles it).
      const isToggle =
        ["checkbox", "radio", "switch"].includes(element.getAttribute("role") ?? "") ||
        (element instanceof HTMLInputElement && ["checkbox", "radio"].includes(element.type));
      if (isToggle) {
        const label =
          (element.id !== "" ? document.querySelector<HTMLElement>(`label[for="${CSS.escape(element.id)}"]`) : null) ??
          element.closest("label");
        const labelBox = label?.getBoundingClientRect();
        if (labelBox !== undefined && labelBox.width >= minPx && labelBox.height >= minPx) return;
      }
      const centreX = box.left + box.width / 2;
      const centreY = box.top + box.height / 2;
      const radius = minPx / 2;
      const crowded = boxes.some((other, otherIndex) => {
        if (otherIndex === index) return false;
        const nearestX = Math.max(other.left, Math.min(centreX, other.right));
        const nearestY = Math.max(other.top, Math.min(centreY, other.bottom));
        return Math.hypot(centreX - nearestX, centreY - nearestY) < radius;
      });
      if (!crowded) {
        failures.push(
          `${element.tagName.toLowerCase()} '${(element.textContent ?? element.getAttribute("aria-label") ?? "").trim().slice(0, 30)}' ${Math.round(box.width)}x${Math.round(box.height)}`,
        );
      }
    });
    return failures;
  }, minimum);
  expect(undersized, `target-too-small at ${where} minimum=${minimum}px`).toEqual([]);
}

test.describe("registry manifest", () => {
  test("lists a preview slug for every registry item", () => {
    expect(PREVIEW_SLUGS.length, "preview-slugs-empty").toBeGreaterThan(0);
    expect(new Set(PREVIEW_SLUGS).size, "preview-slugs-duplicated").toBe(PREVIEW_SLUGS.length);
    for (const slug of [
      "litespec-combobox",
      "litespec-confirm-dialog",
      "litespec-date-range-picker",
      "litespec-period-picker",
      "litespec-date-input",
      "litespec-multi-select-combobox",
      "litespec-command-palette",
      "litespec-action-banner-strip",
      "litespec-empty-state",
      "litespec-underline-tabs",
      "litespec-detail-drawer",
      "litespec-list-page",
      "litespec-home-page",
      "litespec-wizard-page",
      "litespec-fact-list",
      "litespec-report-tree",
      "litespec-review-and-confirm",
      "litespec-document-viewer",
      "litespec-import-mapper",
      "litespec-timeline",
      "litespec-calendar-view",
      "litespec-detail-page",
      "litespec-settings-page",
      "litespec-workbench-page",
      "litespec-capacity-meter",
      "litespec-hold-timer",
      "litespec-public-shell",
      "litespec-permission-matrix",
      "litespec-reconciliation-matcher",
    ]) {
      expect(PREVIEW_SLUGS, `preview-slug-missing ${slug}`).toContain(slug);
    }
  });

  test("renders the catalog home page with no errors and shows every registered item", async ({
    page,
  }) => {
    const pageErrors: string[] = [];
    const consoleErrors: string[] = [];
    page.on("pageerror", (error) => pageErrors.push(String(error)));
    page.on("console", (message) => {
      if (message.type() === "error") consoleErrors.push(message.text());
    });
    await page.setViewportSize(VIEWPORTS[2]);
    const response = await page.goto("/");
    expect(response?.status(), "catalog-home-status").toBe(200);
    await expect(page.locator("h1").first()).toHaveText("LiteSpec UI Registry Preview");
    expect(pageErrors, "catalog-page-errors").toEqual([]);
    expect(consoleErrors, "catalog-console-errors").toEqual([]);

    const shown = await page.evaluate(() => ({
      hrefs: [...document.querySelectorAll("a[href]")].map(
        (anchor) => anchor.getAttribute("href") ?? "",
      ),
      iframeCount: document.querySelectorAll("iframe").length,
      iframeSrcs: [...document.querySelectorAll("iframe")].map(
        (frame) => frame.getAttribute("src") ?? "",
      ),
      text: document.body.innerText ?? "",
    }));
    for (const item of registryManifest.items) {
      const viaLink = shown.hrefs.some(
        (href) => href.includes(`/preview/${item.name}`) || href.includes(item.name),
      );
      expect(
        viaLink || shown.text.includes(item.title) || shown.text.includes(item.name),
        `catalog-item-missing ${item.name}`,
      ).toBe(true);
    }
    expect(shown.iframeCount, "catalog-iframe-missing").toBeGreaterThan(0);
    for (const src of shown.iframeSrcs) {
      if (src === "") continue;
      expect(
        PREVIEW_SLUGS.some((slug) => src.includes(`preview/${slug}/`) || src.includes(`preview/${slug}?`)),
        `catalog-iframe-src-unregistered ${src}`,
      ).toBe(true);
    }
  });
});

for (const slug of PREVIEW_SLUGS) {
  test.describe(`preview ${slug}`, () => {
    test("loads a mounted preview with no page errors or failed requests", async ({ page }) => {
      const pageErrors: string[] = [];
      const failedRequests: string[] = [];
      page.on("pageerror", (error) => pageErrors.push(String(error)));
      page.on("response", (response) => {
        const url = new URL(response.url());
        if (
          url.origin === new URL(page.url()).origin &&
          response.status() >= 400 &&
          response.status() !== 404
        ) {
          failedRequests.push(`${response.status()} ${url.pathname}`);
        }
      });

      await gotoPreview(page, slug, { theme: "light", stress: false, viewport: VIEWPORTS[2] });
      expect(pageErrors, "page-exception-unhandled").toEqual([]);
      expect(failedRequests, "page-request-failed").toEqual([]);
    });

    test("shows no horizontal overflow or unintended inner vertical scrollbar in every matrix row with long text", async ({
      page,
    }) => {
      for (const row of gridRows(slug)) {
        await expectMatrixRowLayout(page, slug, row);
      }
    });

    test("holds every stress mode with no overflow, clipped text or inner vertical scrollbar", async ({
      page,
    }) => {
      for (const row of stressModeRows()) {
        await expectMatrixRowLayout(page, slug, row);
      }
    });

    test("keeps motion still under reduced-motion rendering", async ({ page }) => {
      for (const row of stressModeRows().filter((candidate) => candidate.mode.reducedMotion)) {
        const where = describeRow(slug, row);
        await gotoPreview(page, slug, matrixOptions(row));
        const reducedMotionActive = await page.evaluate(
          () => window.matchMedia("(prefers-reduced-motion: reduce)").matches,
        );
        expect(reducedMotionActive, `reduced-motion-not-emulated at ${where}`).toBe(true);
        const offenders = await page.evaluate(() => {
          const names: string[] = [];
          for (const element of document.querySelectorAll<HTMLElement>("*")) {
            const style = getComputedStyle(element);
            const durations = [style.transitionDuration, style.animationDuration]
              .flatMap((value) => value.split(","))
              .map((value) => Number.parseFloat(value));
            if (durations.some((seconds) => seconds > 0.001)) {
              names.push(element.tagName.toLowerCase());
            }
          }
          return names;
        });
        expect(offenders, `non-essential-motion at ${where}`).toEqual([]);
      }
    });

    test("has zero critical or serious accessibility violations in every stress mode", async ({
      page,
    }) => {
      for (const row of accessibilityRows()) {
        await gotoPreview(page, slug, matrixOptions(row));
        await expectNoBlockingViolations(page, describeRow(slug, row), {
          forcedColors: row.mode.forcedColors,
        });
      }
    });

    test("keeps every focused control uncovered at the 320 px and 1280 px widths", async ({
      page,
    }) => {
      for (const viewport of MATRIX_VIEWPORTS.filter(
        (candidate) => candidate.width === 320 || candidate.width === 1280,
      )) {
        await expectFocusUncovered(page, slug, {
          viewport,
          theme: "light",
          density: "default",
          mode: NORMAL_MODE,
        });
      }
    });

    test("sizes every visible control to the target minimum at every matrix width", async ({
      page,
    }) => {
      for (const viewport of MATRIX_VIEWPORTS) {
        await expectTargetSizes(page, slug, viewport);
      }
    });
  });
}

/** The long date a calendar day cell is named by, such as "Friday, January 2, 2026", for an ISO date. */
function longDateName(iso: string): string {
  return new Date(`${iso}T00:00:00Z`).toLocaleDateString("en-US", {
    weekday: "long",
    month: "long",
    day: "numeric",
    year: "numeric",
    timeZone: "UTC",
  });
}

test.describe("litespec-capacity-meter", () => {
  test("draws the used and held widths of an awkward fraction to its rounded share", async ({ page }) => {
    await gotoPreview(page, "litespec-capacity-meter", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // Used 2 of 6 (one part used, one held) is 33 whole percents of the bar; the two widths sum to it.
    const widths = await page
      .locator('[role="meter"][aria-valuemax="6"]')
      .first()
      .evaluate((meter) =>
        [...meter.children].map((child) => Number.parseFloat((child as HTMLElement).style.width)),
      );
    expect(widths.reduce((sum, width) => sum + width, 0), "capacity-fraction-sum").toBe(
      Math.round((2 * 100) / 6),
    );
    expect(
      widths.every((width) => width >= 0 && width <= 100),
      "capacity-width-range",
    ).toBe(true);
  });

  test("reads an entry over its capacity as text and holds the meter value at its maximum", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-capacity-meter", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const meter = page.getByRole("meter", { name: "Study room B", exact: true });
    await expect(meter, "capacity-over-value").toHaveAttribute("aria-valuemax", "4");
    await expect(meter, "capacity-over-value").toHaveAttribute("aria-valuenow", "4");
    const row = page.getByRole("listitem").filter({ has: meter });
    await expect(row.getByText("Over capacity", { exact: true }), "capacity-over-text").toBeVisible();
  });

  test("gives a zero capacity a maximum of one and reads it as full", async ({ page }) => {
    await gotoPreview(page, "litespec-capacity-meter", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const meter = page.getByRole("meter", { name: "Children's corner", exact: true });
    await expect(meter, "capacity-zero-value").toHaveAttribute("aria-valuemax", "1");
    await expect(meter, "capacity-zero-value").toHaveAttribute("aria-valuenow", "0");
    const row = page.getByRole("listitem").filter({ has: meter });
    await expect(row.getByText("Full", { exact: true }), "capacity-zero-text").toBeVisible();
  });

  test("sums the used and the capacity of every entry in the total row", async ({ page }) => {
    await gotoPreview(page, "litespec-capacity-meter", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The demo entries sum to 117 used of 171 capacity.
    const total = page.getByRole("meter", { name: "Total", exact: true });
    await expect(total, "capacity-total-max").toHaveAttribute("aria-valuemax", "171");
    await expect(total, "capacity-total-value").toHaveAttribute("aria-valuenow", "117");
  });

  test("keeps the frame the same height in the loading, empty and error states", async ({ page }) => {
    await gotoPreview(page, "litespec-capacity-meter", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const heights: number[] = [];
    for (const name of ["Loading frame", "Empty frame", "Error frame"]) {
      const box = await page.getByRole("region", { name, exact: true }).boundingBox();
      heights.push(box?.height ?? 0);
    }
    expect(heights[0], "capacity-frame-height").toBeGreaterThan(0);
    expect(new Set(heights).size, "capacity-frame-height-changes").toBe(1);
  });
});

test.describe("litespec-hold-timer", () => {
  // The demo clock starts at 10:00:00. The warning hold expires at 10:00:45, so it reads 0:45 in the warning window.
  const WARNING = "Time is running out: 0:45";

  test("draws the clock as text in a timer that is not live, and speaks a moment only when it arrives", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-hold-timer", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    // The Riverside copy is the warning hold; its name changes with the phase text, so it is found by its title.
    const hold = page.locator("div", { has: page.getByText("Copy on hold at the Riverside branch", { exact: true }) }).last();
    const timer = hold.getByRole("timer");
    await expect(timer, "hold-timer-clock-missing").toHaveText("0:45");
    await expect(timer, "hold-timer-live-off").not.toHaveAttribute("aria-live", /.+/);
    // The warning moment (sixty seconds) passed before the demo mounted, so the region is silent at the start.
    const status = hold.getByRole("status");
    await expect(status, "hold-timer-spoke-without-a-moment").toHaveText("");
    await page.getByRole("button", { name: "Advance 30 s", exact: true }).click();
    await expect(timer, "hold-timer-did-not-advance").toHaveText("0:15");
    await expect(status, "hold-timer-spoke-between-moments").toHaveText("");
    expectNoCollectedErrors(collected, "litespec-hold-timer");
  });

  test("reads the hour clock as h:mm:ss and marks the warning window by its word", async ({ page }) => {
    await gotoPreview(page, "litespec-hold-timer", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    // Eleven hundred two and five seconds: 11:02:05 less 10:00:00 is 1:02:05.
    await expect(page.getByRole("timer", { name: "1:02:05 left", exact: true }), "hold-timer-hour-clock").toHaveText("1:02:05");
    await expect(page.getByText("Time is running out: 0:45", { exact: true }), "hold-timer-warning-word").toBeVisible();
  });

  test("offers the extend action only in the warning window, and runs it once per press", async ({ page }) => {
    await gotoPreview(page, "litespec-hold-timer", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    // Two holds are in the warning window at the start: the Riverside copy and the Harbour copy.
    const extend = page.getByRole("button", { name: "Extend the hold", exact: true });
    await expect(extend, "hold-timer-extend-count").toHaveCount(2);
    await extend.first().click();
    await expect(page.getByRole("button", { name: "Extending the hold", exact: true }), "hold-timer-extend-not-held").toBeVisible();
    // The Riverside hold moves from 10:00:45 to 10:05:45, which is 5:45 left and no longer in the warning window.
    await expect(page.getByRole("timer", { name: "5:45 left", exact: true }), "hold-timer-extend-did-not-move").toHaveText("5:45");
    await expect(extend, "hold-timer-extend-still-offered").toHaveCount(1);
  });

  test("shows a refused extension beside the button and keeps the hold in the warning window", async ({ page }) => {
    await gotoPreview(page, "litespec-hold-timer", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    const harbour = page.locator("div", { has: page.getByText("Copy on hold at the Harbour branch", { exact: true }) }).last();
    await harbour.getByRole("button", { name: "Extend the hold", exact: true }).click();
    await expect(
      page.getByRole("alert").filter({ hasText: "The hold cannot be extended: another member has it on reserve." }),
      "hold-timer-refusal-missing",
    ).toBeVisible();
    await expect(harbour.getByRole("button", { name: "Extend the hold", exact: true }), "hold-timer-refused-hold-left-warning").toBeVisible();
  });

  test("expires once: the expired text replaces the clock and the expiry is reported one time", async ({ page }) => {
    await gotoPreview(page, "litespec-hold-timer", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    // The seat hold expires at mount, so one report is made then; the Advance to the end control expires the Riverside hold.
    await expect(page.getByText("Expiry reports: 1", { exact: true }), "hold-timer-expiry-not-reported").toBeVisible();
    await expect(page.getByRole("timer").filter({ hasText: "The hold has expired." }), "hold-timer-expired-text-count").toHaveCount(1);
    await page.getByRole("button", { name: "Advance to the end", exact: true }).click();
    await expect(page.getByRole("timer").filter({ hasText: "The hold has expired." }), "hold-timer-second-expired-missing").toHaveCount(2);
    await page.waitForTimeout(2200); // Two real ticks, so a report made again on a tick would show.
    await expect(page.getByText("Expiry reports: 1", { exact: true }), "hold-timer-expiry-reported-twice").toBeVisible();
  });

  test("keeps a long title inside the frame at a phone width", async ({ page }) => {
    await gotoPreview(page, "litespec-hold-timer", { theme: "light", stress: true, viewport: VIEWPORTS[0] });
    await expectNoHorizontalOverflow(page, "litespec-hold-timer long title at 390 px");
  });
});

test.describe("litespec-public-shell", () => {
  test("has one main landmark, and the skip link moves focus into it", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-public-shell", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    await expect(page.getByRole("main"), "public-shell-main-count").toHaveCount(1);
    // The preview chrome has focus stops before the shell, so the tab order is walked until the skip link takes focus.
    const skip = page.getByRole("link", { name: "Skip to main content", exact: true });
    for (let tabs = 0; tabs < 15 && !(await skip.evaluate((el) => el === document.activeElement)); tabs++) {
      await page.keyboard.press("Tab");
    }
    await expect(skip, "public-shell-skip-not-reached").toBeFocused();
    await page.keyboard.press("Enter");
    await expect(page.locator("#public-main"), "public-shell-skip-did-not-move-focus").toBeFocused();
    expectNoCollectedErrors(collected, "litespec-public-shell");
  });

  test("marks the current link and keeps every link at a phone width, with no menu button", async ({ page }) => {
    await gotoPreview(page, "litespec-public-shell", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    const nav = page.getByRole("navigation", { name: "Catalog sections", exact: true });
    await expect(nav.getByRole("link", { name: "Catalog", exact: true }), "public-shell-current-missing").toHaveAttribute(
      "aria-current",
      "page",
    );
    await expect(nav.getByRole("link", { name: "Opening hours", exact: true }), "public-shell-other-marked").not.toHaveAttribute(
      "aria-current",
      /.+/,
    );
    for (const label of ["Catalog", "Opening hours", "My loans", "Events"]) {
      await expect(nav.getByRole("link", { name: label, exact: true }), `public-shell-link-hidden ${label}`).toBeVisible();
    }
    await expect(page.getByRole("button", { name: /menu/i }), "public-shell-menu-button").toHaveCount(0);
    await expectNoHorizontalOverflow(page, "litespec-public-shell at 390 px");
  });

  test("holds the form width at its token of forty rem", async ({ page }) => {
    await gotoPreview(page, "litespec-public-shell", { theme: "light", stress: false, viewport: VIEWPORTS[2] });
    await page.getByRole("button", { name: "Form width", exact: true }).click();
    const box = await page.getByRole("main").boundingBox();
    // The form body token is 40rem, and 40rem is 640 px at the default root size.
    expect(box?.width ?? Number.POSITIVE_INFINITY, "public-shell-form-width").toBeLessThanOrEqual(640);
  });

  test("draws a long brand name with no horizontal overflow at a phone width", async ({ page }) => {
    await gotoPreview(page, "litespec-public-shell", { theme: "dark", stress: true, viewport: VIEWPORTS[0] });
    await expectNoHorizontalOverflow(page, "litespec-public-shell long brand at 390 px");
  });
});

test.describe("date input time zone fidelity", () => {
  test.use({ timezoneId: "America/New_York" });

  test("keeps the ISO date faithful from the calendar to the field text", async ({ page }) => {
    await gotoPreview(page, "litespec-date-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const timeZone = await page.evaluate(
      () => Intl.DateTimeFormat().resolvedOptions().timeZone,
    );
    expect(timeZone, "browser-time-zone-not-applied").toBe("America/New_York");

    const startInput = page.getByRole("textbox", { name: "Start date" });
    await expect(startInput).toBeVisible();

    // The calendar names each day cell by its full date, such as "Friday, January 2, 2026",
    // so the test finds the cell by that name, computed from the ISO date it expects.
    for (const iso of ["2026-01-02", "2026-01-01"] as const) {
      await page.getByRole("button", { name: "Open calendar" }).first().click();
      await page
        .getByRole("grid")
        .getByRole("button", { name: longDateName(iso), exact: true })
        .first()
        .click();
      await expect(page.getByText(iso, { exact: true }), "date-input-iso-not-shown").toBeVisible();
      const shown = (await startInput.inputValue()).trim();
      const slashParts = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(shown);
      const shownIso =
        slashParts !== null ? `${slashParts[3]}-${slashParts[1]}-${slashParts[2]}` : shown;
      expect(shownIso, "date-input-calendar-off-by-one").toBe(iso);
    }
  });

  test("keeps the selected ISO range faithful from the calendar to the trigger text", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-date-range-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const timeZone = await page.evaluate(() => Intl.DateTimeFormat().resolvedOptions().timeZone);
    expect(timeZone, "browser-time-zone-not-applied").toBe("America/New_York");

    // The range is typed into two date inputs; each shows the ISO date in MM/DD/YYYY.
    await page.getByRole("button", { name: "Open calendar" }).first().click();
    await page.getByRole("button", { name: /Last 7 days/i }).click();
    await page.locator("button", { hasText: "Apply" }).first().click();
    await expect(page.getByText("2026-01-08 / 2026-01-14")).toBeVisible();
    const usDate = (iso: string): string => `${iso.slice(5, 7)}/${iso.slice(8, 10)}/${iso.slice(0, 4)}`;
    await expect(
      page.getByRole("textbox", { name: "Period start", exact: true }),
      "date-range-start-off-by-one",
    ).toHaveValue(usDate("2026-01-08"));
    await expect(
      page.getByRole("textbox", { name: "Period end", exact: true }),
      "date-range-end-off-by-one",
    ).toHaveValue(usDate("2026-01-14"));
  });

  test("preserves the exact ISO date in the text input and rejects 2026-02-31", async ({ page }) => {
    await gotoPreview(page, "litespec-date-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const timeZone = await page.evaluate(() => Intl.DateTimeFormat().resolvedOptions().timeZone);
    expect(timeZone, "browser-time-zone-not-applied").toBe("America/New_York");

    const input = page.getByRole("textbox").first();
    await expect(input, "date-input-textbox-missing").toBeVisible();

    await input.fill("2026-01-15");
    await page.keyboard.press("Enter");
    await expect(input, "date-input-valid-flagged").not.toHaveAttribute("aria-invalid", "true");
    const shown = (await input.inputValue()).trim();
    const slashParts = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(shown);
    const shownIso =
      slashParts !== null ? `${slashParts[3]}-${slashParts[1]}-${slashParts[2]}` : shown;
    expect(shownIso, "date-input-off-by-one").toBe("2026-01-15");

    await input.fill("2026-02-31");
    await page.keyboard.press("Enter");
    await expect(input, "date-input-invalid-not-flagged").toHaveAttribute("aria-invalid", "true");
    expect(await input.inputValue(), "date-input-invalid-value-changed").toBe("2026-02-31");

    await input.fill("2026-01-15");
    await page.keyboard.press("Enter");
    await expect(input, "date-input-valid-still-flagged").not.toHaveAttribute("aria-invalid", "true");
    const recoveredShown = (await input.inputValue()).trim();
    const recoveredParts = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(recoveredShown);
    const recoveredIso =
      recoveredParts !== null
        ? `${recoveredParts[3]}-${recoveredParts[1]}-${recoveredParts[2]}`
        : recoveredShown;
    expect(recoveredIso, "date-input-recovery-off-by-one").toBe("2026-01-15");
  });

  test("labels the date input through its Field and announces a caller error", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-date-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const named = page.getByRole("textbox", { name: "Caller-supplied error text" });
    await expect(named, "date-input-label-missing").toBeVisible();
    await expect(named, "date-input-caller-error-not-flagged").toHaveAttribute(
      "aria-invalid",
      "true",
    );
    await expect(
      page.getByRole("alert").filter({
        hasText: "Enter a due date on or before the contract end.",
      }),
      "date-input-caller-error-not-announced",
    ).toBeVisible();
    await expect(
      page.getByRole("textbox", { name: "Named for a form field" }),
      "date-input-named-field-missing",
    ).toHaveAttribute("aria-invalid", "false");
  });
});

test.describe("litespec-date-time-input and litespec-time-input", () => {
  test("litespec-time-input refuses a single minute digit and names the invalid text", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-time-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const opening = page.getByRole("textbox", { name: "Opening time", exact: true });
    await opening.fill("9:5");
    await opening.press("Enter");
    await expect(opening, "time-input-invalid-not-flagged").toHaveAttribute("aria-invalid", "true");
    await expect(
      page.getByText("Enter a valid time, such as 09:30.", { exact: true }),
      "time-input-invalid-text-missing",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-time-input invalid");
  });

  test("litespec-time-input reads 0930 as 09:30 and rounds a step onto the quarter hour", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-time-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const send = page.getByRole("textbox", {
      name: "Send time, in steps of a quarter hour",
      exact: true,
    });
    await send.fill("0930");
    await send.press("Enter");
    await expect(send, "time-input-0930-not-read").toHaveValue("09:30");
    await send.fill("09:07");
    await send.press("Enter");
    await page.getByRole("button", { name: "Later by fifteen minutes", exact: true }).click();
    await expect(send, "time-input-step-not-rounded").toHaveValue("09:15");
    await page.getByRole("button", { name: "Earlier by fifteen minutes", exact: true }).click();
    await expect(send, "time-input-step-down-not-rounded").toHaveValue("09:00");
  });

  test("litespec-date-time-input shows the resolved moment exactly and leaves a gap unbound", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-date-time-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const reminder = page.getByRole("group", {
      name: "Reminder send time",
      exact: true,
    });
    await expect(
      reminder.getByText("14 Dec 2026, 09:30 UTC+01:00", { exact: true }),
      "date-time-input-preview-not-exact",
    ).toBeVisible();

    const event = page.getByRole("group", { name: "Event start", exact: true });
    await expect(
      event.getByRole("textbox", { name: "Time", exact: true }),
      "date-time-input-12h-time-not-shown",
    ).toHaveValue("9:00 am");
    await expect(
      event.getByText("15 Jan 2026, 09:00 UTC-05:00", { exact: true }),
      "date-time-input-new-york-preview-not-exact",
    ).toBeVisible();

    const spring = page.getByRole("group", {
      name: "Send time on the day the clocks go forward",
      exact: true,
    });
    await spring.getByRole("textbox", { name: "Date", exact: true }).fill("2026-03-29");
    await spring.getByRole("textbox", { name: "Date", exact: true }).press("Enter");
    await spring.getByRole("textbox", { name: "Time", exact: true }).fill("02:30");
    await spring.getByRole("textbox", { name: "Time", exact: true }).press("Enter");
    await expect(
      spring.getByText(
        "This time does not exist on this day in this zone. Choose another time.",
        { exact: true },
      ),
      "date-time-input-gap-message-missing",
    ).toBeVisible();
    await expect(spring.getByText("Resolved to", { exact: false }), "date-time-input-gap-bound").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-date-time-input gap");
  });

  test("litespec-date-time-input marks a date without a time invalid instead of dropping it", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-date-time-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const spring = page.getByRole("group", {
      name: "Send time on the day the clocks go forward",
      exact: true,
    });
    await spring.getByRole("textbox", { name: "Date", exact: true }).fill("2026-03-30");
    await spring.getByRole("textbox", { name: "Date", exact: true }).press("Enter");
    await expect(
      spring.getByText("Enter both a date and a time.", { exact: true }),
      "date-time-input-incomplete-message-missing",
    ).toBeVisible();
    await expect(spring.getByText("Resolved to", { exact: false }), "date-time-input-incomplete-bound").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-date-time-input incomplete");
  });

  test("litespec-date-time-input asks for the choice of an overlap and binds the chosen instant", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-date-time-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const autumn = page.getByRole("group", {
      name: "Send time on the day the clocks go back",
      exact: true,
    });
    await autumn.getByRole("textbox", { name: "Date", exact: true }).fill("2026-10-25");
    await autumn.getByRole("textbox", { name: "Date", exact: true }).press("Enter");
    await autumn.getByRole("textbox", { name: "Time", exact: true }).fill("02:30");
    await autumn.getByRole("textbox", { name: "Time", exact: true }).press("Enter");
    const second = autumn.getByRole("button", { name: "Second time (UTC+01:00)", exact: true });
    await expect(second, "date-time-input-overlap-choice-missing").toBeVisible();
    await expect(
      autumn.getByRole("button", { name: "First time (UTC+02:00)", exact: true }),
      "date-time-input-first-choice-missing",
    ).toBeVisible();
    await second.click();
    await expect(
      autumn.getByText("25 Oct 2026, 02:30 UTC+01:00", { exact: true }),
      "date-time-input-chosen-instant-not-bound",
    ).toBeVisible();
    await expect(second, "date-time-input-choice-still-open").toHaveCount(0);
  });

  test("litespec-date-time-input shows the caller error and fits the phone width", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-date-time-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const windowEnd = page.getByRole("group", { name: "Send window end", exact: true });
    await expect(
      windowEnd.getByText("The end is before the start.", { exact: true }),
      "date-time-input-caller-error-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-date-time-input at 390 px");
  });
});

test.describe("date range invalid state", () => {
  test("flags both inputs and announces the error when the consumer marks the range invalid", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-date-range-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const group = page.getByRole("group", { name: "Range the consumer marks invalid" });
    await expect(group, "date-range-invalid-group-missing").toBeVisible();
    for (const input of await group.getByRole("textbox").all()) {
      await expect(input, "date-range-invalid-input-not-flagged").toHaveAttribute(
        "aria-invalid",
        "true",
      );
    }
    await expect(
      page.getByRole("alert").filter({
        hasText: "Confirm the reporting period before you save.",
      }),
      "date-range-invalid-not-announced",
    ).toBeVisible();
  });

  test("announces a range whose end comes before its start", async ({ page }) => {
    await gotoPreview(page, "litespec-date-range-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const group = page.getByRole("group", { name: "Range with the end before the start" });
    await expect(group, "date-range-reversed-group-missing").toBeVisible();
    await expect(
      page.getByRole("alert").filter({
        hasText: "The end date comes before the start date.",
      }),
      "date-range-reversed-not-announced",
    ).toBeVisible();
  });
});

test.describe("confirm dialog pending lock", () => {
  test("locks rapid double-clicks while pending and closes once on resolve", async ({ page }) => {
    await gotoPreview(page, "litespec-confirm-dialog", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Delete item" }).first().click();
    const dialog = page.getByRole("alertdialog");
    await expect(dialog).toBeVisible();
    await expect(dialog.getByRole("heading", { name: "Delete this item?" })).toBeVisible();

    const confirm = dialog.getByRole("button", { name: "Delete item" });
    const cancel = dialog.getByRole("button", { name: "Cancel" });
    await confirm.dblclick();
    await expect(confirm, "confirm-not-locked-while-pending").toBeDisabled();
    await expect(cancel, "cancel-not-locked-while-pending").toBeDisabled();
    await expect(dialog).toBeVisible();

    await expect(dialog).toHaveCount(0);
    await expect(page.getByRole("button", { name: "Delete item" })).toBeVisible();
  });

  test("surfaces the refusal and stays open in stress mode", async ({ page }) => {
    await gotoPreview(page, "litespec-confirm-dialog", {
      theme: "dark",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await page.getByRole("button", { name: "Delete item" }).first().click();
    const dialog = page.getByRole("alertdialog");
    await expect(dialog).toBeVisible();
    await expect(dialog.getByRole("heading", { name: "Delete this item?" })).toBeVisible();

    const confirm = dialog.getByRole("button", { name: "Delete item" });
    const cancel = dialog.getByRole("button", { name: "Cancel" });
    await confirm.dblclick();
    await expect(confirm, "confirm-not-locked-while-pending").toBeDisabled();
    await expect(cancel, "cancel-not-locked-while-pending").toBeDisabled();

    await expect(
      dialog.locator("[data-slot=\"alert-description\"]", {
        hasText: "This item is still referenced by other records and cannot be deleted yet.",
      }),
    ).toBeVisible();
    await expect(dialog).toBeVisible();
    await expect(confirm, "confirm-still-locked-after-refusal").toBeEnabled();
    await expect(cancel, "cancel-still-locked-after-refusal").toBeEnabled();
  });

  test("keeps a destructive confirm open on an outside click and returns focus to its opener", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-confirm-dialog", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const opener = page.getByRole("button", { name: "Delete item" }).first();
    await opener.click();
    const dialog = page.getByRole("alertdialog");
    await expect(dialog).toBeVisible();

    await page.mouse.click(4, 4);
    await expect(dialog, "destructive-confirm-dismissed-by-outside-click").toBeVisible();

    await dialog.getByRole("button", { name: "Cancel" }).click();
    await expect(dialog).toHaveCount(0);
    await expect(opener, "confirm-focus-not-returned-to-opener").toBeFocused();
  });

  test("closes a non-destructive confirm on an outside click", async ({ page }) => {
    await gotoPreview(page, "litespec-confirm-dialog", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Archive item" }).first().click();
    const dialog = page.getByRole("alertdialog");
    await expect(dialog).toBeVisible();
    await page.mouse.click(4, 4);
    await expect(dialog, "archive-confirm-not-closed-by-outside-click").toHaveCount(0);
  });
});

test.describe("combobox listbox identity", () => {
  test("wires the trigger to exactly one listbox and selects an option", async ({ page }) => {
    await gotoPreview(page, "litespec-combobox", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[1],
    });
    const trigger = page.locator('button[role="combobox"]').first();
    await expect(trigger).toBeVisible();
    await expect(trigger).toHaveAttribute("aria-expanded", "false");

    // The trigger names its listbox only while the popup is open, so the id is read after opening.
    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
    const controlsId = await trigger.getAttribute("aria-controls");
    expect(controlsId, "combobox-listbox-id-missing").toBeTruthy();
    expect(controlsId, "combobox-listbox-id-unsafe").toMatch(/^[A-Za-z][A-Za-z0-9_-]*$/);
    const listbox = page.locator(`[id="${controlsId}"]`);
    await expect(listbox, "combobox-listbox-not-visible").toBeVisible();
    await expect(listbox).toHaveAttribute("role", "listbox");

    const identity = await page.evaluate((id: string) => {
      const listboxIds = [...document.querySelectorAll('[role="listbox"]')].map(
        (element) => element.id,
      );
      return {
        listboxIds,
        controlsTargetCount: document.querySelectorAll(`[id="${id}"]`).length,
      };
    }, controlsId as string);
    expect(identity.controlsTargetCount, "combobox-listbox-id-not-unique").toBe(1);
    expect(
      new Set(identity.listboxIds).size,
      "combobox-listbox-ids-duplicated",
    ).toBe(identity.listboxIds.length);

    // The stress data of the Preview lists five categories; "Client meals" is the disabled one.
    await expect(listbox.getByRole("option")).toHaveCount(5);
    await expect(listbox.getByRole("option", { name: /Client meals/ })).toHaveAttribute(
      "aria-disabled",
      "true",
    );
    await listbox.getByRole("option", { name: /Hotel lodging/ }).click();
    await expect(trigger).toHaveAttribute("aria-expanded", "false");
    await expect(trigger).toContainText("Hotel lodging");
    await expect(page.getByText("lodging", { exact: true })).toBeVisible();

    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
    await expect(page.locator(`[id="${controlsId}"]`)).toHaveCount(1);
    await page.keyboard.press("Escape");
  });
});

test.describe("litespec-check-in-panel", () => {
  async function gotoCheckIn(page: Page, extra: string, viewport: { width: number; height: number }): Promise<void> {
    await page.setViewportSize(viewport);
    await page.goto(`/preview/litespec-check-in-panel/?theme=light&stress=0&locale=en${extra}`);
    await page.waitForFunction(
      () => !document.body.innerText.includes("Loading preview"),
      null,
      { timeout: 15_000 },
    );
  }

  test("admits a typed code and shows the word Admitted with the member's name", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-check-in-panel", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    await page.getByLabel("Member card code or name", { exact: true }).fill("lb 1042");
    await page.getByRole("button", { name: "Check in", exact: true }).click();
    const card = page.getByRole("status").filter({ hasText: "Admitted" });
    await expect(card, "check-in-admit-word-missing").toContainText("Ava Brandt");
    await expectNoCollectedErrors(collected, "litespec-check-in-panel admit");
  });

  test("keeps a not-found code in the field, selected, and shows its own text", async ({ page }) => {
    await gotoPreview(page, "litespec-check-in-panel", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    const field = page.getByLabel("Member card code or name", { exact: true });
    await field.fill("LB9999");
    await page.getByRole("button", { name: "Check in", exact: true }).click();
    await expect(page.getByRole("status").filter({ hasText: "Not found" }), "check-in-not-found-missing").toContainText("LB9999");
    await expect(field, "check-in-not-found-value-lost").toHaveValue("LB9999");
    const selected = await field.evaluate((element) => {
      const input = element as HTMLInputElement;
      return input.selectionStart === 0 && input.selectionEnd === input.value.length;
    });
    expect(selected, "check-in-not-found-not-selected").toBe(true);
  });

  test("queues a check made offline, shows Queued and never Admitted, and the sync line counts it", async ({ page }) => {
    await gotoPreview(page, "litespec-check-in-panel", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    await page.getByRole("button", { name: "Go offline", exact: true }).click();
    await page.getByLabel("Member card code or name", { exact: true }).fill("LB1042");
    await page.getByRole("button", { name: "Check in", exact: true }).click();
    const card = page.getByRole("status").filter({ hasText: "Queued" });
    await expect(card, "check-in-queued-missing").toBeVisible();
    await expect(page.getByText("Admitted", { exact: true }), "check-in-queued-as-admitted").toHaveCount(0);
    const sync = page.getByRole("status").filter({ hasText: "Offline" });
    await expect(sync, "check-in-offline-missing").toBeVisible();
    await expect(page.getByText("1 pending", { exact: true }), "check-in-pending-count").toBeVisible();
  });

  test("draws no Scan button without a barcode detector", async ({ page }) => {
    await gotoCheckIn(page, "&scan=none", VIEWPORTS[0]);
    await expect(page.getByRole("button", { name: "Scan a code", exact: true }), "check-in-scan-drawn-without-detector").toHaveCount(0);
    await expect(page.getByRole("button", { name: "Check in", exact: true }), "check-in-manual-search-missing").toBeVisible();
  });

  test("a fake scan fills the result and returns focus to the Scan button", async ({ page }) => {
    await gotoPreview(page, "litespec-check-in-panel", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    const scan = page.getByRole("button", { name: "Scan a code", exact: true });
    await scan.click();
    await expect(page.getByRole("dialog"), "check-in-scan-dialog-missing").toBeVisible();
    await expect(page.getByRole("status").filter({ hasText: "Admitted" }), "check-in-scan-result-missing").toContainText("Ava Brandt");
    await expect(page.getByRole("dialog"), "check-in-scan-dialog-open").toHaveCount(0);
    await expect(scan, "check-in-scan-focus-not-returned").toBeFocused();
  });

  test("a second press during a pending lookup makes one lookup", async ({ page }) => {
    await gotoPreview(page, "litespec-check-in-panel", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    await page.getByLabel("Member card code or name", { exact: true }).fill("LB2210");
    const submit = page.getByRole("button", { name: "Check in", exact: true });
    await submit.click();
    await submit.click();
    await expect(page.getByRole("status").filter({ hasText: "Already admitted" }), "check-in-lookup-missing").toBeVisible();
    await expect(page.getByRole("listitem").filter({ hasText: "LB2210" }), "check-in-double-lookup").toHaveCount(1);
  });

  test("keeps the phone screen free of horizontal overflow at 320 and 390 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-check-in-panel", { theme: "light", stress: true, viewport: { width: 320, height: 700 } });
    await expectNoHorizontalOverflow(page, "litespec-check-in-panel at 320 px");
    await gotoPreview(page, "litespec-check-in-panel", { theme: "dark", stress: true, viewport: VIEWPORTS[0] });
    await expectNoHorizontalOverflow(page, "litespec-check-in-panel at 390 px");
    expectNoCollectedErrors(collected, "litespec-check-in-panel");
  });
});

test.describe("litespec-sync-status", () => {
  test("draws the four states as words and the Retry button only in the failed state", async ({ page }) => {
    await gotoPreview(page, "litespec-sync-status", { theme: "light", stress: false, viewport: VIEWPORTS[0] });
    await expect(page.getByRole("status").filter({ hasText: "Offline" }), "sync-status-offline-missing").toBeVisible();
    await expect(page.getByText("999 pending", { exact: true }), "sync-status-pending-missing").toBeVisible();
    const retry = page.getByRole("button", { name: "Retry", exact: true });
    await expect(retry, "sync-status-retry-missing").toHaveCount(1);
    await retry.click();
    await expect(page.getByText("Retries requested: 1", { exact: true }), "sync-status-retry-not-run").toBeVisible();
  });
});

test.describe("combobox and multi-select fields", () => {
  test("names each combobox by its label and announces its error through Field", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-combobox", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(
      page.getByRole("combobox", { name: "Expense category", exact: true }).first(),
      "combobox-label-missing",
    ).toBeVisible();
    const errored = page.getByRole("combobox", { name: "Expense category", exact: true }).last();
    await expect(errored, "combobox-error-not-flagged").toHaveAttribute("aria-invalid", "true");
    await expect(
      page.getByRole("alert").filter({ hasText: "Choose an expense category before you submit." }),
      "combobox-error-not-announced",
    ).toBeVisible();
    await expect(
      page.getByRole("combobox", { name: "Expense category, aria invalid without a message" }),
      "combobox-aria-invalid-missing",
    ).toHaveAttribute("aria-invalid", "true");
  });

  test("names the multi-select by its label and announces its required error", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-multi-select-combobox", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const required = page.getByRole("combobox", { name: "Expense categories, required", exact: true });
    await expect(required, "multi-required-label-missing").toBeVisible();
    await expect(required, "multi-required-not-flagged").toHaveAttribute("aria-invalid", "true");
    await expect(
      page.getByRole("alert").filter({ hasText: "Choose at least one expense category." }),
      "multi-required-not-announced",
    ).toBeVisible();
  });
});

test.describe("table toolbar popover triggers", () => {
  test("keeps the facet and range triggers from overlapping", async ({ page }) => {
    await gotoPreview(page, "litespec-table-toolbar", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[2],
    });
    const boxes = await page.evaluate(() => {
      const boxOf = (prefix: string) => {
        const button = [...document.querySelectorAll("button")].find((candidate) =>
          (candidate.innerText ?? "").trim().startsWith(prefix),
        );
        if (!button) return null;
        const rect = button.getBoundingClientRect();
        return { x: rect.x, y: rect.y, width: rect.width, height: rect.height };
      };
      return { facet: boxOf("Status"), range: boxOf("Amount") };
    });
    expect(boxes.facet, "facet-trigger-missing").not.toBeNull();
    expect(boxes.range, "range-trigger-missing").not.toBeNull();
    const facet = boxes.facet!;
    const range = boxes.range!;
    expect(facet.width, "facet-trigger-empty").toBeGreaterThan(40);
    expect(range.width, "range-trigger-empty").toBeGreaterThan(40);
    const separated =
      facet.x + facet.width <= range.x + 2 ||
      range.x + range.width <= facet.x + 2 ||
      facet.y + facet.height <= range.y + 2 ||
      range.y + range.height <= facet.y + 2;
    expect(
      separated,
      `toolbar-triggers-overlap facet=${JSON.stringify(facet)} range=${JSON.stringify(range)}`,
    ).toBe(true);
  });
});

test.describe("chart card svg geometry", () => {
  test("renders svg paths with no NaN in any d attribute", async ({ page }) => {
    for (const stress of [false, true]) {
      await gotoPreview(page, "litespec-chart-card", {
        theme: "light",
        stress,
        viewport: VIEWPORTS[2],
      });
      const facts = await page.evaluate(() => {
        const paths = [...document.querySelectorAll("svg path")];
        const rects = [...document.querySelectorAll("svg rect")];
        return {
          pathCount: paths.length,
          rectCount: rects.length,
          badPaths: paths
            .map((pathElement) => pathElement.getAttribute("d") ?? "")
            .filter((d) => /NaN|undefined|Infinity/i.test(d)),
          badRects: rects.filter((rect) =>
            /NaN|undefined|Infinity/i.test(
              [rect.getAttribute("x"), rect.getAttribute("y"), rect.getAttribute("width"), rect.getAttribute("height")].join(" "),
            ),
          ).length,
        };
      });
      const where = `litespec-chart-card stress=${stress ? "1" : "0"}`;
      expect(facts.pathCount + facts.rectCount, `chart-svg-empty at ${where}`).toBeGreaterThan(0);
      expect(facts.badPaths, `chart-path-nan at ${where}`).toEqual([]);
      expect(facts.badRects, `chart-rect-nan at ${where}`).toBe(0);
    }
  });
});

test.describe("multi-select combobox listbox identity and chips", () => {
  test("uses one unique listbox, toggles selections and removes chips", async ({ page }) => {
    await gotoPreview(page, "litespec-multi-select-combobox", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[1],
    });
    const trigger = page.locator('button[role="combobox"]').first();
    await expect(trigger).toBeVisible();
    await expect(trigger).toHaveAttribute("aria-expanded", "false");

    // The trigger names its listbox only while the popup is open, so the id is read after opening.
    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
    const controlsId = await trigger.getAttribute("aria-controls");
    expect(controlsId, "multi-listbox-id-missing").toBeTruthy();
    expect(controlsId, "multi-listbox-id-unsafe").toMatch(/^[A-Za-z][A-Za-z0-9_-]*$/);
    const listbox = page.locator(`[id="${controlsId}"]`);
    await expect(listbox, "multi-listbox-not-visible").toBeVisible();
    await expect(listbox).toHaveAttribute("role", "listbox");

    const identity = await page.evaluate((id: string) => {
      const listboxIds = [...document.querySelectorAll('[role="listbox"]')].map(
        (element) => element.id,
      );
      return {
        listboxIds,
        controlsTargetCount: document.querySelectorAll(`[id="${id}"]`).length,
      };
    }, controlsId as string);
    expect(identity.controlsTargetCount, "multi-listbox-id-not-unique").toBe(1);
    expect(new Set(identity.listboxIds).size, "multi-listbox-ids-duplicated").toBe(
      identity.listboxIds.length,
    );

    const options = page.locator('[role="option"]');
    const optionCount = await options.count();
    expect(optionCount, "multi-options-empty").toBeGreaterThanOrEqual(2);
    const enabledIndices: number[] = [];
    for (let index = 0; index < optionCount; index += 1) {
      const option = options.nth(index);
      const disabled =
        (await option.getAttribute("aria-disabled")) === "true" ||
        (await option.getAttribute("data-disabled")) !== null;
      if (!disabled) enabledIndices.push(index);
    }
    expect(enabledIndices.length, "multi-options-enabled").toBeGreaterThanOrEqual(2);
    const firstEnabled = enabledIndices[0] as number;
    const secondEnabled = enabledIndices[1] as number;
    // The chips sit beside the trigger in the same field box, so they are read from the trigger's parent.
    const removeChips = trigger.locator("xpath=..").locator('button[aria-label^="Remove "]');

    await expect(removeChips, "multi-initial-chip-missing").toHaveCount(1);
    await options.nth(secondEnabled).click();
    await expect(removeChips, "multi-second-chip-missing").toHaveCount(2);

    await options.nth(firstEnabled).click();
    await expect(removeChips, "multi-toggle-off-failed").toHaveCount(1);

    await removeChips.first().click();
    await expect(removeChips, "multi-chip-removal-failed").toHaveCount(0);
    await page.keyboard.press("Escape");
  });
});

test.describe("underline tabs keyboard navigation", () => {
  test("moves selection and focus with ArrowRight, Home and End", async ({ page }) => {
    await gotoPreview(page, "litespec-underline-tabs", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const tablist = page.getByRole("tablist", { name: "Project sections", exact: true });
    await expect(tablist, "underline-tablist-missing").toBeVisible();
    const tabs = tablist.getByRole("tab");
    const tabCount = await tabs.count();
    expect(tabCount, "underline-tabs-empty").toBeGreaterThanOrEqual(2);

    const enabledIndices: number[] = await page.evaluate(() => {
      const indices: number[] = [];
      document.querySelectorAll('button[role="tab"]').forEach((tab, index) => {
        if (!tab.hasAttribute("disabled")) indices.push(index);
      });
      return indices;
    });
    expect(enabledIndices.length, "underline-tabs-enabled").toBeGreaterThanOrEqual(2);
    const firstEnabled = enabledIndices[0] as number;
    const secondEnabled = enabledIndices[1] as number;
    const lastEnabled = enabledIndices[enabledIndices.length - 1] as number;

    await tabs.nth(firstEnabled).click();
    await expect(tabs.nth(firstEnabled), "underline-first-selected").toHaveAttribute(
      "aria-selected",
      "true",
    );
    await tabs.nth(firstEnabled).focus();

    await page.keyboard.press("ArrowRight");
    await expect(tabs.nth(secondEnabled), "underline-arrow-right-selected").toHaveAttribute(
      "aria-selected",
      "true",
    );
    await expect(tabs.nth(secondEnabled), "underline-arrow-right-focused").toBeFocused();

    await page.keyboard.press("End");
    await expect(tabs.nth(lastEnabled), "underline-end-selected").toHaveAttribute(
      "aria-selected",
      "true",
    );
    await expect(tabs.nth(lastEnabled), "underline-end-focused").toBeFocused();

    await page.keyboard.press("ArrowRight");
    await expect(tabs.nth(firstEnabled), "underline-wrap-selected").toHaveAttribute(
      "aria-selected",
      "true",
    );
    await expect(tabs.nth(firstEnabled), "underline-wrap-focused").toBeFocused();

    await page.keyboard.press("End");
    await page.keyboard.press("Home");
    await expect(tabs.nth(firstEnabled), "underline-home-selected").toHaveAttribute(
      "aria-selected",
      "true",
    );
    await expect(tabs.nth(firstEnabled), "underline-home-focused").toBeFocused();
  });
});

/** The section of the condition builder preview that a caption names, so its controls can be reached alone. */
function conditionSection(page: Page, caption: string) {
  return page.locator("section", { has: page.getByText(caption, { exact: true }) });
}

function collectPageErrors(page: Page): { pageErrors: string[]; consoleErrors: string[] } {
  const pageErrors: string[] = [];
  const consoleErrors: string[] = [];
  page.on("pageerror", (error) => pageErrors.push(String(error)));
  page.on("console", (message) => {
    if (message.type() === "error") consoleErrors.push(message.text());
  });
  return { pageErrors, consoleErrors };
}

function expectNoCollectedErrors(
  collected: { pageErrors: string[]; consoleErrors: string[] },
  where: string,
): void {
  expect(collected.pageErrors, `page-exception-unhandled at ${where}`).toEqual([]);
  expect(collected.consoleErrors, `console-errors at ${where}`).toEqual([]);
}

async function expectNoHorizontalOverflow(page: Page, where: string): Promise<void> {
  const facts = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    innerWidth: window.innerWidth,
  }));
  expect(facts.scrollWidth > facts.innerWidth, `horizontal-overflow at ${where}`).toBe(false);
}

// Under forced colors the browser replaces the authored colors with the user's
// system palette, so authored contrast does not apply (WCAG 1.4.3) and axe cannot
// measure it from the emulation. Every other rule still runs in that mode.
async function expectNoBlockingViolations(
  page: Page,
  where: string,
  options: { forcedColors?: boolean } = {},
): Promise<void> {
  // A hover or focus color transition that is still running would be measured at an
  // in-between color, so axe reads the settled state once every finite animation ends.
  await page.evaluate(() =>
    Promise.all(
      document
        .getAnimations()
        .filter((animation) => Number.isFinite(animation.effect?.getComputedTiming().endTime ?? Number.POSITIVE_INFINITY))
        .map((animation) => animation.finished.catch(() => undefined)),
    ),
  );
  const builder = new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa"]);
  if (options.forcedColors === true) builder.disableRules(["color-contrast"]);
  const results = await builder.analyze();
  const blocking = results.violations
    .filter((violation) => violation.impact === "critical" || violation.impact === "serious")
    .map(
      (violation) =>
        `${violation.impact} ${violation.id} (${violation.nodes.map((node) => `${node.target.join(" ")}: ${node.failureSummary ?? ""}`).join("; ")})`,
    );
  expect(blocking, `page-accessibility-failed at ${where}`).toEqual([]);
}

test.describe("configurable option interaction contracts", () => {
  for (const theme of ["light", "dark"] as const) {
    test(`litespec-shell-sidebar toggles layout, width and palette in ${theme} mode`, async ({
      page,
    }) => {
      const collected = collectPageErrors(page);
      await gotoPreview(page, "litespec-shell-sidebar", {
        theme,
        stress: false,
        viewport: VIEWPORTS[2],
      });
      await expect(page.getByRole("main"), `shell-main-count at ${theme} inset`).toHaveCount(1);

      const summaryLink = page.getByRole("link", { name: "Summary", exact: true });
      await expect(summaryLink, "shell-reports-initially-expanded").toBeVisible();
      await page.getByRole("button", { name: /^Reports/ }).click();
      await expect(summaryLink, "shell-reports-not-collapsed").toBeHidden();
      await page.getByRole("button", { name: /^Reports/ }).click();
      await expect(summaryLink, "shell-reports-not-re-expanded").toBeVisible();

      const insetButton = page.getByRole("button", { name: "Inset", exact: true });
      const sidebarButton = page.getByRole("button", { name: "Sidebar", exact: true });
      await expect(insetButton, "shell-inset-not-pressed").toHaveAttribute("aria-pressed", "true");
      await sidebarButton.click();
      await expect(sidebarButton, "shell-sidebar-not-pressed").toHaveAttribute(
        "aria-pressed",
        "true",
      );
      await expect(insetButton, "shell-inset-still-pressed").toHaveAttribute(
        "aria-pressed",
        "false",
      );
      await expect(page.getByRole("main"), `shell-main-count at ${theme} sidebar`).toHaveCount(1);
      await expectNoBlockingViolations(page, `litespec-shell-sidebar ${theme} sidebar variant`);

      await insetButton.click();
      await expect(insetButton, "shell-inset-not-re-pressed").toHaveAttribute(
        "aria-pressed",
        "true",
      );
      await expectNoBlockingViolations(page, `litespec-shell-sidebar ${theme} inset variant`);

      const ghostButton = page.getByRole("button", { name: "Ghost", exact: true });
      const outlineButton = page.getByRole("button", { name: "Outline", exact: true });
      await ghostButton.click();
      await expect(ghostButton, "shell-ghost-palette-not-pressed").toHaveAttribute(
        "aria-pressed",
        "true",
      );
      await page.getByRole("button", { name: "Search", exact: true }).click();
      await expect(
        page.getByText("Palette opened from the shell button.", { exact: true }),
        "shell-palette-ghost-status-missing",
      ).toBeVisible();
      await outlineButton.click();
      await expect(outlineButton, "shell-outline-palette-not-pressed").toHaveAttribute(
        "aria-pressed",
        "true",
      );
      await page.getByRole("button", { name: "Search", exact: true }).click();
      await expect(
        page.getByText("Palette opened from the shell button.", { exact: true }),
        "shell-palette-outline-status-missing",
      ).toBeVisible();

      expectNoCollectedErrors(collected, `litespec-shell-sidebar ${theme}`);
    });
  }

  test("litespec-table-toolbar groups, hides a column, switches density and exports", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-table-toolbar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expectNoHorizontalOverflow(page, "litespec-table-toolbar at 1280px before interaction");

    await page.getByRole("button", { name: /^Group by/ }).click();
    await page.getByRole("menuitemradio", { name: "Category", exact: true }).click();
    await expect(
      page.getByRole("button", { name: "Group by: Category", exact: true }),
      "toolbar-group-state-missing",
    ).toBeVisible();

    await page.getByRole("button", { name: "View", exact: true }).click();
    await page.getByRole("menuitemcheckbox", { name: "Category", exact: true }).click();
    await page.keyboard.press("Escape");
    await expect(
      page.getByRole("columnheader", { name: "Category", exact: true }),
      "toolbar-category-column-still-visible",
    ).toHaveCount(0);

    await page.getByRole("button", { name: "View", exact: true }).click();
    await page.getByRole("menuitemradio", { name: "Compact", exact: true }).click();
    await page.getByRole("button", { name: "View", exact: true }).click();
    await expect(
      page.getByRole("menuitemradio", { name: "Compact", exact: true }),
      "toolbar-compact-density-not-checked",
    ).toHaveAttribute("aria-checked", "true");
    await page.keyboard.press("Escape");

    await page.getByRole("button", { name: "View", exact: true }).click();
    await page.getByRole("menuitemradio", { name: "Comfortable", exact: true }).click();
    await page.getByRole("button", { name: "View", exact: true }).click();
    await expect(
      page.getByRole("menuitemradio", { name: "Comfortable", exact: true }),
      "toolbar-comfortable-density-not-checked",
    ).toHaveAttribute("aria-checked", "true");
    await page.keyboard.press("Escape");

    await page.getByRole("button", { name: "Export CSV", exact: true }).click();
    await expect(
      page.getByText(/Exported the filtered expenses|Export did not start/),
      "toolbar-export-status-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-table-toolbar at 1280px after interaction");

    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-table-toolbar at 390px after interaction");
    expectNoCollectedErrors(collected, "litespec-table-toolbar");
  });

  test("litespec-data-table toggles surface, density, columns, grouping and row click", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-data-table", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const controls = page.getByRole("group", { name: "Table controls", exact: true });
    const ledgerButton = controls.getByRole("button", { name: "Ledger", exact: true });
    const framedButton = controls.getByRole("button", { name: "Framed", exact: true });
    const plainButton = controls.getByRole("button", { name: "Plain", exact: true });
    await expect(ledgerButton, "datatable-ledger-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await framedButton.click();
    await expect(framedButton, "datatable-framed-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await plainButton.click();
    await expect(plainButton, "datatable-plain-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await ledgerButton.click();
    await expect(ledgerButton, "datatable-ledger-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );

    const compactButton = controls.getByRole("button", { name: "Compact", exact: true });
    const defaultDensityButton = controls.getByRole("button", {
      name: "Default density",
      exact: true,
    });
    const comfortableButton = controls.getByRole("button", {
      name: "Comfortable",
      exact: true,
    });
    await compactButton.click();
    await expect(compactButton, "datatable-compact-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await comfortableButton.click();
    await expect(comfortableButton, "datatable-comfortable-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await defaultDensityButton.click();
    await expect(defaultDensityButton, "datatable-default-density-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );

    const itemColumnButton = controls.getByRole("button", { name: /Item: always visible/ });
    await expect(itemColumnButton, "datatable-item-column-not-locked").toBeDisabled();
    // The demo renders three tables; the column toggles drive the first one.
    const sampleTable = page.getByRole("region", { name: "Sample items", exact: true });
    await controls.getByRole("button", { name: "Category: Hide", exact: true }).click();
    await expect(
      sampleTable.getByRole("columnheader", { name: /^Category/ }),
      "datatable-category-column-still-visible",
    ).toHaveCount(0);
    await expect(
      sampleTable.getByRole("columnheader", { name: /^Item/ }),
      "datatable-item-column-hidden",
    ).toBeVisible();
    await controls.getByRole("button", { name: "Category: Show", exact: true }).click();
    await expect(
      sampleTable.getByRole("columnheader", { name: /^Category/ }),
      "datatable-category-column-not-restored",
    ).toBeVisible();

    await sampleTable.getByRole("cell", { name: "Quarterly report", exact: true }).click();
    await expect(
      page.getByText("Opened Quarterly report.", { exact: true }),
      "datatable-row-click-status-missing",
    ).toBeVisible();

    const rowsBefore = await sampleTable.locator("tbody tr").count();
    const groupedButton = controls.getByRole("button", { name: "Grouped", exact: true });
    await groupedButton.click();
    await expect(groupedButton, "datatable-grouped-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    const rowsAfter = await sampleTable.locator("tbody tr").count();
    expect(rowsAfter, "datatable-group-headers-missing").toBeGreaterThan(rowsBefore);
    await expect(
      sampleTable.getByRole("columnheader", { name: /^Item/ }),
      "datatable-item-column-hidden-when-grouped",
    ).toBeVisible();

    expectNoCollectedErrors(collected, "litespec-data-table");
  });

  test("litespec-data-table keeps the status column visible at 390 px and names each row checkbox by its row text", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-data-table", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const sampleTable = page.getByRole("region", { name: "Sample items", exact: true });
    await expect(
      sampleTable.getByRole("columnheader", { name: /^Status/ }),
      "datatable-status-hidden-at-390px",
    ).toBeVisible();
    await expect(
      sampleTable.getByRole("checkbox", { name: "Select row: Quarterly report", exact: true }),
      "datatable-row-checkbox-not-named-by-row",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-data-table status and select");
  });

  test("litespec-list-page draws each state token the address forces, and marks the root with it", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await page.setViewportSize(VIEWPORTS[1]);
    for (const token of ["first-use", "no-results", "loading", "error", "forbidden"] as const) {
      await page.goto(`${previewPath("litespec-list-page", "light", NORMAL_MODE)}&litespec-state=${token}`);
      await expect(
        page.locator("div[data-state]:not([data-slot])"),
        `list-page-state-not-drawn ${token}`,
      ).toHaveAttribute("data-state", token);
    }
    expectNoCollectedErrors(collected, "litespec-list-page forced states");
  });

  test("litespec-list-page draws every row and no pager for a list with no page size", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-list-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const rows = page.locator("tbody tr");
    const pager = page.locator('[data-region="pager"]');
    const toggle = page.getByRole("button", { name: "Every row on one page", exact: true });
    await expect(rows, "list-page-paged-draws-one-page").toHaveCount(5);
    await expect(pager, "list-page-paged-draws-a-pager").toHaveCount(1);
    await toggle.click();
    await expect(rows, "list-page-unpaged-draws-every-row").toHaveCount(8);
    await expect(pager, "list-page-unpaged-draws-a-pager").toHaveCount(0);
    await toggle.click();
    await expect(rows, "list-page-paged-again-draws-one-page").toHaveCount(5);
    await expect(pager, "list-page-paged-again-draws-a-pager").toHaveCount(1);
    expectNoCollectedErrors(collected, "litespec-list-page unpaged");
  });

  test("litespec-list-page links the whole row and keeps the table inside 390 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-list-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await expectNoHorizontalOverflow(page, "litespec-list-page at 390 px");
    const name = page.getByRole("link", { name: "Client lunch", exact: true });
    await expect(name, "list-page-row-name-not-a-link").toBeVisible();
    const row = page.locator("tbody tr").first();
    const box = await row.boundingBox();
    expect(box, "list-page-row-has-no-box").not.toBeNull();
    if (box === null) return;
    await page.mouse.click(box.x + box.width - 12, box.y + box.height / 2);
    await expect(page, "list-page-row-click-did-not-open-the-row").toHaveURL(/#EXP-1000$/);
    expectNoCollectedErrors(collected, "litespec-list-page row link");
  });

  test("litespec-form-page refuses a blank submit, moves focus to the error summary and links each message to its field", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator('[data-command="demo.submit-form"]').click();
    await expect(page.locator('[data-slot="error-summary"]'), "form-summary-not-focused").toBeFocused();
    await expect(
      page.getByRole("link", { name: "Work email is required", exact: true }),
      "form-summary-link-missing",
    ).toBeVisible();
    await page.getByRole("link", { name: "Work email is required", exact: true }).click();
    await expect(page.locator("#field-email"), "form-summary-link-did-not-focus-field").toBeFocused();
    expectNoCollectedErrors(collected, "litespec-form-page blank submit");
  });

  test("litespec-form-page completes by keyboard alone and sends once", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-title").focus();
    await page.keyboard.type("Taxi to the client");
    await page.locator("#field-email").focus();
    await page.keyboard.type("name@example.com");
    await page.locator("#field-amount").focus();
    await page.keyboard.type("12.50");
    await page.locator("#field-agreed").focus();
    await page.keyboard.press("Space");
    await page.locator("#field-priority").focus();
    await page.keyboard.press("Space");
    await page.locator('[data-command="demo.submit-form"]').focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText("Request sent", { exact: false }), "form-keyboard-submit-not-sent").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-page keyboard completion");
  });

  test("litespec-form-page holds the form while it submits and draws the refusal beside the amount", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "submitting", exact: true }).click();
    await expect(
      page.locator('[data-command="demo.submit-form"]'),
      "form-submitting-button-not-held",
    ).toBeDisabled();
    await expect(
      page.locator('[data-command="demo.submit-form"]'),
      "form-submitting-label-missing",
    ).toHaveText("Sending request");
    await page.getByRole("button", { name: "refused", exact: true }).click();
    // The sentence appears in the summary and beside the amount; the check is the one beside the field.
    await expect(
      page.locator('[data-region="field-groups"]').getByText("Requests above EUR 25.00 need a receipt", { exact: false }),
      "form-refusal-missing",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-page submitting and refused");
  });

  test("litespec-form-page asks before leaving only when the draft changed, and leaves on confirm", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const leftText = page.getByText("Left the page.", { exact: true });
    const dialog = page.getByRole("alertdialog");

    // A changed draft asks first: Stay keeps the page, Leave runs the navigation.
    await page.locator("#field-title").fill("Taxi");
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(dialog, "form-guard-did-not-ask-for-a-changed-draft").toBeVisible();
    await dialog.getByRole("button", { name: "Stay on the page", exact: true }).click();
    await expect(dialog, "form-guard-stay-did-not-close").toBeHidden();
    await expect(leftText, "form-guard-stay-navigated").toHaveCount(0);
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await dialog.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(leftText, "form-guard-leave-did-not-proceed").toBeVisible();

    // An unchanged draft leaves at once, with no question. Clearing the draft first keeps the unload warning out of the reload.
    await page.locator("#field-title").fill("");
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(leftText, "form-guard-clean-draft-did-not-leave").toBeVisible();
    await expect(dialog, "form-guard-asked-for-a-clean-draft").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-form-page guard");
  });

  test("litespec-form-page draws no control for a route-bound field and names it in no error", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.locator("#field-request"), "form-route-bound-field-drawn").toHaveCount(0);
    await page.locator('[data-command="demo.submit-form"]').click();
    await expect(
      page.getByRole("link", { name: "Work email is required", exact: true }),
      "form-summary-link-missing",
    ).toBeVisible();
    await expect(page.getByText("Request is required", { exact: true }), "form-route-bound-field-in-summary").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-form-page route-bound field in summary");
  });

  test("litespec-form-page sends with its route-bound field set by the route", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-title").focus();
    await page.keyboard.type("Taxi to the client");
    await page.locator("#field-email").focus();
    await page.keyboard.type("name@example.com");
    await page.locator("#field-amount").focus();
    await page.keyboard.type("12.50");
    await page.locator("#field-agreed").focus();
    await page.keyboard.press("Space");
    await page.locator("#field-priority").focus();
    await page.keyboard.press("Space");
    await page.locator('[data-command="demo.submit-form"]').click();
    await expect(page.getByText("Request sent", { exact: false }), "form-route-bound-submit-blocked").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-page route-bound submit");
  });

  test("litespec-form-page with only its route-bound field draws its header and one submit command, with no field region", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Only the route-bound field", exact: true }).click();
    await expect(page.getByText("Create a request", { exact: true }), "form-route-only-header-missing").toBeVisible();
    await expect(page.locator('[data-region="field-groups"]'), "form-route-only-field-region-drawn").toHaveCount(0);
    await expect(page.locator("form fieldset"), "form-route-only-empty-fieldset-drawn").toHaveCount(0);
    await expect(page.locator('[data-command="demo.submit-form"]'), "form-route-only-submit-count").toHaveCount(1);
    await page.locator('[data-command="demo.submit-form"]').click();
    await expect(page.locator('[data-region="error-summary"]'), "form-route-only-summary-drawn").toHaveCount(0);
    await expect(page.getByText("Request sent", { exact: false }), "form-route-only-submit-blocked").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-page route-only form");
  });

  test("litespec-form-fields draws no control for a route-bound field", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.locator("#field-request"), "form-fields-route-bound-field-drawn").toHaveCount(0);
    await expect(page.locator("#field-title"), "form-fields-other-field-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-fields route-bound field");
  });

  test("litespec-form-fields holds a wall time in a gap as invalid until the time is corrected", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const reminder = page.getByRole("group", { name: "Reminder", exact: true });
    await reminder.getByRole("textbox", { name: "Date", exact: true }).fill("2026-03-29");
    await reminder.getByRole("textbox", { name: "Date", exact: true }).press("Enter");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).fill("02:30");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).press("Enter");
    await expect(
      reminder.getByText("This wall time does not exist in the chosen zone. Choose another time.", { exact: true }),
      "form-fields-gap-message-missing",
    ).toBeVisible();
    await expect(reminder.getByText("Resolves to", { exact: false }), "form-fields-gap-resolved").toHaveCount(0);
    await reminder.getByRole("textbox", { name: "Time", exact: true }).fill("03:30");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).press("Enter");
    await expect(reminder.getByText("Resolves to", { exact: false }), "form-fields-gap-not-corrected").toBeVisible();
    await expect(
      reminder.getByText("This wall time does not exist in the chosen zone. Choose another time.", { exact: true }),
      "form-fields-gap-message-left",
    ).toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-form-fields date-time gap");
  });

  test("litespec-form-fields asks for the choice of a wall time that happens twice", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const reminder = page.getByRole("group", { name: "Reminder", exact: true });
    await reminder.getByRole("textbox", { name: "Date", exact: true }).fill("2026-10-25");
    await reminder.getByRole("textbox", { name: "Date", exact: true }).press("Enter");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).fill("02:30");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).press("Enter");
    await reminder.getByRole("button", { name: "Second time (UTC+01:00)", exact: true }).click();
    await expect(reminder.getByRole("button", { name: "Second time (UTC+01:00)", exact: true }), "form-fields-overlap-choice-open").toHaveCount(0);
    await expect(reminder.getByText("Resolves to", { exact: false }), "form-fields-overlap-not-bound").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-fields date-time overlap");
  });

  test("litespec-form-page refuses a reminder in a gap with its message, and sends nothing", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const reminder = page.getByRole("group", { name: "Reminder", exact: true });
    await reminder.getByRole("textbox", { name: "Date", exact: true }).fill("2026-03-29");
    await reminder.getByRole("textbox", { name: "Date", exact: true }).press("Enter");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).fill("02:30");
    await reminder.getByRole("textbox", { name: "Time", exact: true }).press("Enter");
    await page.getByRole("button", { name: "Send request", exact: true }).click();
    await expect(page.getByText("Reminder is not in the right form", { exact: true }).first(), "form-page-gap-refusal-missing").toBeVisible();
    await expect(page.getByText("Request sent", { exact: false }), "form-page-gap-sent").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-form-page date-time gap");
  });

  test("litespec-form-fields keeps the held file when a refused file is chosen", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const chooser = page.locator('input[type="file"]').first();
    await chooser.setInputFiles({ name: "policy.pdf", mimeType: "application/pdf", buffer: Buffer.from("%PDF-1.4 demo") });
    await expect(page.getByText("policy.pdf", { exact: false }).first(), "form-fields-file-not-held").toBeVisible();
    await chooser.setInputFiles({ name: "photo.png", mimeType: "image/png", buffer: Buffer.from("png demo") });
    await expect(
      page.locator('[data-slot="field-error"]', { hasText: "The selected file must be one of: application/pdf." }),
      "form-fields-file-refusal-missing",
    ).toBeVisible();
    await expect(page.getByText("policy.pdf", { exact: false }).first(), "form-fields-refused-file-replaced").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-fields refused file");
  });

  test("litespec-form-fields adds a line that holds the exact total of two amounts", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Add line", exact: true }).click();
    await page.getByRole("textbox", { name: "Description, line 1", exact: true }).fill("Taxi");
    await page.getByRole("textbox", { name: "Amount, line 1", exact: true }).fill("0.10");
    await page.getByRole("button", { name: "Add line", exact: true }).click();
    await page.getByRole("textbox", { name: "Description, line 2", exact: true }).fill("Parking");
    await page.getByRole("textbox", { name: "Amount, line 2", exact: true }).fill("0.20");
    await expect(page.getByText("0.30", { exact: false }).first(), "form-fields-line-total-not-exact").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-form-fields line total");
  });

  test("litespec-form-page lists an invalid line amount in the error summary", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Add line", exact: true }).click();
    await page.getByRole("textbox", { name: "Description, line 1", exact: true }).fill("Taxi");
    await page.getByRole("textbox", { name: "Quantity, line 1", exact: true }).fill("1");
    await page.getByRole("textbox", { name: "Amount, line 1", exact: true }).fill("x");
    await page.locator('[data-command="demo.submit-form"]').click();
    await expect(
      page.getByRole("link", { name: "Amount, line 1: Enter an amount, such as 12.50", exact: true }),
      "form-page-line-error-missing-from-summary",
    ).toBeVisible();
    await page.getByRole("link", { name: "Amount, line 1: Enter an amount, such as 12.50", exact: true }).click();
    await expect(page.locator("#field-lines-cell-0-2"), "form-page-line-error-link-did-not-focus-cell").toBeFocused();
    expectNoCollectedErrors(collected, "litespec-form-page line error");
  });

  test("litespec-workbench-page swaps the fields and the primary button when a decision is chosen", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-workbench-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const decisionRegion = page.locator('[data-region="decision"]');
    await expect(decisionRegion.locator('[data-command="demo.approve-request"]'), "workbench-approve-not-drawn").toBeVisible();
    await expect(page.getByRole("radio", { name: "Receipt missing", exact: true }), "workbench-reason-drawn-for-approve").toHaveCount(0);
    await page.getByRole("radio", { name: "Refuse", exact: true }).click();
    await expect(decisionRegion.locator('[data-command="demo.approve-request"]'), "workbench-approve-still-drawn").toHaveCount(0);
    await expect(decisionRegion.locator('[data-command="demo.refuse-request"]'), "workbench-refuse-not-drawn").toHaveText("Refuse");
    await expect(page.getByRole("radio", { name: "Receipt missing", exact: true }), "workbench-reason-not-drawn").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-workbench-page decision swap");
  });

  test("litespec-workbench-page keeps a refused draft and draws the refusal beside the field it governs", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-workbench-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("radio", { name: "Refuse", exact: true }).click();
    await page.locator("#field-note").fill("Same lunch, booked twice");
    await page.getByRole("button", { name: "refused", exact: true }).click();
    const decisionRegion = page.locator('[data-region="decision"]');
    await expect(
      decisionRegion.getByText("A request over EUR 25.00 needs its receipt", { exact: false }).first(),
      "workbench-refusal-missing",
    ).toBeVisible();
    await expect(page.locator("#field-note"), "workbench-refused-draft-lost").toHaveValue("Same lunch, booked twice");
    expectNoCollectedErrors(collected, "litespec-workbench-page refused draft");
  });

  test("litespec-workbench-page asks before a decision with no fields runs, and runs it on confirm", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-workbench-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const dialog = page.getByRole("alertdialog");
    const sent = page.getByText("Decision sent: demo.reopen-request", { exact: false });
    await page.getByRole("radio", { name: "Reopen", exact: true }).click();
    await page.locator('[data-command="demo.reopen-request"]').click();
    await expect(dialog, "workbench-confirm-not-asked").toBeVisible();
    await dialog.getByRole("button", { name: "Keep it closed", exact: true }).click();
    await expect(dialog, "workbench-cancel-did-not-close").toBeHidden();
    await expect(sent, "workbench-cancel-sent-the-decision").toHaveCount(0);
    await page.locator('[data-command="demo.reopen-request"]').click();
    await dialog.getByRole("button", { name: "Reopen", exact: true }).click();
    await expect(sent, "workbench-confirm-did-not-send").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-workbench-page confirmed decision");
  });

  test("litespec-workbench-page puts the decision after the evidence on a phone and beside it on a desktop", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-workbench-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const panes = await page.locator('[data-region="panes"]').boundingBox();
    const decision = await page.locator('[data-region="decision"]').boundingBox();
    expect(panes, "workbench-panes-has-no-box-at-390").not.toBeNull();
    expect(decision, "workbench-decision-has-no-box-at-390").not.toBeNull();
    if (panes === null || decision === null) return;
    expect(decision.y, "workbench-decision-not-after-evidence-at-390").toBeGreaterThanOrEqual(panes.y + panes.height - 1);
    await expectNoHorizontalOverflow(page, "litespec-workbench-page at 390 px");

    await page.setViewportSize(VIEWPORTS[2]);
    const wide = await page.locator('[data-region="panes"]').boundingBox();
    const beside = await page.locator('[data-region="decision"]').boundingBox();
    expect(wide, "workbench-panes-has-no-box-at-1280").not.toBeNull();
    expect(beside, "workbench-decision-has-no-box-at-1280").not.toBeNull();
    if (wide === null || beside === null) return;
    expect(beside.x, "workbench-decision-not-beside-evidence-at-1280").toBeGreaterThanOrEqual(wide.x + wide.width - 1);
    await expectNoHorizontalOverflow(page, "litespec-workbench-page at 1280 px");
    expectNoCollectedErrors(collected, "litespec-workbench-page evidence and decision");
  });

  test("litespec-workbench-page draws the matcher in the content region and counts an accepted match", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-workbench-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Matcher", exact: true }).click();
    await expect(page.getByRole("group", { name: "Statement lines and expense entries" }), "workbench-matcher-not-drawn").toBeVisible();
    await expect(page.getByText("Request ID", { exact: true }), "workbench-facts-still-drawn-with-workspace").toHaveCount(0);
    await page.getByRole("button", { name: "Card payment Lisbon lunch" }).click();
    await page.getByRole("button", { name: "Accept suggestion", exact: true }).click();
    await expect(page.getByText("1 lines matched", { exact: true }), "workbench-accept-not-counted").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-workbench-page matcher workspace");
  });

  test("litespec-workbench-page completes a refusal by keyboard alone and sends once", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-workbench-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("radio", { name: "Refuse", exact: true }).focus();
    await page.keyboard.press("Space");
    await page.locator("#field-reason").focus();
    await page.keyboard.press("Space");
    await page.locator("#field-note").focus();
    await page.keyboard.type("Same lunch, booked twice");
    await page.locator('[data-command="demo.refuse-request"]').focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText("Decision sent: demo.refuse-request", { exact: false }), "workbench-keyboard-refusal-not-sent").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-workbench-page keyboard completion");
  });

  test("litespec-form-fields fills every control kind by keyboard alone and keeps each value", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-title").focus();
    await page.keyboard.type("Taxi to the client");
    await page.locator("#field-email").focus();
    await page.keyboard.type("name@example.com");
    await page.locator("#field-amount").focus();
    await page.keyboard.type("12.50");
    await page.locator("#field-price").focus();
    await page.keyboard.type("12.50");
    await page.locator("#field-price-currency").focus();
    await page.keyboard.type("EUR");
    await page.locator("#field-agreed").focus();
    await page.keyboard.press("Space");
    await page.locator("#field-priority").focus();
    await page.keyboard.press("Space");
    await page.locator("#field-region").focus();
    await page.keyboard.press("ArrowDown");
    await page.locator("#field-channels").focus();
    await page.keyboard.press("Space");
    await page.locator('[id="field-address.city"]').focus();
    await page.keyboard.type("Leeds");
    // A reference with no options from the route is a typed identifier, not an empty list.
    await page.locator("#field-receipt").focus();
    await page.keyboard.type("RCPT-7");
    await page.locator("#field-duration").focus();
    await page.keyboard.type("PT2H");
    // A datetime-local input takes its value whole; keys typed into its segments do not form one.
    await page.locator("#field-sentAt").fill("2026-01-15T09:30");

    await expect(page.locator("#field-title"), "form-fields-text-value-lost").toHaveValue("Taxi to the client");
    await expect(page.locator("#field-email"), "form-fields-email-value-lost").toHaveValue("name@example.com");
    await expect(page.locator("#field-agreed"), "form-fields-checkbox-not-ticked").toBeChecked();
    await expect(page.locator("#field-priority"), "form-fields-radio-not-chosen").toBeChecked();
    await expect(page.locator("#field-region"), "form-fields-select-not-chosen").toHaveValue("north");
    await expect(page.locator("#field-channels"), "form-fields-checkbox-group-not-ticked").toBeChecked();
    await expect(page.locator('[id="field-address.city"]'), "form-fields-nested-value-lost").toHaveValue("Leeds");
    await expect(page.locator("#field-receipt"), "form-fields-reference-without-options-not-typed").toHaveValue("RCPT-7");
    await expect(page.locator("#field-sentAt"), "form-fields-date-time-value-lost").toHaveValue("2026-01-15T09:30");
    expectNoCollectedErrors(collected, "litespec-form-fields keyboard fill");
  });

  test("litespec-form-fields links each message to its control and flags only the fields that have one", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const email = page.locator("#field-email");
    await expect(email, "form-fields-error-not-flagged").toHaveAttribute("aria-invalid", "true");
    await expect(email, "form-fields-error-not-described").toHaveAttribute(
      "aria-describedby",
      /field-email-error/,
    );
    await expect(page.getByText("Work email is not valid", { exact: true }), "form-fields-error-text-missing").toBeVisible();

    // A field with no message is not flagged, so the error does not spread to its neighbours.
    await expect(page.locator("#field-title"), "form-fields-clean-field-flagged").not.toHaveAttribute(
      "aria-invalid",
      "true",
    );
    expectNoCollectedErrors(collected, "litespec-form-fields messages");
  });

  test("litespec-form-fields reveals a secret field on its toggle, keeps the value and exposes aria-pressed", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const passphrase = page.locator("#field-passphrase");
    await passphrase.fill("correct horse");
    await expect(passphrase, "form-fields-secret-not-hidden").toHaveAttribute("type", "password");
    const show = page.getByRole("button", { name: "Show passphrase", exact: true });
    await expect(show, "form-fields-reveal-not-pressed").toHaveAttribute("aria-pressed", "false");
    await show.click();
    const hide = page.getByRole("button", { name: "Hide passphrase", exact: true });
    await expect(hide, "form-fields-reveal-focus-lost").toBeFocused();
    await expect(passphrase, "form-fields-secret-not-revealed").toHaveAttribute("type", "text");
    await expect(passphrase, "form-fields-reveal-lost-value").toHaveValue("correct horse");
    await expect(hide, "form-fields-hide-not-pressed").toHaveAttribute("aria-pressed", "true");
    await hide.click();
    await expect(passphrase, "form-fields-secret-not-hidden-again").toHaveAttribute("type", "password");
    expectNoCollectedErrors(collected, "litespec-form-fields reveal");
  });

  test("litespec-form-fields passes an autocomplete value to its input and none to a field without one", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-form-fields", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.locator("#field-passphrase"), "form-fields-autocomplete-missing").toHaveAttribute(
      "autocomplete",
      "new-password",
    );
    await expect(page.locator("#field-email"), "form-fields-email-autocomplete-missing").toHaveAttribute(
      "autocomplete",
      "email",
    );
    await expect(page.locator("#field-title"), "form-fields-autocomplete-invented").not.toHaveAttribute("autocomplete");
    expectNoCollectedErrors(collected, "litespec-form-fields autocomplete");
  });

  test("litespec-unsaved-changes-guard asks only when changed, Stay keeps the page, Leave proceeds, and the unload warning follows the draft", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-unsaved-changes-guard", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const leftText = page.getByText("Left the page.", { exact: true });
    const dialog = page.getByRole("alertdialog");
    const unload = () =>
      page.evaluate(() => {
        const event = new Event("beforeunload", { cancelable: true });
        window.dispatchEvent(event);
        return event.defaultPrevented;
      });

    // An unchanged draft leaves at once, with no question and no unload warning.
    await expect.poll(unload, "guard-unload-warned-while-unchanged").toBe(false);
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(leftText, "guard-clean-did-not-leave").toBeVisible();
    await expect(dialog, "guard-asked-for-a-clean-draft").toHaveCount(0);

    // A changed draft asks first and warns on unload: Stay keeps the page, Leave runs the navigation.
    await page.getByRole("button", { name: "Unchanged", exact: true }).click();
    await expect.poll(unload, "guard-unload-not-warned-while-changed").toBe(true);
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(dialog, "guard-did-not-ask-for-a-changed-draft").toBeVisible();
    await dialog.getByRole("button", { name: "Stay on the page", exact: true }).click();
    await expect(dialog, "guard-stay-did-not-close").toBeHidden();
    await expect(page.getByRole("button", { name: "Changed", exact: true }), "guard-stay-changed-the-draft").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-unsaved-changes-guard stay");
  });

  test("litespec-unsaved-changes-guard runs the navigation on Leave and stops the unload warning once the draft is unchanged", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-unsaved-changes-guard", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    const leftText = page.getByText("Left the page.", { exact: true });
    const dialog = page.getByRole("alertdialog");
    await page.getByRole("button", { name: "Unchanged", exact: true }).click();
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await dialog.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(leftText, "guard-leave-did-not-proceed").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-unsaved-changes-guard at 390 px");
    expectNoCollectedErrors(collected, "litespec-unsaved-changes-guard leave");
  });

  test("litespec-error-summary takes focus when it appears and each link focuses its field", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-error-summary", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await page.getByRole("button", { name: "Show the summary", exact: true }).click();
    await expect(page.locator('[data-slot="error-summary"]'), "error-summary-not-focused").toBeFocused();
    await page.getByRole("link", { name: "Enter a name", exact: true }).click();
    await expect(page.locator("#demo-name"), "error-summary-link-did-not-focus-field").toBeFocused();
    await expect(
      page.getByRole("link", { name: "The request could not be sent. Try again later.", exact: true }),
      "error-summary-plain-entry-is-a-link",
    ).toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-error-summary focus and links");
  });

  test("litespec-data-table announces its error state through role alert", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-data-table", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page
      .getByRole("group", { name: "Table controls", exact: true })
      .getByRole("button", { name: "Error", exact: true })
      .click();
    await expect(
      page.getByRole("alert").filter({ hasText: "Items could not be loaded." }),
      "datatable-error-not-announced",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-data-table error");
  });

  test("litespec-data-table shows row actions inline for one and two actions and as a menu for three", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-data-table", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The demo renders three tables: two distinct actions, one action, and three actions.
    const twoActionTable = page.getByRole("region", { name: "Sample items", exact: true });
    const oneActionTable = page.getByRole("region", {
      name: "Items with one row action",
      exact: true,
    });
    const threeActionTable = page.getByRole("region", {
      name: "Items with three row actions",
      exact: true,
    });

    await expect(
      twoActionTable.getByRole("button", { name: "Row actions: Quarterly report", exact: true }),
      "datatable-menu-in-two-action-table",
    ).toHaveCount(0);
    await expect(
      twoActionTable
        .getByRole("row", { name: /Quarterly report/ })
        .getByRole("button", { name: "Open", exact: true }),
      "datatable-open-not-inline-for-two-actions",
    ).toBeVisible();

    const rowMenu = threeActionTable.getByRole("button", {
      name: "Row actions: Quarterly report",
      exact: true,
    });
    await expect(rowMenu, "datatable-menu-trigger-missing").toBeVisible();
    await expect(
      threeActionTable
        .getByRole("row", { name: /Quarterly report/ })
        .getByRole("button", { name: "Open", exact: true }),
      "datatable-open-inline-in-menu-mode",
    ).toHaveCount(0);
    await rowMenu.click();
    await expect(page.getByRole("menuitem", { name: "Archive", exact: true })).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(rowMenu, "datatable-menu-focus-not-returned").toBeFocused();

    await oneActionTable
      .getByRole("row", { name: /Quarterly report/ })
      .getByRole("button", { name: "Open", exact: true })
      .click();
    await expect(
      page.getByText("Opened Quarterly report.", { exact: true }),
      "datatable-inline-action-status-missing",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-data-table row actions");
  });

  test("litespec-chart-card switches chart type, period and table view", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-chart-card", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const chartTypeGroup = page.getByRole("group", { name: "Chart type" }).first();
    const barButton = chartTypeGroup.getByRole("radio", { name: "Bar", exact: true });
    const lineButton = chartTypeGroup.getByRole("radio", { name: "Line", exact: true });
    await expect(barButton, "chart-bar-not-checked").toHaveAttribute("aria-checked", "true");
    await lineButton.click();
    await expect(lineButton, "chart-line-not-checked").toHaveAttribute("aria-checked", "true");
    await expect(barButton, "chart-bar-still-checked").toHaveAttribute("aria-checked", "false");
    await barButton.click();
    await expect(barButton, "chart-bar-not-re-checked").toHaveAttribute("aria-checked", "true");

    const periodGroup = page.getByRole("group", { name: "Period" });
    const threeMonthsButton = periodGroup.getByRole("button", {
      name: "3 months",
      exact: true,
    });
    const sixMonthsButton = periodGroup.getByRole("button", {
      name: "6 months",
      exact: true,
    });
    await expect(sixMonthsButton, "chart-six-months-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await threeMonthsButton.click();
    await expect(threeMonthsButton, "chart-three-months-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await sixMonthsButton.click();
    await expect(sixMonthsButton, "chart-six-months-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );

    await page.getByRole("radio", { name: "Table view", exact: true }).first().click();
    await expect(page.getByRole("table").first(), "chart-table-view-missing").toBeVisible();
    await expect(
      page.getByRole("columnheader", { name: /Month/ }).first(),
      "chart-table-month-header-missing",
    ).toBeVisible();
    await page.getByRole("radio", { name: "Chart view", exact: true }).first().click();
    await expect(
      page.getByRole("radio", { name: "Table view", exact: true }).first(),
      "chart-chart-view-not-restored",
    ).toBeVisible();
    await expect(page.locator("svg").first(), "chart-svg-missing-after-toggle").toBeVisible();

    expectNoCollectedErrors(collected, "litespec-chart-card");
  });

  test("litespec-chart-recipes time series table lists every period and shows a gap as no value", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-time-series-chart", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page
      .getByRole("group", { name: "Chart or table" })
      .first()
      .getByRole("radio", { name: "Table", exact: true })
      .click();
    const region = page.getByRole("region", { name: "Reimbursed totals per month" });
    await expect(region.getByRole("row"), "time-series-table-not-every-period").toHaveCount(13);
    await expect(region.getByRole("row").filter({ hasText: "Jun" }), "time-series-gap-row-missing").toContainText("-");
    await expectNoHorizontalOverflow(page, "litespec-time-series-chart table at 1280 px");
    expectNoCollectedErrors(collected, "litespec-time-series-chart table");
  });

  test("litespec-chart-recipes time series stress case lists all four hundred days as table rows", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-time-series-chart", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await page
      .getByRole("group", { name: "Chart or table" })
      .nth(2)
      .getByRole("radio", { name: "Table", exact: true })
      .click();
    const region = page.getByRole("region", {
      name: "Daily reimbursements over four hundred days with a long title to stress the card",
    });
    await expect(region.getByRole("row"), "time-series-stress-rows-not-four-hundred-one").toHaveCount(401);
    await expectNoHorizontalOverflow(page, "litespec-time-series-chart stress at 390 px");
    expectNoCollectedErrors(collected, "litespec-time-series-chart stress");
  });

  test("litespec-chart-recipes funnel prints each rate as the integer rule gives it at the boundaries", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-funnel-chart", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // 20 of 30 is 66.67 percent, which rounds to 67; 20 of 40 is 50; a zero stage is 0.
    await expect(page.getByText("67% of previous", { exact: true }), "funnel-rounding-not-half-up").toBeVisible();
    await expect(page.getByText("50% of first", { exact: true }), "funnel-first-share-wrong").toBeVisible();
    await expect(page.getByText("0% of first", { exact: true }), "funnel-zero-stage-not-zero").toBeVisible();
    // A zero first stage has no base, so its rates read as the no-rate text.
    await expect(page.getByText("No rate of first", { exact: true }).first(), "funnel-zero-base-has-a-rate").toBeVisible();
    // A stage that keeps every record is one hundred percent.
    await expect(page.getByText("100% of previous", { exact: true }).first(), "funnel-hundred-percent-missing").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-funnel-chart at 1280 px");
    expectNoCollectedErrors(collected, "litespec-funnel-chart rates");
  });

  test("litespec-chart-recipes funnel stress case wraps long stage names at 390 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-funnel-chart", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await expect(
      page.getByText("Checked by the approver against the policy limits for the trip and its line items", { exact: true }),
      "funnel-long-stage-name-missing",
    ).toBeVisible();
    await expect(page.getByText("9,913", { exact: true }), "funnel-large-count-missing").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-funnel-chart stress at 390 px");
    expectNoCollectedErrors(collected, "litespec-funnel-chart stress");
  });

  test("litespec-chart-recipes sparkline names its first value, last value and direction, and draws the edge cases", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-sparkline", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.getByRole("img", { name: "First 12, last 26, rising", exact: true }).first(), "sparkline-rising-name-wrong").toBeVisible();
    await expect(page.getByRole("img", { name: "First 40, last 18, falling", exact: true }).first(), "sparkline-falling-name-wrong").toBeVisible();
    await expect(page.getByRole("img", { name: "First 5, last 5, flat", exact: true }).first(), "sparkline-constant-name-wrong").toBeVisible();
    await expect(page.getByRole("img", { name: "First 7, last 7, flat", exact: true }).first(), "sparkline-one-point-name-wrong").toBeVisible();
    await expect(page.getByText("No data", { exact: true }), "sparkline-empty-label-missing").toBeVisible();
    await expect(page.getByText("26", { exact: true }).first(), "sparkline-last-value-not-printed").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-sparkline at 1280 px");
    expectNoCollectedErrors(collected, "litespec-sparkline edge cases");
  });

  test("litespec-chart-recipes sparkline in a table cell does not widen the table at 390 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-sparkline", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    const widened = await page
      .getByRole("region", { name: "Trend per category" })
      .evaluate((region) => region.scrollWidth - region.clientWidth);
    // The table scrolls inside its own region; the sparkline must not make the region wider than its content by more than the scroll allowance.
    expect(widened, "sparkline-table-cell-widens-the-table").toBeLessThanOrEqual(0);
    await expect(
      page.getByRole("img", { name: "First 3, last 12, rising", exact: true }),
      "sparkline-stress-row-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-sparkline table at 390 px");
    expectNoCollectedErrors(collected, "litespec-sparkline table");
  });

  test("litespec-metric-strip shows a badge-only KPI and closes help with Escape", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-metric-strip", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    await expect(page.getByText("Badge as the value", { exact: true })).toBeVisible();
    await expect(
      page.getByText("Due Friday", { exact: true }),
      "metric-badge-only-value-missing",
    ).toBeVisible();
    await expect(
      page.getByText("All synced", { exact: true }),
      "metric-badge-only-status-missing",
    ).toBeVisible();
    await expect(
      page.getByText("Expense report deadline", { exact: true }).first(),
      "metric-badge-only-label-missing",
    ).toBeVisible();

    const helpBody = page.getByText("Projects with at least one open task.", { exact: true }).first();
    await page.getByRole("button", { name: "Explain Active projects", exact: true }).first().click();
    await expect(helpBody, "metric-help-popover-not-open").toBeVisible();
    await page.keyboard.press("Escape");
    await expect(helpBody, "metric-help-popover-not-closed-by-escape").toBeHidden();

    expectNoCollectedErrors(collected, "litespec-metric-strip");
  });

  test("litespec-shell-sidebar tinted attention badge passes axe in light and dark", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    for (const theme of ["light", "dark"] as const) {
      await gotoPreview(page, "litespec-shell-sidebar", {
        theme,
        stress: false,
        viewport: VIEWPORTS[2],
      });
      const tintedBadge = page.locator('[class*="text-status-destructive-fg"]', {
        hasText: "3",
      });
      await expect(tintedBadge, `shell-tinted-attention-badge-missing at ${theme}`).toBeVisible();
      await expect(tintedBadge, `shell-tinted-attention-badge-count at ${theme}`).toHaveText("3");
      await expect(
        page.getByRole("link", { name: "Registry App", exact: true }),
        `shell-brand-row-missing at ${theme}`,
      ).toBeVisible();
      await expectNoBlockingViolations(page, `litespec-shell-sidebar tinted badge ${theme}`);
    }
    expectNoCollectedErrors(collected, "litespec-shell-sidebar tinted badge");
  });

  test("litespec-data-table prints its rows whole, without the selection checkboxes", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-data-table", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const checkbox = page.getByRole("checkbox").first();
    await expect(checkbox, "print-table-checkbox-missing-on-screen").toBeVisible();
    await page.emulateMedia({ media: "print" });
    await expect(checkbox, "print-table-checkbox-still-drawn").toBeHidden();
    await expect(
      page.getByRole("table", { name: "Sample items", exact: true }),
      "print-table-missing",
    ).toBeVisible();
    const region = page.getByRole("region", { name: "Sample items", exact: true });
    const fits = await region.evaluate((node) => node.scrollWidth <= node.clientWidth);
    expect(fits, "print-table-region-clipped").toBe(true);
    await expectNoHorizontalOverflow(page, "litespec-data-table print");
    await page.screenshot({ path: test.info().outputPath("print-data-table.png"), fullPage: true });
    expectNoCollectedErrors(collected, "litespec-data-table print");
  });

  test("litespec-report-tree prints the tree whole, without the drill links and with static first cells", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Expand Travel", exact: true }).click();
    const drill = page.getByText("Transactions", { exact: true }).first();
    await expect(drill, "print-tree-drill-missing-on-screen").toBeVisible();
    await page.emulateMedia({ media: "print" });
    await expect(drill, "print-tree-drill-still-drawn").toBeHidden();
    const region = page
      .getByRole("region", { name: "Expense report by category", exact: true })
      .first();
    await expect(region, "print-tree-region-missing").toBeVisible();
    const position = await region
      .getByRole("rowheader")
      .first()
      .evaluate((node) => getComputedStyle(node).position);
    expect(position, "print-tree-first-cell-sticky").toBe("static");
    const fits = await region.evaluate((node) => node.scrollWidth <= node.clientWidth);
    expect(fits, "print-tree-region-clipped").toBe(true);
    await page.screenshot({ path: test.info().outputPath("print-report-tree.png"), fullPage: true });
    expectNoCollectedErrors(collected, "litespec-report-tree print");
  });

  test("litespec-page-frame prints the title and body, without the header commands", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-page-frame", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const command = page.getByRole("button", { name: "New item", exact: true });
    await expect(command, "print-frame-command-missing-on-screen").toBeVisible();
    await page.emulateMedia({ media: "print" });
    await expect(command, "print-frame-command-still-drawn").toBeHidden();
    await expect(
      page.getByRole("heading", { name: "Project Overview", exact: true }),
      "print-frame-title-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-page-frame print");
    await page.screenshot({ path: test.info().outputPath("print-page-frame.png"), fullPage: true });
    expectNoCollectedErrors(collected, "litespec-page-frame print");
  });

  test("litespec-page-frame sets the document title from the title, and a documentTitle replaces it", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-page-frame", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page, "frame-document-title-is-not-the-page-title").toHaveTitle("Project Overview");
    await page.getByRole("button", { name: "Own tab title", exact: true }).click();
    await expect(page, "frame-document-title-ignores-documentTitle").toHaveTitle("Projects - Workspace");
    await expect(
      page.getByRole("heading", { name: "Project Overview", exact: true }),
      "frame-h1-changed-with-documentTitle",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-page-frame document title");
  });

  test("litespec-shell-sidebar prints the content without the sidebar", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-shell-sidebar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const link = page.getByRole("link", { name: "Documents", exact: true }).first();
    await expect(link, "print-shell-sidebar-link-missing-on-screen").toBeVisible();
    await page.emulateMedia({ media: "print" });
    await expect(link, "print-shell-sidebar-still-drawn").toBeHidden();
    await expect(page.getByRole("main"), "print-shell-main-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-shell-sidebar print");
  });

  test("litespec-metric-strip prints its figures without the help buttons", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-metric-strip", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const help = page.getByRole("button", { name: "Explain Active projects", exact: true }).first();
    await expect(help, "print-metric-help-missing-on-screen").toBeVisible();
    await page.emulateMedia({ media: "print" });
    await expect(help, "print-metric-help-still-drawn").toBeHidden();
    await expect(
      page.getByText("Active projects", { exact: true }).first(),
      "print-metric-label-missing",
    ).toBeVisible();
    await page.screenshot({ path: test.info().outputPath("print-metric-strip.png"), fullPage: true });
    expectNoCollectedErrors(collected, "litespec-metric-strip print");
  });

  test("litespec-metric-strip keeps each figure's help in a narrow container", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    for (const viewport of [VIEWPORTS[2], VIEWPORTS[0]] as const) {
      const where = `litespec-metric-strip narrow at ${viewport.width}px`;
      await gotoPreview(page, "litespec-metric-strip", { theme: "light", stress: false, viewport });
      await expect(
        page.getByText("Narrow container: the grid reflows by minimum width", { exact: true }),
        `metric-narrow-heading-missing at ${where}`,
      ).toBeVisible();
      await expect(
        page.getByRole("button", { name: "About Active projects", exact: true }).last(),
        `metric-narrow-explain-missing at ${where}`,
      ).toBeVisible();
      await expectNoHorizontalOverflow(page, where);
    }
    expectNoCollectedErrors(collected, "litespec-metric-strip narrow");
  });

  test("litespec-queue-list switches sections through its tabs at phone and desktop widths", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    for (const viewport of [VIEWPORTS[2], VIEWPORTS[0]] as const) {
      const where = `litespec-queue-list at ${viewport.width}px`;
      await gotoPreview(page, "litespec-queue-list", { theme: "light", stress: false, viewport });
      const needsReview = page.getByRole("tab", { name: /^Needs review/ });
      const completed = page.getByRole("tab", { name: /^Completed/ });
      await expect(needsReview, `queue-tab-missing at ${where}`).toBeVisible();
      await completed.click();
      await expect(completed, `queue-completed-not-selected at ${where}`).toHaveAttribute(
        "aria-selected",
        "true",
      );
      await expect(needsReview, `queue-needs-review-still-selected at ${where}`).toHaveAttribute(
        "aria-selected",
        "false",
      );
      await expectNoHorizontalOverflow(page, where);
      await expectNoBlockingViolations(page, where);
    }
    expectNoCollectedErrors(collected, "litespec-queue-list tabs");
  });

  test("litespec-queue-list draws a lone section as a captioned group with no tab to switch", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-queue-list", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const lone = page.getByRole("group", { name: "Waiting for a decision" });
    await expect(lone, "queue-lone-section-group-missing").toBeVisible();
    await expect(lone.getByText("Office supplies expense report"), "queue-lone-section-items-missing").toBeVisible();
    await expect(
      page.getByRole("tab", { name: /^Waiting for a decision/ }),
      "queue-lone-section-drawn-as-tab",
    ).toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-queue-list lone section");
  });

  test("litespec-table-toolbar opens and closes secondary filters", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-table-toolbar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const moreFilters = page.getByRole("button", { name: "More filters", exact: true });
    await expect(moreFilters, "toolbar-secondary-initially-open").toHaveAttribute(
      "aria-expanded",
      "false",
    );
    await expect(
      page.getByRole("combobox", { name: "Submitted by", exact: true }),
      "toolbar-secondary-owner-hidden-initially",
    ).toBeHidden();

    await moreFilters.click();
    await expect(moreFilters, "toolbar-secondary-not-open").toHaveAttribute(
      "aria-expanded",
      "true",
    );
    await expect(
      page.getByRole("combobox", { name: "Submitted by", exact: true }),
      "toolbar-secondary-owner-missing",
    ).toBeVisible();

    await moreFilters.click();
    await expect(moreFilters, "toolbar-secondary-not-closed").toHaveAttribute(
      "aria-expanded",
      "false",
    );
    await expect(
      page.getByRole("combobox", { name: "Submitted by", exact: true }),
      "toolbar-secondary-owner-still-visible",
    ).toBeHidden();
    await expectNoBlockingViolations(page, "litespec-table-toolbar secondary filters");

    expectNoCollectedErrors(collected, "litespec-table-toolbar secondary filters");
  });

  test("litespec-table-toolbar applies the amount range only on Apply", async ({ page }) => {
    await gotoPreview(page, "litespec-table-toolbar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const amountTrigger = page.getByRole("button", { name: /^Amount/ }).first();
    await amountTrigger.click();
    await page.getByRole("textbox", { name: "Min", exact: true }).fill("500");
    await expect(
      amountTrigger,
      "toolbar-range-applied-before-apply",
    ).not.toContainText("500");

    await page.getByRole("button", { name: "Apply", exact: true }).click();
    await expect(amountTrigger, "toolbar-range-not-applied-on-apply").toContainText("500");
  });

  test("litespec-table-toolbar groups the whole filtered set", async ({ page }) => {
    await gotoPreview(page, "litespec-table-toolbar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The demo opens on the Approved status, which holds 6 of the 24 expenses.
    await page.getByRole("button", { name: /^Group by/ }).click();
    await page.getByRole("menuitemradio", { name: "Category", exact: true }).click();
    const groupHeaders = page.getByRole("row").filter({ hasText: /expenses?,?/ });
    await expect(groupHeaders.first(), "toolbar-group-headers-missing").toBeVisible();
    const counts = await groupHeaders.allTextContents();
    const total = counts.reduce((sum, text) => {
      const match = /(\d+)\s+expenses?/.exec(text);
      return sum + (match === null ? 0 : Number(match[1]));
    }, 0);
    expect(total, "toolbar-group-not-over-whole-set").toBe(6);
  });

  test("litespec-detail-page draws each state the address forces and ignores a state it does not draw", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await page.setViewportSize(VIEWPORTS[1]);
    for (const token of ["loading", "not-found", "forbidden", "error", "refused"] as const) {
      await page.goto(`${previewPath("litespec-detail-page", "light", NORMAL_MODE)}&litespec-state=${token}`);
      await expect(
        page.locator("div[data-state]:not([data-slot])"),
        `detail-page-state-not-drawn ${token}`,
      ).toHaveAttribute("data-state", token);
    }
    await page.goto(`${previewPath("litespec-detail-page", "light", NORMAL_MODE)}&litespec-state=first-use`);
    await expect(
      page.locator("div[data-state]:not([data-slot])"),
      "detail-page-undrawn-state-was-forced",
    ).toHaveAttribute("data-state", "ready");
    expectNoCollectedErrors(collected, "litespec-detail-page forced states");
  });

  test("litespec-list-page, litespec-report-page and litespec-workbench-page run the retry of their error state", async ({ page }) => {
    const collected = collectPageErrors(page);
    await page.setViewportSize(VIEWPORTS[1]);
    await page.goto(`${previewPath("litespec-list-page", "light", NORMAL_MODE)}&litespec-state=error`);
    await page.getByRole("button", { name: "Try again", exact: true }).click();
    await expect(page.getByText("Retried the list from the error state.", { exact: true }), "list-page-retry-did-not-run").toBeVisible();
    await page.goto(`${previewPath("litespec-report-page", "light", NORMAL_MODE)}&litespec-state=error`);
    await page.getByRole("button", { name: "Try again", exact: true }).click();
    await expect(page.getByText("Retried 1 times.", { exact: false }), "report-page-retry-did-not-run").toBeVisible();
    await page.goto(`${previewPath("litespec-workbench-page", "light", NORMAL_MODE)}&litespec-state=error`);
    await page.getByRole("button", { name: "Try again", exact: true }).click();
    await expect(page.getByText("Retried the record from the error state.", { exact: true }), "workbench-page-retry-did-not-run").toBeVisible();
    expectNoCollectedErrors(collected, "list and report page retry");
  });

  test("litespec-detail-page shows the list or the record one at a time on a phone and both side by side on a desktop", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-detail-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await page.getByRole("button", { name: "Master pane", exact: true }).click();
    const listRow = page.getByRole("button", { name: "Train to Porto", exact: true });
    const record = page.getByRole("heading", { level: 2, name: "Train to Porto", exact: true });
    await expect(listRow, "detail-master-list-hidden-at-390px").toBeVisible();
    await expect(record, "detail-record-shown-beside-list-at-390px").toBeHidden();
    await listRow.click();
    await expect(listRow, "detail-list-still-shown-after-select-at-390px").toBeHidden();
    await expect(record, "detail-record-hidden-after-select-at-390px").toBeVisible();
    await page.getByRole("button", { name: "Back to list", exact: true }).click();
    await expect(listRow, "detail-list-not-back-at-390px").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-detail-page master pane at 390px");
    await page.setViewportSize(VIEWPORTS[2]);
    await expect(listRow, "detail-list-hidden-at-1280px").toBeVisible();
    await expect(record, "detail-record-hidden-at-1280px").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-detail-page master pane at 1280px");
    expectNoCollectedErrors(collected, "litespec-detail-page master pane");
  });

  test("litespec-detail-page runs its one command zone and keeps no overflow at 1280 px or 390 px", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-detail-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Approve", exact: true }).click();
    await expect(
      page.getByText("Approved in this demo.", { exact: true }),
      "detail-approve-status-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-detail-page at 1280px");

    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-detail-page at 390px");
    await expectNoBlockingViolations(page, "litespec-detail-page at 390px");
    expectNoCollectedErrors(collected, "litespec-detail-page");
  });

  test("litespec-action-banner-strip toggles Compact mode at desktop and phone widths", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-action-banner-strip", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const compactButton = page.getByRole("button", { name: "Compact", exact: true });
    await expect(compactButton, "banner-compact-not-released").toHaveAttribute(
      "aria-pressed",
      "false",
    );
    await compactButton.click();
    await expect(compactButton, "banner-compact-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(
      page.getByText("Quarterly expense report needs review", { exact: true }).first(),
      "banner-title-missing-in-compact-mode",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-action-banner-strip at 1280px compact");

    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-action-banner-strip at 390px compact");
    await compactButton.click();
    await expect(compactButton, "banner-compact-not-released-at-390px").toHaveAttribute(
      "aria-pressed",
      "false",
    );
    await expectNoHorizontalOverflow(page, "litespec-action-banner-strip at 390px default");

    expectNoCollectedErrors(collected, "litespec-action-banner-strip");
  });

  test("litespec-home-page switches the reporting period and draws each state the address forces", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-home-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const periodGroup = page.getByRole("group", { name: "Reporting period" });
    const quarterButton = periodGroup.getByRole("button", { name: "This quarter", exact: true });
    await quarterButton.click();
    await expect(quarterButton, "home-page-quarter-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expectNoHorizontalOverflow(page, "litespec-home-page at 1280px quarter");

    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-home-page at 390px");
    await expectNoBlockingViolations(page, "litespec-home-page at 390px");

    for (const token of ["loading", "empty", "error", "forbidden"] as const) {
      await page.goto(`${previewPath("litespec-home-page", "light", NORMAL_MODE)}&litespec-state=${token}`);
      await expect(
        page.locator("div[data-state]:not([data-slot])"),
        `home-page-state-not-drawn ${token}`,
      ).toHaveAttribute("data-state", token);
    }
    expectNoCollectedErrors(collected, "litespec-home-page");
  });

  test("litespec-settings-page fits a phone width with no blocking violations", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await expectNoHorizontalOverflow(page, "litespec-settings-page at 390px");
    await expectNoBlockingViolations(page, "litespec-settings-page at 390px");
    expectNoCollectedErrors(collected, "litespec-settings-page");
  });
  test("litespec-settings-page saves one section, leaves the other section's draft alone, and enables Save only while its section changed", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const save = page.getByRole("button", { name: "Save threshold", exact: true });
    const saveReminders = page.getByRole("button", { name: "Save reminders", exact: true });
    await expect(save, "settings-save-enabled-before-a-change").toBeDisabled();
    await expect(saveReminders, "settings-save-enabled-before-a-change").toBeDisabled();
    await page.getByLabel("Reason for the change", { exact: true }).fill("Quarter review");
    await expect(saveReminders, "settings-save-disabled-after-a-change").toBeEnabled();
    await expect(save, "settings-save-enabled-without-a-change").toBeDisabled();
    await page.getByLabel("Amount", { exact: true }).fill("30.00");
    await expect(save, "settings-save-disabled-after-a-change").toBeEnabled();
    await save.click();
    await expect(page.getByRole("status").filter({ hasText: "Threshold saved." }), "settings-section-not-saved").toBeVisible();
    await expect(page.getByLabel("Reason for the change", { exact: true }), "settings-other-draft-lost").toHaveValue(
      "Quarter review",
    );
    await expect(saveReminders, "settings-other-section-state-lost").toBeEnabled();
    expectNoCollectedErrors(collected, "litespec-settings-page save one section");
  });

  test("litespec-settings-page keeps a refused draft and shows the refusal beside its field", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByLabel("Amount", { exact: true }).fill("75.00");
    await page.getByRole("button", { name: "Save threshold", exact: true }).click();
    await expect(
      page.getByText("A threshold above EUR 50.00 needs approval from finance. Lower it, then save again.", { exact: true }),
      "settings-refusal-not-shown",
    ).toBeVisible();
    await expect(page.getByLabel("Amount", { exact: true }), "settings-refused-draft-lost").toHaveValue("75.00");
    await expect(page.getByRole("button", { name: "Save threshold", exact: true }), "settings-refused-save-disabled").toBeEnabled();
    expectNoCollectedErrors(collected, "litespec-settings-page refused save");
  });

  test("litespec-settings-page applies a switch at once, without a Save", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const reminders = page.getByRole("switch", { name: "Send me reminders", exact: true });
    await expect(reminders, "settings-switch-not-on").toHaveAttribute("aria-checked", "true");
    await reminders.click();
    await expect(reminders, "settings-switch-did-not-apply").toHaveAttribute("aria-checked", "false");
    await expect(page.getByText("demo.change-reminders receivesReminders is false", { exact: true }), "settings-switch-not-applied").toBeVisible();
    await expect(page.getByRole("button", { name: "Save reminders", exact: true }), "settings-switch-made-the-section changed").toBeDisabled();
    expectNoCollectedErrors(collected, "litespec-settings-page switch");
  });

  test("litespec-settings-page moves to a section from the rail", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("navigation", { name: "Settings sections" }).getByRole("link", { name: "Summary email", exact: true }).click();
    await expect(page, "settings-rail-link-did-not-move").toHaveURL(/#settings-demo-change-digest$/);
    await expect(page.getByRole("heading", { name: "Summary email", exact: true }), "settings-section-not-in-view").toBeInViewport();
    expectNoCollectedErrors(collected, "litespec-settings-page rail");
  });

  test("litespec-settings-page asks before leaving only while a section is changed, and leaves on confirm", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const leftText = page.getByText("Left the page.", { exact: true });
    const dialog = page.getByRole("alertdialog");
    await page.getByLabel("Amount", { exact: true }).fill("30.00");
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(dialog, "settings-guard-did-not-ask").toBeVisible();
    await dialog.getByRole("button", { name: "Stay on the page", exact: true }).click();
    await expect(dialog, "settings-guard-stay-did-not-close").toBeHidden();
    await expect(leftText, "settings-guard-stay-navigated").toHaveCount(0);
    await page.getByLabel("Amount", { exact: true }).fill("25.00");
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(dialog, "settings-guard-asked-for-an-unchanged-page").toHaveCount(0);
    await expect(leftText, "settings-guard-did-not-leave").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-settings-page guard");
  });

  test("litespec-settings-page completes a section by keyboard alone with Enter in its field", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const amount = page.getByLabel("Amount", { exact: true });
    await amount.focus();
    await page.keyboard.press("ControlOrMeta+A");
    await page.keyboard.type("20.00");
    await page.keyboard.press("Enter");
    await expect(page.getByRole("status").filter({ hasText: "Threshold saved." }), "settings-enter-did-not-save").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-settings-page keyboard");
  });

  test("litespec-settings-page draws a route body in its section, marks the section changed, and Discard puts the body back", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const leftText = page.getByText("Left the page.", { exact: true });
    const dialog = page.getByRole("alertdialog");
    const subTeams = page.getByRole("checkbox", { name: "Include sub-teams", exact: true });
    const saveScope = page.getByRole("button", { name: "Save scope", exact: true });
    const discard = page.getByRole("button", { name: "Discard changes", exact: true });
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(dialog, "settings-body-unchanged-page-asked").toHaveCount(0);
    await expect(leftText, "settings-body-unchanged-page-did-not-leave").toBeVisible();
    await expect(saveScope, "settings-body-save-enabled-before-a-change").toBeDisabled();
    await expect(discard, "settings-body-discard-shown-before-a-change").toHaveCount(0);
    await subTeams.click();
    await expect(subTeams, "settings-body-checkbox-did-not-check").toBeChecked();
    await expect(saveScope, "settings-body-change-did-not-enable-save").toBeEnabled();
    await expect(discard, "settings-body-discard-hidden-after-a-change").toBeVisible();
    await page.getByRole("button", { name: "Leave the page", exact: true }).click();
    await expect(dialog, "settings-body-change-did-not-ask").toBeVisible();
    await dialog.getByRole("button", { name: "Stay on the page", exact: true }).click();
    await discard.click();
    await expect(subTeams, "settings-body-discard-did-not-reset").not.toBeChecked();
    await expect(saveScope, "settings-body-discard-left-save-enabled").toBeDisabled();
    await subTeams.click();
    await saveScope.click();
    await expect(page.getByRole("status").filter({ hasText: "Scope saved." }), "settings-body-save-did-not-report").toBeVisible();
    await expect(saveScope, "settings-body-saved-section-still-changed").toBeDisabled();
    expectNoCollectedErrors(collected, "litespec-settings-page route body");
  });

  test("litespec-settings-page draws each state token the address forces, and marks the root with it", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await page.setViewportSize(VIEWPORTS[1]);
    for (const token of ["loading", "error", "forbidden"] as const) {
      await page.goto(`${previewPath("litespec-settings-page", "light", NORMAL_MODE)}&litespec-state=${token}`);
      await expect(page.locator("div[data-state]:not([data-slot])"), `settings-state-not-drawn ${token}`).toHaveAttribute(
        "data-state",
        token,
      );
    }
    expectNoCollectedErrors(collected, "litespec-settings-page forced states");
  });

  test("litespec-settings-page with stress copy fits a phone width with no horizontal overflow", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await expectNoHorizontalOverflow(page, "litespec-settings-page stress at 390px");
    expectNoCollectedErrors(collected, "litespec-settings-page stress");
  });
  test("litespec-wizard-page refuses a blank Next, moves focus to the error summary and links each message to its field", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-wizard-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await expect(page.locator('[data-slot="error-summary"]'), "wizard-summary-not-focused").toBeFocused();
    await expect(
      page.getByRole("link", { name: "Request title is required", exact: true }),
      "wizard-summary-link-missing",
    ).toBeVisible();
    await page.getByRole("link", { name: "Request title is required", exact: true }).click();
    await expect(page.locator("#field-title"), "wizard-summary-link-did-not-focus-field").toBeFocused();
    expectNoCollectedErrors(collected, "litespec-wizard-page blank Next");
  });

  test("litespec-wizard-page keeps the answers of a step when Back returns to it", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-wizard-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-title").fill("Taxi to the client");
    await page.locator("#field-amount").fill("12.50");
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await expect(page.locator("#field-email"), "wizard-next-did-not-reach-owner-step").toBeVisible();
    await page.getByRole("button", { name: "Back", exact: true }).click();
    await expect(page.locator("#field-title"), "wizard-back-title-lost").toHaveValue("Taxi to the client");
    await expect(page.locator("#field-amount"), "wizard-back-amount-lost").toHaveValue("12.50");
    expectNoCollectedErrors(collected, "litespec-wizard-page Back keeps answers");
  });

  test("litespec-wizard-page completes by keyboard alone, reviews the answers and sends once through one primary command", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-wizard-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-title").focus();
    await page.keyboard.type("Taxi to the client");
    await page.locator("#field-amount").focus();
    await page.keyboard.type("12.50");
    await page.keyboard.press("Enter");
    await expect(page.locator("#field-email"), "wizard-keyboard-enter-did-not-advance").toBeVisible();
    await page.locator("#field-email").focus();
    await page.keyboard.type("name@example.com");
    await page.getByRole("button", { name: "Next", exact: true }).press("Enter");
    const review = page.locator('[data-region="review"]');
    await expect(review.locator("dd", { hasText: "Taxi to the client" }), "wizard-review-title-missing").toBeVisible();
    await expect(review.locator("dd", { hasText: "name@example.com" }), "wizard-review-email-missing").toBeVisible();
    await expect(page.getByRole("button", { name: "Next", exact: true }), "wizard-next-on-review").toHaveCount(0);
    const send = page.locator('[data-command="demo.create-request"]');
    await expect(send, "wizard-final-command-missing").toHaveCount(1);
    await send.focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText("Request sent", { exact: false }), "wizard-keyboard-submit-not-sent").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-wizard-page keyboard completion");
  });

  test("litespec-wizard-page returns from the review to the step a change link names", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-wizard-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-title").fill("Taxi");
    await page.locator("#field-amount").fill("12.50");
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await page.getByRole("combobox", { name: "Owner", exact: true }).click();
    await page.getByRole("option", { name: "Ava Brandt", exact: true }).click();
    await page.locator("#field-email").fill("name@example.com");
    await page.getByRole("button", { name: "Next", exact: true }).click();
    await expect(page.locator('[data-region="review"]'), "wizard-review-not-drawn").toBeVisible();
    await page.getByRole("button", { name: "Change request title", exact: true }).click();
    await expect(page.locator("#field-title"), "wizard-change-link-did-not-return").toBeVisible();
    await expect(page.locator("#field-title"), "wizard-change-link-lost-answer").toHaveValue("Taxi");
    expectNoCollectedErrors(collected, "litespec-wizard-page change link");
  });

  test("litespec-wizard-page draws the refusal beside the amount it governs and keeps no overflow at 390 px", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-wizard-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await page.getByRole("button", { name: "refused", exact: true }).click();
    await expect(
      page.locator("#field-amount-error"),
      "wizard-refusal-not-beside-amount",
    ).toContainText("Requests above EUR 25.00 need a receipt");
    await expectNoHorizontalOverflow(page, "litespec-wizard-page at 390 px");
    expectNoCollectedErrors(collected, "litespec-wizard-page refused");
  });

  test("litespec-period-picker steps back across a year end and forward again, and draws each period in its live text", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-period-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const live = page.locator('p[aria-live="polite"]').first();
    await expect(live, "period-picker-live-region-not-polite").toHaveText("May 2026");
    const back = page.getByRole("button", { name: "Step back one period" }).first();
    for (let step = 0; step < 5; step += 1) await back.click();
    await expect(live, "period-picker-back-across-year-end").toHaveText("December 2025");
    await page.getByRole("button", { name: "Step forward one period" }).first().click();
    await expect(live, "period-picker-forward-across-year-end").toHaveText("January 2026");
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-period-picker at 390 px");
    expectNoCollectedErrors(collected, "litespec-period-picker stepping");
  });

  test("litespec-period-picker sets the quarter and the fiscal year to their exact bounds in the comparison text", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-period-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByLabel("Compare with").first().selectOption({ label: "Previous period" });
    await expect(
      page.getByText("Compared with Apr 1, 2026 to Apr 30, 2026, previous period", { exact: true }),
      "period-picker-month-previous-bounds",
    ).toBeVisible();
    await page.getByText("Quarter", { exact: true }).first().click();
    await expect(page.locator('p[aria-live="polite"]').first(), "period-picker-quarter-text").toHaveText("Q2 2026");
    await expect(
      page.getByText("Compared with Jan 1, 2026 to Mar 31, 2026, previous period", { exact: true }).first(),
      "period-picker-quarter-previous-bounds",
    ).toBeVisible();
    await expect(
      page.getByText("Compared with Apr 1, 2025 to Mar 31, 2026, previous period", { exact: true }),
      "period-picker-fiscal-previous-bounds",
    ).toBeVisible();
    await expect(page.getByText("Fiscal year 2026/27", { exact: true }), "period-picker-fiscal-text").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-period-picker quarter");
  });

  test("litespec-period-picker clamps 29 February to 28 February for the same period last year", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-period-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.getByText("Feb 1, 2028 to Feb 29, 2028", { exact: true }), "period-picker-leap-period").toBeVisible();
    await expect(
      page.getByText("Compared with Feb 1, 2027 to Feb 28, 2027, same period last year", { exact: true }),
      "period-picker-leap-clamp",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-period-picker leap day");
  });

  test("litespec-period-picker keeps the last valid period when a custom start falls after its end", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-period-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByLabel("Period start").first().fill("2028-03-05");
    await page.getByLabel("Period start").first().press("Tab");
    await expect(
      page.getByText("The end date comes before the start date.", { exact: true }),
      "period-picker-reversed-range-not-refused",
    ).toBeVisible();
    await expect(
      page.getByText("Feb 1, 2028 to Feb 29, 2028", { exact: true }),
      "period-picker-reversed-range-changed-the-period",
    ).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-period-picker reversed range");
  });

  test("litespec-period-picker announces the drawn period once for each change", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-period-picker", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[2],
    });
    const live = page.locator('p[aria-live="polite"]').first();
    await expect(live, "period-picker-stress-start").toHaveText("May 2026");
    await live.evaluate((element) => {
      const seen: string[] = [element.textContent?.trim() ?? ""];
      (window as unknown as { __periodSeen: string[] }).__periodSeen = seen;
      new MutationObserver(() => seen.push(element.textContent?.trim() ?? "")).observe(element, {
        childList: true,
        characterData: true,
        subtree: true,
      });
    });
    await page.getByRole("button", { name: "Step forward one period" }).first().click();
    await expect(live, "period-picker-stress-next").toHaveText("June 2026");
    const seen = await page.evaluate(
      () => (window as unknown as { __periodSeen: string[] }).__periodSeen,
    );
    const changes = seen.filter((text, index) => index === 0 || text !== seen[index - 1]);
    expect(changes, "period-picker-announcement-changed-more-than-once").toEqual(["May 2026", "June 2026"]);
    await expectNoHorizontalOverflow(page, "litespec-period-picker stress at 1280 px");
    expectNoCollectedErrors(collected, "litespec-period-picker announcement");
  });

  test("litespec-period-picker moves between presets with the arrow keys and disables stepping when disabled", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-period-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByText("Month", { exact: true }).first().focus();
    await page.keyboard.press("ArrowRight");
    await expect
      .poll(() => page.evaluate(() => document.activeElement?.textContent?.trim() ?? ""), "period-picker-arrow-focus")
      .toBe("Quarter");
    await page.keyboard.press("Enter");
    await expect(page.locator('p[aria-live="polite"]').first(), "period-picker-keyboard-select").toHaveText("Q2 2026");
    await expect(
      page.getByRole("button", { name: "Step back one period" }).last(),
      "period-picker-disabled-step-enabled",
    ).toBeDisabled();
    expectNoCollectedErrors(collected, "litespec-period-picker keyboard");
  });

  test("litespec-fact-list draws each kind as its record reads, a dash for no value, and a change link of each kind", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-fact-list", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const amount = page.locator("dl > div", { has: page.locator("dt", { hasText: /^Amount$/ }) });
    await expect(amount.locator("dd"), "fact-list-money-not-formatted").toContainText("EUR 48.90");
    await expect(page.getByRole("link", { name: "Change amount", exact: true }), "fact-list-anchor-change-missing").toHaveAttribute(
      "href",
      "#amount",
    );
    const note = page.locator("dl > div", { has: page.locator("dt", { hasText: /^Note$/ }) });
    await expect(note.locator("dd"), "fact-list-empty-value-not-a-dash").toHaveText("-");
    await page.getByRole("button", { name: "Change owner", exact: true }).click();
    await expect(page.getByText("Owner change pressed.", { exact: true }), "fact-list-button-change-did-not-run").toBeVisible();
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-fact-list at 390 px");
    expectNoCollectedErrors(collected, "litespec-fact-list");
  });

  // Expected values come from the report data: Travel 186.40 + 24.50 + 240.00 is 450.90, Meals 0.10 + 0.20 + 46.80
  // is 47.10, and the foot is their exact sum, 498.00. Expense n in sub-category s of category c is n + 0.(c)(s),
  // so a sub-category of twenty expenses totals 212.20 (sub 1) and 212.40 (sub 2), and category 1 totals 424.60.
  test("litespec-report-tree expands and collapses rows in sibling order and closes the descendants of a closed parent", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const tree = page.getByRole("region", { name: "Expense report by category", exact: true }).nth(0);
    const travel = page.getByRole("button", { name: "Expand Travel", exact: true }).nth(0);
    await expect(travel, "report-tree-expand-missing").toHaveAttribute("aria-expanded", "false");
    await expect(tree.getByText("Flight to Lisbon", { exact: true }), "report-tree-leaf-drawn-while-closed").toHaveCount(0);
    await travel.click();
    await expect(page.getByRole("button", { name: "Collapse Travel", exact: true }).nth(0), "report-tree-collapse-name-missing").toHaveAttribute(
      "aria-expanded",
      "true",
    );
    const lines = async (): Promise<string[]> =>
      tree.locator("tbody tr").evaluateAll((rows) => rows.map((row) => (row.querySelector("th")?.textContent ?? "").trim()));
    expect(await lines(), "report-tree-sibling-order").toEqual(
      expect.arrayContaining(["Travel", "Flights", "Lodging", "Meals"]),
    );
    const flights = page.getByRole("button", { name: "Expand Flights", exact: true }).nth(0);
    await flights.click();
    const order = await lines();
    expect(
      order.indexOf("Flight to Lisbon") > order.indexOf("Flights") &&
        order.indexOf("Airport transfer") > order.indexOf("Flight to Lisbon") &&
        order.indexOf("Lodging") > order.indexOf("Airport transfer"),
      "report-tree-children-out-of-order",
    ).toBe(true);
    await page.getByRole("button", { name: "Collapse Travel", exact: true }).nth(0).click();
    await expect(tree.getByText("Flight to Lisbon", { exact: true }), "report-tree-descendant-still-drawn").toHaveCount(0);
    await expect(tree.getByText("Lodging", { exact: true }), "report-tree-child-still-drawn").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-report-tree expand");
  });

  test("litespec-report-tree states the exact subtotal of each parent and the exact total at the foot", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The second instance is expanded, so every subtotal and the foot are on screen.
    const tree = page.getByRole("region", { name: "Expense report by category", exact: true }).nth(1);
    const coffee = tree.getByRole("row", { name: "Collapse Coffee" });
    await expect(coffee, "report-tree-coffee-subtotal").toContainText("EUR 0.30");
    const meals = tree.getByRole("row", { name: "Collapse Meals" });
    await expect(meals, "report-tree-meals-subtotal").toContainText("EUR 47.10");
    await expect(tree.locator("tfoot"), "report-tree-foot-total").toContainText("EUR 498.00");
    await expect(tree.locator("tfoot"), "report-tree-foot-quantity").toContainText("7");
    expectNoCollectedErrors(collected, "litespec-report-tree totals");
  });

  test("litespec-report-tree draws the drill of a leaf as a named link or button", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The first instance links its leaves: open Meals and Client lunches, then the link names its address.
    await page.getByRole("button", { name: "Expand Meals", exact: true }).nth(0).click();
    await page.getByRole("button", { name: "Expand Client lunches", exact: true }).nth(0).click();
    const link = page.getByRole("link", { name: "Open the transactions of Lunch with supplier", exact: true });
    await expect(link, "report-tree-drill-link-missing").toHaveAttribute("href", "#expense-lunch-supplier");
    // The second instance is expanded and draws a button, and pressing it reports the line it opened.
    await page.getByRole("button", { name: "Open the transactions of Coffee at the station", exact: true }).nth(0).click();
    await expect(page.getByText("Drill pressed on Coffee at the station.", { exact: true }), "report-tree-drill-did-not-run").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-report-tree drill");
  });

  test("litespec-report-tree Expand all and Collapse all open and close every parent, and Enter and Space toggle a row", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const tree = page.getByRole("region", { name: "Expense report by category", exact: true }).nth(0);
    await page.getByRole("button", { name: "Expand all", exact: true }).nth(0).click();
    await expect(tree.getByText("Coffee at the station", { exact: true }), "report-tree-expand-all").toBeVisible();
    await page.getByRole("button", { name: "Collapse all", exact: true }).nth(0).click();
    await expect(tree.getByText("Coffee at the station", { exact: true }), "report-tree-collapse-all").toHaveCount(0);
    await expect(page.getByRole("button", { name: "Expand Meals", exact: true }).nth(0), "report-tree-roots-not-shown").toBeVisible();
    const meals = page.getByRole("button", { name: "Expand Meals", exact: true }).nth(0);
    await meals.focus();
    await page.keyboard.press("Enter");
    await expect(page.getByRole("button", { name: "Collapse Meals", exact: true }).nth(0), "report-tree-enter-did-not-toggle").toHaveAttribute(
      "aria-expanded",
      "true",
    );
    await page.keyboard.press("Space");
    await expect(page.getByRole("button", { name: "Expand Meals", exact: true }).nth(0), "report-tree-space-did-not-toggle").toHaveAttribute(
      "aria-expanded",
      "false",
    );
    expectNoCollectedErrors(collected, "litespec-report-tree keyboard");
  });

  test("litespec-report-tree draws 200 expenses with exact subtotals, and its loading, empty and error states", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const large = page.getByRole("region", { name: "Expense report by category", exact: true }).nth(2);
    // Five categories, ten sub-categories and two hundred expenses, all drawn when expanded.
    await expect(large.locator("tbody tr"), "report-tree-large-row-count").toHaveCount(215);
    await expect(large.locator("tbody tr", { hasText: "EUR 424.60" }), "report-tree-large-category-total").toHaveCount(1);
    await expect(large.locator("tbody tr", { hasText: "EUR 212.20" }), "report-tree-large-sub-total").toHaveCount(1);
    await expect(page.getByText("No expenses in this report.", { exact: true }), "report-tree-empty-missing").toBeVisible();
    await expect(page.getByText("Loading the report", { exact: true }), "report-tree-loading-missing").toBeAttached();
    await expect(
      page.getByRole("alert").filter({ hasText: "could not be drawn" }),
      "report-tree-cycle-error-missing",
    ).toHaveCount(2);
    expectNoCollectedErrors(collected, "litespec-report-tree states");
  });

  test("litespec-report-tree at 390 px scrolls its table inside its own region with no page overflow, also in stress mode", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-tree", {
      theme: "dark",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await expectNoHorizontalOverflow(page, "litespec-report-tree at 390 px");
    await expectNoBlockingViolations(page, "litespec-report-tree at 390 px");
    expectNoCollectedErrors(collected, "litespec-report-tree phone");
  });

  test("litespec-line-items-editor keeps Tab order, Enter adds a line, Remove then Undo restores it, and the totals are exact", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-line-items-editor", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const section = (name: string) =>
      page.locator("section").filter({ has: page.getByRole("heading", { name, exact: true }) });
    const ready = section("Ready");
    await expect(ready.getByRole("table", { name: "Expense lines", exact: true }), "line-items-table-missing").toBeVisible();
    await expect(ready.getByRole("columnheader", { name: "Description", exact: true }), "line-items-header-missing").toBeVisible();
    await expect(ready.getByRole("textbox", { name: "Description, line 1", exact: true }), "line-items-cell-name-missing").toHaveValue(
      "Taxi from the airport",
    );
    await expect(ready.getByText("EUR 208.90", { exact: true }), "line-items-total-not-exact").toBeVisible();
    await ready.getByRole("textbox", { name: "Line amount, line 3", exact: true }).focus();
    await page.keyboard.press("Enter");
    await expect(ready.getByRole("textbox", { name: "Description, line 4", exact: true }), "line-items-enter-did-not-add-and-focus").toBeFocused();
    await ready.getByRole("button", { name: "Remove line 4", exact: true }).click();
    await ready.getByRole("button", { name: "Remove line 2", exact: true }).click();
    await expect(ready.getByRole("textbox", { name: "Description, line 2", exact: true }), "line-items-remove-did-not-shift").toHaveValue(
      "Hotel, one night",
    );
    await ready.getByRole("button", { name: "Undo", exact: true }).click();
    await expect(ready.getByRole("textbox", { name: "Description, line 2", exact: true }), "line-items-undo-not-at-index").toHaveValue(
      "Dinner with the client",
    );
    const errors = section("With errors");
    const unitAmount = errors.getByRole("textbox", { name: "Unit amount, line 2", exact: true });
    await expect(unitAmount, "line-items-invalid-amount-not-marked").toHaveAttribute("aria-invalid", "true");
    const describedBy = await unitAmount.getAttribute("aria-describedby");
    await expect(page.locator(`[id="${describedBy ?? ""}"]`), "line-items-error-not-linked-to-cell").toHaveText("Enter an amount.");
    await expect(errors.getByText("Amounts above EUR 25.00 need a receipt.", { exact: true }), "line-items-server-error-missing").toBeVisible();
    const maximum = section("At maximum");
    await expect(maximum.getByRole("button", { name: "Add line", exact: true }), "line-items-add-not-disabled-at-max").toHaveAttribute(
      "aria-disabled",
      "true",
    );
    await expect(maximum.getByText("Up to 3 lines.", { exact: true }), "line-items-max-reason-missing").toBeVisible();
    const journal = section("Journal");
    await expect(journal.getByText("Out of balance by EUR 0.01", { exact: true }), "line-items-balance-not-exact").toBeVisible();
    await expect(journal.getByText("Balanced", { exact: true }), "line-items-balanced-shown-when-out").toHaveCount(0);
    await page.setViewportSize({ width: 320, height: 800 });
    await expectNoHorizontalOverflow(page, "litespec-line-items-editor at 320 px");
    await expectNoBlockingViolations(page, "litespec-line-items-editor at 320 px");
    expectNoCollectedErrors(collected, "litespec-line-items-editor");
  });

  test("litespec-condition-builder states the rule, takes a value and updates the sentence", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-condition-builder", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const empty = conditionSection(page, "Empty rule");
    await expect(empty.getByRole("status"), "condition-builder-empty-sentence-missing").toContainText("no conditions");
    await empty.getByRole("button", { name: "Add condition", exact: true }).click();
    await expect(empty.getByRole("combobox", { name: "Field", exact: true }), "condition-builder-add-did-not-focus-new-node").toBeFocused();
    await empty.getByRole("textbox", { name: "Value", exact: true }).fill("250");
    await expect(empty.getByRole("status"), "condition-builder-value-not-in-sentence").toContainText("250");
    await expect(empty.getByRole("status"), "condition-builder-field-not-in-sentence").toContainText("Amount");
    expectNoCollectedErrors(collected, "litespec-condition-builder edit");
  });

  test("litespec-condition-builder refuses a group past the depth limit and a condition past the condition limit, with the reason drawn", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-condition-builder", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const deep = conditionSection(page, "Depth limit reached");
    const nested = deep.locator('[data-node-id="deep-group"]');
    await expect(nested.getByRole("button", { name: "Add group", exact: true }), "condition-builder-depth-add-not-disabled").toBeDisabled();
    await expect(nested.getByText("Groups go up to 2 levels deep.", { exact: true }), "condition-builder-depth-reason-missing").toBeVisible();
    await expect(deep.getByRole("button", { name: "Add group", exact: true }).last(), "condition-builder-root-add-group-disabled").toBeEnabled();

    const empty = conditionSection(page, "Empty rule");
    for (let added = 0; added < 3; added++) {
      await empty.getByRole("button", { name: "Add condition", exact: true }).click();
    }
    await expect(empty.getByRole("button", { name: "Add condition", exact: true }), "condition-builder-condition-add-not-disabled").toBeDisabled();
    await expect(empty.getByText("A rule holds up to 3 conditions.", { exact: true }), "condition-builder-condition-reason-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-condition-builder bounds");
  });

  test("litespec-condition-builder removes a condition, offers Undo and restores it to its place", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-condition-builder", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const populated = conditionSection(page, "Expense segment");
    await populated.getByRole("button", { name: "Remove Amount", exact: true }).click();
    await expect(populated.getByText("Amount removed.", { exact: true }), "condition-builder-removal-not-announced").toBeVisible();
    await populated.getByRole("button", { name: "Undo", exact: true }).click();
    await expect(populated.getByText("Amount removed.", { exact: true }), "condition-builder-undo-notice-kept").toHaveCount(0);
    await expect(
      populated.locator("ol > li").first().locator('[data-node-id="segment-amount"]'),
      "condition-builder-undo-did-not-restore-position",
    ).toHaveCount(1);
    expectNoCollectedErrors(collected, "litespec-condition-builder undo");
  });

  test("litespec-condition-builder draws between as two values and any-of as checkboxes, and the sentence holds them", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-condition-builder", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const populated = conditionSection(page, "Expense segment");
    const dateRow = populated.locator('[data-node-id="segment-date"]');
    await expect(dateRow.getByRole("textbox", { name: "From", exact: true }), "condition-builder-between-from-missing").toHaveCount(1);
    await expect(dateRow.getByRole("textbox", { name: "To", exact: true }), "condition-builder-between-to-missing").toHaveCount(1);
    const stateRow = populated.locator('[data-node-id="segment-state"]');
    await expect(stateRow.getByRole("checkbox", { name: "submitted", exact: true }), "condition-builder-any-of-not-checked").toBeChecked();
    await expect(stateRow.getByRole("checkbox", { name: "draft", exact: true }), "condition-builder-any-of-unchecked-choice-checked").not.toBeChecked();
    const sentence = populated.getByRole("status").first();
    for (const part of ["2026-01-01", "2026-03-31", "submitted", "approved", "Travel", "Meals", "100"]) {
      await expect(sentence, `condition-builder-sentence-missing ${part}`).toContainText(part);
    }
    await expectNoHorizontalOverflow(page, "litespec-condition-builder at 390 px");
    expectNoCollectedErrors(collected, "litespec-condition-builder between");
  });

  test("litespec-condition-builder draws each error under its node and the count of incomplete conditions", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-condition-builder", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const incomplete = conditionSection(page, "Incomplete rule with errors");
    await expect(incomplete.getByText("Enter an amount.", { exact: true }), "condition-builder-amount-error-missing").toBeVisible();
    await expect(incomplete.getByText("Enter a valid date.", { exact: true }), "condition-builder-date-error-missing").toBeVisible();
    await expect(incomplete.getByText("2 conditions need a value.", { exact: true }), "condition-builder-incomplete-count-missing").toBeVisible();
    const disabled = conditionSection(page, "Disabled");
    await expect(disabled.getByRole("button", { name: "Add condition", exact: true }), "condition-builder-disabled-add-enabled").toBeDisabled();
    expectNoCollectedErrors(collected, "litespec-condition-builder errors");
  });

  test("litespec-reconciliation-matcher accepts a suggested pair, moves focus to the next line and updates the counts", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-reconciliation-matcher", {
      theme: "light",
      stress: false,
      viewport: { width: 1280, height: 900 },
    });
    const ready = page.locator("section").filter({ has: page.getByRole("heading", { name: "Ready", exact: true }) });
    const lines = ready.getByRole("region", { name: "Statement lines", exact: true });
    const entries = ready.getByRole("region", { name: "Expense entries", exact: true });
    await lines.getByRole("button", { name: /Reimbursement NL-4471 taxi airport/ }).click();
    await expect(ready.getByText("Suggested: Taxi from the airport", { exact: true }), "reconciliation-suggestion-not-shown").toBeVisible();
    await ready.getByRole("button", { name: "Accept suggestion", exact: true }).click();
    await expect(ready.getByText("1 lines matched", { exact: true }), "reconciliation-matched-count-not-updated").toBeVisible();
    await expect(ready.getByText("7 lines unmatched", { exact: true }), "reconciliation-unmatched-count-not-updated").toBeVisible();
    await expect(entries.getByRole("button", { name: /Taxi from the airport/ }), "reconciliation-entry-not-held-by-match").toBeDisabled();
    await expect(lines.getByRole("button", { name: /Hotel Zeeland two nights/ }), "reconciliation-focus-not-on-next-line").toBeFocused();
    await lines.getByRole("button", { name: /Client dinner Amsterdam/ }).click();
    await expect(ready.getByText("No entry has this exact amount and currency.", { exact: true }), "reconciliation-near-miss-suggested").toBeVisible();
    await expect(ready.getByRole("button", { name: "Accept suggestion", exact: true }), "reconciliation-accept-enabled-without-suggestion").toBeDisabled();
    expectNoCollectedErrors(collected, "litespec-reconciliation-matcher accept");
  });

  test("litespec-reconciliation-matcher enables a split only at the exact sum, refuses a currency mismatch and unmatch restores the counts", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-reconciliation-matcher", {
      theme: "light",
      stress: false,
      viewport: { width: 1280, height: 900 },
    });
    const ready = page.locator("section").filter({ has: page.getByRole("heading", { name: "Ready", exact: true }) });
    const lines = ready.getByRole("region", { name: "Statement lines", exact: true });
    const entries = ready.getByRole("region", { name: "Expense entries", exact: true });
    await lines.getByRole("button", { name: /Hotel Zeeland two nights/ }).click();
    await entries.getByRole("button", { name: /Hotel, night 1/ }).click();
    await expect(entries.getByRole("button", { name: /Hotel, night 1/ }), "reconciliation-entry-not-selected").toHaveAttribute("aria-pressed", "true");
    await expect(ready.getByRole("button", { name: "Match selected", exact: true }), "reconciliation-split-enabled-short").toBeDisabled();
    await expect(ready.getByText("The entries differ from the line by EUR 91.00.", { exact: true }), "reconciliation-split-reason-missing").toBeVisible();
    await entries.getByRole("button", { name: /Hotel, night 2/ }).click();
    await expect(ready.getByRole("button", { name: "Match selected", exact: true }), "reconciliation-split-disabled-at-sum").toBeEnabled();
    await ready.getByRole("button", { name: "Match selected", exact: true }).click();
    await expect(ready.getByText("1 lines matched", { exact: true }), "reconciliation-split-not-matched").toBeVisible();
    await lines.getByRole("button", { name: /Hotel Zeeland two nights/ }).click();
    await ready.getByRole("button", { name: "Unmatch", exact: true }).click();
    await expect(ready.getByText("0 lines matched", { exact: true }), "reconciliation-unmatch-did-not-restore").toBeVisible();
    await expect(entries.getByRole("button", { name: /Hotel, night 1/ }), "reconciliation-entry-still-held").toBeEnabled();
    await lines.getByRole("button", { name: /Train ticket Utrecht/ }).click();
    await entries.getByRole("button", { name: /Train ticket Utrecht/ }).click();
    await expect(ready.getByText("The line and the entries have different currencies.", { exact: true }), "reconciliation-currency-mismatch-allowed").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-reconciliation-matcher split");
  });

  test("litespec-reconciliation-matcher draws the exact difference of the unmatched amounts and the sixty-line matcher counts them", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-reconciliation-matcher", {
      theme: "light",
      stress: false,
      viewport: { width: 390, height: 844 },
    });
    const ready = page.locator("section").filter({ has: page.getByRole("heading", { name: "Ready", exact: true }) });
    await expect(ready.getByText("Unmatched items in more than one currency.", { exact: true }), "reconciliation-mixed-difference-not-drawn").toBeVisible();
    const sixty = page.locator("section").filter({ has: page.getByRole("heading", { name: "Sixty lines", exact: true }) });
    await expect(sixty.getByText("60 lines unmatched", { exact: true }), "reconciliation-sixty-count-wrong").toBeVisible();
    await expect(sixty.getByText("EUR 3,230.00", { exact: true }), "reconciliation-difference-not-exact").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-reconciliation-matcher at 390 px");
    await expectNoBlockingViolations(page, "litespec-reconciliation-matcher at 390 px");
    expectNoCollectedErrors(collected, "litespec-reconciliation-matcher difference");
  });

  test("litespec-reconciliation-matcher completes a match from the keyboard: Space selects the line and Enter accepts the suggestion", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-reconciliation-matcher", {
      theme: "light",
      stress: false,
      viewport: { width: 1280, height: 900 },
    });
    const ready = page.locator("section").filter({ has: page.getByRole("heading", { name: "Ready", exact: true }) });
    const lines = ready.getByRole("region", { name: "Statement lines", exact: true });
    const line = lines.getByRole("button", { name: /Reimbursement NL-4471 taxi airport/ });
    await line.focus();
    await page.keyboard.press("Space");
    await expect(line, "reconciliation-space-did-not-select").toHaveAttribute("aria-pressed", "true");
    await ready.getByRole("button", { name: "Accept suggestion", exact: true }).focus();
    await page.keyboard.press("Enter");
    await expect(ready.getByText("1 lines matched", { exact: true }), "reconciliation-enter-did-not-accept").toBeVisible();
    await expect(lines.getByRole("button", { name: /Hotel Zeeland two nights/ }), "reconciliation-keyboard-focus-lost").toBeFocused();
    expectNoCollectedErrors(collected, "litespec-reconciliation-matcher keyboard");
  });

  test("litespec-reconciliation-matcher shows one list at a time on a phone and the switch moves between them", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-reconciliation-matcher", {
      theme: "dark",
      stress: true,
      viewport: { width: 390, height: 844 },
    });
    const ready = page.locator("section").filter({ has: page.getByRole("heading", { name: "Ready", exact: true }) });
    await expect(ready.getByRole("region", { name: "Statement lines", exact: true }), "reconciliation-phone-lines-hidden").toBeVisible();
    await expect(ready.getByRole("region", { name: "Expense entries", exact: true }), "reconciliation-phone-entries-visible").toBeHidden();
    await ready.getByRole("button", { name: "Expense entries", exact: true }).click();
    await expect(ready.getByRole("region", { name: "Expense entries", exact: true }), "reconciliation-phone-switch-did-not-show-entries").toBeVisible();
    await expect(ready.getByRole("region", { name: "Statement lines", exact: true }), "reconciliation-phone-lines-still-visible").toBeHidden();
    await expectNoHorizontalOverflow(page, "litespec-reconciliation-matcher phone stress");
    await expectNoBlockingViolations(page, "litespec-reconciliation-matcher phone stress");
    expectNoCollectedErrors(collected, "litespec-reconciliation-matcher phone");
  });

  test("litespec-permission-matrix toggles a cell, a row and a column, counts the unsaved changes, and keeps a locked cell fixed", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-permission-matrix", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const editable = page.locator("section").filter({
      has: page.getByRole("heading", { name: "Editable", exact: true }),
    });
    const summary = editable.getByRole("status");
    await expect(summary, "permission-matrix-summary-not-empty").toHaveText("No changes");
    const auditorAbove = editable.getByRole("checkbox", {
      name: "Auditor, Approve expenses above the threshold",
      exact: true,
    });
    await expect(auditorAbove, "permission-matrix-cell-not-unchecked").not.toBeChecked();
    await auditorAbove.click();
    await expect(auditorAbove, "permission-matrix-cell-did-not-grant").toBeChecked();
    await expect(summary, "permission-matrix-diff-count-not-one").toHaveText("1 change not saved");
    await auditorAbove.click();
    await expect(summary, "permission-matrix-diff-count-not-back-to-none").toHaveText("No changes");

    const viewOwnRow = editable.getByRole("checkbox", { name: "All roles for View own expenses", exact: true });
    await expect(viewOwnRow, "permission-matrix-row-not-all").toHaveAttribute("aria-checked", "true");
    await viewOwnRow.click();
    await expect(viewOwnRow, "permission-matrix-row-not-mixed-with-locked-cell").toHaveAttribute("aria-checked", "mixed");
    await viewOwnRow.click();
    await expect(viewOwnRow, "permission-matrix-row-not-all-again").toHaveAttribute("aria-checked", "true");

    await expect(
      editable.getByRole("checkbox", { name: "All roles for Request an expense", exact: true }),
      "permission-matrix-row-with-locked-cell-not-mixed",
    ).toHaveAttribute("aria-checked", "mixed");

    const auditorColumn = editable.getByRole("checkbox", { name: "All capabilities for Auditor", exact: true });
    await expect(auditorColumn, "permission-matrix-column-not-mixed").toHaveAttribute("aria-checked", "mixed");
    await auditorColumn.click();
    await expect(auditorColumn, "permission-matrix-column-not-all").toHaveAttribute("aria-checked", "true");
    await expect(summary, "permission-matrix-column-changes-not-counted").toContainText("changes not saved");

    const employeeRequest = editable.getByRole("checkbox", { name: "Employee, Request an expense", exact: true });
    await expect(employeeRequest, "permission-matrix-locked-cell-not-disabled").toBeDisabled();
    await expect(employeeRequest, "permission-matrix-locked-cell-not-granted").toBeChecked();
    await expect(employeeRequest, "permission-matrix-locked-reason-not-described").toHaveAccessibleDescription(
      "Every employee may request an expense, by policy.",
    );
    await expectNoHorizontalOverflow(page, "litespec-permission-matrix at 1280 px");
    await expectNoBlockingViolations(page, "litespec-permission-matrix at 1280 px");
    expectNoCollectedErrors(collected, "litespec-permission-matrix");
  });

  test("litespec-permission-matrix changes a cell with Space from the keyboard and draws one role's list at phone width", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-permission-matrix", {
      theme: "dark",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const editable = page.locator("section").filter({
      has: page.getByRole("heading", { name: "Editable", exact: true }),
    });
    const rejectCell = editable.getByRole("checkbox", { name: "Manager, Reject an expense with a reason", exact: true });
    await expect(rejectCell, "permission-matrix-reject-not-granted-to-manager").toBeChecked();
    await rejectCell.focus();
    await page.keyboard.press("Space");
    await expect(rejectCell, "permission-matrix-space-did-not-toggle").not.toBeChecked();
    await expect(editable.getByRole("status"), "permission-matrix-space-not-counted").toHaveText("1 change not saved");

    await page.setViewportSize({ width: 390, height: 844 });
    await expect(
      editable.getByRole("table", { name: "Permissions by role", exact: true }),
      "permission-matrix-grid-shown-at-phone-width",
    ).toBeHidden();
    const roleSelect = editable.getByRole("combobox", { name: "Role", exact: true });
    await roleSelect.selectOption({ label: "Auditor" });
    const auditLog = editable.getByRole("checkbox", { name: "Auditor, View the audit log", exact: true });
    await expect(auditLog, "permission-matrix-phone-list-missing-capability").toBeVisible();
    await expect(auditLog, "permission-matrix-phone-locked-cell-not-disabled").toBeDisabled();
    await expect(auditLog, "permission-matrix-phone-locked-cell-not-granted").toBeChecked();
    await page.setViewportSize({ width: 320, height: 800 });
    await expectNoHorizontalOverflow(page, "litespec-permission-matrix at 320 px");
    await expectNoBlockingViolations(page, "litespec-permission-matrix at 320 px");
    expectNoCollectedErrors(collected, "litespec-permission-matrix");
  });

  test("litespec-timeline draws an ordered list of entries, time elements with datetime, both orders and every state", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-timeline", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const newest = page.getByRole("region", { name: "Activity" }).first();
    const oldest = page.getByRole("region", { name: "Activity" }).nth(1);
    await expect(newest.locator("ol").first(), "timeline-list-not-an-ol").toBeVisible();
    await expect(newest.locator("li[data-entry-id]"), "timeline-entry-count").toHaveCount(6);
    await expect(newest.locator("time").first(), "timeline-time-without-datetime").toHaveAttribute(
      "datetime",
      "2026-12-12T09:15:00+01:00",
    );
    await expect(newest.getByText("UTC+01:00", { exact: true }), "timeline-zone-not-stated-once").toHaveCount(1);
    await expect(oldest.locator("li[data-entry-id]").first(), "timeline-oldest-first-order").toContainText("Submitted");
    await expect(newest.getByText("Returned for a missing receipt"), "timeline-tone-word-missing").toBeVisible();
    await expect(page.getByText("No activity yet", { exact: true }), "timeline-empty-state-missing").toBeVisible();
    await page.getByRole("button", { name: "Try again", exact: true }).click();
    await expect(page.getByText("Retry pressed", { exact: true }), "timeline-retry-did-not-run").toBeVisible();
    await page.setViewportSize({ width: 320, height: 800 });
    await expectNoHorizontalOverflow(page, "litespec-timeline at 320 px");
    expectNoCollectedErrors(collected, "litespec-timeline");
  });

  test("litespec-timeline More keeps focus on the first entry drawn after it loads", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-timeline", {
      theme: "dark",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const newest = page.getByRole("region", { name: "Activity" }).first();
    await page.getByRole("button", { name: "Show earlier activity", exact: true }).click();
    await expect(newest.locator("li[data-entry-id]"), "timeline-more-did-not-load").toHaveCount(8);
    await expect(newest.locator('li[data-entry-id="c1"]'), "timeline-more-focus-lost").toBeFocused();
    await expectNoHorizontalOverflow(page, "litespec-timeline More at 390 px");
    expectNoCollectedErrors(collected, "litespec-timeline More");
  });

  test("litespec-calendar-view month grid has four to six weeks of seven cells, starts on the right weekday and shows a multi-day item on each day", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-calendar-view", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // December 2026 starts on Monday 30 November, so the first row's first cell is that day.
    const december = page.getByRole("table", { name: "December 2026", exact: true }).first();
    await expect(december.locator("tbody > tr"), "calendar-month-weeks-out-of-range").toHaveCount(5);
    await expect(december.locator("tbody > tr").first().locator("td").first(), "calendar-month-first-cell-wrong").toHaveAttribute(
      "aria-label",
      "Monday, 30 November 2026",
    );
    await expect(december.locator("tbody > tr").first().locator("td"), "calendar-month-row-not-seven").toHaveCount(7);
    // Trip to Utrecht runs from 8 to 10 December and is shown on each of those days, not on the 11th.
    for (const day of ["Tuesday, 8 December 2026", "Wednesday, 9 December 2026", "Thursday, 10 December 2026"]) {
      await expect(december.getByRole("cell", { name: new RegExp(`^${day}`) }).getByText("Trip to Utrecht"), `calendar-multi-day-missing ${day}`).toBeVisible();
    }
    await expect(december.getByRole("cell", { name: /^Friday, 11 December 2026/ }).getByText("Trip to Utrecht"), "calendar-multi-day-overrun").toHaveCount(0);
    await expectNoHorizontalOverflow(page, "litespec-calendar-view month at 1280 px");
    expectNoCollectedErrors(collected, "litespec-calendar-view month");
  });

  test("litespec-calendar-view More opens its day in the agenda, Today returns to the anchor and Next moves the month", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-calendar-view", {
      theme: "dark",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The first live region of the page is the period title of the first frame.
    const period = page.locator('p[aria-live="polite"]').first();
    await page.getByRole("button", { name: "Next", exact: true }).first().click();
    await expect(period, "calendar-next-did-not-move").toHaveText("January 2027");
    await page.getByRole("button", { name: "Today", exact: true }).first().click();
    await expect(period, "calendar-today-did-not-return").toHaveText("December 2026");
    // Four items on 10 December with two shown: the More control holds back two and opens that day in the agenda.
    const december = page.getByRole("table", { name: "December 2026", exact: true }).first();
    const thursday = december.getByRole("cell", { name: /^Thursday, 10 December 2026, 4 items$/ });
    await expect(thursday.getByRole("button", { name: "+2 more", exact: true }), "calendar-more-missing").toBeVisible();
    await thursday.getByRole("button", { name: "+2 more", exact: true }).click();
    await expect(page.getByRole("region", { name: "Thursday, 10 December 2026", exact: true }).first(), "calendar-more-did-not-open-agenda").toBeVisible();
    await expect(page.getByText("Card statement closes", { exact: true }).first(), "calendar-more-item-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-calendar-view More and Today");
  });

  test("litespec-calendar-view keeps the items reachable by Tab and draws the month grid, not the agenda, at desktop width", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-calendar-view", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const today = page.getByRole("button", { name: "Today", exact: true }).first();
    await today.focus();
    const reading = page.getByRole("link", { name: "Reading group", exact: true }).first();
    let reached = false;
    for (let press = 0; press < 40 && !reached; press += 1) {
      await page.keyboard.press("Tab");
      reached = await reading.evaluate((element) => element === document.activeElement);
    }
    expect(reached, "calendar-item-not-reached-by-tab").toBe(true);
    await expect(page.getByRole("table", { name: "December 2026", exact: true }).first(), "calendar-desktop-grid-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-calendar-view keyboard");
  });

  test("litespec-calendar-view at 390 px draws the agenda in place of the month grid and keeps every item in it", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-calendar-view", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await expect(page.getByRole("table", { name: "December 2026", exact: true }).first(), "calendar-phone-grid-visible").toBeHidden();
    await expect(page.getByRole("region", { name: "Thursday, 10 December 2026", exact: true }).first(), "calendar-phone-agenda-missing").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-calendar-view at 390 px");
    expectNoCollectedErrors(collected, "litespec-calendar-view phone");
  });

  test("litespec-calendar-view week starting Sunday, the agenda headings and the leap day draw in their own frames", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-calendar-view", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // The week of 9 December with Sunday first runs from Sunday 6 to Saturday 12 December.
    await expect(page.getByRole("columnheader", { name: "Sunday, 6 December 2026", exact: true }), "calendar-week-start-wrong").toBeVisible();
    await expect(page.getByRole("columnheader", { name: "Saturday, 12 December 2026", exact: true }), "calendar-week-end-wrong").toBeVisible();
    // The agenda from 8 December has a heading level 3 for each day with items.
    await expect(page.getByRole("heading", { level: 3, name: "Tuesday, 8 December 2026", exact: true }), "calendar-agenda-heading-missing").toBeVisible();
    await expect(page.getByRole("heading", { level: 3, name: "Friday, 11 December 2026", exact: true }), "calendar-agenda-empty-day-shown").toHaveCount(0);
    // 29 February 2028 is a Tuesday and has one all-day item.
    await expect(page.getByRole("cell", { name: /^Tuesday, 29 February 2028, 1 item$/ }), "calendar-leap-day-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-calendar-view week and leap day");
  });

  test("litespec-calendar-view draws the other time zone, the empty month and every state", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-calendar-view", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[1],
    });
    // 14:30 UTC on 10 December is 01:30 on 11 December in Sydney.
    await expect(page.getByRole("cell", { name: /^Friday, 11 December 2026, 1 item$/ }), "calendar-zone-day-wrong").toBeVisible();
    // July 2026 starts on Monday 29 June and ends on Sunday 2 August: five weeks.
    await expect(page.getByRole("table", { name: "July 2026", exact: true }).first().locator("tbody > tr"), "calendar-empty-month-weeks").toHaveCount(5);
    await expect(page.getByText("Dates did not load", { exact: true }), "calendar-error-missing").toBeVisible();
    await expect(page.getByText("Nothing dated yet", { exact: true }), "calendar-empty-missing").toBeVisible();
    await expect(page.getByText("Loading dates", { exact: true }).first(), "calendar-loading-missing").toBeAttached();
    await expectNoHorizontalOverflow(page, "litespec-calendar-view states at 768 px");
    expectNoCollectedErrors(collected, "litespec-calendar-view states");
  });

  test("litespec-ticket-view prints without its actions, keeps the reference as selectable text, and draws no graphic for a cancelled ticket", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-ticket-view", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const cancelled = page.locator("article", {
      has: page.getByRole("heading", { name: "Reading room reservation, cancelled", exact: true }),
    });
    await expect(cancelled.getByText("This ticket was cancelled. It is not valid for entry."), "ticket-void-banner-missing").toBeVisible();
    await expect(cancelled.getByRole("img", { name: "Placeholder code graphic" }), "ticket-void-draws-a-graphic").toHaveCount(0);
    const reference = page.getByText("RR-2612-4471-0093", { exact: true }).first();
    await expect(reference, "ticket-reference-not-text").toBeVisible();
    await expect(reference, "ticket-reference-not-selectable").toHaveCSS("user-select", "all");
    await expect(page.getByRole("button", { name: "Print", exact: true }).first(), "ticket-print-button-missing-on-screen").toBeVisible();
    await page.emulateMedia({ media: "print" });
    await expect(page.getByRole("button", { name: "Print", exact: true }).first(), "ticket-print-button-still-drawn").toBeHidden();
    await expect(reference, "ticket-reference-hidden-in-print").toBeVisible();
    await expect(page.getByRole("heading", { name: "Reading room reservation", exact: true }).first(), "ticket-title-hidden-in-print").toBeVisible();
    await page.emulateMedia({ media: "screen" });
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-ticket-view at 390 px");
    expectNoCollectedErrors(collected, "litespec-ticket-view");
  });

  test("litespec-theme-contrast-helpers shows a failing pair as text with its ratio, and a suggestion makes it pass", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-theme-contrast-helpers", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const row = page.locator("li", { has: page.getByText("Foreground on background", { exact: true }) });
    await expect(row.getByText("4.47:1", { exact: true }), "contrast-failing-ratio-not-printed").toBeVisible();
    await expect(row.getByText("Fails, needs 4.5:1", { exact: true }), "contrast-failing-pair-not-named-in-text").toBeVisible();
    await page.getByRole("button", { name: "Suggest a passing color: Foreground on background", exact: true }).click();
    await expect(row.getByText("Passes, needs 4.5:1", { exact: true }), "contrast-suggestion-did-not-pass").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-theme-contrast-helpers at 390 px");
    expectNoCollectedErrors(collected, "litespec-theme-contrast-helpers");
  });

  test("litespec-document-viewer keeps one frame height in every state and draws each kind as its media type reads", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-document-viewer", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const frames = page.locator("section[aria-label='Receipt'] > div:last-child");
    await expect(frames, "document-viewer-frame-count").toHaveCount(8);
    const heights = await frames.evaluateAll((nodes) => nodes.map((node) => Math.round(node.getBoundingClientRect().height)));
    expect(new Set(heights).size, "document-viewer-frame-height-differs-between-states").toBe(1);
    await expect(page.getByText("No document attached").first(), "document-viewer-none-missing").toBeVisible();
    await expect(page.getByText("The document cannot be shown").first(), "document-viewer-broken-image-not-unavailable").toBeVisible();
    await expect(page.getByRole("button", { name: "Attach receipt" }).first(), "document-viewer-none-action-missing").toBeVisible();
    await expect(page.getByText("Trip-expenses.xlsx", { exact: true }), "document-viewer-file-name-missing").toBeVisible();
    await expect(page.getByRole("link", { name: "Open" }).first(), "document-viewer-open-link-missing").toHaveAttribute("rel", "noopener noreferrer");
    await expectNoHorizontalOverflow(page, "litespec-document-viewer at 1280 px");
    expectNoCollectedErrors(collected, "litespec-document-viewer");
  });

  test("litespec-document-viewer zoom stops at 50 and 300 percent and the keyboard operates the zoom and fit controls", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-document-viewer", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const zoomIn = page.getByRole("button", { name: "Zoom in" }).first();
    await zoomIn.focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText("125%", { exact: true }).first(), "document-viewer-zoom-in-by-keyboard").toBeVisible();
    for (let step = 0; step < 10; step += 1) await zoomIn.click();
    await expect(page.getByText("300%", { exact: true }).first(), "document-viewer-zoom-maximum").toBeVisible();
    const zoomOut = page.getByRole("button", { name: "Zoom out" }).first();
    for (let step = 0; step < 12; step += 1) await zoomOut.click();
    await expect(page.getByText("50%", { exact: true }).first(), "document-viewer-zoom-minimum").toBeVisible();
    await page.getByRole("button", { name: "Fit to frame" }).first().focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText("100%", { exact: true }).first(), "document-viewer-fit-by-keyboard").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-document-viewer zoom at 390 px");
    expectNoCollectedErrors(collected, "litespec-document-viewer zoom");
  });

  test("litespec-document-viewer runs its Retry control by keyboard and draws no overflow at 320 px", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-document-viewer", {
      theme: "dark",
      stress: true,
      viewport: { width: 320, height: 800 },
    });
    const retry = page.getByRole("button", { name: "Try again" }).first();
    await retry.focus();
    await page.keyboard.press("Enter");
    await expect(page.getByText("Try again pressed.", { exact: true }).first(), "document-viewer-retry-by-keyboard").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-document-viewer at 320 px");
    expectNoCollectedErrors(collected, "litespec-document-viewer 320 px");
  });

  test("litespec-import-mapper matches columns by alias and a remap updates the sample of the field", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-import-mapper", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const mapping = page.locator("section[aria-label='Mapping']");
    const category = mapping.getByLabel("Category", { exact: false });
    await expect(category, "import-mapper-alias-category-not-matched").toHaveValue("2");
    await expect(mapping.getByText("Travel, Meals, Lodging"), "import-mapper-sample-missing").toBeVisible();
    await category.selectOption({ label: "Bedrag" });
    await expect(mapping.getByText("42.00, 37.00, 129.90"), "import-mapper-remap-sample-not-updated").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-import-mapper map stage at 1280 px");
    expectNoCollectedErrors(collected, "litespec-import-mapper map stage");
  });

  test("litespec-import-mapper holds review while a required field has no column and names it", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-import-mapper", {
      theme: "dark",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const blocked = page.locator("section[aria-label='Blocked review']");
    await expect(blocked.getByText("Map a column to continue: Category", { exact: false }), "import-mapper-blocked-notice-missing").toBeVisible();
    await expect(blocked.getByText("Not ready to commit", { exact: true }), "import-mapper-unmapped-required-not-blocked").toBeVisible();
    const ready = page.locator("section[aria-label='Review']");
    await expect(ready.getByText("Ready to commit", { exact: true }), "import-mapper-complete-mapping-not-ready").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-import-mapper blocked review at 390 px");
    expectNoCollectedErrors(collected, "litespec-import-mapper blocked review");
  });

  test("litespec-import-mapper names each error by row, field and reason, and counts the rows", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-import-mapper", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const review = page.locator("section[aria-label='Review']");
    await expect(review.getByText("4 rows", { exact: true }), "import-mapper-row-count-wrong").toBeVisible();
    await expect(review.getByText("2 valid", { exact: true }), "import-mapper-valid-count-wrong").toBeVisible();
    await expect(review.getByText("2 with an error", { exact: true }), "import-mapper-error-count-wrong").toBeVisible();
    await expect(review.getByRole("link", { name: "Row 3, Date: Not a valid date", exact: true }), "import-mapper-date-error-missing").toBeVisible();
    await expect(review.getByRole("link", { name: "Row 4, Category: Not one of the choices", exact: true }), "import-mapper-choice-error-missing").toBeVisible();
    await expect(review.getByRole("link", { name: "Row 4, Amount: Too many decimals for the currency", exact: true }), "import-mapper-decimal-error-missing").toBeVisible();
    await expect(review.getByText("more errors", { exact: false }), "import-mapper-more-line-at-limit").toHaveCount(0);
    await expect(review.getByText("Error: Not a valid date", { exact: true }), "import-mapper-invalid-cell-not-marked").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-import-mapper review at 1280 px");
    expectNoCollectedErrors(collected, "litespec-import-mapper review");
  });

  test("litespec-import-mapper shows only the preview rows at its limit of a 5,000 line file", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-import-mapper", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const long = page.locator("section[aria-label='Long file']");
    await expect(long.locator("tbody tr"), "import-mapper-preview-not-at-limit").toHaveCount(5);
    await expect(long.getByText("5 of 5000 rows shown", { exact: true }), "import-mapper-preview-count-missing").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-import-mapper long file at 390 px");
    expectNoCollectedErrors(collected, "litespec-import-mapper long file");
  });

  test("litespec-import-mapper draws its empty, loading and error states with no overflow at 320 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-import-mapper", {
      theme: "dark",
      stress: true,
      viewport: { width: 320, height: 800 },
    });
    await expect(page.getByText("The file is empty", { exact: true }), "import-mapper-empty-state-missing").toBeVisible();
    await expect(page.getByText("Reading the file", { exact: true }), "import-mapper-loading-state-missing").toBeVisible();
    await expect(page.getByText("The file could not be read", { exact: true }), "import-mapper-error-state-missing").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-import-mapper states at 320 px");
    expectNoCollectedErrors(collected, "litespec-import-mapper states 320 px");
  });

  test("litespec-review-and-confirm presses confirm once on a double activation", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-review-and-confirm", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Submit expense", exact: true }).dblclick();
    await expect(page.getByText("Confirmed: 1", { exact: true }), "review-confirm-double-press-not-once").toBeVisible();
    await expect(page.getByRole("button", { name: "Submit expense", exact: true }), "review-confirm-not-enabled-after-press").toBeEnabled();
    await expect(page.getByText("Confirmed: 2", { exact: true }), "review-confirm-second-press-ran").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-review-and-confirm double press");
  });

  test("litespec-review-and-confirm names each change link by its answer and runs a button change with its name", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-review-and-confirm", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.getByRole("link", { name: "Change Amount", exact: true }), "review-confirm-anchor-change-unnamed").toHaveAttribute(
      "href",
      "#amount",
    );
    await expect(page.getByRole("link", { name: "Change Account", exact: true }), "review-confirm-account-change-unnamed").toBeVisible();
    await page.getByRole("button", { name: "Change File", exact: true }).click();
    await expect(page.getByText("receipt change pressed", { exact: true }), "review-confirm-button-change-did-not-run").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-review-and-confirm change links");
  });

  test("litespec-review-and-confirm moves focus to the refusal when it appears", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-review-and-confirm", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await page.getByRole("button", { name: "Refused", exact: true }).click();
    await expect(page.locator('[data-slot="review-alert"]'), "review-confirm-refusal-not-focused").toBeFocused();
    await expect(page.getByText("Attach a receipt", { exact: true }), "review-confirm-refusal-text-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-review-and-confirm refusal focus");
  });

  test("litespec-review-and-confirm tabs through the answers, then back, then confirm", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-review-and-confirm", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("link", { name: "Change Description", exact: true }).focus();
    const order = [
      page.getByRole("link", { name: "Change Amount", exact: true }),
      page.getByRole("button", { name: "Change File", exact: true }),
      page.getByRole("link", { name: "Change Account", exact: true }),
      page.getByRole("button", { name: "Back", exact: true }),
      page.getByRole("button", { name: "Submit expense", exact: true }),
    ];
    for (const next of order) {
      await page.keyboard.press("Tab");
      await expect(next, "review-confirm-keyboard-order").toBeFocused();
    }
    expectNoCollectedErrors(collected, "litespec-review-and-confirm keyboard order");
  });

  test("litespec-review-and-confirm draws long text and money without overflow at 320 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-review-and-confirm", {
      theme: "dark",
      stress: true,
      viewport: { width: 320, height: 800 },
    });
    await expect(page.locator("dd", { hasText: "EUR 48.90" }), "review-confirm-money-not-formatted").toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-review-and-confirm at 320 px");
    expectNoCollectedErrors(collected, "litespec-review-and-confirm stress 320 px");
  });

  test("litespec-file-upload opens the picker from Choose by keyboard alone", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const choose = page.getByRole("button", { name: "Choose file", exact: true }).first();
    for (let step = 0; step < 60; step++) {
      if ((await page.evaluate(() => document.activeElement?.textContent?.trim())) === "Choose file") break;
      await page.keyboard.press("Tab");
    }
    await expect(choose, "file-upload-choose-not-reachable-by-tab").toBeFocused();
    const [chooser] = await Promise.all([page.waitForEvent("filechooser"), page.keyboard.press("Enter")]);
    expect(chooser, "file-upload-enter-did-not-open-picker").toBeTruthy();
    expectNoCollectedErrors(collected, "litespec-file-upload keyboard");
  });

  test("litespec-file-upload uploads a chosen file, announces progress at quarters and names it when done", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator('input[type="file"]').first().setInputFiles({
      name: "contract.pdf",
      mimeType: "application/pdf",
      buffer: Buffer.alloc(2048),
    });
    await expect(page.getByText("Uploading, 25 percent", { exact: true }).first(), "file-upload-quarter-not-announced").toBeAttached({ timeout: 3000 });
    await expect(page.getByText("Upload complete", { exact: true }).first(), "file-upload-done-missing").toBeVisible({ timeout: 6000 });
    await expect(page.getByText("contract.pdf", { exact: true }).first(), "file-upload-name-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-file-upload upload");
  });

  test("litespec-file-upload cancels an upload and returns to the choice with no value", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator('input[type="file"]').nth(3).setInputFiles({
      name: "hold.pdf",
      mimeType: "application/pdf",
      buffer: Buffer.alloc(2048),
    });
    await page.getByRole("button", { name: "Cancel upload", exact: true }).click();
    await expect(page.getByRole("button", { name: "Choose file", exact: true }).nth(2), "file-upload-cancel-did-not-return").toBeVisible();
    await expect(page.getByText("hold.pdf", { exact: true }), "file-upload-cancelled-file-still-shown").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-file-upload cancel");
  });

  test("litespec-file-upload removes a held file, offers Undo and restores it", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Remove file", exact: true }).first().click();
    await expect(page.getByText("receipt-march.pdf removed.", { exact: true }), "file-upload-removal-not-announced").toBeVisible();
    await page.getByRole("button", { name: "Undo", exact: true }).click();
    await expect(page.getByText("receipt-march.pdf", { exact: true }).first(), "file-upload-undo-did-not-restore").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-file-upload undo");
  });

  test("litespec-file-upload refuses a wrong type and a large file before upload and keeps the previous file", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator('input[type="file"]').nth(1).setInputFiles({
      name: "setup.exe",
      mimeType: "application/x-msdownload",
      buffer: Buffer.alloc(2048),
    });
    await expect(page.getByText("The selected file must be one of: application/pdf.", { exact: true }).first(), "file-upload-wrong-type-not-shown").toBeVisible();
    await expect(page.getByText("receipt-march.pdf", { exact: true }).first(), "file-upload-previous-file-lost").toBeVisible();
    await page.locator('input[type="file"]').first().setInputFiles({
      name: "scan.pdf",
      mimeType: "application/pdf",
      buffer: Buffer.alloc(6 * 1024 * 1024),
    });
    await expect(page.getByText("The selected file must be smaller than 5 MB.", { exact: true }).first(), "file-upload-too-large-not-shown").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-file-upload refusals");
  });

  test("litespec-file-upload shows the failure of an upload and keeps the previous value", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator('input[type="file"]').nth(2).setInputFiles({
      name: "broken.pdf",
      mimeType: "application/pdf",
      buffer: Buffer.alloc(2048),
    });
    await expect(page.getByText("The file could not be uploaded. Try again.", { exact: true }).first(), "file-upload-failure-not-shown").toBeVisible({ timeout: 6000 });
    expectNoCollectedErrors(collected, "litespec-file-upload failure");
  });

  test("litespec-file-upload opens the held file through its Open action", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "Open document", exact: true }).first().click();
    await expect(page.getByText("Opened:", { exact: false }).getByText("receipt-march.pdf", { exact: true }), "file-upload-open-not-run").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-file-upload open");
  });

  test("litespec-file-upload with a long name and a large size keeps no overflow at 320 px and 390 px", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-file-upload", {
      theme: "light",
      stress: true,
      viewport: { width: 320, height: 800 },
    });
    await expectNoHorizontalOverflow(page, "litespec-file-upload at 320 px");
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-file-upload at 390 px");
    expectNoCollectedErrors(collected, "litespec-file-upload long");
  });

  test("litespec-money draws each pattern, a negative in red only under the red pattern, a dash for no amount, and the total", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-money", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.getByText("EUR 48.90", { exact: true }).first(), "money-amount-not-formatted").toBeVisible();
    await expect(page.getByText("JPY 1,200", { exact: true }).first(), "money-zero-decimals-not-formatted").toBeVisible();
    const redNegative = page.getByText("USD \u221212.50", { exact: true }).first();
    const plainNegative = page.getByText("USD -12.50", { exact: true }).first();
    await expect(redNegative, "money-true-minus-missing").toBeVisible();
    const redColor = await redNegative.evaluate((el) => getComputedStyle(el).color);
    const plainColor = await plainNegative.evaluate((el) => getComputedStyle(el).color);
    expect(redColor, "money-negative-not-red").not.toBe(plainColor);
    await expect(page.getByText("USD 60.40", { exact: true }), "money-total-not-shown").toBeVisible();
    await expect(page.getByText("No amount", { exact: true }).first(), "money-null-name-missing").toBeAttached();
    await expectNoHorizontalOverflow(page, "litespec-money at 1280 px");
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-money at 390 px");
    expectNoCollectedErrors(collected, "litespec-money");
  });

  test("litespec-money-input rejects a third decimal in USD, binds a valid amount on blur, and reads a Dutch paste", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-money-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const usd = page.getByRole("textbox", { name: "Amount in US dollars", exact: true });
    await expect(usd, "money-input-textbox-missing").toBeVisible();
    await usd.fill("12.345");
    await usd.blur();
    await expect(usd, "money-input-too-many-not-flagged").toHaveAttribute("aria-invalid", "true");
    const errorIds = (await usd.getAttribute("aria-describedby")) ?? "";
    const errorText = await page.evaluate(
      (ids) => ids.split(" ").map((id) => document.getElementById(id)?.textContent ?? "").join(" "),
      errorIds,
    );
    expect(errorText, "money-input-error-not-described").toContain("Enter no more decimals than the currency has.");
    await expect(page.getByText("USD amount: (none)"), "money-input-invalid-bound").toBeVisible();

    await usd.fill("12.34");
    await usd.blur();
    await expect(usd, "money-input-valid-flagged").not.toHaveAttribute("aria-invalid", "true");
    await expect(page.getByText("USD amount: 12.34"), "money-input-valid-not-bound").toBeVisible();
    await expect(page.locator('input[name="usd"]'), "money-input-hidden-value").toHaveValue("12.34");

    const dutch = page.getByRole("textbox", { name: "Amount in Dutch format", exact: true });
    await dutch.fill("1.234,50");
    await dutch.blur();
    await expect(dutch, "money-input-dutch-not-normalized").toHaveValue("1234,50");
    await expect(page.locator('input[name="usd"]'), "money-input-dutch-binding").toHaveValue("12.34");

    await expectNoHorizontalOverflow(page, "litespec-money-input at 1280 px");
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-money-input at 390 px");
    expectNoCollectedErrors(collected, "litespec-money-input");
  });

  test("litespec-money-input is reached by Tab and names a caller error through its description", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-money-input", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const usd = page.getByRole("textbox", { name: "Amount in US dollars", exact: true });
    let reached = false;
    for (let press = 0; press < 40 && !reached; press += 1) {
      await page.keyboard.press("Tab");
      reached = await usd.evaluate((el) => el === document.activeElement);
    }
    expect(reached, "money-input-not-reachable-by-tab").toBe(true);

    const caller = page.getByRole("textbox", { name: "Amount with an error from the form", exact: true });
    await expect(caller, "money-input-caller-error-not-flagged").toHaveAttribute("aria-invalid", "true");
    const ids = (await caller.getAttribute("aria-describedby")) ?? "";
    const described = await page.evaluate(
      (value) => value.split(" ").map((id) => document.getElementById(id)?.textContent ?? "").join(" "),
      ids,
    );
    expect(described, "money-input-caller-error-not-described").toContain("The approver has already paid this amount.");
  });

  test("litespec-wizard-stepper shows nine steps, one current step and one progress bar", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-wizard-stepper", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const nav = page.getByRole("navigation", { name: "Nine step progress", exact: true });
    await expect(nav, "wizard-nine-step-nav-missing").toBeVisible();
    await expect(nav.getByRole("listitem"), "wizard-nine-step-count").toHaveCount(9);
    await expect(nav.locator('[aria-current="step"]'), "wizard-current-step-count").toHaveCount(1);
    const bar = nav.getByRole("progressbar");
    await expect(bar, "wizard-progressbar-missing").toHaveAttribute("aria-valuemin", "0");
    await expect(bar, "wizard-progressbar-max").toHaveAttribute("aria-valuemax", "100");
    const percent = Number(await bar.getAttribute("aria-valuenow"));
    expect(percent >= 0 && percent <= 100, "wizard-progress-out-of-range").toBe(true);
    await expect(nav.getByText(`${percent}%`, { exact: true }), "wizard-percent-text-mismatch").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-wizard-stepper");
  });

  test("litespec-attention-chips links to its list, selects through onSelect and leaves a chip with no target non-interactive", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-attention-chips", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(
      page.getByRole("link", { name: /Pending approvals/ }).first(),
      "chip-link-missing",
    ).toHaveAttribute("href", "#demo-approvals");

    await page.getByRole("button", { name: /Draft expenses/ }).click();
    await expect(
      page.getByText("Opened the draft expenses from the chip button.", { exact: true }),
      "chip-select-status-missing",
    ).toBeVisible();

    await expect(
      page.getByText("Policy updates").first(),
      "chip-without-target-text-missing",
    ).toBeVisible();
    await expect(
      page.getByRole("button", { name: /Policy updates/ }),
      "chip-without-target-is-button",
    ).toHaveCount(0);
    await expect(
      page.getByRole("link", { name: /Policy updates/ }),
      "chip-without-target-is-link",
    ).toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-attention-chips");
  });

  test("litespec-underline-tabs navigation mode renders links, not tabs, and an empty list draws nothing", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-underline-tabs", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const nav = page.getByRole("navigation", { name: "Workspace sections", exact: true });
    await expect(nav, "underline-navigation-missing").toBeVisible();
    await expect(nav.getByRole("tab"), "underline-navigation-renders-tabs").toHaveCount(0);
    await expect(
      nav.getByRole("link", { name: /^Overview/ }),
      "underline-navigation-link-missing",
    ).toBeVisible();
    await expect(
      nav.locator('[aria-current]:not([aria-current="false"])'),
      "underline-navigation-current-count",
    ).toHaveCount(1);

    await expect(
      page.getByRole("tablist", { name: "Project sections", exact: true }),
      "underline-tabs-mode-missing",
    ).toBeVisible();
    await expect(
      page.getByRole("tablist", { name: "Empty sections", exact: true }),
      "underline-empty-list-draws-tabs",
    ).toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-underline-tabs navigation");
  });

  test("litespec-action-banner-strip renders a banner with no description, pills or actions in both variants", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-action-banner-strip", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(
      page.getByText("Title only, with no description, pills or actions", { exact: true }),
      "banner-title-only-count",
    ).toHaveCount(2);
    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-action-banner-strip at 390px title only");
    expectNoCollectedErrors(collected, "litespec-action-banner-strip title only");
  });

  test("litespec-shell-sidebar marks one current item as the path changes", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-shell-sidebar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // Breadcrumb pages carry aria-current on a span, so only sidebar links and buttons are counted.
    const sidebarCurrent = page.locator(
      'a[aria-current]:not([aria-current="false"]), button[aria-current]:not([aria-current="false"])',
    );
    await expect(sidebarCurrent, "shell-current-count-overview").toHaveCount(1);
    await expect(page.getByRole("main"), "shell-main-count-overview").toHaveCount(1);

    await page.getByRole("button", { name: "Summary", exact: true }).click();
    await expect(sidebarCurrent, "shell-current-count-summary").toHaveCount(1);
    await expect(
      page.getByRole("link", { name: "Summary", exact: true }),
      "shell-summary-not-current",
    ).toHaveAttribute("aria-current");

    await page.getByRole("button", { name: "None", exact: true }).click();
    await expect(sidebarCurrent, "shell-current-count-none").toHaveCount(0);
    expectNoCollectedErrors(collected, "litespec-shell-sidebar current item");
  });

  test("litespec-auth-page renders one main inside and outside the app shell", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-auth-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[1],
    });
    await expect(page.getByRole("main"), "auth-page-main-count-first").toHaveCount(1);
    await page.getByRole("switch", { name: "Inside app shell", exact: true }).click();
    await expect(page.getByRole("main"), "auth-page-main-count-second").toHaveCount(1);
    expectNoCollectedErrors(collected, "litespec-auth-page main");
  });

  test("litespec-auth-page reveals the password on the toggle and keeps the value", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-auth-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const password = page.locator("#field-password");
    await password.fill("library");
    await expect(password, "auth-password-not-hidden-by-default").toHaveAttribute("type", "password");
    const toggle = page.getByRole("button", { name: "Show password", exact: true });
    await expect(toggle, "auth-reveal-not-pressed").toHaveAttribute("aria-pressed", "false");
    await toggle.click();
    await expect(password, "auth-password-not-revealed").toHaveAttribute("type", "text");
    await expect(password, "auth-reveal-lost-value").toHaveValue("library");
    await expect(page.getByRole("button", { name: "Hide password", exact: true }), "auth-hide-name-missing").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await page.getByRole("button", { name: "Hide password", exact: true }).click();
    await expect(password, "auth-password-not-hidden-again").toHaveAttribute("type", "password");
    expectNoCollectedErrors(collected, "litespec-auth-page reveal");
  });

  test("litespec-auth-page moves focus to the error summary on a blank submit and keeps a wrong sign-in's email", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-auth-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator('[data-command="library-app.sign-in"]').click();
    await expect(page.locator('[data-slot="error-summary"]'), "auth-summary-not-focused").toBeFocused();
    await expect(
      page.getByRole("link", { name: "Enter your email", exact: true }),
      "auth-summary-link-missing",
    ).toBeVisible();
    await page.locator("#field-email").fill("ava@example.org");
    await page.locator("#field-password").fill("wrong-password");
    await page.locator('[data-command="library-app.sign-in"]').click();
    await expect(
      page.getByText("The email and password do not match", { exact: false }),
      "auth-refusal-missing",
    ).toBeVisible();
    await expect(page.locator("#field-email"), "auth-refusal-cleared-email").toHaveValue("ava@example.org");
    expectNoCollectedErrors(collected, "litespec-auth-page refusal");
  });

  test("litespec-auth-page signs in by keyboard alone", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-auth-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.locator("#field-email").focus();
    await page.keyboard.type("ava@example.org");
    await page.locator("#field-password").focus();
    await page.keyboard.type("library");
    await page.keyboard.press("Enter");
    await expect(page.getByText("Signed in as ava@example.org", { exact: false }), "auth-keyboard-sign-in-missing").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-auth-page keyboard sign-in");
  });

  test("litespec-outcome-page has one h1 and one primary next command", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-outcome-page", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await expect(page.getByRole("heading", { level: 1 }), "outcome-h1-count").toHaveCount(1);
    await expect(page.locator('[data-region="next"] [data-primary]'), "outcome-primary-count").toHaveCount(1);
    await expect(page.locator('[data-region="next"] [data-command]'), "outcome-command-count").toHaveCount(3);
    await expectNoHorizontalOverflow(page, "litespec-outcome-page at 390 px");
    expectNoCollectedErrors(collected, "litespec-outcome-page h1 and primary");
  });

  test("litespec-landing-page has one h1 and one primary command, and the command runs", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-landing-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.getByRole("heading", { level: 1 }), "landing-h1-count").toHaveCount(1);
    await expect(page.locator('[data-region="next"] [data-command]'), "landing-primary-count").toHaveCount(1);
    await page.locator('[data-region="next"] [data-command]').click();
    await expect(page.getByText("Opened sign in.", { exact: true }), "landing-primary-did-not-run").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-landing-page primary");
  });

  test("litespec-detail-drawer fills the phone width less the gutter, scales with size on desktop, and returns focus to its opener", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    // The page gutter at phone width is 4 spacing units, 16 px on each side (the spacing roles of the composition plan).
    const PHONE_GUTTER_PX = 16;
    await gotoPreview(page, "litespec-detail-drawer", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    const opener = page.getByRole("listitem").first().getByRole("button").first();
    await opener.click();
    const sheet = page.getByRole("dialog");
    await expect(sheet, "detail-drawer-not-open-at-phone").toBeVisible();
    const phoneBox = await sheet.boundingBox();
    expect(phoneBox, "detail-drawer-box-missing-at-phone").not.toBeNull();
    expect(
      Math.abs((phoneBox?.width ?? 0) - (VIEWPORTS[0].width - 2 * PHONE_GUTTER_PX)),
      "detail-drawer-phone-width-off",
    ).toBeLessThanOrEqual(1);
    await page.keyboard.press("Escape");
    await expect(sheet, "detail-drawer-not-closed").toHaveCount(0);
    await expect(opener, "detail-drawer-focus-not-returned").toBeFocused();

    await page.setViewportSize(VIEWPORTS[2]);
    const group = page.getByRole("group", { name: "Drawer size", exact: true });
    const widthAt = async (label: string): Promise<number> => {
      await group.getByRole("button", { name: label, exact: true }).click();
      await opener.click();
      const box = await sheet.boundingBox();
      await page.keyboard.press("Escape");
      await expect(sheet).toHaveCount(0);
      return box?.width ?? 0;
    };
    const smallWidth = await widthAt("SM");
    const largeWidth = await widthAt("LG");
    expect(largeWidth, "detail-drawer-size-ignored").toBeGreaterThan(smallWidth);
    expectNoCollectedErrors(collected, "litespec-detail-drawer");
  });

});

test.describe("layout primitive behavior", () => {
  // Expected values come from the layout contract: a Split puts the aside beside
  // the main column from a container width of 32rem and stacks it below that;
  // a Grid fits as many equal items to a row as its minimum width allows, and one
  // item to a row when the container is narrower than that width; a Section's
  // heading is one level below its parent's, starting at h2.
  test("litespec-split puts the aside beside the main column in a wide container and below it in a narrow one", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-split", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const splits = page.locator('[data-region="split"]');
    // The demo lists aside end then start for sm, md and lg widths, then a narrow container.
    const sideBySide = async (index: number) => {
      const split = splits.nth(index);
      const main = await split.locator('[data-region="split-main"]').boundingBox();
      const aside = await split.locator('[data-region="split-aside"]').boundingBox();
      return { main, aside };
    };
    const end = await sideBySide(0);
    expect(end.main, "split-main-missing").not.toBeNull();
    expect(end.aside, "split-aside-missing").not.toBeNull();
    expect(end.aside!.x, "split-end-aside-not-after-main").toBeGreaterThan(
      end.main!.x + end.main!.width - 1,
    );
    expect(Math.abs(end.aside!.y - end.main!.y), "split-end-aside-not-on-main-row").toBeLessThan(2);
    expect(end.aside!.width, "split-sm-aside-width").toBeCloseTo(256, 0);

    const start = await sideBySide(3);
    expect(start.aside!.x, "split-start-aside-not-before-main").toBeLessThan(start.main!.x);
    expect(Math.abs(start.aside!.y - start.main!.y), "split-start-aside-not-on-main-row").toBeLessThan(2);

    const narrow = await sideBySide(6);
    expect(narrow.aside!.y, "split-narrow-aside-not-below-main").toBeGreaterThanOrEqual(
      narrow.main!.y + narrow.main!.height - 1,
    );

    await page.setViewportSize(VIEWPORTS[0]);
    const phone = await sideBySide(0);
    expect(phone.aside!.y, "split-phone-aside-not-below-main").toBeGreaterThanOrEqual(
      phone.main!.y + phone.main!.height - 1,
    );
    expectNoCollectedErrors(collected, "litespec-split");
  });

  test("litespec-grid fits several items to a row when wide and one to a row when narrow", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-grid", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const rowsOf = async (index: number): Promise<number> => {
      const items = await page
        .locator('[data-region="grid"]')
        .nth(index)
        .locator(":scope > *")
        .evaluateAll((nodes) => nodes.map((node) => Math.round(node.getBoundingClientRect().top)));
      return new Set(items).size;
    };
    // The first grid holds three items at min xs: all three fit on one row at 1280 px.
    expect(await rowsOf(0), "grid-wide-items-not-on-one-row").toBe(1);
    await page.setViewportSize(VIEWPORTS[0]);
    // At 390 px the md and lg grids hold one item to a row, so three items take three rows.
    expect(await rowsOf(2), "grid-phone-md-not-one-per-row").toBe(3);
    expect(await rowsOf(3), "grid-phone-lg-not-one-per-row").toBe(3);
    expectNoCollectedErrors(collected, "litespec-grid");
  });

  test("litespec-section sets each heading one level below its parent, starting at h2", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-section", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(page.getByRole("heading", { level: 2, name: "Project overview" })).toBeVisible();
    await expect(page.getByRole("heading", { level: 3, name: "Activity" })).toBeVisible();
    await expect(page.getByRole("heading", { level: 4, name: "Owners" })).toBeVisible();
    await expect(page.getByRole("heading", { level: 5, name: "Reviewers and approvers" })).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-section");
  });
});

test.describe("litespec-report-page", () => {
  test("Apply stays disabled until a parameter changes, then runs once and states the applied parameters once", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const apply = page.getByRole("button", { name: "Apply", exact: true });
    await expect(apply, "report-apply-enabled-before-a-change").toBeDisabled();
    await page.getByLabel("May", { exact: true }).check();
    await expect(apply, "report-apply-disabled-after-a-change").toBeEnabled();
    await apply.click();
    await expect(page.getByText("Applied 1 times. Exported 0 times. Retried 0 times.", { exact: true }), "report-apply-not-run-once").toBeVisible();
    await expect(apply, "report-apply-enabled-after-running").toBeDisabled();
    await expect(page.getByText(/^Showing /), "report-applied-sentence-not-stated-once").toHaveCount(1);
    await expect(page.getByText("Showing May, refunds left out.", { exact: true })).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-report-page apply");
  });

  test("the totals row sums the money and quantity columns exactly", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    // 12.50 + 40.00 - 3.25 + 0.10 + 7.65 + 120.00 = 177.00; lines 1 + 2 + 1 + 1 + 3 + 1 = 9.
    const foot = page.locator("tfoot");
    await expect(foot, "report-total-money-not-exact").toContainText("USD 177.00");
    await expect(foot, "report-total-quantity-not-exact").toContainText("9");
    expectNoCollectedErrors(collected, "litespec-report-page totals");
  });

  test("a negative amount is drawn with a true minus in the destructive colour", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const negative = page.getByText("USD \u22123.25", { exact: true });
    const positive = page.getByText("USD 12.50", { exact: true });
    await expect(negative, "report-negative-not-true-minus").toBeVisible();
    const negativeColor = await negative.evaluate((node) => getComputedStyle(node).color);
    const positiveColor = await positive.evaluate((node) => getComputedStyle(node).color);
    expect(negativeColor, "report-negative-same-colour-as-positive").not.toBe(positiveColor);
    expectNoCollectedErrors(collected, "litespec-report-page negative");
  });

  test("an empty result keeps the parameters on screen", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await page.getByRole("button", { name: "empty", exact: true }).click();
    await expect(page.getByText("No expenses in this period", { exact: true })).toBeVisible();
    await expect(page.getByLabel("Include refunds")).toBeVisible();
    expectNoCollectedErrors(collected, "litespec-report-page empty");
  });

  test("an export draws its command and runs once when pressed", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const exportButton = page.locator('[data-command="use-case/reporting.export-report"]');
    await expect(exportButton, "report-export-command-missing").toBeVisible();
    await exportButton.click();
    await expect(page.getByText("Applied 0 times. Exported 1 times. Retried 0 times.", { exact: true }), "report-export-not-run").toBeVisible();
    expectNoCollectedErrors(collected, "litespec-report-page export");
  });

  test("a disabled command draws disabled and does not run", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const archive = page.locator('[data-command="use-case/reporting.archive-report"]');
    await expect(archive, "report-disabled-command-missing").toBeVisible();
    await expect(archive, "report-disabled-command-enabled").toBeDisabled();
    expectNoCollectedErrors(collected, "litespec-report-page disabled command");
  });

  test("a wide report with long text keeps its table inside 390 px", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-report-page", {
      theme: "light",
      stress: true,
      viewport: VIEWPORTS[0],
    });
    await expectNoHorizontalOverflow(page, "litespec-report-page at 390 px");
    expectNoCollectedErrors(collected, "litespec-report-page wide");
  });
});
