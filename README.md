# Scribe

<p align="center">
  <img src="src/Scribe.Server/wwwroot/images/scribe-logo.png" alt="Scribe" width="160" height="160" />
</p>

**Scribe** is a local asset library and run console for generative image/video workflows. It hosts a browser SPA from an ASP.NET Core Windows server, stores media in SeaweedFS, and talks to generation backends through a server-side API proxy.

Comfy (Cloud or local `comfy-api-proxy`) is the first backend. The product is **Scribe**, not “ComfyUI Scribe” — additional backends are expected later.

Current release: **v1.0.0** (`AppVersion` / `Scribe.Server.csproj`).

---

## Features

### Assets

- Gallery for images and video with tags, NSFW flags, search (Enter / arrow), and batch edit/delete.
- Upload queue with **Ignore Duplicates** on by default (content-hash skips + sticky Details toast).
- Sidebar: metadata, nodes, links, Export WF / Publish when Prompt or Workflow is present.
- **Export WF** downloads UI Workflow when available, else Prompt (raw Comfy JSON — never the Scribe `{Prompt,Workflow}` envelope).
- **Used models** on Asset Links: scans nodes for `.safetensors` filenames and matches `ModelVersions.Filename`.
- API returns Seaweed Filer storage keys; the browser reads the Filer directly (Publish / Export WF are intentional download exceptions).

### Workflows

- First-class **Workflows** library: save, tag, search, batch-delete, and run independently of assets.
- **Save to Workflows** from an asset copies Prompt/Workflow JSON only (fire-and-forget; no runtime link to the source asset).
- Scribe↔Scribe transfer uses a `{Prompt,Workflow}` envelope.
- Workflow View: editable Info (name/tags); Nodes are read-only. Run / Export / Delete from the sheet.
- Job **Compare** for workflow-sourced jobs: library Prompt vs submitted Prompt with highlighted diffs.

### Jobs

- Runs go through Scribe’s Comfy API proxy (v2 jobs); job IDs are stored locally.
- Live progress, Cancel, navbar Cloud credits, Rerun / View.
- Output-only Assets pane with **Save Output To Library**.
- Runner can bind library assets as Comfy `core/ASSET` inputs (LoadImage picker with library select).
- Jobs list rows are text-only (no source thumbnails). Cloud Preview is removed end-to-end.

### Models & CivitAI

- **Models** library is metadata-only (no weight blobs on disk).
- Gallery with version pills, HTML descriptions, NSFW, tags, and per-version image + thumbnail in the Filer.
- Import from `civitai.com` / `civitai.red` model or version URLs — whole model + all versions.
- CivitAI-imported models: edit **IsNSFW + Tags** only; versions locked.
- `ModelVersions.Filename` is **UNIQUE** (NOCASE) for Used-models matching.
- Models search covers names, description, triggers, filenames, CivitAI ids, ModelType, URLs, payload JSON, and tags.

### Projects

- Projects group Source / Output assets, workflows, jobs, and pipelines.
- **Project Mode** scopes the UI to one project (steel theme overrides tab accents).
- Unfinished Project Mode **auto-links** creates (Add asset/workflow, Save to Workflows, jobs, outputs) as junction links only.
- In Project Mode, Batch/item Delete **unlinks** from the project (does not destroy entities); entity Edit is tags-only for assets/workflows.
- Project Mode persists across F5 via `sessionStorage` and clears on full app restart / Exit.

### Pipelines

- Ordered stages with handoff pins between giver/receiver nodes and optional project membership.
- **Run** walks each stage through the Cloud Run wizard.
- **Pause after each stage** is a per-run option (not a Pipeline table column).
- Continue / cancel follow stage job ids — there is no separate `PipelineRuns` table (`ComfyCloudJobs.PipelineId` + `PipelineStageOrder`).

### Settings & chrome

- Settings → Server / Comfy / CivitAI: API keys and optional Comfy base URL are stored **server-side only** (never in the SPA).
- **When this tab closes:** Shutdown on close | Ask every time | Keep running (default). Explicit Shutdown remains. SPA polls `GET /api/ready` for Server Status.
- Tab order: **Assets | Workflows | Jobs | Models**, each with its own accent theme (Project Mode theme wins while active).
- Dashboard mode changes only via manual tab switch or Explore — not from Rerun / View / Run / sidebar / modals.
- Shared **ScribeControls** for buttons, navbars, switches, modals, toasts, tag browse, and related chrome.

---

## Architecture

