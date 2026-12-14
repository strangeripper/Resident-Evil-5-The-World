# How story maps bring in their enemies

Survey of every story map (s1xx–s5xx), 2026-12-13. Source: the game's own files on the test PC, read with
`RE5Editor.Cli story-triggers` and `fsm-actions` (clean copies used for s114, s116, s119, s312; s200 and s203 are
the user's edited copies, whose editor-made boxes are left out of the counts). s101 is not a map archive.
Confidence: the file structure is read directly (high); what each condition number means is inferred from
names and use (marked "likely").

## The pieces

- **Enemy files** (`sXXX_emNN`, rLayout): a list of enemy records (type, position, health, look). A file does
  nothing on its own.
- **Scripts** (rAIFSM state machines in `soft\fsm\`): an enemy appears only when a script runs the
  `EnemySet` action on a list naming `(file number, record number)`. Crowds use `EnemyAdd`, which tops up from
  a stock list (keep/add/min counts, often random).
- **Trigger tables** (`sXXX_fsm` and others, type 0x65B275E5): boxes on the map. A box can either *start a
  script by name* (task 6, boot 3, detect 16, the name in `Arg.mFSMList`), or just *be a numbered area* that
  scripts test themselves with the `AreaHit` action (box task 6 / number N; sets a free flag while the
  player is inside).

## The ways enemies come in

Counts are scripts that list enemies, over all 50 maps (430 scripts; the user's own editor boxes left out).

1. **Always-loaded script waiting for a scene number** (84): scripts in `fsm\fix\` start with the map and
   sit in a first state until the game reaches a scene number (`SceNo = 1320` etc., the story beats: a
   cutscene ending, a door, a section). Then they set their list. Example: s114 `1320`, the execution crowd.
2. **Script with its own checks, no box** (52): the path to `EnemySet` goes through story flags (`RSF`, likely
   "story progress flags", 18), "previous step done" (condition 18, likely "actions finished", 11), area
   checks (condition 16, likely the result of `AreaHit`, 13), free flags, object flags and counters.
   Example: s200 `EmSet_village`: area 16 + flag checks, a camera, then sets.
3. **Set as soon as the script runs, no box** (27): first state already sets enemies; started with the map or
   by another script.
4. **Crowd groups** (90: 69 waiting for a scene number, 21 started by a box): `fsm\em_add\` and other
   scripts with keep/add/min counts. They bring stock enemies in over time, often at random, and can stop
   before using the whole list.
5. **Box starts a one-step script** (28): a box (task 6 / boot 3) names a script whose first state is
   `EnemySet, Finish`. Example: s119 em01–em03. **This is what the editor copies.**
6. **Box starts a longer script** (66): the box starts a script that still waits (mostly condition 18, then
   scene numbers, story flags) before setting.
7. **Not classified** (83): scripts that list enemies but where the survey found no state that sets them
   (mostly `EnemyCheck` / `EnemyKill` lists: counting or removing enemies, not bringing them in).

Other facts:
- 14 enemy files are listed by no script at all (left-over or used by cutscenes).
- s312 (5-1 Underground Garden) and s503 (6-2 Main Deck) have no enemies on purpose: s312's two enemy
  scripts begin in their `finish` state and point at files the game does not ship (cut content).
- Actions found in enemy scripts: EnemySet 698, EnemyCheck 574, FreeIns 463, AreaHit 450, Finish 349,
  Flag 276, Camera 204, EnemyAdd 141, SceNo 104, BattleBGM 100, EnemyKill 51, and others.

## What this means for adding enemies

The editor's method (a script of its own, started by its own box, which sets the enemies at once) is way 5.
In game it **works on 1-1 Public Assembly and 2-2 Train Station** (user tests, 2026-12-13), and **did not on
3-1 Marshlands or 5-1 Underground Garden**. Neither of those maps starts any enemy from a box: all their
enemies come from always-loaded scripts (ways 1–4, crowds by scene number). The likely rule, still to be proven: **a map only acts
on boxes that start scripts if it uses them itself.**

The table marks every map:
- 28 maps start enemies from a box themselves (ways 4–6), so the editor's method is expected to work there.
- 21 maps never start enemies from a box, so it is untested and may not work. The way to cover these is
  likely the game's own way 2: a script of the editor's own **in `fsm\fix\`** whose first state runs
  `AreaHit` on the editor's box (as a numbered area) and moves on to `EnemySet` when the flag is set.
  This needs an in-game test on 3-1 before it goes into the editor.

## Every map

| Chapter | Map | Enemy files / records | Enemy scripts | Always-loaded (fix) | Started by a trigger box | Crowd groups | Waits on scene no. / story flag / free flag | Editor's method |
|---|---|---|---|---|---|---|---|---|
| 1-1 | s100 Civilian Checkpoint | 10 / 65 | 12 | 3 | 1 | 1 | 6 / 2 / 1 | map uses the same kind of box: expected to work |
| 1-1 | s114 Public Assembly | 14 / 172 | 10 | 5 | 5 | 7 | 6 / 0 / 0 | **works in game** (tested) |
| 1-1 | s115 Back Alley | 3 / 10 | 5 | 4 | 0 | 0 | 4 / 1 / 1 | map never starts enemies from a box: untested, may not work |
| 1-1 | s116 Back Alley | 9 / 75 | 7 (+1 off) | 5 | 1 | 2 | 15 / 3 / 10 | map uses the same kind of box: expected to work |
| 1-2 | s102 Urban District | 6 / 30 | 8 | 4 | 2 | 0 | 2 / 1 / 2 | map uses the same kind of box: expected to work |
| 1-2 | s103 Furnace Facility | 1 / 2 | 6 | 5 | 0 | 0 | 1 / 1 / 1 | map never starts enemies from a box: untested, may not work |
| 1-2 | s117 Abandoned Building | 2 / 14 | 3 | 1 | 1 | 0 | 1 / 0 / 1 | map uses the same kind of box: expected to work |
| 2-1 | s104 The Bridge | 7 / 39 | 11 | 7 | 3 | 3 | 7 / 0 / 0 | map uses the same kind of box: expected to work |
| 2-1 | s105 Shanty Town | 8 / 57 | 15 | 11 | 3 | 5 | 5 / 0 / 0 | map uses the same kind of box: expected to work |
| 2-1 | s113 The Port | 9 / 56 | 10 | 9 | 1 | 4 | 12 / 19 / 4 | map uses the same kind of box: expected to work |
| 2-1 | s118 Storage Facility | 1 / 5 | 1 | 1 | 0 | 0 | 1 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 2-2 | s106 Train Yard | 1 / 13 | 1 | 0 | 1 | 0 | 0 / 0 / 0 | map uses the same kind of box: expected to work |
| 2-2 | s107 The Mines | 9 / 43 | 18 | 12 | 6 | 2 | 9 / 0 / 0 | map uses the same kind of box: expected to work |
| 2-2 | s108 Mining Area | 9 / 52 | 13 | 10 | 0 | 6 | 8 / 0 / 1 | map never starts enemies from a box: untested, may not work |
| 2-2 | s119 Train Station | 4 / 14 | 3 | 0 | 3 | 0 | 0 / 0 / 0 | **works in game** (tested) |
| 2-3 | s109 Savanna | 12 / 265 | 35 | 0 | 31 | 3 | 20 / 255 / 0 | map uses the same kind of box: expected to work |
| 2-3 | s111 The Port (Night) | 3 / 83 | 4 | 4 | 0 | 2 | 1 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 3-1 | s200 Marshlands | 16 / 168 | 8 | 6 | 0 | 3 | 5 / 12 / 6 | map never starts enemies from a box: untested, may not work |
| 3-1 | s202 Village | 8 / 66 | 11 | 5 | 1 | 3 | 7 / 3 / 1 | map uses the same kind of box: expected to work |
| 3-2 | s201 Execution Ground | 8 / 47 | 12 | 4 | 1 | 2 | 13 / 5 / 3 | map uses the same kind of box: expected to work |
| 3-3 | s203 Oil Field: Control Facility | 9 / 73 | 5 | 4 | 1 | 3 | 5 / 0 / 1 | map uses the same kind of box: expected to work |
| 3-3 | s204 Patrol Boat | 12 / 94 | 21 | 13 | 5 | 4 | 5 / 6 / 0 | map uses the same kind of box: expected to work |
| 3-3 | s205 Oil Field: Dock | 1 / 1 | 3 | 3 | 0 | 0 | 0 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 3-3 | s207 Oil Field: Refinery | 10 / 39 | 11 | 11 | 0 | 1 | 2 / 2 / 1 | map never starts enemies from a box: untested, may not work |
| 3-3 | s209 Oil Field: Drilling Facilities | 5 / 33 | 3 | 2 | 0 | 2 | 5 / 0 / 1 | map never starts enemies from a box: untested, may not work |
| 4-1 | s300 Ancient Village | 10 / 88 | 6 (+1 off) | 2 | 0 | 3 | 14 / 1 / 3 | map never starts enemies from a box: untested, may not work |
| 4-1 | s301 Labyrinth | 9 / 92 | 9 | 7 | 0 | 3 | 23 / 0 / 5 | map never starts enemies from a box: untested, may not work |
| 4-1 | s313 Caves | 3 / 44 | 3 | 2 | 1 | 2 | 8 / 1 / 7 | map uses the same kind of box: expected to work |
| 4-2 | s302 Worship Area | 7 / 78 | 9 | 7 | 0 | 6 | 7 / 15 / 7 | map never starts enemies from a box: untested, may not work |
| 4-2 | s303 Pyramid | 4 / 39 | 3 | 2 | 1 | 0 | 2 / 2 / 0 | map uses the same kind of box: expected to work |
| 5-1 | s305 Progenitor Virus House | 6 / 30 | 8 | 8 | 0 | 2 | 6 / 1 / 0 | map never starts enemies from a box: untested, may not work |
| 5-1 | s312 Underground Garden | 0 / 0 | 0 (+2 off) | 0 | 0 | 0 | 0 / 0 / 0 | nothing to join (enemy scripts switched off in the game data) |
| 5-2 | s304 Experimental Facility | 1 / 1 | 2 | 2 | 0 | 0 | 1 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 5-2 | s307 Missile Area 1st Floor | 5 / 54 | 19 | 3 | 6 | 1 | 6 / 14 / 10 | map uses the same kind of box: expected to work |
| 5-2 | s310 Power Station | 2 / 32 | 11 | 3 | 7 | 2 | 3 / 2 / 5 | map uses the same kind of box: expected to work |
| 5-3 | s308 Experimental Facility Passage | 1 / 1 | 2 | 2 | 0 | 0 | 1 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 5-3 | s309 Monarch Room | 3 / 5 | 14 | 9 | 0 | 0 | 4 / 1 / 0 | map never starts enemies from a box: untested, may not work |
| 5-3 | s311 Monarch Room Entrance | 5 / 31 | 7 | 5 | 2 | 3 | 3 / 2 / 2 | map uses the same kind of box: expected to work |
| 5-3 | s314 Missile Area 2nd Floor | 8 / 58 | 11 | 7 | 4 | 2 | 9 / 26 / 13 | map uses the same kind of box: expected to work |
| 5-3 | s315 Moving Platform | 6 / 22 | 8 | 6 | 0 | 0 | 5 / 1 / 0 | map never starts enemies from a box: untested, may not work |
| 5-3 | s316 Uroboros Research Facility | 3 / 11 | 3 | 1 | 2 | 1 | 0 / 0 / 0 | map uses the same kind of box: expected to work |
| 6-1 | s500 Ship Deck | 10 / 70 | 26 | 10 | 8 | 6 | 22 / 21 / 14 | map uses the same kind of box: expected to work |
| 6-1 | s501 Ship Hold | 10 / 46 | 17 | 4 | 10 | 1 | 12 / 23 / 5 | map uses the same kind of box: expected to work |
| 6-2 | s503 Main Deck | 0 / 0 | 0 | 0 | 0 | 0 | 0 / 0 / 0 | no enemies |
| 6-2 | s504 Bridge | 1 / 12 | 1 | 0 | 1 | 0 | 0 / 0 / 0 | map uses the same kind of box: expected to work |
| 6-2 | s511 Bridge Deck | 1 / 3 | 4 | 4 | 0 | 0 | 2 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 6-2 | s512 Bridge | 1 / 1 | 1 | 1 | 0 | 0 | 1 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 6-3 | s505 Hangar | 16 / 184 | 13 | 6 | 1 | 4 | 6 / 0 / 3 | map uses the same kind of box: expected to work |
| 6-3 | s506 Inside the Bomber | 1 / 1 | 1 | 0 | 0 | 0 | 0 / 0 / 0 | map never starts enemies from a box: untested, may not work |
| 6-3 | s508 Volcano | 3 / 5 | 12 | 10 | 2 | 0 | 2 / 0 / 0 | map uses the same kind of box: expected to work |

## Other kinds on story maps (2026-12-14, `story-kinds`)

- Items (`sXXX_Item`) and props (`sXXX_IDfNN_Ins`) are not brought in by scripts. Script references of type 3 and 4
  (mUnitList of On/Off and Demo actions, e.g. s114 `OM_KILL`, `Demo_set`) only switch existing records on or off.
  So copies added to those files are likely there from the start, as in Mercenaries (M16, M17a). Not yet tested on a
  story map in game.
- What the editor can add on each story map (49–51 enemy types, 257 item types, 73 prop types where possible):
  - no enemies: s111, s205, s315, s504, s506, s512 (no trigger table);
  - no items: s100, s109, s512 (no item record to copy);
  - no props: s304, s310, s316, s511, s512 (no prop record to copy).
- Correction: s202 (3-1 Village) does start enemies from a walk-in box (StartsEnemiesFromBoxes), so the editor uses
  box mode there; the earlier table counted it as "never".

## Maps where adding stays off (2026-12-14, user decision after M33–M36)

The game ignored every way tried to bring a kind of thing onto a map that has none of it: a new layout file (s100_Item,
s312_em90, s312_em00) and items inside a prop file the map does load (s100_IDf00_Ins). So the editor keeps adding off
where the map has no record of that kind to copy, or no trigger table for enemies.
