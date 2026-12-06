import { expect, test } from "@playwright/test";
import { expectNoErrorToast, goJobs, waitForAppReady } from "./helpers/app";
import { ensureLibrarySeed } from "./helpers/seed";

test.describe("Jobs list / modal / Assets / Compare", () => {
  test.beforeAll(async ({ request }) => {
    await ensureLibrarySeed(request);
  });

  test("lists seeded job and switches Job Info / Assets / Compare without error toasts", async ({
    page,
    request,
  }) => {
    const seed = await ensureLibrarySeed(request);
    await waitForAppReady(page);
    await goJobs(page);

    const row = page.locator(`.jobs-sheet-item[data-job-id="${seed.job.id}"]`);
    // Jobs list refreshes on mode switch; wait for the seeded row.
    await expect(row).toBeVisible({ timeout: 30_000 });
    await expect(page.locator("#jobs-sheet-empty")).toBeHidden();
    await expect(row.locator(".jobs-sheet-thumb")).toHaveCount(0);
    await expect(row.locator(".jobs-sheet-thumb-frame")).toHaveCount(0);

    // Terminal jobs open via the gold View CTA (row click is not the open path).
    await row.getByRole("button", { name: "View" }).click();
    await expect(page.locator("#job-sheet")).toBeVisible();
    await expect(page.locator("#job-panel-info")).toBeVisible();
    await expect(page.locator("#job-info-fields")).toBeVisible();
    await expect(page.locator("#job-work-title")).toBeHidden();
    await expect(page.locator(".job-work-head #job-info-actions")).toBeVisible();

    // Assets pane — source/output hosts render; no Assets error toast.
    await page.locator('.job-nav[data-job-panel="assets"]').click();
    await expect(page.locator("#job-panel-assets")).toBeVisible();
    await expect(page.locator("#job-work-title")).toContainText(/Assets/i);
    await expect(page.locator("#job-asset-source")).toBeVisible();
    await expect(page.locator("#job-asset-output")).toBeVisible();
    await expect
      .poll(async () => page.locator("#toast-stack .toast.is-error").count(), { timeout: 5_000 })
      .toBe(0);

    // Compare pane — stack loads paired nodes; no spurious load-failure toast.
    await page.locator('.job-nav[data-job-panel="compare"]').click();
    await expect(page.locator("#job-panel-compare")).toBeVisible();
    await expect(page.locator("#job-work-title")).toContainText(/Compare/i);
    await expect(page.locator("#job-compare-stack")).toBeVisible();
    await expect(page.locator("#job-compare-stack")).not.toContainText("Could not load nodes to compare.");
    await expect(page.locator("#job-compare-stack")).not.toContainText("Compare module failed to load");
    // Seeded AssetNodes should render at least one compare row (not an empty placeholder).
    await expect(page.locator("#job-compare-stack .job-compare-row")).toHaveCount(1, {
      timeout: 20_000,
    });
    await expect(page.locator("#job-compare-stack .comfy-node")).toHaveCount(2);
    await expect(page.locator("#job-compare-switch-host")).toBeVisible();
    await expect
      .poll(async () => page.locator("#toast-stack .toast.is-error").count(), { timeout: 5_000 })
      .toBe(0);
    await expectNoErrorToast(page, /Could not load/i);

    // Back to Info, then close.
    await page.locator('.job-nav[data-job-panel="info"]').click();
    await expect(page.locator("#job-panel-info")).toBeVisible();
    await page.locator("#job-sheet-close").click();
    await expect(page.locator("#job-sheet")).toBeHidden();
  });
});
