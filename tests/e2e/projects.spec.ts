import { expect, test, type APIRequestContext } from "@playwright/test";
import { goJobs, goWorkflows, waitForAppReady } from "./helpers/app";

async function createProject(
  request: APIRequestContext,
  name: string,
  description = "playwright project"
) {
  const create = await request.post("/api/projects", {
    data: { name, description },
  });
  expect(create.ok(), await create.text()).toBeTruthy();
  const created = await create.json();
  const id = Number(created.id ?? created.Id);
  expect(id).toBeGreaterThan(0);
  return { id, name, description };
}

test.describe("Projects library", () => {
  test("navbar Open enters Project Mode with roles, F5 persist, and View counts", async ({
    page,
    request,
  }) => {
    const { id, name, description } = await createProject(
      request,
      `pw-proj-${Date.now().toString(36)}`
    );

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

    const rolePanel = page.locator("#library-menu #project-asset-role-panel");
    await expect(rolePanel).toBeVisible();
    const roleTabs = rolePanel.locator("#project-asset-role-tabs");
    await expect(roleTabs).toBeVisible();
    await expect(roleTabs.locator(".mode-tab")).toHaveCount(3);
    await expect(page.locator("#project-role-source")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#project-role-all")).toHaveAttribute("aria-selected", "false");
    await expect(page.locator("#project-role-output")).toHaveAttribute("aria-selected", "false");
    await expect(page.locator("#assets-dashboard #project-asset-role-tabs")).toHaveCount(0);

    await expect(page.locator("#mode-assets")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#tags-toggle")).toBeVisible();

    // Source|All|Output switches without leaving Project Mode.
    await page.locator("#project-role-all").click();
    await expect(page.locator("#project-role-all")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#project-role-source")).toHaveAttribute("aria-selected", "false");
    await page.locator("#project-role-output").click();
    await expect(page.locator("#project-role-output")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("html")).toHaveClass(/is-project-mode/);

    // Sticky dashboard tabs still apply in Project Mode.
    await goWorkflows(page);
    await expect(page.locator("#project-asset-role-panel")).toBeHidden();
    await goJobs(page);
    await expect(page.locator("#mode-jobs")).toHaveAttribute("aria-selected", "true");
    await page.locator("#mode-assets").click();
    await expect(page.locator("#project-asset-role-panel")).toBeVisible();

    // F5 keeps Project Mode via sessionStorage (including role).
    await page.reload();
    await waitForAppReady(page);
    await expect(page.locator("html")).toHaveClass(/is-project-mode/);
    await expect(page.locator("#project-mode-bar")).toBeVisible();
    await expect(page.locator("#project-mode-name")).toContainText(name);
    await expect(page.locator("#project-role-output")).toHaveAttribute("aria-selected", "true");

    await page.locator("#project-mode-exit").click();
    await expect(page.locator("html")).not.toHaveClass(/is-project-mode/);
    await expect(page.locator("#viewer")).not.toHaveClass(/is-project-mode/);
    await expect(page.locator("#project-mode-bar")).toBeHidden();
    await expect(page.locator("#tags-toggle")).toBeVisible();
    await page.reload();
    await waitForAppReady(page);
    await expect(page.locator("html")).not.toHaveClass(/is-project-mode/);

    // Project View renders name / description / finished + member counts.
    await page.locator("#projects-open").click();
    await expect(sheet).toBeVisible();
    await expect(row).toBeVisible({ timeout: 30_000 });
    await row.getByRole("button", { name: "View" }).click();
    const view = page.locator("#project-view-dialog");
    await expect(view).toBeVisible();
    await expect(view.locator("#project-view-name")).toContainText(name);
    await expect(view.locator("#project-view-description")).toContainText(description);
    await expect(view.locator("#project-info-fields")).toContainText("Active");
    await expect(view.locator("#project-info-fields")).toContainText("Jobs");
    await expect(view.locator("#project-info-fields")).toContainText("Workflows");
    await expect(view.locator("#project-info-fields")).toContainText("Source assets");
    await expect(view.locator("#project-info-fields")).toContainText("Output assets");
  });

  test("Finish blocks new links; Project Mode still opens finished project", async ({
    page,
    request,
  }) => {
    const { id, name } = await createProject(
      request,
      `pw-fin-${Date.now().toString(36)}`,
      "finished browse"
    );

    const finish = await request.post(`/api/projects/${id}/finish`);
    expect(finish.ok(), await finish.text()).toBeTruthy();

    const blocked = await request.post(`/api/projects/${id}/workflows`, {
      data: { workflowId: 1 },
    });
    expect(blocked.status()).toBe(409);

    await waitForAppReady(page);
    await page.locator("#projects-open").click();
    const row = page.locator(`.project-sheet-item[data-project-id="${id}"]`);
    await expect(row).toBeVisible({ timeout: 30_000 });
    await row.getByRole("button", { name: "Open" }).click();
    await expect(page.locator("html")).toHaveClass(/is-project-mode/);
    await expect(page.locator("#project-mode-name")).toContainText(name);
  });
});
