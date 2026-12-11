using RE5Editor.Core.Arc;
using RE5Editor.Core.Stage;

namespace RE5Editor.App;

/// <summary>
/// The BSAA medal from the player's own game, used as the window and taskbar icon and on the welcome screen.
/// It is read at run time from MenuResource.arc (texture id\jpn\buki\buki06_360_NOMIP_BM, the weapon-shop medal:
/// a 320×320 sheet with the medal in the top-left area, found by eye 2026-12-11). Nothing from the game ships with
/// the editor; without the game the editor keeps its own icon.
/// </summary>
public static class GameEmblem
{
    public const string Texture = @"id\jpn\buki\buki06_360_NOMIP_BM";
    private static Bitmap? _medal;
    private static bool _tried;

    /// <summary>The medal on a transparent square, or null when the game or the texture is not there.</summary>
    public static Bitmap? Medal(string archiveDir)
    {
        if (_tried) return _medal;
        _tried = true;
        try
        {
            string path = Path.Combine(archiveDir, "MenuResource.arc");
            if (!File.Exists(path)) return null;
            var arc = ArcArchive.Open(path);
            var e = arc.Find(Texture, ResourceTypes.Texture);
            if (e is null) return null;
            var tex = TexFile.Parse(arc.Extract(e));
            byte[] bgra = DxtDecoder.DecodeBgra(tex);
            int w = tex.Width, h = tex.Height;
            // The medal sits in the top-left of the sheet, with text below it and a glow further right. Above the text
            // (top 78%), the medal ends at the first empty column after it (x 17–256 on the Steam copy; the glow
            // starts at 279), so the whole octagon is kept.
            int rh = h * 78 / 100;
            bool Seen(int x, int y) => bgra[(y * w + x) * 4 + 3] > 40;
            bool ColumnUsed(int x) { for (int y = 0; y < rh; y++) if (Seen(x, y)) return true; return false; }
            int x0 = 0;
            while (x0 < w && !ColumnUsed(x0)) x0++;
            int x1 = x0;
            while (x1 + 1 < w && ColumnUsed(x1 + 1)) x1++;
            int y0 = rh, y1 = -1;
            for (int y = 0; y < rh; y++)
                for (int x = x0; x <= x1; x++)
                    if (Seen(x, y)) { y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); break; }
            if (x0 >= w || y1 < y0) return null;
            using var sheet = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var bd = sheet.LockBits(new Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, sheet.PixelFormat);
            System.Runtime.InteropServices.Marshal.Copy(bgra, 0, bd.Scan0, bgra.Length);
            sheet.UnlockBits(bd);
            int cw = x1 - x0 + 1, ch = y1 - y0 + 1, side = Math.Max(cw, ch);
            var medal = new Bitmap(side, side, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(medal))
                g.DrawImage(sheet, new Rectangle((side - cw) / 2, (side - ch) / 2, cw, ch), new Rectangle(x0, y0, cw, ch), GraphicsUnit.Pixel);
            _medal = medal;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or ArcFormatException or ArgumentException)
        {
            Log.Detail("BSAA medal not found: " + ex.Message);
        }
        return _medal;
    }

    /// <summary>
    /// An icon made from the medal with the sizes Windows asks for (16 to 256 px, each scaled with high quality and
    /// stored as PNG inside the icon), so it stays sharp in the title bar, the taskbar and Alt+Tab.
    /// </summary>
    public static Icon? MakeIcon(Bitmap medal)
    {
        int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];
        var pngs = new List<byte[]>();
        foreach (int s in sizes)
        {
            using var bmp = new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(medal, new Rectangle(0, 0, s, s));
            }
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            pngs.Add(ms.ToArray());
        }
        using var ico = new MemoryStream();
        using (var w = new BinaryWriter(ico, System.Text.Encoding.ASCII, true))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int k = 0; k < sizes.Length; k++)
            {
                w.Write((byte)(sizes[k] >= 256 ? 0 : sizes[k])); w.Write((byte)(sizes[k] >= 256 ? 0 : sizes[k]));
                w.Write((byte)0); w.Write((byte)0); w.Write((short)1); w.Write((short)32);
                w.Write(pngs[k].Length); w.Write(offset);
                offset += pngs[k].Length;
            }
            foreach (var p in pngs) w.Write(p);
        }
        ico.Position = 0;
        return new Icon(ico);
    }
}
