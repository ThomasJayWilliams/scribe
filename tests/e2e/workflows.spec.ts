import { expect, test } from "@playwright/test";
import { seedWorkflowJob } from "./helpers/api";
import {
  goAssets,
  goJobs,
  goWorkflows,
  waitForAppReady,
} from "./helpers/app";

const SAMPLE_PROMPT = {
  "1": {
    class_type: "CLIPTextEncode",
    inputs: { text: "playwright workflow prompt" },
    _meta: { title: "Positive" },
  },
};

const SAMPLE_UI_WORKFLOW = {
  nodes: [{ id: 1, type: "CLIPTextEncode" }],
  links: [] as unknown[],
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
    expect(created.sourceAssetId ?? created.SourceAssetId ?? null).toBeNull();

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

  test("Add Workflows opens modal; sticky tabs ignore View; search filters; batch delete", async ({
    page,
    request,
  }) => {
    const stamp = Date.now().toString(36);
    const keepName = `pw-keep-${stamp}`;
    const dropName = `pw-drop-${stamp}`;
    const keep = await request.post("/api/workflows", {
      data: { name: keepName, prompt: SAMPLE_PROMPT },
    });
    expect(keep.ok(), await keep.text()).toBeTruthy();
    const keepId = Number((await keep.json()).id);
    const drop = await request.post("/api/workflows", {
      data: {
        name: dropName,
        prompt: SAMPLE_PROMPT,
        workflow: SAMPLE_UI_WORKFLOW,
      },
    });
    expect(drop.ok(), await drop.text()).toBeTruthy();
    const dropId = Number((await drop.json()).id);

    await waitForAppReady(page);

    // Add ▾ → Workflows opens JSON upload modal (no upload in this path).
    await page.locator("#upload-open").click();
    await expect(page.locator("#upload-panel")).toBeVisible();
    await page.locator("#upload-open-workflows").click();
    await expect(page.locator("#workflow-upload-dialog")).toBeVisible();
    await expect(page.locator("#workflow-upload-browse")).toBeVisible();
    await page.locator("#workflow-upload-cancel").click();
    await expect(page.locator("#workflow-upload-dialog")).toBeHidden();

    // Sticky dashboard: start on Assets, open a workflow View — stay on Assets.
    await goAssets(page);
    await goWorkflows(page);
    const dropRow = page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${dropId}"]`);
    await expect(dropRow).toBeVisible({ timeout: 30_000 });
    await dropRow.getByRole("button", { name: "View" }).click();
    await expect(page.locator("#workflow-view-dialog")).toBeVisible();
    await expect(page.locator("#mode-workflows")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#workflows-dashboard")).toBeVisible();
    await page.locator("#workflow-view-close").click();

    // Search (Enter / search-go) filters Workflows by name.
    await page.locator("#search").fill(keepName);
    await page.locator("#search-go").click();
    await expect(
      page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${keepId}"]`)
    ).toBeVisible({ timeout: 20_000 });
    await expect(
      page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${dropId}"]`)
    ).toHaveCount(0);
    await page.locator("#search").fill("");
    await page.locator("#search-go").click();
    await expect(
      page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${dropId}"]`)
    ).toBeVisible({ timeout: 20_000 });

    // Batch Delete on Workflows tab (checkboxes + confirm).
    await page.locator("#batch-toggle").click();
    await expect(page.locator("#batch-panel")).toBeVisible();
    await page.locator("#batch-delete").click();
    await expect(page.locator("#batch-pick")).toBeVisible();
    await expect(page.locator("#viewer")).toHaveClass(/is-selecting/);
    const dropCheck = page.locator(
      `.jobs-sheet-item.is-workflow[data-workflow-id="${dropId}"] .card-check`
    );
    await expect(dropCheck).toBeVisible();
    await dropCheck.click();
    await expect(page.locator("#batch-pick-go")).toBeEnabled();
    await page.locator("#batch-pick-go").click();
    await expect(page.locator("#confirm-dialog")).toBeVisible();
    await page.locator("#confirm-delete").click();
    await expect(
      page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${dropId}"]`)
    ).toHaveCount(0, { timeout: 20_000 });
    await expect(
      page.locator(`.jobs-sheet-item.is-workflow[data-workflow-id="${keepId}"]`)
    ).toBeVisible();

    // Envelope export returns Prompt (+ Workflow when present) — API smoke.
    const both = await request.post("/api/workflows", {
      data: {
        name: `pw-env-${stamp}`,
        prompt: SAMPLE_PROMPT,
        workflow: SAMPLE_UI_WORKFLOW,
      },
    });
    expect(both.ok(), await both.text()).toBeTruthy();
    const bothId = Number((await both.json()).id);
    const exported = await request.get(`/api/workflows/${bothId}/export`);
    expect(exported.ok(), await exported.text()).toBeTruthy();
    const envelope = await exported.json();
    expect(envelope.Prompt || envelope.prompt).toBeTruthy();
    expect(envelope.Workflow || envelope.workflow).toBeTruthy();
  });

  test("workflow-sourced job Compare uses Workflow vs Submitted labels", async ({
    page,
    request,
  }) => {
    const stamp = Date.now().toString(36);
    const name = `pw-cmp-${stamp}`;
    const create = await request.post("/api/workflows", {
      data: {
        name,
        prompt: {
          "1": {
            class_type: "CLIPTextEncode",
            inputs: { text: "compare workflow left" },
            _meta: { title: "Positive" },
          },
        },
      },
    });
    expect(create.ok(), await create.text()).toBeTruthy();
    const workflowId = Number((await create.json()).id);
    const job = seedWorkflowJob({
      sourceWorkflowId: workflowId,
      cloudJobId: `pw-wf-cmp-${stamp}`,
      submittedPrompt: {
        "1": {
          class_type: "CLIPTextEncode",
          inputs: { text: "compare workflow right" },
          _meta: { title: "Positive" },
        },
      },
    });

    await waitForAppReady(page);
    await goJobs(page);

    const row = page.locator(`.jobs-sheet-item[data-job-id="${job.id}"]`);
    await expect(row).toBeVisible({ timeout: 30_000 });
    await row.getByRole("button", { name: "View" }).click();
    await expect(page.locator("#job-sheet")).toBeVisible();

    // Assets pane is output-only for workflow-sourced jobs.
    await page.locator('.job-nav[data-job-panel="assets"]').click();
    await expect(page.locator("#job-panel-assets")).toBeVisible();
    await expect(page.locator("#job-assets-compare")).toHaveClass(/is-output-only/);

    await page.locator('.job-nav[data-job-panel="compare"]').click();
    await expect(page.locator("#job-panel-compare")).toBeVisible();
    await expect(page.locator("#job-compare-label-source")).toHaveText("Workflow");
    await expect(page.locator("#job-compare-label-output")).toHaveText("Submitted");
    await expect(page.locator("#job-compare-stack")).not.toContainText("Could not load");
    await expect(page.locator("#job-compare-stack .job-compare-row")).toHaveCount(1, {
      timeout: 20_000,
    });
    await expect(page.locator("#job-compare-stack")).toContainText("compare workflow left");
    await expect(page.locator("#job-compare-stack")).toContainText("compare workflow right");

    // Sticky: opening job View from Jobs must not flip to Assets/Workflows.
    await expect(page.locator("#mode-jobs")).toHaveAttribute("aria-selected", "true");
    await expect(page.locator("#jobs-dashboard")).toBeVisible();

    await page.locator("#job-sheet-close").click();
    await expect(page.locator("#job-sheet")).toBeHidden();
  });
});
