# Decisions

1. **Own ARC/XFS implementation** instead of ARCTool (no redistribution permission) — and to guarantee byte-identical rebuilds.
2. **Preserve untouched compressed payloads** on rebuild so a build differs only in edited entries.
3. **Generic XFS object model** rather than per-class structs: unknown fields are preserved automatically; editors bind fields by name.
4. **Projects store overrides, not archives** — small, diffable, re-applied to the user's own files; fingerprint mismatch is reported.
5. **Never write into the game folder by default.** Install is a separate, confirmed, backed-up action.
6. **.NET 10 + WinForms + OpenTK 4/GL 3.3 core** per brief; SplitContainers for now (DockPanelSuite, MIT, is a candidate for real docking).
7. **Entity id = entry path + record index** — stable across sessions while records are not inserted/removed. Revisit when add/delete lands.