| Layer | Role |
| --- | --- |
| **ASP.NET Core host** (`src/Scribe.Server`) | WinExe (Release) / Exe (Debug). Serves Razor + static SPA, REST APIs, and background workers. |
| **SPA** (`wwwroot/`) | Browser client. Talks to `/api/*` and reads Seaweed Filer URLs directly for media. |
| **SQLite** | `Scribe.Server.db` next to the content root. Schema is created on startup (`CREATE TABLE IF NOT EXISTS`). **No migrations.** |
| **SeaweedFS** | Local `weed.exe` (master / volume / filer). Asset, thumbnail, and model image blobs. |
| **ffmpeg / ffprobe** | Media inspect and thumbnails. |
| **ExifTool** | Read/write Comfy Prompt / Workflow tags and related metadata. |
| **Boot UI** | On installed launches, a loopback loading page on port **18765** opens first, then hands off to the app on **5062**. |

Shipping model is **browser + local server** (client-server). There is no WebView2 desktop shell.

```
Browser ──► Scribe.Server (:5062) ──► SQLite
                 │                ──► SeaweedFS Filer (:8888)
                 │                ──► Comfy API (Cloud or local proxy)
                 └──────────────────► CivitAI (optional)
```

---

## Requirements

- **Shipping target:** Windows x64 (MSI / Start Menu WinExe).
- **.NET SDK:** able to build **`net10.0`** (see `Scribe.Server.csproj`).
- **Browser:** any modern desktop browser. WebView2 is **not** required.
- **Native tools** (bundled by MSI / `packaging/download-native-tools.ps1`):
  - `ffmpeg.exe` / `ffprobe.exe`
  - `weed.exe` (SeaweedFS)
  - ExifTool (committed under `src/Scribe.Server/exiftool/`)
- **Optional:** Comfy Cloud API key; CivitAI API key (required for `civitai.red`; `.com` can use anonymous access).
- **Release publish:** Six Labors ImageSharp license (`SixLaborsLicenseKey` env var or `sixlabors.lic` at repo root). Debug builds do not need it.

---

## Getting started (from source)

```bash
# Clone
git clone https://github.com/ThomasJayWilliams/comfyui-scribe.git
cd comfyui-scribe

# On Windows, fetch ffmpeg + SeaweedFS into the project (gitignored)
pwsh ./packaging/download-native-tools.ps1

# Run (Debug — console logs, no auto browser)
dotnet run --project src/Scribe.Server/Scribe.Server.csproj --launch-profile http
```

Then open **http://localhost:5062**.

Useful flags:

| Flag | Effect |
| --- | --- |
| *(none, Debug)* | Console host; does not open a browser. |
| `--open-browser` / `--desktop` | Open the boot/loading tab (or app URL). |
| `--no-browser` | Never open a browser (even on WinExe). |

Solution file: `Scribe.slnx` (projects under `src/` and `tests/`).

Default URLs (`appsettings.json` / launchSettings):

- App: `http://localhost:5062`
- Optional HTTPS profile: `https://localhost:7273`
- Boot / loading (installed path): `http://127.0.0.1:18765`

---

## Configuration

### App settings file

`src/Scribe.Server/appsettings.json` (and Development override):

```json
{
  "Urls": "http://localhost:5062",
  "Exiftool": {
    "ExecutableRelativePath": "exiftool\\exiftool.exe"
  },
  "Seaweed": {
    "Host": "localhost",
    "MasterPort": 9333,
    "VolumePort": 8080,
    "FilerPort": 8888,
    "WeedWorkingDirName": "seaweed",
    "WeedExecutableName": "weed.exe",
    "DataDirName": "data",
    "AssetsDirName": "assets",
    "MaxVolumes": 8
  },
  "ComfyCloud": {
    "BaseUrl": "https://cloud.comfy.org"
  }
}
```

Seaweed data and the SQLite DB live under the content root (project directory for `dotnet run`; install folder for MSI).

### Settings UI (server-side secrets)

Configure these in the app under **Settings** (values go into the `AppSettings` table — never `localStorage`):

| Setting | Notes |
| --- | --- |
| **Comfy API key** | Cloud bearer token. Stored server-side; SPA only sees masked status. |
| **Comfy base URL** | Default Cloud (`https://cloud.comfy.org`). For local, point at `comfy-api-proxy` (e.g. `http://127.0.0.1:8189`). Empty resets to Cloud. Local proxy may omit the key. |
| **CivitAI API key** | Prefer `civitai.red` + Bearer when set. `.red` without a key is blocked; `.com` without a key uses anonymous `civitai.com`. |
| **When this tab closes** | `shutdown` \| `ask` \| `keep` (default **keep**). |

