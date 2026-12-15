# Static analysis

Free analysis stack for the public [scribe](https://github.com/ThomasJayWilliams/scribe) repo.

## Roslynators / .NET analyzers

- `Directory.Build.props` enables **Microsoft.CodeAnalysis.NetAnalyzers** + **Roslynator.Analyzers** for all `.csproj` projects, with `TreatWarningsAsErrors=true`.
- `.editorconfig` downgrades or silences noisy style rules; prefer fixing real findings over new suppressions.
- **Six Labors ImageSharp license:** CI and Release set `SixLaborsLicenseKey` from GitHub secret **`SIXLABORS_LICENSE_KEY`** (`Directory.Build.props` also maps that env name). ImageSharp’s `SixLabors_ValidateLicense` runs normally (not no-op’d). Debug without a key warns and continues; Release / MSI require the secret. Locally: set the env var or place `sixlabors.lic` at the repo root ([pricing](https://sixlabors.com/pricing/)). Do not pass the raw key via `-p:SixLaborsLicenseKey=…` unless every `;` is escaped as `%253B` (otherwise MSBuild splits fields and validation fails with missing `Kind`).

```bash
dotnet build Scribe.slnx -c Debug
```

## NuGet lock files

`RestorePackagesWithLockFile` is enabled in `Directory.Build.props`. Each project commits a `packages.lock.json` (SonarCloud uses these for full .NET dependency scanning). CI restores with `--locked-mode`.

After changing `PackageReference`s:

```bash
dotnet restore Scribe.slnx --force-evaluate
```

Commit the updated lock files with the package change.

## SonarQube Cloud (OSS)

Job **SonarCloud scan** in the single workflow `.github/workflows/ci.yml` (Linux, SonarScanner for .NET).

### Tokens (never paste into chat)

| GitHub secret | Used by CI? | Purpose |
| --- | --- | --- |
| **`SONAR_SECRET_TOKEN`** | Yes | Scanner auth for the SonarCloud job in `ci.yml` |
| **`CODECOV_TOKEN`** | Yes | Coverlet upload from the Build and test job (`codecov/codecov-action@v5`) |
| **`SIXLABORS_LICENSE_KEY`** | Yes | ImageSharp build-time license for CI + Release/MSI (`SixLaborsLicenseKey`) |
| `SONAR_CLIENT_TOKEN` | No | UI / local client only — unused by Actions |

Path: GitHub repo → **Settings → Secrets and variables → Actions**  
If `SONAR_SECRET_TOKEN` is empty, the job still starts but scan steps are skipped (`env.SONAR_SECRET_TOKEN` gate — Actions does not allow `if: secrets.*` on jobs).

### Organization + project key (safe to share)

Scanner args `/o` and `/k` default to the values in `sonar-project.properties` (overridable by Actions variables `SONAR_ORGANIZATION` / `SONAR_PROJECT_KEY`):

| Setting | Current repo value | Where to confirm in SonarCloud |
| --- | --- | --- |
| `sonar.organization` (`/o`) | `thomasjaywilliams` | Org → **Administration** / URL `sonarcloud.io/organizations/<key>` |
| `sonar.projectKey` (`/k`) | `ThomasJayWilliams_scribe` | Project → **Information** (also README badge `id=`) |

If Jerry’s SonarCloud org key or project key **differs**, reply with those two strings only (not the API token) so `sonar-project.properties` (and the README badge `id=`) can be aligned. Optional: set GitHub Actions **variables** `SONAR_ORGANIZATION` and `SONAR_PROJECT_KEY` instead of editing the file.

**Jerry checklist:**

1. Import this public GitHub repo into SonarCloud (free OSS).
2. Ensure GitHub secret **`SONAR_SECRET_TOKEN`** is set (scanner). `SONAR_CLIENT_TOKEN` is optional for UI and unused in CI.
3. Confirm org/project keys match the table above, or share the real keys for a repo update.
4. **Disable Automatic Analysis** for the project (SonarCloud → project → **Administration → Analysis Method** / **Automatic Analysis** → Off). CI scanner and Automatic Analysis cannot both run — otherwise `end` fails with: `You are running CI analysis while Automatic Analysis is enabled`.
5. README Sonar badge uses the live quality-gate image:
   `https://sonarcloud.io/api/project_badges/measure?project=<projectKey>&metric=alert_status`
6. **Free plan cannot edit the Quality Gate.** The Sonar job does **not** feed Coverlet into the scanner and sets `/d:sonar.coverage.exclusions=**/*` so Coverage on New Code is skipped. Coverage reporting is Codecov (Build and test job).

## Codecov

Build and test collects OpenCover via Coverlet and uploads with `CODECOV_TOKEN`. README coverage badge: `https://codecov.io/gh/ThomasJayWilliams/scribe/graph/badge.svg`.

## GitHub CodeQL

Job **CodeQL** in `.github/workflows/ci.yml` — C# (manual `dotnet build`) and JavaScript, same triggers as the rest of CI (push/`main`, PR→`main`). Results appear under the repo **Security** tab (enable Code scanning if prompted).

## ESLint (light)

Root `package.json` + `eslint.config.mjs` lint `src/Scribe.Server/wwwroot/js/**/*.js` with a tiny rule set (`no-debugger` / `no-eval` / `no-with` / `no-new-func`). Not a full style rewrite of `site.js`.

```bash
npm install
npm run lint:js
```

CI job: **ESLint (wwwroot)** in `.github/workflows/ci.yml`.

## Workflows on disk

| File | Role |
| --- | --- |
| `.github/workflows/ci.yml` | Day-to-day: build/test, ESLint, SonarCloud, CodeQL |
| `.github/workflows/release.yml` | Separate ship path: version tags `v*.*.*` + `workflow_dispatch` |
