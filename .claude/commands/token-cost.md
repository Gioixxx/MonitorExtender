---
description: "Diagnostica costo token della sessione"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /token-cost — Diagnostica costo token della sessione

Misura quanto sta cachando il prefisso e quanto pesa il preambolo sempre caricato, poi propone tagli concreti. Solo diagnostica — non modifica file (come `/rtk-check`).

## Input

- `usage` dai transcript del progetto: `cache_read_input_tokens`, `cache_creation_input_tokens`, `input_tokens`, `output_tokens`, letti da `.claude/consoleclaude/tools/cache-audit.js`
- `.claude/context-audit.jsonl` (scritto dall'hook `InstructionsLoaded` della console): i file che Claude Code ha **davvero** caricato all'avvio, con la dimensione
- `CLAUDE.md` del progetto: la regione gestita e i moduli che importa (dimensione del preambolo fisso, quando l'audit non c'è)
- Modello in uso (prezzi e cache read per modello: `.claude/consoleclaude/workflows/token-economics-reference.md` §3, letti dalla fonte)

## Regole

- **Cache hit-rate** = `cache_read / (cache_read + cache_creation + input)` sugli ultimi turni. < ~50% su turni ripetuti ⇒ probabile silent-invalidator (vedi `.claude/consoleclaude/workflows/token-economics.md` e la checklist nel reference).
- **Dimensione preambolo**: stima i token di `CLAUDE.md` e dei moduli importati; segnala i moduli di livello 1 che non servono sempre (candidati al livello 2, da leggere con Read solo quando servono).
- **Routing**: se la sessione è dominata da task meccanici (sintesi, classificazione, brief), segnala quelli che il **sidecar** (modello locale, gratis) potrebbe fare. Con `mcp__ollama-sidecar__*` in sessione la chiamata è la regola del flusso, non un suggerimento; se lo strumento non c'è (Python o modello locale assenti, sidecar spento) non è un'anomalia: dillo e non proporre altro.
- **Compliance routing**: leggi `sidecar.policy`, `sidecar.calls24h`, `sidecar.topTool` e `sidecar.flows` dall'output di `cache-audit.js` (ultime 24 ore, tutti i transcript del progetto e dei Dot). `policy: "violated"` vuol dire: sidecar in sessione (`inSession`), flussi meccanici fatti (`/commit`, `/changelog`, `/handoff`, `/session-end`, Dot Git, Archivista) e 0 chiamate: segnala in rosso «policy non rispettata», con i flussi. `"no-data"` (`mcp__ollama-sidecar__*` non in sessione, gli strumenti non ci sono): non segnalare nulla, non è un'anomalia.
- **Handoff**: conta i file in `.claude/dots-exchange/*/` (Glob) e quanti finiscono con `-rapporto-auto.md` (salvati dalla console perché un Dot ha consegnato un rapporto lungo senza file). Se non c'è la cartella, scrivi «nessun dato».
- Non proporre rimozioni dello stack primario o di `.claude/consoleclaude/workflows/iterative-dev.md`.
- Niente modifiche: solo report.

## Procedura

1. Esegui `node .claude/consoleclaude/tools/cache-audit.js` (transcript del progetto corrente; `--last N` per più turni, `--newest` per il transcript globale più recente) → hit-rate per turno, media, trend di `input_tokens` (non cachato), chiamate al sidecar. Se `node` non c'è o il comando fallisce, estrai `usage` a mano dal transcript, oppure salta CACHE e ROUTING e dillo nel report.
2. Misura il preambolo fisso: se esiste `.claude/context-audit.jsonl`, esegui `python .claude/consoleclaude/tools/context_report.py --report --check` (token reali all'avvio, file più pesanti; exit 1 se un file è caricato due volte). Se Python non c'è, o il file `.jsonl` non esiste (gli hook della console non erano attivi, o manca `.claude/consoleclaude/`), stima da `CLAUDE.md` e dai moduli importati e scrivi «misura non disponibile».
3. Cerca silent-invalidator nel prefisso (date, UUID, JSON non ordinato, set di tool variabile).
4. Identifica candidati: moduli di livello 1 non sempre utili, moduli ridondanti (`X.md` + `X-reference.md` entrambi importati), task offloadabili sul sidecar.
5. Prendi da `cache-audit.js` il campo `sidecar` (`policy`, `calls24h`, `topTool`, `flows`) per il riquadro ROUTING, e conta i file di interscambio per HANDOFF.

## Output

```
/token-cost

CACHE
  Hit-rate (ultimi 3 turni):  82%   ✅ (read 41k / write 2k / fresh 7k)
  Trend input non cachato:    ↓ stabile
  Silent-invalidator:         nessuno   (oppure: ⚠️ data nel prefisso, in alto)

PREAMBOLO FISSO (~token)
  CLAUDE.md + regione gestita:   ~3.8k
  Moduli di livello 1:           ~2.1k   (1 non sempre utile → livello 2)
  (misura reale da context-audit: sì / «misura non disponibile»)

ROUTING
  Task meccanici (sintesi/classificazione) → sidecar  (locale, gratis)
  Chiamate sidecar (24h): 12  (top: draft_commit_message)   ✅ policy rispettata
  (oppure: 🔴 0 chiamate sidecar nelle ultime 24h con il sidecar in sessione e commit 2, archivista 1 — policy non rispettata)
  (oppure: sidecar non in sessione — nessun dato)

HANDOFF
  File di interscambio: 9, salvati dalla console: 2   (oppure: nessun dato)

AZIONI RACCOMANDATE
  1. Sposta un modulo di livello 1 al livello 2 (leggilo solo quando serve) → -1.2k token/sessione
  2. /context-prune: 2 moduli ridondanti per il task corrente
  3. Delega le sintesi ricorrenti ai tool del sidecar
```
