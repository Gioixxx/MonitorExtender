---
description: "Ottimizza i moduli caricati nel contesto"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /context-prune — Ottimizza i moduli caricati nel contesto

Analizza i moduli della libreria caricati nel contesto (la regione gestita di `CLAUDE.md`, che importa il livello 1) e propone cosa saltare per il task corrente: ridondanze, moduli non pertinenti, duplicazioni implicite.

## Input

- `CLAUDE.md` del progetto: la regione gestita e i moduli del livello 1 che importa
- `.claude/consoleclaude/manifest.json`: stack e addon installati
- I moduli del livello 2 in `.claude/consoleclaude/` (i `-reference` e gli snippet, che non sono importati): servono per dire cosa si può leggere solo quando serve
- Task o obiettivo corrente fornito dall'utente (es. "sto solo debuggando un endpoint", "sto scrivendo test", "refactoring del dominio")
- `@.claude/memory/conventions.md` per capire le scelte progettuali consolidate

## Regole

- Non modificare nessun file — solo analisi e proposta. La regione gestita di `CLAUDE.md` la riscrive ConsoleClaude: per togliere un modulo in modo stabile cambia stack o addon nella preparazione del progetto; qui si propone solo cosa saltare nella sessione corrente
- Proponi solo rimozioni sicure: non suggerire mai di saltare il modulo dello stack primario o `.claude/consoleclaude/workflows/iterative-dev.md`
- Un modulo è **ridondante** se: (a) sia X.md che X-reference.md sono caricati e la sessione non richiede esempi di codice dettagliati, oppure (b) sia lo snippet che il modulo stack sono caricati e il task è solo architetturale
- Un modulo è **non pertinente** se il suo dominio non ha relazione con il task corrente (es. un modulo di autenticazione mentre il task è solo refactoring del dominio)
- Un modulo è **sostituibile** se esiste una versione più leggera (es. il `-reference.md` completo può non essere letto, lasciando solo il `.md` base)
- Mantieni sempre i moduli legati alla sicurezza se il task tocca auth, API pubbliche o input utente
- Segnala se un modulo compare due volte nel contesto (importato in due punti). Se c'è `.claude/context-audit.jsonl`, `python .claude/consoleclaude/tools/context_report.py --report` mostra i file davvero caricati e i duplicati; se Python o il file non ci sono, ragiona dagli import

## Procedura

### Step 1 — Inventario
Elenca tutti i moduli caricati: la regione gestita di `CLAUDE.md`, i moduli del livello 1 importati, la memoria importata.

### Step 2 — Classificazione per task
Per ogni modulo, valuta la pertinenza rispetto al task corrente:
- **Core** (non toccare): stack primario, arch principale, iterative-dev
- **Pertinente**: direttamente utile per il task
- **Opzionale**: utile ma non essenziale per questo task specifico
- **Ridondante**: duplicato implicito o coperto da un altro modulo già caricato
- **Non pertinente**: dominio non correlato al task

### Step 3 — Proposta contesto ottimizzato
Costruisci la lista ridotta mantenendo solo Core + Pertinente, con annotazioni per gli Opzionali che potrebbero servire.

## Output

```
/context-prune — task: "<task corrente>"

INVENTARIO (12 moduli caricati)
  Livello 1 importati:  10 moduli
  Memoria importata:     2 file

ANALISI
  ✅ Core (non toccare):       3  (dotnet, clean-arch, iterative-dev)
  ✅ Pertinenti al task:       4  (api-design, testing, dotnet-patterns, token-economics)
  ⚠️  Opzionali:               2  (security, auth-patterns)
  🗑️  Ridondanti:              2  (dotnet-reference → coperto da dotnet)
  ❌ Non pertinenti:           1  (style-system → task è backend puro)

CONTESTO OTTIMIZZATO (7 moduli → risparmio ~42%)
  clean-arch
  api-design
  dotnet
  dotnet-patterns
  iterative-dev
  testing
  token-economics

DA SALTARE (sicuri da omettere per questo task)
  style-system   — dominio non correlato

OPZIONALI (rileggi con Read se il task evolve)
  security       — se il task tocca input utente o API pubbliche
```

L'esempio è per un progetto .NET con un solo addon: i nomi sono quelli dei moduli, senza percorso, e cambiano con lo stack e gli addon installati.
