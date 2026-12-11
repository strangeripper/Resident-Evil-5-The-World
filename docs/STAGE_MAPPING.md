# Stage mapping

Archive: `nativePC_MT\Image\Archive\sNNN.arc`. Layouts under `stage\sNNN\soft\<variant>\`, geometry under `stage\sNNN\scr\`.

| Id | Name | Status |
|---|---|---|
| s400 | Mercenaries — Public Assembly | geometry + entities VL; edit export VL; position edit verified in game |
| s401–s407 | other Mercenaries maps | open in editor; byte-identical rebuild VL; geometry renders VL; edits not yet exported |
| s400Sub | extra s400 data (contains `mercedc`) | I: Reunion/DLC variant |

## s400 variants
| Folder | Contents | Meaning |
|---|---|---|
| merce | em00… + Item + ID layouts, StartEmSet | standard Mercenaries — verified in game (M2) |
| merceex | em10–em23; exactly **400** enemy records on every map (merce: 150–156) | I (strong): No Mercy, whose 400-enemy count is community-documented |
| vsm, vss | | I: Versus modes |

## Per-stage census (merce variant, VL)
| Stage | Enemies | Objects | Items | Models | Backdrop models excluded |
|---|---|---|---|---|---|
| s400 | 150 | — | — | 43 | sky |
| s401 | 150 | 30 | 25 | 22 | — |
| s402 | 156 | 12 | 36 | 40 | s402_00_SKY |
| s403 | 150 | 25 | 29 | 12 | s403_01_a00 |
| s404 | 150 | 22 | 23 | 6 | s404_01_tenkyu |
| s405 | 150 | 43 | 26 | 53 | — |
| s406 | 150 | 62 | 28 | 107 | s406_01_enkei |
| s407 | 150 | 25 | 47 | 38 | sky, sky_1 |

Backdrop rule (I): name `sky`, `sky_N`, `*tenkyu*`, or a model whose X and Z extents are > 8× the placement region and enclose it. Shadow helper meshes (`*shadow*`, `*kage*`) load but are hidden by default.
