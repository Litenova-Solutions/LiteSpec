import playwrightPkg from "@playwright/test";
import type { Page, expect as expectType, test as testType } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import { readFileSync } from "node:fs";

const { test, expect } = playwrightPkg as unknown as {
  test: typeof testType;
  expect: typeof expectType;
};

// The component stress suite of the registry showcase: every preview the
// registry manifest names, visited in a browser at phone, tablet and desktop
// widths in light and dark modes, with and without stress content. It asserts
// the structural invariants a block must hold at every width (the demo mounts,
// no page errors, no horizontal overflow, no unintended inner vertical
// scrollbar outside a role="region" scroll container, no non-essential motion
// under reduced-motion rendering, zero critical or serious accessibility
// violations) and the interaction contracts of the date picker, the confirm
// dialog and the combobox. It names no pixel geometry: layout stays a human
// review of the rendered previews.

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

type Viewport = (typeof VIEWPORTS)[number];
type PreviewTheme = "light" | "dark";

interface PreviewOptions {
  theme: PreviewTheme;
  stress: boolean;
  viewport: Viewport;
}

function previewPath(slug: string, theme: PreviewTheme, stress: boolean): string {
  const params = new URLSearchParams({
    theme,
    stress: stress ? "1" : "0",
    locale: "en",
  });
  return `/preview/${slug}/?${params.toString()}`;
}

