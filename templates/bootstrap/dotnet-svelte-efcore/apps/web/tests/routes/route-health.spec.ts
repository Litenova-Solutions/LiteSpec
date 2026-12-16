import { test, expect, type Page } from "@playwright/test";
import AxeBuilder from "@axe-core/playwright";
import { proves } from "../../src/lib/app/litespec-records";

// The route health sweep of the __PROJECT__ web app: every address the route
// tree serves, visited in a browser as Ava, signed in through the development
// sign-in. It asserts the structural DOM invariants (one heading, no errors,
// no overflow at desktop, tablet and mobile widths, no unintended inner
// vertical scrollbar, no card nesting, no raw text leaks, document language
// and visible focus, no non-essential motion under reduced-motion rendering)
// and zero critical or serious accessibility violations. Dutch (nl) and
// America/New_York time zone renderings run in their own groups below. It
// names no pixel geometry: layout stays a human review of the filmstrip page.
const routes = ["/", "/check-ins", "/check-ins/01900000-0000-7000-8000-000000000099"] as const;

const rawLeakPatterns = [
  /\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b/i,
  /\[object Object\]/,
  /\bundefined\b/,
  /\bNaN\b/,
  /[a-z0-9-]+\.[a-z0-9-]+\.[a-z0-9-]+/,
];

// Waits until a route has finished loading. The loading frame renders an
// aria-busy region, so zero busy regions with exactly one heading means the
// visible text carries the rendered data and its dates, not the skeleton.
async function waitForRouteLoaded(page: Page) {
  await expect
    .poll(
      async () => page.evaluate(() => document.querySelectorAll('[aria-busy="true"]').length),
      { message: "route-still-loading", timeout: 15_000 },
    )
    .toBe(0);
  await expect(page.locator("h1")).toHaveCount(1);
}

test.beforeEach(async ({ page }) => {
  await page.goto("/auth/development/ava");
});

for (const route of routes) {
  test.describe(`route ${route}`, () => {
    test(
      "renders exactly one heading with no page errors",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      const pageErrors: string[] = [];
      const consoleErrors: string[] = [];
      const failedRequests: string[] = [];
      page.on("pageerror", (error) => pageErrors.push(String(error)));
      page.on("console", (message) => {
        if (message.type() === "error") consoleErrors.push(message.text());
      });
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

      await page.goto(route);
      await expect(page.locator("h1")).toHaveCount(1);
      expect(pageErrors, "page-exception-unhandled").toEqual([]);
      expect(consoleErrors, "page-console-error").toEqual([]);
      expect(failedRequests, "page-request-failed").toEqual([]);
    });

    test(
      "reflows without horizontal overflow on desktop and mobile",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      for (const viewport of [
        { width: 1440, height: 900 },
        { width: 768, height: 1024 },
        { width: 390, height: 844 },
      ]) {
        await page.setViewportSize(viewport);
        await page.goto(route);
        const overflow = await page.evaluate(
          () => document.documentElement.scrollWidth > window.innerWidth,
        );
        expect(overflow, `horizontal-overflow at ${viewport.width}px`).toBe(false);
      }
    });

    test(
      "shows no unintended inner vertical scrollbar",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      for (const viewport of [
        { width: 768, height: 1024 },
        { width: 390, height: 844 },
      ]) {
        await page.setViewportSize(viewport);
        await page.goto(route);
        const offenders = await page.evaluate(() => {
          const names: string[] = [];
          for (const element of document.querySelectorAll<HTMLElement>("*")) {
            if (element === document.documentElement || element === document.body) continue;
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
        });
        expect(offenders, `inner-vertical-scrollbar at ${viewport.width}px`).toEqual([]);
      }
    });

    test(
      "keeps motion still under reduced-motion rendering",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      await page.emulateMedia({ reducedMotion: "reduce" });
      await page.goto(route);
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

    test(
      "nests no card in a card and leaks no raw text",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      await page.goto(route);
      const nestedCards = await page.evaluate(
        () => document.querySelectorAll('[data-slot="card"] [data-slot="card"]').length,
      );
      expect(nestedCards, "card-nesting-invalid").toBe(0);
      const visibleText = await page.evaluate(() => document.body.innerText ?? "");
      for (const pattern of rawLeakPatterns) {
        expect(visibleText, `raw-text-leak ${pattern}`).not.toMatch(pattern);
      }
    });

    test(
      "declares the document language and keeps a visible focus",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      await page.goto(route);
      expect(await page.evaluate(() => document.documentElement.lang), "default-locale-mismatch").toBe(
        "en",
      );
      await page.keyboard.press("Tab");
      await expect(page.locator(":focus-visible").first()).toBeVisible();
      await page.keyboard.press("Escape");
      const scrollLocked = await page.evaluate(() => document.body.style.overflow === "hidden");
      expect(scrollLocked, "overlay-scroll-locked").toBe(false);
    });

    test(
      "has zero critical or serious accessibility violations",
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
      await page.goto(route);
      const results = await new AxeBuilder({ page })
        .withTags(["wcag2a", "wcag2aa"])
        .analyze();
      const blocking = results.violations.filter(
        (violation) => violation.impact === "critical" || violation.impact === "serious",
      );
      expect(blocking, "page-accessibility-failed").toEqual([]);
    });
  });
}

