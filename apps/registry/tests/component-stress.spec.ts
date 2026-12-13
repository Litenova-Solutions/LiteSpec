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
      "litespec-date-input",
      "litespec-multi-select-combobox",
      "litespec-command-palette",
      "litespec-action-banner-strip",
      "litespec-empty-state",
      "litespec-underline-tabs",
      "litespec-detail-drawer",
      "litespec-list-page",
      "litespec-home-page",
      "litespec-wizard-page-layout",
      "litespec-detail-page",
      "litespec-settings-page-layout",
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

  test("litespec-settings-page-layout fits a phone width with no blocking violations", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page-layout", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[0],
    });
    await expectNoHorizontalOverflow(page, "litespec-settings-page-layout at 390px");
    await expectNoBlockingViolations(page, "litespec-settings-page-layout at 390px");
    expectNoCollectedErrors(collected, "litespec-settings-page-layout");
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

  test("litespec-shell-auth renders one main inside and outside the app shell", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-shell-auth", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[1],
    });
    await expect(page.getByRole("main"), "shell-auth-main-count-first").toHaveCount(1);
    await page.getByRole("switch", { name: "Inside app shell", exact: true }).click();
    await expect(page.getByRole("main"), "shell-auth-main-count-second").toHaveCount(1);
    expectNoCollectedErrors(collected, "litespec-shell-auth main");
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
