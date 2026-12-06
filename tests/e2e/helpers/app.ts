import { expect, type Page } from "@playwright/test";

declare global {
  interface Window {
    ScribeControls?: {
      toasts?: {
        showInfo: (
          message: string,
          opts?: { title?: string; autoHideMs?: number; success?: boolean }
        ) => HTMLElement | null;
        showError: (
          message: string,
          opts?: { title?: string; autoHideMs?: number }
        ) => HTMLElement | null;
      };
    };
  }
}

export async function waitForAppReady(page: Page) {
  await page.goto("/");
  await expect(page.locator("#boot-screen")).toBeHidden({ timeout: 90_000 });
  await expect(page.locator("#mode-assets")).toBeVisible();
  await expect(page.locator("#mode-workflows")).toBeVisible();
  await expect(page.locator("#mode-jobs")).toBeVisible();
  await expect(page.locator("#toast-host")).toBeAttached();
  await expect(page.locator("#toast-stack")).toBeAttached();
}

export async function goAssets(page: Page) {
  await page.locator("#mode-assets").click();
  await expect(page.locator("#mode-assets")).toHaveAttribute("aria-selected", "true");
  await expect(page.locator("#assets-dashboard")).toBeVisible();
  await expect(page.locator("#workflows-dashboard")).toBeHidden();
  await expect(page.locator("#jobs-dashboard")).toBeHidden();
}

export async function goWorkflows(page: Page) {
  await page.locator("#mode-workflows").click();
  await expect(page.locator("#mode-workflows")).toHaveAttribute("aria-selected", "true");
  await expect(page.locator("#workflows-dashboard")).toBeVisible();
  await expect(page.locator("#assets-dashboard")).toBeHidden();
  await expect(page.locator("#jobs-dashboard")).toBeHidden();
}

export async function goJobs(page: Page) {
  await page.locator("#mode-jobs").click();
  await expect(page.locator("#mode-jobs")).toHaveAttribute("aria-selected", "true");
  await expect(page.locator("#jobs-dashboard")).toBeVisible();
  await expect(page.locator("#assets-dashboard")).toBeHidden();
  await expect(page.locator("#workflows-dashboard")).toBeHidden();
}

export async function waitForServerOnline(page: Page) {
  const chip = page.locator("#server-status-open");
  await expect(chip).toBeVisible();
  await expect
    .poll(async () => (await chip.getAttribute("data-state")) || "", { timeout: 60_000 })
    .toMatch(/online|degraded|ready/);
  await expect(page.locator("#server-status-label")).not.toHaveText("Checking…");
}

export function toastLocator(page: Page, text: string | RegExp) {
  return page.locator("#toast-stack .toast").filter({ hasText: text });
}

export async function expectNoErrorToast(page: Page, titleOrText?: string | RegExp) {
  const errors = page.locator("#toast-stack .toast.is-error");
  if (!titleOrText) {
    await expect(errors).toHaveCount(0);
    return;
  }
  await expect(errors.filter({ hasText: titleOrText })).toHaveCount(0);
}