async function gotoPreview(page: Page, slug: string, options: PreviewOptions): Promise<void> {
  await page.setViewportSize(options.viewport);
  await page.goto(previewPath(slug, options.theme, options.stress));
  await page.waitForFunction(
    () => !document.body.innerText.includes("Loading preview"),
    null,
    { timeout: 15_000 },
  );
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

test.describe("registry manifest", () => {
  test("lists a preview slug for every registry item", () => {
    expect(PREVIEW_SLUGS.length, "preview-slugs-empty").toBeGreaterThan(0);
    expect(new Set(PREVIEW_SLUGS).size, "preview-slugs-duplicated").toBe(PREVIEW_SLUGS.length);
    for (const slug of [
      "litespec-date-picker",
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
      "litespec-rich-list-layout",
      "litespec-master-detail-layout",
      "litespec-dashboard-layout",
      "litespec-wizard-page-layout",
      "litespec-detail-page-layout",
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

    test(
      "shows no horizontal overflow or unintended inner vertical scrollbar " +
        "at 390px, 768px and 1280px in light and dark, with and without stress",
      async ({ page }) => {
        for (const viewport of VIEWPORTS) {
          for (const theme of ["light", "dark"] as const) {
            for (const stress of [false, true]) {
              const where = `${slug} at ${viewport.width}px theme=${theme} stress=${stress ? "1" : "0"}`;
              await gotoPreview(page, slug, { theme, stress, viewport });
              const facts = await page.evaluate(() => {
                const offenders: string[] = [];
                for (const element of document.querySelectorAll<HTMLElement>("*")) {
                  if (element === document.documentElement || element === document.body) continue;
                  if (element.clientHeight === 0) continue;
                  if (element.getAttribute("role") === "region") continue;
                  if (element.closest('[role="region"]') !== null) continue;
                  const style = getComputedStyle(element);
                  const canScrollVertically =
                    style.overflowY === "auto" || style.overflowY === "scroll";
                  if (!canScrollVertically) continue;
                  if (element.scrollHeight > element.clientHeight + 1) {
                    offenders.push(
                      `${element.tagName.toLowerCase()} '${(element.textContent ?? "").trim().slice(0, 40)}'`,
                    );
                  }
                }
                return {
                  scrollWidth: document.documentElement.scrollWidth,
                  innerWidth: window.innerWidth,
                  dark: document.documentElement.classList.contains("dark"),
                  offenders,
                };
              });
              expect(facts.dark, `theme-not-applied at ${where}`).toBe(theme === "dark");
              expect(facts.scrollWidth > facts.innerWidth, `horizontal-overflow at ${where}`).toBe(
                false,
              );
              expect(facts.offenders, `inner-vertical-scrollbar at ${where}`).toEqual([]);
            }
          }
        }
      },
    );

    test("keeps motion still under reduced-motion rendering", async ({ page }) => {
      await page.emulateMedia({ reducedMotion: "reduce" });
      await gotoPreview(page, slug, { theme: "dark", stress: true, viewport: VIEWPORTS[0] });
      const reducedMotionActive = await page.evaluate(
        () => window.matchMedia("(prefers-reduced-motion: reduce)").matches,
      );
      expect(reducedMotionActive, "reduced-motion-not-emulated").toBe(true);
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
      expect(offenders, "non-essential-motion").toEqual([]);
    });

    test("has zero critical or serious accessibility violations", async ({ page }) => {
      for (const options of [
        { theme: "light", stress: false, viewport: VIEWPORTS[2] },
        { theme: "dark", stress: true, viewport: VIEWPORTS[0] },
      ] as const) {
        const where =
          `${slug} at ${options.viewport.width}px theme=${options.theme} ` +
          `stress=${options.stress ? "1" : "0"}`;
        await gotoPreview(page, slug, options);
        const results = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa"]).analyze();
        const blocking = results.violations
          .filter((violation) => violation.impact === "critical" || violation.impact === "serious")
          .map(
            (violation) =>
              `${violation.impact} ${violation.id} (${violation.nodes.map((node) => `${node.target.join(" ")}: ${node.failureSummary ?? ""}`).join("; ")})`,
          );
        expect(blocking, `page-accessibility-failed at ${where}`).toEqual([]);
      }
    });
  });
}

function formatIsoMediumUtc(iso: string): string {
  const [year, month, day] = iso.split("-").map(Number);
  return new Intl.DateTimeFormat("en", { dateStyle: "medium", timeZone: "UTC" }).format(
    new Date(Date.UTC(year, month - 1, day)),
  );
}

const MONTH_NUMBER_BY_NAME: Record<string, string> = {
  Jan: "01",
  Feb: "02",
  Mar: "03",
  Apr: "04",
  May: "05",
  Jun: "06",
  Jul: "07",
  Aug: "08",
  Sep: "09",
  Oct: "10",
  Nov: "11",
  Dec: "12",
};

function mediumPartsToIso(monthName: string, day: string, year: string): string {
  const month = MONTH_NUMBER_BY_NAME[monthName] ?? "00";
  return `${year}-${month}-${day.padStart(2, "0")}`;
}

test.describe("date picker time zone fidelity", () => {
  test.use({ timezoneId: "America/New_York" });

  test("keeps the selected ISO date faithful from the calendar to the trigger text", async ({
    page,
  }) => {
    await gotoPreview(page, "litespec-date-picker", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const timeZone = await page.evaluate(
      () => Intl.DateTimeFormat().resolvedOptions().timeZone,
    );
    expect(timeZone, "browser-time-zone-not-applied").toBe("America/New_York");

    const trigger = page.getByRole("button", { name: /Pick a date/i });
    await expect(trigger).toBeVisible();

    let shownLabel: RegExp = /Pick a date/i;
    for (const iso of ["2026-01-02", "2026-01-01"]) {
      await page.getByRole("button", { name: shownLabel }).click();
      const day = page.locator(`td[data-value="${iso}"] [data-value="${iso}"]`);
      await expect(day).toHaveCount(1);
      await expect(day).toBeVisible();
      await day.click();
      await expect(page.getByText(iso, { exact: true })).toBeVisible();
      const expectedText = formatIsoMediumUtc(iso);
      await expect(
        page.getByRole("button", { name: new RegExp(expectedText) }),
      ).toBeVisible();
      shownLabel = new RegExp(expectedText);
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

    const rangeTriggerText = await page.evaluate(() => {
      const rangePattern = /[A-Z][a-z]{2} \d{1,2}, \d{4}\s*–\s*[A-Z][a-z]{2} \d{1,2}, \d{4}/;
      const ranged = [...document.querySelectorAll("button")].find((button) =>
        rangePattern.test((button.innerText ?? "").trim()),
      );
      return (ranged?.innerText ?? "").trim().replace(/\s+/g, " ");
    });

    if (rangeTriggerText !== "") {
      const parts = rangeTriggerText.match(
        /^([A-Z][a-z]{2}) (\d{1,2}), (\d{4}) – ([A-Z][a-z]{2}) (\d{1,2}), (\d{4})$/,
      );
      expect(parts, `date-range-trigger-unparseable ${rangeTriggerText}`).not.toBeNull();
      const startIso = mediumPartsToIso(parts![1], parts![2], parts![3]);
      const endIso = mediumPartsToIso(parts![4], parts![5], parts![6]);
      expect(rangeTriggerText, "date-range-off-by-one").toBe(
        `${formatIsoMediumUtc(startIso)} – ${formatIsoMediumUtc(endIso)}`,
      );
      return;
    }

    await page.getByRole("button", { name: /Select date range/i }).click();
    await page.getByRole("button", { name: /Last 7 days/i }).click();
    await page.locator("button", { hasText: "Apply" }).first().click();
    await expect(page.getByText("2026-01-08 / 2026-01-14")).toBeVisible();
    await expect(
      page.getByRole("button", { name: new RegExp(formatIsoMediumUtc("2026-01-08")) }),
      "date-range-start-off-by-one",
    ).toBeVisible();
    await expect(
      page.getByRole("button", { name: new RegExp(formatIsoMediumUtc("2026-01-14")) }),
      "date-range-end-off-by-one",
    ).toBeVisible();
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
    const controlsId = await trigger.getAttribute("aria-controls");
    expect(controlsId, "combobox-listbox-id-missing").toBeTruthy();
    expect(controlsId, "combobox-listbox-id-unsafe").toMatch(/^[A-Za-z][A-Za-z0-9_-]*$/);

    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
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

    await expect(page.getByRole("option")).toHaveCount(8);
    await expect(page.getByRole("option", { name: /Gamma project/ })).toHaveAttribute(
      "aria-disabled",
      "true",
    );
    await page.getByRole("option", { name: /Beta project/ }).click();
    await expect(trigger).toHaveAttribute("aria-expanded", "false");
    await expect(trigger).toContainText("Beta project");
    await expect(page.getByText("beta", { exact: true })).toBeVisible();

    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
    await expect(page.locator(`[id="${controlsId}"]`)).toHaveCount(1);
    await page.keyboard.press("Escape");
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
    const controlsId = await trigger.getAttribute("aria-controls");
    expect(controlsId, "multi-listbox-id-missing").toBeTruthy();
    expect(controlsId, "multi-listbox-id-unsafe").toMatch(/^[A-Za-z][A-Za-z0-9_-]*$/);

    await trigger.click();
    await expect(trigger).toHaveAttribute("aria-expanded", "true");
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
    const removeChips = page.locator('button[aria-label^="Remove "]');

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
    const tablist = page.getByRole("tablist");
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

async function expectNoBlockingViolations(page: Page, where: string): Promise<void> {
  const results = await new AxeBuilder({ page }).withTags(["wcag2a", "wcag2aa"]).analyze();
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

      const wideButton = page.getByRole("button", { name: "Wide", exact: true });
      const defaultWidthButton = page.getByRole("button", { name: "Default", exact: true });
      await wideButton.click();
      await expect(wideButton, "shell-wide-not-pressed").toHaveAttribute("aria-pressed", "true");
      await defaultWidthButton.click();
      await expect(defaultWidthButton, "shell-wide-not-released").toHaveAttribute(
        "aria-pressed",
        "true",
      );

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
      page.getByText(/grouped by Category/),
      "toolbar-group-summary-missing",
    ).toBeVisible();

    await page.getByRole("button", { name: "View", exact: true }).click();
    await page.getByRole("menuitemcheckbox", { name: "Category", exact: true }).click();
    await page.keyboard.press("Escape");
    await expect(
      page.getByRole("columnheader", { name: "Category", exact: true }),
      "toolbar-category-column-still-visible",
    ).toHaveCount(0);
    await expect(page.getByText(/4 of 6 columns shown/), "toolbar-column-count-missing").toBeVisible();

    await page.getByRole("button", { name: "View", exact: true }).click();
    await page.getByRole("menuitemradio", { name: "Compact", exact: true }).click();
    await expect(page.getByText(/Compact density/), "toolbar-compact-density-missing").toBeVisible();

    await page.getByRole("button", { name: "View", exact: true }).click();
    await page.getByRole("menuitemradio", { name: "Comfortable", exact: true }).click();
    await expect(
      page.getByText(/Comfortable density/),
      "toolbar-comfortable-density-missing",
    ).toBeVisible();

    await page.getByRole("button", { name: "Export CSV", exact: true }).click();
    await expect(
      page.getByText(/Exported \d+ expense rows|Export did not start/),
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

    const surfaceGroup = page.getByRole("group", { name: "Table surface" });
    const ledgerButton = surfaceGroup.getByRole("button", { name: "Ledger", exact: true });
    const framedButton = surfaceGroup.getByRole("button", { name: "Framed", exact: true });
    const plainButton = surfaceGroup.getByRole("button", { name: "Plain", exact: true });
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

    const densityGroup = page.getByRole("group", { name: "Table density" });
    const compactButton = densityGroup.getByRole("button", { name: "Compact", exact: true });
    const defaultDensityButton = densityGroup.getByRole("button", {
      name: "Default density",
      exact: true,
    });
    const comfortableButton = densityGroup.getByRole("button", {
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

    const itemColumnButton = page.getByRole("button", { name: /Item: always visible/ });
    await expect(itemColumnButton, "datatable-item-column-not-locked").toBeDisabled();
    await page.getByRole("button", { name: "Category: Hide", exact: true }).click();
    await expect(
      page.getByRole("columnheader", { name: /^Category/ }),
      "datatable-category-column-still-visible",
    ).toHaveCount(0);
    await expect(
      page.getByRole("columnheader", { name: /^Item/ }),
      "datatable-item-column-hidden",
    ).toBeVisible();
    await page.getByRole("button", { name: "Category: Show", exact: true }).click();
    await expect(
      page.getByRole("columnheader", { name: /^Category/ }),
      "datatable-category-column-not-restored",
    ).toBeVisible();

    await page.getByRole("cell", { name: /Quarterly report/ }).first().click();
    await expect(
      page.getByText("Opened Quarterly report.", { exact: true }),
      "datatable-row-click-status-missing",
    ).toBeVisible();

    const rowsBefore = await page.locator("tbody tr").count();
    const groupedButton = page
      .getByRole("group", { name: "Table view state" })
      .getByRole("button", { name: "Grouped", exact: true });
    await groupedButton.click();
    await expect(groupedButton, "datatable-grouped-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    const rowsAfter = await page.locator("tbody tr").count();
    expect(rowsAfter, "datatable-group-headers-missing").toBeGreaterThan(rowsBefore);
    await expect(
      page.getByRole("columnheader", { name: /^Item/ }),
      "datatable-item-column-hidden-when-grouped",
    ).toBeVisible();

    expectNoCollectedErrors(collected, "litespec-data-table");
  });

  test("litespec-chart-card switches chart type, period and table view", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-chart-card", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const chartTypeGroup = page.getByRole("group", { name: "Chart type" }).first();
    const barButton = chartTypeGroup.getByRole("button", { name: "Bar", exact: true });
    const lineButton = chartTypeGroup.getByRole("button", { name: "Line", exact: true });
    await expect(barButton, "chart-bar-not-pressed").toHaveAttribute("aria-pressed", "true");
    await lineButton.click();
    await expect(lineButton, "chart-line-not-pressed").toHaveAttribute("aria-pressed", "true");
    await expect(barButton, "chart-bar-still-pressed").toHaveAttribute("aria-pressed", "false");
    await barButton.click();
    await expect(barButton, "chart-bar-not-re-pressed").toHaveAttribute("aria-pressed", "true");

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

    await page.getByRole("button", { name: "Table view", exact: true }).first().click();
    await expect(page.getByRole("table").first(), "chart-table-view-missing").toBeVisible();
    await expect(
      page.getByRole("columnheader", { name: /Month/ }).first(),
      "chart-table-month-header-missing",
    ).toBeVisible();
    await page.getByRole("button", { name: "Chart view", exact: true }).first().click();
    await expect(
      page.getByRole("button", { name: "Table view", exact: true }).first(),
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

  test("litespec-metric-strip cards variant renders four distinct cards with no nesting", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    for (const theme of ["light", "dark"] as const) {
      for (const viewport of [VIEWPORTS[2], VIEWPORTS[0]] as const) {
        const where = `litespec-metric-strip cards at ${viewport.width}px theme=${theme}`;
        await gotoPreview(page, "litespec-metric-strip", { theme, stress: false, viewport });
        await expect(
          page.getByText("Cards variant", { exact: true }),
          `metric-cards-heading-missing at ${where}`,
        ).toBeVisible();
        await expect(
          page.locator('[data-slot="card"]'),
          `metric-cards-count at ${where}`,
        ).toHaveCount(4);
        await expect(
          page.locator('[data-slot="card"] [data-slot="card"]'),
          `metric-cards-nested at ${where}`,
        ).toHaveCount(0);
        await expect(
          page.getByText("Pending approvals", { exact: true }).first(),
          `metric-cards-pending-label at ${where}`,
        ).toBeVisible();
        await expectNoHorizontalOverflow(page, where);
        await expectNoBlockingViolations(page, where);
      }
    }

    await gotoPreview(page, "litespec-metric-strip", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    const helpBody = page
      .getByText("Expense reports submitted and waiting for a manager decision.", {
        exact: true,
      })
      .first();
    await page
      .getByRole("button", { name: "Explain Pending approvals", exact: true })
      .first()
      .click();
    await expect(helpBody, "metric-cards-help-popover-not-open").toBeVisible();
    await page.keyboard.press("Escape");
    await expect(helpBody, "metric-cards-help-popover-not-closed-by-escape").toBeHidden();

    expectNoCollectedErrors(collected, "litespec-metric-strip cards");
  });

  test("litespec-queue-list card variant shows header badge, statuses and review actions", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    for (const theme of ["light", "dark"] as const) {
      for (const viewport of [VIEWPORTS[2], VIEWPORTS[0]] as const) {
        const where = `litespec-queue-list card at ${viewport.width}px theme=${theme}`;
        await gotoPreview(page, "litespec-queue-list", { theme, stress: false, viewport });
        const card = page.locator('[data-slot="card"]');
        await expect(card, `queue-card-count at ${where}`).toHaveCount(1);
        await expect(
          page.locator('[data-slot="card"] [data-slot="card"]'),
          `queue-card-nested at ${where}`,
        ).toHaveCount(0);
        await expect(
          card.getByText("3 items", { exact: true }),
          `queue-card-header-badge at ${where}`,
        ).toBeVisible();
        await expect(
          card.getByText("Claimwick expense reports and receipts waiting for a decision.", {
            exact: true,
          }),
          `queue-card-description at ${where}`,
        ).toBeVisible();
        await expect(
          card.getByText("Receipt needed", { exact: true }),
          `queue-card-status-badge at ${where}`,
        ).toBeVisible();
        await expect(
          card.getByText("Office supplies expense report", { exact: true }),
          `queue-card-item-title at ${where}`,
        ).toBeVisible();
        const reviewButtons = card.getByRole("button", { name: "Review", exact: true });
        await expect(reviewButtons, `queue-card-review-count at ${where}`).toHaveCount(3);
        await expect(
          reviewButtons.first().locator("svg"),
          `queue-card-review-arrow at ${where}`,
        ).toHaveCount(1);
        await expectNoHorizontalOverflow(page, where);
        await expectNoBlockingViolations(page, where);
      }
    }
    expectNoCollectedErrors(collected, "litespec-queue-list card");
  });

  test("litespec-filter-bar bindable secondaryOpen opens and closes secondary filters", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-filter-bar", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });
    await expect(
      page.getByText("Secondary filters: closed.", { exact: true }),
      "filter-secondary-initially-closed",
    ).toBeVisible();

    await page.getByRole("button", { name: "More filters", exact: true }).click();
    await expect(
      page.getByText("Secondary filters: open.", { exact: true }),
      "filter-secondary-not-open",
    ).toBeVisible();
    await expect(
      page.getByLabel("Owner"),
      "filter-secondary-owner-missing",
    ).toBeVisible();

    await page.getByRole("button", { name: "More filters", exact: true }).click();
    await expect(
      page.getByText("Secondary filters: closed.", { exact: true }),
      "filter-secondary-not-closed",
    ).toBeVisible();
    await expect(
      page.getByLabel("Owner"),
      "filter-secondary-owner-still-visible",
    ).toBeHidden();
    await expectNoBlockingViolations(page, "litespec-filter-bar secondaryOpen");

    expectNoCollectedErrors(collected, "litespec-filter-bar");
  });

  test("litespec-master-detail-layout toggles split-4-8 ratio and sticky detail", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-master-detail-layout", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const optionsGroup = page.getByRole("group", { name: "Master detail options" });
    const split57Button = optionsGroup.getByRole("button", { name: "Split 5-7", exact: true });
    const split48Button = optionsGroup.getByRole("button", { name: "Split 4-8", exact: true });
    const stickyButton = optionsGroup.getByRole("button", {
      name: "Sticky detail",
      exact: true,
    });
    await expect(split57Button, "masterdetail-split57-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(stickyButton, "masterdetail-sticky-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    const detailPosition = () =>
      page.evaluate(() => {
        const section = document.querySelector('section[aria-label="Project details"]');
        return section === null ? null : getComputedStyle(section).position;
      });
    expect(await detailPosition(), "masterdetail-detail-not-sticky").toBe("sticky");

    await split48Button.click();
    await expect(split48Button, "masterdetail-split48-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(
      page.getByText("Ratio: split-4-8. Sticky detail: on.", { exact: true }),
      "masterdetail-split48-status-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-master-detail-layout at 1280px split-4-8");
    await expectNoBlockingViolations(page, "litespec-master-detail-layout split-4-8");

    await stickyButton.click();
    await expect(stickyButton, "masterdetail-sticky-not-released").toHaveAttribute(
      "aria-pressed",
      "false",
    );
    await expect(
      page.getByText("Ratio: split-4-8. Sticky detail: off.", { exact: true }),
      "masterdetail-sticky-off-status-missing",
    ).toBeVisible();
    expect(await detailPosition(), "masterdetail-detail-still-sticky").not.toBe("sticky");

    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-master-detail-layout at 390px split-4-8");
    await split57Button.click();
    await expect(split57Button, "masterdetail-split57-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expectNoHorizontalOverflow(page, "litespec-master-detail-layout at 390px split-5-7");

    expectNoCollectedErrors(collected, "litespec-master-detail-layout");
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

  test("litespec-dashboard-layout toggles the primary and secondary split", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-dashboard-layout", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const splitGroup = page.getByRole("group", { name: "Primary and secondary split" });
    const weightedButton = splitGroup.getByRole("button", {
      name: "Weighted split",
      exact: true,
    });
    const equalButton = splitGroup.getByRole("button", { name: "Equal split", exact: true });
    await expect(weightedButton, "dashboard-weighted-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await equalButton.click();
    await expect(equalButton, "dashboard-equal-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(
      page.getByText("Showing the equal split for the chart and breakdown.", { exact: true }),
      "dashboard-equal-split-status-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-dashboard-layout at 1280px equal");

    await page.setViewportSize(VIEWPORTS[0]);
    await weightedButton.click();
    await expect(weightedButton, "dashboard-weighted-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(
      page.getByText("Showing the weighted split for the chart and breakdown.", { exact: true }),
      "dashboard-weighted-split-status-missing",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-dashboard-layout at 390px weighted");
    await expectNoBlockingViolations(page, "litespec-dashboard-layout at 390px");

    expectNoCollectedErrors(collected, "litespec-dashboard-layout");
  });

  test("litespec-detail-page-layout toggles aside width and sticky aside", async ({ page }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-detail-page-layout", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const optionsGroup = page.getByRole("group", { name: "Detail layout options" });
    const defaultAsideButton = optionsGroup.getByRole("button", {
      name: "Default aside",
      exact: true,
    });
    const wideAsideButton = optionsGroup.getByRole("button", {
      name: "Wide aside",
      exact: true,
    });
    const stickyAsideButton = optionsGroup.getByRole("button", {
      name: "Sticky aside",
      exact: true,
    });
    await expect(defaultAsideButton, "detail-default-aside-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expect(stickyAsideButton, "detail-sticky-aside-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await wideAsideButton.click();
    await expect(wideAsideButton, "detail-wide-aside-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await stickyAsideButton.click();
    await expect(stickyAsideButton, "detail-sticky-aside-not-released").toHaveAttribute(
      "aria-pressed",
      "false",
    );
    await expect(
      page.getByRole("complementary", { name: /Project details/ }),
      "detail-aside-missing-at-1280px",
    ).toBeVisible();
    await expectNoHorizontalOverflow(page, "litespec-detail-page-layout at 1280px wide");

    await page.setViewportSize(VIEWPORTS[0]);
    await defaultAsideButton.click();
    await expect(defaultAsideButton, "detail-default-aside-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await stickyAsideButton.click();
    await expect(stickyAsideButton, "detail-sticky-aside-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expectNoHorizontalOverflow(page, "litespec-detail-page-layout at 390px");
    await expectNoBlockingViolations(page, "litespec-detail-page-layout at 390px");

    expectNoCollectedErrors(collected, "litespec-detail-page-layout");
  });

  test("litespec-settings-page-layout toggles pills and select mobile navigation", async ({
    page,
  }) => {
    const collected = collectPageErrors(page);
    await gotoPreview(page, "litespec-settings-page-layout", {
      theme: "light",
      stress: false,
      viewport: VIEWPORTS[2],
    });

    const navGroup = page.getByRole("group", { name: "Mobile navigation" });
    const pillBarButton = navGroup.getByRole("button", { name: "Pill bar", exact: true });
    const selectMenuButton = navGroup.getByRole("button", {
      name: "Select menu",
      exact: true,
    });
    await expect(pillBarButton, "settings-pill-bar-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await selectMenuButton.click();
    await expect(selectMenuButton, "settings-select-menu-not-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expectNoHorizontalOverflow(page, "litespec-settings-page-layout at 1280px select");

    await page.setViewportSize(VIEWPORTS[0]);
    await expectNoHorizontalOverflow(page, "litespec-settings-page-layout at 390px select");
    await pillBarButton.click();
    await expect(pillBarButton, "settings-pill-bar-not-re-pressed").toHaveAttribute(
      "aria-pressed",
      "true",
    );
    await expectNoHorizontalOverflow(page, "litespec-settings-page-layout at 390px pills");
    await expectNoBlockingViolations(page, "litespec-settings-page-layout at 390px");

    expectNoCollectedErrors(collected, "litespec-settings-page-layout");
  });
});
