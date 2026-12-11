# Entity mapping

| Source | Kind | Notes | Status |
|---|---|---|---|
| `…\<stage>_emNN` rLayout | Enemy | `mSetInfos[i]` → `mUnitClass` (e.g. uEm10) + `mpInfo` (`cSetInfoEm10`, 46 props) | VL |
| `…_Item` rLayout | Item | positions decoded; item semantics U | VL/U |
| `…_ID` rLayout | Object | positions decoded; semantics U | VL/U |
| StartEmSet rAIFSM | spawn link | `mType=2`, `mNo0` = em file, `mNo1` = record index → entity `SpawnsAtStart` | VL structure |

## Editable fields (verified)
| Field | Type | Meaning | Status |
|---|---|---|---|
| mPosition | vector3 | world x, y (up), z | VL (landmarks) |
| mAngle | vector3 rad | y = yaw; x/z always 0 in originals | VL values, I facing |
| mScale | vector3 | observed (−1,1,1) | U |
| mLife | u32 | 800 for uEm10 in s400 | VL value, C meaning |

Unit classes seen in s400: uEm10, uEm11, …, uEm62 (chicken, C). Full uEm name table: U.
Entity id: `{entry path}#{record index}`.

## Spawn tables (rAIFSM under `soft\<variant>\fsm\`) — VL structure
- Spawn record class 31D52CED {mType, mNo0, mNo1, mName}: mType 2 = layout record, mNo0 = em## file, mNo1 = record index.
- `fix\StartEmSet`: EnemySet action, 12 records = em00 #0..#11 (instant spawns). Community: em00 instant, em01–em05 continuous, em09 bosses.
- `EmSetArea0/1`: states AreaCheck/EmAdd; EnemyAdd params (class 6532636C) carry mKeepEmNum 12, mAddEmNum 2, mMinEmNum 3, mWaitTimer 0.5, mIsRandom, and a 30-record mStockList (em01…). AreaHit params reference areas by mTaskType/mNo (area data not yet located).
- `fix\BossEmSet`, `fix\AtkRights`: present, not yet decoded semantically.

## Items (`<stage>_Item`, cSetInfoItem) — VL on all 2,668 Mercenaries item records
- Exactly one `mItemSet` child per record whose `Pos`/`Ang` equal `mPosition`/`mAngle`; the editor keeps them in step.
- `ItemId` follows the unit class: `uWpXX` → 0x100 + XX, `uItXXYY` → 0xXXYY (no exceptions found).
- Some records sit at (0,0,0) (e.g. uWp3e gold egg on s400) — presumably dropped/spawned elsewhere (I).
- Names (community, FluffyQuack item-types): wp06 grenade, wp07 fire grenade, wp08 flash grenade, wp0a mine, Wp0d rocket launcher, wp3e gold egg, uIt0301 green herb, uIt0304 first aid spray, uIt0608 combo bonus, uIt0206/020e/0210 explosive/flame/electric rounds.

## Enemy names (community, FluffyQuack enemy-types)
em0b spiders, em10 town majini, em11 female town majini, em12 village majini, em13 big majini, em14 army majini, em20 executioner, em21 town majini with megaphone, em22 chainsaw, em23 JJ, em24 giant majini, em26 prison executioner, em30/31 dogs, em32 lickers, em34 reaper, em62 chicken.

## Encounter edits (editor)
| Operation | Implementation | Status |
|---|---|---|
| Move/rotate enemy | mPosition/mAngle | **verified in game** (M2) |
| Move/rotate item | mPosition/mAngle + mirrored mItemSet Pos/Ang | built + verified on reopen; in game pending (M3) |
| Change type | items: mUnitClass + ItemId; enemies: mUnitClass + all non-placement fields copied from an original record of the new type (mUnitClass alone gave a headless enemy in M3) | M3b pending |
| Duplicate enemy | record appended to the same em## file (indices never shift); spawn record cloned next to each source reference | in game pending (M3) |
| Remove enemy | spawn records referencing it are removed; layout record kept so no index shifts | in game pending (M3) |
| Edit any scalar field (Health = mLife, etc.) | inspector rows, multi-select, undoable, saved in project, verified after build | M4 pending |

Attack power: no such field exists in cSetInfoEm10 (only mAttackType, mbArmed, mArmId, mPlagaType, mSubBomb). Damage values probably live in per-enemy parameter resources outside the stage archive — not yet researched.
