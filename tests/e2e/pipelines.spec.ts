import { expect, test, type APIRequestContext } from "@playwright/test";
import { waitForAppReady } from "./helpers/app";

const ApiPromptA = JSON.stringify({
  "9": { class_type: "SaveImage", inputs: { images: ["8", 0] } },
  "8": { class_type: "VAEDecode", inputs: { samples: ["7", 0], vae: ["4", 2] } },
});

const ApiPromptB = JSON.stringify({
  "10": { class_type: "LoadImage", inputs: { image: "in.png" } },
  "11": { class_type: "PreviewImage", inputs: { images: ["10", 0] } },
});

async function createWorkflow(request: APIRequestContext, name: string, prompt: string) {
  const create = await request.post("/api/workflows", {
    data: { name, prompt: JSON.parse(prompt) },
  });
  expect(create.ok(), await create.text()).toBeTruthy();
  const created = await create.json();
  const id = Number(created.id ?? created.Id);
  expect(id).toBeGreaterThan(0);
  return id;
}

test.describe("Pipelines library", () => {
  // Seaweed boot on cold start can eat most of the default 90s budget.
  test("navbar opens sheet; API create + view shows stages", async ({ page, request }) => {
    test.setTimeout(180_000);
    const stamp = Date.now().toString(36);
    const wfA = await createWorkflow(request, `pw-pipe-a-${stamp}`, ApiPromptA);
    const wfB = await createWorkflow(request, `pw-pipe-b-${stamp}`, ApiPromptB);
    const name = `pw-pipe-${stamp}`;

    const create = await request.post("/api/pipelines", {
      data: {
        name,
        stages: [
          { workflowId: wfA },
          {
            workflowId: wfB,
            handoffPins: [
              { from: { nodeId: "9", slot: 0 }, to: { nodeId: "10", slot: 0 } },
            ],
          },
        ],
      },
    });
    expect(create.ok(), await create.text()).toBeTruthy();
    const created = await create.json();
    const id = Number(created.id ?? created.Id);
    expect(id).toBeGreaterThan(0);

    await waitForAppReady(page);
    await expect(page.locator("#pipelines-open")).toBeVisible();
    await page.locator("#pipelines-open").click();

    const sheet = page.locator("#pipeline-sheet");
    await expect(sheet).toBeVisible();
    const row = page.locator(`.jobs-sheet-item[data-pipeline-id="${id}"]`);
    await expect(row).toBeVisible({ timeout: 30_000 });
    await expect(row.locator(".jobs-sheet-name")).toContainText(name);

    await row.getByRole("button", { name: "View" }).click();
    const view = page.locator("#pipeline-view-dialog");
    await expect(view).toBeVisible();
    await expect(view.locator("#pipeline-view-name")).toContainText(name);
    await expect(view.locator("#pipeline-view-run")).toBeVisible();
    await expect(view.locator("#pipeline-run-pause-host .blur-switch")).toBeVisible();
    await expect(view.locator("#pipeline-run-pause")).toBeAttached();
    await expect(view.locator("#pipeline-view-stages .pipeline-view-stage")).toHaveCount(2);

    // Progress nav is always visible; idle Progress is empty.
    const progressNav = view.locator("#pipeline-view-progress-nav");
    await expect(progressNav).toBeVisible();
    await progressNav.click();
    await expect(progressNav).toHaveAttribute("aria-pressed", "true");
    await expect(view.locator("#pipeline-panel-progress")).toBeVisible();
    await expect(view.locator("#pipeline-progress-empty")).toBeVisible();
    await expect(view.locator("#pipeline-progress-list .jobs-sheet-item")).toHaveCount(0);
    await view.locator("#pipeline-view-menu [data-pipeline-panel='info']").click();
    await expect(view.locator("#pipeline-view-menu [data-pipeline-panel='info']")).toHaveAttribute(
      "aria-pressed",
      "true"
    );

    // Close View so sheet New is actionable (View sits above the sheet).
    await view.locator("#pipeline-view-close").click();
    await expect(view).toBeHidden();

    // Full-size setup wizard opens without starting a job (Save path only).
    await page.locator("#pipeline-sheet-create").click();
    const setup = page.locator("#pipeline-setup");
    await expect(setup).toBeVisible();
    await expect(setup).toHaveClass(/pipeline-setup-wizard/);
    await expect(setup.locator("#pipeline-setup-title")).toContainText("New pipeline");
    await expect(setup.locator("#pipeline-setup-save")).toBeHidden();
    await expect(setup.locator("#pipeline-setup-next")).toBeVisible();
    await page.locator("#pipeline-setup-cancel").click();
    await expect(setup).toBeHidden();
  });
});
