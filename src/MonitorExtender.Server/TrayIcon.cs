using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace MonitorExtender.Server;

/// <summary>
/// Icona vicino all'orologio: l'unico modo per accorgersi che il server c'e' e per fermarlo,
/// visto che avviandosi da solo non ha ne' finestra ne' console.
///
/// L'icona e' disegnata a runtime invece di essere un file: sono due rettangoli, e un asset
/// binario nel repository andrebbe mantenuto in due dimensioni senza dare nulla in cambio.
/// I colori sono gli stessi dell'app — ambra quando qualcuno guarda, grigio quando nessuno.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TrayIcon : IDisposable
{
    private static readonly Color Signal = Color.FromArgb(0xF2, 0xA3, 0x3C);
    private static readonly Color Idle = Color.FromArgb(0x8B, 0x95, 0xA3);

    private static readonly string VddControlPath =
        Path.Combine(AppContext.BaseDirectory, "thirdparty", "vdd", "VDD Control.exe");

    private readonly StreamOptions _options;
    private readonly LiveSettings _settings;
    private readonly FrameBroker _broker;
    private readonly UsbLinkWatcher? _usb;
    private readonly PinGate _gate;
    private readonly Action _onExit;

    private readonly NotifyIcon _icon;
    private const string PortfolioUrl = "https://gioixxx.github.io/Cv_PortFolio/";
    private const string GitHubUrl = "https://github.com/Gioixxx";

    private readonly ToolStripMenuItem _status;
    private readonly ToolStripMenuItem _compatibility;
    private readonly ToolStripMenuItem _screen;
    private readonly ToolStripMenuItem _pin;
    private readonly System.Windows.Forms.Timer _refresh;
    private readonly Icon _activeIcon;
    private readonly Icon _idleIcon;

    private bool _showingActive;

    public TrayIcon(StreamOptions options, LiveSettings settings, FrameBroker broker, UsbLinkWatcher? usb, PinGate gate, Action onExit)
    {
        _options = options;
        _settings = settings;
        _broker = broker;
        _usb = usb;
        _gate = gate;
        _onExit = onExit;

        _activeIcon = BuildIcon(Signal);
        _idleIcon = BuildIcon(Idle);

        _status = new ToolStripMenuItem("MonitorExtender") { Enabled = false };

        // Interruttore manuale: Desktop Duplication a volte non cattura le finestre WPF
        // renderizzate in hardware (restano invisibili o nere nello stream). Passare a GDI
        // da qui risolve il singolo caso senza toccare la chiave di registro che disattiva
        // l'accelerazione hardware per tutti i programmi WPF del sistema.
        _compatibility = new ToolStripMenuItem("Modalita' compatibilita' (disattiva Desktop Duplication)")
        {
            Checked = _settings.PreferGdi,
        };
        _compatibility.Click += (_, _) => ToggleCompatibility();

        // Costruito al momento dell'apertura, non qui: i monitor possono comparire o sparire
        // mentre il server gira (driver installato dopo l'avvio, cavo scollegato), e la voce
        // deve sempre riflettere quello che c'e' adesso. Mostrato sempre, anche con un solo
        // monitor — stesso codice a prescindere da quanti ce ne sono, zero differenza visibile
        // finche' non ne compare un secondo.
        _screen = new ToolStripMenuItem("Schermo");
        _screen.DropDownOpening += (_, _) => RebuildScreenMenu();

        _pin = new ToolStripMenuItem($"PIN per il Wi-Fi: {_gate.Pin}");
        _pin.Click += (_, _) => CopyPin();

        var menu = new ContextMenuStrip();
        menu.Items.Add(_status);
        menu.Items.Add(new ToolStripMenuItem($"Versione {AppVersion.Description}") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pin);
        menu.Items.Add("Genera un nuovo PIN", null, (_, _) => RenewPin());
        menu.Items.Add("Apri la pagina di prova", null, (_, _) => OpenBrowser());
        menu.Items.Add("Copia l'indirizzo", null, (_, _) => CopyAddress());
        if (_usb != null) menu.Items.Add("Riattiva il cavo USB", null, (_, _) => _usb.LinkNow());
        menu.Items.Add(_compatibility);
        menu.Items.Add(_screen);
        // Presente solo se l'utente ha scelto il componente "vdd" in installazione: si
        // controlla il file, non una configurazione, perche' e' l'unico segnale affidabile
        // che il driver di terze parti sia stato incluso.
        if (File.Exists(VddControlPath))
            menu.Items.Add("Apri Virtual Driver Control", null, (_, _) => OpenVirtualDriverControl());
        menu.Items.Add("Apri il registro", null, (_, _) => OpenLog());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(BuildAuthorMenu());
        menu.Items.Add("Esci", null, (_, _) => _onExit());

        _icon = new NotifyIcon
        {
            Icon = _idleIcon,
            Text = "MonitorExtender",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => OpenBrowser();

        _refresh = new System.Windows.Forms.Timer { Interval = 2000 };
        _refresh.Tick += (_, _) => Refresh();
        _refresh.Start();
        Refresh();
    }

    /// <summary>La firma: chi ha fatto il programma e dove trovarlo, come nell'app Android.</summary>
    private static ToolStripMenuItem BuildAuthorMenu()
    {
        var author = new ToolStripMenuItem("Sviluppata da Gioele Mantello");
        author.DropDownItems.Add("Portfolio e CV", null, (_, _) => Start(PortfolioUrl));
        author.DropDownItems.Add("GitHub", null, (_, _) => Start(GitHubUrl));
        return author;
    }

    private void Refresh()
    {
        var clients = _broker.Clients;
        var active = clients > 0;

        var line = active
            ? $"{_broker.Fps:F0} fps · {clients} client"
            : "in attesa di un collegamento";
        var usb = _usb == null ? "" : _usb.Linked ? " · cavo collegato" : " · cavo assente";

        _status.Text = $"MonitorExtender — {line}";
        // Il tooltip di Windows si ferma a 63 caratteri: oltre, non viene mostrato affatto.
        _icon.Text = Truncate($"MonitorExtender — {line}{usb}", 63);

        if (active != _showingActive)
        {
            _icon.Icon = active ? _activeIcon : _idleIcon;
            _showingActive = active;
        }
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..(max - 1)] + "…";

    private void OpenBrowser() => Start($"http://localhost:{_options.Port}/");

    private void OpenLog() => Start(Log.FilePath);

    /// <summary>
    /// A differenza di Start(), imposta WorkingDirectory esplicitamente: VDD Control legge
    /// Dependencies\ e SignedDrivers\ come percorsi relativi alla propria cartella, e senza
    /// questo lanciarlo da un working directory diverso (es. quello del tray) li mancherebbe.
    /// </summary>
    private void OpenVirtualDriverControl()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(VddControlPath)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(VddControlPath)!,
            });
        }
        catch (Exception ex)
        {
            Log.Write($"[tray] impossibile aprire Virtual Driver Control: {ex.Message}");
        }
    }

    private static void Start(string target)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target)
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Write($"[tray] impossibile aprire {target}: {ex.Message}");
        }
    }

    private void ToggleCompatibility()
    {
        _settings.Apply(scale: null, fps: null, quality: null, preferGdi: !_settings.PreferGdi);
        _compatibility.Checked = _settings.PreferGdi;
        Remember();
    }

    private void RebuildScreenMenu()
    {
        _screen.DropDownItems.Clear();

        var primary = new ToolStripMenuItem("Primario") { Checked = _settings.TargetMonitorKey == null };
        primary.Click += (_, _) => SelectMonitor(null);
        _screen.DropDownItems.Add(primary);

        foreach (var monitor in MonitorEnumerator.Enumerate().Where(m => m.AttachedToDesktop && !m.IsPrimary))
        {
            var deviceName = monitor.DeviceName;
            var item = new ToolStripMenuItem(monitor.FriendlyName)
            {
                Checked = string.Equals(_settings.TargetMonitorKey, deviceName, StringComparison.OrdinalIgnoreCase),
            };
            item.Click += (_, _) => SelectMonitor(deviceName);
            _screen.DropDownItems.Add(item);
        }
    }

    private void SelectMonitor(string? deviceName)
    {
        if (deviceName == null)
            _settings.Apply(scale: null, fps: null, quality: null, clearTargetMonitor: true);
        else
            _settings.Apply(scale: null, fps: null, quality: null, targetMonitorKey: deviceName);
        Remember();
    }

    /// <summary>
    /// Le scelte fatte da questo menu descrivono la macchina, non la sessione: vanno ritrovate
    /// al login successivo. Il salvataggio sta qui e non dentro LiveSettings perche' li' si
    /// scrive sotto lock, dal thread che serve le richieste HTTP.
    /// </summary>
    private void Remember() =>
        SettingsStore.Save(_settings.PreferredMonitorKey, _settings.PreferGdi, _gate.Pin);

    private void RenewPin()
    {
        _gate.Renew();
        _pin.Text = $"PIN per il Wi-Fi: {_gate.Pin}";
        Remember();
        _icon.ShowBalloonTip(4000, "Nuovo PIN", $"{_gate.Pin} — va reinserito sul tablet", ToolTipIcon.Info);
    }

    private void CopyPin()
    {
        try
        {
            Clipboard.SetText(_gate.Pin);
        }
        catch (ExternalException ex)
        {
            Log.Write($"[tray] copia negli appunti fallita: {ex.Message}");
        }
    }

    private void CopyAddress()
    {
        var address = Program.LanAddresses().FirstOrDefault();
        var url = address == null
            ? $"http://localhost:{_options.Port}/"
            : $"http://{address}:{_options.Port}/";

        try
        {
            Clipboard.SetText(url);
            _icon.ShowBalloonTip(2000, "Indirizzo copiato", url, ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            Log.Write($"[tray] copia negli appunti fallita: {ex.Message}");
        }
    }

    /// <summary>Un monitor stilizzato: base scura, schermo del colore che indica lo stato.</summary>
    private static Icon BuildIcon(Color color)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var frame = new SolidBrush(Color.FromArgb(0x17, 0x1D, 0x24));
            using var screen = new SolidBrush(color);

            g.FillRectangle(frame, 2, 5, 28, 20);
            g.FillRectangle(screen, 5, 8, 22, 14);
            g.FillRectangle(frame, 12, 25, 8, 3);
            g.FillRectangle(frame, 8, 28, 16, 3);
        }

        // FromHandle non possiede l'handle: si clona subito e si libera l'originale,
        // altrimenti l'icona resterebbe legata a un handle GDI da distruggere a mano.
        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    public void Dispose()
    {
        _refresh.Stop();
        _refresh.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        _activeIcon.Dispose();
        _idleIcon.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(nint handle);
}
