using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Vortice.DXGI;

namespace MonitorExtender.Server;

/// <summary>
/// Elenca le uscite video tramite DXGI (sola lettura, nessun tentativo di duplicazione — quello
/// resta compito di DuplicationCapturer.Diagnose) e risolve la chiave di monitor salvata in
/// LiveSettings alla voce corrispondente.
///
/// Il rilevamento del primario non si fida della posizione (DesktopCoordinates a (0,0)): durante
/// un cambio di configurazione piu' uscite potrebbero trovarsi momentaneamente all'origine. Si
/// chiede invece a Windows direttamente con MonitorFromPoint + GetMonitorInfo, e si confronta il
/// nome del device (es. "\\.\DISPLAY1") con quello che DXGI riporta per ciascuna uscita.
/// </summary>
[SupportedOSPlatform("windows")]
public static class MonitorEnumerator
{
    /// <summary>Tutte le uscite, comprese quelle non collegate al desktop (utile in diagnostica).</summary>
    public static IReadOnlyList<MonitorInfo> Enumerate()
    {
        var primaryDevice = PrimaryDeviceName();
        var result = new List<MonitorInfo>();

        using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
        for (uint a = 0; ; a++)
        {
            if (factory.EnumAdapters1(a, out var adapter).Failure) break;
            using (adapter)
            {
                var adapterName = adapter.Description1.Description.Trim();

                for (uint o = 0; ; o++)
                {
                    if (adapter.EnumOutputs(o, out var output).Failure) break;
                    using (output)
                    {
                        var description = output.Description;
                        var bounds = description.DesktopCoordinates;
                        var width = bounds.Right - bounds.Left;
                        var height = bounds.Bottom - bounds.Top;
                        var isPrimary = primaryDevice != null &&
                            string.Equals(description.DeviceName, primaryDevice, StringComparison.OrdinalIgnoreCase);

                        // Controllo di coerenza, solo loggato: se l'origine (0,0) non concorda
                        // con quanto dice Windows, il rilevamento del primario va rivisto.
                        if (description.AttachedToDesktop && isPrimary != (bounds.Left == 0 && bounds.Top == 0))
                        {
                            Log.Write($"[monitor] rilevamento primario in disaccordo su {description.DeviceName}: " +
                                      $"Windows={isPrimary} origine=({bounds.Left},{bounds.Top})");
                        }

                        result.Add(new MonitorInfo(
                            a, o, description.DeviceName,
                            $"{adapterName} — {width}x{height}",
                            bounds.Left, bounds.Top, width, height,
                            isPrimary, description.AttachedToDesktop));
                    }
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Risolve una chiave salvata (il DeviceName) all'uscita corrispondente, solo se ancora
    /// collegata al desktop. Null (chiave assente o non piu' valida) significa "primario",
    /// lo stesso comportamento di oggi.
    /// </summary>
    public static MonitorInfo? Resolve(string? key)
    {
        if (key == null) return null;
        return Enumerate().FirstOrDefault(m =>
            m.AttachedToDesktop && string.Equals(m.DeviceName, key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Il DeviceName Windows del monitor primario (es. "\\.\DISPLAY1"), o null se non determinabile.</summary>
    internal static string? PrimaryDeviceName()
    {
        var handle = MonitorFromPoint(default, MonitorDefaultToPrimary);
        if (handle == nint.Zero) return null;

        var info = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
        return GetMonitorInfo(handle, ref info) ? info.szDevice : null;
    }

    private const uint MonitorDefaultToPrimary = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(Point pt, uint dwFlags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(nint hMonitor, ref MonitorInfoEx lpmi);
}
