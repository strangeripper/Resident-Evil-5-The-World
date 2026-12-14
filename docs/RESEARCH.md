# Research log

Confidence keys: **VL** verified locally against game files · **VS** verified by a licensed source · **C** community knowledge, not yet checked · **I** inferred · **U** unresolved.

| Topic | Finding | Status | Evidence |
|---|---|---|---|
| Install | Steam, `re5dx9.exe` 8,195,416 B; 1,152 archives under `nativePC_MT\Image\Archive` | VL | directory scan |
| ARC v7 | header/entries/0x8000 alignment/zlib; flags always 2 | VL | rebuilt s400.arc is byte-identical (SHA BF9D1808…39EA2) |
| Type hash | `~crc32(name) & 0x7FFFFFFF` | VL | 12 names match (FILE_FORMATS.md) |
| XFS v6 | schema + object stream; null & back refs | VL | 8,529/8,529 XFS resources across all archives round-trip byte-identically |
| MOD156 stage models | layout per Albam `mod-156.ksy` | VS+VL | s400: 43 models, 213,082 triangles decode; render matches map |
| s400 enemy records | `cSetInfoEm*` `mPosition` / `mAngle` / `mLife` | VL | values decoded; landmarks below |
| Spawn table | StartEmSet (rAIFSM) `mNo0`=em file, `mNo1`=record | VL (structure) / I (semantics) | 12 entries → em00 #0..#11 exactly |
| Landmarks | em00 #0 at the barrels, #1 on the rooftop, #10 = chicken (uEm62) in sewers (y=-200) | VL + C | matches FluffyQuack's notes and the rendered geometry |
| Variants | merce / merceex / vsm / vss / mercedc (sNNNSub.arc on all 8 maps, opened by the editor; uEm30 appears there); merceex = 400 enemies on all 8 maps | I (merceex = No Mercy: strong) | names only; meaning (standard / No Mercy / Versus / Reunion) **unverified** |
| Yaw convention | mAngle.y radians; forward = (sin y, 0, cos y) | I | in-game facing unverified |
| Handedness | Geometry renders unmirrored against known layout | I | visual only |
| In-game effect of a position edit | merce em00 mPosition moves start spawns | **Verified in game** | TESTING.md M2, 2026-12-09 |
| Stage textures / lightmaps | material +24 base map, +36 lightmap; TEX layout | VS+VL | 1,347 textures parse; s400/s403 render textured |
| Lightmap brightness | lightmap × 2 looks closest to the game; header scale / DXT5 RGBM not applied | I | applying them over-exposed s403; unverified |
| Enemy models | uEmXX.arc → emXX00 rModel, skinned, bind pose | VS+VL | all 15 Mercenaries enemy types load (CLI `unit-scan`); one em3200 texture missing |
| Costume variants | mesh group = variant×10 + part | I (strong) | group ids match texture names on em1000 |
| Model facing | model front is +Z (em2100 bbox Z −18.7…+22.6); drawn with the same yaw as the direction line | I | in-game facing unverified |
| Spawn groups (EnemyAdd) | rAIFSM params with mKeepEmNum/mAddEmNum/mMinEmNum/mWaitTimer + stock list | VL (layout) / I (meaning) | 242 groups on s400–s407, one layout; mKeepEmNum merce 9–12, merceex 30–40, vss 3–6; mAddEmNum always 2, mMinEmNum always 3; editing + rebuild verified on all 8 maps (CLI `build-check`); **mKeepEmNum verified in game (M5)**, other fields inferred |
| Mod building on every map | edit + build + reopen verification | VL | s400–s407 all BUILD VERIFIED (one enemy moved, one group edited) |
| Item/object layouts are standalone | no resource references item/object records by index | VL | s400–s407: FSMs only point at em layouts; s400_sce/_noitem/_fsm (0x65B275E5) are area boxes. vss s400_Item has 177 records, so long item lists load in game. Copies are appended; **verified in game (M6)** |
| Time bonus seconds | uOm0100 (hourglass object) mLife | I | 74 records on s400–s407 use only 30, 60, 90; every other object 0. **Verified in game (M6)** |
| Item SetLotNo / SetNo | cSetInfoItem mItemSet | U | Values like lot 9/40/61/62 with per-lot numbers; several originals share the same pair (e.g. vss 10× lot 61 no 13), so copies keep them. M6: both of a pair can be picked up. Meaning still unknown |

## Sources
- Albam, https://github.com/Brachi/albam (MIT), commit 6242aaff6c4145732b9b78213f2d7cf9b84d4545.
- FluffyQuack RE5 modding notes (community documentation; used only for cross-checks).
- RE5 randomizer (no licence) — confirms `mPosition`/`mLife` are the fields edited for spawns; behaviour only.
| Enemies stand on the navmesh | rNavigationMesh vs layouts | VL | nav-audit s400–s407 merce: 1,113 / 1,206 originals within 150 units of a navmesh surface; off-mesh exceptions are whole types (uEm12 s403, uEm32 s404). Items/objects are often off-mesh (on shelves, crates). Basis for W005. |

