using System.Numerics;
using RE5Editor.Core.Editing;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Analysis;

/// <summary>
/// Item Catalogue: every item archive (uIt*.arc, uWp*.arc) with the game's own English name (<see cref="GameNames"/>) and a
/// section. The wp_* resource in each uWp archive (<see cref="Tags"/>) is shown for information only: it is not the weapon class
/// (uWp0d, the rocket launcher, is tagged wp_hand).
/// </summary>
public static class ItemCatalog
{
    public static readonly IReadOnlyDictionary<string, string> Tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["uWp01"] = "wp_knif",
        ["uWp02"] = "wp_hand",
        ["uWp03"] = "wp_mach",
        ["uWp04"] = "wp_shot",
        ["uWp05"] = "wp_snip",
        ["uWp06"] = "wp_expl",
        ["uWp07"] = "wp_firl",
        ["uWp08"] = "wp_expl",
        ["uWp09"] = "wp_aslt",
        ["uWp0a"] = "wp_expl",
        ["uWp0b"] = "wp_mgnm",
        ["uWp0c"] = "wp_hand",
        ["uWp0d"] = "wp_hand",
        ["uWp0e"] = "wp_knil",
        ["uWp10"] = "wp_hand",
        ["uWp11"] = "wp_hand",
        ["uWp12"] = "wp_hand",
        ["uWp13"] = "wp_mach",
        ["uWp14"] = "wp_hand",
        ["uWp15"] = "wp_hand",
        ["uWp16"] = "wp_shot",
        ["uWp17"] = "wp_shot",
        ["uWp19"] = "wp_shot",
        ["uWp1a"] = "wp_mgnm",
        ["uWp1b"] = "wp_mgnm",
        ["uWp1c"] = "wp_snip",
        ["uWp1d"] = "wp_aslt",
        ["uWp1e"] = "wp_hand",
        ["uWp1f"] = "wp_hand",
        ["uWp20"] = "wp_snip",
        ["uWp21"] = "wp_firl",
        ["uWp22"] = "wp_elec",
        ["uWp23"] = "wp_knif",
        ["uWp24"] = "wp_hand",
        ["uWp25"] = "wp_hand",
        ["uWp26"] = "wp_hand",
        ["uWp27"] = "wp_hand",
        ["uWp29"] = "wp_hand",
        ["uWp2c"] = "wp_hand",
        ["uWp2d"] = "wp_hand",
        ["uWp2e"] = "wp_hand",
        ["uWp2f"] = "wp_hand",
        ["uWp30"] = "wp_hand",
        ["uWp31"] = "wp_hand",
        ["uWp32"] = "wp_aslt",
        ["uWp33"] = "wp_gtlg",
        ["uWp34"] = "wp_hand",
        ["uWp35"] = "wp_hand",
        ["uWp36"] = "wp_egg",
        ["uWp38"] = "wp_hand",
        ["uWp39"] = "wp_hand",
        ["uWp3a"] = "wp_hand",
        ["uWp3b"] = "wp_hand",
        ["uWp3c"] = "wp_egg",
        ["uWp3d"] = "wp_egg",
        ["uWp3e"] = "wp_egg",
        ["uWp3f"] = "wp_glan",
        ["uWp40"] = "wp_glan",
        ["uWp41"] = "wp_acid",
        ["uWp42"] = "wp_frze",
        ["uWp43"] = "wp_glan",
        ["uWp44"] = "wp_rckt",
        ["uWp45"] = "wp_bldl",
        ["uWp46"] = "wp_gtlg",
        ["uWp47"] = "wp_aslt",
        ["uWp48"] = "wp_gtlg",
        ["uWp49"] = "wp_gtlg",
        ["uWp4c"] = "wp_rckt",
        ["uWp4d"] = "wp_firl",
        ["uWp4e"] = "wp_acid",
        ["uWp4f"] = "wp_elec",
        ["uWp4g"] = "wp_glan",
        ["uWp50"] = "wp_blds",
        ["uWp51"] = "wp_blds",
        ["uWp52"] = "wp_hand",
        ["uWp53"] = "wp_blds",
        ["uWp54"] = "wp_expl",
        ["uWp55"] = "wp_blds",
        ["uWp57"] = "wp_hand",
        ["uWp58"] = "wp_bldl",
        ["uWp59"] = "wp_blds",
        ["uWp5a"] = "wp_blds",
        ["uWp5b"] = "wp_bldl",
        ["uWp5c"] = "wp_firl",
        ["uWp5d"] = "wp_shot",
        ["uWp5e"] = "wp_firs",
        ["uWp5f"] = "wp_blds",
        ["uWp60"] = "wp_shot",
        ["uWp61"] = "wp_shot",
        ["uWp62"] = "wp_hand",
        ["uWp63"] = "wp_shot",
        ["uWp64"] = "wp_shot",
        ["uWp65"] = "wp_elec",
        ["uWp68"] = "wp_elec",
        ["uWp69"] = "wp_blds",
        ["uWp6a"] = "wp_hand",
        ["uWp6c"] = "wp_firl",
        ["uWp6d"] = "wp_expl",
        ["uWp6e"] = "wp_hand",
        ["uWp6f"] = "wp_blds",
        ["uWp71"] = "wp_blds",
        ["uWp72"] = "wp_blds",
        ["uWp73"] = "wp_blds",
        ["uWp74"] = "wp_firl",
        ["uWp75"] = "wp_firl",
        ["uWp76"] = "wp_mach",
        ["uWp77"] = "wp_bldl",
        ["uWp7b"] = "wp_bldl",
        ["uWp80"] = "wp_firs",
        ["uWp81"] = "wp_firs",
        ["uWp83"] = "wp_rckt",
        ["uWp84"] = "wp_gtlg",
        ["uWp85"] = "wp_gtlg",
        ["uWp86"] = "wp_gtlg",
        ["uWp87"] = "wp_gtlg",
        ["uWp89"] = "wp_hand",
        ["uWp8a"] = "wp_rckt",
        ["uWp8b"] = "wp_gtlg",
        ["uIt0608"] = "sunadokei",
    };


    /// <summary>
    /// The game's own English item names, decoded from etc\message\mes_item_e (Msg2Resource_e.arc, MSG2 text, 2026-12-10).
    /// Message index = family base + low byte of the item id: weapons 1 + XX (uWpXX), 02xx → 200, 03xx → 238, 04xx → 257,
    /// 05xx → 386, 06xx → 453 (each base holds "none"/"Nothing"). Checked against the 3D models: ammo box labels (0201–0204),
    /// herbs and spray, gold bars (0403), ring (0417), cranks (0520, 0532 green), vests, uWp0d rocket launcher, uWp0c/25–27
    /// grenade launcher model. Weapon class abbreviations written out (HG → handgun …). Families 00 and 07 have no block.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> GameNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["uIt0201"] = "Handgun ammo", ["uIt0202"] = "Machine gun ammo", ["uIt0203"] = "Shotgun shells", ["uIt0204"] = "Rifle ammo",
        ["uIt0206"] = "Explosive rounds", ["uIt0207"] = "Acid rounds", ["uIt0208"] = "Nitrogen rounds", ["uIt0209"] = "Magnum ammo",
        ["uIt020e"] = "Flame rounds", ["uIt020f"] = "Flash rounds", ["uIt0210"] = "Electric rounds", ["uIt0211"] = "RPG round",
        ["uIt0301"] = "Herb (Green)", ["uIt0302"] = "Herb (Red)", ["uIt0304"] = "First aid spray", ["uIt0305"] = "Herb (Green)",
        ["uIt0306"] = "Herb (Red)", ["uIt0307"] = "Herb (G+G)", ["uIt0309"] = "Herb (G+R)", ["uIt0401"] = "Gold (Large)",
        ["uIt0402"] = "Gold (Small)", ["uIt0403"] = "Gold bars", ["uIt0417"] = "Gold ring", ["uIt0418"] = "Dead bride's necklace",
        ["uIt0419"] = "Venom fang", ["uIt041a"] = "Antique clock", ["uIt041b"] = "Chalice (Silver)", ["uIt041c"] = "Chalice (Gold)",
        ["uIt041d"] = "Idol (Silver)", ["uIt041e"] = "Idol (Gold)", ["uIt041f"] = "Ceremonial mask", ["uIt0420"] = "Ivory relief",
        ["uIt0421"] = "Beetle (Brown)", ["uIt0422"] = "Jewel beetle", ["uIt0423"] = "Royal necklace", ["uIt0424"] = "Jewel bangle",
        ["uIt0425"] = "Beetle (Gold)", ["uIt0426"] = "Beetle (Emerald green)", ["uIt0427"] = "Score star (Small)", ["uIt0428"] = "Score star (Medium)",
        ["uIt0429"] = "Score star (Large)", ["uIt0450"] = "Topaz (Pear)", ["uIt0451"] = "Ruby (Pear)", ["uIt0452"] = "Sapphire (Pear)",
        ["uIt0453"] = "Emerald (Pear)", ["uIt0454"] = "Diamond (Pear)", ["uIt0457"] = "Topaz (Square)", ["uIt0458"] = "Ruby (Square)",
        ["uIt0459"] = "Sapphire (Square)", ["uIt045a"] = "Emerald (Square)", ["uIt045b"] = "Diamond (Square)", ["uIt045e"] = "Topaz (Oval)",
        ["uIt045f"] = "Ruby (Oval)", ["uIt0460"] = "Sapphire (Oval)", ["uIt0461"] = "Emerald (Oval)", ["uIt0462"] = "Diamond (Oval)",
        ["uIt0465"] = "Topaz (Trilliant)", ["uIt0466"] = "Ruby (Trilliant)", ["uIt0467"] = "Sapphire (Trilliant)", ["uIt0468"] = "Emerald (Trilliant)",
        ["uIt0469"] = "Diamond (Trilliant)", ["uIt046c"] = "Power stone", ["uIt046d"] = "Lion heart", ["uIt046e"] = "Blue enigma",
        ["uIt046f"] = "Soul gem", ["uIt0470"] = "Heart of Africa", ["uIt0473"] = "Topaz (Marquise)", ["uIt0474"] = "Ruby (Marquise)",
        ["uIt0475"] = "Sapphire (Marquise)", ["uIt0476"] = "Emerald (Marquise)", ["uIt0477"] = "Diamond (Marquise)", ["uIt047a"] = "Topaz (Brilliant)",
        ["uIt047b"] = "Ruby (Brilliant)", ["uIt047c"] = "Sapphire (Brilliant)", ["uIt047d"] = "Emerald (Brilliant)", ["uIt047e"] = "Diamond (Brilliant)",
        ["uIt0503"] = "Furnace key", ["uIt0506"] = "Port key", ["uIt0507"] = "Hangar keycard A", ["uIt0508"] = "Hangar keycard B",
        ["uIt0509"] = "Old building key", ["uIt050A"] = "Tanker keycard A", ["uIt050E"] = "Sky emblem", ["uIt050F"] = "Earth emblem",
        ["uIt0510"] = "Sea emblem", ["uIt0512"] = "Shaman slate", ["uIt0513"] = "Warrior slate", ["uIt0514"] = "Beast slate",
        ["uIt0515"] = "Raptor slate", ["uIt0516"] = "Crane keycard", ["uIt0517"] = "Tanker keycard B", ["uIt051A"] = "Guard's key",
        ["uIt051B"] = "Bridge keycard", ["uIt0520"] = "Square crank", ["uIt0521"] = "Centaur emblem", ["uIt0522"] = "Password 1",
        ["uIt0523"] = "Password 2", ["uIt0524"] = "Password 3", ["uIt0525"] = "Jail key", ["uIt0526"] = "Gold crest",
        ["uIt0527"] = "Silver crest", ["uIt0528"] = "Heat-sensitive paper", ["uIt0529"] = "Transport area key", ["uIt052A"] = "Emergency exit key",
        ["uIt052B"] = "Sun eater serpent shard", ["uIt052C"] = "Dual-head serpent shard", ["uIt052D"] = "Serpent tail shard", ["uIt052E"] = "Tri-head serpent shard",
        ["uIt052F"] = "Crank (Red)", ["uIt0530"] = "Crank (Blue)", ["uIt0531"] = "Crank (Violet)", ["uIt0532"] = "Crank (Green)",
        ["uIt0601"] = "Melee vest", ["uIt0606"] = "Bulletproof vest", ["uIt0607"] = "Slate map", ["uIt0608"] = "Combo Bonus",
        ["uWp00"] = "Hand-to-hand", ["uWp01"] = "Knife", ["uWp02"] = "M92F (handgun)", ["uWp03"] = "Vz61 (machine gun)",
        ["uWp04"] = "Ithaca M37 (shotgun)", ["uWp05"] = "S75 (rifle)", ["uWp06"] = "Hand grenade", ["uWp07"] = "Incendiary grenade",
        ["uWp08"] = "Flash grenade", ["uWp09"] = "SIG 556 (machine gun)", ["uWp0a"] = "Proximity bomb", ["uWp0b"] = "S&W M29 (magnum)",
        ["uWp0c"] = "Grenade launcher", ["uWp0d"] = "Rocket launcher", ["uWp0e"] = "Knife", ["uWp0f"] = "Longbow",
        ["uWp10"] = "H&K P8 (handgun)", ["uWp11"] = "SIG P226 (handgun)", ["uWp13"] = "H&K MP5 (machine gun)", ["uWp15"] = "Gatling gun",
        ["uWp16"] = "M3 (shotgun)", ["uWp17"] = "Jail Breaker (shotgun)", ["uWp19"] = "Hydra (shotgun)", ["uWp1a"] = "L. Hawk (magnum)",
        ["uWp1b"] = "S&W M500 (magnum)", ["uWp1c"] = "H&K PSG-1 (rifle)", ["uWp1d"] = "AK-74 (machine gun)", ["uWp1e"] = "M93R (handgun)",
        ["uWp1f"] = "Px4 (handgun)", ["uWp20"] = "Dragunov SVD (rifle)", ["uWp21"] = "Flamethrower", ["uWp22"] = "Stun rod",
        ["uWp23"] = "Knife", ["uWp24"] = "Knife", ["uWp25"] = "Grenade launcher (explosive)", ["uWp26"] = "Grenade launcher (acid)",
        ["uWp27"] = "Grenade launcher (nitrogen)", ["uWp29"] = "Samurai Edge (handgun)", ["uWp2f"] = "Gun turret", ["uWp30"] = "Lantern",
        ["uWp34"] = "L.T.D.", ["uWp35"] = "RPG-7 NVS", ["uWp36"] = "Egg (Rotten)", ["uWp37"] = "Hand-to-hand",
        ["uWp39"] = "Grenade launcher (flame)", ["uWp3a"] = "Grenade launcher (flash)", ["uWp3b"] = "Grenade launcher (electric)", ["uWp3c"] = "Egg (White)",
        ["uWp3d"] = "Egg (Brown)", ["uWp3e"] = "Egg (Gold)", ["uWp50"] = "Adze", ["uWp51"] = "Sickle",
        ["uWp52"] = "Bow gun", ["uWp53"] = "Shovel", ["uWp54"] = "Dynamite", ["uWp55"] = "Machete",
        ["uWp57"] = "Grenade launcher", ["uWp58"] = "Giant ax", ["uWp59"] = "Steel pipe", ["uWp5a"] = "Bottle",
        ["uWp5b"] = "Chainsaw", ["uWp5d"] = "Gatling gun", ["uWp5e"] = "Torch", ["uWp5f"] = "Spear",
        ["uWp60"] = "Shield", ["uWp61"] = "Shield", ["uWp62"] = "Bow", ["uWp63"] = "Shield",
        ["uWp64"] = "Morning star", ["uWp65"] = "Stun rod", ["uWp68"] = "Rocket launcher", ["uWp69"] = "Adze",
        ["uWp6a"] = "Machine gun", ["uWp6c"] = "Molotov cocktail", ["uWp6d"] = "Hand grenade", ["uWp6e"] = "Flash grenade",
        ["uWp6f"] = "Spear", ["uWp71"] = "Pickax", ["uWp72"] = "Club", ["uWp73"] = "Wrench",
        ["uWp74"] = "Bomb", ["uWp75"] = "Megaphone", ["uWp76"] = "Machine gun",
    };

    /// <summary>Catalogue sections, in display order.</summary>
    public enum Category { Weapons, Grenades, Ammo, Healing, Treasure, KeyItems, EnemyWeapons, Other }

    public static string CategoryName(Category c) => c switch
    {
        Category.Weapons => "Weapons", Category.Grenades => "Grenades and mines", Category.Ammo => "Ammo",
        Category.Healing => "Healing", Category.Treasure => "Treasure", Category.KeyItems => "Keys, cranks and documents",
        Category.EnemyWeapons => "Weapons enemies carry",
        _ => "Other (vests, combo bonus, unsorted)",
    };

    /// <summary>
    /// Section of an item type. uWp: the game's weapon class tag (wp_expl = grenades/mines; wp_egg = eggs, which heal).
    /// uIt: the second byte of the item id, checked by looking at the models of every family (2026-12-10): 02 ammo boxes,
    /// 03 herbs/spray/vials, 04 gold, gems, rings, 05 keys and levers, 07 papers and files; 06 vests and the hourglass.
    /// </summary>
    public static Category CategoryOf(string unit)
    {
        if (unit.StartsWith("uWp", StringComparison.OrdinalIgnoreCase))
        {
            // 0x50 and up: weapons the enemies carry (adze, sickle, shields …; message block after the player's weapons).
            string n = GameNames.GetValueOrDefault(unit) ?? "";
            if (n.Contains("grenade", StringComparison.OrdinalIgnoreCase) && !n.Contains("launcher", StringComparison.OrdinalIgnoreCase)
                || n is "Proximity bomb" or "Dynamite" or "Molotov cocktail" or "Bomb") return Category.Grenades;
            if (n.StartsWith("Egg", StringComparison.Ordinal)) return Category.Healing;
            return int.TryParse(unit.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out int x) && x >= 0x50 ? Category.EnemyWeapons : Category.Weapons;
        }
        if (unit.Length >= 5 && unit.StartsWith("uIt", StringComparison.OrdinalIgnoreCase))
            return unit.Substring(3, 2) switch
            {
                "02" => Category.Ammo, "03" => Category.Healing, "04" => Category.Treasure, "05" or "07" => Category.KeyItems, _ => Category.Other,
            };
        return Category.Other;
    }

    public sealed record Entry(string UnitClass, string Name, bool OnThisMap, int OnMap, bool NameKnown)
    {
        public Category Category => CategoryOf(UnitClass);
    }

    public static IReadOnlyList<string> UnitClasses(string archiveDir) =>
        Directory.Exists(archiveDir)
            ? Directory.GetFiles(archiveDir, "u*.arc").Select(Path.GetFileNameWithoutExtension).OfType<string>()
                       .Where(n => StageDocument.ItemIdFor(n) is not null).Order(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

    /// <summary>A name the user gave, else the category from the game's tag, else null.</summary>
    public static string? NameOf(string unit, IReadOnlyDictionary<string, string>? userNames = null)
    {
        if (userNames is not null && userNames.TryGetValue(unit, out var u) && !string.IsNullOrWhiteSpace(u)) return u;
        return GameNames.GetValueOrDefault(unit);
    }

    public static IReadOnlyList<Entry> Build(IEnumerable<string> units, StageDocument? stage, string? variant, IReadOnlyDictionary<string, string>? userNames = null)
    {
        var onMap = stage is null || variant is null ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Item && !e.IsAdded)
                   .GroupBy(e => e.UnitClass, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        return units.Select(c =>
            {
                string? n = NameOf(c, userNames);
                return new Entry(c, n ?? "(not named yet)", onMap.ContainsKey(c), onMap.GetValueOrDefault(c), n is not null);
            })
            .OrderBy(e => e.Category).ThenByDescending(e => e.OnThisMap).ThenByDescending(e => e.NameKnown)
            .ThenBy(e => e.UnitClass, StringComparer.OrdinalIgnoreCase).ToList();
    }
}

