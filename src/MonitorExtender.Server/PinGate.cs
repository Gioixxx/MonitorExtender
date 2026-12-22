using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace MonitorExtender.Server;

/// <summary>
/// Il PIN che protegge lo schermo da chi sta sulla stessa rete. Viaggia come password
/// dell'autenticazione Basic: il browser lo chiede da se' e l'app lo manda in un'intestazione,
/// senza che finisca nell'indirizzo o nel registro.
///
/// Sei cifre si indovinano in fretta se si puo' provare all'infinito: per questo dopo
/// <see cref="MaxFailures"/> errori l'indirizzo resta fuori per <see cref="LockoutMs"/>, anche se
/// nel frattempo indovina. Il traffico resta HTTP in chiaro: il PIN ferma il curioso in rete,
/// non chi la sta intercettando.
/// </summary>
public sealed class PinGate
{
    public enum Verdict { Allowed, Missing, Wrong, Locked }

    public const int MaxFailures = 5;
    public const long LockoutMs = 15 * 60 * 1000;
    private const int Digits = 6;

    private readonly object _lock = new();
    private readonly Dictionary<IPAddress, (int Count, long Last)> _failures = [];
    private readonly Func<long> _clock;
    private volatile string _pin;

    public PinGate(string? saved, Func<long>? clock = null)
    {
        _clock = clock ?? (() => Environment.TickCount64);
        _pin = saved is { Length: Digits } && saved.All(char.IsAsciiDigit) ? saved : Generate();
    }

    public string Pin => _pin;

    public void Renew()
    {
        lock (_lock)
        {
            _pin = Generate();
            _failures.Clear();
        }
    }

    /// <summary><paramref name="authorization"/> e' l'intestazione della richiesta, se c'e'.</summary>
    public Verdict Check(IPAddress client, string? authorization)
    {
        lock (_lock)
        {
            var now = _clock();
            var known = _failures.TryGetValue(client, out var failure);
            if (known && now - failure.Last >= LockoutMs)
            {
                _failures.Remove(client);
                failure = default;
            }

            if (failure.Count >= MaxFailures) return Verdict.Locked;

            // La prima richiesta di un browser arriva sempre senza credenziali: non e' un tentativo.
            var offered = Password(authorization);
            if (offered == null) return Verdict.Missing;

            if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(offered), Encoding.UTF8.GetBytes(_pin)))
            {
                _failures.Remove(client);
                return Verdict.Allowed;
            }

            _failures[client] = (failure.Count + 1, now);
            return Verdict.Wrong;
        }
    }

    private static string Generate() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    /// <summary>La parte dopo i due punti di "Basic base64(utente:password)"; il nome utente non conta.</summary>
    private static string? Password(string? authorization)
    {
        const string scheme = "Basic ";
        if (authorization == null || !authorization.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            return null;

        try
        {
            var pair = Encoding.UTF8.GetString(Convert.FromBase64String(authorization[scheme.Length..].Trim()));
            var colon = pair.IndexOf(':');
            return colon < 0 ? null : pair[(colon + 1)..];
        }
        catch (FormatException)
        {
            // Intestazione malformata: vale come nessuna credenziale.
            return null;
        }
    }
}