Upload body limit: **1 GiB** (`GeneralConstants.MaxUploadBytes`).

Installed / Production hosts also write logs under `%LocalAppData%\Scribe\logs\scribe.log`.

---

## Packaging / MSI

Windows packaging lives under `packaging/`:

```powershell
# Full publish + WiX MSI (self-contained win-x64)
.\packaging\build-msi.ps1

# Skip re-downloading ffmpeg/weed if already present
.\packaging\build-msi.ps1 -SkipToolDownload
```

What it does:

1. Optionally downloads ffmpeg + SeaweedFS via `download-native-tools.ps1`.
2. `dotnet publish` of `src/Scribe.Server` as **self-contained win-x64** (Release → WinExe).
3. Builds `artifacts\msi\Scribe.msi` with WiX v5 (`packaging/msi/`).

Install behavior:

- Default folder: `%ProgramFiles%\Scribe` (chooser via WixUI_InstallDir).
- Start Menu shortcut **Scribe** with working directory = install folder.
- Bundles app + ffmpeg / ffprobe / weed / exiftool.
- Launch opens the browser loading screen (`:18765`), then the app (`:5062`). Single-instance mutex: a second Start Menu click focuses the existing host.
- SQLite + Seaweed volume data are created under the install directory (Users ACL granted for write).
- Product version comes from `Scribe.Server.csproj` `<Version>` unless `-ProductVersion` is passed. **Packaging alone does not bump the version** — bump `AppVersion` and the matching csproj Version properties together.
- Third-party notices: `packaging/licenses/THIRD-PARTY-NOTICES.md` (copied next to the published app).

---

## Development notes

### Solution layout

```
Scribe.slnx
src/Scribe.Server/          # Host + SPA + native tool folders
packaging/                  # MSI, tool download, third-party notices
tests/
  Scribe.Server.Tests/      # xUnit (dotnet test)
  e2e/                      # Playwright UI suite (opt-in)
  js/                       # Node unit checks (e.g. job-compare)
```

### Database / schema

- DB file: **`Scribe.Server.db`** beside the content root.
- Schema is applied with `CREATE TABLE IF NOT EXISTS` on startup. **There are no EF migrations or ALTER shims.**
- When schema rolls (Workflows, Projects, Pipelines, Models `Filename` UNIQUE, etc.), **delete the local DB** (and typically Seaweed data if you need a clean slate) before running again.

### Tests

```bash
# Unit / integration (default CI path)
dotnet test tests/Scribe.Server.Tests/Scribe.Server.Tests.csproj

# Playwright — opt-in only; never hooked into build, MSI, or startup
cd tests/e2e
npm install
npm run install:browsers
npm test                  # or: SCRIBE_REUSE_SERVER=1 npm test against a running host
```

### UI conventions (short)

- Toast-first feedback (~4s auto-dismiss; sticky duplicate/failure toasts with View details).
- CTAs: green Save/Add/Run, red Delete/Cancel/Discard, gold for everything else.
- Tags: Browse + Batch Edit; tag names trimmed length **3–30**; rename conflicts → HTTP 409.
- Prefer “asset” (not “file”) in user-facing copy.

### Branch note

Primary development historically lived on `optimal-gb` (Workflows / Projects / Pipelines / Models). That work is merged to **`main`**. Prefer `main` for current checkout unless working on a feature branch.

---

## Breaking / upgrade notes

Pulling a schema-changing build requires a **local DB recreate** (delete `Scribe.Server.db`). Notable breaks in the 1.0 line:

- Workflows (+ tags/FTS; no `SourceAssetId` runtime link).
- Projects (+ junction tables) and Pipelines (+ stage handoffs / job pipeline columns).
- Models: `ModelVersions.Filename` **UNIQUE** + index.
- **Cloud Preview removed** — use Job View and Save Output To Library; library lightbox remains.
- Product/assembly rename to **Scribe** (paths, MSI name, namespaces).

---

## License

There is no root project `LICENSE` in this repository yet. The Windows installer ships `License.rtf` and redistributes third-party components under their own terms — see [`packaging/licenses/THIRD-PARTY-NOTICES.md`](packaging/licenses/THIRD-PARTY-NOTICES.md) (FFmpeg, ExifTool, SeaweedFS, .NET runtime).
