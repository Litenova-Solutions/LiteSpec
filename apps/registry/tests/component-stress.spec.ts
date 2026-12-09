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
  items: readonly { name: string }[];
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
    for (const slug of ["litespec-date-picker", "litespec-combobox", "litespec-confirm-dialog"]) {
      expect(PREVIEW_SLUGS, `preview-slug-missing ${slug}`).toContain(slug);
    }
  });

  test("renders the catalog home page with no errors and one iframe per block", async ({ page }) => {
    const pageErrors: string[] = [];
    page.on("pageerror", (error) => pageErrors.push(String(error)));
    await page.setViewportSize(VIEWPORTS[2]);
    const response = await page.goto("/");
    expect(response?.status(), "catalog-home-status").toBe(200);
    await expect(page.locator("h1").first()).toHaveText("LiteSpec Component Registry");
    expect(await page.locator("iframe").count(), "catalog-iframe-count").toBe(PREVIEW_SLUGS.length);
    expect(pageErrors, "catalog-page-errors").toEqual([]);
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

    const initialIso = "2026-01-15";
    await expect(page.getByText(initialIso, { exact: true })).toBeVisible();
    await expect(
      page.getByRole("button", { name: new RegExp(formatIsoMediumUtc(initialIso)) }),
    ).toBeVisible();

    let shownIso = initialIso;
    for (const iso of ["2026-01-02", "2026-01-01"]) {
      await page
        .getByRole("button", { name: new RegExp(formatIsoMediumUtc(shownIso)) })
        .click();
      const day = page.locator(`td[data-value="${iso}"] [data-value="${iso}"]`);
      await expect(day).toHaveCount(1);
      await expect(day).toBeVisible();
      await day.click();
      await expect(page.getByText(iso, { exact: true })).toBeVisible();
      await expect(
        page.getByRole("button", { name: new RegExp(formatIsoMediumUtc(iso)) }),
      ).toBeVisible();
      shownIso = iso;
    }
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
