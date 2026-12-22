---
type: sprint
tags: [memory, sprint]
updated: 2026-12-22
---

# Sprint Corrente
Stato lavoro in corso. Aggiornato con /sprint. Backlog in [[backlog]], debito in [[tech-debt]].

## Sprint attivo
- **Nome/Numero:** Rilascio 1.0
- **Periodo:** 2026-07-28 → in corso
- **Obiettivo:** pubblicare il server su GitHub (fatto) e l'app sul Play Store (in corso)

## Task
- [x] Creare la chiave di firma e produrre il bundle firmato — fatto dall'utente, AAB compilato
  e ricontrollato il 2026-08-25 (`gradlew bundleRelease` → `BUILD SUCCESSFUL`, firma valida)
- [x] Catturare gli screenshot della scheda — 2026-08-25, 2 screenshot in `docs/store/`
      (schermata iniziale + viewer via USB), catturati via `adb` con il PC sul desktop pulito
- [x] Attivare GitHub Pages — online, verificato (landing + privacy → 200)
- [x] Verificare il nome nel file `LICENSE` — confermato "Giuseppe Mantello", nessuna modifica
- [x] Pubblicare la release del server su GitHub — v1.0.0, installer + zip allegati
- [ ] Creare l'account Google Play Console, caricare l'AAB, form data-safety, inviare in
      revisione — **solo utente**, nessuna azione possibile da qui

**Tutto il materiale della scheda store (descrizione IT/EN, data-safety, content rating, icona,
immagine in evidenza, screenshot) è pronto in `docs/play-store.md` e `docs/store/`. L'unico
passo rimasto è interamente nella Play Console e va fatto dall'utente.**

## Secondo schermo (extended desktop) — in corso, 2026-08-25
Nuovo filone di lavoro parallelo a Rilascio 1.0. Piano completo (contesto, decisioni, design,
fasi) in `C:\Users\Gioix\.claude\plans\possiamo-mettere-l-impostazione-per-binary-church.md`.

**Decisioni prese con l'utente:** driver di terze parti bundlato nell'installer come componente
opzionale (non scritto da zero — servirebbe firma WHQL/EV, sproporzionato); monitor virtuale
sempre presente una volta installato (non creato/distrutto a runtime); scelta della modalità solo
dal tray del PC, **app Android invariata**. Dettagli e motivazioni in [[decisions]].

**Task:**
- [x] Fase A — enumerazione monitor (`MonitorInfo.cs`, `MonitorEnumerator.cs`, `--list-monitors`),
      rilevamento primario via `MonitorFromPoint`/`GetMonitorInfo`
- [x] Fase B — cattura GDI+DXGI parametrizzabile su un monitor qualsiasi, cursore corretto per
      l'offset, sottomenu "Schermo" nel tray, fix del debito tecnico sulla risoluzione stantia
      (`FrameBroker.ReconcileMonitor`, ricontrollo ogni ~5s)
- [x] Fase C — input (`/input`) mappato sui confini reali del monitor in streaming
      (`MOUSEEVENTF_VIRTUALDESK`), non più sempre sul primario
- [x] Fase D — commit `79d8579`. Installer: bundling del driver di terze parti.
      `tools/fetch-vdd.ps1` (nuovo,
      scarica+verifica SHA256 pinnato), task `vdd` in `installer/MonitorExtender.iss` (Files +
      Run, nessun UninstallRun di proposito), voce facoltativa nel tray. Niente
      `tools/install-vdd.ps1` separato: non serve, vedi [[decisions]]. Build end-to-end
      verificata (`build-installer.ps1` → installer 96,3 MB con `vdd` incluso, compilazione
      pulita). **Non verificato**: il click-through reale (UAC, GUI di VDC, uninstall che
      lascia il monitor) — richiede interazione manuale, lasciato all'utente.
