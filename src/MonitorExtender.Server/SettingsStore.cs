using System.Text;
using System.Text.Json;

namespace MonitorExtender.Server;

/// <summary>
/// Le impostazioni che sopravvivono al riavvio: il monitor scelto, la modalita' compatibilita'
/// e il PIN per il Wi-Fi (senza, andrebbe riscritto sul tablet a ogni accensione del PC).
///
/// Perche' solo queste. Scale, fps e qualita' si cambiano dalla query string di /stream e
/// descrivono la sessione di chi guarda: ricordarle vorrebbe dire imporre a un client i numeri
/// scelti dal precedente. Monitor e modalita' compatibilita' si scelgono invece dal menu
/// dell'icona di stato e descrivono la macchina — quale schermo trasmettere, quale sorgente
/// funziona su questo hardware. Senza persistenza, il server ripartiva sul primario a ogni
/// login e chi usa il tablet come secondo schermo doveva riselezionarlo ogni volta.
/// </summary>
internal static class SettingsStore
{
    public static string FilePath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MonitorExtender", "settings.json");

    public readonly record struct Saved(string? Monitor, bool PreferGdi, string? Pin);

    /// <summary>
    /// Un file assente, illeggibile o scritto male vale come "nessuna impostazione": si parte
    /// dai valori predefiniti. Un errore qui non deve impedire l'avvio del server.
    /// </summary>
    public static Saved Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return default;

            using var document = JsonDocument.Parse(File.ReadAllText(FilePath, Encoding.UTF8));
            var root = document.RootElement;

            var monitor = root.TryGetProperty("monitor", out var m) && m.ValueKind == JsonValueKind.String
                ? m.GetString()
                : null;
            var preferGdi = root.TryGetProperty("preferGdi", out var g) && g.ValueKind == JsonValueKind.True;

            var pin = root.TryGetProperty("pin", out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString()
                : null;

            return new Saved(string.IsNullOrWhiteSpace(monitor) ? null : monitor, preferGdi, pin);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Write($"[impostazioni] non leggibili ({ex.Message}) — parto dai valori predefiniti");
            return default;
        }
    }

    public static void Save(string? monitor, bool preferGdi, string pin)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);

            var json = $$"""
                {"monitor":{{(monitor == null ? "null" : $"\"{MjpegServer.JsonEscape(monitor)}\"")}},"preferGdi":{{(preferGdi ? "true" : "false")}},"pin":"{{MjpegServer.JsonEscape(pin)}}"}
                """;

            File.WriteAllText(FilePath, json + Environment.NewLine, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // La scelta resta valida per questa sessione: si perde solo il ricordo.
            Log.Write($"[impostazioni] non salvate ({ex.Message})");
        }
    }
}
