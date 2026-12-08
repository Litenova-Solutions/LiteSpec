import { test, expect } from "@playwright/test";
import { proves } from "../../src/lib/app/litespec-records";

test(
  "an employee sees their own expenses on the expense list",
  proves("litespec/core/ui-verification#run-route-health-on-every-route"),
  async ({ page }) => {
    await page.goto("/expenses");
    await expect(page.getByRole("table", { name: "Your expenses, newest first" })).toBeVisible();
    await expect(page.getByRole("link", { name: "New expense" })).toBeVisible();
  },
);
