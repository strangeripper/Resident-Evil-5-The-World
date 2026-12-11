namespace RE5Editor.Core.Arc;

/// <summary>
/// MT Framework type hash: JAMCRC (bitwise-NOT CRC-32/IEEE) of the class name, masked to 31 bits.
/// Verified locally: "rTexture" -> 0x241F5DEB, "rModel" -> 0x58A15856, "rLayout" -> 0x15302EF4.
/// </summary>
public static class MtHash
{
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    public static uint JamCrc(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFFu;
        foreach (byte b in data)
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc;
    }

    public static uint TypeHash(string className) =>
        JamCrc(System.Text.Encoding.ASCII.GetBytes(className)) & 0x7FFFFFFFu;
}
