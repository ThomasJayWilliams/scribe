import { expect, test } from "@playwright/test";
import { seedMultiOutputJob, uploadPng } from "./helpers/api";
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

    // Assets pane — source + named output item; no Assets error toast.
    await page.locator('.job-nav[data-job-panel="assets"]').click();
    await expect(page.locator("#job-panel-assets")).toBeVisible();
    await expect(page.locator("#job-work-title")).toContainText(/Assets/i);
    await expect(page.locator("#job-asset-source")).toBeVisible();
    await expect(page.locator("#job-asset-outputs")).toBeVisible();
    await expect(page.locator("#job-asset-outputs .job-asset-output-item")).toHaveCount(1);
    await expect(page.locator("#job-asset-outputs .job-asset-label")).toHaveText("seed-output.png");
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

  test("Assets shows named scrollable outputs for multi-output asset jobs", async ({
    page,
    request,
  }) => {
    const seed = await ensureLibrarySeed(request);
    const stamp = Date.now().toString(36);
    const outB = await uploadPng(request, {
      fileName: `pw-multi-b-${stamp}.png`,
      comment: "playwright multi output b",
      isNSFW: false,
      tags: ["e2emulti"],
      rgb: [120, 40, 160],
    });
    const job = seedMultiOutputJob({
      sourceAssetId: seed.safe.id,
      outputAssetIds: [seed.output.id, outB.id],
      names: ["multi-alpha.png", "multi-beta.png"],
      cloudJobId: `pw-multi-${stamp}`,
    });

    await waitForAppReady(page);
    await goJobs(page);

    const row = page.locator(`.jobs-sheet-item[data-job-id="${job.id}"]`);
    await expect(row).toBeVisible({ timeout: 30_000 });
    await row.getByRole("button", { name: "View" }).click();
    await expect(page.locator("#job-sheet")).toBeVisible();

    await page.locator('.job-nav[data-job-panel="assets"]').click();
    await expect(page.locator("#job-panel-assets")).toBeVisible();
    await expect(page.locator("#job-assets-compare")).not.toHaveClass(/is-output-only/);
    await expect(page.locator("#job-asset-source")).toBeVisible();
    const items = page.locator("#job-asset-outputs .job-asset-output-item");
    await expect(items).toHaveCount(2);
    await expect(items.nth(0).locator(".job-asset-label")).toHaveText("multi-alpha.png");
    await expect(items.nth(1).locator(".job-asset-label")).toHaveText("multi-beta.png");
    await expect(items.nth(0).getByRole("button", { name: "Open Saved Asset" })).toBeVisible();
    await expect(items.nth(1).getByRole("button", { name: "Open Saved Asset" })).toBeVisible();

    await page.locator("#job-sheet-close").click();
    await expect(page.locator("#job-sheet")).toBeHidden();
    await expect(page.locator("#mode-jobs")).toHaveAttribute("aria-selected", "true");
  });
});
