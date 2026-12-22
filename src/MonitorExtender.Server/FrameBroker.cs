using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MonitorExtender.Server;

public sealed record Frame(byte[] Jpeg, long Id);

/// <summary>
/// Un solo ciclo di cattura per tutti i client collegati. Se ogni client catturasse
/// per conto suo, due telefoni raddoppierebbero il costo CPU per la stessa immagine.
/// Il ciclo si ferma da solo quando non c'e' nessuno collegato.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class FrameBroker : IDisposable
{
    /// <summary>
    /// Dopo questo tempo senza un frame nuovo si ripubblica l'ultimo. Con Desktop Duplication
    /// uno schermo immobile non produce alcun frame (Capture restituisce null, che e' corretto):
    /// senza questa ripubblicazione nessun byte raggiunge il socket, e il client cade sul
    /// proprio timeout di lettura credendo che la rete sia caduta.
    /// </summary>
    private const int KeepAliveMs = 2000;

    /// <summary>Oltre questo silenzio, con qualcuno collegato, la cattura non sta piu' lavorando.</summary>
    private const int StallMs = 15_000;

    private readonly LiveSettings _settings;
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread _watchdog;

    private Thread _thread;
    private TaskCompletionSource<Frame> _next = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Frame? _latest;
    private byte[]? _beforePause;
    private int _subscribers;
    private long _lastPublishTicks;
    private long _frameId;

    public FrameBroker(LiveSettings settings)
    {
        _settings = settings;
        _thread = NewCaptureThread();
        _watchdog = new Thread(WatchdogLoop) { IsBackground = true, Name = "capture-watchdog" };
    }

    private Thread NewCaptureThread() => new(CaptureLoop)
    {
        IsBackground = true,
        Name = "capture",
        // La cattura deve stare davanti al lavoro di rete: se slitta, slittano i frame.
        Priority = ThreadPriority.AboveNormal,
    };

    public int SourceWidth { get; private set; }
    public int SourceHeight { get; private set; }
    public int TargetWidth { get; private set; }
    public int TargetHeight { get; private set; }
    public int TargetOffsetX { get; private set; }
    public int TargetOffsetY { get; private set; }

    /// <summary>Quanti client stanno guardando. Letto dall'icona vicino all'orologio.</summary>
    public int Clients => Volatile.Read(ref _subscribers);

    /// <summary>Fps dell'ultima finestra di misura; 0 finche' non ce n'e' una completa.</summary>
    public double Fps { get; private set; }

    public void Start()
    {
        _thread.Start();
        _watchdog.Start();
    }

    public Frame? Latest => Volatile.Read(ref _latest);

    public Task<Frame> NextFrameAsync() => Volatile.Read(ref _next).Task;

    /// <summary>Segnala che un client e' collegato; il Dispose del risultato lo scollega.</summary>
    public IDisposable Subscribe()
    {
        // Il ciclo dorme quando non c'e' nessuno: senza azzerare il conteggio qui, il primo
        // client dopo una pausa lunga farebbe scattare subito l'allarme di stallo.
        Volatile.Write(ref _lastPublishTicks, Environment.TickCount64);
        if (Interlocked.Increment(ref _subscribers) == 1)
        {
            // Il ciclo era fermo: l'ultimo frame puo' avere ore, e servirlo cosi' com'e'
            // mostrerebbe uno schermo che non esiste piu'. Si mette da parte finche' la
            // cattura non conferma che nel frattempo non e' cambiato niente.
            var old = Interlocked.Exchange(ref _latest, null);
            if (old != null) Volatile.Write(ref _beforePause, old.Jpeg);
        }
        return new Subscription(this);
    }

    /// <summary>
    /// Sorveglia il ciclo di cattura. Serve perche' un'eccezione fuori dai punti gia' protetti
    /// terminerebbe il thread senza che nessuno se ne accorga: il server continuerebbe a
    /// rispondere su ogni endpoint mentre lo stream resta fermo per sempre.
    /// </summary>
    private void WatchdogLoop()
    {
        var token = _cts.Token;
        var warned = false;

        while (!token.WaitHandle.WaitOne(5000))
        {
            if (Volatile.Read(ref _subscribers) == 0)
            {
                warned = false;
                continue;
            }

            var idleMs = Environment.TickCount64 - Volatile.Read(ref _lastPublishTicks);
            if (idleMs < StallMs)
            {
                warned = false;
                continue;
            }

            if (!Volatile.Read(ref _thread).IsAlive)
            {
                Log.Write("[capture] il ciclo di cattura si e' interrotto — lo riavvio");
                var restarted = NewCaptureThread();
                Volatile.Write(ref _thread, restarted);
                Volatile.Write(ref _lastPublishTicks, Environment.TickCount64);
                restarted.Start();
                warned = false;
            }
            else if (!warned)
            {
                // Il thread e' vivo ma non produce: quasi sempre e' una chiamata di sistema
                // che non torna. Non c'e' modo sicuro di interromperla, ma il registro deve
                // dire che il blocco e' qui e non nella rete.
                warned = true;
                Log.Write($"[capture] nessun frame da {idleMs / 1000} s con " +
                          $"{Volatile.Read(ref _subscribers)} client collegati: la cattura sembra bloccata");
            }
        }
    }

    private void CaptureLoop()
    {
        // Di default il timer di Windows si sveglia ogni ~15 ms: un'attesa da 50 ms ne
        // dura 62 e i 20 fps richiesti diventano 16. Un tick da 1 ms rimette in riga
        // la cadenza, al prezzo di un filo di consumo in piu' finche' il server gira.
        var fineTimer = TimeBeginPeriod(1) == 0;

        var current = _settings.Read();
        var capturer = ScreenSourceFactory.Create(current.Scale, current.PreferGdi, MonitorEnumerator.Resolve(current.TargetMonitorKey));
        var encoder = new JpegEncoder(current.Quality);
        UpdateDimensions(capturer);

        var token = _cts.Token;
        var stopwatch = new Stopwatch();
        var report = Stopwatch.StartNew();
        var clock = Stopwatch.StartNew();
        var monitorCheck = Stopwatch.StartNew();
        var nextDueMs = 0L;
        var lastRebuildMs = 0L;
        long framesInWindow = 0, msInWindow = 0, bytesInWindow = 0;

        // Cadenza ancorata a scadenze assolute: sommare l'attesa dopo il lavoro farebbe
        // accumulare il ritardo di ogni frame su tutti i successivi.
        void Pace()
        {
            nextDueMs += current.FrameIntervalMs;
            var now = clock.ElapsedMilliseconds;
            if (nextDueMs <= now)
                nextDueMs = now; // in ritardo cronico: si riparte da adesso, senza rincorrere
            else
                token.WaitHandle.WaitOne((int)(nextDueMs - now));
        }

        // Prima si libera il vecchio: Windows ammette una sola duplicazione per uscita, quindi
        // costruire il nuovo mentre il vecchio e' ancora vivo farebbe fallire DXGI su "gia'
        // occupata" e ripiegherebbe su GDI senza motivo.
        void Rebuild(LiveSettings.Snapshot s)
        {
            capturer.Dispose();
            // Il frame messo da parte descrive il capturer di prima: monitor o scala diversi.
            Volatile.Write(ref _beforePause, null);
            capturer = ScreenSourceFactory.Create(s.Scale, s.PreferGdi, MonitorEnumerator.Resolve(s.TargetMonitorKey));
            UpdateDimensions(capturer);
        }

        try
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (Volatile.Read(ref _subscribers) == 0)
                    {
                        // Nessuno guarda: non ha senso bruciare CPU.
                        Fps = 0;
                        report.Restart();
                        framesInWindow = msInWindow = bytesInWindow = 0;
                        nextDueMs = clock.ElapsedMilliseconds;
                        token.WaitHandle.WaitOne(200);
                        continue;
                    }

                    PublishKeepAlive();

                    if (_settings.Version != current.Version)
                    {
                        // Un client ha chiesto parametri diversi (o e' stato scelto un altro
                        // monitor dal tray, o ReconcileMonitor qui sotto ha riportato la scelta al
                        // primario): si ricostruiscono cattura ed encoder. Costa un paio di
                        // millisecondi e capita solo su richiesta.
                        var updated = _settings.Read();
                        if (updated.Scale != current.Scale || updated.PreferGdi != current.PreferGdi
                            || updated.TargetMonitorKey != current.TargetMonitorKey)
                            Rebuild(updated);
                        if (updated.Quality != current.Quality)
                        {
                            encoder.Dispose();
                            encoder = new JpegEncoder(updated.Quality);
                        }
                        current = updated;
                        Log.Write($"[capture] parametri aggiornati: {_settings} " +
                                  $"({capturer.TargetWidth}x{capturer.TargetHeight})");
                    }

                    if (monitorCheck.ElapsedMilliseconds >= 5000)
                    {
                        monitorCheck.Restart();
                        ReconcileMonitor(current, Rebuild);
                    }

                    stopwatch.Restart();
                    Bitmap? bitmap;
                    try
                    {
                        bitmap = capturer.Capture(current.FrameIntervalMs);
                    }
                    catch (Exception ex)
                    {
                        // Cattura fallita (cambio risoluzione, sessione bloccata, UAC in primo
                        // piano, o la duplicazione DXGI persa per cambio al desktop sicuro/blocco
                        // sessione/reset driver): si ricostruisce il capturer, ma non a ogni giro -
                        // al massimo ogni 3s, altrimenti un fallimento persistente lo terrebbe
                        // occupato in un loop di ricostruzioni costose invece che aspettare e basta.
                        // ScreenSourceFactory riprova DXGI e ripiega su GDI se serve, da sola.
                        Log.Write($"[capture] frame saltato: {ex.Message}");
                        var now = clock.ElapsedMilliseconds;
                        if (now - lastRebuildMs >= 3000)
                        {
                            lastRebuildMs = now;
                            Rebuild(current);
                        }
                        token.WaitHandle.WaitOne(200);
                        continue;
                    }
                    stopwatch.Stop();

                    if (bitmap == null)
                    {
                        // Solo DXGI puo' restituirlo: nessun cambiamento sullo schermo entro il
                        // timeout, non e' un errore. Si evita di ricodificare e ripubblicare lo
                        // stesso frame di prima - ci pensa PublishKeepAlive quando il silenzio
                        // si allunga troppo perche' il client possa distinguerlo da una caduta.
                        // Appena ripresa la cattura, invece, "nessun cambiamento" significa che il
                        // frame di prima della pausa e' ancora lo schermo di adesso.
                        if (Volatile.Read(ref _latest) == null && Volatile.Read(ref _beforePause) is { } unchanged)
                            Publish(unchanged);
                        Pace();
                        continue;
                    }

                    byte[] jpeg;
                    try
                    {
                        jpeg = encoder.Encode(bitmap);
                    }
                    catch (Exception ex)
                    {
                        Log.Write($"[capture] frame saltato: {ex.Message}");
                        token.WaitHandle.WaitOne(200);
                        continue;
                    }

                    Publish(jpeg);

                    framesInWindow++;
                    msInWindow += stopwatch.ElapsedMilliseconds;
                    bytesInWindow += jpeg.Length;

                    if (report.ElapsedMilliseconds >= 5000)
                    {
                        var avgMs = msInWindow / (double)framesInWindow;
                        var fps = framesInWindow * 1000.0 / report.ElapsedMilliseconds;
                        var mbps = bytesInWindow * 8.0 / report.ElapsedMilliseconds / 1000.0;
                        Fps = fps;
                        Log.Write(
                            $"[capture] {fps:F1} fps effettivi · {avgMs:F1} ms/frame · " +
                            $"{bytesInWindow / framesInWindow / 1024} KB/frame · {mbps:F1} Mbit/s · " +
                            $"{Volatile.Read(ref _subscribers)} client");
                        report.Restart();
                        framesInWindow = msInWindow = bytesInWindow = 0;
                    }

                    Pace();
                }
                catch (Exception ex) when (!token.IsCancellationRequested)
                {
                    // Rete di sicurezza per tutto quello che sta fuori dai due try mirati qui
                    // sopra: enumerazione dei monitor, ricostruzione del capturer, pubblicazione.
                    // Prima un'eccezione qui usciva dal while e il thread moriva in silenzio,
                    // lasciando il server vivo e lo stream fermo per sempre.
                    Log.Write($"[capture] errore nel ciclo: {ex.Message}");
                    token.WaitHandle.WaitOne(500);
                }
            }
        }
        finally
        {
            capturer.Dispose();
            encoder.Dispose();
            if (fineTimer) TimeEndPeriod(1);
        }
    }

    /// <summary>
    /// Ripubblica l'ultimo frame se il silenzio si e' fatto troppo lungo. Riusa l'array gia'
    /// codificato: nessuna cattura, nessuna codifica, solo i byte che tornano sul filo.
    /// </summary>
    private void PublishKeepAlive()
    {
        var last = Volatile.Read(ref _latest);
        if (last == null) return;
        if (Environment.TickCount64 - Volatile.Read(ref _lastPublishTicks) < KeepAliveMs) return;
        Publish(last.Jpeg);
    }

    private void UpdateDimensions(IScreenSource capturer)
    {
        SourceWidth = capturer.SourceWidth;
        SourceHeight = capturer.SourceHeight;
        TargetWidth = capturer.TargetWidth;
        TargetHeight = capturer.TargetHeight;
        TargetOffsetX = capturer.OffsetX;
        TargetOffsetY = capturer.OffsetY;
    }

    /// <summary>
    /// Un monitor puo' comparire, scomparire o cambiare risoluzione mentre il server gira, senza
    /// che nessun client tocchi le impostazioni (driver installato dopo l'avvio, cavo scollegato,
    /// scaling DPI cambiato). Chiamato ogni ~5s, non a ogni frame: MonitorEnumerator.Enumerate()
    /// e' economico ma non gratis.
    /// </summary>
    private void ReconcileMonitor(LiveSettings.Snapshot current, Action<LiveSettings.Snapshot> rebuild)
    {
        var monitors = MonitorEnumerator.Enumerate();

        static bool Attached(IEnumerable<MonitorInfo> monitors, string key) =>
            monitors.Any(m => m.AttachedToDesktop && string.Equals(m.DeviceName, key, StringComparison.OrdinalIgnoreCase));

        if (current.TargetMonitorKey != null && !Attached(monitors, current.TargetMonitorKey))
        {
            Log.Write($"[capture] il monitor scelto ({current.TargetMonitorKey}) non e' piu' collegato — torno al primario");
            // Bump di Version: il confronto gia' esistente al giro successivo ricostruisce
            // la cattura, stesso percorso di un client che cambia i parametri. La preferenza
            // resta registrata in LiveSettings, cosi' la si puo' riprendere se il monitor torna.
            _settings.FallBackToPrimary();
            return;
        }

        // Il monitor preferito era sparito e ora e' tornato (il driver virtuale si reinstalla,
        // il cavo si riattacca): ci si riaggancia da soli, altrimenti la scelta fatta dal tray
        // andrebbe rifatta a mano ogni volta.
        if (current.TargetMonitorKey == null && _settings.PreferredMonitorKey != null
            && Attached(monitors, _settings.PreferredMonitorKey))
        {
            Log.Write($"[capture] il monitor preferito ({_settings.PreferredMonitorKey}) e' tornato — ci torno sopra");
            _settings.RestorePreferredMonitor();
            return;
        }

        // Stesso monitor di prima, ma le sue dimensioni/posizione non sono piu' quelle con cui
        // e' stato costruito il capturer: qui non basta il confronto di Version (le impostazioni
        // non sono cambiate, e' cambiato il monitor sotto di esse), quindi si ricostruisce
        // direttamente. Risolve il debito tecnico "ScreenCapturer non si accorge se il monitor
        // cambia a runtime".
        var active = current.TargetMonitorKey == null
            ? monitors.FirstOrDefault(m => m.IsPrimary)
            : monitors.FirstOrDefault(m => string.Equals(m.DeviceName, current.TargetMonitorKey, StringComparison.OrdinalIgnoreCase));

        if (active == null) return;
        if (active.Width == SourceWidth && active.Height == SourceHeight
            && active.Left == TargetOffsetX && active.Top == TargetOffsetY)
            return;

        Log.Write($"[capture] risoluzione del monitor cambiata a runtime " +
                  $"({SourceWidth}x{SourceHeight} → {active.Width}x{active.Height}) — ricostruisco");
        rebuild(current);
    }

    /// <summary>
    /// L'identificativo continua a crescere anche se il ciclo di cattura viene riavviato dal
    /// watchdog: i client scartano i frame con l'Id gia' visto, e ripartire da zero glieli
    /// farebbe buttare tutti.
    /// </summary>
    private void Publish(byte[] jpeg)
    {
        var frame = new Frame(jpeg, Interlocked.Increment(ref _frameId));
        Volatile.Write(ref _latest, frame);
        Volatile.Write(ref _lastPublishTicks, Environment.TickCount64);
        var waiters = Interlocked.Exchange(ref _next, new TaskCompletionSource<Frame>(TaskCreationOptions.RunContinuationsAsynchronously));
        waiters.TrySetResult(frame);
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (_thread.IsAlive) _thread.Join(TimeSpan.FromSeconds(2));
        _cts.Dispose();
    }

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint ms);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static extern uint TimeEndPeriod(uint ms);

    private sealed class Subscription(FrameBroker broker) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
                Interlocked.Decrement(ref broker._subscribers);
        }
    }
}
