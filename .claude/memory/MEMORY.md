---
type: memory
tags: [memory, index]
updated: 2026-10-30
---

# MonitorExtender — .NET 8 (server) + Android/Kotlin (viewer)
> Contesto persistente. Aggiornato da /remember. L'utente usa Obsidian: i [[wikilink]] di questi file sono pensati per il suo vault.

**Stack:** .NET 8 console Windows · GDI+/DXGI · HttpListener · Android Kotlin
**Sprint:** Rilascio 1.0 (bloccato su Play Console, solo utente) + Secondo schermo (extended
desktop, Fase A-E fatte; resta solo da verificare con un'installazione reale il click-through
del driver in Fase D). Prestazioni e affidabilità chiuse il 2026-09-07.
**Aggiornamento:** 2026-12-22

## Contesto
MVP di mirroring MJPEG PC → Android chiuso da tempo (v1.0.0 pubblicata su GitHub, v1.1.0 con il
secondo schermo). In corso in parallelo: pubblicazione Play Store (bloccata su passi manuali
dell'utente in Play Console) e la modalità "secondo schermo" vero (extended desktop, non solo
mirroring) tramite un driver di visualizzazione indiretta di terze parti — vedi [[sprint]] per lo
stato dettagliato e [[decisions]] per le scelte tecniche. H.264/MediaCodec per l'app Android
resta parcheggiato; Desktop Duplication lato server è invece in produzione dal 2026-08-05.
Il 2026-09-07 la pipeline è stata rivista a freddo per prestazioni e affidabilità: 10 punti,
tutti chiusi e misurati sul tablet.
Dal 2026-10-30 la libreria di riferimento è ConsoleClaude (`.claude/consoleclaude/`): `CLAUDE.md` importa solo quella. Le regole .NET della vecchia libreria claude-libs non sono più caricate nel contesto; lo stack reale del progetto è quello descritto sopra. Decisione in [[decisions]] («Libreria: da claude-libs a ConsoleClaude»).

## File memoria (carica su richiesta)
> Path in backtick, **mai** `@file.md`: un `@` è un import e si espande a ogni avvio di sessione, quindi caricherebbe tutti i file qui sotto invece di lasciarli su richiesta. `[[file]]` = wikilink Obsidian (graph).
- `.claude/memory/decisions.md` — [[decisions]] — scelte tecniche con motivazioni
- `.claude/memory/domain.md` — [[domain]] — glossario, entità, regole di business
- `.claude/memory/sprint.md` — [[sprint]] — task correnti e obiettivi
- `.claude/memory/conventions.md` — [[conventions]] — pattern specifici del progetto
- `.claude/memory/tech-debt.md` — [[tech-debt]] — debito tecnico con priorità
- `.claude/memory/backlog.md` — [[backlog]] — funzionalità e idee lungo termine
- `.claude/memory/adr.md` — [[adr]] — ADR formali

## Segnalibri critici
- **Ultima release: v1.3.0** (2026-12-22). Ogni modifica al viewer va provata anche **uscendo** dal
  video e controllando nel registro `client disconnesso`: vedi [[decisions]].
- **Via rete serve il PIN, dal cavo no** (dal 2026-12-22): `/`, `/stream`, `/snapshot`. Il PIN è
  nel menu del tray. Server e app vanno aggiornati insieme. Vedi [[decisions]].
- **Contratto `/stream`:** `multipart/x-mixed-replace; boundary=frame`, ogni parte con
  `Content-Type: image/jpeg` + `Content-Length`, terminata da CRLF. È il contratto che il
  parser Android deve rispettare byte per byte.
- **Parametri banda:** scale 720p · 20 fps · qualità JPEG 60 → ~9.5 Mbit/s, ~57 KB/frame.
- **Costo misurato:** 22.7 ms/frame (21.4 cattura + 1.2 encode) su schermo 1600×900 → tetto
  teorico ~44 fps. La cattura domina, l'encode JPEG è trascurabile.
- **Perché il telefono non si collega — tre cause distinte, tutte silenziose:** 1) `HttpListener`
  senza `netsh http add urlacl` ripiega su localhost; 2) manca la regola firewall in ingresso
  (HTTP.sys gira nel kernel, PID 4, quindi Windows non mostra mai il popup "consenti l'accesso");
  3) la rete è classificata *Public* mentre la regola vale su *Private*. Nei casi 2 e 3 il browser
  resta appeso senza errore: i pacchetti vengono scartati, non rifiutati. Tutto risolto in un colpo
  da `tools/setup-network.ps1 -TrustNetwork`.
- **Misura su WiFi reale (telefono collegato):** ~20 fps sostenuti, 60 KB/frame, ~10 Mbit/s.
  Il costo per frame sale da 22.7 a ~31 ms quando la rete lavora, comunque sotto i 50 ms di budget.
- **Clean Architecture a 4 layer deliberatamente disattesa** su questo progetto: vedi
  [[conventions]].
- **Uno stream MJPEG che tace è indistinguibile da una rete caduta.** Con Desktop Duplication un
  desktop immobile non produce frame — è corretto — ma senza byte sul filo il client Android cade
  sul suo `readTimeout` da 10 s e si riconnette, con un sintomo che sembra di rete. Risolto con la
  ripubblicazione dell'ultimo frame ogni 2 s. Vale come regola generale del progetto: qualsiasi
  ottimizzazione che riduca il traffico va confrontata con i timeout del client.
- **Le misure di prestazioni vanno fatte A/B nello stesso momento**, disattivando la modifica e
  rideployando: il costo di cattura dipende da quanto sta cambiando lo schermo, che è la
  variabile meno controllabile. Vedi [[conventions]].
- **Prima di dire "non funziona", controlla quale exe gira davvero.** L'avvio automatico rilancia
  sempre `%LOCALAPPDATA%\MonitorExtender\MonitorExtender.Server.exe`, che **non si aggiorna da
  sola** quando si committa codice nel repo. Dal 2026-09-07 il redeploy è un comando solo:
  **`powershell -File tools\dev-deploy.ps1`** (ferma, compila, sostituisce, riavvia;
  `-NoRestart` lo lascia fermo, come vogliono `--probe` e `--compare`). `publish-server.ps1`
  serve invece a preparare l'archivio di release, non a questo. Confronta `/info` con
  `LastWriteTime` dell'exe installato prima di indagare un "bug" nel codice.
  Vedi [[decisions]], [[tech-debt]].
