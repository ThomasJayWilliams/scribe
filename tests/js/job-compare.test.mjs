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

test("API contract exports every helper site.js depends on", () => {
    assert.ok(Array.isArray(JobCompare.REQUIRED_EXPORTS));
    assert.ok(JobCompare.REQUIRED_EXPORTS.includes("changedInputKeys"));
    assert.ok(JobCompare.REQUIRED_EXPORTS.includes("normalizeClassTypeKey"));
    assert.ok(JobCompare.REQUIRED_EXPORTS.includes("collectPairHighlightKeys"));
    assert.ok(JobCompare.REQUIRED_EXPORTS.includes("nodesFromPromptGraph"));
    assert.equal(typeof JobCompare.assertApiComplete, "function");
    assert.equal(JobCompare.assertApiComplete(JobCompare), JobCompare);
    for (const name of JobCompare.REQUIRED_EXPORTS) {
        assert.equal(typeof JobCompare[name], "function", name + " must be a function");
    }
});

test("normalizeClassTypeKey lowercases and tolerates null", () => {
    assert.equal(JobCompare.normalizeClassTypeKey(" FooBar "), "foobar");
    assert.equal(JobCompare.normalizeClassTypeKey(null), "");
    assert.equal(JobCompare.normalizeClassTypeKey(undefined), "");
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

test("matchCompareNodePairs keeps positive/negative CLIP roles apart", () => {
    const source = [
        { comfyUIId: "10", classType: "CLIPTextEncode", title: "Positive Prompt", inputs: { text: "cat" } },
        { comfyUIId: "11", classType: "CLIPTextEncode", title: "Negative Prompt", inputs: { text: "blur" } }
    ];
    // Remapped ids but same titles/roles — should still pair by role, not cross-wire.
    const output = [
        { comfyUIId: "20", classType: "CLIPTextEncode", title: "Negative Prompt", inputs: { text: "blurry" } },
        { comfyUIId: "21", classType: "CLIPTextEncode", title: "Positive Prompt", inputs: { text: "dog" } }
    ];
    const pairs = JobCompare.matchCompareNodePairs(source, output);
    assert.equal(pairs.length, 2);
    const pos = pairs.find((p) => p.source && p.source.comfyUIId === "10");
    const neg = pairs.find((p) => p.source && p.source.comfyUIId === "11");
    assert.ok(pos && pos.output);
    assert.ok(neg && neg.output);
    assert.equal(pos.output.title, "Positive Prompt");
    assert.equal(neg.output.title, "Negative Prompt");
    assert.equal(pos.output.inputs.text, "dog");
    assert.equal(neg.output.inputs.text, "blurry");
});

test("matchCompareNodePairs uses graph link roles when titles lack positive/negative", () => {
    const source = [
        { comfyUIId: "1", classType: "CLIPTextEncode", title: "Encode A", inputs: { text: "a" } },
        { comfyUIId: "2", classType: "CLIPTextEncode", title: "Encode B", inputs: { text: "b" } },
        {
            comfyUIId: "3",
            classType: "KSampler",
            title: "Sample",
            inputs: { positive: ["1", 0], negative: ["2", 0], seed: 1 }
        }
    ];
    const output = [
        { comfyUIId: "1", classType: "CLIPTextEncode", title: "Encode A", inputs: { text: "aa" } },
        { comfyUIId: "2", classType: "CLIPTextEncode", title: "Encode B", inputs: { text: "bb" } },
        {
            comfyUIId: "3",
            classType: "KSampler",
            title: "Sample",
            inputs: { positive: ["1", 0], negative: ["2", 0], seed: 2 }
        }
    ];
    const pairs = JobCompare.matchCompareNodePairs(source, output);
    const encodeA = pairs.find((p) => p.source && p.source.comfyUIId === "1");
    assert.ok(encodeA && encodeA.output);
    assert.equal(encodeA.source._role, "positive");
    assert.equal(encodeA.output._role, "positive");
});

test("pairHasChanges ignores classType casing alone", () => {
    const pair = {
        source: { comfyUIId: "1", classType: "Foo", title: "Node", inputs: { seed: 1 } },
        output: { comfyUIId: "1", classType: "foo", title: "Node", inputs: { seed: 1 } }
    };
    assert.equal(JobCompare.pairHasChanges(pair), false);
    const keys = JobCompare.collectPairHighlightKeys(pair);
    assert.equal(keys.has("class_type"), false);
    assert.equal(keys.size, 0);
});

test("collectPairHighlightKeys marks unpaired nodes fully changed", () => {
    const keys = JobCompare.collectPairHighlightKeys({
        source: { comfyUIId: "1", classType: "X", title: "Only", inputs: { seed: 1, steps: 20 } },
        output: null
    });
    assert.ok(keys.has("class_type"));
    assert.ok(keys.has("seed"));
    assert.ok(keys.has("steps"));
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
    assert.equal(JobCompare.changedInputKeys({ inputs: "raw" }, { inputs: "raw" }).size, 0);
});

test("diffCompareTokens returns null for empty / null sides (past LCS crash)", () => {
    assert.equal(JobCompare.diffCompareTokens("", "hello"), null);
    assert.equal(JobCompare.diffCompareTokens("hello", ""), null);
    assert.equal(JobCompare.diffCompareTokens(null, "hello"), null);
    assert.equal(JobCompare.diffCompareTokens("hello", null), null);
    assert.equal(JobCompare.diffCompareTokens(undefined, undefined), null);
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
    assert.ok(JobCompare.DIFF_TOKEN_MAX <= 4000);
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

test("jobSourceDisplayName prefers sourceWorkflowName", () => {
    assert.equal(
        JobCompare.jobSourceDisplayName({
            sourceWorkflowName: "wf-alpha",
            sourceWorkflowId: 4,
            sourceFileName: "a.png",
            sourceAssetId: 3
        }),
        "wf-alpha"
    );
    assert.equal(
        JobCompare.jobSourceDisplayName({ sourceWorkflowId: 12 }),
        "Workflow #12"
    );
});

test("nodesFromNodesEndpointPayload accepts array or wrapped shapes", () => {
    const nodes = [{ comfyUIId: "1", classType: "X" }];
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload(nodes), nodes);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload({ nodes }), nodes);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload({ comfyUINodes: nodes }), nodes);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload(null), []);
    assert.deepEqual(JobCompare.nodesFromNodesEndpointPayload({}), []);
});

