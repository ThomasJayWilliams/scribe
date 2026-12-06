import { expect, test } from "@playwright/test";
import { toastLocator, waitForAppReady, waitForServerOnline } from "./helpers/app";

test.describe("Settings / Server Status / toasts", () => {
  test("opens Settings Comfy API + Server panels; Server Status refresh; toast layer", async ({
    page,
  }) => {
    await waitForAppReady(page);
    await waitForServerOnline(page);

    // Chip reflects a settled state (Online / Degraded label text).
    const label = page.locator("#server-status-label");
    await expect(label).not.toHaveText("Checking…");

    await page.locator("#settings-open").click();
    await expect(page.locator("#settings-sheet")).toBeVisible();
    await expect(page.locator("#settings-panel-comfy-cloud")).toBeVisible();
    await expect(page.locator("#comfy-cloud-base")).toBeVisible();
    await expect(page.locator("#comfy-cloud-key")).toBeVisible();
    await expect(page.locator("#comfy-cloud-save")).toBeVisible();
    await expect(page.locator("#comfy-cloud-test")).toBeVisible();
    await expect(page.locator("#comfy-cloud-clear")).toBeVisible();

    // Server panel — status + Refresh (do not click Shutdown).
    await page.locator('.settings-nav[data-settings-panel="server"]').click();
    await expect(page.locator("#settings-panel-server")).toBeVisible();
    await expect(page.locator("#server-settings-status")).toBeVisible();
    await expect(page.locator("#server-status-refresh")).toBeVisible();
    await expect(page.locator("#server-shutdown")).toBeVisible();
    await page.locator("#server-status-refresh").click();
    await expect(page.locator("#server-settings-status")).toBeVisible();

    await page.locator("#settings-sheet-close").click();
    await expect(page.locator("#settings-sheet")).toBeHidden();

    // Direct toast API: info + error, no dismiss X, auto-hide path.
    const result = await page.evaluate(() => {
      const api = window.ScribeControls?.toasts;
      if (!api?.showInfo || !api?.showError) {
        return { ok: false, reason: "toast API missing" };
      }
      const info = api.showInfo("Settings toast smoke", { title: "Notice", autoHideMs: 5000 });
      const err = api.showError("Settings error smoke", { title: "Error", autoHideMs: 5000 });
      return {
        ok: Boolean(info && err),
        reason: "",
        infoHasX: Boolean(info?.querySelector(".app-x")),
        errHasX: Boolean(err?.querySelector(".app-x")),
        infoClass: info?.className || "",
        errClass: err?.className || "",
      };
    });
    expect(result.ok, result.reason).toBe(true);
    expect(result.infoHasX).toBe(false);
    expect(result.errHasX).toBe(false);
    await expect(toastLocator(page, "Settings toast smoke")).toBeVisible();
    await expect(toastLocator(page, "Settings error smoke")).toBeVisible();
    await expect(toastLocator(page, "Settings toast smoke")).toHaveClass(/is-info/);
    await expect(toastLocator(page, "Settings error smoke")).toHaveClass(/is-error/);
  });
});
