---
description: "Diagnostica libreria e strumenti locali"
argument-hint: [manutenzione]
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /lib-doctor — Diagnostica libreria e strumenti locali

Verifica che la libreria installata nel progetto sia completa e che gli strumenti locali (sidecar, router, hook, RTK) abbiano ciò che serve. Utile su un progetto appena preparato e su uno già avviato.

## Input

Esegui i check sul progetto corrente (la cartella di lavoro o il percorso indicato dall'utente). Con l'argomento `manutenzione` esegui, dopo gli altri, anche il check 7.
`@.claude/memory/MEMORY.md` se disponibile.

## Check da eseguire

Esegui tutti i check e poi presenta il riepilogo. Non interrompere al primo problema.

### 1. Libreria
- `.claude/consoleclaude/INDEX.md` e `.claude/consoleclaude/manifest.json` esistono e sono leggibili?
- `CLAUDE.md` del progetto contiene la regione gestita da ConsoleClaude, che importa `INDEX.md` e i moduli del livello 1?
- Se `.claude/context-audit.jsonl` esiste: `python .claude/consoleclaude/tools/context_report.py --report --check`. Exit 1 = ⚠️ file caricati due volte; riporta i token reali all'avvio. Se il file non c'è, non è un errore: gli hook della console non erano attivi, o il repository non è preparato dall'app: senza `.claude/consoleclaude/` il file non si scrive (vedi il check 5).

### 2. Memoria progetto
- `.claude/memory/` esiste?
- `MEMORY.md` presente?
- File chiave presenti: `sprint.md`, `decisions.md`, `conventions.md`?
- Segnala file memory mancanti come warning, non errore bloccante.
- `MEMORY.md` contiene righe `@file.md`? Ogni `@` è un import **eager**: carica il file a ogni sessione, contraddicendo il "su richiesta". Elenca i file importati con la dimensione (byte/4 ≈ token); se ce ne sono, ⚠️ propone di sostituire `@x.md` con `` `.claude/memory/x.md` `` (il wikilink `[[x]]` resta). Non riscrivere il file senza conferma: è dell'utente.

### 3. Strumenti MCP in questa sessione
- Elenca quelli che vedi: `mcp__ollama-sidecar__*` (sidecar, 10 tool) e `mcp__library-router__search` (router). ✅ se ci sono. Se non ci sono, non è un difetto della libreria: i comandi e i Dot seguono il ramo a mano; il motivo lo dà la tabella dei requisiti.
- Elenca anche gli altri server MCP che vedi (sono dell'utente, non della libreria) senza giudicarli.
- Se nel progetto c'è un `.mcp.json`: revisione statica in sola lettura secondo `.claude/consoleclaude/workflows/mcp-review.md`, senza avviare i server; riporta solo l'esito in una riga.

### 4. Requisiti (comandi Bash)
Esegui, uno alla volta, e riporta l'esito:
- `python --version` (serve ≥ 3.10 per gli MCP, ≥ 3.8 per gli hook)
- `python -c "import mcp"` e `python -c "import requests"` (pacchetti degli MCP)
- `rtk --version`
- `node --version` (per `/token-cost`)
- `git --version`
Se `python` o `node` non ci sono, dillo come ⚠️ e prosegui con il resto.

### 5. Hook e circuit-breaker
- `.claude/consoleclaude/circuit-breaker.json` presente? (altrimenti valgono i default o `.vibekit/circuit-breaker.conf`)
- `.claude/settings.json` del progetto ha già hook propri equivalenti (`guard`, `session_start`)? In quel caso la console non carica i suoi, per non farli scattare due volte: ✅ con nota.
- `.claude/memory/session-log.md` presente? (auto-save sessioni, lo scrivono gli hook della console)
- `rtk` sul PATH? Se non c'è: warning, nessun risparmio sull'output dei comandi.
- `.claude/rules-guard/` presente? Se sì, le regole si diagnosticano con `guard.py --check-rules <progetto>`. Lo script sta nell'app, non nel repository: dove non lo trovi, chiedi all'utente di lanciarlo dal terminale. Le regole saltate non fermano le altre: segnalale con ⚠️.

### 6. Dipendenze runtime per funzione

Una funzione attiva con un requisito mancante è un **⚠️ warning** (degradata), non un ❌: la sessione funziona, senza quello strumento. Indica il comando di ripristino.

| Funzione | Requisito | Se manca |
|---|---|---|
| Sidecar (`mcp__ollama-sidecar__*`) | Python ≥ 3.10 · pacchetti `mcp` e `requests` · modello locale acceso (Ollama o LM Studio) | ⚠️ senza Python o pacchetti il server non c'è in sessione e i comandi seguono il ramo a mano; a modello spento risponde `ollama_unavailable`. Rimedio: `python -m pip install "mcp[cli]>=2,<3" "requests>=2.31,<3"`, poi avvia il modello |
| Router (`mcp__library-router__search`) | Python ≥ 3.10 · pacchetto `mcp` (il modello solo per la ricerca ibrida) | ⚠️ senza Python o `mcp` il server non c'è e si usa Grep e Glob; a modello spento restano i brani BM25 |
| Hook (circuit-breaker, `session-log`, misura del preambolo) | Console · Python ≥ 3.8 · nessun hook equivalente in `.claude/settings.json` | ⚠️ niente blocco dei file enormi né `session-log`; la sessione parte uguale |
| RTK | `rtk` sul PATH | ⚠️ nessun risparmio sull'output dei comandi: `/rtk-check` dice come installarlo |
| memory-sync | Console · Python ≥ 3.8 · modello locale · `enabled: true` in `.claude/memory-sync.json` | ⚠️ senza Python, o con la funzione spenta (`enabled` non `true`, `CONSOLECLAUDE_MEMORY_SYNC=0`), non parte e non scrive niente; con il modello spento e qualcosa da aggiornare salta e scrive una riga in `.claude/memory-sync.log` (`ollama_unreachable`; senza task aperti né TODO la riga è `nothing_to_do`). Parte solo dopo un commit dalla vista Git della console |
| `/token-cost` | `node` · Python per la parte sul preambolo · `.claude/context-audit.jsonl` | ⚠️ misura solo ciò che c'è e lo dice |

Dipendenze trasversali: `git` (core), Node.js (`/token-cost`). Segnala come ⚠️ solo se una funzione che le usa è attiva.

MCP da terminale: `ConsoleClaude.exe --register-tools` registra gli MCP dell'app (sidecar e router, se ci sono i requisiti della tabella sopra) nello user scope di `claude`, per usarli anche fuori dalla console (`--unregister-tools` li toglie); le voci con lo stesso nome registrate da altri (per esempio da un'altra installazione) non si toccano e il comando le segnala. Indicalo solo se l'utente chiede come avere gli MCP nel terminale.

### 7. Manutenzione (solo con `/lib-doctor manutenzione`)

Legge tutti i moduli installati, quindi parte solo se l'utente scrive `manutenzione`: senza l'argomento salta il check e chiude l'output con la riga «Manutenzione: `/lib-doctor manutenzione`». Controllo statico e in sola lettura: nessun modulo si riscrive, i candidati si propongono. Misurare quanto le regole vengono davvero seguite (agenti veri) è fuori da questo check.

Cerca nei moduli di `.claude/consoleclaude/` (`workflows/`, `stacks/`, `snippets/`, `arch/`):
- **Principi ripetuti**: la stessa regola scritta in due o più moduli (Grep di una frase chiave presa dalle sezioni `## Regole`). ⚠️ con i file e la proposta di tenerla in uno solo e rimandarvi dagli altri.
- **Moduli o comandi doppi**: titoli (`# …`) o sezioni che si sovrappongono, comandi in `.claude/commands/` con lo stesso scopo. ⚠️ con la coppia.
- **Moduli vecchi**: «Revisione doc» (riga `> **Revisione doc:** AAAA-MM`) di 6 mesi o più fa rispetto a oggi. ⚠️ con il numero di moduli e i primi tre per data; la data si aggiorna solo dopo aver riletto il modulo.
- **Mai raggiunti**: moduli di livello 2 (quelli che `CLAUDE.md` non importa) il cui percorso non compare in nessun altro file `.md` di `.claude/consoleclaude/`, in `.claude/commands/`, in `.claude/skills/` né nel `CLAUDE.md` del progetto (`manifest.json` non conta: elenca tutti i file installati). Un `-reference` raggiunto dal proprio modulo conta. I moduli di `workflows/` possono essere letti dai Dot della console, i cui prompt non stanno nel repository: se uno di essi non è citato, segnalalo come «da verificare», non come mai raggiunto. ⚠️ con l'elenco.
- Se un controllo non trova niente: ✅ in una riga sola.

Uscita del check: al massimo 10 righe (sono in più rispetto alle 30 degli altri check), ✅ o ⚠️ per controllo, in sola lettura.

## Regole

- Non modificare nulla — solo diagnosi
- Distingui chiaramente: ❌ bloccante (funzionalità core non funziona), ⚠️ warning (degradato / consigliato), ✅ ok
- Se `.claude/consoleclaude/` non esiste, segnala ❌: la libreria non è installata in questo progetto, va preparato dalla console
- Se la memoria manca: i file stanno nel modello della libreria, la preparazione dalla console li crea
- Max 30 righe di output per i check 1-6 — compatto e azionabile
- Senza l'argomento `manutenzione` il check 7 non gira: ultima riga «Manutenzione: `/lib-doctor manutenzione`»

## Output

```
/lib-doctor — <nome progetto o path>

LIBRERIA
  ✅ INDEX.md e manifest.json presenti
  ❌ CLAUDE.md senza la regione gestita

MEMORIA
  ✅ .claude/memory/ presente
  ⚠️  conventions.md mancante

STRUMENTI IN SESSIONE
  ✅ mcp__ollama-sidecar__* (10 tool)
  ⚠️  mcp__library-router__search non c'è: usa Grep e Glob

REQUISITI
  ✅ Python 3.12 · mcp 2.x · requests
  ⚠️  rtk non c'è — nessun risparmio sui comandi (/rtk-check)

HOOK
  ✅ circuit-breaker.json presente, nessun hook doppio

MANUTENZIONE (solo con l'argomento)
  ⚠️  11 moduli con «Revisione doc» di 6 mesi o più fa
  ✅ nessun modulo di livello 2 mai raggiunto

─────────────────────────────
❌ 1 bloccante  ⚠️ 3 warning  ✅ 4 ok
Priorità: correggi i ❌ prima di lavorare con Claude.
Manutenzione: `/lib-doctor manutenzione`   (riga presente solo senza l'argomento)
```
