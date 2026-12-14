# Testing

## Automated (`dotnet test tests/RE5Editor.Tests`) — 37 passing
Synthetic fixtures only (`Fixtures.LayoutXfs`, in-memory ARCs): type hash; ARC write/read, byte-identical preserving rebuild, integrity diff, truncated/out-of-range/corrupt zlib rejection, unsafe paths; XFS round trip, minimal-byte edits, string resize, record duplication/renumbering, truncation/size/trailing-byte rejection; stage ids/transforms, undo/redo exactness, NaN refusal, project save→reopen→apply, fingerprint mismatch, schema migration, ModBuilder single-entry change + game-dir refusal, validator bounds rule.
Optional game tests (`GameIntegrationTests`, skip silently without the install): s400 byte-identical rebuild, all s400 XFS round-trip, landmark checks, geometry decode.

## Verification status
| Item | Status |
|---|---|
| Archive rebuild identical | Verified (automated + local) |
| Modified build integrity (only intended bytes differ) | Verified — 443 entries identical, 1 modified, 11 bytes at 0xC5B–0xC66 |
| Viewport alignment of entities to geometry | Verified visually |
| Game loads modified archive | **Verified in game** 2026-12-09 (user, M1 + M2) |
| Enemy appears at new position in game | **Verified in game** 2026-12-09 — M2: ten start enemies clustered at the barrels as built |
| Restore original | **Verified** 2026-12-09 — user restored backup; installed s400.arc SHA-256 matches original (BF9D1808…) |

