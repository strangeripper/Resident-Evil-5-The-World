using RE5Editor.Core.Arc;
using RE5Editor.Core.Stage;
using RE5Editor.Core.Xfs;

namespace RE5Editor.Core.Game;

/// <summary>A story map: its chapter, the area name the game uses for it, and how sure the label is.</summary>
/// <param name="Sure">True when the label rests on hard evidence (see Evidence); false when it follows the game's own area order only.</param>
public sealed record StoryMap(string Id, string Group, string Chapter, string Area, bool Sure, string Evidence);

/// <summary>
/// Names for the story maps. Area names are the game's own (its save-screen area list in mes_system_e, decoded 2026-12-11);
/// the order and the pictures are the game's own (the chapter-select layout id\jpn\menu\top07 in MenuResource.arc lists one
/// picture per map id, in play order). Chapters come from the game's chapter-select list (first area of each chapter).
/// Each label is checked against what the map holds (bosses, special objects) and against the Mercenaries maps built on the
/// same scenery (shared textures). See docs/RESEARCH.md "Story map names".
/// </summary>
public static class StoryCatalog
{
    private static StoryMap M(string id, string group, string ch, string area, bool sure, string ev) => new(id, group, ch, area, sure, ev);

    public static readonly IReadOnlyList<StoryMap> Maps =
    [
        M("s100", "Chapter 1", "1-1", "Civilian Checkpoint", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); first map of the game's order; townspeople cutscene, player start"),
        M("s115", "Chapter 1", "1-1", "Back Alley", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s116", "Chapter 1", "1-1", "Back Alley", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s114", "Chapter 1", "1-1", "Public Assembly", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 97% of the Mercenaries Public Assembly textures; 169 Majini, Executioners"),
        M("s102", "Chapter 1", "1-2", "Urban District", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s117", "Chapter 1", "1-2", "Abandoned Building", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s103", "Chapter 1", "1-2", "Furnace Facility", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); holds the Uroboros boss that ends chapter 1-2"),
        M("s118", "Chapter 2", "2-1", "Storage Facility", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); chapter select starts 2-1 here"),
        M("s104", "Chapter 2", "2-1", "The Bridge", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s113", "Chapter 2", "2-1", "The Port", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s105", "Chapter 2", "2-1", "Shanty Town", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s106", "Chapter 2", "2-2", "Train Yard", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s119", "Chapter 2", "2-2", "Train Station", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); chapter select starts 2-2 here"),
        M("s107", "Chapter 2", "2-2", "The Mines", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 79% of the Mercenaries Mines textures"),
        M("s108", "Chapter 2", "2-2", "Mining Area", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); holds the Popokarimu boss"),
        M("s109", "Chapter 2", "2-3", "Savanna", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 222 motorcycle Majini and the truck"),
        M("s111", "Chapter 2", "2-3", "The Port (Night)", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); holds the Ndesu boss"),
        M("s200", "Chapter 3", "3-1", "Marshlands", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); crocodiles"),
        M("s202", "Chapter 3", "3-1", "Village", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 82% of the Mercenaries Village textures"),
        M("s201", "Chapter 3", "3-2", "Execution Ground", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); chapter select starts 3-2 here"),
        M("s207", "Chapter 3", "3-3", "Oil Field: Refinery", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s203", "Chapter 3", "3-3", "Oil Field: Control Facility", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s209", "Chapter 3", "3-3", "Oil Field: Drilling Facilities", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s204", "Chapter 3", "3-3", "Patrol Boat", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); flying Kipepeo and crouch points of the boat ride"),
        M("s205", "Chapter 3", "3-3", "Oil Field: Dock", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); one boss and a boat (Irving)"),
        M("s313", "Chapter 4", "4-1", "Caves", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); spider plaga"),
        M("s300", "Chapter 4", "4-1", "Ancient Village", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s301", "Chapter 4", "4-1", "Labyrinth", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s302", "Chapter 4", "4-2", "Worship Area", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 77% of the Mercenaries Ancient Ruins textures; chapter select starts 4-2 at the Worship Area"),
        M("s303", "Chapter 4", "4-2", "Pyramid", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); laser traps"),
        M("s312", "Chapter 5", "5-1", "Underground Garden", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); chapter select starts 5-1 here"),
        M("s305", "Chapter 5", "5-1", "Progenitor Virus House", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Lickers"),
        M("s304", "Chapter 5", "5-2", "Experimental Facility", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); shares the Mercenaries Experimental Facility textures"),
        M("s310", "Chapter 5", "5-2", "Power Station", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s307", "Chapter 5", "5-2", "Missile Area 1st Floor", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 80% of the Mercenaries Missile Area textures"),
        M("s316", "Chapter 5", "5-3", "Uroboros Research Facility", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); chapter select starts 5-3 here"),
        M("s308", "Chapter 5", "5-3", "Experimental Facility Passage", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Uroboros Mkono boss"),
        M("s314", "Chapter 5", "5-3", "Missile Area 2nd Floor", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 78% of the Mercenaries Missile Area textures"),
        M("s315", "Chapter 5", "5-3", "Moving Platform", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s311", "Chapter 5", "5-3", "Monarch Room Entrance", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s309", "Chapter 5", "5-3", "Monarch Room", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Wesker and Jill boss fight"),
        M("s500", "Chapter 6", "6-1", "Ship Deck", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); 84% of the Mercenaries Ship Deck textures"),
        M("s501", "Chapter 6", "6-1", "Ship Hold", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04)"),
        M("s503", "Chapter 6", "6-2", "Main Deck", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Uroboros objects"),
        M("s504", "Chapter 6", "6-2", "Bridge", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Uroboros objects"),
        M("s511", "Chapter 6", "6-2", "Bridge Deck", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Uroboros Aheri boss"),
        M("s512", "Chapter 6", "6-2", "Bridge", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Uroboros Aheri boss"),
        M("s505", "Chapter 6", "6-3", "Hangar", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); the game's picture shows the hangar; 171 soldiers, Reapers, Gatling Majini"),
        M("s506", "Chapter 6", "6-3", "Inside the Bomber", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Wesker boss"),
        M("s508", "Chapter 6", "6-3", "Volcano", true, "game area list (mes_system_e) in save-screen map order (MenuResource top04); Wesker final-battle form"),
        M("s700", "Lost in Nightmares", "DLC", "The Spencer Estate", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; Guardian of Insanity; DLC text names the estate"),
        M("s701", "Lost in Nightmares", "DLC", "The Spencer Estate · inside", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; Guardian of Insanity, rats"),
        M("s705", "Lost in Nightmares", "DLC", "The Spencer Estate · underground", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; Guardian of Insanity, giant spiders, snakes"),
        M("s706", "Lost in Nightmares", "DLC", "The Spencer Estate · Spencer's room", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; Spencer"),
        M("s702", "Desperate Escape", "DLC", "Desperate Escape · town and soldier Majini", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; town and soldier Majini together, as in Desperate Escape"),
        M("s703", "Desperate Escape", "DLC", "Desperate Escape · 590 enemies", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; 590 enemies"),
        M("s704", "Desperate Escape", "DLC", "Desperate Escape · Gatling and red-hood Executioners", true, "episode from its own enemies; the game names one area per episode (Msg2 mes_system_e); text after the dot describes the map; DLC text names the Dock Area; Gatling and red-hood Executioners"),
        M("s800", "Other maps", "", "Built on the Public Assembly scenery", true, "most textures and models from s114"),
        M("s801", "Other maps", "", "Built on The Bridge scenery", true, "models from s104"),
        M("s802", "Other maps", "", "Built on the Drilling Facilities scenery", true, "models from s209"),
        M("s804", "Other maps", "", "Built on the Public Assembly scenery", true, "models from s114"),
    ];

    public static StoryMap? Find(string id) => Maps.FirstOrDefault(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    /// <summary>One-line label for menus and titles, e.g. "1-1  Public Assembly".</summary>
    public static string Label(StoryMap m) => (m.Chapter is "" or "DLC" ? "" : m.Chapter + "  ") + m.Area + (m.Sure ? "" : " (likely)");

    /// <summary>
    /// The game's own picture of each story map: the chapter-select layout in MenuResource.arc names one sprite per map id,
    /// with a texture and a rectangle. Returns id → (texture entry path, left, top, right, bottom). Empty if not found.
    /// </summary>
    public static Dictionary<string, (string Texture, int L, int T, int R, int B)> PictureRects(ArcArchive menu)
    {
        var result = new Dictionary<string, (string, int, int, int, int)>(StringComparer.OrdinalIgnoreCase);
        var layout = menu.Entries.FirstOrDefault(e => e.Path.EndsWith(@"menu\top07", StringComparison.OrdinalIgnoreCase));
        if (layout is null) return result;
        byte[] d = menu.Extract(layout);
        if (!XfsDocument.IsXfs(d)) return result;
        foreach (var o in XfsDocument.Parse(d).Root.Descendants())
        {
            string? name = o.GetString("mName");
            if (name is null || !System.Text.RegularExpressions.Regex.IsMatch(name, @"^s\d{3}$")) continue;
            if (o.Field("mImageRect") is not { Values: [byte[] r] } || r.Length < 16) continue;
            if (o.Field("mprTexture") is not { Values: [XfsResourceRef { Path: { } p }] }) continue;
            int I(int k) => BitConverter.ToInt32(r, k * 4);
            result[name] = (System.Text.Encoding.ASCII.GetString(p).TrimEnd('\0'), I(0), I(1), I(2), I(3));
        }
        return result;
    }
}
