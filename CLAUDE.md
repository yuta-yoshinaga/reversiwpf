# ReversiWpf

## Overview

ReversiWpf is a two-player (black and white) Reversi WPF application targeting .NET 10. The default board is 8x8. The UI runs on Windows only.

## Required tools

- Docker or a host .NET SDK 10. `scripts/dotnet.sh` selects the host SDK when available and otherwise uses Docker.
- Bash, Python 3, jq, and git.
- Running the app requires Windows. Building the app requires the .NET 10 SDK; building the installer requires Inno Setup 6.

## Commands

```sh
bash scripts/lint.sh
bash scripts/test.sh
bash scripts/test.sh --filter FullyQualifiedName~SomeTestName
bash .claude/skills/coverage-gate/scripts/coverage-gate.sh
bash scripts/hooks-test.sh
bash scripts/shared-hooks.sh check # requires network access
bash .claude/receipt-check.sh
```

Run `bash scripts/lint.sh` once after cloning. The first run downloads the NuGet packages and can take several minutes, longer than the 180 seconds that `csharp-build-guard.sh` gets before a commit.

## Architecture

- `ReversiWpf/Model/` contains UI-independent game logic. `MyReversi` manages the board and rules, `ReversiPlay` manages turns and CPU play, and `ReversiSetting`, `ReversiConst`, `HslColor`, and related classes hold settings and game data.
- `MainWindow` and `SettingWindow` provide the WPF UI. `ReversiPlay` reports UI updates through its callback delegates. A turn holds a lock while it calls them, and `reset()` waits for that lock, so never call `reset()`, `restore()`, or `applyNextSetting()` on the UI thread. `ReversiSave` and `ReversiRecord` are the unfinished game and the results against the CPU; `MainWindow` keeps them as `Save.xml` and `Record.xml` next to the settings. `ReversiSearch` chooses the moves of the two strongest CPUs by reading ahead with alpha-beta search; `ReversiCursor` and `ReversiTheme` are the keyboard cursor and the window colors.
- `ReversiUpdater` in `Model` contains update decisions; `MainWindow` supplies networking and file access, and the user preference and last check time live in `Update.xml`. After publishing, keep the installer filename, tag shape, and `/UPDATE=1` contract stable so older versions can update.
- The distributable app uses the SDK-style `ReversiWpf/ReversiWpf.csproj` targeting `net10.0-windows` and is published as one self-contained executable.
- `ReversiWpf.sln` contains the SDK-style WPF app. The xUnit test project is `ReversiWpf.Tests/` and is intentionally separate from the solution.
- `tools/UpdateTest/` is a Windows-only UI automation test that drives an installed app through self-update using a local HTTPS GitHub proxy. It has no project reference to the app.
- Files listed in `.claude/hooks/shared-hooks.manifest` are shared copies from repo-standards at the revision in `scripts/shared-hooks.conf`. Update their source there first, then use `bash scripts/shared-hooks.sh sync <commit>` with a commit from its `main`; CI checks for differences. `csharp-build-guard.sh` is specific to this repository.
- In this repository, some files of `Model/` are copies of reversiform; `scripts/check_design.py` of repo-standards has the list, and CI fails when one differs from `develop` there. Change them in the source, then run `check_design.py sync reversiwpf`.

## Testing

Tests use xUnit and link `ReversiWpf/Model/*.cs` into a `net10.0` project. They cover Model only. The Windows App job uses the real windows with `scripts/try-window.ps1`; extend it when the UI changes. It deletes the user's settings and record, so it is for CI only. `tools/UpdateTest/` runs from that job and exercises installed-app updates with UI Automation. Avoid random CPU moves and assumptions about the opening move when the player is white. Arrange boards directly with helpers such as `setMasuStsForcibly`, or compare against values calculated by hand. When using `ReversiPlay`, set `mMode=1` (no CPU) and `mGameSpd=0` (no delay) in its `ReversiSetting`; after `reset()`, set `mPlayLock=0`. The coverage gate requires 80% of changed executable lines in changed `Model` files.

## Self-review checklist

