import { test, expect, type Page } from "@playwright/test";
import { proves } from "../../src/lib/app/litespec-records";

// The reusable component stress checks of the __PROJECT__ web app: every
// shared component renders through a route, so each stress target names a
// route that renders the component under test and, when the component sits in
// a narrower container than the page, the container selector that bounds it.
// Add one target per shared component, on a route that shows the component
// with long content, with empty content and with a single item, before the
// component spreads across routes. The checks then hold at the narrow
// container widths of 390px and 768px, with no horizontal overflow, no
// unintended inner vertical scrollbar and no non-essential motion under
// reduced-motion rendering.
export interface StressTarget {
  route: string;
  container?: string;
}

export const stressTargets: readonly StressTarget[] = [
  { route: "/" },
  { route: "/check-ins" },
  { route: "/check-ins/01900000-0000-7000-8000-000000000099" },
] as const;

export async function expectNoHorizontalOverflow(
  page: Page,
  container?: string,
): Promise<void> {
  const overflow = await page.evaluate((selector) => {
    const scope =
      selector === undefined
        ? document.documentElement
        : document.querySelector(selector);
    if (scope === null) return false;
    return scope.scrollWidth > scope.clientWidth + 1;
  }, container);
  expect(overflow, `horizontal-overflow in ${container ?? "page"}`).toBe(false);
}

export async function expectNoInnerVerticalScrollbar(
  page: Page,
  container?: string,
): Promise<void> {
  const offenders = await page.evaluate((selector) => {
    const scope =
      selector === undefined
        ? document
        : document.querySelector(selector) ?? document;
    const names: string[] = [];
    for (const element of scope.querySelectorAll<HTMLElement>("*")) {
      if (element.clientHeight === 0) continue;
      if (element.getAttribute("role") === "region") continue;
      if (element.closest('[role="region"]') !== null) continue;
      if (element.scrollHeight > element.clientHeight + 1) {
        names.push(
          `${element.tagName.toLowerCase()} '${(element.textContent ?? "").trim().slice(0, 40)}'`,
        );
      }
    }
    return names;
  }, container);
  expect(offenders, `inner-vertical-scrollbar in ${container ?? "page"}`).toEqual([]);
}

export async function expectReducedMotionStill(page: Page): Promise<void> {
  await page.emulateMedia({ reducedMotion: "reduce" });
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
}

test.beforeEach(async ({ page }) => {
  await page.goto("/auth/development/ava");
});

for (const target of stressTargets) {
  test.describe(`component stress at ${target.route}`, () => {
    test(
      "holds at the 390px and 768px container widths",
      {
        annotation: proves(
          "litespec/core/ui-verification#render-shared-components-with-stress-content",
        ),
      },
      async ({ page }) => {
        for (const viewport of [
          { width: 390, height: 844 },
          { width: 768, height: 1024 },
        ]) {
          await page.setViewportSize(viewport);
          await page.goto(target.route);
          await expect(page.locator("h1")).toHaveCount(1);
          await expectNoHorizontalOverflow(page, target.container);
          await expectNoInnerVerticalScrollbar(page, target.container);
        }
      },
    );

    test(
      "keeps motion still under reduced-motion rendering",
      {
        annotation: proves(
          "litespec/core/ui-verification#render-shared-components-with-stress-content",
        ),
      },
      async ({ page }) => {
        await page.setViewportSize({ width: 768, height: 1024 });
        await page.emulateMedia({ reducedMotion: "reduce" });
        await page.goto(target.route);
        await expectReducedMotionStill(page);
      },
    );
  });
}
