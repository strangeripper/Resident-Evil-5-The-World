namespace RE5Editor.Core.Arc;

/// <summary>
/// Known resource class names. Every name listed here was confirmed by hashing it with
/// <see cref="MtHash.TypeHash"/> and matching a type hash found in the installed game's archives.
/// Unlisted hashes are shown as hexadecimal and preserved untouched.
/// </summary>
public static class ResourceTypes
{
    public const uint Texture = 0x241F5DEB;
    public const uint Model = 0x58A15856;
    public const uint Layout = 0x15302EF4;
    public const uint AiFsm = 0x66B45610;
    public const uint Scheduler = 0x4C0DB839;
    public const uint Collision = 0x51FC779F;
    public const uint NavigationMesh = 0x4EF19843;

    private static readonly Dictionary<uint, string> Names = new[]
    {
        "rTexture", "rModel", "rLayout", "rAIFSM", "rScheduler", "rCollision", "rNavigationMesh",
        "rEffectList", "rEffectAnim", "rRenderTargetTexture", "rSoundRequest", "rSoundStreamRequest",
    }.ToDictionary(MtHash.TypeHash, n => n);

    public static string Describe(uint hash) =>
        Names.TryGetValue(hash, out var n) ? n : $"0x{hash:X8}";

    public static bool TryGetName(uint hash, out string name) => Names.TryGetValue(hash, out name!);
}