1. Run `bash scripts/lint.sh` and `bash scripts/test.sh` for C# or XAML changes.
2. Run the coverage gate for changes in `Model/`.
3. Run `bash scripts/hooks-test.sh` for hook, workflow, or repository instruction changes.
4. CI only checks what `scripts/try-window.ps1` does in the windows. Look at the `screen` artifact after a change to them, and say so when it was not tried by hand on Windows.
5. Review the diff for unintended files, and confirm that documented paths and commands exist.

## CI

- `ci.yml` has four jobs: Hook Tests, Lint, Tests, and Windows App. Windows App uses `.github/actions/windows-app`, shared with releases, to build the app and installer and test installation, update, launch, and uninstall. `scripts/test-installer.ps1` changes the current user's Windows installation and is for CI only. Do not change the `AppId` or names in `installer/reversiwpf.iss`; they identify existing installs. A release version is embedded in the executable file version and installer. The start test also fails when the window does not fit on the screen. The `app`, `installer`, and `screen` (a picture of the window) artifacts are retained for 14 days. If a job name changes, update the required job names in `.claude/skills/land-pr/scripts/merge-gate.sh` too.
- The default `GITHUB_TOKEN` permission is read-only. A workflow that writes must declare its own `permissions`.

## Git workflow

- `develop` is the default branch and the target for pull requests.
- `develop` and `master` require the four jobs of `ci.yml` and the two CodeQL checks (`Analyze (csharp, none)` and `CodeQL`) to pass. When a job is renamed, change the required checks in the branch protection too. Administrators can bypass them; do not do that without an explicit instruction. `develop` also requires Build API Docs; do not require it on `master` because it does not run for pull requests targeting `master`.
- GitHub disables a workflow with a schedule after a long time without activity. When the CodeQL checks are missing on a pull request, run `gh workflow enable codeql-analysis.yml` and push again.
- Pushes and pull request merges require an explicit instruction from the user in that session.
- A push to `master` creates a version tag without a `v` prefix and a GitHub Release (`.github/workflows/release-tag.yml`). The release includes the app zip and installer, each with a SHA-256 file. It attaches all files to a draft before publishing it, so an attachment failure publishes neither the release nor the tag; delete the draft before rerunning. Confirm a merge into `master` separately with the user. No pull request check tries this workflow.
- `.github/workflows/api-docs.yml` generates API documentation with `Doxygen/Doxyfile.doxy` and publishes it to https://yuta-yoshinaga.github.io/reversiwpf/ on every push to `develop`; pull requests only generate it. Existing comments have many deficiencies, so warnings do not fail the build, but add explanations to new members. Do not commit `Doxygen/html/`.
- Renovate tracks the Doxygen release tag in `.github/workflows/api-docs.yml` and groups its updates for manual review. The pull request changes the release and `DOXYGEN_SHA256` together.
- Commit hooks run `scripts/lint.sh` when C#, XAML, or project files change.

## Commit message format

Use Conventional Commits: `<type>[optional scope]: <description>`. Use a lowercase imperative description without a trailing period. Common types are `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, and `chore`. Mark breaking changes with `!` or a `BREAKING CHANGE:` footer. The hooks refuse `git add -A` and `git commit -a`: add the files with `git add <file>` first.

## Core principles

- Find the root cause and keep changes focused.
- Add or update a unit test with implementation changes.
- Keep tests deterministic and failures clear.
- Preserve encoding, byte order marks, line endings, tabs, and spacing in legacy files.

## Skill routing

- Coverage analysis and improvement: `.claude/skills/coverage-gate/SKILL.md`.
- Preparing and landing a pull request: `.claude/skills/land-pr/SKILL.md`. Merge only after an explicit instruction in the current session.
- Demonstrating that a test catches a regression: `.claude/skills/mutation-proof/SKILL.md`.
- Reviewing tests for assertions that pass without checking behavior: `vacuous-test-hunter` agent.
- Repository acceptance check: run `.claude/receipt-check.sh` directly. `dele-receipt` checks only Go and the frontend, so it can report OK with broken C# and is not a substitute.
- C# development rules: `.claude/rules/csharp.md`.
