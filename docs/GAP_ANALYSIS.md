# RE5 AXIS — gap analysis (2026-12-09)

Baseline: checkpoint tag `checkpoint-2026-12-09`. Legend for status: **IG** in-game verified, **AV** automatically verified (tests / build re-verification), **I** implemented (not verified), **—** missing.
Feasibility: **F** feasible now with verified data, **R** needs format research first, **X** blocked / out of scope for now.

## Reference projects (licences checked 2026-12-09 via GitHub API)
| Project | Licence | Use |
|---|---|---|
| Brachi/albam (Blender MT Framework add-on) | MIT | Format specs: mod-156, lmt, sbc-156, nav-156. May port with attribution. |
| JADERLINK/Re4QuadNewAge | MIT | UX reference (RE4 Quad editor): docked panels, per-file object lists, custom model view. RE4-specific formats, nothing to port. |
| JADERLINK/Re4QuadExtremeEditor | NOASSERTION | Behaviour reference only. |
| RE5 randomizer, ArcToolRevisited | none | Behaviour reference only. ARCTool never used. |

## 1. Viewport and editing
| Feature | Status | Feas. | Notes |
|---|---|---|---|
| Textured stage, real enemy/item/object models | IG-visual | — | Bind pose, one costume. |
| Natural enemy poses / animation preview | **AV** (still poses) | — | Skeleton + skin weights from MOD156, LMT v51 first-frame rotations (types 4/6/7), CPU skinning. View → Enemy Pose; Ctrl+. / Ctrl+, step through motions. Playback (all frames) not yet. |
| Multi-selection | I | F | Ctrl/Shift select, box select exists; batch field edit with "(mixed)". |
| Batch property editing | I | F | Common scalar fields edited across selection. |
| Local/world transforms | partial | F | Yaw-only entities: local = rotate gizmo axis; add local move axis. |
| Grid snap / ground snap | I | F | Grid 10/50/100, rotation 15°, Drop to Ground. |
| Formation placement | **I** | — | Entities → Arrange Selection: line / circle / grid, spacing 1–4 m, snapped to the navmesh surface nearest each placement (else geometry). |
| Camera bookmarks | **I** | — | Ctrl+Shift+1–4 save, Ctrl+1–4 go; stored per stage in settings. |
| Orthographic views | **I** | — | Persp/ortho toggle; Top (ortho) / Front / Side presets around the selection. |
| Searchable visual entity browser | **I** (no thumbnails) | F | Entities → Type Browser (Ctrl+T): every type in the variant with placed / at start / in groups / bosses / changed counts, filter, click selects all of a type, double-click frames them. Names only for types identified in game tests (uEm10, uEm21, uEm20). Thumbnails not done. |

## 2. Mercenaries encounter designer
| Feature | Status | Feas. | Notes |
|---|---|---|---|
| Export across all eight maps | AV | — | build-check: all 8 BUILD VERIFIED. In game: s400 only. |
| Spawn group editing | IG (max at once) | — | Other fields inferred. |
| Reinforcement timing / conditions | I | F | mWaitTimer, mMinEmNum editable; mCheckType/mFlag* unmapped (R). |
| Kill-/time-based activation | **IG** (areas, kill counts) | R | Found: each EmSetArea FSM is started by a task-6 box in the `*_fsm` area table (all 8 maps, every group). View → Trigger Areas (Ctrl+Shift+A) draws them; the selected group's area is highlighted; Encounter Summary lists them. Editable from the spawn group inspector (centre, size, floor, height; undo, `.axis`, build verification, U007/W006). In-game test M7 passed. Kill counts: BossEmSet/TorchEmSet EnemyKillNum thresholds listed under "Bosses and kill triggers" and editable (M8 passed). Time-based conditions: none found in merce FSMs. |
| Boss spawning | partial | R | BossEmSet FSM read; edit = same records. |
| Enemy variants / attributes | IG (type change), IG (health, M15), IG (skin, M13) | F | Attack etc. unmapped (R). Skins: MTG decoded, mMontageNo editable, drawn per enemy. |
| Enemy Catalogue | **IG** (M13) | — | Entities → Enemy Catalogue: all 88 character archives, 3D preview, skins, add to the open map at the start, also types from other maps with a matching record class (type data from the original record elsewhere; IG, M14), name your own. Story maps: same command, needs a story test. |
| Item Catalogue | **IG** (M16) | — | Entities → Item Catalogue: every item and weapon, 3D preview, names from model labels and game tags, add to map. |
| Lighting & Fog panel | **IG** (M18, M18b, M18c via CLI; panel builds the same bytes) | — | Fog start/end/colour/strength, sun-and-lamp, glow and fill-light brightness, 8 quick looks; light link schedulers of all 8 Mercenaries maps. Animated (*_ANIM, multi-key) lights are not edited. |
| Prop Catalogue (asset palette, props) | **IG** (M17a; vehicles crash, M17b) | — | 81 prop types from every stage, 3D preview, add to map, grid/rotation snap and Arrange Selection. Buildings/walls/floors are baked stage geometry: not placeable (custom geometry import). |
| Item drops & probabilities | — (not in game data) | X | 2026-12-10: no drop/lot/probability data in any stage, Merce*, Core*, Game*, Dlc resource (`str-find` Lot/Drop/Prob/Score/Timer; enemy set-info has no item fields). Drops are decided in re5dx9.exe, whose text is not readable (no class or field names in the file: protected executable). Not pursued: would need unpacking the protected executable. Placed items and time bonuses are fully editable (M6). |
| Encounter presets | **I** (group settings) | — | Tools → Encounter Presets: Horde / No Mercy style / Relaxed, save the selected group as an `.axispreset`, load one; applied to every group of the variant as one undo step. Placement presets later. |
| Match duration, scoring, combo | — | R | Not in any stage resource (field survey of all 87 s400 layout/area/FSM resources: no time/score/combo/player-start fields) nor in MerceResource/Merce2Resource (UI only). Likely in the executable; out of scope without reverse engineering. Time bonus seconds IG. |

