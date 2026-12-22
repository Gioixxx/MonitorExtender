---
type: conventions
tags: [memory, conventions]
updated: 2026-12-22
---

# Convenzioni Locali
Pattern e regole specifiche del progetto. Workaround che generano debito → [[tech-debt]].

## Template
### [Nome convenzione]
- **Contesto:** [quando si applica]
- **Regola:** [descrizione precisa]
- **Esempio:** [codice/pattern]
- **Perché diverge:** [motivazione]

---

### Niente Clean Architecture a 4 layer
- **Contesto:** `src/MonitorExtender.Server/`.
- **Regola:** un solo progetto console, un file per responsabilità
  (`ScreenCapturer`, `JpegEncoder`, `FrameBroker`, `MjpegServer`, `StreamOptions`).
  Nessun Domain/Application/Infrastructure/API, nessun MediatR, nessun EF Core.
- **Perché diverge:** i moduli di architettura della vecchia libreria (`stacks/dotnet.md` di claude-libs, non più importato dal 2026-10-30; `arch/clean-arch.md` resta in ConsoleClaude) descrivono
  un'applicazione gestionale multi-tenant con DB e CQRS. Qui non c'è dominio, non c'è
  persistenza e non ci sono use case: sono ~400 righe che spostano pixel. Applicare i 4 layer
  produrrebbe solo cartelle vuote. Valgono comunque le regole trasversali: niente logica nel
  punto d'ingresso HTTP, una responsabilità per classe, iterazione a piccoli passi verificabili.

### Le convenzioni REST della vecchia libreria (`arch/api-design.md`) valgono solo in parte
- **Contesto:** endpoint del server MJPEG.
- **Regola:** le rotte sono `/`, `/stream`, `/snapshot` — nessun `/api/v1/`, nessun plurale,
  nessuna paginazione, nessun error body JSON.
- **Perché diverge:** non è una REST API su risorse ma un trasporto per uno stream continuo.
  Restano validi status code semantici (200/404) e il divieto di esporre dettagli interni.

### Verifica end-to-end prima di allargare
- **Contesto:** tutto il progetto.
- **Regola:** ogni fase si chiude con una misura reale, non con "compila". Fase 1 → frame JPEG
  salvato e guardato; Fase 2 → fps/banda/integrità misurati su stream vero
  (`tools/test-stream.ps1`) e test dal browser del telefono.
- **Perché diverge:** non diverge, è l'applicazione stretta di `.claude/consoleclaude/workflows/iterative-dev.md` a
  un progetto dove il "test unitario" direbbe poco: quello che conta è il flusso di byte.

### Una misura di prestazioni vale solo contro se stessa
- **Contesto:** ogni volta che si afferma che una modifica ha reso qualcosa più veloce.
- **Regola:** il confronto si fa **A/B nello stesso ambiente e a pochi minuti di distanza**,
  disattivando la modifica (una riga commentata, una condizione forzata), ricompilando,
  rideployando con `tools/dev-deploy.ps1` e ripetendo esattamente la stessa prova. Non si
  confrontano mai due sessioni diverse, né una misura di oggi con un numero scritto in memoria
  settimane fa.
- **Esempio:** per l'ottimizzazione DXGI del 2026-09-07, `var desktopChanged = true;` al posto
  della condizione vera, `dev-deploy.ps1`, stesso movimento del mouse generato dallo stesso
  script, stessa lettura di `[capture] … ms/frame`.
- **Perché diverge:** in questo progetto il costo di cattura dipende da **quanto sta cambiando
  lo schermo**, che è la variabile meno controllabile di tutte. Nella stessa sessione la prima
  lettura sembrava dare un miglioramento di 8× (15 → 1,8 ms/frame): erano due momenti diversi,
  e in mezzo il desktop aveva smesso di aggiornarsi. Il confronto A/B corretto dava −30%
  (2,6 → 1,8 ms). Lo stesso vale per il resto della misura: `--compare` va lanciato a server
  fermo perché due catture concorrenti dello stesso schermo si ostacolano — cautela già
  registrata in [[decisions]] il 2026-07-28 e ancora valida.
- **Corollario:** se una prova sul campo non riesce a riprodurre il "prima", si scrive che non
  ci si è riusciti. Il keep-alive del 2026-09-07 è verificato solo nel verso positivo, ed è
  annotato così in [[decisions]].

### L'APK di release si prova come app separata
- **Contesto:** prima di pubblicare una release Android.
- **Regola:** per il solo tempo della prova si aggiunge `applicationIdSuffix = ".reltest"` in
  `android/app/build.gradle.kts`, si compila `assembleRelease`, si installa, si prova, si
  disinstalla e si ripristina il file.
- **Perché diverge:** la release passa da R8 e va provata, ma ha una firma diversa dalla debug:
  installarla sopra obbligherebbe a disinstallare l'app in uso, perdendone i dati.
- **Attenzione:** la compilazione di prova sovrascrive l'APK in `build/outputs`; copiare prima
  quello da pubblicare in `dist/`.