test("nodesFromPromptGraph flattens API prompt objects", () => {
    const nodes = JobCompare.nodesFromPromptGraph({
        "5": {
            class_type: "CLIPTextEncode",
            inputs: { text: "hello" },
            _meta: { title: "Positive" }
        },
        "bad": null,
        "6": {
            classType: "KSampler",
            inputs: { seed: 1 }
        }
    });
    assert.equal(nodes.length, 2);
    assert.equal(nodes[0].comfyUIId, "5");
    assert.equal(nodes[0].classType, "CLIPTextEncode");
    assert.equal(nodes[0].title, "Positive");
    assert.equal(nodes[1].comfyUIId, "6");
    assert.equal(nodes[1].title, "KSampler");
    assert.deepEqual(JobCompare.nodesFromPromptGraph(null), []);
    assert.deepEqual(JobCompare.nodesFromPromptGraph([]), []);
});

test("normalizeCompareNode parses string inputs and class_type alias", () => {
    const node = JobCompare.normalizeCompareNode({
        comfyUIId: 42,
        class_type: "Foo",
        title: " ",
        inputs: "{\"seed\":3}"
    });
    assert.equal(node.comfyUIId, "42");
    assert.equal(node.classType, "Foo");
    assert.equal(node.title, "Foo");
    assert.deepEqual(node.inputs, { seed: 3 });
    assert.equal(JobCompare.normalizeCompareNode(null), null);
});
