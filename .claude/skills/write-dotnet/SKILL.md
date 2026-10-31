---
name: write-dotnet
description: Scrive C# per il server .NET 8 di MonitorExtender (console Windows, GDI+/DXGI, HttpListener). Da usare quando si crea o si modifica un file .cs in src/MonitorExtender.Server/.
---
# Write .NET code (MonitorExtender.Server)

Le regole stanno in `.claude/memory/conventions.md` e nei segnalibri di `.claude/memory/MEMORY.md`: qui solo il procedimento e i vincoli verificati sul codice.

## Prima di scrivere

1. Segui `precise-code`.
2. Leggi `.claude/memory/conventions.md`: «Niente Clean Architecture a 4 layer», «Le convenzioni REST…», «Una misura di prestazioni vale solo contro se stessa».
3. Leggi 1-2 file gemelli in `src/MonitorExtender.Server/` (per esempio `JpegEncoder.cs` per una classe piccola, `FrameBroker.cs` per il ciclo di cattura).

## Regole

- Un file per responsabilità, tutti in `src/MonitorExtender.Server/`. Niente layer Domain/Application/Infrastructure, niente MediatR, EF Core o container DI.
- Target `net8.0-windows` (WinForms, `Nullable` abilitato): nessuna API successiva a .NET 8. Nuovi pacchetti NuGet solo se servono davvero (oggi c'è solo `Vortice.Direct3D11`).
- Risorse native e COM (GDI, DXGI, socket, processi): `IDisposable` con `using` e rilascio garantito anche sui percorsi di errore.
- Nel ciclo di cattura nessuna eccezione silenziata: si registra con `Log.Write` (`Log.cs`). I `catch` vuoti solo su un tipo di eccezione specifico e atteso (anche con filtro `when`): chiusura e pulizia, cancellazione, API assente, client sparito. Sempre con un commento che dice perché; mai un `catch (Exception)` muto, senza filtro, nel ciclo di cattura.
- Il contratto di `/stream` va rispettato byte per byte: `multipart/x-mixed-replace; boundary=frame`, ogni parte con `Content-Type: image/jpeg` e `Content-Length`, terminata da CRLF (`MjpegServer.cs`).
- Un'ottimizzazione che riduce il traffico va confrontata con il `readTimeout` di 10 s del client Android (`ViewerActivity.kt`): uno stream che tace sembra una rete caduta.
- Le misure di prestazioni si fanno A/B nello stesso momento (vedi `conventions.md`).

## Verifica

- `dotnet build src/MonitorExtender.Server/MonitorExtender.Server.csproj`.
- `powershell -File tools\dev-deploy.ps1` (ferma, compila, sostituisce, riavvia), poi `tools\test-stream.ps1`.
- Confronta `/info` con il `LastWriteTime` dell'exe installato prima di dichiarare un bug.
