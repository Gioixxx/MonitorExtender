# /dotnet-check — Verifica convenzioni del server .NET

## Input
File corrente (un `.cs` di `src/MonitorExtender.Server/`) e le regole di `.claude/skills/write-dotnet/SKILL.md`, che restano l'unica fonte. In più `.claude/memory/conventions.md`.

## Regole
- Confronta il file con ciascuna regola della skill: un file per responsabilità, solo API .NET 8, `IDisposable` con `using`, nessuna eccezione silenziata, contratto di `/stream`, timeout del client
- ✅/⚠️/❌ per criterio

## Output
Un esito per criterio, poi le azioni da fare in ordine di priorità