/// <summary>
/// Item Catalogue → "Add to map": a copy of an item record of the current mode (one of the same type if there is one, else
/// any item record), given the chosen type (mUnitClass + ItemId, as the verified item type change, M3) and placed at
/// <c>position</c>. Item copies are standalone records (M6).
/// </summary>
public sealed class AddItemCommand : IEditCommand
{
    private readonly StageDocument _stage;
    private readonly DuplicateEntitiesCommand _dup;
    private readonly string? _retype;

    private AddItemCommand(StageDocument stage, DuplicateEntitiesCommand dup, string? retype, string unit)
    { _stage = stage; _dup = dup; _retype = retype; Description = $"Add {unit}"; }

    public string Description { get; }
    public PlacedEntity? Created => _dup.Created.FirstOrDefault();

    public static PlacedEntity? Source(StageDocument stage, string variant, string unit)
    {
        var items = stage.Entities.Where(e => e.Variant == variant && e.Kind == EntityKind.Item && !e.IsAdded && e.InfoClass == "cSetInfoItem"
                                              && StageDocument.CanDuplicate(e)).OrderBy(e => e.Id, StringComparer.Ordinal).ToList();
        return items.FirstOrDefault(e => e.UnitClass.Equals(unit, StringComparison.OrdinalIgnoreCase))
               ?? items.FirstOrDefault(e => e.Info.Children("mItemSet").Count() == 1);
    }

    public static bool CanAdd(StageDocument stage, string variant, string unit) =>
        StageDocument.ItemIdFor(unit) is not null && Source(stage, variant, unit) is not null;

    public static AddItemCommand Create(StageDocument stage, string variant, string unit, Vector3 position)
    {
        if (StageDocument.ItemIdFor(unit) is null) throw new ArgumentException($"{unit} is not an item type.");
        var src = Source(stage, variant, unit) ?? throw new InvalidOperationException("This game mode has no item record to copy.");
        var dup = new DuplicateEntitiesCommand(stage, [src], position - src.Position);
        return new AddItemCommand(stage, dup, src.UnitClass.Equals(unit, StringComparison.OrdinalIgnoreCase) ? null : unit, unit);
    }

    public void Do()
    {
        bool first = _dup.Created.Count == 0;
        _dup.Do();
        if (first && _retype is not null && Created is { } e) _stage.SetUnitClass(e, _retype);
    }

    public void Undo() => _dup.Undo();
}