## Manual test M1 — move one Mercenaries enemy (s400)
- **Output:** `<work>\out\move-test\nativePC_MT\Image\Archive\s400.arc` (SHA-256 8271F0D0…4D64EF0).
- **Change:** merce em00 #1 moved from the rooftop (1260.8, 350, −858.0) to (958.5, 53.3, 1063.5), 150 units beside em00 #0 at the central barrels.
- **Backup:** copy `…\Resident Evil 5\nativePC_MT\Image\Archive\s400.arc` somewhere safe (or use the editor's *Install Build into Game*, which backs up automatically).
- **Install:** copy the output file over the game's `s400.arc`.
- **Launch:** The Mercenaries (not Reunion) → Public Assembly → solo.
- **Expected:** at match start, two Majini stand together by the central barrels; none on the rooftop where one normally waits.
- **Failure indicators:** crash or endless load on the stage; no visible change (then the variant is not `merce`); enemy floating or under the floor.
- **Restore:** copy the backup back (or *Build → Restore Original Archive*). Steam *Verify integrity* also restores it.

## Manual test M2 — cluster all start enemies (s400) — PASSED 2026-12-09
- **Output:** `<work>\out\cluster-test\nativePC_MT\Image\Archive\s400.arc` (SHA-256 2FEA9A19…3D89C9), built by `RE5Editor.Cli cluster-test` from a byte-identical copy of the original.
- **Change:** merce em00 #1–#9, #11 (10 enemies; chicken #10 untouched) placed on a 300-unit ring around em00 #0, ground-snapped. One resource modified, 443 identical.
- **Observed (user):** crowd of enemies at the central barrel area at match start. Confirms mPosition edits in `stage\s400\soft\merce\s400_em00` drive standard Mercenaries start spawns, and that `merce` = standard Mercenaries.
- Install/restore as M1. Pristine fallback copy: `<work>\rebuild\s400.arc` (SHA BF9D1808…39EA2).

## Manual test M3 — encounter edits (s400, merce)
- **Output:** `<work>\out\encounter-test\nativePC_MT\Image\Archive\s400.arc` (SHA-256 C0BCAC5E…065CE7), `RE5Editor.Cli encounter-test`, from the pristine copy. 3 resources modified (em00, Item, StartEmSet), 441 identical; all 7 edited entities verified after reopening.
- **Changes:** em00 #0 (barrels) uEm10 → uEm21 (megaphone majini); four copies of em00 #0 placed in a 250-unit ring around it, each added to StartEmSet (15 start spawns instead of 12); em00 #1 (rooftop) removed from StartEmSet; first hand grenade (s400_Item #0, normally at (-630, 108, -753)) moved 150 units from the barrels.
- **Expected:** at match start, a megaphone majini plus four town majini at the barrels, a hand grenade pickup lying beside them, nobody on the rooftop.
- **Failure indicators:** crash/hang on load; fewer than 5 enemies at the barrels (engine start cap?); megaphone majini missing or a normal majini instead (type change ignored); rooftop majini present (removal ignored); grenade still in its old place.
- **Install/restore:** as M1/M2; pristine copy at `<work>
ebuild\s400.arc`.

### M3 result (user, 2026-12-09) and M3b
- Observed: enemies clustered at the barrels including the converted one, which was **headless**; the hand grenade was at its new place but **without the usual pickup glow**; a megaphone majini with glasses on a rooftop (that is original em00 #8, uEm21 at y=455, not the removed #1).
- Cause of headless enemy: only mUnitClass was changed. uEm10 records use mMontageNo 0xFFFFFFFF while uEm21 uses 0; mLife, mArmId, mAttribute, mIsFindPL also differ. Fix: type change now copies every non-placement field from an original record of the new type.
- M3b output: `<work>\out\encounter-test2
ativePC_MT\Image\Archive\s400.arc` (SHA-256 FF429B4A…D40AAC7), same edits with the fix.
- Grenade glow: unresolved. The original coordinates appear nowhere else in the archive (only mPosition and mItemSet.Pos), so no separate effect placement was missed.

### M3b result (user) and M4 — health
- M3b: converted megaphone majini looks right; grenade can be picked up (still no glow — open question). User blew its head off with one shot. Build data shows mLife 1400, identical to the original uEm21 record, so the type data was copied; a one-shot head pop is probably a critical headshot (community knowledge, not verified here).
- M4 output: `<work>\out\hp-test\nativePC_MT\Image\Archive\s400.arc` (SHA-256 A586075E…ADBCE5E), `encounter-test --hp`: as M3b, plus megaphone majini mLife 20000 and the four copies mLife 1.
- Expected: the megaphone majini survives many body shots; each of the four copies dies from one body shot. Aim at the body (headshots can be critical).

## Manual test M5 — spawn group "max enemies at once" (s400, merce) — PASSED 2026-12-09
- Result (user): "a ton of zombies coming at me at the start of the match". mKeepEmNum controls how many enemies are on the map at once.
- Purpose: confirm that mKeepEmNum controls how many enemies are on the map at once.
- Build: `RE5Editor.Cli spawn-test <work>\rebuild\s400.arc <work>\out\spawn-test 30` (from the pristine copy). All five merce spawn groups: max at once 12 → 30; nothing else changed. Output `<work>\out\spawn-test\nativePC_MT\Image\Archive\s400.arc`, SHA-256 E0B3E62E…C315AA6C, BUILD VERIFIED (5 groups re-read).
- Install: restore the original s400.arc first (editor: *Build → Restore Original Archive*, or copy `<work>\rebuild\s400.arc`), then copy the M5 file over `…\Resident Evil 5\nativePC_MT\Image\Archive\s400.arc`.
- Play Mercenaries → Public Assembly (normal, not No Mercy). Kill the first wave, then watch for 2–3 minutes.
- Expected: clearly more majini at once than usual (up to about 30 instead of about 12); they keep coming in pairs.
- Failure indicators: no difference (field means something else), crash or freeze (engine limit), stage does not load.
- Restore: copy `<work>\rebuild\s400.arc` back (SHA-256 BF9D1808…39EA2).

## Manual test M6 — extra time bonuses and items (s400, merce) — PASSED 2026-12-09
- Result (user): copies show up, copied time bonuses give their set value, both items of a pair can be picked up (shared SetLotNo/SetNo is harmless).
- Purpose: confirm that copied items/objects appear and work, and that mLife on a time bonus (uOm0100) is its seconds.
- Build: `RE5Editor.Cli item-test <work>\rebuild\s400.arc <work>\out\item-test`. Copies 1 m (+100 X) from each original: all 8 time bonuses (copies set to 90 s; originals are 30 or 60 s), both uIt0301 items and all 4 uIt0608 hourglass items. 14 added records, BUILD VERIFIED, SHA-256 4303BFCD…F42E0269.
- Install: copy `<work>\out\item-test\nativePC_MT\Image\Archive\s400.arc` over the game's s400.arc. Play Mercenaries → Public Assembly (normal).
- Expected: every time bonus and those items now come in pairs about a metre apart. Breaking a copied time bonus adds 90 seconds; its original still adds 30/60. Both of each item pair can be picked up.
- Failure indicators: copies missing (records ignored), picking one item of a pair removes the other (SetLotNo/SetNo shared — copies keep the original values), wrong seconds (mLife is not the bonus), crash.
- Restore: copy `<work>\rebuild\s400.arc` back.

## Manual test M7 — spawn group activation areas (s400, merce) — PASSED 2026-12-09
- Result (user): "after killing a few majini they surely stopped coming". The task-6 boxes in `*_fsm` decide where the EmSetArea spawn groups run.
- Purpose: confirm that the task-6 boxes in `s400_fsm` decide where the EmSetArea spawn groups run.
- Build: `RE5Editor.Cli area-test <work>\rebuild\s400.arc <work>\m7 merce EmSetArea0,EmSetArea1`. Both activation boxes shrunk to 200 × 200 units at their far corner (centres (2400, 900) and (2400, 3400)); nothing else changed. BUILD VERIFIED (2 areas re-read), SHA-256 D497E8E3…227584E2B.
- Install: copy the built s400.arc over the game's s400.arc (the app's *Install Build into Game* backs up first). Play Mercenaries → Public Assembly (normal).
- Expected if the reading is right: the 12 starting majini appear as usual, but once they are dead no more enemies come (or almost none), since no player stands inside either tiny box.
- Expected if wrong: enemies keep coming as normal, so the boxes mean something else (the edit is then harmless).
- Failure indicators: crash or stage does not load.
- Restore: copy `<work>\rebuild\s400.arc` back (SHA-256 BF9D1808…39EA2).

## Manual test M8 — boss kill thresholds (s400, merce) — PASSED 2026-12-09
- Result (user): the first Executioner appeared after a few kills; the second and third each appeared only after the previous one was killed. Confirms EnemyKillNum ≥ N and the AND with the "previous boss dead" flag.
- Purpose: confirm that the EnemyKillNum constants in BossEmSet decide after how many kills each boss appears.
- Build: `RE5Editor.Cli kill-test <work>\rebuild\s400.arc <work>\m8 BossEmSet 3,6,9` (Boss1 20 → 3, Boss2 50 → 6, Boss3 70 → 9 kills; 3 bytes changed). BUILD VERIFIED, SHA-256 9D428094…CB05A323.
- Install: copy `<work>\m8\nativePC_MT\Image\Archive\s400.arc` over the game's s400.arc. Play Mercenaries → Public Assembly (normal).
- Expected: the Executioner (chainsaw-axe majini) appears after about 3 kills instead of 20. The next one only comes after the previous one is dead and you are past 6, then 9 kills.
- Expected if wrong: the first Executioner still waits until 20 kills.
- Restore: copy `<work>\rebuild\s400.arc` back.

## Manual test M9 — seeded remix (s400, merce) — SUPERSEDED by M10 (same edits plus more, passed)
- Build: `RE5Editor.Cli remix-test <work>\rebuild\s400.arc <work>\remix 42 swap=0.5 move=800 boss=0.3` → 72 type swaps, 144 moves on the navmesh, Boss2 at 47 and Boss3 at 85 kills. BUILD VERIFIED, SHA-256 BAF8FA16…0CE7B4F17.
- Install: copy `<work>\remix\nativePC_MT\Image\Archive\s400.arc` over the game's s400.arc. Play Mercenaries → Public Assembly.
- Expected: a different mix of majini in different places than usual; the match runs normally (no crash, no enemies stuck in walls or falling through the floor).
- Restore: copy `<work>\rebuild\s400.arc` back.

## Manual test M10 — randomizer-style remix (s400, merce) — PASSED 2026-12-09
- Result (user): "seems to be working fine": the remixed map with bosses at the start, doubled enemies and higher max-at-once loaded and played. Confirms boss copies in StartEmSet, ~30 start enemies and max at once 24.
- Build: `RE5Editor.Cli remix-test <work>\rebuild\s400.arc <work>\remix2 2026 swap=0.3 move=600 extra=1 startbosses=2 keep=2` → 2 Executioners added to StartEmSet, 147 extra enemies (30 at the start), max at once ×2 (24) in 5 groups, 47 type swaps, 147 moves. BUILD VERIFIED, SHA-256 DC3AD14B…EAE49E8E. Also run through the app (`--capture s400 … --remix-run`): 150 → 299 enemies, undo back to 150 and 0 modified.
- Install: copy `<work>\remix2\nativePC_MT\Image\Archive\s400.arc` over the game's s400.arc. Play Mercenaries → Public Assembly.
- Expected: two Executioners and about 30 majini near the start; far more enemies at once than usual.
- Watch for: crash or freeze on load (start table too big or boss in start table not allowed), Executioners missing (boss in StartEmSet ignored).
- Restore: copy `<work>\rebuild\s400.arc` back.

## Manual test M11 — player start positions (s400) — PASSED 2026-12-09
- Result (user): "I started in the middle with the barrels in Public Assembly". Confirms CoreResource 0x671F21DA Pos = player start. Which of the 8 entries a given start uses is still unknown (all 8 were moved).
- Build: `RE5Editor.Cli start-test <work>\rebuild\CoreResource.arc <work>\start s400 808.5 52.8 1063.5` (all 8 s400 start entries moved to the barrels area where M3 placed enemies). BUILD VERIFIED: 1 of 168 entries modified. Output SHA-256 821C732E…; pristine copy SHA-256 6221ECCB… saved as `<work>\rebuild\CoreResource.arc`.
- Install: copy `<work>\start\nativePC_MT\Image\Archive\CoreResource.arc` over the game's CoreResource.arc (same folder as s400.arc). Play Mercenaries → Public Assembly with any character.
- Expected if right: the player starts at the barrels (the open area with the barrels, where the clustered majini stood in M3), facing the usual direction for that character.
- Restore: copy `<work>\rebuild\CoreResource.arc` back. Important: CoreResource.arc is used by every stage.

## Manual test M12 — Reunion encounter (s401Sub.arc, mercedc) — PASSED 2026-12-10
- Result (user): "when the game starts it seems that 3 zombies die right away". The moved Reunion start enemies were there at the start, so the game uses `mercedc` in sNNNSub.arc for Reunion. Cause of the three deaths, checked with `nav-audit` (NAV_DETAIL=em00) on the installed file: ring points #4, #5 and #6 were not on the navmesh and the nearest floor was about 255 units lower (a drop); those three fell. The test tool placed the ring with ground height only. `cluster-test` now pulls each point back towards the anchor until it is on the navmesh; the editor already warns about this (W005).
- Follow-up build (all 10 on the navmesh): `<work>\m12\nativePC_MT\Image\Archive\s401Sub.arc`, SHA-256 6C033418…E1D53136E3, built from the pristine Sub.
- Purpose: confirm the `mercedc` data in `s401Sub.arc` is what the game uses for Reunion, and that an edited Sub file loads.
- Build: `RE5Editor.Cli cluster-test <game>\s401.arc s401 <work>\m12 mercedc` → the 10 Reunion start enemies of s401_em00 (9 majini and one uEm30) ringed 300 units around start enemy #0. Main s401.arc unchanged (identical); s401Sub.arc: 1 of 20 entries replaced. BUILD VERIFIED, Sub SHA-256 8CC310D1…BFC176D675. Pristine Sub saved as `<work>\rebuild\s401Sub.arc`.
- Install: copy `<work>\m12\nativePC_MT\Image\Archive\s401Sub.arc` over the game's s401Sub.arc. Play Mercenaries **Reunion** → the s401 map (Mines).
- Expected if right: at the start, about ten enemies stand together in a ring near the start area. Normal (non-Reunion) Mercenaries on the same map is unchanged.
- Restore: copy `<work>\rebuild\s401Sub.arc` back.

## Manual test M12b — six bosses at the start of Reunion (s401Sub.arc) — PASSED 2026-12-10
- Result (user): "these bosses jumped me right off the gate". Confirms Reunion = mercedc in sNNNSub.arc, boss copies in the Reunion StartEmSet work, and an edited Sub file loads.
- Rule from the user (2026-12-10): test builds must show something impossible in the unmodded game.
- Build: `RE5Editor.Cli remix-test <work>\m12src\s401.arc <work>\m12b 12 variant=mercedc swap=0 startbosses=6 extra=0` (m12src = game s401.arc + pristine s401Sub.arc) → 6 copies of the map's boss (uEm34) added to the Reunion StartEmSet; everything else unchanged. All 157 Reunion enemies on the navmesh. BUILD VERIFIED, Sub SHA-256 A8514F91…DA54167386; main s401.arc identical.
- Install: copy `<work>\m12b\nativePC_MT\Image\Archive\s401Sub.arc` over the game's s401Sub.arc. Play Mercenaries **Reunion** on Mines.
- Expected: six bosses already on the map in the first seconds. Normal Mercenaries on Mines unchanged.
- Restore: copy `<work>\rebuild\s401Sub.arc` back.

## Manual test M13 — enemy skins: a crowd of identical clones (s400, merce) — PASSED 2026-12-10
- Result (user): "the zombies did show up all looking the same". Confirms mMontageNo selects the MTG skin and catalogue-added enemies appear at the start.
- Purpose: confirm that mMontageNo picks the skin (MTG montage) in game, and that enemies added from the Enemy Catalogue appear at the start.
- Build: `RE5Editor.Cli skin-test <work>\rebuild\s400.arc s400 <work>\m13 uEm10 12 8` → all 121 town majini (uEm10) of Mercenaries s400 set to skin 13 of 47 (index 12: dark shirt, light trousers), which normally pick a random skin (0xFFFFFFFF); plus 8 more added with AddEnemyCommand in a ring around player start 1, all on the navmesh, in the start table. BUILD VERIFIED, SHA-256 C6B53B3F…699AC95C. Only s400.arc changes.
- Install: copy `<work>\m13\nativePC_MT\Image\Archive\s400.arc` over the game's s400.arc. Play normal Mercenaries on Public Assembly (s400).
- Expected if right: every ordinary townsman is the same man in the same clothes (no variety at all), and eight of them stand around you at the start. Megaphone majini and the Executioner look as usual.
- Restore: copy `<work>\rebuild\s400.arc` back.

## Manual test M14 — enemy types from other maps on Public Assembly (s400, merce) — PASSED 2026-12-10
- Result (user): "they all showed up and it was insane". The game loads enemy archives for every unit class named in the layouts; records retyped with type data from another stage work.
- Purpose: confirm the game loads an enemy type that the map never used (it lists types only in placement records), and that a record retyped with type data from another stage works.
- Build: `RE5Editor.Cli add-test <work>\rebuild\s400.arc s400 <work>\m14 "uEm14:7:6,uEm24:-1:2,uEm26:-1:1,uEm12:-1:3"` → 12 enemies added to the start table in a ring around player start 1, all on the navmesh, none of these types is on s400: 6 × uEm14 (skin 8, from s404), 2 × uEm24 (from s402), 1 × uEm26 (from s407, generic record, health 20000), 3 × uEm12 (from s402). Project round trip: 12 of 12 identical. BUILD VERIFIED, SHA-256 B51C40CB…3BBCAA60.
- Install: copy `<work>\m14\nativePC_MT\Image\Archive\s400.arc` over the game's s400.arc. Play normal Mercenaries on Public Assembly.
- Expected if right: right at the start you are surrounded by enemies from other Mercenaries maps: six soldier-type majini all in the same outfit, two big ones, three more from another map, and one boss-type enemy. If the game crashes or hangs while loading, the map cannot load types it doesn't already use (then the catalogue limits adding to types on the map).
- Restore: copy `<work>\rebuild\s400.arc` back.

## Manual test M15 — which start point each mode uses, and health 1 (s400) — health PASSED 2026-12-10, start point open
- Result (user, normal Mercenaries): "they all were 1 shots" → mLife is the enemy health (M4 confirmed). The player started at the usual spot "above a building", not inside a ring, but saw the soldiers nearby; ring count not yet reported.
- Purpose: (a) which of the 8 CoreResource start entries Mercenaries, No Mercy and Reunion use on s400; (b) M4 health: does mLife change how much damage an enemy takes.
- Build: `RE5Editor.Cli start-id-test <work>\m15src\s400.arc s400 <work>\m15 merce merceex mercedc` (m15src = pristine s400.arc, CoreResource.arc and s400Sub.arc). Around start point k (positions unchanged) a ring of k+1 enemies (uEm14, skin 8, mLife 1) in each of the three modes: 36 per mode, all on the navmesh. BUILD VERIFIED: s400.arc E297CE5F…06DE904A (4 entries), s400Sub.arc 0C813BCD…2114BB (2 entries). Pristine s400Sub.arc saved as `<work>\rebuild\s400Sub.arc`.
- Install: first restore the pristine CoreResource.arc from `<work>\rebuild\` (the M11 test copy moves every start to the barrels), then copy both files from `<work>\m15\nativePC_MT\Image\Archive\`.
- Expected: at the start a ring of identical soldier majini stands around the player; their count = start entry + 1. Each dies from one shot anywhere (health 1). Count for Mercenaries, No Mercy, Reunion (and co-op if possible).
- Restore: s400.arc and s400Sub.arc from `<work>\rebuild\`.

## Manual test M15b — start point per mode, with hourglasses as markers (s400) — PASSED for solo Mercenaries 2026-12-10
- Result (user, normal Mercenaries, 4 screenshots): spawned on a raised wooden platform with no hourglasses in view; circles found elsewhere (one of 5+, one of 2+, one of 4+). Either the spawn circle (1 hourglass if entry 0) was behind the camera, or the start is not the entry assumed. Follow-up (user): "i had one behind me actually" → one hourglass = start entry 0 was used in that run (M16 later started elsewhere: the start may vary per run or character). M15c not needed. No Mercy / Reunion / co-op entries still unknown.
- Why: in M15 the enemy rings ran at the player at once, so they could not be counted.
- Build: `RE5Editor.Cli start-mark-test <work>\m15src\s400.arc s400 <work>\m15b merce merceex mercedc` → around start point k a circle (radius 150) of k+1 time bonus hourglasses, copies of the mode's own uOm0100, in Mercenaries, No Mercy and Reunion (36 each). All 8 starts are on the navmesh (`start-ground`). BUILD VERIFIED: s400.arc D591AE07…8A75D729, s400Sub.arc B1372FEF…BDBE8D198.
- Install: CoreResource.arc must be the pristine one; copy s400.arc and s400Sub.arc from `<work>\m15b\nativePC_MT\Image\Archive\`.
- Expected: hourglasses in a small circle right around the player at the start; their count = start entry + 1. Report the count per mode.
- Restore: s400.arc and s400Sub.arc from `<work>\rebuild\`.

## Manual test M15c — only start entry 0 moved (CoreResource.arc) — NOT NEEDED (M15b answered it; kept as a spare check)
- Build: `START_INDEX=0 RE5Editor.Cli start-test <work>\rebuild\CoreResource.arc <work>\m15c s400 808.5 52.8 1063.5` → only s400 entry 0 moved to the barrels (as M11 did for all 8); entries 1–7 unchanged. BUILD VERIFIED, SHA-256 10436387…5D71F2EE.
- Install: copy `<work>\m15c\nativePC_MT\Image\Archive\CoreResource.arc` into the game; s400.arc/s400Sub.arc pristine (or M15b, either works).
- Expected: normal Mercenaries starts at the barrels → entry 0 is the solo Mercenaries start. Normal spawn → another entry.
- Restore: CoreResource.arc from `<work>\rebuild\` (used by every stage).

## Manual test M16 — items the map never had, around the solo start (s400, merce) — PASSED 2026-12-10
- Result (user): "Works nice": the added items, of types s400 never uses, appear and work. With pristine CoreResource.arc the player started at a different place than in M15b, so solo Mercenaries does not always use start entry 0 (random pick or per character; to be checked).
- Purpose: confirm items of types that s400 does not use load and can be picked up (game loads uIt/uWp archives named in layouts, as M14 showed for enemies), and that Item Catalogue adds work.
- Build: `RE5Editor.Cli item-add-test <work>\m15src\s400.arc s400 <work>\m16 uIt0211,uWp3c,uWp36,uWp1b,uWp1c,uIt0204,uIt0203,uWp16,uIt0202,uWp0d,uIt0209,uIt0304` → 12 items in a ring (radius 220) around start 1 (the solo Mercenaries start, M15b): rocket, white egg, brown egg, magnum, sniper rifle, rifle ammo, shotgun shells, shotgun, machine gun ammo, handgun, .45 ammo box, first aid spray. None of the first eleven types is on s400. BUILD VERIFIED, SHA-256 13E8F9F9…9BBC570 (1 entry).
- Install: copy `<work>\m16\nativePC_MT\Image\Archive\s400.arc` into the game (CoreResource.arc pristine). Play normal Mercenaries on Public Assembly.
- Expected: a circle of twelve items right around the start, including weapons, eggs and a rocket, which never lie there; each can be picked up.
- Restore: s400.arc from `<work>\rebuild\`.

## Observation 2026-12-10 — CoreResource.arc is read once at game start-up
- User installed a build (s400.arc + CoreResource.arc with all 8 s400 starts moved) while the game was running: the edited enemies/items appeared, but the start was the old one. After restarting the game the player started at the chosen spot. So s400.arc is read per match, CoreResource.arc only at start-up. The install dialog now says to restart the game when CoreResource.arc is replaced.

## Manual test M17 — props from other maps (s400, merce) — CRASHED; split into M17a (PASSED) and M17b (CRASH)
- Result (user): the full set crashed at the start of the match ("it seemed like I spawned into a truck").
- M17a (`<work>\m17a`, SHA-256 BEAF12E3…3F29267): steel container, 5 wooden crates, gas cylinder rack, 3 road barriers, stone idol, wheelchair, all from story maps → PASSED ("Test A is aight").
- M17b (`<work>\m17b`, SHA-256 477F4F63…558B19807): Humvee uOm1304, green truck uOm1303_Truck, boat uOm1308 → CRASH; the user saw a vehicle keep coming back to the player's spot even when placed elsewhere. Vehicles (uOm13xx) belong to scripted story scenes; the Prop Catalogue now lists them as "crash the game (preview only)" and refuses to add them.
- Animation data is not the cause by itself: the stone idol (has a motion list) worked, the green truck (none) is in the crashing set.
- Purpose: confirm that cSetInfoInsModel props of types s400 never uses (from story chapters) load in Mercenaries, look right and block the player, and that Prop Catalogue adds work.
- Build: source folder `<work>\m17src` = pristine s400.arc + s400Sub.arc + the game's current CoreResource.arc (the user's start point, all 8 starts at (-653, 320, -516)). `RE5_ARCHIVE_DIR=<game Archive> RE5Editor.Cli prop-add-test <work>\m17src\s400.arc s400 <work>\m17 "uOm1304,uOm090b_SteelBox,uOm0889*5,uOm1303_Truck,uOm08c8,uOm091d*3,uOm092d,uOm1312,uOm1308"` → 15 props in a ring ~450 units around the start: Humvee, steel container, a row of 5 wooden crates, green truck, gas cylinder rack, 3 road barriers, stone idol, wheelchair, boat; 13 of them types from other maps (template data from s109, s307, s104, s405, s303, s600, s204). BUILD VERIFIED, SHA-256 A28D1C38…1479B44DC (2 entries).
- Install: s400.arc from `<work>\m17\nativePC_MT\Image\Archive\`. Keep the current CoreResource.arc (start point from the user's own mod). Play normal Mercenaries on Public Assembly.
- Expected: a Humvee, a truck, a boat, a steel container and other props around the start, none of which exist on that map; walking into them should block.
- Restore: s400.arc from `<work>\rebuild\`.

## Manual test M18 — red fog (s400 lighting) — PASSED (user saw the red fog, 2026-12-10)
- Build: `RE5Editor.Cli light-test <work>\rebuild\s400.arc <work>\m18 mFogStart=0 mFogEnd=1500 "mFogColor=1,0.05,0.05,0.9"` → all 4 light links (a00–a03) of s400: fog from 0 to 1500 units, colour red, strength 0.9 (was 1500–10000, pale yellow 1,1,0.8,0.2). 4 of 444 entries replaced, 440 identical; BUILD VERIFIED, SHA-256 89AE1F29…F878E2ECA2.
- Install: s400.arc from `<work>\m18\nativePC_MT\Image\Archive\`. Play Mercenaries on Public Assembly.
- Expected: thick red haze; things further than ~15 m fade into red. If nothing changes, the fog values in these files are not used (or overridden).
- Restore: s400.arc from `<work>\rebuild\`.

## Manual test M18b — thick grey fog (Silent Hill look) — PASSED ("seems alright"; the bright sun spoils the mood)
- Asked by the user after M18 ("make it Silent Hill thickness"). `light-test … <work>\m18b mFogStart=0 mFogEnd=500 "mFogColor=0.62,0.62,0.6,1"`: full strength (alpha 1, was 0.9 in M18), fades out completely by 500 units (~5 m). BUILD VERIFIED, SHA-256 A3D6CA01…8ED330CB.
- Question this answers: does alpha 1 cover everything past mFogEnd, or does the sky/far scenery stay visible?

## Manual test M18c — overcast: fog plus dimmed lights — PASSED ("seems aight"; users can tune it)
- `light-test … <work>\m18c mFogStart=0 mFogEnd=500 "mFogColor=0.55,0.55,0.55,1" "mColor*0.3" "mBloomColor*0.2" "mAmbientColor*0.8"`: every light colour (sun/InfiniteLight, HemiSphereLight, PLActor mColor) at 30%, bloom at 20%, ambient at 80%. 16 values per light link. BUILD VERIFIED, SHA-256 1B814E7E…08376C201.
- Expected: no bright sunlight or hard sun glare; flat grey day. Sky dome brightness may stay (sky colour lives in `stage\s400\light\s400` mSkyColor, not edited here).

## Manual test M19 — custom time bonus value (52 s) — PASSED 2026-12-11 (user: "all of em gave 52 seconds")
- Asked on a forum ("swap 30 seconds to 60"); time bonus seconds = uOm0100 mLife, already editable ("Time bonus (seconds)", M6 confirmed 90). This checks a non-standard value.
- Build: `RE5Editor.Cli bonus-test <work>\rebuild\s400.arc <work>\m19 52` → the 8 merce time bonuses (were 60,60,60,30,30,60,30,60) all 52; reread after rebuild: all 52. BUILD VERIFIED, SHA-256 474DF2B9…88E1152F.
- Expected: breaking any time bonus on Public Assembly (Mercenaries, normal) adds 52 seconds.
- Restore: s400.arc from `<work>\rebuild\`.

## Manual test M20 — "fever dream": every proven edit at once (s400, merce) — PENDING
- Asked by the user: one map that exercises most features together. Only edit kinds that already passed in game.
- Build: `RE5Editor.Cli fever-test <work>\m17src\s400.arc <work>\m20` (source = pristine s400.arc + the game's current CoreResource.arc, start at (-653, 320, -516)):
  red haze fog 300–3500, colour (0.75, 0.08, 0.05, 0.85), sun 55 %, glow 150 % (M18); 8 time bonuses → 52 s (M19); 121 town majini → skin 13 (M13); Executioners after 3/6/9 kills (M8);
  10 enemies from other maps in a ring 450–600 around the start: 4 soldiers uEm14 skin 8, 2 giants uEm24, red-hood executioner uEm26, 3 village majini uEm12 (M14);
  12 weapons/items in a ring 220: rocket launcher, magnum, sniper, shotgun, eggs, ammo, first aid spray (M16); 10 story-map props in a ring 800: steel container, 4 crates, gas cylinders, 2 road barriers, stone idol, wheelchair (M17a).
  16 entries modified, 161 edited entities + 3 kill triggers + 4 lighting files verified after reopening. BUILD VERIFIED, SHA-256 00817667…2AAF96EE.
- Found while building: the vehicle block also caught the wheelchair (uOm1312, same uOm13 range) although it passed M17a; fixed (props confirmed in game are never blocked).
- Install: s400.arc from `<work>\m20\nativePC_MT\Image\Archive\`. Play normal Mercenaries on Public Assembly.
- Restore: s400.arc from `<work>\rebuild\`.

## Manual test M21 — enemies and bosses from another map (s400, merce) — PASSED 2026-12-11
- Result (user): "works well". Bosses of another record kind replaced through TransferSpawns work in game.
- Asked by the user: change which enemies and bosses a map spawns, using other maps' enemies. New: Entities → "Enemies from Another Map" and Change Type → "From other maps".
- New in this test: a boss whose record kind does not fit the new boss type (s400's Executioners are cSetInfoEnemy records; giants and gatling majini use cSetInfoEm10) is replaced by a copy of an ordinary majini record, retyped, and every BossEmSet spawn record that named the old boss (two per boss: its spawn and a second list in the next state) now names the copy. Only mType/mNo0/mNo1 change in BossEmSet (12 bytes, size unchanged).
- Both builds: source pristine s400.arc (`<work>\m17src`), bosses after 3/6/9 kills (M8) so they come quickly. Project round trip identical, undo back to the original, redo identical.
- M21a `KILLS=3,6,9 RE5Editor.Cli lineup-test …\m17src\s400.arc s400 s402 <work>\m21_s402` (The Village): 146 enemies → village majini, 3 Executioners → Giant Majini with mace. BUILD VERIFIED, SHA-256 6D091290…BF74DEDEB131; 149 entities + 3 kill triggers verified.
- M21b `… s405 <work>\m21_s405` (Missile Area): 25 women → town majini, 3 Executioners → Gatling gun Majini. BUILD VERIFIED, SHA-256 1731E279…BC20003762.
- Expected: village majini everywhere (M21a); after 3, 6 and 9 kills a giant (M21a) or gatling majini (M21b) appears instead of the Executioner, and the next one only after the previous one dies.
- Expected if wrong: no boss appears, or the next boss comes without killing the previous one (the "previous boss dead" list), or a crash when the boss should spawn.
- Restore: s400.arc from `<work>\rebuild\`.

## Manual test M22 — new kinds of enemy record: Chainsaw Majini and Reaper on Public Assembly (s400, merce) — PASSED 2026-12-11
- Result (user): "they work perfect", both types around the player at the start. A layout file can take a record kind it never had.
- Purpose: confirm that a layout file can take a record kind it never had. s400 has no cSetInfoEm22 (Chainsaw Majini) or cSetInfoEm34 (Reaper) record; the editor appends the class definition to s400_em00's XFS class table (schema written by BuildSchema, the layout all 5,111 game XFS files use) and adds records copied from s406 / s401.
- Build: `RE5Editor.Cli add-test <work>\m17src\s400.arc s400 <work>\m22 "uEm22:-1:2,uEm34:-1:2"` → 2 Chainsaw Majini (type data s406_em00 #9, health 15000) and 2 Reapers (s401_em09 #0, health 1500) in the start table, ring around start 1, on the navmesh. Project round trip 4 of 4 identical. BUILD VERIFIED, SHA-256 3A41B24B…495960A5 (s400_em00 + StartEmSet).
- Install: s400.arc from `<work>\m22\nativePC_MT\Image\Archive\`. Play normal Mercenaries on Public Assembly.
- Expected: two Chainsaw Majini and two Reapers near the start, both of which never appear on this map. If the game crashes while loading, the added class is the cause (restore and report).
- Restore: s400.arc from `<work>\rebuild\`.

## Manual test M23 — every other enemy kind, in two batches (s400, merce) — DONE 2026-12-11 (monsters pass except Licker; story bosses unstable)
- Result M23a (user, 3 screenshots): "everything works fine except the lickers": Licker β appears all black, has no hit box and keeps walking (cannot be killed) → blocked as a new kind (EnemyCatalog.NewKindBlocked). Kipepeo, both Adjule kinds, crows, Motorcycle Majini, uEm6f, uEm6d, uEm71 → works in game (NewKindConfirmed).
- Result M23b (user): "bit alright": the Weskers sometimes glitch, the game crashed after Jill was killed; "keep them to whoever want to experiment" → labelled unstable (NewKindUnstable), still addable.
- `newkind-scan` on pristine s400: 22 of the 24 types whose record kind s400 lacks can be added (BUILD VERIFIED); snake uEm65 and giant spider uEm70 cannot (their set-info class holds nested objects). Civilian corpse (a prop record) is not offered as an enemy.
- M23a monsters: `add-test …\m17src\s400.arc s400 <work>\m23a "uEm0c:-1:3,uEm30:-1:2,uEm31:-1:2,uEm32:-1:2,uEm61:-1:3,uEm52:-1:1,uEm6f:-1:1,uEm6d:-1:1,uEm71:-1:1"` → 3 Kipepeo, 2+2 Adjule (two kinds), 2 Licker β, 3 crows, Motorcycle Majini, uEm6f, uEm6d, uEm71 (unnamed). Round trip 16/16. BUILD VERIFIED, SHA-256 D498CA82…EFE24A86.
- M23b bosses: `… <work>\m23b "uEm40:-1:1,uEm45:-1:1,uEm44:-1:1,uEm80:-1:1,uEm81:-1:1,uEm82:-1:1,uEm83:-1:1,uEm84:-1:1,uEma2:-1:1,uEm3401:-1:1"` → Uroboros, Ndesu, Popokarimu, Wesker ×3 kinds, Jill ×2, uEma2, Reaper part. Round trip 10/10. BUILD VERIFIED, SHA-256 53F85FBA…4515BB2C.
- Expected: each type stands near the start and fights. Report per type: works / stands still / invisible / crash. A crash during loading means one type breaks the map: then split the batch.
- Restore: s400.arc from `<work>\rebuild\`.

## M24 — mod map installed by the editor (2026-12-11): PASSED
Allyson Encounter Night Terror Town (Nexus 765, user download) opened from its .zip (File > Open a Map from a Mod), built and installed with Install Build (9 archives from the mod's Archive folder, each backed up). In game: Ancient Ruins became the night town; the mod's Allyson model on Wesker's slot with his moves, as the mod intends. User: "the mod works great". Music not installed (outside Archive). Restore Original puts all 9 back (checked on a copy of the game folder).

## M25 — story maps: one-hit enemies in chapter 1 maps (s1xx) — PENDING
Package <work>\m25\M25 one-hit chapter 1.zip (story-health-pack, 17 maps, 700.9 MB, all BUILD VERIFIED). Install with Build > Install a Mod Package (this also tests package install). Play chapter 1 (1-1 onward): every enemy, Butcher included, should die from one hit. Report which areas did and did not. Then Build > Restore Original Archive.

- 2026-12-11: M25 (story one-hit) reported passed by the user from an earlier play session (enemies died in one hit). M26 and M27 still to run.

## M28 — adding enemies on a story map (s114, Chapter 1-1 Public Assembly) — PENDING
- Build: `add-test <game>\s114.arc s114 <work>\story_add\s114 "uEm10:-1:2,uEm14:7:1" "(root)"` → 2 town Majini and 1 soldier Majini (skin 8), each a copy of the nearest town Majini with its event-table entries, 350–500 units from the player start. BUILD VERIFIED.
- Install: copy `<work>\story_add\s114\nativePC_MT\Image\Archive\s114.arc` over the game's (or Install Build in the app, which backs up). Play Chapter 1-1 to Public Assembly.
- Pass: the soldier-look Majini (impossible on this map unmodded) appears with the crowd and can be killed; the chapter still progresses.
- 2026-12-13 M28 result: FAILED for copies joined to map events (not seen). M29 control (all s114 town Majini retyped to soldiers): PASSED. Execution-crowd append (s114_em00 + fix\1320): PASSED.

## M30 — enemies added anywhere on a story map with the editor's own trigger (s114) — PASSED 2026-12-13
- Build: `story-add <orig s114.arc> s114 <work>\box3\s114 "uEm23@-521,-57;uEm14:7@-516,240;uEm22@416,147"` → two scripts axis_set00/01 with 12 m boxes in Public Assembly square. BUILD VERIFIED.
- Result (user): "IT ACTUALLY WORKED": Gatling gun Majini, soldier-look Majini and Chainsaw Majini appeared when walking up. Earlier whole-map box version: game stopped on entry (em2300.mod not loaded).
- Still to check: playing on past the area, checkpoint reload, re-entering the area.

- M31 (2026-12-13, user): 3-1 Marshlands (s200) with the area-mode script (fsm\fix, AreaHit then EnemySet): PASSED, added enemies appeared.

## Manual test M32 — items and props on a story map (s119, 2-2 Train Station) — PASSED 2026-12-14
- Build: item-add-test (8 weapons/items) then prop-add-test (5 props from other maps) on clean s119, variant (root), near start 1. Installed with the user's standing OK (backup s119.14BEB187A11A3444.arc).
- Result (user): "works great".

## Manual test M33 — does the game load a layout file the map never had? (s100) — PENDING
- Build: `new-file-test <game>\s100.arc s100 <work>\nf100 <work>\orig2\s119.arc stage\s119\soft\s119_Item s100_Item`: the 9 items of 2-2's item file as a new file s100_Item, in a ring 250 around start 1 (1-1 Civilian Checkpoint has no item file). Installed (backup s100.6CF03F3E3E20DF72.arc).
- Expected if new files load: first aid sprays, ammo and other items around the start.

## Manual test M34 — 5-1 Underground Garden with area mode (s312) — PENDING
- Build: `story-add <work>\o312\s312.arc s312 <work>\s312a "uEm20@-99,-300;uEm14:7@300,-400;uEm22@-500,-500"` (clean s312): new enemy file s312_em90 (hidden donor) + fsm\fix\axis_set00 (AreaHit) + plain box between the two starts. Installed (backup s312.CF3DA3C70920F8CB.arc = the user's earlier edit).
- Expected: Executioner, soldier, Chainsaw Majini appear as the player walks from the start. Also answers whether the new enemy file is loaded.
- M33/M34 result (user, 2026-12-14): nothing appeared on either. New layout files (s100_Item, s312_em90) are likely not loaded by the game.

## Manual test M35 — items inside a prop file the map loads (s100) — PENDING
- Build: `cross-kind-test <work>\o100\s100.arc s100 <work>\ck100 <work>\orig2\s119.arc stage\s119\soft\s119_Item s100_IDf00_Ins`: the 9 items of 2-2 copied into 1-1's prop file s100_IDf00_Ins (cSetInfoItem records with their mItemSet; XfsDocument.AddClass now accepts classes holding objects), ring 250 around start 1. Installed.

## Manual test M36 — 5-1 enemies in a file named like the game's own (s312_em00) — PENDING
- Build: `RE5_DONOR_FILE=0 RE5_DONOR_KEEP=12 story-add <work>\o312\s312.arc s312 <work>\s312c ...` : file s312_em00 (the name 5-1's switched-off scripts use; records 0-11 from s114 kept so those scripts' indices do not collide; they never run), area-mode script. Installed.
- M35/M36 result (user, 2026-12-14): nothing on either (files confirmed installed). Items inside a prop file and a new enemy file named s312_em00 are both ignored. User decision: maps with no item / prop / enemy record or no trigger table are a lost cause; focus on the maps that work. s100 and s312 restored (s100 original, s312 the user's earlier edit).

## Manual test M37 — 1.0.1 release check on four story maps — PASSED (3 of 3 reached) 2026-12-14
- Builds in `<work>\rt\<map>\c` (story-add, then item-add-test and prop-add-test, variant (root)), installed with backups:
  - s102 1-2 Urban District (box method): Executioner, soldier, Chainsaw Majini about 7 m ahead of the start; rocket launcher, magnum, RPG round, first aid spray and a steel container, crate and stone idol around the start.
  - s105 2-1 Shanty Town (box method): enemies at the game's em00 group, about 20 m from the start; items and props around the start.
  - s301 4-1 Labyrinth (area method, fsm\fix): enemies at the em02 group, about 65 m from the start; items and props around the start.
  - s305 5-1 Progenitor Virus House (area method): enemies at the em00 group, about 40 m from the start; items and props around the start.
- Note: "Trigger round trip: DIFFERENT" on s301/s305 is float rounding of the box size (1200.0001), not a defect.
- Result (user, 2026-12-14): PASSED on s102 1-2, s105 2-1 and s305 5-1 Progenitor House. s301 4-1 Labyrinth not reached (the user played 4-1 Caves, s313); skipped by the user's choice.