- [x] Fase E — documentazione. `README.md`: nuova sezione "Secondo schermo vero (opzionale)",
      callout iniziale aggiornato, riga per `fetch-vdd.ps1` in "Strumenti". `CHANGELOG.md`:
      voce "Non rilasciato" per Fase A-D. `decisions.md`/`tech-debt.md`: già aggiornati durante
      le Fasi B/D (nessuna voce mancante). `docs/play-store.md`: confermato **nessuna modifica**
      necessaria (verificato: zero menzioni di "secondo schermo"/virtuale, coerente con "app
      Android invariata").

**Rilasciato come v1.1.0 (2026-08-26):** Fase A-E confluite nella release pubblica
[v1.1.0](https://github.com/Gioixxx/MonitorExtender/releases/tag/v1.1.0) — installer con
componente opzionale `vdd`, zip autonomo. Push su `origin/master` fatto. Il filone "Secondo
schermo" è chiuso salvo il click-through reale dell'installer (nota sopra, Fase D).

**Extra non pianificato — link download PC nell'app Android (2026-08-26):** nella schermata
iniziale, in fondo, un rimando discreto ("Non hai ancora installato il programma sul PC?
Scaricalo da GitHub") verso `releases/latest`, per chi installa l'app senza sapere dove
procurarsi il server. `MainActivity.kt` + `activity_main.xml` + `strings.xml` (link via
`HtmlCompat.fromHtml` + `LinkMovementMethod`). Testato su device reale: build, unit test,
tap sul link, verificato che apre l'URL corretto in Chrome. **Pushato** (commit `47500fb`,
verificato `origin/master` allineato a `HEAD`).

**Verificato:** commit `cc7bbec`. HP E202 collegato via HDMI non rilevato nemmeno da Windows
(problema cavo/porta, non software — non risolto, non più indagato dopo aver deciso di installare
subito il driver virtuale). **Virtual Display Driver (VirtualDrivers, MIT) installato a mano
dall'utente** — enumerato correttamente come `\\.\DISPLAY5` 800x600 a (1600,0), non primario.
Finestra di prova posizionata lì via `MoveWindow`, confermata visibile in una cattura indipendente
del desktop virtuale intero (oracolo esterno al codice del progetto, per non "fidarsi" della
cattura appena scritta). Selezione dal tray **confermata funzionante dall'utente**.

**✅ Risolto (2026-08-26) — non era un bug del codice.** Il sintomo riportato ("delle cose che non
vanno ancora", poi precisato: il monitor virtuale "non viene rilevato come secondo schermo" e si
comporta "da sempre come se fosse la copia dello schermo uno") era causato dal **deploy stantio**:
l'eseguibile installato in `%LOCALAPPDATA%\MonitorExtender\` (quello che l'avvio automatico
rilancia a ogni login) era fermo alla build del 10 agosto, **prima** di Fase A/B/C. Confermato
via `/info`: mancava il campo `"monitor"` e riportava `source":"1600x900"` sempre, a prescindere
dalla selezione nel tray — perché quella build non conteneva ancora la logica di selezione
monitor. Risolto ricompilando (`tools/publish-server.ps1`) e sostituendo l'exe installato; dopo
il riavvio `/info` mostra `"monitor":"primario"` e il trascinamento nativo Windows di una finestra
oltre il bordo destro del primario verso `DISPLAY5` **funziona correttamente**, confermato
dall'utente. Nessuna modifica di codice necessaria — solo redeploy. Dettagli in [[decisions]].
Gap di processo aperto in [[tech-debt]]: non esiste ancora uno script che aggiorni la copia
installata da una build locale, quindi il rischio si ripresenta a ogni test futuro dopo un
riavvio del PC. **Chiuso il 2026-09-07** da `tools/dev-deploy.ps1` — vedi la sezione qui sotto.

## Prestazioni e affidabilità — chiuso, 2026-09-07
Prima lettura sistematica dell'intera pipeline (cattura → encode → HTTP → parser → decode →
disegno) fatta a freddo, invece che reagendo a un sintomo. Ne sono usciti **10 punti**, tutti
implementati e verificati sul tablet reale. Tre commit: `9ed844f` (affidabilità), `ad35f26`
(DXGI), `5d3b21a` (client Android). 14 file, +835/−184.

**Affidabilità (7):**
- [x] **Lo stream non tace più a schermo fermo** — il più importante: con DXGI un desktop
      immobile non produce frame, quindi nessun byte raggiungeva il socket e il client cadeva sul
      proprio `readTimeout` da 10 s. Spiega riconnessioni che si sarebbero attribuite alla rete.
