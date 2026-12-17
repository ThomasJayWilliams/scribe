# Scribe user guide

Practical guide for running and using **Scribe** (v1.0.2). For architecture, packaging details, and development layout, see the root [README](../README.md). For what shipped in this cut, see the project release notes.

Scribe is a **local** asset library and run console: a Windows ASP.NET Core host serves a browser SPA, stores media in SeaweedFS, and proxies generation jobs to Comfy (Cloud or local). It is intended for local use, not remote server deployment.

---

## Install and run from source

### Requirements

- Windows x64 (shipping target)
- .NET SDK that can build **net10.0**
- A modern desktop browser (WebView2 is not required)
- Native tools next to the server: `ffmpeg` / `ffprobe`, `weed` (SeaweedFS). ExifTool is committed under `src/Scribe.Server/exiftool/`

Optional: Comfy Cloud API key; CivitAI API key (required for `civitai.red`; `civitai.com` can work anonymously).

### Steps

```bash
git clone https://github.com/ThomasJayWilliams/scribe.git
cd scribe

# Fetch ffmpeg, ffprobe + weed (Scribe Release v1.0.1) into the project (gitignored)
pwsh ./packaging/download-native-tools.ps1

# Debug run — console logs; does not open a browser by itself
dotnet run --project src/Scribe.Server/Scribe.Server.csproj --launch-profile http
```

Open **http://localhost:5062**.

Useful flags:

| Flag | Effect |
| --- | --- |
| *(none, Debug)* | Console host; browser not opened automatically |
| `--open-browser` / `--desktop` | Open the boot/loading tab (or app URL) |
| `--no-browser` | Never open a browser (even on WinExe) |

Default app URL: `http://localhost:5062`. Installed launches also use a loading page on `http://127.0.0.1:18765` before handing off to the app.

### MSI (optional)

On Windows, with WiX, Node.js 18+ (esbuild minify), and a Six Labors ImageSharp license for Release publish:

```powershell
.\packaging\build-msi.ps1
# or, if ffmpeg/weed are already present:
.\packaging\build-msi.ps1 -SkipToolDownload
```

Output: `artifacts\msi\Scribe.msi`. Installs under `%ProgramFiles%\Scribe` by default; Start Menu **Scribe** opens the loading screen, then the app. Packaging alone does **not** bump the version — bump `AppVersion` and the matching csproj Version properties together. The MSI publish tree gets bundled/minified wwwroot (`packaging/minify-wwwroot.mjs`); day-to-day Debug builds stay unminified.

---

## First launch checklist

1. Confirm Server Status is healthy (navbar / Settings → Server). The SPA polls `GET /api/ready`.
2. Open **Settings** (gear) and configure:
   - **Comfy API** — base URL + key (Cloud) or local proxy URL
   - **CivitAI** — API key if you import from Models
   - **Server → When this tab closes** — how the host behaves when you close the browser tab