// The Dutch rendering of every route: the reader words observe the document
// language, so setting it to nl switches the visible copy to the Dutch
// dictionary. The English text captured first proves the switch happened;
// the Dutch text then carries one heading and no raw leak.
test.describe("Dutch locale nl", () => {
  test.use({ locale: "nl" });

  for (const route of routes) {
    test(
      `route ${route} renders in Dutch with no raw text leaks`,
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page }) => {
        await page.goto(route);
        const englishText = await page.evaluate(() => document.body.innerText ?? "");
        await page.evaluate(() => {
          document.documentElement.lang = "nl";
        });
        await expect
          .poll(async () => page.evaluate(() => document.body.innerText ?? ""), {
            message: "default-locale-mismatch",
          })
          .not.toBe(englishText);
        expect(
          await page.evaluate(() => document.documentElement.lang),
          "default-locale-mismatch",
        ).toBe("nl");
        await expect(page.locator("h1")).toHaveCount(1);
        const dutchText = await page.evaluate(() => document.body.innerText ?? "");
        for (const pattern of rawLeakPatterns) {
          expect(dutchText, `raw-text-leak ${pattern}`).not.toMatch(pattern);
        }
      },
    );
  }
});

// The America/New_York rendering of every route: the browser time zone is
// New York time, and the visible text stays word for word the text the
// default time zone renders, so a calendar date keeps its stated day instead
// of shifting with the time zone. Both snapshots wait for the route to finish
// loading, so each compares the rendered dates and not a loading frame.
test.describe("time zone America/New_York", () => {
  test.use({ timezoneId: "America/New_York" });

  for (const route of routes) {
    test(
      `route ${route} keeps its dates on their stated day`,
      { annotation: proves("litespec/core/ui-verification#run-route-health-on-every-route") },
      async ({ page, browser }) => {
        await page.goto(route);
        await waitForRouteLoaded(page);
        expect(
          await page.evaluate(() => Intl.DateTimeFormat().resolvedOptions().timeZone),
          "browser-time-zone-not-applied",
        ).toBe("America/New_York");
        const newYorkText = await page.evaluate(() => document.body.innerText ?? "");
        const origin = new URL(page.url()).origin;
        const defaultContext = await browser.newContext({ baseURL: origin });
        try {
          const defaultPage = await defaultContext.newPage();
          await defaultPage.goto("/auth/development/ava");
          await defaultPage.goto(route);
          await waitForRouteLoaded(defaultPage);
          await expect
            .poll(async () => defaultPage.evaluate(() => document.body.innerText ?? ""), {
              message: "date-shifted-with-time-zone",
            })
            .toBe(newYorkText);
        } finally {
          await defaultContext.close();
        }
      },
    );
  }
});