- [x] Il ciclo di cattura non muore più in silenzio (`try/catch` generale + watchdog)
- [x] Con DXGI non disponibile non si ricostruisce più un `ID3D11Device` ogni 3 s (gate di 60 s)
- [x] Il monitor scelto non si perde più se sparisce: ci si riaggancia quando ricompare
- [x] Monitor e modalità compatibilità sopravvivono al riavvio (`SettingsStore`)
- [x] `/input` ristretto al loopback vero (`IPAddress.IsLoopback`, non `IsLocal`)
- [x] Il registro non si allaga più: messaggi ripetuti contati, file tenuto aperto

**Prestazioni (3):**
- [x] Una sola `WriteAsync` per frame invece di tre chunk HTTP per client
- [x] DXGI: niente copia integrale quando cambia solo il puntatore — **1,8 vs 2,6 ms/frame**
- [x] Android: lettura e decodifica disaccoppiate, pool di 3 buffer, coda che scarta gli arretrati

**Verificato sul tablet** (HONOR Pad 10, via cavo e via WiFi): attesa massima fra frame
**2040 ms** a schermo fermo; **100 s senza una riconnessione**; **350 frame senza corruzione**
con 3 client insieme; `/input` 204 da loopback e 403 dalla LAN; nessuna scia del cursore su un
percorso a zig-zag; unit test Android verdi.

**Debito chiuso:** `tools/dev-deploy.ps1` aggiorna la copia in `%LOCALAPPDATA%` dalla build del
repo — era la voce aperta dal 2026-08-26, usata quattro volte nella sessione stessa.

**Rimasto fuori, per scelta o per impossibilità:**
- Il **picco di latenza lato client** non è stato misurato prima/dopo: serve l'overlay
  statistiche aperto sotto carico, e il gesto a tre dita non è simulabile via `adb`. Via WiFi
  basta un tocco: il numero da guardare è `picco ms`.
- Il **"prima" del keep-alive non è stato riprodotto** sul campo — vedi [[decisions]].
- Scalare sulla GPU e usare i dirty rect di DXGI restano opzioni aperte, entrambe valutate e
  rimandate dopo la misura.
- Cinque nuove voci in [[tech-debt]], di cui una Media (il server .NET non ha alcun test
  automatico) e quattro Bassa.

**Da ripulire prima di prove sulla pubblicazione:** sul tablet è installato l'APK **debug** come
`com.Monitor_Extender`, accanto alla vecchia `io.github.gioixxx.monitorextender`.

## Task in corso — T-0001, allineamento a ConsoleClaude (2026-10-30)
- **Fatto:** `CLAUDE.md` importa solo ConsoleClaude (blocco claude-libs tolto); `.gitignore` radice ripulito di 3 regole coperte da `.claude/.gitignore`; scartate 36 modifiche non committate di claude-libs 2.14.1.
- **Decisioni prese 2026-10-30:** hook post-commit di memory-sync disattivato (`.git/hooks/post-commit.disabled`); `memory-sync.json` tenuto e committato (modello da `models.json`).
- **Da fare:** ordinare i commit con `.claude/.gitignore` prima di `.gitignore`; aprire una sessione nuova per controllare gli import; verificare con Bash `git status` e i commit; portare `write-dotnet`/`dotnet-check` fuori dalla junction: fatto in T-0002.

## Task in corso — T-0002, residui di claude-libs (2026-10-30)
- **Fatto (commit: 84add58, d3cde85, e494254, b91624e, 89ddd15, 9349ccc, 567d29f; `session-log.md` da committare):** `post-commit` rinominato in `post-commit.disabled`; tolti dal repo `memory-sync-runner.sh`, `settings.json`, `session-log.md` (solo indice), `ralph/`, 7 comandi `lib-*`/`multi-agent`/`vault`, `.vibekit/circuit-breaker.conf`; junction `.claude/libs` rimossa (clone intatto, 672 file); `write-dotnet` e `dotnet-check` riscritti senza `.claude/libs`; `workspace.json` ridotto a `name` e `stack`; `.gitignore` ripulito; `settings.local.json` senza le 3 righe di claude-libs.
- **Chiuso il 2026-12-22:** 5 comandi reinstallati e committati con l'aggiornamento della libreria (C8, `6434245`); MonitorExtender tolto da `claude-libs-projects.txt` (copia: `.bak-20261222`); `/dotnet-check` su `Log.cs` eseguito.
- **Aperto:**
  - Fase 9, solo la parte sugli hook di ConsoleClaude: non verificata;
  - tester non eseguito (nessun test toccato);
  - 16 comandi di INDEX non nel manifest: task a parte.

