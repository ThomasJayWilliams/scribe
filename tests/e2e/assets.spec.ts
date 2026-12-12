import { expect, test } from "@playwright/test";
import { goAssets, waitForAppReady } from "./helpers/app";
import { ensureLibrarySeed } from "./helpers/seed";

test.describe("Assets gallery / sidebar / Add / tags / search / NSFW", () => {
  test.beforeAll(async ({ request }) => {
    await ensureLibrarySeed(request);
  });

  test("gallery cards, NSFW blur/hide, search, sidebar, Add modal, Tags browse", async ({
    page,
    request,
  }) => {
    const seed = await ensureLibrarySeed(request);
    await waitForAppReady(page);
    await goAssets(page);

    const nsfwCard = page.locator(`#cards .card[data-id="${seed.nsfw.id}"]`);
    const safeCard = page.locator(`#cards .card[data-id="${seed.safe.id}"]`);
    await expect(nsfwCard).toBeVisible({ timeout: 30_000 });
    await expect(safeCard).toBeVisible();

    // NSFW blur default ON — blurred thumb class.
    await expect(page.locator("#nsfw-blur")).toBeChecked();
    await expect(nsfwCard.locator("img.thumb.is-blurred")).toBeVisible();

    // Hide NSFW removes the NSFW card from the gallery.
    await page.locator("#nsfw-hide").check();
    await expect(nsfwCard).toHaveCount(0);
    await expect(safeCard).toBeVisible();
    await page.locator("#nsfw-hide").uncheck();
    await expect(nsfwCard).toBeVisible();

    // Top-bar search runs on Enter / search-go (not keystrokes).
    await page.locator("#search").fill("playwright safe asset");
    await page.locator("#search-go").click();
    await expect(safeCard).toBeVisible({ timeout: 20_000 });
    await expect(nsfwCard).toHaveCount(0);
    await page.locator("#search").fill("");
    await page.locator("#search-go").click();
    await expect(nsfwCard).toBeVisible({ timeout: 20_000 });

    // Open sidebar from a card.
    await safeCard.locator(".thumb-frame").click();
    await expect(page.locator("#sidebar")).toBeVisible();
    await expect(page.locator("#sidebar-payload")).toBeVisible();
    await expect(page.locator("#sidebar-edit")).toBeVisible();
    await expect(page.locator("#sidebar-close")).toBeVisible();
    // Seeded tag pills appear in sidebar tags when present.
    await expect(page.locator("#sidebar-tags")).toBeAttached();
    await page.locator("#sidebar-close").click();
    await expect(page.locator("#sidebar")).toBeHidden();

    // Add ▾ → Assets opens upload modal (no upload in this path).
    await page.locator("#upload-open").click();
    await expect(page.locator("#upload-panel")).toBeVisible();
    await page.locator("#upload-open-assets").click();
    await expect(page.locator("#upload-dialog")).toBeVisible();
    await expect(page.locator("#upload-browse")).toBeVisible();
    await expect(page.locator("#upload-nsfw")).toBeVisible();
    await expect(page.locator("#upload-ignore-duplicates")).toBeChecked();
    await expect(page.locator("#upload-submit")).toBeVisible();
    await page.locator("#upload-cancel").click();
    await expect(page.locator("#upload-dialog")).toBeHidden();

    // Tags ▾ → Browse opens tags sheet.
    await page.locator("#tags-toggle").click();
    await expect(page.locator("#tags-panel")).toBeVisible();
    await page.locator("#tags-open").click();
    await expect(page.locator("#tag-sheet")).toBeVisible();
    await expect(page.locator("#tag-sheet-create")).toBeVisible();
    await expect(page.locator("#tag-sheet-search")).toBeVisible();
    await page.locator("#tag-sheet-search").fill("e2esafe");
    await expect(page.locator("#tag-sheet-list")).toBeVisible();
    await page.locator("#tag-sheet-close").click();
    await expect(page.locator("#tag-sheet")).toBeHidden();
  });
});
