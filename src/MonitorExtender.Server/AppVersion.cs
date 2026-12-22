using System.Reflection;

namespace MonitorExtender.Server;

/// <summary>
/// Quale build sta girando davvero. L'avvio automatico rilancia sempre la copia installata, che
/// non si aggiorna compilando nel repository: senza un numero da leggere in /info, nel registro
/// e nel menu, si finisce per cercare un difetto nel codice sbagliato.
/// </summary>
public static class AppVersion
{
    private const int ShortHashLength = 7;

    /// <summary>Es. "1.1.0+25af449": il commit lo aggiunge l'SDK quando compila dentro un repository.</summary>
    public static string Number { get; } = Shorten(
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "sconosciuta");

    /// <summary>
    /// Data dell'eseguibile: distingue due build dallo stesso commit, cioe' le modifiche non
    /// ancora committate.
    /// </summary>
    public static string Built { get; } = Environment.ProcessPath is { } path
        ? File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm")
        : "sconosciuta";

    public static string Description => $"{Number} del {Built}";

    private static string Shorten(string version)
    {
        var plus = version.IndexOf('+');
        return plus < 0 || version.Length <= plus + 1 + ShortHashLength
            ? version
            : version[..(plus + 1 + ShortHashLength)];
    }
}
