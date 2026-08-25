namespace MonitorExtender.Server;

/// <summary>
/// Un'uscita video enumerata tramite DXGI: scheda, indice, nome del device di Windows
/// (es. "\\.\DISPLAY2" — la chiave stabile usata per la selezione, non l'indice, che puo'
/// spostarsi quando un monitor viene ricollegato) e i suoi confini in coordinate del desktop
/// virtuale.
/// </summary>
public sealed record MonitorInfo(
    uint AdapterIndex,
    uint OutputIndex,
    string DeviceName,
    string FriendlyName,
    int Left,
    int Top,
    int Width,
    int Height,
    bool IsPrimary,
    bool AttachedToDesktop);