3. Use the dashboard tabs: **Assets | Workflows | Jobs | Models**.
4. After pulling a schema-changing build, **recreate the local SQLite DB** (see [Schema recreate](#schema-recreate) below).

---

## Settings

All secrets live in the server `AppSettings` table — never in the browser / `localStorage`.

### Comfy API

| Control | What it does |
| --- | --- |
| **Base URL** | Default Cloud: `https://cloud.comfy.org`. For local ComfyUI, run `comfy-api-proxy` and set e.g. `http://127.0.0.1:8189`. Empty save resets to Cloud. |
| **API key** | Cloud bearer from `platform.comfy.org` (`comfyui-…`). Local proxy: optional unless you started the proxy with `--token`. Save / Clear / **Test connection**. |
| **Credits** | Cloud balance from Comfy billing. Refreshes with connection test and while Jobs is open. |

Runs go through Scribe’s proxy to Comfy v2 jobs; job IDs are stored locally.

### CivitAI

Paste a personal API key from your CivitAI account. Stored server-side only.

- Prefer **civitai.red** + Bearer when a key is set.
- **civitai.red without a key** is blocked.
- **civitai.com without a key** uses anonymous access.

Used when importing models from **Models → Add** (CivitAI URL).

### Server

| Control | What it does |
| --- | --- |
| **Status** | Live host/Seaweed readiness. **Refresh** re-checks; **Shutdown** stops Scribe and Seaweed immediately. |
| **When this tab closes** | Three-position switch (default **Keep running**): |

| Mode | Behavior |
| --- | --- |
| **Shutdown on close** | Closing the tab stops Scribe and Seaweed storage. |
| **Ask every time** | Closing the tab prompts whether to shut down or keep running. |
| **Keep running** | Closing the tab leaves Scribe running in the background. |

Reload / F5 with Keep running (or Ask → keep) leaves the host up. Explicit **Shutdown** always stops the server.

---

## Library overview

Dashboard mode changes only via the **Assets | Workflows | Jobs | Models** tabs or **Explore** — not from Rerun / View / Run / sidebar / modals. Each tab has its own accent theme; **Project Mode** (steel) overrides tab accents while active.

### Assets

- Gallery for images and video: tags, NSFW, search (Enter or arrow button — not every keystroke), batch edit/delete.
- **Add**: multi-file queue; **Ignore Duplicates** on by default (content-hash skips).
- Sidebar: metadata, Comfy nodes, links, **Export WF** / **Publish** when Prompt or Workflow is present.
  - Export WF prefers UI Workflow, else Prompt (raw Comfy JSON — never the Scribe `{Prompt,Workflow}` envelope).
- **Used models** on Links: scans nodes for `.safetensors` filenames and matches `ModelVersions.Filename`; Explore opens Models.
- **Save to Workflows** copies Prompt/Workflow only (no runtime link back to the asset).
- **Load to Comfy** uploads a library asset into Comfy Media Assets.

### Workflows

- First-class library: save, tag, search, batch-delete, run independently of assets.
- Scribe↔Scribe transfer uses a `{Prompt,Workflow}` envelope.
- **View**: editable Info (name/tags); Nodes are read-only. Run / Export / Delete from the sheet.
- Job **Compare** (workflow-sourced jobs): library Prompt vs submitted Prompt with highlighted diffs.

### Jobs

- Cloud Run wizard submits via the Comfy proxy; live progress, Cancel, navbar Cloud credits.
- **View** / **Rerun**; output-only Assets pane with **Save Output To Library**.
- Runner can bind library assets as Comfy `core/ASSET` inputs (LoadImage picker).
- List rows are text-only. Cloud Preview is removed — use Job View and Save Output To Library.

### Models

- Metadata-only library (no weight blobs on disk): gallery, version pills, HTML descriptions, NSFW, tags, per-version image + thumbnail in the Filer.
- **Add**: manual fields **or** a CivitAI model/version URL (`civitai.com` / `civitai.red`). A CivitAI URL submit ignores manual fields and imports the whole model + all versions.
- CivitAI-imported models: edit **IsNSFW + Tags** only; versions locked. Sidebar CivitAI link opens the selected version page.
- Search covers names, description, triggers, filenames, CivitAI ids, ModelType, URLs, payload JSON, and tags.

### Projects

Opened from the navbar **Projects** sheet.

- Groups Source / Output assets, workflows, jobs, and pipelines.
- **Project Mode** scopes the library to one project.
- Unfinished Project Mode **auto-links** creates (Add asset/workflow, Save to Workflows, jobs, outputs) as junction links only.
- In Project Mode, Batch/item Delete **unlinks** from the project (does not destroy entities); entity Edit is **tags-only** for assets/workflows.
- Project Mode persists across F5 (`sessionStorage`) and clears on full app restart / Exit.
- Finish / Unfreeze and optional delete-with-members; jobs are never deleted with the project.

### Pipelines

Opened from the navbar **Pipelines** sheet.

- Ordered stages with handoff pins between giver/receiver nodes; optional project membership.
- **Run** walks each stage through the Cloud Run wizard.
- **Pause after each stage** is a **per-run** option (not a Pipeline table field).
- Continue / cancel follow stage job ids — there is no separate PipelineRuns table.

---

## Schema recreate

Scribe applies schema with `CREATE TABLE IF NOT EXISTS` on startup. **There are no EF migrations or ALTER shims.**

When you pull a build that changes tables (Workflows, Projects, Pipelines, Models `Filename` UNIQUE, etc.):

1. Stop Scribe.
2. Delete **`%LocalAppData%\Scribe\Scribe.Server.db`** (older builds used the content root / install folder — delete that copy too if present).
3. Optionally clear **`%LocalAppData%\Scribe\seaweed\data`** if you want a clean media slate.
4. Start Scribe again — tables are recreated empty.

Skipping this after a schema roll leaves you on an old layout and features may fail.

---

## Tags and search (quick reference)

- Tags: Browse + Batch Edit; Browse-only picking in sidebar / Add / Runner.
- Tag names: trimmed length **3–30**; rename conflicts → HTTP 409.
- Top-bar search runs on Enter or the arrow button only.
- Prefer the word **asset** (not “file”) for library items.

---

## Tests (developers)

```bash
# Default path (unit / integration)
dotnet test tests/Scribe.Server.Tests/Scribe.Server.Tests.csproj

# Playwright under tests/e2e — opt-in only; not part of build, MSI, or startup
```

---

## See also

- [README](../README.md) — features, architecture, configuration JSON, MSI packaging, license
- [LICENSE](../LICENSE) — MIT
- [Third-party notices](../packaging/licenses/THIRD-PARTY-NOTICES.md) — FFmpeg, ExifTool, SeaweedFS, .NET runtime
