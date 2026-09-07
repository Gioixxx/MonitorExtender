using System.Runtime.Versioning;

namespace MonitorExtender.Server;

/// <summary>
/// Sceglie il capturer per lo stream live: Desktop Duplication (DXGI) se disponibile, altrimenti
/// GDI. La duplicazione puo' fallire per motivi che non dipendono dal codice (nessun monitor
/// collegato, sessione Remote Desktop, un altro processo la occupa gia' - Windows ne ammette una
/// sola per uscita), quindi il fallback non e' opzionale: e' la normale condizione operativa di
/// un server avviato in automatico al login, senza nessuno pronto a risolvere a mano.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class ScreenSourceFactory
{
    /// <summary>
    /// Quanto si resta su GDI dopo un fallimento di DXGI, prima di ritentare. Serve perche' la
    /// ricostruzione del capturer avviene fino a ogni 3 secondi quando la cattura fallisce, e
    /// ogni tentativo di duplicazione costruisce un ID3D11Device intero prima di scoprire che
    /// non e' disponibile: con una causa persistente (sessione bloccata, desktop sicuro, un
    /// altro programma che occupa la duplicazione) si pagherebbe quel prezzo all'infinito.
    /// </summary>
    private static readonly long RetryAfterMs = 60_000;

    private static readonly object Gate = new();
    private static readonly Dictionary<string, long> FailedAt = new(StringComparer.OrdinalIgnoreCase);

    public static IScreenSource Create(int scale, bool preferGdi = false, MonitorInfo? target = null)
    {
        var label = target == null ? "primario" : target.FriendlyName;
        var key = target?.DeviceName ?? "";

        if (preferGdi)
        {
            Log.Write($"[capture] sorgente: GDI (modalita' compatibilita' forzata) — {label}");
            return new ScreenCapturer(scale, target);
        }

        // In attesa del prossimo tentativo si va su GDI in silenzio: il motivo e' gia' stato
        // scritto nel registro quando la duplicazione ha fallito la prima volta.
        if (WaitingBeforeRetry(key)) return new ScreenCapturer(scale, target);

        try
        {
            var dxgi = new DuplicationCapturer(scale, target);
            Forget(key);
            Log.Write($"[capture] sorgente: {dxgi.Name} — {label}");
            return dxgi;
        }
        catch (Exception ex)
        {
            Remember(key);
            Log.Write($"[capture] Desktop Duplication non disponibile ({ex.Message.Split('\n')[0]}) — " +
                      $"uso GDI su {label}, riprovo tra {RetryAfterMs / 1000} s");
            return new ScreenCapturer(scale, target);
        }
    }

    private static bool WaitingBeforeRetry(string key)
    {
        lock (Gate)
        {
            if (!FailedAt.TryGetValue(key, out var when)) return false;
            if (Environment.TickCount64 - when < RetryAfterMs) return true;
            FailedAt.Remove(key);
            return false;
        }
    }

    private static void Remember(string key)
    {
        lock (Gate) FailedAt[key] = Environment.TickCount64;
    }

    private static void Forget(string key)
    {
        lock (Gate) FailedAt.Remove(key);
    }
}
