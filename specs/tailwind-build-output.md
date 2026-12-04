# Tailwind build output

## Why this document exists

Reconciled intent for the Task `plan/tailwind-build-output`, from the engineer's invocation of
2026-12-04 and the repository at `c88c286`. It settles how the demo host's stylesheet stops being
a committed npm build and becomes a build output. Once the plan binds this spec it is immutable;
changed intent supersedes it.

## Outcome

`dotnet build` generates `src/GGNet.Demo/wwwroot/css/app.css` with Tailwind's standalone binary,
pinned to one version and verified by SHA-256. No npm package takes part in building CSS. The
built stylesheet is ignored by Git, and is served and published as a static web asset.

## Scope

- The mechanism is copied from BoxerUI (`~/source/BoxerUI` at `42ad6f8`), not re-derived:
  `build/Tailwind.targets` (restore, SHA-256 verification, incremental build, static-web-asset
  registration, `TailwindWatch`), a root `Directory.Build.targets` that imports it for a project
  declaring `TailwindInput`, and `TailwindVersion` in `Directory.Build.props`. The copy changes
  only what the pin requires: `TailwindPinnedVersion` and the seven hashes.
- R-1 (engineer, 2026-12-04, GATE-01: "latest"). The pinned version is **4.3.5**, the latest
  release on 2026-12-04 (npm `latest` tag and the GitHub latest release) and the version the
  tracked `app.css` was built with. The seven hashes come from that release's `sha256sums.txt`.
- `src/GGNet.Demo/GGNet.Demo.csproj` opts in with `TailwindInput` `tailwind.css` and
  `TailwindOutput` `wwwroot/css/app.css`. It declares no `TailwindSource`: the entry reaches
  nothing outside the project.
- `src/GGNet.Demo/package.json` and `package-lock.json` are deleted; they hold nothing but
  Tailwind.
- `.gitignore` names the built stylesheet. Removing it from the index (`git rm --cached`) is the
  engineer's action.
- Guard tests adapted from BoxerUI's `TailwindPinTests` in `tests/GGNet.Headless.Tests`, beside
  the repository's other policy tests: no npm manifest under `src/` names Tailwind; the version
  is declared once and equals the pin, with the seven published binaries each carrying a SHA-256;
  every declared `TailwindOutput` is ignored. BoxerUI's assertion on its library manifest's
  version table is not carried: GGNet has no such table.
- Docs and CI: the demo README, `AGENTS.md`, the troubleshooting guide (the `TailwindRestore`
  failure under a sandbox), and `.github/workflows/ci.yml` (a cache step for `~/.tailwindcss` in
  each job that builds, and a check that the stylesheet was generated).

## Out of scope

- Any edit under `~/source/BoxerUI` or `~/source/tsu`.
- The library's theme CSS (`src/GGNet/Themes/*.css`, `plot.razor.css`) and the demo's hand-written
  `inter.css` and `interaction.css`.
- A Tailwind version other than the pin; restyling the demo.
- Staging, committing, or removing files from the index.
- `.claude/settings.json` and `.codex/` sandbox configuration: reported, not edited.
- The untracked `src/GGNet.Demo/node_modules` directory on the engineer's machine: reported, not
  deleted.

## Constraints

- GGNet gains no dependency on BoxerUI: nothing imports from BoxerUI by path.
- The target `TailwindRegisterOutput` stays as BoxerUI has it, adding the output to `Content`
  before `ResolveProjectStaticWebAssets`; a file generated during the build is a static web asset
  only because of it.
- The build emits no warning: CI builds with `-warnaserror`.
- Verification never alters the shared cache `~/.tailwindcss`; tampering and cold-cache checks run
  against a scratch `TailwindCacheDirectory`.
- Baselines stay outside the repository.

## Acceptance criteria

The baseline is `app.css` built by the npm CLI 4.3.5 from the tree at `c88c286`, sha256
`d0974638f3043ad99fcdd83c683f0bf26c85189afd24663f55cb7d2221e52464`, 12973 bytes, which is also
the tracked file at `c88c286`.

| Criterion | Falsifiable condition |
|---|---|
| ACCEPTANCE-01 | With `app.css` deleted and the demo project cleaned, `dotnet build` generates `src/GGNet.Demo/wwwroot/css/app.css` byte-identical to the baseline. |
| ACCEPTANCE-02 | A second build of the unchanged tree does not run Tailwind; a change to `tailwind.css` makes the next build run it. |
| ACCEPTANCE-03 | The running demo serves the built stylesheet with HTTP 200 and the built bytes, and `dotnet publish` of the demo includes `wwwroot/css/app.css` with no `NETSDK1152`. |
| ACCEPTANCE-04 | A cached binary altered by one byte fails the build with a hash mismatch before Tailwind runs; a cold cache downloads the binary and the build succeeds; a `TailwindVersion` that differs from `TailwindPinnedVersion` fails the build. |
| ACCEPTANCE-05 | `src/GGNet.Demo` has no `package.json` or `package-lock.json`; the three guard tests exist, were each observed failing for their intended condition before the change that satisfies them, and pass. |
| ACCEPTANCE-06 | `git check-ignore --no-index src/GGNet.Demo/wwwroot/css/app.css` reports the path as ignored. |
| ACCEPTANCE-07 | No doc, editor task or CI file outside `plan/` and `specs/` mentions the npm build of CSS; the demo README describes the build output and `TailwindWatch`; every CI job that builds the solution caches `~/.tailwindcss`. |
| ACCEPTANCE-08 | On the finished tree, `dotnet build GGNet.slnx -warnaserror`, `dotnet test GGNet.slnx`, `dotnet format whitespace GGNet.slnx --verify-no-changes` and `dotnet format style GGNet.slnx --verify-no-changes` pass, and no `.verified.` file changed. |
