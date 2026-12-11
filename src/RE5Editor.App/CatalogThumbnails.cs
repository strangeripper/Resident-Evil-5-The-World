using RE5Editor.App.Viewport;
using RE5Editor.Core.Stage;

namespace RE5Editor.App;

/// <summary>
/// Small pictures for the catalogue lists. Made once per type with the catalogue's own 3D preview: rendered into the back
/// buffer and read back without swapping, so the preview on screen does not change; the model is loaded on a worker thread
/// first. Kept as PNG files in %LOCALAPPDATA%\RE5StageEditor\Thumbs (on this PC only; pictures of game models are never
/// part of the program or a project).
/// </summary>
internal sealed class CatalogThumbnails : IDisposable
{
    public const int Size = 48;
    private static string Folder => Path.Combine(AppSettings.Folder, "Thumbs", "v2");

    private readonly StageViewport _preview;
    private readonly UnitModelLibrary _lib;
    private readonly ListView _list;
    private readonly ImageList _images = new() { ImageSize = new Size(Size, Size), ColorDepth = ColorDepth.Depth32Bit };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 };
    private readonly Queue<string> _todo = new();
    private readonly HashSet<string> _queued = new(StringComparer.OrdinalIgnoreCase);
    private Task<UnitModel?>? _loading;
    private string? _loadingUnit;

    public event Action<int>? Progress;
    public int Remaining => _todo.Count + (_loadingUnit is null ? 0 : 1);

    public CatalogThumbnails(StageViewport preview, UnitModelLibrary lib, ListView list)
    {
        _preview = preview; _lib = lib; _list = list;
        _list.SmallImageList = _images;
        _timer.Tick += (_, _) => Step();
    }

    private static string FileOf(string unit) => Path.Combine(Folder, unit + ".png");

    /// <summary>Gives each list row its picture (from disk, or queued to be made). Call after filling the list.</summary>
    public void Attach()
    {
        foreach (ListViewItem it in _list.Items)
        {
            if (it.Tag is not string unit) continue;
            if (!_images.Images.ContainsKey(unit))
            {
                if (File.Exists(FileOf(unit)))
                {
                    try { using var fs = File.OpenRead(FileOf(unit)); _images.Images.Add(unit, Image.FromStream(fs)); }
                    catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { Enqueue(unit); }
                }
                else Enqueue(unit);
            }
            it.ImageKey = unit;
        }
        if (_todo.Count > 0) _timer.Start();
    }

    private void Enqueue(string unit) { if (_queued.Add(unit)) _todo.Enqueue(unit); }

    private void Step()
    {
        if (!_preview.IsReady || !_list.IsHandleCreated || _list.FindForm() is not { Visible: true } f || f.WindowState == FormWindowState.Minimized) return;
        if (_loading is null)
        {
            if (_todo.Count == 0) { _timer.Stop(); Progress?.Invoke(0); return; }
            _loadingUnit = _todo.Dequeue();
            string u = _loadingUnit;
            _loading = Task.Run(() => { try { return _lib.GetForCatalog(u); } catch { return null; } });
            return;
        }
        if (!_loading.IsCompleted) return;
        var model = _loading.Result; string unit = _loadingUnit!;
        _loading = null; _loadingUnit = null;
        Bitmap? thumb = null;
        if (model is not null) thumb = Render(unit);
        thumb ??= Blank();
        try { Directory.CreateDirectory(Folder); thumb.Save(FileOf(unit), System.Drawing.Imaging.ImageFormat.Png); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        _images.Images.Add(unit, thumb);
        foreach (ListViewItem it in _list.Items) if (unit.Equals(it.Tag as string, StringComparison.OrdinalIgnoreCase)) { it.ImageKey = ""; it.ImageKey = unit; }
        Progress?.Invoke(Remaining);
    }

    private Bitmap? Render(string unit)
    {
        // Save what the person is looking at, draw the thumbnail into the back buffer only, then put everything back.
        string? pu = _preview.PreviewUnit; int? ps = _preview.PreviewSkin; float py = _preview.PreviewYaw; var cam = _preview.CameraState;
        try
        {
            _preview.PreviewUnit = unit; _preview.PreviewSkin = null; _preview.PreviewYaw = 0.6f;
            _preview.FramePreview();
            using var full = _preview.CaptureImage();
            return Fit(full);
        }
        catch (Exception) { return null; }
        finally
        {
            // The camera orbit (target, distance) is not all in CameraState: frame the person's model again.
            _preview.PreviewUnit = pu; _preview.PreviewSkin = ps; _preview.PreviewYaw = py;
            if (pu is not null) _preview.FramePreview(); else _preview.CameraState = cam;
        }
    }

    /// <summary>Crops to the drawn model (pixels that differ from the background corner) and fits it into the square.</summary>
    private static Bitmap? Fit(Bitmap src)
    {
        var bg = src.GetPixel(1, 1);
        int x0 = src.Width, y0 = src.Height, x1 = -1, y1 = -1;
        var data = src.LockBits(new Rectangle(0, 0, src.Width, src.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        unsafe
        {
            for (int y = 0; y < src.Height; y++)
            {
                uint* row = (uint*)((byte*)data.Scan0 + y * data.Stride);
                for (int x = 0; x < src.Width; x++)
                {
                    uint p = row[x];
                    int dr = Math.Abs((int)((p >> 16) & 255) - bg.R), dg = Math.Abs((int)((p >> 8) & 255) - bg.G), db = Math.Abs((int)(p & 255) - bg.B);
                    if (dr + dg + db > 24) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                }
            }
        }
        src.UnlockBits(data);
        if (x1 < 0) return null;
        int w = x1 - x0 + 1, h = y1 - y0 + 1, side = Math.Max(w, h);
        var dst = new Bitmap(Size, Size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(dst);
        g.Clear(bg);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        float scale = (Size - 4f) / side;
        float dw = w * scale, dh = h * scale;
        g.DrawImage(src, new RectangleF((Size - dw) / 2, (Size - dh) / 2, dw, dh), new Rectangle(x0, y0, w, h), GraphicsUnit.Pixel);
        return dst;
    }

    private static Bitmap Blank()
    {
        var b = new Bitmap(Size, Size);
        using var g = Graphics.FromImage(b);
        g.Clear(Color.FromArgb(40, 41, 45));
        return b;
    }

    public void Dispose() { _timer.Dispose(); _images.Dispose(); }
}
