(function (global) {
    "use strict";

    function normalizeNodeInputs(inputs) {
        if (inputs == null || inputs === "") {
            return null;
        }
        if (typeof inputs === "string") {
            try {
                return JSON.parse(inputs);
            } catch (error) {
                return inputs;
            }
        }
        if (typeof inputs === "object" && inputs.root && typeof inputs.root === "object") {
            return inputs.root;
        }
        return inputs;
    }

    function isCloudLinkRef(value) {
        return Array.isArray(value)
            && value.length === 2
            && (typeof value[0] === "string" || typeof value[0] === "number")
            && typeof value[1] === "number"
            && Number.isFinite(value[1]);
    }

    function normalizeClassTypeKey(value) {
        return String(value || "").trim().toLowerCase();
    }

    function normalizeCompareNode(node) {
        if (!node || typeof node !== "object") {
            return null;
        }
        const classType = String(node.classType || node.class_type || "").trim();
        const title = String(node.title || "").trim() || classType || String(node.comfyUIId || "");
        return {
            comfyUIId: node.comfyUIId != null && node.comfyUIId !== ""
                ? String(node.comfyUIId)
                : "",
            classType: classType,
            title: title,
            inputs: normalizeNodeInputs(node.inputs)
        };
    }

    function compareValuesEqual(left, right) {
        if (left === right) {
            return true;
        }
        if (left == null || right == null) {
            return left == null && right == null;
        }
        if (typeof left !== typeof right) {
            return false;
        }
        if (typeof left !== "object") {
            return left === right;
        }
        try {
            return JSON.stringify(left) === JSON.stringify(right);
        } catch (error) {
            return false;
        }
    }

    function titleRoleToken(title) {
        const text = String(title || "").toLowerCase();
        if (!text) {
            return "";
        }
        if (/\bpositive\b/.test(text)) {
            return "positive";
        }
        if (/\bnegative\b/.test(text)) {
            return "negative";
        }
        return "";
    }

    function buildNodeProducerRoles(nodes) {
        const rolesByProducer = new Map();
        for (const node of nodes) {
            const inputs = node.inputs && typeof node.inputs === "object" && !Array.isArray(node.inputs)
                ? node.inputs
                : null;
            if (!inputs) {
                continue;
            }
            for (const [inputName, value] of Object.entries(inputs)) {
                if (!isCloudLinkRef(value)) {
                    continue;
                }
                const producerId = String(value[0]);
                const role = String(inputName || "").trim().toLowerCase();
                if (!role) {
                    continue;
                }
                let set = rolesByProducer.get(producerId);
                if (!set) {
                    set = new Set();
                    rolesByProducer.set(producerId, set);
                }
                set.add(role);
            }
        }
        return rolesByProducer;
    }

    function annotateCompareNodes(nodes) {
        const list = (Array.isArray(nodes) ? nodes : [])
            .map(normalizeCompareNode)
            .filter(Boolean);
        const producerRoles = buildNodeProducerRoles(list);
        return list.map((node, index) => {
            const id = node.comfyUIId || ("idx:" + index);
            const titleRole = titleRoleToken(node.title);
            const linkRoles = Array.from(producerRoles.get(id) || []).sort();
            let graphRole = "";
            if (linkRoles.includes("positive") && !linkRoles.includes("negative")) {
                graphRole = "positive";
            } else if (linkRoles.includes("negative") && !linkRoles.includes("positive")) {
                graphRole = "negative";
            } else if (linkRoles.length) {
                graphRole = linkRoles.join(",");
            }
            const role = titleRole || graphRole || "";
            const classKey = normalizeClassTypeKey(node.classType);
            return {
                ...node,
                _index: index,
                _idKey: id,
                _classKey: classKey,
                _titleKey: String(node.title || "").trim().toLowerCase(),
                _role: role,
                _roleKey: (classKey || "_") + "|" + (role || "_")
            };
        });
    }

    function takeBestMatch(candidates, predicate) {
        for (let i = 0; i < candidates.length; i += 1) {
            if (predicate(candidates[i])) {
                return candidates.splice(i, 1)[0];
            }
        }
        return null;
    }

    function matchCompareNodePairs(sourceNodes, outputNodes) {
        const sources = annotateCompareNodes(sourceNodes);
        const outputs = annotateCompareNodes(outputNodes);
        const remaining = outputs.slice();
        const pairs = [];

        const claim = (source, output) => {
            pairs.push({ source: source || null, output: output || null });
        };

        for (const source of sources) {
            let match = null;
            if (source.comfyUIId) {
                match = takeBestMatch(
                    remaining,
                    (row) => row.comfyUIId === source.comfyUIId
                        && row._classKey === source._classKey
                );
            }
            if (!match && source._titleKey && source._classKey) {
                match = takeBestMatch(
                    remaining,
                    (row) => row._classKey === source._classKey
                        && row._titleKey === source._titleKey
                        && (!source._role || !row._role || row._role === source._role)
                );
            }
            if (!match && source._classKey) {
                match = takeBestMatch(
                    remaining,
                    (row) => row._roleKey === source._roleKey
                );
            }
            if (!match && source._classKey && source._role) {
                match = takeBestMatch(
                    remaining,
                    (row) => row._classKey === source._classKey
                        && row._role === source._role
                );
            }
            if (!match && source._classKey && !source._role) {
                match = takeBestMatch(
                    remaining,
                    (row) => row._classKey === source._classKey && !row._role
                );
            }
            claim(source, match);
        }

        for (const output of remaining) {
            pairs.push({ source: null, output: output });
        }
        return pairs;
    }

    function changedInputKeys(sourceNode, outputNode) {
        const left = sourceNode && sourceNode.inputs
            && typeof sourceNode.inputs === "object"
            && !Array.isArray(sourceNode.inputs)
            ? sourceNode.inputs
            : {};
        const right = outputNode && outputNode.inputs
            && typeof outputNode.inputs === "object"
            && !Array.isArray(outputNode.inputs)
            ? outputNode.inputs
            : {};
        const keys = new Set([...Object.keys(left), ...Object.keys(right)]);
        const changed = new Set();
        for (const key of keys) {
            if (!compareValuesEqual(left[key], right[key])) {
                changed.add(key);
            }
        }
        return changed;
    }

    function pairHasChanges(pair) {
        if (!pair || !pair.source || !pair.output) {
            return true;
        }
        if (normalizeClassTypeKey(pair.source.classType)
                !== normalizeClassTypeKey(pair.output.classType)
            || String(pair.source.title || "") !== String(pair.output.title || "")
            || String(pair.source.comfyUIId || "") !== String(pair.output.comfyUIId || "")) {
            return true;
        }
        return changedInputKeys(pair.source, pair.output).size > 0;
    }

    function tokenizeCompareString(text) {
        const source = String(text);
        if (!source) {
            return [];
        }
        return source.match(/\s+|[A-Za-z0-9_]+|[^\sA-Za-z0-9_]/g) || [source];
    }

    function diffCompareTokens(leftText, rightText) {
        const left = tokenizeCompareString(leftText);
        const right = tokenizeCompareString(rightText);
        const n = left.length;
        const m = right.length;
        const maxTokens = 4000;
        const maxCells = 1_500_000;
        if (!n || !m || n > maxTokens || m > maxTokens || n * m > maxCells) {
            return null;
        }
        const dp = Array.from({ length: n + 1 }, () => new Array(m + 1).fill(0));
        for (let i = n - 1; i >= 0; i -= 1) {
            for (let j = m - 1; j >= 0; j -= 1) {
                if (left[i] === right[j]) {
                    dp[i][j] = dp[i + 1][j + 1] + 1;
                } else {
                    dp[i][j] = Math.max(dp[i + 1][j], dp[i][j + 1]);
                }
            }
        }
        const parts = [];
        let i = 0;
        let j = 0;
        while (i < n && j < m) {
            if (left[i] === right[j]) {
                parts.push({ type: "equal", text: left[i] });
                i += 1;
                j += 1;
            } else if (dp[i + 1][j] >= dp[i][j + 1]) {
                parts.push({ type: "del", text: left[i] });
                i += 1;
            } else {
                parts.push({ type: "ins", text: right[j] });
                j += 1;
            }
        }
        while (i < n) {
            parts.push({ type: "del", text: left[i] });
            i += 1;
        }
        while (j < m) {
            parts.push({ type: "ins", text: right[j] });
            j += 1;
        }
        return parts;
    }

    function jobCompareSignature(job) {
        if (!job) {
            return "";
        }
        const outputs = Array.isArray(job.outputs)
            ? job.outputs.map((o) => (o && o.id) || "").join(",")
            : "";
        const ingested = Array.isArray(job.ingestedAssetIds)
            ? job.ingestedAssetIds.join(",")
            : "";
        return [
            job.id,
            job.status,
            job.updatedAt,
            job.savedAssetId || "",
            ingested,
            outputs,
            job.progress,
            job.progressMessage || "",
            job.errorMessage || ""
        ].join("|");
    }

    /** Display label when Jobs list/modal has a nullable / deleted source. */
    function jobSourceDisplayName(job) {
        const fileName = job && (job.sourceFileName || job.SourceFileName);
        if (fileName) {
            return String(fileName);
        }
        const id = Number(job && (job.sourceAssetId || job.SourceAssetId)) || 0;
        return id > 0 ? ("Asset #" + id) : "No source";
    }

    function nodesFromNodesEndpointPayload(payload) {
        if (Array.isArray(payload)) {
            return payload;
        }
        if (payload && Array.isArray(payload.nodes)) {
            return payload.nodes;
        }
        if (payload && Array.isArray(payload.comfyUINodes)) {
            return payload.comfyUINodes;
        }
        return [];
    }

    const api = {
        normalizeClassTypeKey: normalizeClassTypeKey,
        normalizeCompareNode: normalizeCompareNode,
        compareValuesEqual: compareValuesEqual,
        annotateCompareNodes: annotateCompareNodes,
        matchCompareNodePairs: matchCompareNodePairs,
        changedInputKeys: changedInputKeys,
        pairHasChanges: pairHasChanges,
        tokenizeCompareString: tokenizeCompareString,
        diffCompareTokens: diffCompareTokens,
        jobCompareSignature: jobCompareSignature,
        jobSourceDisplayName: jobSourceDisplayName,
        nodesFromNodesEndpointPayload: nodesFromNodesEndpointPayload
    };

    global.ScribeJobCompare = api;
    if (typeof module !== "undefined" && module.exports) {
        module.exports = api;
    }
})(typeof window !== "undefined" ? window : globalThis);
