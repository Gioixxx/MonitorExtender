---
type: tech-debt
tags: [memory, tech-debt]
updated: 2026-12-22
---

# Tech Debt
Registro debito tecnico con priorità. Aggiornato da /session-end. Origine spesso in [[conventions]].

## Template
### [Titolo breve]
- **Priorità:** Alta / Media / Bassa
- **Area:** [modulo/layer/feature]
- **Data:** [YYYY-MM-DD]
- **Descrizione:** [problema: duplicazione, workaround, ecc.]
- **Perché rimandato:** [motivo]
- **Impatto:** [rallenta sviluppo / rischio bug]
- **Risoluzione:** [piano suggerito]

---

### `ScreenCapturer` non si accorge se il monitor cambia a runtime
- **Priorità:** Media
- **Area:** `src/MonitorExtender.Server/ScreenCapturer.cs`
- **Data:** 2026-08-04
- **Descrizione:** `SourceWidth`/`SourceHeight` vengono letti una sola volta nel costruttore
  (`GetSystemMetrics`) e mai più aggiornati. Riprodotto: il server era partito con un monitor
  HDMI (HP E202, 1600×900) collegato al PC ma dal login precedente la risoluzione cache era
  rimasta a un fallback di 1024×768. Risultato: `CopyFromScreen` continuava a copiare solo
  l'angolo in alto a sinistra da 1024×768 del desktop reale — sul tablet si vedeva "mezzo
  schermo" (in realtà un ritaglio, non un letterbox). Confermato via `/info`
  (`source":"1024x768"` invece di `1600x900`) e risolto con un semplice riavvio del processo.
- **Perché rimandato:** il caso (monitor collegato/scollegato mentre il server già gira, o
  cambio di risoluzione desktop a runtime) non era mai stato considerato: finora il PC era
  sempre stato senza monitor. Ora che un monitor reale è collegato è un caso concreto, non solo
  teorico.
- **Impatto:** silenzioso — nessun errore in log, nessun crash, solo un frame croppato che
  sembra un bug di rendering lato Android finché non si controlla `/info`.
- **Risoluzione:** far ricontrollare a `ScreenCapturer`/`FrameBroker` la risoluzione a ogni
  giro (o almeno periodicamente) e ricreare `_full`/`_scaled` se cambia, invece di richiedere
  un riavvio manuale del processo.
- **Risolto 2026-08-25 (Fase B, commit `cc7bbec`):** `FrameBroker.ReconcileMonitor` ricontrolla
  ora periodicamente (~5s). Spostato in Archiviato.

### Nessuno script di redeploy per la copia installata dell'exe
- **Priorità:** Media
- **Area:** `tools/`, `%LOCALAPPDATA%\MonitorExtender\`
- **Data:** 2026-08-26
- **Descrizione:** `tools/publish-server.ps1` prepara lo zip per la release GitHub, ma niente
  aggiorna la copia installata in `%LOCALAPPDATA%\MonitorExtender\` (quella che l'avvio
  automatico rilancia a ogni login) con una build locale. Riprodotto: quella copia è rimasta
  ferma alla build del 10 agosto per due settimane, mentre nel repo si committavano Fase A/B/C
  del secondo schermo — il codice testato/committato non era quello davvero in esecuzione,
  finché non è stato notato confrontando `/info` con `LastWriteTime` dell'exe. Dettagli in
  [[decisions]] ("Il 'secondo schermo non funziona' era un exe installato fermo al 10 agosto").
- **Perché rimandato:** finora bastava lanciare l'exe a mano dalla cartella di build per testare
  durante una sessione; il problema si manifesta solo dopo un riavvio/logout successivo, quando
  l'avvio automatico ripristina silenziosamente la copia vecchia — un ritardo che rende facile
  non collegare causa ed effetto.
- **Impatto:** rischio concreto di ripetersi a ogni sessione futura che riavvia il PC tra un test
  e l'altro: si rischia di "verificare" comportamenti sulla build sbagliata senza accorgersene.
- **Risoluzione:** uno script minimo (`tools/dev-deploy.ps1`?) che fermi il processo, compili
  Release self-contained, sostituisca l'exe in `%LOCALAPPDATA%\MonitorExtender\` e lo riavvii —
  variante "solo per test locali" di `publish-server.ps1`, non ancora scritta.
- **Risolto 2026-09-07 (commit `9ed844f`):** `tools/dev-deploy.ps1` scritto e usato quattro volte
  nella stessa sessione. Spostato in Archiviato.

### Il server .NET non ha alcun test automatico
- **Priorità:** Media
- **Area:** `src/MonitorExtender.Server/` — tutto
- **Data:** 2026-09-07
- **Descrizione:** non esiste un progetto di test .NET. Le sette correzioni di affidabilità del
  2026-09-07 sono verificate solo sul campo, e alcune coprono percorsi che sul campo non si
  riproducono a comando: il ripristino dell'area del cursore in `DuplicationCapturer` (un
  rettangolo sbagliato lascia scie), il gate dei 60 s su DXGI in `ScreenSourceFactory`, il
  riaggancio del monitor preferito, la deduplicazione del registro. Il client Android ha invece
  3 test unitari, ed è stato proprio uno di quelli (`riusa lo stesso buffer tra un frame e
  l'altro`) a impedire che il pool di buffer rompesse in silenzio l'API di `MjpegStream`.
