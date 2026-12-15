# Static analysis

Free analysis stack for the public [scribe](https://github.com/ThomasJayWilliams/scribe) repo.

## Roslynators / .NET analyzers

- `Directory.Build.props` enables **Microsoft.CodeAnalysis.NetAnalyzers** + **Roslynator.Analyzers** for all `.csproj` projects, with `TreatWarningsAsErrors=true`.
- `.editorconfig` downgrades or silences noisy style rules; prefer fixing real findings over new suppressions.
- **Six Labors ImageSharp license check** is skipped in `Directory.Build.targets` (`SixLabors_ValidateLicense` no-op). Without a key, ImageSharp emits a Debug warning / Release failure that would break CI under warnings-as-errors. Get a key from [sixlabors.com/pricing](https://sixlabors.com/pricing/) if Release publish needs the check re-enabled.

```bash
dotnet build Scribe.slnx -c Debug
```

## SonarQube Cloud (OSS)

Workflow: `.github/workflows/sonarcloud.yml` (Linux, SonarScanner for .NET). Skips when `SONAR_TOKEN` is unset.

**Jerry must:**

1. Sign up at [SonarQube Cloud](https://sonarcloud.io) (free for public repos) and import this GitHub org/repo.
2. Create a GitHub Actions repository secret **`SONAR_TOKEN`** (SonarCloud → My Account → Security → Generate Tokens).
3. Set org/project keys to match SonarCloud project Information:
   - Edit `sonar-project.properties` (`sonar.organization`, `sonar.projectKey`), **or**
   - Set Actions variables **`SONAR_ORGANIZATION`** and **`SONAR_PROJECT_KEY`** (override the properties defaults).
4. Confirm the README SonarCloud badge `id=` matches `sonar.projectKey`.

## GitHub CodeQL

Workflow: `.github/workflows/codeql.yml` — C# (manual `dotnet build`) and JavaScript on push/PR to `main`, plus a weekly schedule. Results appear under the repo **Security** tab (enable Code scanning if prompted).

## ESLint (light)

Root `package.json` + `eslint.config.mjs` lint `src/Scribe.Server/wwwroot/js/**/*.js` with a tiny rule set (`no-debugger` / `no-eval` / `no-with` / `no-new-func`). Not a full style rewrite of `site.js`.

```bash
npm install
npm run lint:js
```

CI job: `lint-js` in `.github/workflows/ci.yml`.
