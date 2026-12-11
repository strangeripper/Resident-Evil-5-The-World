# File formats (all little-endian)

## ARC v7 — VL
| Off | Type | Field |
|---|---|---|
| 0 | char[4] | `ARC\0` |
| 4 | u16 | version = 7 |
| 6 | u16 | entry count |
| 8 | entry[n] | 80 bytes each |

Entry: `char path[64]` (NUL-terminated, `\` separators, no extension) · u32 typeHash · u32 compressedSize · u32 packed (bits 0–28 decompressed size, bits 29–31 flags; observed flags = 2) · u32 absolute offset.
Data: zero padding to 0x8000, then zlib streams back to back, no tail padding.

Type hash = `~crc32(name) & 0x7FFFFFFF`. Verified: rTexture 241F5DEB, rModel 58A15856, rLayout 15302EF4, rAIFSM 66B45610, rScheduler 4C0DB839, rCollision 51FC779F, rNavigationMesh 4EF19843, rEffectList 6D5AE854, rEffectAnim 4E397417, rRenderTargetTexture 7808EA10, rSoundRequest 1BCC4966, rSoundStreamRequest 167DBBFF.

## XFS v6 — VL
Header: `XFS\0` · u16 version 6 · u16 kind · u32 classCount · u32 defSize. Then `classCount` u32 offsets (relative to 0x10).
Class: u32 hash · u32 count (low 15 bits) · count × 24-byte property def {u32 nameOff (rel 0x10), u8 type, u8 attr, u16 size, 16 × 0}.
Object data starts at `0x10 + defSize`.
Object: u16 tag `(classIdx<<1)|1` · u16 instance (pre-order) · u32 size (= object bytes − 4); then per property u32 count + values.
Reference value: object inline; `FE FF 00 00` = null; tag with low bit 0 + u16 instance = back reference.

| Type | Meaning | Size |
|---|---|---|
| 1/2 | class / classref | object |
| 3,4,8 | bool, u8, s8 | 1 |
| 5,9 | u16, s16 | 2 |
| 6,10,12 | u32, s32, f32 | 4 |
| 7,11,13 | u64, s64, f64 | 8 |
| 0x0E | string (NUL-terminated) | var |
| 0x0F | color | 4 |
| 0x10, 0x11 | point, size | 8 |
| 0x12 | rect | 16 |
| 0x13 | matrix | 64 |
| 0x14, 0x15, 0x16 | vector3 (xyz + w), vector4, quaternion | 16 |
| 0x3A | resource: u8 flag; if ≠0 two strings (class, path) | var |
| other (e.g. 0x2F) | schema `size` | fixed |

## MOD156 (stage models) — VS (Albam) + VL
Header offsets: 6 boneCount · 8 meshCount · 10 materialCount · 12 vertexCount · 16 indexCount · 24 vbSize · 32 textureCount · 52 offMaterials · 56 offMeshes · 60 offVB · 68 offIB · 0x60 bbox min · 0x70 bbox max.
Mesh (52 B): +2 material · +8 stride · +20 vbOffset · +28 indexStart · +32 indexCount · +36 vertexBase.
Stage models: 0 bones, stride 32, float positions already in world space, triangle **strips**. IB bytes on disk = indexCount×2 − 2. Vertex address = offVB + vbOffset + (vertexBase + idx) × stride.
Materials block: textureCount × 64-byte texture paths, then 160-byte materials. Material +0 bits 27–29 = vertex type; +24 base map, +36 lightmap (1-based texture indices, 0 = none). VS (Albam) + VL: on s400 every +24 index names a `_BM` texture and every +36 a `_LM` texture.
Vertex types (Albam): 2/3 static (float3 pos, normal, tangent, uv half2 @20, uv2 half2 @24); 0/4/5 `vf_skin` (s16×4 pos @0, 4 bones, 4 weights, normal, tangent, uv @24); 1 `vf_skin_ex` (s16×4 pos, 8 bones, 8 weights, normal, uv @28).
Skinned position = s16 / 32767 × (bboxMax − bboxMin) + bboxMin (Albam, MOD 153/156). VL: all 15 Mercenaries enemy models decode to human-sized figures (about 1.85 m tall), rendered in bind pose.
Mesh +0 u16 group id, +5 LOD mask (bit 0 = highest detail). VL on em1000/em2100: group = variant × 10 + body part, matching texture names (group 101 ↔ `gam01_101_BM`); the editor shows the lowest variant of each part (display choice).

## TEX (rTexture, 0x241F5DEB) — VL
`TEX` + NUL, u16 version 0x70 @4, u8 mip count @8, u8 image count @9 (6 = cube map), u16 width @12, height @14, three floats @0x18 (1.0 on almost all maps; other equal values on lightmaps — meaning unconfirmed), FourCC @20 (DXT1/DXT3/DXT5), header 0x28 B, then mipCount × u32 data offsets. Each mip is a plain S3TC block chain. 1,347 textures across s400–s407 parse (40 cube maps carry extra data and are not decoded).

## Character archives — VL
Enemy unit class `uEmXX` → `nativePC_MT\Image\Archive\uEmXX.arc`, model `pawn\em\emXX\model\emXX00` (uEm21 → `pawn\em\em10\model\em2100`), `*_low` = low-detail copy, textures in the same archive, motions as type 0x76820D81 (not decoded).
Items/weapons/objects follow the same pattern: `uIt0301.arc` → `pawn\it\it0301\model\it0301`, `uWp06.arc` → `pawn\wp\wp06\model\wp0600`, `uOm0886.arc` → `pawn\om\om0886\model\om0886`. Only a model named after the unit is used for placements (the Enemy Catalogue falls back to the largest character model in the archive for story characters, e.g. uEm86Irving_1 → em8600, uEm83 → pl0800, and says so); uWp25/26/27/39/3a/3b archives contain only `wp0c00` and keep markers.

## Skin tables (MTG "montage", type 0x4E2FEF36) — verified in game (M13)
Stored next to the model at the same path (`pawn\em\em14\model\em1400`). Little-endian:
- header 24 bytes: u32 magic `MTG\0`, u32 version 2, u32 groupCount, u32 skinCount, u32 24 (header size), u32 skinOffset;
- groupCount × 8 bytes: u16 mesh group (MOD156 mesh group id), u16 slot (0–15), u32 choice mask;
- skinCount × 20 bytes at skinOffset: u8 choice[16] (one per slot), f32 value (0.99–1.04 on em1000, all 1.0 on most; meaning unknown, kept).
- A mesh group listed in the table is drawn in skin k when bit `choice[slot]` of its mask is set; groups not listed are always drawn. Sizes add up exactly in every archive scanned (`montage-scan`, `skin-scan`).
- Evidence: uEm14 (41 groups, 56 skins) — the textures of the groups switched by slot 1 are the shirts (BlackShirt, GreenShirt, BombShirt, PinkShirt, RedShirt, WhiteShirt), and every skin decodes to one complete character (6,127–10,704 triangles). em1000 skins 25–28 have every used slot = 0x1F and draw nothing: treated as unused placeholders and hidden from the catalogue (47 of 51 usable).
- Selection: set-info `mMontageNo` (u32). uEm14 records use 0–55, uEm22/23 use 0/1; most uEm10/12/24 records hold 0xFFFFFFFF, read as "the game picks" (by the f32 weight is a guess, not verified). `mModelType` and `PatternNo` are 0 everywhere.

## rCollision (SBC1) and rNavigationMesh (NAV v2) — read-only overlays
Source: Albam `sbc-156.ksy` / `nav-156.ksy` (MIT). Verified locally on s400–s407 (`RE5Editor.Cli overlay-scan`):
- SBC1: 48-byte header (u16 numObjects @6, u32 numBoxes @12, numFaces @16, numVertices @20, bbox), then numBoxes × 80 B BVH nodes, numObjects × 96 B infos (+4 start_faces, +12 start_vertices), numFaces × 28 B faces (3 × u16 vertex index relative to the owning object's start_vertices, u32 type @12), numVertices × 16 B (f32 x,y,z,w). Section sizes add up exactly to the resource size on all 16 collision files. `*_scr` (≈2–5k triangles, type 0 everywhere) matches walls/floors; `*_eff` is a denser second set (types 2/4/20/40…; meaning unmapped).
- NAV v2: header (u32 version 2, numVertices @12, numFaces @16, numNodeInfos @20), vertices 3 × f32, faces (u32 index = face number, u32, u32 flags, u32 vertsPerFace, u32 v1..v3, u32 numNeighbours, 16 B per neighbour), then node infos and a 64×64 grid (not read). All 8 maps parse; one s401 vertex holds 0xCDCDCDCD fill and is not referenced by faces.

## MOD156 skeleton and skin weights; LMT v51 motions (still poses)
Source: Albam `mod-156.ksy`, `lmt.ksy`, `keyframes.py`, `mesh.py` (MIT). Verified locally with `RE5Editor.Cli pose-scan` on all 15 Mercenaries enemy archives:
- Header: u32 num_bone_palettes @40, u32 offset_bones_data @44. Bones block: num_bones × 24 B (u8 anim id, u8 parent (255 = none), u8 mirror, pad, f32, f32, vec3), then num_bones × 64 B parent-space matrices, num_bones × 64 B inverse-bind matrices (row-vector, translation in row 4), a 256 B bone map, then palettes (u32 count + 32 u8 bone ids). Check: world(bind) × inverse-bind is the identity for every bone of every model.
- Skinned vertex: vf_skin indices @8 (4 × u8), weights @12 (4 × u8 / 255); vf_skin_ex 8 + 8. A vertex index below the mesh palette's count maps through palette `mesh+45`, otherwise through the bone map. All weights sum to 1; no out-of-range bones.
- LMT v51: "LMT\0", u16 51, u16 slot count, u32 offsets (0 = empty). Motion: u32 track offset, u32 tracks, u32 frames, s32 loop frame, … Track 32 B: u8 buffer type, u8 usage (0 local rotation, 1 local position, 2 scale, 3/4 absolute), u8 joint type, u8 anim id, f32 weight, u32 data length, u32 data offset, 4 × f32 reference. Rotation buffers decoded: 4 (x,y,z f32, w = √(1−x²−y²−z²)), 6 (64-bit: w,z,y,x 14-bit signed /4096 from the low bit, 8-bit duration), 7 (32-bit 7-bit fields, (v−8)·0.0089285718). Every decoded first-frame rotation on all enemy types has |q| = 1.000.
- Display uses rotations only (bind translations kept), so a pose never moves the model away from its placement.

## Player starts (CoreResource.arc, type 0x671F21DA) — verified in game (M11)
- One resource per stage: `stage\sNNN\soft\sNNN` in `nativePC_MT\Image\Archive\CoreResource.arc` (168 entries in total, 65 of this type).
- XFS: root 671F21DA {mQuality u32, InfoList} → 71134D41 {mAutoDelete, mpArray} → 6F5C7D88 {Pos vec4 (x, y, z, 0), Ang f32 radians, OfsPos vec4 partner offset, OfsAng f32}.
- 8 entries on Mercenaries maps, 2 on campaign stages. Re-serializes byte-identically (checked before any edit; otherwise read-only).

## rScheduler (SDL v17) — stage lighting (2026-12-10)
- Where: `stage\sNNN\light\LightLnk\aNN\sNNN_aNN` (4 per Mercenaries map), referenced from `stage\sNNN\light\sNNN` (XFS 0x19A59A91: mQuality, mEffectIntensity, mSkyColor, mScrColor, mOmColor, mCubeColor, mLightLink → the schedulers).
- Layout (verified on s400 by parsing every track and the string table): `SDL\0`, u16 version 17, u16 track count, u32 (5000), …, u32 string table offset at 0x10; tracks from 0x2C, 24 bytes each: u8 type, u8 sub, u16 key count, u32 parent track, u32 name offset, u32 0, u32 key data offset, u32 value offset. Types: 02/04/05 group, 06 int, 07 vec4, 08 float, 09 bool, 0A pointer, 0B resource, 0E curve (4 floats). Key data 12 bytes for one key.
- Tracks include mFogStart/mFogEnd (1500/10000 on s400), mFogColor (rgba), mFogAttenuation, fog plane, tone map (mMidGray, luminance, mAdjustCurve), bloom, colour correction (4 correctors, tone curves, mGamma), two shadow setups, mAmbientColor, mMajiniEyeColor, mLaserColor, HemiSphereLight and InfiniteLight entries (mColor, mDir, mDiffuseFactor).
- The track count can include one record past the table (s401, s403, s407: that "record" is already key data); the table ends at the first key/value offset. `*_ANIM` links (s403, s407) animate lights over time with several keys per track; only single-key values are edited.
- Editing: values of single-key float/vector tracks are patched in place (`SchedulerFile`); size and all other bytes unchanged. In-game effect: M18.

## Event camera (LCM, type 0x39C52040) — story cutscenes (2026-12-11)
- Where: `Image\Archive\event\evNNN_XX.arc` (80 files; NNN = the stage it plays on, e.g. ev114_00 on s114), entry `event\sNNN\evXX\cam\cam`. The same archive has the event timeline `event\sNNN\evXX\ev_scene` (rScheduler, SDL v17: actor groups pl00_00, pl01_00, em…, with motion lists `event\sNNN\evXX\<actor>\<actor>` type 0x76820D81 and light tracks such as mSpotLightPos) and per-actor motions.
- Layout (verified on ev114_00, read on all 68 event cameras): `LCM\0`, u16 1, u16 256 (slots), 256 × u32 shot record offsets (0 = unused). Shot record 28 bytes: u32 frame count, u32 0, f32 2.35 (likely aspect), u32 eye array offset, u32 target array offset, u32, u32 (other per-frame arrays, 16 bytes per frame for the first: likely rotation; not used). Eye and target arrays: one vec3 per frame.
- Coordinates are the stage's own world units: event light positions and camera targets land next to the stage's start points (CoreResource `stage\sNNN\soft\sNNN`). `cutscene-scan`: most cutscenes end within 100–700 units of one start point, so story start points are likely the places the player is put after cutscenes and on continue (marked "likely" in the editor; not confirmed in game). Frame rate assumed 30 fps for the shown lengths.
- Cutscenes of s6xx (scenery-only maps) and the DLC are read too; s601's two events have no camera.