## Spawn group activation areas (2026-12-09)
- Area tables: resource type 0x65B275E5 under `stage\s40X\soft\<variant>\` named `s40X_fsm`, `s40X_sce`, `s40X_noitem`. Each entry (class with Param/Shape/Arg) has `mTaskType`, a box `Box.mSetPos0..3` (four corners), `Box.mPosY` (floor) and `Box.mHeight`.
- `*_fsm`: only task type 6 entries, whose Arg lists FSM names. On all 8 maps these are exactly the EmSetArea FSMs (plus GlobalEmSet on s405), and every merce spawn group's FSM has one (integration test). On s404 the two areas share x/z and differ in height (upper / lower deck). Reading: a spawn group set runs while a player is inside its box. Confidence: high, confirmed in game (M7, 2026-12-09: both s400 boxes shrunk to a far corner, so no enemies came after the starting wave).
- `*_noitem`: task type 7 boxes (meaning unknown; name suggests no-item zones). `*_sce`: task type 0 boxes on s400/s405 (unknown).
- Field survey for match time, score, combo and player starts: no such fields in any of the 87 stage XFS resources of s400; MerceResource/Merce2Resource hold UI layouts only. These values are most likely in the executable.

## FSM structure and kill-count triggers (2026-12-09)
- rAIFSM (class 66B45610): mFSMName, mInitialStateName, mStateList (4B81A51A: mStateName, mActionList, mTransitionList), mFuncParamList (action parameters by mParamName).
- Action (422BA386): mActionName ∈ AreaHit, EnemyAdd, EnemySet, EnemyCheck, Finish, AttackRights (merce, all 8 maps, 48 FSMs). Transition (5B6E28F7): mDestinationStateName + mConditionList (75CA154E: mCondition, mParameterList). mCondition 16 holds sub-conditions (both must hold; inferred AND).
- Condition properties: FreeFlag[mIndex] (157), EnemyKillNum (37), mCntState (25). EnemyKillNum is always paired with an mConstS32 constant and mCondition 8.
- EmSetArea FSMs: AreaCheck (AreaHit on the task-6 box → flag) → EmAdd (EnemyAdd group + AreaHit) → next area check; EnemyAdd params carry mFlagNo/mFlagBool/mRemainEmNum (all 0) — likely "set flag when this many remain" (not tested).
- BossEmSet on every map: init → Boss1 when EnemyKillNum ≥ N; BossK → BossK+1 when kills ≥ M AND FreeFlag (set by EnemyCheck when the previous boss is dead). Thresholds: s400 20/50/70, s401 30/70/90, s402 20/40/60/70, s403 10/40/60/70 (+ TorchEmSet 10–90), s404 10/30/40/60/70/80, s405 20/60/90, s406 20/30/40/50, s407 20/50/90/120. Destination EnemySet records link to the boss placements (e.g. s400 uEm20 Executioner). Confidence: high, confirmed in game (M8, 2026-12-09: 3/6/9 kills; later bosses waited for the previous one to die).

## Player start positions (2026-12-09)
- Not in the stage archives: `CoreResource.arc` holds one resource per stage, type 0x671F21DA, path `stage\sNNN\soft\sNNN` (65 stages). XFS root 671F21DA (mQuality) → InfoList [71134D41] (mAutoDelete) → mpArray of 6F5C7D88 entries: `Pos` (vec4, w = 0), `Ang` (f32, radians), `OfsPos` (vec4), `OfsAng` (f32).
- Mercenaries maps s400–s407 have exactly 8 entries each; campaign stages have 2. Reading: player start positions, `OfsPos`/`OfsAng` = partner offset (default (-100, 0, 250) where unset). Why 8: likely one per Mercenaries start slot/character; unconfirmed. Confidence: high for "player start" (M11 passed 2026-12-09: all 8 s400 entries moved to the barrels, player started there). Entry 0 was used in one solo run (M15b, Chris); in M16 the player started elsewhere, so the entry varies (random or per character); the editor moves all entries together by default.
- Round trip: the s400 resource re-serializes byte-identically; a test archive with all 8 s400 positions moved changes only that entry (90 bytes).
- Also found: `s40XSub.arc` holds a `mercedc` variant (FSMs, em layouts, area tables, items) for every Mercenaries map. "dc" probably = Mercenaries Reunion (Gold Edition); opened by the editor since 2026-12-10, in-game confirmation = M12.

## Enemy skins (2026-12-10)
- Question: what makes majini look different, and can a placed enemy be given a fixed look?
- Found: each enemy archive holds a type 0x4E2FEF36 resource ("MTG", same path as the model) listing which mesh groups each "montage" shows (format in FILE_FORMATS.md). The only set-info field whose range matches the montage count is `mMontageNo` (`field-scan mMontageNo` over all s4xx archives: uEm14 0–55 with 56 montages; uEm22/23 0–1 with 2; others 0xFFFFFFFF). mModelType/PatternNo are always 0.
- Check: decoding every montage of every archive gives one complete character each (`skin-scan`), except 4 em1000 entries with all slots 0x1F (blank) and one em8c entry; the catalogue hides blank entries.
- Open: what 0xFFFFFFFF does exactly (random pick assumed), the f32 per montage, whether types not already on a stage can be loaded there. In-game test M13.

## Enemy types a map does not use (2026-12-10)
- `str-find <arc> uEm10 uEm62 uEm20` on s400.arc: only rLayout resources name unit classes; no other resource lists the enemy archives to load. Assumption to test (M14): the game loads uEmXX.arc for every unit class found in the layouts.
- `unit-classes <Archive dir>` over all stages: set-info class per unit class. cSetInfoEm10 (46 scalar fields): uEm10, 11, 12, 13, 14, 1d, 1e, 21, 23, 24, 46, 92. cSetInfoEnemy (31 fields, generic): uEm20, 26, 40Dummy, 41, 42, 43, 60, 66, 89Spencer, 8c, 8e, 97Butcher, and as a second class uEm0b, 27, 63, 6c. Types with their own class (uEm22, 30, 32, 34 …) can only be added to maps that already have that class.
- `info-fields <dir> cSetInfoEm10`: mLife, mArmId, mArmNum, mAttribute, mMaskType, mMontageNo … follow the type (e.g. uEm24 mArmId 459108 on all 74 records, uEm21 459125 on all 19), so the type data is copied from an original record of the type (M3 showed the type data must change with the type).

## Item drops, match time and scoring (2026-12-10)
- `str-find` for Lot, Drop, Prob, mItem, Score, Timer over MerceResource, Merce2Resource, CoreResource, Core2Resource, GameResource_e, Game2Resource_e, DlcResource: no hits. In s400.arc the only "Lot" is SetLotNo inside placed item records. Enemy set-info (cSetInfoEm10, cSetInfoEnemy) has no item fields (`info-fields`).
- re5dx9.exe (8.2 MB): a scan for printable strings finds no class names at all (no "Merce", "Score", "Drop"), so the code is packed/protected. Drop tables, match length and scoring live there. Decision: out of scope (it would mean unpacking a protected executable). Confidence: high that they are not in the data archives.

## Item names (2026-12-10)
- Each uWpXX.arc holds a resource named after a weapon class (`arc-list`): wp_hand (33 archives), wp_blds (12), wp_shot (9), wp_gtlg (9), wp_firl (7), wp_expl (5), wp_bldl (5), wp_rckt, wp_glan, wp_elec, wp_egg, wp_aslt (4 each), wp_snip, wp_mgnm, wp_mach, wp_firs (3), wp_knif, wp_acid (2), wp_knil, wp_frze (1). Used as the weapon category in the Item Catalogue. uIt archives have no such tag.
- uIt items named from their 3D model and the text printed on the texture (catalogue previews): e.g. uIt0201 box "Red Hawk handgun hunting ammunition 9mm", uIt0203 "shotgun slugs", uIt0204 ".223 tactical rifle cartridge", uIt0206–0210/020e/020f "for grenade 40mm cartridges" in six box colours, uIt0304 "First aid" spray, uIt0301/0302 green/red potted plants (herbs), uIt0608 hourglass (texture sunadokei = hourglass). uIt0305–0309 (vials) left unnamed.
- uIt families by model (2026-12-10, catalogue renders): 0000 effect plane; 02xx ammo boxes; 03xx herbs, first aid spray, vials (0305–0309); 04xx treasure (0401 tray, 0402 coin purse, 0403 gold bars, 0417 ring, 0420 brooch, 0429 ornament, 0450–047e gems); 05xx keys, levers, cranks, plates; 06xx 0601 arm/leg guards, 0605 small rod, 0606 tactical vest, 0607 gold figurine/egg, 0608 hourglass; 07xx papers and files.

## Asset palette feasibility (2026-12-10)
- Stage scenery (buildings, walls, floors) is ~40 `stage\sNNN\scr\*` MOD156 models with world-space vertices: no instance list, nothing to copy or place. New geometry needs MOD156 writing + SBC collision + NAV regeneration (GAP: custom geometry import, R/X).
- Props: `KIND=Object unit-classes` over all stages → 82 unit types placed with cSetInfoInsModel (crates, drums, barrels, gas cylinders, chests, vases, plates, steel box, barriers, pillar, vehicles, corpses, wheelchair…), plus a few special classes (ladders, coop doors, traps). 505 uOm archives exist in total; most are scripted scene objects. Prop sheet rendered with the catalogue preview.

## Item names from the game's text (2026-12-10)
- `etc\message\mes_item_e` (Msg2Resource_e.arc / MsgResource_e.arc, type 0x10C460E6, magic `MSG2`): messages separated by u16 0x0401, each character a pair of u16 (glyph code, page), ending 0x0000 0x042C. Decoded by solving the glyph substitution from repeated words ("Hand grenade", "Incendiary grenade", "Flash grenade" share "grenade"; then digits 0–9 = 0x00..0x12 step 2 on page 0x3D, etc.). Local decoder only (<work>\msg), not in the repository.
- Index rule: uWpXX → message XX + 1; uItFFKK → base(FF) + KK with bases 02 → 200, 03 → 238, 04 → 257, 05 → 386, 06 → 453 (each base message is "none"/"Nothing"). Verified against models: ammo labels 0201–0204, herbs, spray, gold bars, gold ring 0417, square crank 0520, green crank 0532, vests 0601/0606, uWp0d = rocket launcher (RPG model), uWp0c/25/26/27 = grenade launcher (shared model wp0c), uWp1b = S&W M500, uWp22 = stun rod. 199 names. uIt0608 = Combo Bonus (not a time bonus; time bonuses are the uOm0100 hourglass objects).
- Correction: the wp_* resource in uWp archives is not the weapon class (uWp0d, a rocket launcher, is wp_hand). Earlier catalogue names from those tags ("Handgun" etc.) and the M16 list are superseded; M16's "handgun" uWp0d was the rocket launcher, "ammo box (.45)" uIt0209 is magnum ammo, uWp36 is the rotten egg.
- uWp50 and up are weapons carried by enemies (adze, sickle, shields, chainsaw …).

## Enemy names (2026-12-10) — confidence: medium (three sources agree), High for uEm10/20/21 (seen in game)
- Sources: (1) community archive lists, residentevilmodding.boards.net thread 769 ("Ultimate ARC List!", 2014) and thread 3989 ("RE5 GE - ARC LIST", 2015), behavioural reference only; they disagree on Em0b, Em0d, Em40, Em43, Em44. (2) The game's own figurine names, mes_item_e messages 526–567 (Majini Town A–D, Cephalo, Agitator, Wetlands, Giant, Base, Duvalia, Reaper, Big man, Executioner, Chainsaw, Gatling gun, Motorcycle Majini, Uroboros, Licker β, Kipepeo, Bui kichwa, Adjule, Crocodile, Uroboros Aheri, U-8, Popokarimu, Ndesu, Irving (Transformed)). (3) The editor's render of each uEm model (local contact sheets, not in git).
- Named when the sources agree: see `EnemyCatalog.ReferenceNames` (50 types). Goat (uEm60) from the render only (horns, goat body; no list entry).
- Left unnamed (sources disagree or render unclear): uEm0d, uEm0e (Cephalo/Duvalia parasites, lists disagree which is which), uEm43 (list: Mutated Irving; render: winged), uEm46, uEm63, uEm6d, uEm6f, uEm71, uEm87, uEm8c, uEm8e, uEmc0–c6. Users can name them with "Name it…".

## Scenery furniture is baked (2026-12-11) — confidence: high
- `model-parts` on s115 `stage\s115\scr\scr01\s115_01_tiledesk`: 1970 vertices, 45 separate pieces: about seven tiled desks (tops ~16 high at y≈82, shelves at y≈16, legs) at fixed world positions (x 4827–5704, z 752–2216). One file = every desk of that kind in the stage, split into tops/shelves/legs, not one reusable desk. Collision is in the stage's rCollision (`s115h_scr`), not in the model. Taking one desk to another map = cutting pieces out by position + new collision (not done).

## Boss spawn records in BossEmSet (2026-12-11)
- Evidence: xfs-dump of `stage\s400\soft\merce\fsm\fix\BossEmSet`, pristine vs a build where the bosses were taken out of their spawn tables. Each boss record (s400_em09 #0, #1, #2: mType 2, mNo0 9, mNo1 = index) is named by two spawn records: one in the state that spawns it, and one in a second mpArray list of the following state (most likely the "previous boss dead" check seen in M8). Removing only the spawn left the second list empty, so replacing a boss must rename both: the editor sets mType/mNo0/mNo1 of every record that names the boss (TransferSpawns). mNo0 = the layout file number (em00 → 0, em09 → 9), confirmed by copies placed in s400_em00 getting mNo0 0 (as DuplicateInto has done since M10). Confidence: high for the structure, in-game effect pending M21.
- Enemy lineups of the Mercenaries maps (normal mode, `lineup-scan`): s400 town majini/women + Executioner bosses (cSetInfoEnemy); s401 town + big man, Reaper bosses (cSetInfoEm34); s402 village + spider plaga (cSetInfoEm0b), giant bosses (cSetInfoEm10); s403 village, village and giant bosses; s404 Licker β (cSetInfoEm32) + soldiers, soldier bosses; s405 town, Gatling bosses (cSetInfoEm10); s406 town + chainsaw (cSetInfoEm22), chainsaw bosses; s407 town + big man + Executioners, Executioner bosses (cSetInfoEnemy). Every map has one chicken (uEm62, cSetInfoEm62).

## Adding a new kind of record to a layout (2026-12-11, research step 1)
- Limit today: an enemy can only be added where a record of its set-info class exists (M14). Of 53 enemy types found in the game, 29 fit the classes Public Assembly has (cSetInfoEm10, cSetInfoEnemy, cSetInfoEm62); 24 need their own class: Kipepeo, Chainsaw Majini, Adjule ×2, Licker β, Reaper (+part), Uroboros, Popokarimu, Ndesu, Motorcycle Majini, Crow, Snake, Giant spider, Wesker ×3, Jill ×2, uEm6d, uEm6f, uEm71, uEma2.
- Way in: append the type's class definition (from a file that has it) to the layout file's XFS class table, then append a record copied from that file. The schema block must then be written, not copied.
- Evidence: `xfs-schema-check <Archive>` rebuilds every XFS schema block (header, class offsets, classes in order, property names once each in order of first use, no padding) from the parsed class list: 5,111 of 5,111 identical across all s*.arc of the Steam release. So a schema with an added class can be written in the game's own layout.
- Open: whether a class's nested object classes must also be added (check per class), and whether each type works in Mercenaries (story bosses rely on scripts; vehicles crashed in M17b). Each type needs an in-game test; untested types to be labelled, as in the Prop Catalogue.

## Custom maps in mods: the Allyson Encounter Night Terror mod (2026-12-11)
- Files (user download, not in git): s403.arc (88.7 MB, 631 entries, vs 334 in the game's), s403Sub.arc, CoreResource.arc, MerceResource/Merce2Resource/Extra1/Extra2/MerceResult04/Msg2Resource_e.arc and music. It replaces Ancient Ruins (s403).
- How it draws another map: s403.arc carries the town scenery of story stage s102 under its original paths (stage\s102\scr\scr00\*, 253 entries, plus s102 effects and lights), and the stage's own scheduler stage\s403\scr\s403_00 names those models by full path ("stage\s102\scr\scr00\s102_00_A" …). So the scenery list is the scheduler, not the folder name.
- Enemies: s403_em30 holds Wesker (uEm80), the Butcher (uEm97Butcher) and uEm27, with FSM motion "Motion_Allyson_fight". Warnings on load: three _IDf07_Ins files have an object whose declared size (193) differs from its content (199) — the mod's own tool wrote it; the editor reads it and would rewrite the correct size only if that file is edited. Many FSM spawn records name records that are not in the layouts (em65, em40, em30 #0 in some variants).

## Story maps (2026-12-11, story-scan)
- The game folder holds 78 story stage files besides the Mercenaries maps: s1xx (17), s2xx (8), s3xx (16), s5xx (9), s6xx (17), s7xx (7), s8xx (4), plus s101.arc, a 22-byte stub that is not an ARC.
- Every one opens with the Mercenaries code: same layout records (one "(root)" variant; s7xx also set00/set01), geometry loads, and a one-enemy move builds and verifies (`story-scan`). 56 hold placements. s601–s620 hold no layouts at all (scenery, FSM and events only); s600 has one object. Where chapter 5's placements live is not known yet.
- s800–s804 reuse the scenery of other maps (same triangle counts as s114, s104, s209).
- Which chapter each map belongs to is NOT confirmed: no source found that maps sNNN to chapter areas (web search 2026-12-11), so the editor lists them by id. The first digit grouping is an observation only.
- Some story maps have a "Player start" node (s100).
- In-game test M25 (pending): every enemy of s100–s119 at health 1, as one mod package.

Scan output:
```
s100: 12 layouts, Enemy=65 Object=12, variants (root), 1 groups, 33 models/226,700 tris, 136 warnings, BUILD OK (1 changed), 1601 ms
s101: FAILED TO OPEN ArcFormatException: Missing ARC\0 signature.
s102: 15 layouts, Enemy=30 Object=14 Item=13, variants (root), 0 groups, 20 models/293,995 tris, 62 warnings, BUILD OK (1 changed), 1450 ms
s103: 8 layouts, Enemy=2 Object=18 Item=6, variants (root), 0 groups, 7 models/130,241 tris, 24 warnings, BUILD OK (1 changed), 575 ms
s104: 15 layouts, Enemy=39 Object=18 Item=5, variants (root), 3 groups, 67 models/323,522 tris, 34 warnings, BUILD OK (1 changed), 1044 ms
s105: 17 layouts, Enemy=57 Object=12 Item=22, variants (root), 5 groups, 16 models/316,863 tris, 17 warnings, BUILD OK (1 changed), 1474 ms
s106: 5 layouts, Enemy=13 Object=11 Item=1, variants (root), 0 groups, 15 models/236,996 tris, 1 warnings, BUILD OK (1 changed), 1372 ms
s107: 14 layouts, Enemy=43 Object=5 Item=14, variants (root), 2 groups, 21 models/139,982 tris, 18 warnings, BUILD OK (1 changed), 1164 ms
s108: 14 layouts, Enemy=52 Object=13 Item=31, variants (root), 6 groups, 25 models/213,632 tris, 18 warnings, BUILD OK (1 changed), 1312 ms
s109: 15 layouts, Enemy=265 Object=19, variants (root), 3 groups, 6 models/307,992 tris, 72 warnings, BUILD OK (1 changed), 1582 ms
s111: 7 layouts, Enemy=83 Object=5 Item=2, variants (root), 2 groups, 15 models/219,938 tris, 0 warnings, BUILD OK (1 changed), 1450 ms
s113: 18 layouts, Enemy=56 Object=15 Item=22, variants (root), 4 groups, 27 models/330,288 tris, 14 warnings, BUILD OK (1 changed), 2366 ms
s114: 23 layouts, Enemy=172 Object=13 Item=29, variants (root), 10 groups, 40 models/191,267 tris, 195 warnings, BUILD OK (1 changed), 1362 ms
s115: 8 layouts, Enemy=10 Object=7 Item=11, variants (root), 0 groups, 31 models/189,898 tris, 12 warnings, BUILD OK (1 changed), 1393 ms
s116: 16 layouts, Enemy=75 Object=5 Item=10, variants (root), 2 groups, 38 models/238,422 tris, 32 warnings, BUILD OK (1 changed), 2206 ms
s117: 8 layouts, Enemy=14 Object=18 Item=4, variants (root), 0 groups, 53 models/198,776 tris, 10 warnings, BUILD OK (1 changed), 1153 ms
s118: 6 layouts, Enemy=5 Object=10 Item=7, variants (root), 0 groups, 21 models/140,763 tris, 0 warnings, BUILD OK (1 changed), 955 ms
s119: 9 layouts, Enemy=14 Object=8 Item=9, variants (root), 0 groups, 22 models/303,067 tris, 1 warnings, BUILD OK (1 changed), 1417 ms
s200: 21 layouts, Enemy=167 Object=18 Item=41, variants (root), 15 groups, 144 models/364,787 tris, 109 warnings, BUILD OK (1 changed), 1701 ms
s201: 14 layouts, Enemy=47 Object=10 Item=12, variants (root), 4 groups, 22 models/375,953 tris, 54 warnings, BUILD OK (1 changed), 1585 ms
s202: 11 layouts, Enemy=66 Object=14 Item=19, variants (root), 4 groups, 52 models/200,838 tris, 62 warnings, BUILD OK (1 changed), 1232 ms
s203: 12 layouts, Enemy=70 Object=12 Item=8, variants (root), 7 groups, 17 models/195,080 tris, 90 warnings, BUILD OK (1 changed), 1003 ms
s204: 20 layouts, Enemy=94 Object=29 Item=17, variants (root), 6 groups, 74 models/444,413 tris, 21 warnings, BUILD OK (1 changed), 1794 ms
s205: 3 layouts, Enemy=1 Object=1 Item=1, variants (root), 0 groups, 6 models/20,387 tris, 0 warnings, BUILD OK (1 changed), 350 ms
s207: 21 layouts, Enemy=39 Object=16 Item=5, variants (root), 1 groups, 56 models/358,267 tris, 22 warnings, BUILD OK (1 changed), 1497 ms
s209: 9 layouts, Enemy=33 Object=11 Item=3, variants (root), 4 groups, 17 models/226,473 tris, 64 warnings, BUILD OK (1 changed), 1329 ms
s300: 16 layouts, Enemy=88 Object=31 Item=29, variants (root), 12 groups, 17 models/287,922 tris, 77 warnings, BUILD OK (1 changed), 1763 ms
s301: 15 layouts, Enemy=92 Object=11 Item=15, variants (root), 11 groups, 4 models/202,519 tris, 54 warnings, BUILD OK (1 changed), 1676 ms
s302: 14 layouts, Enemy=78 Object=39 Item=23, variants (root), 15 groups, 14 models/283,355 tris, 111 warnings, BUILD OK (1 changed), 1989 ms
s303: 11 layouts, Enemy=39 Object=20 Item=17, variants (root), 0 groups, 11 models/381,379 tris, 18 warnings, BUILD OK (1 changed), 2307 ms
s304: 3 layouts, Enemy=1 Object=1 Item=10, variants (root), 0 groups, 19 models/417,187 tris, 14 warnings, BUILD OK (1 changed), 1213 ms
s305: 11 layouts, Enemy=30 Object=8 Item=17, variants (root), 2 groups, 18 models/322,382 tris, 33 warnings, BUILD OK (1 changed), 1379 ms
s307: 17 layouts, Enemy=54 Object=113 Item=15, variants (root), 1 groups, 60 models/378,799 tris, 25 warnings, BUILD OK (1 changed), 2796 ms
s308: 5 layouts, Enemy=1 Object=7 Item=26, variants (root), 0 groups, 21 models/170,919 tris, 45 warnings, BUILD OK (1 changed), 1116 ms
s309: 8 layouts, Enemy=5 Object=43 Item=11, variants (root), 0 groups, 25 models/248,936 tris, 18 warnings, BUILD OK (1 changed), 1554 ms
s310: 6 layouts, Enemy=32 Object=55 Item=4, variants (root), 2 groups, 10 models/341,110 tris, 5 warnings, BUILD OK (1 changed), 1316 ms
s311: 11 layouts, Enemy=31 Object=7 Item=11, variants (root), 4 groups, 16 models/215,797 tris, 27 warnings, BUILD OK (1 changed), 1257 ms
s312: 4 layouts, Object=2 Item=5, variants (root), 1 groups, 1 models/139,877 tris, 22 warnings, BUILD OK (1 changed), 859 ms
s313: 8 layouts, Enemy=44 Object=9 Item=8, variants (root), 3 groups, 1 models/99,318 tris, 15 warnings, BUILD OK (1 changed), 897 ms
s314: 13 layouts, Enemy=58 Object=47 Item=16, variants (root), 2 groups, 64 models/441,778 tris, 20 warnings, BUILD OK (1 changed), 4009 ms
s315: 10 layouts, Enemy=22 Object=10 Item=3, variants (root), 0 groups, 7 models/198,041 tris, 2 warnings, BUILD OK (1 changed), 692 ms
s316: 6 layouts, Enemy=11 Object=2 Item=6, variants (root), 1 groups, 3 models/91,239 tris, 1 warnings, BUILD OK (1 changed), 1161 ms
s500: 17 layouts, Enemy=70 Object=21 Item=20, variants (root), 9 groups, 108 models/371,594 tris, 52 warnings, BUILD OK (1 changed), 1529 ms
s501: 20 layouts, Enemy=46 Object=94 Item=24, variants (root), 1 groups, 20 models/374,294 tris, 22 warnings, BUILD OK (1 changed), 1365 ms
s503: 3 layouts, Object=2 Item=2, variants (root), 0 groups, 15 models/219,329 tris, 1 warnings, BUILD OK (1 changed), 987 ms
s504: 6 layouts, Enemy=12 Object=9 Item=17, variants (root), 0 groups, 13 models/272,042 tris, 8 warnings, BUILD OK (1 changed), 1251 ms
s505: 25 layouts, Enemy=184 Object=113 Item=31, variants (root), 17 groups, 26 models/179,511 tris, 131 warnings, BUILD OK (1 changed), 1347 ms
s506: 6 layouts, Enemy=1 Object=25 Item=8, variants (root), 0 groups, 23 models/115,243 tris, 0 warnings, BUILD OK (1 changed), 1093 ms
s508: 7 layouts, Enemy=5 Object=6 Item=6, variants (root), 0 groups, 9 models/82,513 tris, 44 warnings, BUILD OK (1 changed), 755 ms
s511: 5 layouts, Enemy=3 Object=4 Item=5, variants (root), 0 groups, 15 models/170,451 tris, 18 warnings, BUILD OK (1 changed), 2220 ms
s512: 1 layouts, Enemy=1, variants (root), 0 groups, 4 models/95,826 tris, 1 warnings, BUILD OK (1 changed), 534 ms
s600: 1 layouts, Object=1, variants (root), 0 groups, 15 models/195,661 tris, 0 warnings, BUILD OK (1 changed), 739 ms
s601: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 4 ms
s602: 0 layouts, , variants , 0 groups, 19 models/277,858 tris, 0 warnings, no entities, 737 ms
s606: 0 layouts, , variants , 0 groups, 18 models/179,290 tris, 0 warnings, no entities, 216 ms
s607: 0 layouts, , variants , 0 groups, 10 models/151,728 tris, 0 warnings, no entities, 259 ms
s609: 0 layouts, , variants , 0 groups, 7 models/51,792 tris, 0 warnings, no entities, 174 ms
s610: 0 layouts, , variants , 0 groups, 19 models/119,994 tris, 0 warnings, no entities, 293 ms
s611: 0 layouts, , variants , 0 groups, 1 models/300 tris, 0 warnings, no entities, 34 ms
s612: 0 layouts, , variants , 0 groups, 5 models/53,713 tris, 0 warnings, no entities, 213 ms
s613: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 5 ms
s614: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 3 ms
s615: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 4 ms
s616: 0 layouts, , variants , 0 groups, 9 models/67,930 tris, 0 warnings, no entities, 201 ms
s617: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 1834 ms
s618: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 3 ms
s619: 0 layouts, , variants , 0 groups, 19 models/120,652 tris, 0 warnings, no entities, 354 ms
s620: 0 layouts, , variants , 0 groups, 0 models/0 tris, 0 warnings, no entities, 4 ms
s700: 14 layouts, Object=18 Item=156 Enemy=42, variants (root),set00,set01, 0 groups, 34 models/353,757 tris, 248 warnings, BUILD OK (1 changed), 1655 ms
s701: 10 layouts, Object=22 Item=117 Enemy=26, variants (root),set00, 0 groups, 25 models/537,611 tris, 29 warnings, BUILD OK (1 changed), 2061 ms
s702: 34 layouts, Object=11 Item=65 Enemy=208, variants (root),set00,set01, 18 groups, 19 models/344,963 tris, 70 warnings, BUILD OK (1 changed), 1891 ms
s703: 49 layouts, Object=28 Item=157 Enemy=590, variants (root),set00,set01, 52 groups, 40 models/278,344 tris, 298 warnings, BUILD OK (1 changed), 2293 ms
s704: 20 layouts, Object=18 Item=75 Enemy=406, variants (root),set00,set01, 12 groups, 24 models/199,805 tris, 11 warnings, BUILD OK (1 changed), 1571 ms
s705: 10 layouts, Object=25 Item=87 Enemy=13, variants (root),set00, 0 groups, 13 models/255,351 tris, 25 warnings, BUILD OK (1 changed), 1386 ms
s706: 8 layouts, Object=4 Item=21 Enemy=5, variants (root),set00, 0 groups, 33 models/424,746 tris, 0 warnings, BUILD OK (1 changed), 2545 ms
s800: 8 layouts, Enemy=181 Object=8, variants (root), 2 groups, 40 models/191,267 tris, 0 warnings, BUILD OK (1 changed), 2352 ms
s801: 8 layouts, Enemy=139 Object=4, variants (root), 3 groups, 67 models/323,522 tris, 0 warnings, BUILD OK (1 changed), 1180 ms
s802: 6 layouts, Enemy=107 Object=4, variants (root), 2 groups, 17 models/226,473 tris, 0 warnings, BUILD OK (1 changed), 808 ms
s804: 3 layouts, Enemy=64, variants (root), 0 groups, 40 models/191,267 tris, 0 warnings, BUILD OK (1 changed), 1224 ms
```

## Story map names (2026-12-11)
Sources, all from the user's own game files (nothing copied into the repo):
- **Area names**: MsgResource.arc / Msg2Resource_e.arc `etc\message\mes_system_e` (MSG2). Text is stored as u16 pairs; the first u16 of each character is a glyph code: 0x1C space, 0x00+2n digit n, 0x38+2k for k-th letter of "A–Z a–z"; the second u16 is not needed to read the text (meaning unknown). Decoded with scratch scripts outside the repo. The save-screen area list (50 names, from "Civilian Checkpoint" to "Experimental Facility Passage") and the chapter-select list (first area of each of the 16 chapters) come from here. Msg2 adds "Lost in Nightmares / The Spencer Estate" and "Desperate Escape / Dock Area". mes_stage7_e holds the text of both DLC episodes (Spencer, Josh), so s7xx = the DLC episodes.
- **Order and pictures**: MenuResource.arc `id\jpn\menu\top07` (XFS layout) has one sprite per map id in play order (s100 s115 s116 s114 s102 s117 s103 s118 s104 s113 s105 s106 s119 s107 s108 s109 s111 s200 s202 s201 s207 s203 s209 s204 s205 s313 s300 s301 s302 s303 s312 s305 s304 s310 s307 s316 s308 s314 s315 s311 s309 s500 s501 s503 s504 s511 s512 s502 s505 s506 s508 s610), each with mprTexture (tm101/tm102/tm116/tm117, DXT5 1024²) and mImageRect (left, top, right, bottom; 341×191 pictures). The editor cuts these pictures at run time.
- **Checks**: shared textures with the Mercenaries maps (Public Assembly s400 ↔ s114 97%, Mines s401 ↔ s107 79%, Village s402 ↔ s202 82%, Ancient Ruins s403 ↔ s302 77%, Missile Area s405 ↔ s307 80% / s314 78%, Ship Deck s406 ↔ s500 84%, Experimental Facility s404 ↔ s304/s315 34%); bosses and objects per map (`story-units`): Uroboros in s103, Popokarimu s108, 222 motorcycle Majini s109, Ndesu s111, Wesker+Jill s309, Uroboros Aheri s511/s512, Wesker final form s508; and the game's own pictures (contact sheet checked by eye).
- The two lists do not pair one-to-one: s205 (one boss and a boat; the picture shows the boss at sea) and s308 (Uroboros Mkono) are boss arenas with no area name; the names after s309 are assigned by content and picture. Labels backed by such evidence are "confirmed"; the rest follow the game's order and are marked "(likely)" in the editor. Catalogue: src/RE5Editor.Core/Game/StoryCatalog.cs.
- s6xx (17 files): no placements; cutscene scenery. s800–s804 are built on story scenery (s114, s104, s209); their mode is not confirmed.

## Mercenaries map pictures (2026-12-11)
MerceResource.arc holds `id\jpn\merce\merce_01_360_NOMIP_BM` … `merce_08_360_NOMIP_BM`, eight 1024×512 textures, each a wide picture of one map between black bands (about 18% above and below). Decoded with the CLI `tex-bmp` (output kept outside the repo) and compared by eye with each map in the editor: 01 Public Assembly (s400), 02 The Mines (s401), 03 The Village (s402), 04 Ancient Ruins (s403), 05 Experimental Facility (s404), 06 Missile Area (s405), 07 Ship Deck (s406), 08 Prison (s407), the game's own stage-select order. `merce_09` is the character group picture, `merce_00` a 640×256 sheet. Confidence: high for the picture ↔ map pairing (scenery matches); the layout file that places them (`id\jpn\merce\merce_04`, type 0x60DD1B16) was not decoded. The editor reads them from the user's game at run time; nothing is stored.

## BSAA medal (2026-12-11)
MenuResource.arc `id\jpn\buki\buki06_360_NOMIP_BM` (320×320 DXT5) holds the gold BSAA "West Africa" medal in its top-left area, with shop text below and a glow on the right. TitleResource/MenuResource `tm200` hold a flat dark BSAA globe. The editor reads the medal from the player's own game at run time for the window/taskbar icon and the welcome screen (user request: BSAA emblem as the logo, without shipping game art); the .exe keeps its own original icon. Found while decoding: `DxtDecoder` used `stackalloc` inside the block loop for DXT5 alpha, which overflowed the stack on large DXT5 textures; moved out of the loop.

## Plaga type on Majini (2026-12-12, field-scan, not yet tested in game)
- `mPlagaType` exists on cSetInfoEm10-class Majini (uEm10–uEm14, uEm21, uEm23, uEm24, uEm92). Values across the 8 Mercenaries maps, all modes: uEm10 0×3433 1×1036 2×16; uEm11 0×84 1×80 2×1; uEm12 0×1409 1×260 2×47 4×58; uEm14 0×518 1×14 2×44; uEm13/uEm23/uEm24 only 0.
- Likely meaning: which plaga (if any) bursts from the head when the Majini is hurt (0 = none). Which number is Cephalo, Duvalia or the third kind is **not known**; needs an in-game test (set every Majini on s400 to one value, play, note what comes out). Editable today as a raw field in Advanced Mode.

