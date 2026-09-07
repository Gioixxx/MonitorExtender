using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MonitorExtender.Server;

/// <summary>
/// Disegna il cursore di sistema su un Graphics qualsiasi. Ne' CopyFromScreen (GDI) ne' la
/// Desktop Duplication (DXGI) includono il cursore nel frame catturato: lo compone il
/// compositore di Windows sopra il framebuffer, non lo si trova in nessuna delle due sorgenti.
/// Va disegnato a mano da entrambi i capturer, quindi vive qui invece che dentro uno dei due.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class CursorOverlay
{
    /// <summary>
    /// Dove e cosa e' stato disegnato. Serve a chi vuole rimettere a posto quell'area senza
    /// ricopiare l'intero frame: <see cref="Bounds"/> e' il rettangolo coperto,
    /// <see cref="Cursor"/> distingue un cursore che ha cambiato forma restando fermo.
    /// Bounds vuoto significa nessun disegno (puntatore nascosto o fuori dal monitor).
    /// </summary>
    public readonly record struct Drawn(Rectangle Bounds, nint Cursor);

    /// <summary>
    /// offsetX/offsetY sono l'angolo del monitor catturato in coordinate del desktop virtuale
    /// (vedi IScreenSource.OffsetX/Y): GetCursorInfo riporta sempre coordinate del desktop
    /// intero, quindi vanno sottratte per finire nello spazio locale del bitmap catturato.
    /// Zero per il primario, dove desktop virtuale e bitmap catturato coincidono.
    /// </summary>
    public static Drawn Draw(Graphics graphics, int offsetX = 0, int offsetY = 0)
    {
        var cursor = new CursorInfo { cbSize = Marshal.SizeOf<CursorInfo>() };
        if (!GetCursorInfo(out cursor) || cursor.flags != CursorShowing) return default;
        if (!GetIconInfo(cursor.hCursor, out var iconInfo)) return default;

        try
        {
            // GetCursorInfo da' l'angolo dell'icona, non il punto cliccabile: va corretto con
            // l'hotspot, altrimenti il cursore disegnato risulta spostato rispetto al vero click.
            var x = cursor.screenPos.X - offsetX - iconInfo.xHotspot;
            var y = cursor.screenPos.Y - offsetY - iconInfo.yHotspot;
            var hdc = graphics.GetHdc();
            try
            {
                DrawIconEx(hdc, x, y, cursor.hCursor, 0, 0, 0, nint.Zero, DiNormal);
            }
            finally
            {
                graphics.ReleaseHdc(hdc);
            }

            var size = MeasureIcon(iconInfo);
            return new Drawn(new Rectangle(x, y, size.Width, size.Height), cursor.hCursor);
        }
        finally
        {
            // GetIconInfo alloca due bitmap GDI: senza liberarle qui si perdono handle a ogni frame.
            if (iconInfo.hbmMask != nint.Zero) DeleteObject(iconInfo.hbmMask);
            if (iconInfo.hbmColor != nint.Zero) DeleteObject(iconInfo.hbmColor);
        }
    }

    /// <summary>
    /// Dimensione reale dell'icona, chiesta alla bitmap che la contiene. La misura standard di
    /// sistema (SM_CXCURSOR) sarebbe piu' semplice ma sbaglia sui cursori ingranditi e su
    /// quelli personalizzati, e un rettangolo troppo piccolo lascerebbe sullo schermo la coda
    /// del cursore precedente. Un cursore monocromatico non ha hbmColor: la sua maschera
    /// contiene AND e XOR impilate, quindi vale la meta' dell'altezza.
    /// </summary>
    private static Size MeasureIcon(IconInfo icon)
    {
        var handle = icon.hbmColor != nint.Zero ? icon.hbmColor : icon.hbmMask;
        if (handle == nint.Zero || GetObject(handle, Marshal.SizeOf<Bitmap32>(), out var bitmap) == 0)
            return new Size(GetSystemMetrics(SmCxCursor), GetSystemMetrics(SmCyCursor));

        var height = icon.hbmColor != nint.Zero ? bitmap.bmHeight : bitmap.bmHeight / 2;
        return new Size(bitmap.bmWidth, height);
    }

    private const int CursorShowing = 1;
    private const uint DiNormal = 0x0003;
    private const int SmCxCursor = 13;
    private const int SmCyCursor = 14;

    /// <summary>I primi campi di BITMAP: bastano larghezza e altezza.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Bitmap32
    {
        public int bmType;
        public int bmWidth;
        public int bmHeight;
        public int bmWidthBytes;
        public ushort bmPlanes;
        public ushort bmBitsPixel;
        public nint bmBits;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CursorInfo
    {
        public int cbSize;
        public int flags;
        public nint hCursor;
        public Point screenPos;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)] public bool fIcon;
        public int xHotspot;
        public int yHotspot;
        public nint hbmMask;
        public nint hbmColor;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorInfo(out CursorInfo pci);

    [DllImport("user32.dll")]
    private static extern bool GetIconInfo(nint hIcon, out IconInfo piconinfo);

    [DllImport("user32.dll")]
    private static extern bool DrawIconEx(nint hdc, int xLeft, int yTop, nint hIcon,
        int cxWidth, int cyHeight, uint istepIfAniCur, nint hbrFlickerFreeDraw, uint diFlags);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(nint hObject);

    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")]
    private static extern int GetObject(nint hObject, int size, out Bitmap32 result);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
