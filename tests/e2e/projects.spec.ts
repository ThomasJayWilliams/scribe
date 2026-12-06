import { expect, test } from "@playwright/test";
import { waitForAppReady } from "./helpers/app";

test.describe("Projects library", () => {
  test("navbar Projects sheet create and Open enters Project Mode", async ({ page, request }) => {
    const name = `pw-proj-${Date.now().toString(36)}`;
    const create = await request.post("/api/projects", {
      data: {
        name,
        description: "playwright project",
      },
    });
    expect(create.ok(), await create.text()).toBeTruthy();
    const created = await create.json();
    const id = Number(created.id ?? created.Id);
    expect(id).toBeGreaterThan(0);

    await waitForAppReady(page);
    await expect(page.locator("#projects-open")).toBeVisible();
    await page.locator("#projects-open").click();

    const sheet = page.locator("#project-sheet");
    await expect(sheet).toBeVisible();
    const row = page.locator(`.project-sheet-item[data-project-id="${id}"]`);
    await expect(row).toBeVisible({ timeout: 30_000 });
    await expect(row.locator(".project-sheet-item-name")).toContainText(name);

    await row.getByRole("button", { name: "Open" }).click();
    await expect(page.locator("html")).toHaveClass(/is-project-mode/);
    await expect(page.locator("#viewer")).toHaveClass(/is-project-mode/);
    await expect(page.locator("#project-mode-bar")).toBeVisible();
    await expect(page.locator("#project-mode-name")).toContainText(name);
    await expect(page.locator("#project-mode-exit")).toBeVisible();
    // Source|Output lives under sidebar Projects (not content top).
    const rolePanel = page.locator("#library-menu #project-asset-role-panel");
    await expect(rolePanel).toBeVisible();
    const roleTabs = rolePanel.locator("#project-asset-role-tabs");
    await expect(roleTabs).toBeVisible();
    await expect(roleTabs.locator(".mode-tab")).toHaveCount(2);
    await expect(page.locator("#project-role-source")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#project-role-output")).toHaveAttribute("aria-selected", "false");
    await expect(page.locator("#assets-dashboard #project-asset-role-tabs")).toHaveCount(0);

    // Sticky dashboard tabs: still on Assets; Jobs remains a manual switch.
    await expect(page.locator("#mode-assets")).toHaveAttribute("aria-selected", "true");
    // Project Mode: assets/workflows/jobs are read-only — mutate CTAs hidden.
    await expect(page.locator("#batch-edit-toggle")).toBeHidden();

    await page.locator("#project-mode-exit").click();
    await expect(page.locator("html")).not.toHaveClass(/is-project-mode/);
    await expect(page.locator("#viewer")).not.toHaveClass(/is-project-mode/);
    await expect(page.locator("#project-mode-bar")).toBeHidden();
    await expect(page.locator("#batch-edit-toggle")).toBeVisible();
  });
});
