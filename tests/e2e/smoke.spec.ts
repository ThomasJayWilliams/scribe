import { expect, test } from "@playwright/test";
import {
  goAssets,
  goJobs,
  goWorkflows,
  toastLocator,
  waitForAppReady,
  waitForServerOnline,
} from "./helpers/app";

test.describe("Boot + navigation smoke", () => {
  test("boots Scribe, switches Assets/Workflows/Jobs, Server Status settles", async ({ page }) => {
    await waitForAppReady(page);
    await expect(page.locator(".brand-name").first()).toContainText("Scribe");
    await expect(page.locator("#mode-assets")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#assets-dashboard")).toBeVisible();

    await goWorkflows(page);
    await expect(page.locator("#workflows-sheet-list")).toBeAttached();
    await expect(page.locator("#workflows-sheet-empty")).toBeAttached();

    await goJobs(page);
    await expect(page.locator("#jobs-sheet-list")).toBeAttached();
    await expect(page.locator("#jobs-sheet-empty")).toBeAttached();

    await goAssets(page);
    await waitForServerOnline(page);

    // Toast layer present and usable (no dismiss X).
    const shown = await page.evaluate(() => {
      const api = window.ScribeControls?.toasts;
      if (!api?.showInfo) {
        return { ok: false, reason: "missing toasts API" };
      }
      const el = api.showInfo("Playwright smoke toast", { title: "Smoke", autoHideMs: 4000 });
      return {
        ok: Boolean(el),
        reason: el ? "" : "showInfo null",
        hasDismissX: Boolean(el?.querySelector(".app-x, button[aria-label='Close']")),
      };
    });
    expect(shown.ok, shown.reason).toBe(true);
    expect(shown.hasDismissX).toBe(false);
    await expect(toastLocator(page, "Playwright smoke toast")).toBeVisible();
  });
});
