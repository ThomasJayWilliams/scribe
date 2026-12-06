import { expect, test } from "@playwright/test";
import { goWorkflows, waitForAppReady } from "./helpers/app";

const SAMPLE_PROMPT = {
  "1": {
    class_type: "CLIPTextEncode",
    inputs: { text: "playwright workflow prompt" },
    _meta: { title: "Positive" },
  },
};

test.describe("Workflows library", () => {
  test("API create appears in Workflows sheet and View opens", async ({ page, request }) => {
    const name = `pw-wf-${Date.now().toString(36)}`;
    const tagName = `pw-tag-${Date.now().toString(36)}`;
    const create = await request.post("/api/workflows", {
      data: {
        name,
        prompt: SAMPLE_PROMPT,
        tags: [tagName],
      },
    });
    expect(create.ok(), await create.text()).toBeTruthy();
    const created = await create.json();
    const id = Number(created.id ?? created.Id);
    expect(id).toBeGreaterThan(0);

    await waitForAppReady(page);
    await goWorkflows(page);

    const row = page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${id}"]`);
    await expect(row).toBeVisible({ timeout: 30_000 });
    await expect(row.locator(".jobs-sheet-name")).toContainText(name);
    await expect(row.locator(".jobs-sheet-name-row .jobs-sheet-tags")).toContainText(tagName);
    await expect(row.locator(".jobs-sheet-main > .jobs-sheet-tags")).toHaveCount(0);
    await expect(row.locator(".jobs-sheet-meta .jobs-sheet-tags")).toHaveCount(0);
    await expect(row.locator(".jobs-sheet-thumb")).toHaveCount(0);

    await row.getByRole("button", { name: "View" }).click();
    const workflowDialog = page.locator("#workflow-view-dialog");
    await expect(workflowDialog).toBeVisible();
    await expect(workflowDialog).toHaveClass(/job-sheet/);
    await expect(page.locator("#workflow-work-title")).toHaveCount(0);
    await expect(page.locator("#workflow-view-name")).toContainText(name);
    await expect(page.locator("#workflow-info-fields")).toContainText("Yes");
    const infoTags = page.locator("#workflow-info-view #workflow-view-tags");
    await expect(infoTags).toBeVisible();
    await expect(infoTags).toContainText(tagName);
    await expect(page.locator("#workflow-view-dialog .job-work-head #workflow-view-tags")).toHaveCount(0);
    await expect(page.locator("#workflow-server-status-open")).toBeVisible();
    await expect(page.locator("#workflow-menu .server-status-chip")).toHaveCount(1);
    await expect(page.locator("#workflow-menu > :last-child")).toHaveAttribute("id", "workflow-server-status-open");
    await expect(page.locator("#workflow-view-edit")).toBeVisible();
    await expect(page.locator(".job-work-head #workflow-info-actions")).toBeVisible();
    await expect(page.locator(".job-work-head #workflow-view-export")).toBeVisible();
    await expect(page.locator(".job-work-head #workflow-view-delete")).toBeVisible();
    await expect(page.locator("#workflow-view-run")).toHaveClass(/app-cta-green/);
    await expect(page.locator('[data-workflow-panel="nodes"].job-nav')).toBeVisible();
    await page.locator('[data-workflow-panel="nodes"].job-nav').click();
    await expect(page.locator("#workflow-panel-nodes")).toBeVisible();
    await expect(page.locator("#workflow-nodes-payload")).not.toContainText("ComfyUI Nodes");
    await expect(page.locator("#workflow-nodes-payload .comfy-node")).toHaveCount(1);
    await expect(page.locator("#workflow-nodes-payload")).toContainText("Positive");
    await expect(page.locator("#workflow-nodes-payload")).toContainText("CLIPTextEncode");
    await expect(page.locator("#workflow-view-edit")).toBeHidden();
    await expect(page.locator("#workflow-info-actions")).toBeHidden();
    await expect(page.locator("#workflow-nodes-edit")).toHaveCount(0);
    await expect(infoTags).toBeHidden();
    await page.locator('[data-workflow-panel="info"].job-nav').click();
    await expect(infoTags).toBeVisible();
    await expect(page.locator("#workflow-view-edit")).toBeVisible();
    await expect(page.locator(".job-work-head #workflow-info-actions")).toBeVisible();
    await page.locator("#workflow-view-edit").click();
    await expect(page.locator("#workflow-view-save")).toBeVisible();
    await expect(page.locator("#workflow-edit-form .tag-browse")).toBeVisible();
    await expect(infoTags).toBeHidden();
    await expect(page.locator("#workflow-view-export")).toBeHidden();
    await expect(page.locator("#workflow-view-delete")).toBeHidden();
    await expect(page.locator("#workflow-info-actions")).toBeHidden();
    await page.locator("#workflow-view-discard").click();
    await expect(infoTags).toBeVisible();
    await expect(page.locator("#workflow-view-export")).toBeVisible();
    await expect(page.locator("#workflow-view-delete")).toBeVisible();
    await page.locator("#workflow-view-close").click();
    await expect(page.locator("#workflow-view-dialog")).toBeHidden();
  });
});
