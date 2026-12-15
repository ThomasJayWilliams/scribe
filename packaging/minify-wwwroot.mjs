#!/usr/bin/env node
/**
 * Bundle + minify Scribe wwwroot JS/CSS for MSI publish output.
 * Debug/dev keeps the readable source tree; this only rewrites a publish wwwroot.
 *
 * Usage: node minify-wwwroot.mjs <path-to-wwwroot>
 *
 * Writes:
 *   js/scribe-controls.min.js  — controls + job-compare (before session claim)
 *   js/scribe.min.js           — site.js SPA
 *   css/scribe.min.css         — site.css
 * Minifies js/controls/session-lifetime.js in place (boot page loads that path).
 * Removes the unbundled SPA sources from the publish tree.
 */
import * as esbuild from "esbuild";
import fs from "node:fs";
import path from "node:path";

const wwwroot = process.argv[2];
if (!wwwroot) {
    console.error("Usage: node minify-wwwroot.mjs <path-to-wwwroot>");
    process.exit(1);
}

const root = path.resolve(wwwroot);
if (!fs.existsSync(root)) {
    console.error(`wwwroot not found: ${root}`);
    process.exit(1);
}

/** Same order as Pages/Shared/_Layout.cshtml (before the session-claim inline). */
const CONTROLS_JS = [
    "js/controls/icons.js",
    "js/controls/dismiss-x.js",
    "js/controls/cta.js",
    "js/controls/switch.js",
    "js/controls/segmented.js",
    "js/controls/select.js",
    "js/controls/text-field.js",
    "js/controls/list-item.js",
    "js/controls/modal.js",
    "js/controls/node-edit.js",
    "js/controls/toast.js",
    "js/controls/progress.js",
    "js/controls/tag-browse.js",
    "js/controls/session-lifetime.js",
    "js/job-compare.js"
];

const SITE_JS = "js/site.js";
const SITE_CSS = "css/site.css";
const SESSION_JS = "js/controls/session-lifetime.js";
const OUT_CONTROLS = "js/scribe-controls.min.js";
const OUT_SITE = "js/scribe.min.js";
const OUT_CSS = "css/scribe.min.css";

/**
 * Resolve a path under wwwroot; reject .. / absolute escape (Sonar path-traversal).
 * Uses path.relative so canonical checks stay under root before any IO.
 */
function resolveUnderRoot(rel) {
    if (typeof rel !== "string" || rel.length === 0) {
        throw new Error("Relative path is required");
    }
    const full = path.resolve(root, rel);
    const relative = path.relative(root, full);
    if (
        relative === ".." ||
        relative.startsWith(".." + path.sep) ||
        path.isAbsolute(relative)
    ) {
        throw new Error(`Path escapes wwwroot: ${rel}`);
    }
    return full;
}

/** Re-assert a previously resolved path still sits under wwwroot before IO. */
function assertUnderRoot(full) {
    const relative = path.relative(root, full);
    if (
        relative === ".." ||
        relative.startsWith(".." + path.sep) ||
        path.isAbsolute(relative)
    ) {
        throw new Error(`Path escapes wwwroot: ${full}`);
    }
    return full;
}

function existsRel(rel) {
    return fs.existsSync(resolveUnderRoot(rel));
}

function readRel(rel) {
    const full = assertUnderRoot(resolveUnderRoot(rel));
    if (!fs.existsSync(full)) {
        throw new Error(`Missing ${full}`);
    }
    return fs.readFileSync(full, "utf8");
}

if (!existsRel(SITE_JS) || !existsRel(SITE_CSS)) {
    if (existsRel(OUT_CONTROLS) && existsRel(OUT_SITE) && existsRel(OUT_CSS)) {
        console.log(`Publish wwwroot already minified (skip): ${root}`);
        process.exit(0);
    }
    console.error(`Expected readable sources under ${root} (missing ${SITE_JS} / ${SITE_CSS}).`);
    process.exit(1);
}

async function minifyJs(code, label) {
    const result = await esbuild.transform(code, {
        loader: "js",
        minify: true,
        legalComments: "none",
        target: ["es2019"]
    });
    if (result.warnings?.length) {
        for (const warning of result.warnings) {
            console.warn(`[esbuild ${label}]`, warning.text);
        }
    }
    return result.code;
}

async function minifyCss(code, label) {
    const result = await esbuild.transform(code, {
        loader: "css",
        minify: true,
        legalComments: "none",
        target: ["es2019"]
    });
    if (result.warnings?.length) {
        for (const warning of result.warnings) {
            console.warn(`[esbuild ${label}]`, warning.text);
        }
    }
    return result.code;
}

function writeRel(rel, contents) {
    const full = assertUnderRoot(resolveUnderRoot(rel));
    const dir = assertUnderRoot(path.dirname(full));
    fs.mkdirSync(dir, { recursive: true });
    fs.writeFileSync(full, contents);
    const kb = (Buffer.byteLength(contents) / 1024).toFixed(1);
    console.log(`  wrote ${rel} (${kb} KiB)`);
}

function removeRel(rel) {
    const full = assertUnderRoot(resolveUnderRoot(rel));
    if (fs.existsSync(full)) {
        fs.unlinkSync(full);
    }
}

const controlsJoined = CONTROLS_JS.map((rel) => readRel(rel)).join("\n;\n");
const siteSource = readRel(SITE_JS);
const cssSource = readRel(SITE_CSS);
const sessionSource = readRel(SESSION_JS);

console.log(`Minifying wwwroot: ${root}`);

const controlsMin = await minifyJs(controlsJoined, "controls");
const siteMin = await minifyJs(siteSource, "site");
const cssMin = await minifyCss(cssSource, "css");
const sessionMin = await minifyJs(sessionSource, "session-lifetime");

writeRel(OUT_CONTROLS, controlsMin);
writeRel(OUT_SITE, siteMin);
writeRel(OUT_CSS, cssMin);
writeRel(SESSION_JS, sessionMin);

for (const rel of CONTROLS_JS) {
    if (rel === SESSION_JS) {
        continue;
    }
    removeRel(rel);
}
removeRel(SITE_JS);
removeRel(SITE_CSS);

// Drop empty controls dir leftovers if any non-session files remain none.
console.log("MSI wwwroot bundle ready (readable sources removed from publish tree).");
