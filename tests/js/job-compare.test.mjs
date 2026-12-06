import assert from "node:assert/strict";
import { createRequire } from "node:module";
import { fileURLToPath } from "node:url";
import path from "node:path";
import test from "node:test";

const require = createRequire(import.meta.url);
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const JobCompare = require(
    path.join(root, "src/Scribe.Server/wwwroot/js/job-compare.js")
);

test("normalizeClassTypeKey lowercases", () => {
    assert.equal(JobCompare.normalizeClassTypeKey(" FooBar "), "foobar");
});

test("matchCompareNodePairs pairs by class key case-insensitively", () => {
    const pairs = JobCompare.matchCompareNodePairs(
        [{ comfyUIId: "1", classType: "CLIPTextEncode", title: "Positive", inputs: { text: "a" } }],
        [{ comfyUIId: "1", classType: "cliptextencode", title: "Positive", inputs: { text: "b" } }]
    );
    assert.equal(pairs.length, 1);
    assert.ok(pairs[0].source);
    assert.ok(pairs[0].output);
    assert.equal(JobCompare.pairHasChanges(pairs[0]), true);
});

test("pairHasChanges ignores classType casing alone", () => {
    const pair = {
        source: { comfyUIId: "1", classType: "Foo", title: "Node", inputs: { seed: 1 } },
        output: { comfyUIId: "1", classType: "foo", title: "Node", inputs: { seed: 1 } }
    };
    assert.equal(JobCompare.pairHasChanges(pair), false);
});

test("changedInputKeys returns Set of differing input keys", () => {
    assert.equal(typeof JobCompare.changedInputKeys, "function");
    const keys = JobCompare.changedInputKeys(
        { inputs: { seed: 1, text: "a", steps: 20 } },
        { inputs: { seed: 2, text: "a", cfg: 7 } }
    );
    assert.ok(keys instanceof Set);
    assert.deepEqual([...keys].sort(), ["cfg", "seed", "steps"]);
    assert.equal(
        JobCompare.changedInputKeys(
            { inputs: { seed: 1 } },
            { inputs: { seed: 1 } }
        ).size,
        0
    );
    assert.equal(JobCompare.changedInputKeys(null, null).size, 0);
});

test("diffCompareTokens returns null for empty sides", () => {
    assert.equal(JobCompare.diffCompareTokens("", "hello"), null);
    assert.equal(JobCompare.diffCompareTokens("hello", ""), null);
});

test("diffCompareTokens highlights changed words", () => {
    const parts = JobCompare.diffCompareTokens("red cat", "blue cat");
    assert.ok(parts);
    assert.ok(parts.some((p) => p.type === "del" && p.text === "red"));
    assert.ok(parts.some((p) => p.type === "ins" && p.text === "blue"));
    assert.ok(parts.some((p) => p.type === "equal" && p.text === "cat"));
});

test("diffCompareTokens caps oversized inputs", () => {
    const left = Array.from({ length: 5000 }, (_, i) => `t${i}`).join(" ");
    const right = Array.from({ length: 5000 }, (_, i) => `u${i}`).join(" ");
    assert.equal(JobCompare.diffCompareTokens(left, right), null);
});

test("jobCompareSignature changes when outputs appear", () => {
    const before = JobCompare.jobCompareSignature({
        id: 7,
        status: "succeeded",
        updatedAt: 1,
        outputs: [],
        ingestedAssetIds: []
    });
    const after = JobCompare.jobCompareSignature({
        id: 7,
        status: "succeeded",
        updatedAt: 1,
        outputs: [{ id: "out" }],
        ingestedAssetIds: []
    });
    assert.notEqual(before, after);
});

test("jobSourceDisplayName handles null / missing source", () => {
    assert.equal(JobCompare.jobSourceDisplayName({ sourceFileName: "a.png", sourceAssetId: 3 }), "a.png");
    assert.equal(JobCompare.jobSourceDisplayName({ sourceAssetId: 9 }), "Asset #9");
    assert.equal(JobCompare.jobSourceDisplayName({ sourceAssetId: 0 }), "No source");
    assert.equal(JobCompare.jobSourceDisplayName({ sourceAssetId: null }), "No source");
    assert.equal(JobCompare.jobSourceDisplayName({}), "No source");
});

test("nodesFromNodesEndpointPayload accepts array or wrapped shapes", () => {
    const nodes = [{ comfyUIId: "1", classType: "X" }];
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload(nodes), nodes);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload({ nodes }), nodes);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload({ comfyUINodes: nodes }), nodes);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload(null), []);
});
