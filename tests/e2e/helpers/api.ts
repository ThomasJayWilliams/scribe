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
  sourceAssetId: number;
  outputAssetId: number;
};

const fixturesDir = path.join(__dirname, "..", ".fixtures");
const dbPath = path.resolve(__dirname, "../../../src/Scribe.Server/Scribe.Server.db");
const baseURL = () => process.env.SCRIBE_BASE_URL || "http://127.0.0.1:5062";

export function getDbPath() {
  return dbPath;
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

  const raw = execFileSync("curl", args, { encoding: "utf8" });
  const body = JSON.parse(raw);
  const asset = body.asset;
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
  CloudJobId, SourceAssetId, Status, Progress, ProgressMessage, ErrorMessage,
  CreatedAt, UpdatedAt, IngestedAssetIds, IngestMeta, OutputsJson, PromptJson, CreditsUsed
) VALUES (
  '${esc(cloudJobId)}',
  ${opts.sourceAssetId},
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

  const out = execFileSync("sqlite3", [dbPath, sql], { encoding: "utf8" }).trim();
  const id = Number(out.split("\n").pop());
  if (!Number.isFinite(id) || id <= 0) {
    throw new Error(`seedJobWithNodes failed; sqlite out=${JSON.stringify(out)}`);
  }
  return {
    id,
    cloudJobId,
    sourceAssetId: opts.sourceAssetId,
    outputAssetId: opts.outputAssetId,
  };
}
