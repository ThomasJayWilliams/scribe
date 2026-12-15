import { execFileSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import type { APIRequestContext } from "@playwright/test";
import { writeRgbPng } from "./png";

export type SeededAsset = {
  id: number;
  fileName: string;
  isNSFW: boolean;
  comment: string;
  tags: string[];
};

export type SeededJob = {
  id: number;
  cloudJobId: string;
  sourceAssetId: number | null;
  sourceWorkflowId?: number | null;
  outputAssetId: number | null;
};

const fixturesDir = path.join(__dirname, "..", ".fixtures");
function resolveUserDataDbPath(): string {
  const local =
    process.env.LOCALAPPDATA
    || process.env.XDG_DATA_HOME
    || path.join(process.env.HOME || process.env.USERPROFILE || "", ".local", "share");
  return path.join(local, "Scribe", "Scribe.Server.db");
}
const dbPath = resolveUserDataDbPath();
const baseURL = () => process.env.SCRIBE_BASE_URL || "http://127.0.0.1:5062";
/** Fixed PATH for spawned tools (Sonar S4036 — no user-writable PATH entries). */
const SAFE_TOOL_ENV = {
  ...process.env,
  PATH: "/usr/bin:/bin:/usr/local/bin",
};

function runTool(command: string, args: string[]): string {
  return execFileSync(command, args, {
    encoding: "utf8",
    env: SAFE_TOOL_ENV,
  });
}

export function getDbPath() {
  return dbPath;
}

/** Playwright webServer only needs HTTP 200 from /api/ready; wait for filer=true before uploads. */
export async function waitForFilerReady(timeoutMs = 120_000) {
  const started = Date.now();
  let last = "";
  while (Date.now() - started < timeoutMs) {
    try {
      const raw = runTool("curl", ["-sS", `${baseURL()}/api/ready`]);
      last = raw;
      const body = JSON.parse(raw);
      if (body && (body.filer === true || body.status === "ready")) {
        return;
      }
    } catch {
      // server still booting
    }
    await new Promise((r) => setTimeout(r, 500));
  }
  throw new Error(`Seaweed filer not ready within ${timeoutMs}ms; last=/api/ready ${last}`);
}

export async function uploadPng(
  _request: APIRequestContext,
  opts: {
    fileName: string;
    comment?: string;
    isNSFW?: boolean;
    tags?: string[];
    rgb?: [number, number, number];
  }
): Promise<SeededAsset> {
  await waitForFilerReady();
  const filePath = path.join(fixturesDir, opts.fileName);
  writeRgbPng(filePath, { rgb: opts.rgb });

  const args = [
    "-sS",
    "-F", `File=@${filePath};type=image/png;filename=${opts.fileName}`,
    "-F", `Comment=${opts.comment ?? ""}`,
    "-F", `IsNSFW=${Boolean(opts.isNSFW)}`,
    "-F", "IgnoreDuplicates=true",
  ];
  for (const tag of opts.tags ?? []) {
    args.push("-F", `Tags=${tag}`);
  }
  args.push(`${baseURL()}/api/assets`);

  let raw = "";
  let body: {
    asset?: SeededAsset & { id: number; tags?: { name: string }[] };
    skippedDuplicate?: boolean;
    existingAssetId?: number;
  } = {};
  // Brief retry when a cold start still races the first filer write.
  for (let attempt = 0; attempt < 8; attempt += 1) {
    raw = runTool("curl", args);
    try {
      body = JSON.parse(raw);
    } catch {
      body = {};
    }
    if (body.asset?.id || (body.skippedDuplicate && body.existingAssetId)) {
      break;
    }
    if (String(raw).includes("Seaweed") || String(raw).includes("Filer")) {
      await waitForFilerReady(30_000);
      await new Promise((r) => setTimeout(r, 500));
      continue;
    }
    break;
  }

  let asset = body.asset as
    | (SeededAsset & { id: number; tags?: { name: string }[]; fileName?: string; isNSFW?: boolean; comment?: string })
    | undefined;
  // IgnoreDuplicates can skip a content-hash hit; reuse the existing library row.
  if (!asset?.id && body.skippedDuplicate && body.existingAssetId) {
    const existingId = Number(body.existingAssetId);
    const getRaw = runTool("curl", [
      "-sS",
      `${baseURL()}/api/assets/${existingId}`,
    ]);
    asset = JSON.parse(getRaw);
  }
  if (!asset?.id) {
    throw new Error(`uploadPng failed: ${raw}`);
  }
  return {
    id: Number(asset.id),
    fileName: String(asset.fileName || opts.fileName),
    isNSFW: Boolean(asset.isNSFW),
    comment: String(asset.comment || opts.comment || ""),
    tags: (asset.tags || []).map((t: { name: string }) => t.name),
  };
}

export async function createTag(request: APIRequestContext, name: string) {
  const response = await request.post(`/api/tags?tagName=${encodeURIComponent(name)}`);
  if (response.status() === 409) {
    return name;
  }
  if (!response.ok()) {
    throw new Error(`createTag failed: ${response.status()} ${await response.text()}`);
  }
  return name;
}

/** Seed AssetNodes + a succeeded Cloud job so Jobs modal Assets/Compare have data. */
export function seedJobWithNodes(opts: {
  sourceAssetId: number;
  outputAssetId: number;
  cloudJobId?: string;
}): SeededJob {
  if (!fs.existsSync(dbPath)) {
    throw new Error(`SQLite DB not found at ${dbPath}`);
  }

  const cloudJobId = opts.cloudJobId || `pw-smoke-${Date.now()}`;
  const now = Date.now();
  const prompt = JSON.stringify({
    "1": {
      class_type: "CLIPTextEncode",
      inputs: { text: "playwright source prompt", clip: ["4", 0] },
      _meta: { title: "Positive" },
    },
    "2": {
      class_type: "CLIPTextEncode",
      inputs: { text: "playwright output prompt", clip: ["4", 0] },
      _meta: { title: "Positive" },
    },
    "4": {
      class_type: "CheckpointLoaderSimple",
      inputs: { ckpt_name: "smoke.safetensors" },
      _meta: { title: "Load Checkpoint" },
    },
  });

  const sourceInputs = JSON.stringify({ text: "playwright source prompt", clip: ["4", 0] });
  const outputInputs = JSON.stringify({ text: "playwright output prompt", clip: ["4", 0] });
  const ckptInputs = JSON.stringify({ ckpt_name: "smoke.safetensors" });
  const esc = (s: string) => s.replace(/'/g, "''");

  const sql = `
DELETE FROM AssetNodes WHERE AssetId IN (${opts.sourceAssetId}, ${opts.outputAssetId});
INSERT INTO AssetNodes (AssetId, ComfyUIId, Title, ClassType, Inputs) VALUES
  (${opts.sourceAssetId}, 1, 'Positive', 'CLIPTextEncode', '${esc(sourceInputs)}'),
  (${opts.sourceAssetId}, 4, 'Load Checkpoint', 'CheckpointLoaderSimple', '${esc(ckptInputs)}'),
  (${opts.outputAssetId}, 2, 'Positive', 'CLIPTextEncode', '${esc(outputInputs)}'),
  (${opts.outputAssetId}, 4, 'Load Checkpoint', 'CheckpointLoaderSimple', '${esc(ckptInputs)}');
UPDATE Assets SET HasPrompt = 1 WHERE Id IN (${opts.sourceAssetId}, ${opts.outputAssetId});
INSERT INTO ComfyCloudJobs (
  CloudJobId, SourceAssetId, SourceWorkflowId, Status, Progress, ProgressMessage, ErrorMessage,
  CreatedAt, UpdatedAt, IngestedAssetIds, IngestMeta, OutputsJson, PromptJson, CreditsUsed
) VALUES (
  '${esc(cloudJobId)}',
  ${opts.sourceAssetId},
  NULL,
  'succeeded',
  1.0,
  'done',
  NULL,
  ${now},
  ${now},
  '[${opts.outputAssetId}]',
  '{"tags":["e2ejob"],"isNsfw":false,"comment":"playwright job"}',
  '[]',
  '${esc(prompt)}',
  0.5
);
SELECT Id FROM ComfyCloudJobs WHERE CloudJobId = '${esc(cloudJobId)}';
`;

  const out = runTool("sqlite3", [dbPath, sql]).trim();
  const id = Number(out.split("\n").pop());
  if (!Number.isFinite(id) || id <= 0) {
    throw new Error(`seedJobWithNodes failed; sqlite out=${JSON.stringify(out)}`);
  }
  return {
    id,
    cloudJobId,
    sourceAssetId: opts.sourceAssetId,
    sourceWorkflowId: null,
    outputAssetId: opts.outputAssetId,
  };
}

/**
 * Seed a succeeded Cloud job sourced from a library workflow (SourceAssetId null).
 * Compare uses workflow Prompt vs submitted job PromptJson.
 */
export function seedWorkflowJob(opts: {
  sourceWorkflowId: number;
  cloudJobId?: string;
  workflowPrompt?: Record<string, unknown>;
  submittedPrompt?: Record<string, unknown>;
  outputAssetId?: number | null;
}): SeededJob {
  if (!fs.existsSync(dbPath)) {
    throw new Error(`SQLite DB not found at ${dbPath}`);
  }

  const cloudJobId = opts.cloudJobId || `pw-wf-job-${Date.now()}`;
  const now = Date.now();
  const submittedPrompt = opts.submittedPrompt || {
    "1": {
      class_type: "CLIPTextEncode",
      inputs: { text: "playwright workflow submitted prompt" },
      _meta: { title: "Positive" },
    },
  };
  const esc = (s: string) => s.replace(/'/g, "''");
  const submittedPromptJson = JSON.stringify(submittedPrompt);
  const ingested =
    opts.outputAssetId && opts.outputAssetId > 0
      ? `[${opts.outputAssetId}]`
      : "[]";
  // Only overwrite Workflows.PromptJson when the caller supplies one; otherwise keep
  // whatever Create already stored (Compare left side).
  const updateWorkflowPrompt = opts.workflowPrompt
    ? `UPDATE Workflows SET PromptJson = '${esc(JSON.stringify(opts.workflowPrompt))}'
WHERE Id = ${opts.sourceWorkflowId};`
    : "";

  const sql = `
${updateWorkflowPrompt}
INSERT INTO ComfyCloudJobs (
  CloudJobId, SourceAssetId, SourceWorkflowId, Status, Progress, ProgressMessage, ErrorMessage,
  CreatedAt, UpdatedAt, IngestedAssetIds, IngestMeta, OutputsJson, PromptJson, CreditsUsed
) VALUES (
  '${esc(cloudJobId)}',
  NULL,
  ${opts.sourceWorkflowId},
  'succeeded',
  1.0,
  'done',
  NULL,
  ${now},
  ${now},
  '${ingested}',
  '{"tags":["e2ewfjob"],"isNsfw":false,"comment":"playwright workflow job"}',
  '[]',
  '${esc(submittedPromptJson)}',
  0.25
);
SELECT Id FROM ComfyCloudJobs WHERE CloudJobId = '${esc(cloudJobId)}';
`;

  const out = runTool("sqlite3", [dbPath, sql]).trim();
  const id = Number(out.split("\n").pop());
  if (!Number.isFinite(id) || id <= 0) {
    throw new Error(`seedWorkflowJob failed; sqlite out=${JSON.stringify(out)}`);
  }
  return {
    id,
    cloudJobId,
    sourceAssetId: null,
    sourceWorkflowId: opts.sourceWorkflowId,
    outputAssetId: opts.outputAssetId ?? null,
  };
}
