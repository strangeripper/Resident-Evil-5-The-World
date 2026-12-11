# RE5 AXIS: ideas for the future (2026-12-11)

These ideas come from what RE5 modders use today and where the gaps are. Each one is marked by how sure we are that it works:
- **Known**: the data is already understood, so it's ordinary editor work.
- **Research**: it needs digging plus an in-game test first.
- **Long shot**: it may not be possible.

## What the RE5 modding scene looks like now
- Archive tools: ARCTool by FluffyQuack (we must not use it) and several unpackers ([ModDB downloads](https://www.moddb.com/games/resident-evil-5/downloads)). These tools pack and unpack files, but none of them edits a map.
- Texture and text toolkits, such as the [Ultimate Resident Evil Modding Toolkit](https://www.nexusmods.com/residentevilbiohazardhdremaster/mods/212), plus an [MT Framework sound tool](https://residentevilmodding.boards.net/thread/15557/mt-framework-sound-tool).
- [MT Framework Extender](https://www.nexusmods.com/residentevil5goldedition/mods/1277): a plugin loader for RE5, updated for 2026.
- Custom Mercenaries maps, such as [Allyson Encounter Night Terror](https://www.nexusmods.com/residentevil5goldedition/mods/765) and the [New Stages pack](https://www.nexusmods.com/residentevil5goldedition/mods/330). Today these are made by hand: unpacking, hex editing, renaming files and repacking. The [Re5 Stage Modification board](https://residentevilmodding.boards.net/board/46/re5-stage-modification) is where people share how they do it.
- So the gap is clear. There is no visual, safe, undoable way to make or change a map, and nothing that checks a mod before the game crashes on it. That gap is what RE5 AXIS fills.

## 1. Big steps (each could change how people mod RE5)
1. **Story maps in the editor** (Research). Enemies, items, props, lighting and triggers for campaign chapters, with the same safety checks.
2. **Stage slots: "make a new map from a story area"** (Research). Turn a campaign area into a Mercenaries map in a guided flow: pick an area, pick the Mercenaries slot it replaces, place starts, enemies, items and a time bonus, then build. Today people do this by renaming files by hand (see the New Stages pack).
3. **Trigger and event editor** (Research). Build new events visually, such as "kill 20 → open gate → spawn boss", on top of the Trigger Graph we already have.
4. **Mod packages** (DONE 2026-12-11: export and one-click install; in-game test pending). One file with your changes, a readme and screenshots. Someone else installs it with one click and the original files are backed up automatically. Conflicting mods are caught before install; mod-conflicts already exists.
5. **Open anyone's custom map** (DONE 2026-12-11, M24: opens a mod's .zip, installs with its files, restores all). Open and render maps made with other tools, and report what's custom in them.

## 2. Look and feel
6. **Fog and light preview in the 3D view** (Known). The values are already read; the view would show them.
7. **Copy a map's whole look onto another map** (Known). For example, the Prison's lighting on Public Assembly.
8. **Majini eye glow and laser sight colour** (Known): these settings are in the lighting files already.
9. **Colour grading and tone sliders** (Research): contrast, colour tint and gamma are in the same files.
10. **Texture swap per map** (Research): repaint a wall or floor of one map from a PNG, for example a snowy or bloody version. TEX format is already partly read.
11. **Sky swap** (Research): use another map's sky.

## 3. Encounters and gameplay
12. **Wave designer** (Known/Research). A timeline of waves (what comes when, how many at once, which boss on which kill count) instead of editing groups one by one.
13. **Difficulty presets** (Known): Easy, Hard and Nightmare in one click. They change enemy health, counts and mixes per mode.
14. **Prop size** (Research, one in-game test).
15. **Test the untried props** (Research, one or two in-game runs).
16. **Enemy patrol paths and "stays in this area"** (Research): the AI routes and areas are in the layout files.
17. **Breakable props with drops** (Research): what a barrel or crate drops when broken.

## 4. For beginners
18. **First-run tour**: a 2-minute guided "move an enemy, build, install".
19. **Undo history you can click back through, with pictures.**
20. **Problem checker before building**, in plain words, for example "an enemy is inside a wall" or "this prop crashes the game".
21. **Screenshots for the mod page**: one click renders the map from good angles.

## 5. Long shots
22. **Live install without restarting the game**, perhaps through the plugin loader above. This needs care: we don't reverse the game's exe, and anything like this must only use public, documented loaders.
23. **New buildings and walls** (importing your own 3D models). The map geometry is baked, so this means writing new model files. It is the biggest step of all.
24. **Co-op checks**: make sure a mod behaves the same for both players online.

## Suggested order
~~Open anyone's custom map~~ (done) → mod packages → fog preview and copy-a-look → story maps → stage slots → wave designer → trigger editor.
