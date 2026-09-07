namespace MonitorExtender.Server;

/// <summary>
/// I parametri dello stream, modificabili mentre il server gira tramite query string
/// (`/stream?fps=15&amp;q=40&amp;scale=480`).
///
/// La cattura e' una sola e condivisa, quindi anche questi parametri sono condivisi: l'ultima
/// richiesta vince e vale per tutti i client collegati. Per un mirroring personale, dove il
/// client e' normalmente uno, e' il compromesso giusto — l'alternativa (un ciclo di cattura
/// per profilo) moltiplicherebbe il costo CPU per risolvere un problema che non si presenta.
/// </summary>
public sealed class LiveSettings
{
    private readonly object _lock = new();
    private int _version;

    /// <summary>
    /// Monitor e modalita' compatibilita' arrivano da quello che era stato scelto l'ultima
    /// volta (vedi SettingsStore). Il monitor preferito viene ricordato comunque, ma diventa
    /// quello catturato solo se e' davvero collegato adesso: se manca si parte dal primario e
    /// ci si torna sopra da soli quando ricompare (ReconcileMonitor).
    /// </summary>
    public LiveSettings(StreamOptions options, string? preferredMonitorKey = null,
        bool preferGdi = false, bool preferredMonitorAttached = false)
    {
        Scale = options.Scale;
        Fps = options.Fps;
        Quality = options.Quality;
        PreferGdi = preferGdi;
        PreferredMonitorKey = preferredMonitorKey;
        TargetMonitorKey = preferredMonitorAttached ? preferredMonitorKey : null;
    }

    public int Scale { get; private set; }
    public int Fps { get; private set; }
    public int Quality { get; private set; }

    /// <summary>
    /// Forza la cattura GDI anche quando Desktop Duplication sarebbe disponibile. Serve come
    /// interruttore manuale per i contenuti WPF renderizzati in hardware che DXGI a volte non
    /// cattura (finestra invisibile o nera nello stream) — senza dover toccare la chiave di
    /// registro che disattiva l'accelerazione hardware per *tutti* i programmi WPF del sistema.
    /// </summary>
    public bool PreferGdi { get; private set; }

    /// <summary>
    /// DeviceName del monitor catturato adesso (es. "\\.\DISPLAY2"), null = primario.
    /// </summary>
    public string? TargetMonitorKey { get; private set; }

    /// <summary>
    /// Il monitor che l'utente ha scelto, che non e' sempre quello catturato: se sparisce si
    /// ripiega sul primario (FallBackToPrimary) ma la scelta resta registrata qui, cosi' la
    /// cattura puo' tornarci da sola appena il monitor ricompare. Senza questa distinzione un
    /// driver virtuale che si reinstalla — o un cavo riattaccato — costringerebbe a rifare la
    /// selezione dal menu ogni volta.
    /// </summary>
    public string? PreferredMonitorKey { get; private set; }

    /// <summary>Cambia a ogni modifica: il ciclo di cattura lo confronta per sapere se ricostruirsi.</summary>
    public int Version => Volatile.Read(ref _version);

    public int FrameIntervalMs => Math.Max(1, 1000 / Fps);

    public Snapshot Read()
    {
        lock (_lock) return new Snapshot(Scale, Fps, Quality, PreferGdi, TargetMonitorKey, Version);
    }

    /// <summary>
    /// Applica i valori indicati (null = invariato). targetMonitorKey segue la stessa regola,
    /// quindi per tornare al primario serve clearTargetMonitor=true: un string? da solo non
    /// distinguerebbe "non toccare" da "riporta a null".
    /// </summary>
    public bool Apply(int? scale, int? fps, int? quality, bool? preferGdi = null,
        string? targetMonitorKey = null, bool clearTargetMonitor = false)
    {
        lock (_lock)
        {
            var newScale = scale.HasValue ? Math.Clamp(scale.Value, 120, 2160) : Scale;
            var newFps = fps.HasValue ? Math.Clamp(fps.Value, 1, 60) : Fps;
            var newQuality = quality.HasValue ? Math.Clamp(quality.Value, 1, 100) : Quality;
            var newPreferGdi = preferGdi ?? PreferGdi;
            var newTargetMonitorKey = clearTargetMonitor ? null : targetMonitorKey ?? TargetMonitorKey;

            if (newScale == Scale && newFps == Fps && newQuality == Quality && newPreferGdi == PreferGdi
                && newTargetMonitorKey == TargetMonitorKey)
                return false;

            Scale = newScale;
            Fps = newFps;
            Quality = newQuality;
            PreferGdi = newPreferGdi;
            TargetMonitorKey = newTargetMonitorKey;
            // Passare di qui e' sempre una scelta esplicita (menu del tray, query string):
            // aggiorna anche la preferenza. Il ripiego automatico usa FallBackToPrimary.
            if (clearTargetMonitor || targetMonitorKey != null) PreferredMonitorKey = newTargetMonitorKey;
            Interlocked.Increment(ref _version);
            return true;
        }
    }

    /// <summary>
    /// Ripiego automatico quando il monitor scelto non e' piu' collegato: cattura il primario
    /// ma tiene da parte la preferenza.
    /// </summary>
    public void FallBackToPrimary()
    {
        lock (_lock)
        {
            if (TargetMonitorKey == null) return;
            TargetMonitorKey = null;
            Interlocked.Increment(ref _version);
        }
    }

    /// <summary>Il monitor preferito e' tornato disponibile: ci si rimette sopra.</summary>
    public void RestorePreferredMonitor()
    {
        lock (_lock)
        {
            if (PreferredMonitorKey == null || TargetMonitorKey == PreferredMonitorKey) return;
            TargetMonitorKey = PreferredMonitorKey;
            Interlocked.Increment(ref _version);
        }
    }

    public override string ToString() =>
        $"scale={Scale}p fps={Fps} quality={Quality}{(PreferGdi ? " gdi" : "")}" +
        (TargetMonitorKey == null ? "" : $" monitor={TargetMonitorKey}");

    public readonly record struct Snapshot(int Scale, int Fps, int Quality, bool PreferGdi, string? TargetMonitorKey, int Version)
    {
        public int FrameIntervalMs => Math.Max(1, 1000 / Fps);
    }
}