- **Perché rimandato:** la parte davvero delicata è quella che tocca GDI/DXGI/Win32, cioè quella
  che un test unitario non può esercitare senza uno schermo vero. Il valore starebbe nella logica
  pura, che è poca ma non nulla.
- **Impatto:** ogni modifica futura a questi file riparte da zero con verifiche manuali, e una
  regressione silenziosa (una scia, un frame nero, un monitor che non si riaggancia) si scopre
  guardando il tablet.
- **Risoluzione:** un progetto xUnit sulla logica senza dipendenze da Windows — clamp e
  transizioni di `LiveSettings` (`Apply`/`FallBackToPrimary`/`RestorePreferredMonitor`), parsing
  dei comandi di `MjpegServer.Apply`, calcolo di `TargetWidth`/`TargetHeight`, round-trip di
  `SettingsStore`. Non tenta la cattura: quella resta verifica sul campo.

### `settings.json` viene scritto senza atomicità
- **Priorità:** Bassa
- **Area:** `src/MonitorExtender.Server/SettingsStore.cs`
- **Data:** 2026-09-07
- **Descrizione:** `Save` usa `File.WriteAllText` diretto. Un'interruzione a metà (spegnimento,
  disco pieno) lascia un JSON troncato; al riavvio `Load` lo scarta e si riparte dai valori
  predefiniti — degrada bene, ma la scelta del monitor si perde in silenzio.
- **Perché rimandato:** la finestra è di pochi millisecondi su un file di 60 byte, e la perdita
  costa una riselezione dal menu, non dati veri.
- **Impatto:** trascurabile finché il file resta questo. Diventa rilevante se un giorno ci
  finiscono dentro impostazioni che l'utente non può ricostruire a memoria.
- **Risoluzione:** scrivere su `settings.json.tmp` e poi `File.Move(..., overwrite: true)`.

### Il watchdog riavvia un thread morto, non ne sblocca uno fermo
- **Priorità:** Bassa
- **Area:** `src/MonitorExtender.Server/FrameBroker.cs` (`WatchdogLoop`)
- **Data:** 2026-09-07
- **Descrizione:** se il ciclo di cattura termina per un'eccezione, il watchdog lo ricrea. Se
  invece resta bloccato dentro una chiamata di sistema che non torna (`AcquireNextFrame`,
  `CopyFromScreen`), può soltanto scrivere una riga nel registro: in .NET Core non esiste
  `Thread.Abort` e interrompere un thread fermo in codice nativo non è un'operazione sicura.
- **Perché rimandato:** metà del problema è risolta, ed è la metà osservabile; l'altra non ha
  una soluzione in-process semplice.
- **Impatto:** in quel caso lo stream resta fermo finché non si riavvia il processo a mano — ma
  almeno il registro dice che il blocco è nella cattura e non nella rete.
- **Risoluzione:** isolare la cattura in un processo figlio che il server possa terminare e
  rilanciare. Sproporzionato per ora: si riapre solo se il caso si presenta davvero.

### Il riepilogo dei messaggi ripetuti può non essere mai scritto
- **Priorità:** Bassa
- **Area:** `src/MonitorExtender.Server/Log.cs`
- **Data:** 2026-09-07
- **Descrizione:** la deduplicazione conta le ripetizioni e scrive `↑ ripetuto altre N volte`
  solo quando arriva una riga **diversa**. Se un errore si ripete e poi il server torna
  silenzioso, il conteggio resta appeso e quel riepilogo non compare: nel registro si vede una
  sola occorrenza di un errore che si era ripetuto cento volte.
- **Perché rimandato:** il messaggio originale viene comunque scritto una volta, che è
  l'informazione diagnostica principale; e nella pratica il server scrive comunque la riga di
  statistiche `[capture]` ogni 5 secondi, che fa da innesco.
- **Impatto:** si perde la misura di quanto un problema fosse insistente.
- **Risoluzione:** far uscire il riepilogo anche a tempo, dal thread che già passa di lì
  (il ciclo di cattura, o il watchdog ogni 5 s).

