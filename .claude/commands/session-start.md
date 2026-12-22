---
description: "Briefing sessione"
disable-model-invocation: true
triggers: inizio sessione | briefing sessione | session start
---
# /session-start — Briefing sessione

## Input
1. `@.claude/memory/MEMORY.md` (sempre)
2. `@.claude/memory/sprint.md` (sempre, per stato sprint corrente)
3. I task attivi, se il progetto ha `.claude/tasks/`: chiama `mcp__tasks__list`; se lo strumento non c'è, leggi il frontmatter dei file `T-*.md` e tieni quelli con `stato` `da-fare`, `in-corso` o `in-revisione`. Il corpo di un task si legge solo se serve.
4. `decisions.md`, `tech-debt.md` (su richiesta o se citati in MEMORY.md)
5. `git log --oneline -10`, `git status`, `git diff --stat`. Se il progetto ha `tools/git-stato.js` (azione `git-stato`), una sola chiamata dà ramo, worktree, file cambiati e merge rimasti a metà: usala al posto di `git status` e `git branch`.

## Avvio del provider LLM (prima del sidecar)

Assicurati che il provider locale sia attivo **prima** di usare il sidecar: esegui
`ensure-llm.ps1` dalla cartella degli script della libreria, **con il tool PowerShell e in-process**:

```powershell
$LASTEXITCODE = $null; try { & .claude/consoleclaude/tools/llm/ensure-llm.ps1 -Quiet; "exit=$LASTEXITCODE" } catch { "exit=errore: $($_.Exception.Message)" }
```

Mai `powershell -File …` o `pwsh -File …`: un processo PowerShell annidato non è analizzabile
dal controllo dei permessi e, con `permissions.blockReadsOutsideWorkingDirectories` attivo,
chiede conferma a ogni avvio di sessione, anche in auto mode.

Lo script risolve il provider attivo (`LLM_PROVIDER` > `models.json` → `llm.provider` >
`ollama`) e delega a `ensure-ollama.ps1` oppure a `setup-lmstudio.ps1`. È idempotente:
se il server è già attivo esce subito (exit 0), altrimenti lo avvia e attende che sia pronto.
È l'unica azione non di sola lettura consentita in `/session-start`. Se il comando dà errore
(`exit=errore: …`: file non trovato perché il progetto non è preparato, esecuzione degli script
bloccata dalla policy di PowerShell), se `exit` è vuoto o se `exit` non è 0 (provider non installato o
non avviabile) **non** bloccare il briefing: prosegui senza provider locale, quindi senza sidecar, e
dillo nel briefing con una riga («provider locale non avviato: <motivo>; sidecar non disponibile»).
Senza PowerShell, o fuori da Windows, salta il passo: la console lancia lo stesso script da sola
all'apertura della prima sessione.
Effetto fuori dal repository: con LM Studio lo script copia `lms-key-2` nella home di LM Studio
(`.lmstudio\.internal`), e il server avviato resta acceso anche dopo la chiusura della sessione. La console
fa lo stesso all'apertura di una sessione con il sidecar acceso; si spegne con `CONSOLECLAUDE_LLM_START=0`.

## Strumenti locali
Se in sessione c'è `mcp__ollama-sidecar__summarize_session`, chiamalo prima di sintetizzare tu, con la concatenazione di `git log --oneline -10`, `git status`, `git diff --stat` ed eventuale ultima voce di `.claude/memory/session-log.md`: usa `summary` come bozza per «ultimo lavoro» e `open_points`/`next_steps` per «dove ripartire», integrandola con MEMORY.md e sprint.md. Se lo strumento non c'è o risponde `ollama_unavailable: true`, non bloccare il briefing: sintetizza direttamente da git log e memoria.

## Regole
- Solo lettura — non modificare (unica eccezione: avvio del provider LLM, vedi sopra)
- Sintetizza — leggibile in 30 secondi
- Evidenzia modifiche non committate
- Se memoria vuota, suggerisci `/remember`

## Output
Progetto, ultimo lavoro, stato working tree, sprint, tech debt, dove ripartire
