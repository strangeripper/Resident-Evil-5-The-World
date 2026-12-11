# CLAUDE.md — working rules for this repository

Standalone Windows stage/encounter editor for Resident Evil 5 PC (Steam / Gold). C# / .NET 10, WinForms, OpenTK 4 (GL 3.3 core).

## Hard rules
- **No ARCTool.** Do not bundle, download, invoke, or depend on it (no redistribution permission). ARC is handled by `RE5Editor.Core.Arc`.
- **Game directory is read-only.** Never write under `steamapps\common`. `ModBuilder` and the CLI refuse it. Installing a build into the game needs the user's explicit approval each time (the app's *Install Build into Game* asks and backs up first).
- **No game data in git.** No `.arc`, extracted resources, captures of game assets, generated mod archives, private paths or credentials. `.gitignore` covers `*.arc`, `*.re5proj`, `/work/`, `/out/`.
- **No invented structures.** Every offset/field must be verified locally or sourced. Record evidence + confidence in `docs/RESEARCH.md` / `docs/FILE_FORMATS.md`. Unknown fields are preserved byte-for-byte, never guessed.
- Projects without a license (RE5 randomizer, ArcToolRevisited) are behavioural references only; no code copied.
- Ask before pushing to any remote.

## Layout
- `src/RE5Editor.Core` — formats (ARC, XFS, MOD156), stage model, commands, project, validation, build. No UI deps.
- `src/RE5Editor.Cli` — diagnostics: `arc-list`, `arc-scan`, `arc-rebuild`, `xfs-scan`, `xfs-dump`, `stage-info`, `move-test`, `cluster-test`, `encounter-test`, `item-audit`, `tex-scan`, `unit-scan`, `spawn-groups`, `build-check`, `spawn-test`, `item-test`, `placement-audit`, `overlay-scan`, `nav-audit`, `pose-scan`, `encounter-summary`, `trigger-scan`, `area-test`, `kill-scan`, `kill-test`, `fsm-graph`, `mod-conflicts`, `remix-test`, `start-scan`, `start-test`, `field-scan`, `arc-hex`, `montage-scan`, `skin-scan`, `skin-test`, `str-find`, `unit-classes`, `info-fields`, `add-test`, `start-id-test`, `start-ground`, `start-mark-test`, `item-add-test`, `prop-add-test`, `light-scan`, `light-test`, `arc-extract`, `bonus-test`, `model-parts`, `fever-test`, `lineup-scan`, `lineup-test`, `xfs-schema-check`, `newkind-scan`, `story-scan`, `story-health-pack`, `story-units`, `workspace-test`, `cutscene-scan`, `model-sizes`, `marker-scan`, `light-tree`, `tex-bmp`.
- `src/RE5Editor.App` — WinForms editor (`RE5TheWorld.exe`), viewport in `Viewport/`.
- `tests/RE5Editor.Tests` — xUnit; synthetic fixtures only. `GameIntegrationTests` read the local install if present (`RE5_GAME_DIR` overrides) and pass trivially otherwise.

## Commands
- Build: `dotnet build RE5StageEditor.slnx`
- Test: `dotnet test tests/RE5Editor.Tests`
- Viewport self-check: `RE5TheWorld.exe --capture s400 <out.png>`
- Release zip (player download): `powershell -File tools/make-release.ps1 [-Out <folder>]` → `out\release\Resident Evil 5 The World <version>.zip` by default. Player README/notices live in `release/`; nothing that names Claude goes into the zip.

## Conventions
- Shader matrices are uploaded with transpose=false; GLSL must be `uViewProj * (uModel * v)`.
- Entity id = `{archive entry path}#{record index}`; stable across sessions.
- All edits go through `CommandStack` (undo/redo); all writes are atomic and re-verified.
- Structural edits never shift record indices: duplicates are appended, removal = dropping spawn-table references.
- Product name: **Resident Evil 5 The World** (user, 2026-12-11; was RE5 AXIS). Version 1.0.0, MIT (LICENSE). Release on Nexus Mods first. Plan and status: docs/GAP_ANALYSIS.md; feature matrix (IG/AV/I): docs/COMPATIBILITY.md.
- Reference licences: Albam MIT (format specs may be ported with attribution), Re4QuadNewAge MIT (UX reference). Others behavioural only.
- Status (2026-12-09): in-game tests M1–M3, M5, M6, M7, M8, M10, M11, M12, M13, M14 passed, M4 passed via M15 (health); M16 (items), M17a (props from story maps), M18 (fog and light), M19 (custom time bonus) passed; M25 (story one-hit) passed (user report); M17b vehicles crash; solo start entry varies between runs (M15b/M16). See docs/PROGRESS.md and docs/TESTING.md.
