using System.Globalization;
using System.Net;
using System.Runtime.Versioning;
using System.Text;

namespace MonitorExtender.Server;

/// <summary>
/// Server MJPEG su HttpListener.
///
/// Contratto di /stream:
///   Content-Type: multipart/x-mixed-replace; boundary=frame
///   per ogni frame:  --frame CRLF
///                    Content-Type: image/jpeg CRLF
///                    Content-Length: N CRLF CRLF
///                    &lt;N byte JPEG&gt; CRLF
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class MjpegServer : IDisposable
{
    private const string Boundary = "frame";
    private static readonly byte[] PartTerminator = "\r\n"u8.ToArray();

    private readonly StreamOptions _options;
    private readonly LiveSettings _settings;
    private readonly FrameBroker _broker;
    private readonly PinGate _gate;
    private HttpListener _listener = new();

    public MjpegServer(StreamOptions options, LiveSettings settings, FrameBroker broker, PinGate gate)
    {
        _gate = gate;
        _options = options;
        _settings = settings;
        _broker = broker;
    }

    /// <summary>True se il bind e' riuscito su tutte le interfacce (quindi raggiungibile dal telefono).</summary>
    public bool BoundToAllInterfaces { get; private set; }

    public void Start()
    {
        _listener.Prefixes.Add($"http://+:{_options.Port}/");
        try
        {
            _listener.Start();
            BoundToAllInterfaces = true;
            return;
        }
        catch (HttpListenerException ex) when (ex.ErrorCode == 5) // ERROR_ACCESS_DENIED
        {
            Log.Write($"""
                [server] Bind su http://+:{_options.Port}/ negato da Windows (access denied).
                         Resta raggiungibile da questo PC e dal cavo USB (adb reverse), ma non
                         dalla rete. Per sbloccare anche la WiFi, una volta sola da terminale
                         amministratore:

                           netsh http add urlacl url=http://+:{_options.Port}/ user={Environment.UserDomainName}\{Environment.UserName}

                         (in alternativa esegui questo programma come amministratore)
                """);
        }

        // Uno Start() fallito lascia il listener nello stato disposto: per il ripiego
        // serve un'istanza nuova, non basta cambiare i prefissi.
        _listener.Close();
        _listener = new HttpListener();

        // Servono entrambi i prefissi. HTTP.sys smista le richieste confrontando l'hostname
        // testuale dell'header Host, non l'indirizzo risolto: "localhost" e "127.0.0.1" sono
        // due nomi distinti. Con il solo "localhost", una richiesta a http://127.0.0.1:PORTA/
        // riceve un 400 "Invalid Hostname" — ed e' esattamente quello che chiede il tablet
        // collegato via adb reverse.
        _listener.Prefixes.Add($"http://localhost:{_options.Port}/");
        _listener.Prefixes.Add($"http://127.0.0.1:{_options.Port}/");
        _listener.Start();
        BoundToAllInterfaces = false;
    }

    public async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return; // listener chiuso
            }

            // Ogni client per conto suo: uno lento non deve bloccare gli altri.
            _ = Task.Run(() => HandleAsync(context, token), CancellationToken.None);
        }
    }

    private async Task HandleAsync(HttpListenerContext context, CancellationToken token)
    {
        var path = context.Request.Url?.AbsolutePath ?? "/";
        var client = context.Request.RemoteEndPoint?.Address.ToString() ?? "?";

        try
        {
            // Tutto cio' che mostra lo schermo vuole il PIN, a meno di arrivare dal cavo.
            // /info resta aperto (non mostra immagini) e /input ha regole proprie, piu' strette.
            if (path is "/" or "/index.html" or "/snapshot" or "/snapshot.jpg" or "/stream" && !Authorize(context))
                return;

            switch (path)
            {
                case "/":
                case "/index.html":
                    await WriteIndexAsync(context).ConfigureAwait(false);
                    break;
                case "/snapshot":
                case "/snapshot.jpg":
                    await WriteSnapshotAsync(context).ConfigureAwait(false);
                    break;
                case "/stream":
                    ApplyQuerySettings(context.Request);
                    Log.Write($"[server] client connesso: {client}");
                    await WriteStreamAsync(context, token).ConfigureAwait(false);
                    Log.Write($"[server] client disconnesso: {client}");
                    break;
                case "/info":
                    await WriteInfoAsync(context).ConfigureAwait(false);
                    break;
                case "/input":
                    await HandleInputAsync(context).ConfigureAwait(false);
                    break;
                default:
                    context.Response.StatusCode = 404;
                    context.Response.Close();
                    break;
            }
        }
        catch (Exception ex) when (IsClientGone(ex))
        {
            Log.Write($"[server] client disconnesso: {client}");
        }
        catch (Exception ex)
        {
            Log.Write($"[server] errore su {path} ({client}): {ex.Message}");
            try { context.Response.Abort(); } catch { /* gia' andato */ }
        }
    }

    /// <summary>
    /// Il cavo (adb reverse) arriva da loopback e chiede un nome locale. Il secondo controllo
    /// serve: senza, una pagina web con DNS rebinding aperta sul PC leggerebbe lo schermo.
    /// </summary>
    private static bool IsFromCable(HttpListenerRequest request) =>
        request.RemoteEndPoint?.Address is { } remote && IPAddress.IsLoopback(remote)
        && request.Url?.IsLoopback == true;

    private bool Authorize(HttpListenerContext context)
    {
        if (IsFromCable(context.Request)) return true;

        var client = context.Request.RemoteEndPoint?.Address ?? IPAddress.None;
        var verdict = _gate.Check(client, context.Request.Headers["Authorization"]);
        if (verdict == PinGate.Verdict.Allowed) return true;

        if (verdict == PinGate.Verdict.Locked)
        {
            Log.Write($"[server] {client} bloccato: troppi PIN sbagliati");
            context.Response.StatusCode = 429;
            context.Response.Headers.Add("Retry-After", (PinGate.LockoutMs / 1000).ToString(CultureInfo.InvariantCulture));
        }
        else
        {
            if (verdict == PinGate.Verdict.Wrong) Log.Write($"[server] PIN sbagliato da {client}");
            context.Response.StatusCode = 401;
            context.Response.Headers.Add("WWW-Authenticate", "Basic realm=\"MonitorExtender\"");
        }

        context.Response.Close();
        return false;
    }

    private async Task WriteStreamAsync(HttpListenerContext context, CancellationToken token)
    {
        var response = context.Response;
        response.StatusCode = 200;
        response.ContentType = $"multipart/x-mixed-replace; boundary={Boundary}";
        response.SendChunked = true;
        response.KeepAlive = true;
        response.Headers.Add("Cache-Control", "no-store, no-cache, must-revalidate, private");
        response.Headers.Add("Pragma", "no-cache");

        using var subscription = _broker.Subscribe();
        var output = response.OutputStream;
        long lastId = 0;
        // Un PIN nuovo deve buttare fuori anche chi stava gia' guardando con quello vecchio.
        var cable = IsFromCable(context.Request);
        var pin = _gate.Pin;

        // Header, immagine e terminatore viaggiano in una sola scrittura. Con SendChunked ogni
        // WriteAsync diventa un chunk HTTP a se' — tre per frame, ognuno con la sua lunghezza
        // esadecimale e il suo passaggio per HTTP.sys. La copia dei byte nel buffer costa
        // pochi microsecondi, molto meno delle chiamate risparmiate. Il buffer e' di questo
        // client soltanto: l'array del frame resta condiviso e non viene mai toccato.
        var buffer = Array.Empty<byte>();

        try
        {
            while (!token.IsCancellationRequested && (cable || _gate.Pin == pin))
            {
                var frame = await _broker.NextFrameAsync().WaitAsync(token).ConfigureAwait(false);
                if (frame.Id == lastId) continue;
                lastId = frame.Id;

                var header = Encoding.ASCII.GetBytes(
                    $"--{Boundary}\r\nContent-Type: image/jpeg\r\nContent-Length: {frame.Jpeg.Length}\r\n\r\n");

                var total = header.Length + frame.Jpeg.Length + PartTerminator.Length;
                if (buffer.Length < total) buffer = new byte[total];

                header.CopyTo(buffer, 0);
                frame.Jpeg.CopyTo(buffer, header.Length);
                PartTerminator.CopyTo(buffer, header.Length + frame.Jpeg.Length);

                await output.WriteAsync(buffer.AsMemory(0, total), token).ConfigureAwait(false);
                await output.FlushAsync(token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown del server
        }
        finally
        {
            try { response.Close(); } catch { /* connessione gia' caduta */ }
        }
    }

    /// <summary>
    /// Legge `?fps=&amp;q=&amp;scale=` dalla richiesta e riconfigura lo stream. I valori fuori
    /// scala vengono limitati, non rifiutati: un parametro sbagliato non deve costare la
    /// connessione a chi sta solo provando dei numeri.
    /// </summary>
    private void ApplyQuerySettings(HttpListenerRequest request)
    {
        var query = request.QueryString;
        if (query.Count == 0) return;

        static int? Read(System.Collections.Specialized.NameValueCollection q, params string[] names)
        {
            foreach (var name in names)
            {
                var raw = q[name];
                if (!string.IsNullOrWhiteSpace(raw) && int.TryParse(raw, out var value)) return value;
            }
            return null;
        }

        if (_settings.Apply(
                scale: Read(query, "scale"),
                fps: Read(query, "fps"),
                quality: Read(query, "q", "quality")))
        {
            Log.Write($"[server] richiesti nuovi parametri: {_settings}");
        }
    }

    /// <summary>
    /// Riceve i comandi di mouse dal tablet. Un comando per riga, cosi' un trascinamento puo'
    /// arrivare raggruppato in una sola richiesta invece di una per movimento:
    ///
    ///   m 0.512 0.334   sposta il cursore (frazioni della larghezza e altezza dello schermo)
    ///   d left          preme un pulsante   (left | right | middle)
    ///   u left          rilascia un pulsante
    ///   w -120          rotella (120 = uno scatto in su)
    ///
    /// Accettato solo da loopback, cioe' solo attraverso il cavo USB (adb reverse). Sulla rete
    /// il tablet resta di sola visione: uno stream che si guarda e' un conto, un telecomando
    /// del PC senza autenticazione e' un altro.
    ///
    /// Il loopback pero' non basta: anche una pagina web aperta nel browser del PC arriva da
    /// li'. Per questo si accetta solo un POST senza `Origin` (i browser lo aggiungono alle
    /// richieste tra siti diversi, l'app non lo manda) e rivolto a un nome locale, che chiude
    /// anche il DNS rebinding.
    /// </summary>
    private async Task HandleInputAsync(HttpListenerContext context)
    {
        // IsLocal non basta: e' vero anche quando l'indirizzo remoto coincide con quello locale
        // della connessione, cosa che su una macchina con adattatori virtuali (WSL, Hyper-V)
        // puo' capitare a traffico che non arriva dal cavo. Qui serve il loopback vero, che e'
        // esattamente quello che attraversa `adb reverse`.
        var remote = context.Request.RemoteEndPoint?.Address;
        if (remote == null || !IPAddress.IsLoopback(remote))
        {
            Reject(context, 403, "non e' loopback");
            return;
        }

        if (context.Request.HttpMethod != "POST")
        {
            Reject(context, 405, $"metodo {context.Request.HttpMethod}");
            return;
        }

        if (context.Request.Headers["Origin"] != null || context.Request.Url?.IsLoopback != true)
        {
            Reject(context, 403, "richiesta partita da un browser");
            return;
        }

        string body;
        using (var reader = new StreamReader(context.Request.InputStream, Encoding.ASCII))
            body = await reader.ReadToEndAsync().ConfigureAwait(false);

        // Confini REALI (non scalati) del monitor attualmente catturato: le frazioni che
        // arrivano dal tablet sono relative a quello, non al frame JPEG ridimensionato.
        var monitorLeft = _broker.TargetOffsetX;
        var monitorTop = _broker.TargetOffsetY;
        var monitorWidth = _broker.SourceWidth;
        var monitorHeight = _broker.SourceHeight;

        foreach (var line in body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            Apply(line, monitorLeft, monitorTop, monitorWidth, monitorHeight);

        context.Response.StatusCode = 204;
        context.Response.Close();
    }

    private static void Reject(HttpListenerContext context, int status, string reason)
    {
        Log.Write($"[input] rifiutato da {context.Request.RemoteEndPoint?.Address}: {reason}");
        context.Response.StatusCode = status;
        context.Response.Close();
    }

    private static void Apply(string command, int monitorLeft, int monitorTop, int monitorWidth, int monitorHeight)
    {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        try
        {
            switch (parts[0])
            {
                case "m" when parts.Length >= 3
                              && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                              && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y):
                    InputInjector.MoveTo(x, y, monitorLeft, monitorTop, monitorWidth, monitorHeight);
                    break;
                case "d" when parts.Length >= 2 && TryParseButton(parts[1], out var down):
                    InputInjector.ButtonDown(down);
                    break;
                case "u" when parts.Length >= 2 && TryParseButton(parts[1], out var up):
                    InputInjector.ButtonUp(up);
                    break;
                case "w" when parts.Length >= 2 && int.TryParse(parts[1], out var delta):
                    InputInjector.Wheel(delta);
                    break;
                default:
                    Log.Write($"[input] comando ignorato: \"{command}\"");
                    break;
            }
        }
        catch (Exception ex)
        {
            // Un comando malformato non deve far cadere la connessione di controllo.
            Log.Write($"[input] errore su \"{command}\": {ex.Message}");
        }
    }

    private static bool TryParseButton(string name, out InputInjector.Button button)
    {
        switch (name)
        {
            case "left": button = InputInjector.Button.Left; return true;
            case "right": button = InputInjector.Button.Right; return true;
            case "middle": button = InputInjector.Button.Middle; return true;
            default: button = InputInjector.Button.Left; return false;
        }
    }

    /// <summary>Descrive il server: usato dalla discovery per confermare cosa si e' trovato.</summary>
    private async Task WriteInfoAsync(HttpListenerContext context)
    {
        var monitor = _settings.TargetMonitorKey == null ? "primario" : JsonEscape(_settings.TargetMonitorKey);
        var json = $$"""
            {"name":"{{JsonEscape(Environment.MachineName)}}","port":{{_options.Port}},"scale":{{_settings.Scale}},"fps":{{_settings.Fps}},"quality":{{_settings.Quality}},"source":"{{_broker.SourceWidth}}x{{_broker.SourceHeight}}","target":"{{_broker.TargetWidth}}x{{_broker.TargetHeight}}","monitor":"{{monitor}}","version":"{{JsonEscape(AppVersion.Number)}}","built":"{{AppVersion.Built}}"}
            """;

        var bytes = Encoding.UTF8.GetBytes(json);
        context.Response.StatusCode = 200;
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes).ConfigureAwait(false);
        context.Response.Close();
    }

    internal static string JsonEscape(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private async Task WriteSnapshotAsync(HttpListenerContext context)
    {
        // Il broker cattura solo con almeno un iscritto: ci si iscrive e si aspetta un frame.
        using var subscription = _broker.Subscribe();
        var frame = _broker.Latest ?? await _broker.NextFrameAsync()
            .WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        context.Response.StatusCode = 200;
        context.Response.ContentType = "image/jpeg";
        context.Response.ContentLength64 = frame.Jpeg.Length;
        context.Response.Headers.Add("Cache-Control", "no-store");
        await context.Response.OutputStream.WriteAsync(frame.Jpeg).ConfigureAwait(false);
        context.Response.Close();
    }

    private async Task WriteIndexAsync(HttpListenerContext context)
    {
        var html = """
            <!doctype html>
            <html lang="it">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
              <title>MonitorExtender</title>
              <style>
                html, body { margin: 0; height: 100%; background: #000; overflow: hidden; }
                img { width: 100%; height: 100%; object-fit: contain; display: block; }
              </style>
            </head>
            <body>
              <img src="/stream" alt="schermo del PC">
            </body>
            </html>
            """;

        var bytes = Encoding.UTF8.GetBytes(html);
        context.Response.StatusCode = 200;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        await context.Response.OutputStream.WriteAsync(bytes).ConfigureAwait(false);
        context.Response.Close();
    }

    /// <summary>
    /// Il client che chiude la scheda del browser arriva qui: e' normale amministrazione,
    /// non un errore da segnalare.
    /// </summary>
    private static bool IsClientGone(Exception ex) => ex switch
    {
        HttpListenerException => true,
        IOException => true,
        ObjectDisposedException => true,
        OperationCanceledException => true,
        _ => false,
    };

    public void Dispose()
    {
        try { _listener.Stop(); } catch { /* gia' fermo */ }
        _listener.Close();
    }
}
