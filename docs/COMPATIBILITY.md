# Compatibility

| Target | Status |
|---|---|
| RE5 PC Steam (Gold, `re5dx9.exe` 8,195,416 B) | developed against; formats VL |
| RE5 original 2009 GFWL release | U — likely same formats, untested |
| Windows 11 x64 | developed on |
| GPU | GL 3.3 core. On hybrid laptops Windows may choose the integrated GPU; set RE5StageEditor.exe to "High performance" in Windows Settings → Display → Graphics |
| Other mod managers / Fluffy Mod Manager | U — output is a plain loose `nativePC_MT\Image\Archive\*.arc` tree |

Projects store the source archive SHA-256; opening a project against a different archive is reported, not silently applied.

## Stage × operation matrix
| Stage | Parse | Rebuild identical | Geometry | Move/export | In game |
|---|---|---|---|---|---|
| s400 | ✓ | ✓ | ✓ | ✓ verified build | ✓ position edit (M2) |
| s401–s407 | ✓ | ✓ | ✓ | ✓ verified build (CLI build-check) | — |
| campaign / s400Sub | — | — | — | — | — |

## Feature matrix
**IG** = verified in game by the user, **AV** = automatically verified (unit tests and/or build re-verification against real archives), **I** = implemented, not yet verified, **—** = not implemented. See docs/GAP_ANALYSIS.md for the full list.

| Feature | Status | Evidence |
|---|---|---|
| ARC read/rebuild (no ARCTool) | AV | byte-identical rebuild, all 8 maps |
| Move / rotate enemies | IG | M1, M2 |
| Duplicate enemies, change enemy type | IG | M3, M3b |
| Remove enemy from spawn tables | AV | build re-verification; in game pending |
| Enemy health (mLife) | AV | M4 pending |
| Spawn group: max enemies at once | IG | M5 |
| Spawn group: per wave, refill, timers | AV | inferred meaning |
| Copy items / objects (barrels, crates, time bonuses) | IG | M6 |
| Time bonus seconds | IG | M6 |
| Item type change | IG | M3 |
| Build mods for s401–s407 | AV | build-check; in game pending |
| Textured stage, game models | I (visual) | screenshots |
| Collision overlay (rCollision SBC1) | AV | exact-size parse on all 8 maps, visual match |
| Navigation mesh overlay (rNavigationMesh NAV v2) | AV | exact parse on all 8 maps, visual match |
| Project save/load, undo/redo | AV | tests |
| Formation placement (line/circle/grid) | AV (maths) / I | unit tests; screenshot |
| Camera bookmarks, top/front/side views | I | screenshot |
| Navmesh placement warning (W005) | AV | unit test; nav-audit on real data |
| Before/after ghost markers | I | screenshot |
| .axis project files | AV | project round-trip tests |
| Natural enemy poses (still frame of any motion) | AV | pose-scan on all 15 Mercenaries enemy types: bind pose exact, every decoded rotation has unit length |
| Enemy density heatmap | AV (maths) / I | unit test; screenshot |
| Encounter summary | AV | unit test; CLI encounter-summary |
| Encounter presets (spawn group settings) | AV | unit test: one undo step, JSON round trip, all built-ins pass validation |
| Binary inspector (read-only hex, value interpretation, byte search) | AV / I | unit test; screenshot |
| Spawn group activation areas (trigger boxes) | AV (display) | trigger-scan on all 8 maps; integration test: every merce spawn group has a task-6 area naming its FSM |
| Editing spawn group activation areas | AV | unit test (edit/undo/project/build), real s400 build verified (area-test); M7 pending |
| Spawn group activation areas control spawning | IG | M7 passed 2026-12-09 |
| Boss kill thresholds (EnemyKillNum) | AV | unit test; kill-scan on all 8 maps; real s400 build verified; M8 pending |
| Boss kill thresholds control boss timing | IG | M8 passed 2026-12-09 |
| Trigger graph (state machine view) | AV | unit test; screenshots of s400 BossEmSet / EmSetArea1 |
| Mod conflict detection | I | unit test; real M7 vs M8 archives (no overlap, correct single resource each) |
| Seeded encounter remix | AV | unit tests (determinism, undo); s400 seed 42 build verified (146 entities, 2 boss thresholds); M9 pending |
| Remix: extra enemies, bosses at start, max at once | AV | unit test (build verified incl. StartEmSet boss record); s400 seed 2026 build verified (296 entities, 5 groups); run + undo in the app; M10 pending |
| Seeded remix incl. bosses at start, extra enemies, max at once | IG | M10 passed 2026-12-09 |
| Custom keyboard shortcuts | I | app run: dialog shown, clash/reserved/valid checks logged, saved overrides applied and a clashing one refused |
| Type browser | I | unit test; app run on s400 (20 types, selecting uEm21 selected 29) |
| Player start positions (CoreResource) | IG | M11 passed 2026-12-09 |
| Player start editing (UI, project, build, install) | AV (format IG via M11) | unit tests; app run: select, move to cursor, I005, build verified with CoreResource (1 entry), undo |
| Reunion (mercedc in sNNNSub.arc): open, edit, remix, build, install | **IG** (M12) | unit tests; build-check all 8 maps with a Reunion edit; app run on s401 Reunion: remix 151 → 286 enemies, build verified (Sub, 12 entries), undo |
| Enemy skins (MTG + mMontageNo): read, draw, set | **IG** (M13) | 3 MTG unit tests; skin-scan of every uEm archive (all decode; 4 blank em1000 entries identified); app --catalog check |
| Enemy Catalogue: preview, add to map at the start | **IG** (M13) | app --catalog: add → start table, skin written, undo; skin-test build verified |
| Enemy Catalogue: add types from other maps (same record class, type data from another stage) | **IG** (M14) | 2 unit tests; add-test: 12 records, project round trip identical, build verified; app check uEm14 on s400 |
| Item Catalogue: preview, add any item type to the map | **IG** (M16) | 2 unit tests; app --items: add + ItemId + undo; item-add-test build verified |
| Lighting & Fog (fog, sun, glow, fill light) | **IG** (M18/M18b/M18c) | app --lighting on s400, s403, s407: change, build verified, undo |
| Prop Catalogue: add props from any map | **IG** (M17a); vehicles crash (M17b), blocked | app --props: add in 3 modes + undo; prop-add-test build verified |
