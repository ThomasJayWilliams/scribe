import type { APIRequestContext } from "@playwright/test";
import { seedJobWithNodes, uploadPng, type SeededAsset, type SeededJob } from "./api";

export type LibrarySeed = {
  safe: SeededAsset;
  nsfw: SeededAsset;
  output: SeededAsset;
  job: SeededJob;
};

let cached: LibrarySeed | null = null;

/** Upload gallery fixtures + insert a succeeded Cloud job (SQLite) once per worker. */
export async function ensureLibrarySeed(request: APIRequestContext): Promise<LibrarySeed> {
  if (cached) {
    return cached;
  }

  const stamp = Date.now().toString(36);
  const safe = await uploadPng(request, {
    fileName: `pw-safe-${stamp}.png`,
    comment: "playwright safe asset",
    isNSFW: false,
    tags: ["e2esafe", "gallery"],
    rgb: [40, 180, 90],
  });
  const nsfw = await uploadPng(request, {
    fileName: `pw-nsfw-${stamp}.png`,
    comment: "playwright nsfw asset",
    isNSFW: true,
    tags: ["e2ensfw", "gallery"],
    rgb: [180, 40, 90],
  });
  const output = await uploadPng(request, {
    fileName: `pw-out-${stamp}.png`,
    comment: "playwright job output",
    isNSFW: false,
    tags: ["e2ejob", "gallery"],
    rgb: [40, 90, 180],
  });
  const job = seedJobWithNodes({
    sourceAssetId: safe.id,
    outputAssetId: output.id,
    cloudJobId: `pw-job-${stamp}`,
  });

  cached = { safe, nsfw, output, job };
  return cached;
}
