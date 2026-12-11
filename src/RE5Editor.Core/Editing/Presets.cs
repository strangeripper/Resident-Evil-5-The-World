using System.Text.Json;
using RE5Editor.Core.Stage;

namespace RE5Editor.Core.Editing;

/// <summary>Runs several commands as one undo step (undone in reverse order).</summary>
public sealed class CompositeCommand(string description, IReadOnlyList<IEditCommand> parts) : IEditCommand
{
    public string Description { get; } = description;
    public void Do() { foreach (var c in parts) c.Do(); }
    public void Undo() { for (int i = parts.Count - 1; i >= 0; i--) parts[i].Undo(); }
}

/// <summary>
/// A reusable encounter preset: spawn group settings applied to every spawn group of the chosen variant, on any map.
/// Only fields listed in <see cref="SpawnGroup.Settings"/> are allowed; values go through the same validation as manual
/// edits. Stored as JSON (name + field → value).
/// </summary>
public sealed class EncounterPreset
{
    public required string Name { get; init; }
    public string Description { get; init; } = "";
    public Dictionary<string, string> GroupFields { get; init; } = [];

    /// <summary>Built-in presets. Values stay inside what the game data itself uses (merceex keeps up to 40 at once).</summary>
    public static IReadOnlyList<EncounterPreset> BuiltIn { get; } =
    [
        new() { Name = "Horde", Description = "Up to 20 enemies at once, 4 per wave.",
                GroupFields = new() { ["mKeepEmNum"] = "20", ["mAddEmNum"] = "4" } },
        new() { Name = "No Mercy style", Description = "Up to 35 enemies at once, like the game's 'merceex' data.",
                GroupFields = new() { ["mKeepEmNum"] = "35" } },
        new() { Name = "Relaxed", Description = "Up to 6 enemies at once, 1 per wave, 4 s between waves.",
                GroupFields = new() { ["mKeepEmNum"] = "6", ["mAddEmNum"] = "1", ["mWaitTimer"] = "4" } },
    ];

    /// <summary>One undoable command that applies the preset to the groups (throws ArgumentException on bad values).</summary>
    public IEditCommand CreateCommand(IReadOnlyList<SpawnGroup> groups)
    {
        if (groups.Count == 0) throw new ArgumentException("This variant has no spawn groups.");
        var parts = GroupFields.Select(kv => (IEditCommand)new SetGroupFieldCommand(groups, kv.Key, kv.Value)).ToList();
        return new CompositeCommand($"Apply preset '{Name}' to {groups.Count} spawn groups", parts);
    }

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
    public static EncounterPreset FromJson(string json) =>
        JsonSerializer.Deserialize<EncounterPreset>(json) ?? throw new InvalidDataException("Empty preset.");

    /// <summary>A preset capturing the current values of the given group (for "Save as preset").</summary>
    public static EncounterPreset Capture(string name, SpawnGroup g) => new()
    {
        Name = name, Description = $"Captured from {g.DisplayName}",
        GroupFields = SpawnGroup.Settings.Where(s => g.Get(s.Field) is not null).ToDictionary(s => s.Field, s => g.Get(s.Field)!),
    };
}