### `dev-deploy.ps1` produce un eseguibile molto più grande di `publish-server.ps1`
- **Priorità:** Bassa
- **Area:** `tools/dev-deploy.ps1`
- **Data:** 2026-09-07
- **Descrizione:** l'exe generato pesa **154,6 MB**, contro i ~68 MB documentati per l'archivio
  di release prodotto da `publish-server.ps1`. I flag sono quasi gli stessi; la differenza più
  evidente è `PublishReadyToRun`, che però dovrebbe far crescere la dimensione, non calare.
  La causa non è stata indagata.
- **Perché rimandato:** irrilevante allo scopo dello script (una copia locale per i test), e la
  build di release non è toccata.
- **Impatto:** nessuno funzionale; solo spazio su disco e qualche secondo di copia in più.
- **Risoluzione:** confrontare i due `dotnet publish` a parità di flag e capire cosa entra in
  più; allineare `dev-deploy.ps1` se non costa tempo di compilazione.

### Manifest ConsoleClaude con stack non pertinenti
- **Priorità:** Media
- **Area:** `.claude/consoleclaude/manifest.json`, blocco `consoleclaude` di `CLAUDE.md`
- **Data:** 2026-10-30
- **Descrizione:** il manifest installa nestjs, nextjs, angular, fastapi, react-native, go e 7 moduli trasversali (style-system, security, auth-patterns, docker, ci-cd, database, a11y). Nessuno è pertinente, e nessuno è .NET. Il prefisso caricato a ogni turno cresce per niente.
- **Perché rimandato:** il blocco è gestito dalla console.
- **Impatto:** costo di token a ogni turno di ogni Dot; nessuna regola .NET nel contesto.
- **Risoluzione:** reinstallare gli stack dalla console. Decidere se serve uno stack .NET (oggi non c'è nel manifest).

### 16 comandi di INDEX assenti dal manifest di ConsoleClaude
- **Priorità:** Media
- **Area:** `.claude/commands/`, `.claude/consoleclaude/INDEX.md`
- **Data:** 2026-10-30
- **Descrizione:** 16 comandi citati in INDEX (`commit`, `handoff`, `review`, `test`, `sprint`, `session-end`, ecc.) non sono nel manifest: probabilmente sono le versioni di claude-libs, non verificato quale prevalga.
- **Perché rimandato:** fuori ambito di T-0002.
- **Impatto:** comportamento dei comandi forse diverso da quello atteso.
- **Risoluzione:** task a parte, confronto con la console.

### `Log.Rotate` e `UnauthorizedAccessException`
- **Priorità:** Bassa
- **Area:** `src/MonitorExtender.Server/Log.cs`
- **Data:** 2026-12-22
- **Descrizione:** `Rotate` intercetta solo `IOException`. Un `UnauthorizedAccessException` da `File.Delete`/`File.Move` arriva a `Emit`, che chiude il writer senza impostare `_nextRotateTicks`: la rotazione viene ritentata a ogni riga. Trovato con `/dotnet-check`, non riprodotto.
- **Perché rimandato:** caso raro (`server.log.1` in sola lettura o senza permessi).
- **Impatto:** il registro cresce oltre 1 MB, con riaperture del file a ogni riga.
- **Risoluzione:** `catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)` in `Rotate`.

### `memory-sync.json` modificato senza decisione
- **Priorità:** Media
- **Area:** `.claude/memory-sync.json` (usato da claude-libs e da ConsoleClaude)
- **Data:** 2026-10-30
- **Descrizione:** `model`, `ollamaUrl` e `consolidate.model` sono svuotati rispetto a HEAD (`qwen3-coder:30b`, `http://localhost:11434`). Non è chiaro se viene dall'upgrade o da ConsoleClaude. Senza `models.json` vale il default del client: si perde il pin al modello. Il `.bak` ha i valori vecchi.
- **Perché rimandato:** decisione dell'utente.
- **Impatto:** il sync può usare un modello diverso da quello previsto.
- **Risoluzione:** mettere la scelta del modello in `models.json` (ConsoleClaude), oppure ripristinare i valori.
- **Stato (2026-10-30):** tenuto e committato per decisione utente; il modello lo decide `models.json` di ConsoleClaude, come previsto da ConsoleClaude. `model` e `ollamaUrl` restano vuoti.

### Il tasto del mouse può restare premuto se il cavo si stacca
- **Priorità:** Media
- **Area:** `InputInjector.cs`, `UsbLinkWatcher.cs`
- **Data:** 2026-12-22
- **Descrizione:** se il collegamento cade a metà trascinamento, il rilascio non arriva mai. Dedotto dal codice, non riprodotto.
- **Impatto:** il PC resta con il tasto sinistro premuto.
- **Risoluzione:** il server tiene i pulsanti premuti e li rilascia quando il collegamento cade.

### La connessione sembra restare aperta con l'app in secondo piano
- **Priorità:** Bassa
- **Area:** `ViewerActivity.kt`
- **Data:** 2026-12-22
- **Descrizione:** in una prova sull'HONOR Pad 10 il registro segnava la disconnessione solo al ritorno nell'app, in un'altra subito. Non indagato; ipotesi: app congelata dal sistema.
- **Impatto:** il PC forse continua a catturare mentre nessuno guarda.
- **Risoluzione:** chiudere la chiamata OkHttp in `onStop` e verificare nel registro.

## Priorità
- **Media:** il server .NET non ha alcun test automatico; manifest con stack non pertinenti; 16 comandi di INDEX da verificare; `memory-sync.json` modificato senza decisione.
- **Bassa:** scrittura non atomica di `settings.json`; watchdog che non sblocca un thread fermo; riepilogo del registro che può non uscire; dimensione dell'exe di `dev-deploy.ps1`; `Log.Rotate` non gestisce `UnauthorizedAccessException`; `Bash(rtk git *)` in `settings.local.json:5` autorizza anche `push`, `reset --hard`, `clean -fd` (stringere a `rtk git status *`, `diff *`, `log *`); fuori dalla console non c'è nessun guard né circuit-breaker (scelta fatta, da dirlo all'utente); `post-commit.disabled` si può cancellare, ma prima verificare se `git_hook_present` guarda anche le varianti del nome.

## Archiviato
- **2026-12-22 — MonitorExtender nel registro di claude-libs.** Tolta la riga da `claude-libs-projects.txt` (copia `.bak-20261222` accanto).
- **2026-12-22 — 5 comandi da reinstallare.** Reinstallati dalla console, commit `6434245`.
- **2026-10-30 — Hook post-commit di memory-sync della vecchia libreria.** Risolto in T-0002. Correzione allo stato sbagliato di T-0001: il hook non era disattivato durante T-0001, era attivo; i commit di T-0001 sono partiti con il hook acceso. Rinominato in `.git/hooks/post-commit.disabled` in T-0002 (decisione utente). `.claude/memory-sync-runner.sh` tolto dal repo (commit 84add58).
- **2026-10-30 — `.claude/settings.json` con hook di claude-libs.** Risolto in T-0002: file tolto (commit d3cde85). Le 3 righe `ensure-ollama.ps1` in `.claude/settings.local.json` (ignorato) sono tolte. Gli hook di ConsoleClaude si verificano in una sessione nuova (Fase 9, aperta).
- **2026-10-30 — `write-dotnet` e `dotnet-check` legati alla junction `.claude/libs/`.** Risolto in T-0002 (commit 89ddd15): skill riscritta (circa 28 righe) e comando corto, senza `.claude/libs`. Junction rimossa con `rmdir` senza `/s`; clone intatto, 672 file. Vedi `decisions.md`.
- **2026-10-30 — `workspace.json` a 1.33.0 con claude-libs 2.14.1 (drift di reconcile).** Risolto in T-0002 (commit 9349ccc): ridotto a `name` e `stack`. Il rischio di reconcile resta aperto per il registro (voce Alta sotto).
- **2026-10-30 — `dot.md`, `dream.md`, `ralph/lib/_llm.ps1` non tracciati.** Risolto in T-0002: cancellati su disco.
- **2026-10-30 — `session-log.md` tracciato in git.** Risolto in T-0002: `git rm --cached` (commit da fare), il file resta su disco e ignorato da `.claude/.gitignore:4`.
- **2026-10-30 — permessi di `settings.local.json` su claude-libs.** Risolto in T-0002: tolte le 3 righe; restano 4 permessi.
- **2026-09-07 — Nessuno script di redeploy per la copia installata dell'exe.** Risolto da
  `tools/dev-deploy.ps1` (commit `9ed844f`): ferma il processo, compila Release self-contained,
  attende che Windows rilasci davvero l'immagine — `Stop-Process` ritorna prima, e la copia
  falliva con "file in uso" a processo già terminato — sostituisce l'exe e riavvia. `-NoRestart`
  lo lascia fermo, che è la condizione richiesta da `--probe`/`--compare`. Usato quattro volte
  nella sessione in cui è stato scritto.
- **2026-08-25 — `ScreenCapturer` non si accorge se il monitor cambia a runtime.** Risolto in
  Fase B (`FrameBroker.ReconcileMonitor`, ricontrollo ogni ~5s), commit `cc7bbec`.
