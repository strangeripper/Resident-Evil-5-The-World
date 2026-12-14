using RE5Editor.Core.Analysis;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Editing;

/// <summary>
/// Plain-language help for adding things to story maps (variant "(root)"): what can be added, how it shows up in game, and
/// why an add button is off. Facts from docs/STORY_TRIGGERS.md and in-game tests M30–M36.
/// </summary>
public static class StoryHelp
{
    public const string Story = "(root)";

    public static bool IsStory(string variant) => variant == Story;

    /// <summary>One line for the log when a story map is opened.</summary>
    public static string Summary(StageDocument stage)
    {
        var can = new List<string>();
        var cannot = new List<string>();
        (stage.HasTriggerTable && AddEnemyCommand.StoryPoolAny(stage) ? can : cannot).Add("enemies");
        (stage.Entities.Any(e => e.Variant == Story && e.Kind == EntityKind.Item && e.InfoClass == "cSetInfoItem" && !e.IsAdded) ? can : cannot).Add("items");
        (stage.Entities.Any(e => e.Variant == Story && e.InfoClass == PropCatalog.InfoClass && !e.IsAdded && e.UnitClass != "uIm") ? can : cannot).Add("props");
        string s = "Story map. ";
        if (can.Count > 0) s += $"You can add {Join(can)}. ";
        if (can.Contains("enemies"))
            s += "Added enemies appear when the player walks into the light blue box around them (stretch it by its corners or sides). ";
        var still = can.Where(k => k != "enemies").ToList();
        if (still.Count > 0) s += $"{char.ToUpper(Join(still)[0])}{Join(still)[1..]} are there from the start. ";
        if (cannot.Count > 0) s += $"This map has no {Join(cannot)} of its own, and the game ignores {(cannot.Count == 1 ? "that kind" : "those kinds")} when added here, so {(cannot.Count == 1 ? "it is" : "they are")} off.";
        return s.TrimEnd();
    }

    /// <summary>Why an enemy can't be added on this story map, in plain words (null when it can).</summary>
    public static string? WhyNoEnemy(StageDocument stage, string unit)
    {
        if (AddEnemyCommand.CanAdd(stage, Story, unit)) return null;
        if (!stage.HasTriggerTable) return "This map has no trigger boxes, so the game can't bring in enemies added here.";
        if (!AddEnemyCommand.StoryPoolAny(stage)) return "This map has no enemies of its own to copy from, and the game ignores new enemy files.";
        return "This enemy can't be made from the enemies this map has.";
    }

    public static string? WhyNoItem(StageDocument stage, string unit)
    {
        if (AddItemCommand.CanAdd(stage, Story, unit)) return null;
        return StageDocument.ItemIdFor(unit) is null ? "This is not an item the game can place."
             : "This map has no items of its own to copy from, and the game ignores items added to such maps.";
    }

    public static string? WhyNoProp(StageDocument stage, string unit)
    {
        if (AddPropCommand.CanAdd(stage, Story, unit)) return null;
        return PropCatalog.CrashesGame(unit) ? "Vehicles from story scenes crashed the game, so they can't be added."
             : "This map has no plain props of its own to copy from, and the game ignores props added to such maps.";
    }

    private static string Join(List<string> l) => l.Count <= 1 ? string.Concat(l) : string.Join(", ", l.Take(l.Count - 1)) + " and " + l[^1];
}