## 3. Environment and stage editing
| Feature | Status | Feas. | Notes |
|---|---|---|---|
| Interactive object placement | IG (copy/move) | — | cSetInfoInsModel. |
| Breakables, ladders, doors, containers | partial | R | Barrels/crates/time bonus IG; ladders (cSetInfoOmLadderV) read-only. |
| Player / co-op start positions | **AV** (research) | R | Found in CoreResource.arc (type 0x671F21DA per stage, 8 entries on Mercenaries maps, Pos/Ang/partner offset). CLI `start-scan`, `start-test`. M11 passed (start moved in game). Editor (beginner-first, after user feedback): one "Player start" item with a "Place on the map (then click the ground)" button that moves all start points together (the M11-confirmed way); the separate points sit under "Advanced". Also markers with facing arrows in the 3D view, Inspector X/Y/Z/facing, Entities → Move Player Start to Cursor (Ctrl+Shift+P), undo, `.axis` schema 5, build writes and verifies CoreResource.arc (only this stage's entry changes), Install/Restore handle both files with backups. I005 / W007. Which start the game picks is unknown. |
| Collision + navmesh visualization | **I (this milestone)** | — | SBC1 + NAV v2 parsed on all 8 maps (exact size check). |
| Lighting, fog, effects | — | R | rScheduler / 0x… resources unmapped. |
| Campaign and DLC stages | — | R | Chapter archives differ. Reunion: `s40XSub.arc` holds a `mercedc` variant for each Mercenaries map. **Opened** (all 8 maps): loaded with the stage, shown as "Reunion (mercedc)"; editing, remix, build (only changed Sub entries replaced, main archive untouched when only Reunion is edited), install/restore with backup. In-game test M12 passed (Reunion uses this data). Stage → Game Mode menu and a bold "Game mode:" label make the modes easy to find. |
| Custom geometry import | — | R/X | MOD156 writer + SBC/NAV regeneration needed. |

## 4. Advanced
| Feature | Status | Feas. | Notes |
|---|---|---|---|
| Node event/trigger editor | **I** (graph, kill counts editable) | R | Tools → Trigger Graph (Ctrl+Shift+G): every state machine as nodes (states + actions) and arrows (readable conditions), layout from the original tool's mUIPos. Kill counts editable by clicking; adding/removing nodes not supported (structure changes untested). |
| Spawn timeline / simulation | **I** (summary) | — | Tools → Encounter Summary (F8): start enemies, each group's stock and refill settings, boss table, totals; wave counts labelled as estimates. A time-based simulation needs the remaining group fields verified first. |
| Density heatmap | **I** | — | View → Enemy Density Heatmap (Ctrl+Shift+H): navmesh triangles coloured by nearby enemy placements (square-root scale), updates on every edit. |
| Procedural generation with seeds | **AV** | — | Tools → Remix Encounter (Ctrl+Shift+M): seeded, deterministic; type swaps (from the map's own types), navmesh-safe moves with random facing, boss timing spread (kept increasing). Bosses untouched unless asked. Randomizer-style options (2026-12-09): extra enemies (copies near the originals, same spawn tables, M3), bosses at the start (copies of the map's boss placements listed in StartEmSet), max-at-once multiplier (M5, capped at 40). One undo step. Built only from in-game-verified edits; the combination itself is M9. |
| Original vs modified comparison | **I** | — | Changes tab + ghost ring at each moved placement's original position linked to the new one (View → Original Positions). |
| Placement / dependency validation | **AV** | — | Validator incl. W005: edited enemy off the navmesh when every original of its type is on it. |
| Mod conflict detection | **I** | — | Tools → Check Mod Conflicts: every `{stage}.arc` under a chosen folder is compared with the opened archive resource by resource (decompressed SHA-256); lists changed/added/removed resources per mod and resources changed by two or more mods or by this project. Read-only. CLI `mod-conflicts`. |
| Shareable .axis project | **AV** | — | `.axis` (same JSON as `.re5proj`, both open). Stores only differences + source archive SHA-256, so it is safe to share (no game data). |
| Resource explorer / binary inspector | **I** | — | Resources tab; double-click opens the read-only binary inspector (hex, typed values at an offset, search). |

## 5. Polish
| Feature | Status | Feas. |
|---|---|---|
| Compact UI, panel toggles | I | — |
| Custom shortcuts, dockable layouts | **I** (shortcuts) / — (docking) | F | Help → Keyboard Shortcuts: every menu command, search, change by pressing keys, remove, reset; refuses clashes, invalid combos and keys the 3D view uses (W/E/F/WASD/arrows/Home/PageUp/PageDown/Esc/±). Saved as overrides in settings; bad saved entries are skipped and logged. Docking not started. |
| Undo/redo | AV | — |
| Crash recovery | I (autosave every 2 min) | F |
| Diagnostics | I | — |

## Order of work (dependencies first)
1. Collision / navmesh overlays (done in this milestone) → enables navmesh validation and ground snap on walkable area.
2. Camera bookmarks + ortho presets, formation placement, ghost originals (fast, high value).
3. `.axis` project files.
4. Natural poses (LMT).
5. FSM mapping research → activation conditions, timeline.