## Sicurezza e affidabilità — su `master`, 2026-12-22
Da un'analisi del codice. Due commit: `9a73b09` (correzioni) ed `e902b1a` (PIN). CI verde.
- [x] `/input` rifiuta le richieste dei browser (solo `POST`, senza `Origin`, `Host` locale)
- [x] `/snapshot` non serve più un frame rimasto da prima di una pausa
- [x] `adb` in background con timeout vero; versione in `/info`, registro e tray
- [x] PIN di 6 cifre via rete, non dal cavo (server + app)
- [x] Provato dal cavo sul tablet: nessun PIN, mouse preciso, ripresa con immagine
- [ ] **PIN via Wi-Fi non provato dal vivo** (né i 401/429 del server, né la finestra del PIN
      nell'app, né il menu del tray): serve `tools/setup-network.ps1 -TrustNetwork`, perché su
      questo PC manca l'urlacl su 8080 e la rete è *Public*
- [x] Release [v1.2.0](https://github.com/Gioixxx/MonitorExtender/releases/tag/v1.2.0) del
      2026-12-22 (commit `230984f`): installer, zip e, per la prima volta, APK firmato
- [x] AAB ricompilato (`versionCode 2`, `versionName 1.2.0`), pronto per Play
- [ ] Installer e APK di release della 1.2.0 non provati su una macchina / un dispositivo

## Schermata iniziale, test e release 1.3.0 — 2026-12-22
- [x] Nuova schermata iniziale nell'app, firma dell'autore (portfolio, GitHub) anche nel menu del
      tray, immagini dell'installer (`tools/make-installer-art.py`)
- [x] Giro di test: trovato e corretto il video lasciato aperto uscendo (presente fino alla 1.2.0),
      più pannello indirizzo, indirizzi non validi e secondo avvio silenzioso
- [x] Release [v1.3.0](https://github.com/Gioixxx/MonitorExtender/releases/tag/v1.3.0) (commit
      `9d9cbbb`): installer, zip, APK; AAB ricompilato (`versionCode 3`)
- [ ] Non provati: PIN via rete vera, menu del tray, pagine dell'installer dopo il benvenuto,
      installazione reale, un telefono fisico
- [ ] **Prossimo sprint, prima del caricamento su Play:** rifare gli screenshot in `docs/store/`
      (quelli del 2026-08-25 mostrano la schermata vecchia)
- [ ] Da capire: durante le prove il server installato si è fermato una volta (nessun crash nel
      registro eventi; forse chiuso a mano). Con l'APK di release, al primo tentativo il video non
      risultava collegato; poi 6 volte su 6 sì

## Bloccato da fuori
- [nessun blocco esterno al momento]

## Sbloccato — da valutare per il prossimo sprint
- **Fase 5, parte 1 (Desktop Duplication) integrata e in produzione dal 2026-08-05** — non più
  "da valutare", è il capture path di default (con GDI come ripiego automatico, e ora anche un
  interruttore manuale "Modalità compatibilità" per i casi in cui DXGI non cattura contenuti
  WPF renderizzati in hardware). Resta aperta solo la parte 2: H.264/MediaCodec lato Android,
  ancora non iniziata. Dettagli in [[decisions]].

## Corretto di recente
- **2026-09-07 — lo stream taceva a schermo fermo e il tablet si riconnetteva da solo.** Con
  Desktop Duplication un desktop immobile non produce frame: nessun byte raggiungeva il socket e
  il client cadeva sul proprio `readTimeout` da 10 s, con un sintomo che sembrava di rete. Ora
  l'ultimo frame viene ripubblicato dopo 2 s (costo zero: l'array è già codificato). Insieme:
  il ciclo di cattura non può più morire in silenzio, `/input` accetta solo il loopback vero, e
  monitor e modalità compatibilità sopravvivono al riavvio. Vedi la sezione "Prestazioni e
  affidabilità" sopra e [[decisions]].
- **2026-08-26 — trascinamento finestre sul secondo schermo "non funzionava": era l'exe
  installato, fermo al 10 agosto.** Vedi sezione "Secondo schermo" sopra per i dettagli.
- **2026-08-10 — `android/gradlew` mancante dal repo, CI Android sempre rossa su ubuntu-latest.**
  Solo `gradlew.bat` (Windows) era mai stato committato; lo sviluppo è sempre stato solo su
  Windows, quindi il fallimento del job "App Android" in CI era passato inosservato. Rigenerato
  con `gradlew wrapper --gradle-version 9.6.1`, committato con bit eseguibile (100755). CI
  riverificata verde su entrambi i job.
- **2026-08-10 — `.jks`/`.keystore` non erano ignorati alla radice del repo.**
  `android/.gitignore` copre `*.jks` solo al suo interno; il template
  (`keystore.properties.example`) vuole il file un livello sopra, nella radice — dove non c'era
  nessuna regola. Corretto in `.gitignore` prima che il file venisse mai tracciato.
- **2026-08-05 — cursore invisibile nello stream (via cavo e via WiFi).** `CopyFromScreen` non
  include mai il cursore: era così fin dall'inizio, notato solo ora che si comanda il mouse dal
  tablet. `ScreenCapturer` ora lo ridisegna a mano (`GetCursorInfo`/`DrawIconEx`). Verificato con
  `--probe` e sul dispositivo. Dettagli in [[decisions]].

## Note operative
- **Dispositivo di test:** HONOR Pad 10 (HEY3-W09EEA), Android 16 / API 36, `192.168.1.60`.
  Via USB compare come `WPD` finché il debug non è attivo davvero: se `adb devices` è vuoto,
  controlla che compaia anche l'`ADB Interface` tra i dispositivi USB di Windows. Tieni attivo
  *Rimani attivo* nelle opzioni sviluppatore, altrimenti allo spegnimento dello schermo
  l'interfaccia ADB sparisce.
- **Pacchetto Android:** `com.Monitor_Extender` (cambiato da `io.github.gioixxx.monitorextender`,
  confermato definitivamente il 2026-08-27 nel check pre-pubblicazione — vedi [[decisions]]). Il
  namespace del codice resta `com.monitorextender.viewer` ed è voluto.
- **Firewall:** Windows ha creato da sé due regole `MonitorExtender.Server` (TCP e UDP, tutte le
  porte, profili Private **e Public**) al primo bind del socket UDP. Coprono la discovery, ma
  sono più larghe di quelle mirate di `tools/setup-network.ps1`: valgono anche su reti pubbliche.
  Da restringere se il PC gira su reti non fidate.

## Storico

### MVP — mirroring MJPEG (2026-07-27 → 2026-07-28) — chiuso
Dalla Fase 0 alla Fase 4 del piano originale, più tre cose nate strada facendo.

- Fase 0-1: progetto .NET 8, cattura + downscale + encode JPEG, 22.7 ms/frame misurati
- Fase 2: server MJPEG su `HttpListener`, 20.3 fps, 0 frame corrotti, 2 client simultanei.
  Milestone: schermo del PC visibile dal browser del telefono
- Fase 3: app Kotlin, parser MJPEG validato su byte reali anche a 7 byte per lettura
- Fase 4: verificata su dispositivo — discovery UDP, 19.3 fps, riconnessione automatica,
  rotazione senza perdita di prestazioni. Correzione decisiva: `setFixedSize` per evitare la
  scalatura software, 13.1 → 19.3 fps
- Extra: collegamento via cavo USB (30.8 fps a risoluzione nativa contro 19.3 via Wi-Fi),
  controllo del PC dal touchscreen, avvio automatico al login con icona e sorveglianza del cavo
- Chiusura: README, licenza MIT, materiale per il rilascio
