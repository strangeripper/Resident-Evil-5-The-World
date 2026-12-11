# Architecture

```
RE5Editor.App (WinForms, OpenTK)  ──►  RE5Editor.Core  ◄──  RE5Editor.Cli
   MainForm, StageViewport                 Arc / Xfs / Stage / Editing / Project / Validation / Build / Game / Integrity
```

## Core modules
- **Arc** — `ArcArchive` (bounds-checked v7 reader), `ArcWriter` (byte-identical layout, 0x8000 data alignment, atomic write), `MtHash` (type hash), `ResourceTypes`.
- **Xfs** — generic schema-driven reader/writer for MT Framework XFS v6. Keeps the schema block verbatim; objects are a tree of `XfsObject`/`XfsField`; null and back references supported; sizes recomputed on write. Unknown property types are carried using the schema's declared size.
- **Stage** — `StageDocument.Open(arc, id)` builds `PlacedEntity` records from rLayout resources and links rAIFSM spawn tables; `Mod156` decodes stage geometry.
- **Editing** — `CommandStack` + `SetTransformCommand` (all edits undoable; NaN refused).
- **Project** — `.re5proj` JSON: source fingerprint (SHA-256, length, exe size) + per-entity overrides keyed by stable id. Re-applied to a freshly opened archive; mismatches reported.
- **Validation** — rule-based diagnostics with severities Error / Warning / Information / Unverified.
- **Build** — `ModBuilder`: refuse game dir → re-hash source → rebuild preserving every untouched entry's compressed bytes → atomic write → reopen → entry-level comparison (only expected keys may differ) → re-parse edited entities → delete output on any failure.
- **Integrity** — `ArcIntegrity.Compare`, SHA helpers, `SafePaths` (no path escape on extraction).

## Data flow for an edit
Viewport drag → `GizmoDragResult` → `SetTransformCommand` → `PlacedEntity.Position` setter writes into the XFS field (w preserved) → resource marked dirty → `BuildArchive` re-serialises only dirty resources.

## App
`MainForm`: hierarchy (left), viewport (centre), inspector + property grid (right), Console/Validation/Changes/History/Build/Resources tabs (bottom). Settings in `%LOCALAPPDATA%\RE5StageEditor\settings.json`; autosave every 2 min; crash recovery via clean-exit flag; crash log `crash.log`.
