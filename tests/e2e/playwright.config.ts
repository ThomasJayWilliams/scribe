import { defineConfig, devices } from "@playwright/test";
import path from "node:path";

/**
 * Opt-in only. Never hooked from `dotnet test`, MSI, or app startup.
 * Run deliberately from this folder:
 *   npm test
 *   npx playwright test
 */

const rootDir = path.resolve(__dirname, "../..");
const serverDir = path.join(rootDir, "src", "Scribe.Server");
const baseURL = process.env.SCRIBE_BASE_URL || "http://127.0.0.1:5062";
const reuse = process.env.SCRIBE_REUSE_SERVER === "1" || !process.env.CI;

const dotnetHome = process.env.DOTNET_ROOT || path.join(process.env.HOME || "", ".dotnet");
const pathEnv = [dotnetHome, process.env.PATH].filter(Boolean).join(path.delimiter);

export default defineConfig({
  testDir: "./",
  testMatch: /.*\.spec\.ts/,
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: 0,
  workers: 1,
  timeout: 90_000,
  expect: { timeout: 20_000 },
  reporter: [["list"]],
  use: {
    baseURL,
    trace: "on-first-retry",
    screenshot: "only-on-failure",
    video: "off",
  },
  projects: [
    {
      name: "chromium",
      use: { ...devices["Desktop Chrome"] },
    },
  ],
  // Starts `dotnet run` unless SCRIBE_SKIP_WEBSERVER=1 (server already up).
  webServer: process.env.SCRIBE_SKIP_WEBSERVER === "1"
    ? undefined
    : {
        command: "dotnet run --launch-profile http",
        cwd: serverDir,
        url: `${baseURL}/api/ready`,
        reuseExistingServer: reuse,
        timeout: 180_000,
        stdout: "pipe",
        stderr: "pipe",
        env: {
          ...process.env,
          PATH: pathEnv,
          DOTNET_ROOT: dotnetHome,
          ASPNETCORE_ENVIRONMENT: "Development",
          ASPNETCORE_URLS: "http://127.0.0.1:5062",
        },
      },
});
