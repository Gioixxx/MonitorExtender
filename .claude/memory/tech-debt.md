---
type: tech-debt
tags: [memory, tech-debt]
updated: 2026-08-26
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

## Priorità
- **Alta:** [item bloccanti]
- **Media:** nessuno script di redeploy per la copia installata dell'exe — vedi sopra.
- **Bassa:** [miglioramenti non urgenti]

## Archiviato
- **2026-08-25 — `ScreenCapturer` non si accorge se il monitor cambia a runtime.** Risolto in
  Fase B (`FrameBroker.ReconcileMonitor`, ricontrollo ogni ~5s), commit `cc7bbec`.
