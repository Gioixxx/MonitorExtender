---
type: decisions
tags: [memory, architecture]
updated: 2026-12-22
---

# Decisioni Architetturali
Registro scelte tecniche con motivazioni.

## Template
### [Titolo breve]
- **Data:** [YYYY-MM-DD]
- **Decisione:** [scelta fatta]
- **Perché:** [motivazione e trade-off]
- **Alternative:** [scartate e perché]
- **Impatto:** [moduli coinvolti] — entità in [[domain]], se formalizzata vedi [[adr]]

---

### Mirroring via MJPEG, non estensione dello schermo
- **Data:** 2026-07-27
- **Decisione:** l'MVP fa *mirroring* dello schermo primario, non un secondo monitor virtuale.
  Trasporto MJPEG su HTTP (`multipart/x-mixed-replace`), PC e telefono sulla stessa LAN.
- **Perché:** MJPEG non richiede encoder, decoder né sincronizzazione: ogni frame è un JPEG
  indipendente, quindi qualsiasi browser lo mostra senza scrivere una riga di client. Questo
  permette di validare tutto il lato server *prima* di aprire Android Studio.
- **Alternative:** H.264 subito — scartato per l'MVP: più fluido e leggero in banda ma aggiunge
  Desktop Duplication API, SPS/PPS e MediaCodec tutti insieme; rimandato a Fase 5 come progetto
  a sé. Estensione con monitor virtuale — richiede un driver display, ordine di grandezza diverso.
- **Impatto:** `src/MonitorExtender.Server/*` — contratto `/stream` in [[domain]].

### Un solo ciclo di cattura per tutti i client
- **Data:** 2026-07-27
- **Decisione:** `FrameBroker` cattura su un thread dedicato e pubblica l'ultimo frame; i client
  HTTP si iscrivono e spediscono quello. Il ciclo si sospende quando non c'è nessun iscritto.
- **Perché:** con la cattura per-client, due telefoni raddoppierebbero il costo CPU per produrre
  la stessa identica immagine. Verificato: 2 client simultanei restano a 20.2/20.4 fps.
- **Alternative:** cattura dentro l'handler della richiesta — più semplice ma non scala e tiene
  la CPU occupata anche senza spettatori.
- **Impatto:** `FrameBroker.cs`, `MjpegServer.cs`.

### Ogni frame è un array nuovo, non un buffer riusato
- **Data:** 2026-07-27
- **Decisione:** `JpegEncoder.Encode` restituisce una copia dei byte invece di esporre il buffer
  interno del `MemoryStream`.
- **Perché:** il frame è condiviso tra più client che scrivono a velocità diverse. Riusare il
  buffer significherebbe sovrascrivere un JPEG mentre un client lento lo sta ancora spedendo.
  A 20 fps × ~57 KB sono ~1.1 MB/s di allocazioni: la gen0 li digerisce senza problemi.
- **Alternative:** buffer pooling con refcount — complessità non giustificata a questi volumi.
- **Impatto:** `JpegEncoder.cs`, `FrameBroker.cs`.

### Cadenza a scadenze assolute + timer di Windows a 1 ms
- **Data:** 2026-07-27
- **Decisione:** il ciclo dorme fino a una scadenza assoluta (`nextDue += intervallo`) e alza la
  risoluzione del timer con `timeBeginPeriod(1)`.
- **Perché:** con la sola `WaitOne(50)` si ottenevano **16.2 fps invece di 20**: il timer di
  Windows si sveglia ogni ~15 ms, quindi ogni attesa da 50 ms ne durava ~62. Con entrambe le
  correzioni: 20.3 fps misurati.
- **Alternative:** busy-wait su `Stopwatch` — preciso ma brucia un core intero.
- **Impatto:** `FrameBroker.cs`.

### Linguaggio dell'app Android: Kotlin
- **Data:** 2026-07-27
- **Decisione:** l'app viewer sarà in Kotlin.
- **Perché:** default di Android Studio, coroutine comode per leggere lo stream in background,
  documentazione recente tutta in Kotlin. Il codice di rete e il parser multipart sono quasi
  identici a Java, quindi il costo del passaggio è minimo.
- **Alternative:** Java — nessun vantaggio tecnico qui, solo familiarità.
- **Impatto:** progetto Android (Fase 3).

### Preparazione al rilascio (2026-07-28)
- **`applicationId` = `io.github.gioixxx.monitorextender`**, il namespace del codice resta
  `com.monitorextender.viewer`. Scelto un DNS inverso di uno spazio realmente controllato
  (github.com/Gioixxx). **Su Play il nome del pacchetto è definitivo** dopo la prima
  pubblicazione: cambiarlo dopo richiederebbe una scheda nuova, perdendo recensioni e
  installazioni. Per questo è stato fatto prima.
- **Licenza MIT.** ⚠️ Il nome nel file `LICENSE` è "Giuseppe Mantello", preso da
  `.claude/libs/CLAUDE.md` (file della vecchia libreria claude-libs); l'indirizzo git è `mantellogioele@gmail.com`. **Da verificare.**
- **Nome mantenuto "MonitorExtender"** pur facendo mirroring: la descrizione dello store lo
  chiarisce tre volte, perché è il primo motivo di recensioni negative.
- **Chiave di firma mai nel repository:** `keystore.properties` e `*.jks` sono in `.gitignore`,
  e `build.gradle.kts` produce un pacchetto **non firmato** se il file manca, invece di fallire.
  Così la compilazione di verifica (R8, dimensioni) resta possibile a chiunque.
- **Distribuzione del server in due tagli:** autonomo (~68 MB, nessun prerequisito) e leggero
  (~0,8 MB, richiede .NET 8). `dist/` è escluso da git: gli archivi si allegano alla release.
- **Dubbio onesto sul senso della pubblicazione:** la funzione migliore (cavo USB, controllo del
  mouse) richiede il debug USB, che quasi nessuno attiverà. Sullo store arriverebbe di fatto
  solo la modalità Wi-Fi. Annotato in `docs/play-store.md`.

### Il PC senza monitor è la causa comune di entrambi i problemi
- **Data:** 2026-07-28
- **Constatazione:** misurando le due fasi separatamente, i **71.7 ms della cattura sono tutti
  nella copia dallo schermo** (`CopyFromScreen`); il ridimensionamento costa 0.0 ms e l'encode
  JPEG 2.4 ms. Non c'è niente da ottimizzare nel nostro codice.
- **Radice unica:** il PC non ha un display collegato — nessun monitor PnP, nessun dispositivo
  enumerato da `EnumDisplayDevices`, risoluzione di ripiego 1600×900. Senza un percorso video
  hardware attivo, `BitBlt` dallo schermo non è accelerato (≈70 ms invece dei 5-15 attesi) **e**
  la Desktop Duplication viene negata. Due sintomi, una causa.
- **Prova da fare, costo minimo:** collegare un monitor vero, oppure il dock NVIDIA, oppure un
  **tappo HDMI fittizio** da pochi euro che fa credere a Windows che ci sia uno schermo. Poi
  rilanciare `--probe` e `--compare`: se la copia scende e la duplicazione smette di essere
  negata, l'ipotesi è confermata e il tetto passa da 13 fps a molto di più.
- **Nota:** finché resta così, chiedere 30 fps è inutile — il tetto è 13. La qualità però conviene
  alzarla lo stesso, perché non costa fps: l'encode resta 2.4 ms.

### Desktop Duplication non è utilizzabile su questa macchina (risultato negativo)
- **Data:** 2026-07-28
- **Esito della misura:** `--compare` non ha potuto confrontare nulla. `IDXGIOutput1::DuplicateOutput`
  restituisce **E_ACCESSDENIED**, riproducibile, dentro e fuori dall'ambiente ristretto.
- **Causa accertata:** il PC **non ha un monitor collegato**. `Get-PnpDevice -Class Monitor` non
  enumera nulla e `WmiMonitorBasicDisplayParams` risponde "non supportato", mentre la scheda
  riporta 1600×900 di ripiego. La Desktop Duplication pretende un'uscita video reale e attiva;
  GDI funziona lo stesso perché una superficie desktop esiste comunque.
- **Configurazione:** Khadas Mind. Intel Arc B390 (iGPU, guida il desktop) + NVIDIA RTX 5060 Ti
  in stato *Unknown*, cioè il dock grafico scollegato. Il processo `Mind` del software di
  sistema consuma stabilmente il 100% di un core: sospetto principale per il degrado di
  `CopyFromScreen` da 21 a 69 ms, ma **non dimostrato**.
- **Conseguenza:** la Fase 5 resta ferma e la cattura resta GDI. Il prototipo e la diagnostica
  restano in `--compare`: costano nulla e la misura diventa immediata il giorno in cui c'è un
  monitor collegato o il dock NVIDIA è attivo.
- **Da rifare quando c'è uno schermo:** `MonitorExtender.Server.exe --compare`.
- **Nota:** se il tablet è davvero l'unico schermo del PC, questo progetto non è un secondo
  monitor ma **il** monitor — il che cambia le priorità (risoluzione headless, avvio senza
  display, robustezza) più di quanto le cambierebbe H.264.

### Avvio automatico: compito pianificato, non servizio Windows
- **Data:** 2026-07-28
- **Decisione:** `tools/autostart.ps1` registra un compito nell'Utilità di pianificazione che
  parte **al login** dell'utente, con 20 s di ritardo, principal `Interactive`, senza privilegi
  di amministratore. Il server è compilato `WinExe` (nessuna finestra) e si riaggancia alla
  console del chiamante con `AttachConsole` quando serve (`--console`, `--probe`).
- **Perché non un servizio Windows:** i servizi girano nella **sessione 0**, isolata dal desktop
  dell'utente. Un servizio partirebbe regolarmente e catturerebbe frame neri. Non è una
  preferenza: è un vincolo dell'architettura di Windows.
- **Perché non la cartella Esecuzione automatica:** niente ritardo configurabile e nessuna
  gestione dello stato. Il compito si installa, si interroga (`-Status`) e si rimuove (`-Remove`)
  con lo stesso script.
- **Impatto:** `tools/autostart.ps1`, `Program.cs`, `MonitorExtender.Server.csproj`, `Log.cs`.

### Windows 11 nasconde le nuove icone di sistema
- **Data:** 2026-07-28
- **Constatazione:** l'icona compare nell'area **nascosta** dietro il chevron `^`, non nella
  barra. È il comportamento predefinito di Windows 11 per ogni nuova icona e non è forzabile via
  API: va trascinata fuori una volta, poi resta.
- **Verificato** aprendo il riquadro delle icone nascoste **usando il controllo del mouse del
  progetto stesso** (`/input`) e guardando il risultato con `/snapshot`.
- **Conseguenza:** al primo avvio l'utente non vede nulla e pensa che il server non sia partito.
  Va detto nella documentazione, non risolto nel codice.

### Il registro va su file, non solo a schermo
- **Data:** 2026-07-28
- **Decisione:** `Log.Write` scrive su `%LOCALAPPDATA%\MonitorExtender\server.log` (rotazione a
  1 MB, una generazione) **e** su console.
- **Perché:** avviato dal compito pianificato il programma non ha console: senza file, qualunque
  diagnosi diventerebbe impossibile. La proprietà si chiama `FilePath` e non `Path` perché
  `Log.Path` nasconderebbe `System.IO.Path` in tutta la classe — errore preso in compilazione.

### La sorveglianza del cavo elimina l'ultimo passaggio manuale
- **Data:** 2026-07-28
- **Decisione:** `UsbLinkWatcher` controlla periodicamente `adb devices` e `adb reverse --list`,
  e ristabilisce l'inoltro appena un dispositivo autorizzato compare. Ritmo adattivo: 15 s con il
  cavo collegato, 4 s in attesa, perché ogni controllo è un avvio di processo.
- **Perché:** `adb reverse` non sopravvive allo scollegamento del cavo né al riavvio del PC.
  Verificato: rimosso l'inoltro a mano e avviato il compito, il log segna
  `[usb] inoltro ristabilito` e **due secondi dopo il tablet si è riconnesso da solo**.
- **Se adb non è installato** la sorveglianza non parte e il resto funziona lo stesso.

### L'interfaccia è il selettore di ingresso di un monitor
- **Data:** 2026-07-28
- **Decisione:** la schermata di scelta è disegnata come il menu OSD di un monitor: fondo scuro
  (`bezel #0F1318`), righe-ingresso con barra di link **ambra** (`signal #F2A33C`) come unico
  colore saturo, etichette in `sans-serif-condensed` maiuscolo spaziato, stati e comandi in
  `monospace`. Nessuna dipendenza aggiunta: entrambi i font sono di sistema.
- **Perché:** il linguaggio visivo viene dal mestiere dell'app invece che da un catalogo di stili.
  Il fondo scuro ha anche una ragione funzionale: il viewer è nero, e prima si passava da una
  schermata bianca al video con uno stacco fastidioso al buio.
- **Elemento firma — la striscia di capacità:** sotto ogni ingresso, `VIDEO · TOCCO · QUALITÀ
  PIENA` contro `VIDEO · SOLA VISIONE`. Rende visibile che i due collegamenti **non sono
  equivalenti**, che è l'informazione mancata all'utente. Struttura che codifica il contenuto,
  non decorazione.
- **Larghezza limitata a 560 dp** da `MainActivity.limitContentWidth()`: in orizzontale il tablet
  è largo oltre 1100 dp e le righe si stiravano da un bordo all'altro.
- **Impatto:** `colors.xml`, `themes.xml`, `activity_main.xml`, `activity_viewer.xml`, drawable
  `input_available`/`input_unavailable`/`code_block`/`button_quiet`/`overlay_panel`.

### La cattura GDI è il vero collo di bottiglia, non la banda
- **Data:** 2026-07-28
- **Constatazione:** a fine sessione `--probe` misurava **150 ms/frame** contro i 21 di partenza,
  stesso codice e stessa risoluzione. Due cause distinte, entrambe verificate:
  1. **metà era un artefatto di misura**: il probe girava mentre il server catturava già per il
     tablet, e due catture concorrenti dello stesso schermo si ostacolano (150 → 69 ms fermando
     il server). *Da ricordare: non misurare la cattura mentre il server è in esecuzione.*
  2. i restanti 69 ms contro 21 sono degrado ambientale: `CopyFromScreen` rallenta al crescere
     del carico di composizione del desktop. L'encode JPEG resta a 1.9 ms, quindi è la cattura.
- **Conseguenza sulla Fase 5:** il motivo per passare a Desktop Duplication API non è più la
  banda (via cavo abbondante) ma **il costo di cattura**, che con GDI è instabile e può triplicare
  senza che il codice cambi. H.264 e Desktop Duplication vanno valutati separatamente: il secondo
  ha più valore del primo.

### Controllo del PC dal touchscreen, solo via cavo
- **Data:** 2026-07-28
- **Decisione:** il tablet comanda il mouse del PC (`SendInput`), ma l'endpoint `/input` accetta
  comandi **solo da loopback**, quindi solo attraverso il cavo. Sulla WiFi resta di sola visione.
- **Perché:** trasmettere lo schermo è passivo; accettare input è un telecomando. Senza
  autenticazione, chiunque sulla stessa rete potrebbe cliccare al posto tuo. Il vincolo su
  loopback elimina il problema invece di gestirlo con un token da custodire.
- **Mappatura scelta — monitor touch, non trackpad:** il tasto sinistro si preme **subito** al
  tocco, senza attendere per distinguere click da trascinamento, perché quell'attesa si
  sentirebbe su ogni tocco. Conseguenza obbligata: il click destro non può essere la pressione
  lunga (il sinistro è già premuto) ed è il tocco a due dita; all'arrivo del secondo dito il
  sinistro viene rilasciato. Due dita in scorrimento = rotella, tre dita = overlay.
- **Limiti di Windows, non aggirabili:** un processo non elevato non inietta input nelle finestre
  di app elevate (UIPI), e sul desktop sicuro (UAC, blocco schermo) l'iniezione non funziona
  affatto.
- **Trappola:** i numeri vanno formattati con `Locale.US`. In italiano `%.4f` produce `0,5123` e
  il parser lato server (InvariantCulture) non lo legge.
- **Impatto:** `InputInjector.cs`, `MjpegServer.HandleInputAsync`, `InputSender.kt`,
  `TouchController.kt`.

### Le due vie di collegamento vanno mostrate separate
- **Data:** 2026-07-28
- **Decisione:** la schermata iniziale espone **due schede distinte** — cavo USB e WiFi — ognuna
  con il proprio stato, invece di un solo pulsante "cerca" che provava il cavo e ripiegava sulla
  rete in silenzio.
- **Perché:** segnalato dall'uso reale. Con il ripiego automatico non c'era modo di sapere che il
  cavo esistesse, né perché non avesse funzionato: si finiva sempre sulla WiFi senza accorgersene.
  Ora la scheda del cavo, quando non è disponibile, dice esattamente quale comando lanciare sul PC.
- **Regola generale che ne esce:** un ripiego automatico silenzioso nasconde all'utente sia
  l'opzione migliore sia il motivo per cui non è attiva.
- **Impatto:** `activity_main.xml`, `MainActivity.kt`, `Discovery.findUsb`/`findOnLan`.

### Collegamento via cavo USB con `adb reverse`
- **Data:** 2026-07-27
- **Decisione:** oltre alla WiFi, il tablet può collegarsi via USB. `adb reverse tcp:8080 tcp:8080`
  (in `tools/usb-link.ps1`) inoltra la porta lungo il cavo; l'app vede il server su `127.0.0.1`.
  `Discovery.findFirst()` prova **prima** il cavo e ripiega sul broadcast UDP.
- **Perché:** misurato sullo stesso stream (900p, 30 fps, q85, 150 KB/frame), un client per volta:
  **WiFi 13.8 Mbit/s → consegna ~11 dei 30 fps prodotti; USB 36.8 Mbit/s → li consegna tutti.**
  Il cavo satura quello che il server produce. Nell'app, via USB: 30.8 fps a risoluzione nativa
  1600×900 con qualità 85, contro 19.3 fps a 720p/q60 via WiFi.
- **Costo:** zero lato server — non passa dalla rete, quindi **niente firewall e niente urlacl**,
  verificato eseguendo il server su una porta senza prenotazione. Perché valesse davvero è servita
  una correzione: il ripiego senza urlacl registrava solo `http://localhost:PORTA/`, e HTTP.sys
  smista confrontando l'hostname **testuale** dell'header `Host`, non l'indirizzo risolto — quindi
  la richiesta del tablet a `http://127.0.0.1:PORTA/` riceveva `400 Invalid Hostname`. Ora vengono
  registrati entrambi i prefissi.
- **Funziona completamente offline:** verificato spegnendo la WiFi del tablet — 30.6 fps invariati,
  mentre lo stesso server via IP di LAN diventava irraggiungibile.
- **Richiede però il debug USB attivo:** è una funzione da sviluppatore, non qualcosa che si
  possa chiedere a un utente qualsiasi.
- **Alternative:** USB tethering inverso — richiede configurazione di rete sul dispositivo,
  molto più invasivo per lo stesso risultato.
- **Impatto:** `tools/usb-link.ps1`, `Discovery.kt`, `MainActivity.kt`.

### Il disegno non scala: `setFixedSize` + copia 1:1
- **Data:** 2026-07-27
- **Decisione:** `MjpegSurfaceView` fissa il buffer della superficie alla dimensione esatta del
  frame (`holder.setFixedSize`) e disegna 1:1; l'ingrandimento allo schermo lo fa il compositore
  hardware. Il letterbox è gestito da `onMeasure`, una volta per frame-size, non a ogni frame.
- **Perché:** misurato sul tablet. `lockCanvas` restituisce un canvas **software**: scalare un
  1280×720 su 1600×2560 a ogni frame costava più della decodifica JPEG e teneva il client a
  **13.1 fps mentre il server ne serviva 19.4**. Con la copia 1:1: **19.3 fps**, intervallo medio
  76 → 51 ms, picco 133 → 97 ms.
- **Alternative:** `lockHardwareCanvas()` — avrebbe risolto anche quello, ma `setFixedSize`
  elimina il lavoro invece di accelerarlo, ed è l'approccio classico per i video su SurfaceView.
- **Impatto:** `MjpegSurfaceView.kt`, `activity_viewer.xml`.

### Il blocco dell'orientamento non funziona sui tablet Android 16
- **Data:** 2026-07-27
- **Constatazione (non una scelta):** `android:screenOrientation="sensorLandscape"` è **ignorato**
  su questo dispositivo. Verificato: `wm get-ignore-orientation-request` → `true for displayId=0`,
  e il display misura 711 dp di larghezza contro la soglia di 600 dp oltre la quale Android 16
  toglie alle app il controllo dell'orientamento.
- **Conseguenza:** l'attributo resta nel manifest perché sui telefoni vale ancora, ma il viewer
  non può contarci: il verticale va gestito comunque, e il letterbox di `onMeasure` lo fa.
- **Impatto:** `AndroidManifest.xml`, `MjpegSurfaceView.onMeasure`.

### I parametri live sono condivisi tra tutti i client
- **Data:** 2026-07-27
- **Decisione:** `/stream?fps=&q=&scale=` riconfigura **lo stream condiviso**: l'ultima richiesta
  vince e vale per chiunque sia collegato.
- **Perché:** la cattura è una sola per scelta (vedi sopra). Dare parametri indipendenti a ogni
  client richiederebbe un ciclo di cattura per profilo, moltiplicando il costo CPU per risolvere
  un problema che in un mirroring personale non si presenta: il client è normalmente uno.
- **Alternative:** ri-encodare per client dal bitmap condiviso — i `Bitmap` di GDI+ non sono
  thread-safe in lettura concorrente, servirebbe una copia per client.
- **Impatto:** `LiveSettings.cs`, `FrameBroker.cs`, `MjpegServer.ApplyQuerySettings`.

### La discovery usa l'indirizzo del mittente, non quello dichiarato
- **Data:** 2026-07-27
- **Decisione:** il server risponde alla sonda UDP con `{"service","name","port"}` **senza il
  proprio IP**; il client ricava l'indirizzo dal mittente del pacchetto.
- **Perché:** verificato sul campo: con WSL e Hyper-V installati il PC ha più interfacce e
  rispondendo in broadcast locale il mittente risultava `172.29.64.1` (adattatore virtuale),
  non `192.168.1.62`. Un server che dichiara il proprio IP sceglierebbe quasi sempre quello
  sbagliato; il mittente del pacchetto è per costruzione l'indirizzo raggiungibile dal client.
- **Impatto:** `DiscoveryResponder.cs`, `Discovery.kt`. Richiede una regola firewall **UDP**
  separata: quella TCP non la copre.

### Vincoli della toolchain Android (AGP 9 + SDK 36)
- **Data:** 2026-07-27
- **Decisione:** niente plugin `org.jetbrains.kotlin.android`, e `androidx.core` fermo a 1.17.0,
  `activity` a 1.12.4, `lifecycle` a 2.9.4.
- **Perché:** due vincoli scoperti compilando, non ipotizzati. 1) Da **AGP 9 il supporto Kotlin è
  integrato** nel plugin Android: applicare anche il plugin Kotlin non è ridondante, è un errore
  che blocca la configurazione. 2) Le versioni androidx più recenti (core 1.19, activity 1.13,
  lifecycle 2.11) **pretendono compileSdk 37**, mentre l'SDK installato si ferma ad android-36.1.
  Aggiornare l'SDK sarebbe l'alternativa, ma per un viewer che usa solo `SurfaceView`, `OkHttp` e
  le coroutine non c'è nulla in quelle versioni che serva.
- **Alternative:** installare le platform 37 dall'SDK Manager — rimandato a quando servirà davvero.
- **Impatto:** `android/gradle/libs.versions.toml`, `android/app/build.gradle.kts`.

### Desktop Duplication funziona: era davvero solo il monitor mancante
- **Data:** 2026-08-04
- **Esito:** con l'HP E202 collegato via HDMI, `IDXGIOutput1::DuplicateOutput` non restituisce
  più `E_ACCESSDENIED`. `--compare` (40 giri, 1600×900 → 1280×720, qualità 60): **GDI mediana
  28.7 ms, DXGI Duplication mediana 7.2 ms — 4.0× più veloce**, tetto teorico 140 fps contro 35.
  Conferma piena l'ipotesi del 2026-07-28 ([[decisions]] "Desktop Duplication non è
  utilizzabile su questa macchina"): non era il dock NVIDIA né il processo `Mind`, era
  semplicemente l'assenza di un'uscita video reale.
- **Contesto della misura:** rifatta subito dopo aver scoperto e risolto il bug di
  `ScreenCapturer` che cachava la risoluzione a 1024×768 (vedi [[tech-debt]],
  "ScreenCapturer non si accorge se il monitor cambia a runtime") — il monitor era collegato da
  prima ma il processo server andava riavviato per accorgersene. La cattura GDI dal vivo nel
  log del server (17-22 ms/frame a 1600×900, 1 client) è coerente con la mediana di 28.7 ms
  misurata qui a 1280×720 con un client in più attivo.
- **Nota metodologica:** misurato con il server MJPEG **fermo** (stessa cautela della sessione
  precedente: due catture concorrenti dello stesso schermo si ostacolano a vicenda).
- **Conseguenza:** la Fase 5 (Desktop Duplication + H.264) non è più bloccata da un vincolo
  hardware esterno. Resta un progetto a sé (SPS/PPS, MediaCodec lato Android), ma la parte
  server ha ora un guadagno di velocità dimostrato e misurato, non solo teorico.
- **Impatto:** `DesktopDuplicationCapturer.cs` (già esistente per `--compare`), `Program.cs`.

### Il cursore va disegnato a mano: GDI non lo cattura mai
- **Data:** 2026-08-05
- **Decisione:** `ScreenCapturer.Capture()` chiama `GetCursorInfo` + `GetIconInfo` +
  `DrawIconEx` su `_fullGraphics.GetHdc()` subito dopo `CopyFromScreen`, prima del ridimensiona-
  mento, così il cursore scala insieme al resto del frame invece di essere disegnato a parte.
- **Perché:** segnalato dall'utente — "non si vede il puntatore, sia via cavo che WiFi". Non è
  mai stato un bug introdotto di recente: `CopyFromScreen` **non ha mai incluso il cursore**, è
  il compositore di Windows a disegnarlo separatamente sopra il framebuffer. Passato
  inosservato finché non si è iniziato a comandare il mouse dal tablet ([[decisions]] "Controllo
  del PC dal touchscreen") — senza vederlo, sapere dove si sta per cliccare è impossibile.
- **Dettaglio tecnico:** la posizione di `GetCursorInfo` è l'angolo dell'icona, non il punto
  cliccabile — va corretta con l'hotspot restituito da `GetIconInfo` (`xHotspot`/`yHotspot`),
  altrimenti il cursore disegnato risulta spostato rispetto al vero punto di click.
  `GetIconInfo` alloca due bitmap GDI (`hbmMask`/`hbmColor`) che vanno liberate con
  `DeleteObject` a ogni frame, altrimenti perdita di handle GDI a 20-30 fps.
- **Verificato** con `--probe`: cursore spostato via `Cursor.Position` a una coordinata nota,
  ritrovato nel JPEG catturato esattamente lì (scalato). Confermato anche sul tablet.
- **Alternative:** disegnare il cursore lato Android leggendo `m x y` dal proprio stato locale —
  scartato: funzionerebbe solo per gli input generati dal tablet stesso, non per il cursore
  reale del PC quando qualcun altro lo muove (mouse fisico, altra sessione remota).
- **Impatto:** `ScreenCapturer.cs`. Non si applica a `DuplicationCapturer.cs` (DXGI Desktop
  Duplication esclude il cursore hardware allo stesso modo e richiederebbe la propria API,
  `IDXGIOutputDuplication::GetFramePointerShape` — da fare se/quando la Fase 5 sostituisce GDI).

### DPI awareness esplicita nel capturer
- **Data:** 2026-07-27
- **Decisione:** `ScreenCapturer` chiama `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)`
  con fallback su `SetProcessDPIAware`.
- **Perché:** senza, su display con scaling ≠ 100% Windows riporta una risoluzione virtuale più
  piccola del vero e si cattura un'immagine sfocata e tagliata.
- **Impatto:** `ScreenCapturer.cs`.

### Interruttore manuale GDI/DXGI invece di automatizzare la chiave di registro
- **Data:** 2026-08-10
- **Decisione:** `LiveSettings.PreferGdi` (bool, non persistito) forza `ScreenSourceFactory` a
  usare GDI anche quando Desktop Duplication sarebbe disponibile. Esposto come voce di menu
  checkable "Modalità compatibilità" nell'icona di stato (`TrayIcon`), non da riga di comando.
- **Perché:** segnalato dall'utente — un programma WPF renderizzato in hardware a volte non
  compare nello stream mirrorato da Desktop Duplication (finestra invisibile o nera), finora
  risolto a mano con `reg add HKCU\Software\Microsoft\Avalon.Graphics DisableHWAcceleration`.
  Quel workaround disattiva l'accelerazione hardware per *tutti* i programmi WPF del sistema ed
  è invisibile finché non lo si va a cercare. Un interruttore nel programma che già gestisce la
  cattura risolve lo stesso problema senza toccare impostazioni di sistema estranee al progetto.
- **Alternative:** rilevare automaticamente il caso e passare a GDI da soli — scartato: non c'è
  un segnale affidabile per "questo frame dovrebbe contenere una finestra WPF invisibile" senza
  ispezionare il contenuto catturato, molto più complesso del problema che risolve.
- **Impatto:** `LiveSettings.cs`, `ScreenSourceFactory.cs`, `FrameBroker.cs`, `TrayIcon.cs`,
  `Program.cs`. Non persiste tra riavvii, stesso comportamento di `Scale`/`Fps`/`Quality`.

### Installer Windows senza privilegi di amministratore
- **Data:** 2026-08-10
- **Decisione:** `installer/MonitorExtender.iss` (Inno Setup) installa in `{localappdata}`
  con `PrivilegesRequired=lowest`, non in Program Files. La configurazione di rete e l'avvio
  automatico sono caselle opzionali nel wizard, non passi obbligati; "considera questa rete
  come attendibile" (`-TrustNetwork`) è l'unica non spuntata di default.
- **Perché:** `tools/autostart.ps1` gira già senza privilegi per scelta architetturale (un
  servizio Windows non può catturare lo schermo, vedi sopra), e `tools/setup-network.ps1` si
  autoeleva da sé con un proprio prompt UAC solo quando serve. Se l'installer stesso chiedesse
  admin per installare in Program Files, l'utente vedrebbe due prompt UAC scollegati per la
  stessa installazione. Rendere `-TrustNetwork` opt-in rispecchia lo stesso script: cambia la
  categoria di rete di Windows, una scelta che l'utente deve fare consapevolmente.
- **Alternative:** installer elevato in Program Files — scartato per il doppio UAC. Rete e
  autostart obbligatori senza checkbox — scartato: un installer che configura il firewall senza
  chiedere è esattamente il tipo di comportamento silenzioso che il progetto ha evitato altrove
  (vedi "Le due vie di collegamento vanno mostrate separate").
- **Impatto:** `installer/MonitorExtender.iss`, `tools/build-installer.ps1`. Provato con
  install/uninstall reali: file, task pianificato, urlacl e regole firewall tutti verificati
  presenti dopo l'installazione e assenti dopo la disinstallazione.

### GitHub Pages come landing page, non un secondo repository
- **Data:** 2026-08-10
- **Decisione:** `docs/index.md` + `docs/_config.yml` (tema Jekyll incluso, `cayman`) servono
  sia da pagina di atterraggio con link di download sia da host per `docs/privacy.md`, sullo
  stesso repository.
- **Perché:** GitHub Pages serviva comunque per dare un URL pubblico alla privacy policy
  (richiesta dal form data-safety di Play Console). Usarla anche come landing page costa un
  file in più; un repository separato costerebbe una seconda fonte da tenere allineata a ogni
  release, esattamente il problema che si voleva evitare. Il link di download punta a
  `/releases/latest`, mai a un asset versionato, così non invecchia a ogni nuova release.
- **Alternative:** repository dedicato solo al link di download, proposto dall'utente — scartato
  per il costo di manutenzione doppia a fronte di nessun vantaggio reale (GitHub Release dà già
  hosting binario versionato e gratuito).
- **Impatto:** `docs/index.md`, `docs/_config.yml`.

### Icona dell'exe generata da codice, non importata da un file
- **Data:** 2026-08-10
- **Decisione:** `tools/build-icon.ps1` disegna lo stesso monitor stilizzato di
  `TrayIcon.BuildIcon` (cornice `#171D24`, schermo `#F2A33C`) a 16/32/48/256px e lo impacchetta
  in un `.ico` vero (voci PNG, non DIB — l'unico modo di includere la taglia 256 nel formato
  classico). `MonitorExtender.Server.csproj` la incorpora con `<ApplicationIcon>`.
- **Perché:** stessa logica già in uso per gli asset del Play Store (`tools/store-assets.ps1`):
  un'icona disegnata da codice resta coerente con i colori dell'app e riproducibile, invece di
  un binario da rigenerare a mano ogni volta che la palette cambia. `<ApplicationIcon>` la
  incorpora davvero nell'exe (Explorer, taskbar, scorciatoie), non solo nel wizard
  dell'installer — verificato con `Icon.ExtractAssociatedIcon` dopo la build.
- **Alternative:** icona statica esportata una volta da un editor grafico — scartato per lo
  stesso motivo degli altri asset generati da codice nel progetto.
- **Impatto:** `tools/build-icon.ps1`, `MonitorExtender.Server.csproj`,
  `installer/MonitorExtender.iss` (`SetupIconFile`). La release v1.0.0 già pubblicata è stata
  ricompilata e i suoi asset sostituiti per includerla.

### Rigenerare il wrapper Gradle mancante invece di aggirare il problema in CI
- **Data:** 2026-08-10
- **Decisione:** `android/gradlew` (script Unix, mai committato — solo `gradlew.bat` esisteva)
  rigenerato con `gradlew.bat wrapper --gradle-version 9.6.1`, stessa versione e checksum già
  in uso, committato con bit eseguibile (`100755`).
- **Perché:** il job "App Android" in CI (`ubuntu-latest`) falliva con "No such file or
  directory" perché lo sviluppo è sempre stato solo su Windows: nessuno aveva mai avuto bisogno
  dello script Unix in locale, e il fallimento in CI era passato inosservato. Rigenerarlo con lo
  stesso strumento che genera `gradlew.bat` garantisce che i due script restino sincronizzati.
- **Alternative:** far girare il job Android su `windows-latest` invece di `ubuntu-latest` —
  scartato: sposta il problema (non testa più l'ambiente Unix in cui gira davvero la maggior
  parte delle CI Android) invece di risolverlo.
- **Impatto:** `android/gradlew` (nuovo), `android/gradlew.bat`,
  `android/gradle/wrapper/gradle-wrapper.properties`. Verificato con lo stesso comando della
  pipeline (`./gradlew testDebugUnitTest assembleDebug`) in locale prima del push, poi CI
  riverificata verde su GitHub Actions.

### Secondo schermo: driver di terze parti bundlato, non scritto da zero
- **Data:** 2026-08-25
- **Decisione:** per far apparire il tablet come un vero monitor esteso (finestre trascinabili,
  non solo mirroring), si integra **Virtual Display Driver** di VirtualDrivers
  (github.com/VirtualDrivers/Virtual-Display-Driver — MIT, firmato SignPath, nessuna modalità
  test richiesta) come componente opzionale dell'installer, invece di scrivere un Indirect
  Display Driver (IddCx) proprio.
- **Perché:** Windows tratta come monitor "vero" (estendibile) solo un output dichiarato da un
  driver — non è aggirabile via software applicativo. Scriverne uno richiederebbe firma
  WHQL/attestation (certificato EV, account Microsoft Hardware Dev Center): sproporzionato per
  un progetto hobby. Il driver scelto è MIT, già firmato, portatile (nessun installer silenzioso
  documentato — si lancia `VDC.exe` e si clicca Installa a mano, non scriptabile in modo
  affidabile).
- **Alternative:** IddCx scritto da zero — scartato per il costo di firma. Spacedesk (soluzione
  commerciale con lo stesso approccio driver+viewer) — scartato perché non open source e non
  integrabile nel progetto.
- **Impatto:** `installer/MonitorExtender.iss` (Fase D, non ancora fatta). Confermato con
  installazione reale: enumerato come `\\.\DISPLAY5` 800x600, non primario.

### Secondo schermo: il monitor virtuale resta sempre presente, e la scelta vive solo nel tray
- **Data:** 2026-08-25
- **Decisione:** MonitorExtender non crea/distrugge il monitor virtuale a runtime — una volta
  installato il driver resta sempre disponibile in Windows, gestito da lì se l'utente vuole
  spegnerlo. La scelta fra "duplica" e "secondo schermo" vive solo nel sottomenu "Schermo"
  dell'icona di stato del PC (stesso pattern di "Modalità compatibilità"); **l'app Android non
  cambia**, continua a mostrare/comandare qualunque sorgente il server stia trasmettendo.
- **Perché:** scriptare l'aggiunta/rimozione dinamica del monitor si appoggerebbe a un
  meccanismo di terze parti non documentato — più fragile del beneficio che darebbe. Il modello
  attuale di `TouchController`/`InputSender` (frazione 0..1 di "qualunque cosa sto vedendo") è
  già indipendente dalla sorgente: cambiare sorgente lato server non richiede toccare Kotlin.
- **Alternative:** creazione/distruzione dinamica del monitor per evitare un monitor "fantasma"
  quando non in uso — scartata per fragilità. Controllo anche dal tablet — scartato: userebbe
  o modificherebbe il protocollo `/input` senza un bisogno reale, dato che il PC è comunque il
  posto giusto per decidere cosa catturare.
- **Impatto:** `TrayIcon.cs`, `LiveSettings.cs`. Nessuna modifica ad `android/`.

### Secondo schermo: input mappato sui confini reali del monitor, non su quelli scalati
- **Data:** 2026-08-25
- **Decisione:** `InputInjector.MoveTo` calcola la posizione assoluta usando
  `FrameBroker.SourceWidth/SourceHeight` (risoluzione reale del monitor catturato) e
  `TargetOffsetX/Y`, non `TargetWidth/TargetHeight` (le dimensioni scalate dello stream JPEG).
- **Perché:** la frazione 0..1 inviata dal tablet è geometricamente equivalente sia rispetto al
  frame scalato sia rispetto al monitor reale (stesso aspect ratio), ma l'offset del monitor
  (`TargetOffsetX/Y`) è sempre in pixel reali del desktop virtuale — mescolare un offset reale
  con una larghezza scalata produce una posizione assoluta sbagliata ovunque tranne che a x=0.
  Non è un errore ipotetico: è stato notato analizzando la formula prima di scriverla, non dopo
  un bug riprodotto.
- **Impatto:** `InputInjector.cs`, `MjpegServer.cs` (`HandleInputAsync`/`Apply`).

### Il trascinamento delle finestre sul monitor virtuale è nativo di Windows, non un problema di codice
- **Data:** 2026-08-26
- **Constatazione:** l'utente pensava di dover "costruire" un modo per portare le finestre sul
  monitor del tablet (idea iniziale: trascinamento a un bordo con azione automatica, sul modello
  di Windows). In realtà **non serve nessun codice**: dato che `\\.\DISPLAY5` è un output DXGI
  reale posizionato a (1600,0), contiguo a destra del primario (1600x900 a (0,0)), Windows lo
  tratta già come desktop esteso vero. Trascinare una finestra oltre il bordo destro del monitor
  primario (nella fascia y 0-600, l'unica in comune) la sposta lì con il comportamento nativo di
  qualsiasi secondo monitor — confermato funzionante dall'utente dopo il fix del deploy (sotto).
- **Perché non serve un hotkey/comando dedicato:** l'alternativa valutata (voce nel tray o
  scorciatoia per riposizionare `GetForegroundWindow` sui confini del monitor scelto via
  `SetWindowPos`) resta un'opzione futura se il trascinamento alla cieca risultasse scomodo in
  pratica, ma **non è la causa del problema riportato** — l'utente ha scelto di verificare prima
  il comportamento nativo, che si è rivelato sufficiente.
- **Impatto:** nessuno sul codice. Riferimento per non re-indagare la stessa ipotesi in futuro.

### Il "secondo schermo non funziona" era un exe installato fermo al 10 agosto, non un bug
- **Data:** 2026-08-26
- **Decisione/scoperta:** l'utente ha riportato che il monitor virtuale "non viene rilevato come
  secondo schermo" e si comporta "da sempre come se fosse la copia dello schermo uno". Causa
  trovata confrontando `/info` (mancava il campo `"monitor"`, presente nel codice sorgente
  corrente) con il processo realmente in esecuzione: **`%LOCALAPPDATA%\MonitorExtender\
  MonitorExtender.Server.exe`, l'eseguibile self-contained installato, aveva `LastWriteTime`
  10 agosto 2026** — precedente a tutta Fase A/B/C (commit `cc7bbec`, 25 agosto). L'avvio
  automatico al login (`tools/autostart.ps1`) rilancia sempre **quella copia**, non il codice nel
  repository: quel binario non conteneva la logica di selezione monitor, quindi catturava sempre
  e solo il primario a prescindere da cosa si selezionasse nel tray.
- **Perché è successo silenziosamente:** non esiste (ancora) uno script che aggiorni la copia
  installata da una build locale — solo `tools/publish-server.ps1`, pensato per preparare lo zip
  di release GitHub, non per il redeploy di sviluppo. La verifica della Fase C ("selezione dal
  tray confermata funzionante", sessione del 2026-08-25) è quasi certamente girata su un
  eseguibile lanciato a mano dalla cartella di build, non sulla copia installata — un riavvio o
  logout successivo ha fatto ripartire l'avvio automatico con la build vecchia, silenziosamente.
- **Fix applicato:** fermato il processo vecchio (`Stop-Process`), rigenerata la build autonoma
  (`powershell -File tools\publish-server.ps1`), sostituito l'exe in `%LOCALAPPDATA%\
  MonitorExtender\`, riavviato. Verificato: `/info` ora riporta `"monitor":"primario"` e il
  trascinamento nativo verso `DISPLAY5` funziona (vedi decisione sopra).
- **Debito aperto:** manca ancora uno script di redeploy locale (build → sostituzione dell'exe
  installato, a server fermo) — senza, questo stesso problema si ripresenterà a ogni test dopo un
  riavvio del PC. Vedi [[tech-debt]].
- **Impatto:** nessuna modifica di codice, solo deploy. `tools/publish-server.ps1` resta invariato
  (il suo scopo — preparare lo zip di release — resta corretto); manca il caso d'uso "aggiorna la
  copia installata per testare".

### Fase D — bundling di Virtual Driver Control, dettagli emersi solo scaricandolo davvero
- **Data:** 2026-08-26
- **Decisione:** integrato come da piano (componente opzionale `[Tasks] vdd`, deselezionato di
  default, nessun `[UninstallRun]`), ma **senza** `tools\install-vdd.ps1` previsto nel piano
  originale: non serve, per un motivo verificabile solo avendo in mano il binario reale.
- **Perché non serve uno script di lancio con autoelevazione:** `VDD Control.exe` (nome reale
  dentro lo zip — non `VDC.exe` come ipotizzato nel piano, c'è uno spazio) ha manifest
  `asInvoker`, non `requireAdministrator`: gestisce da sé l'UAC quando l'utente clicca "Installa"
  nella sua GUI. Autoelevare l'intero processo dall'installer (schema di `setup-network.ps1`)
  avrebbe lanciato la GUI del driver già elevata, senza bisogno reale. Il `[Run]` in
  `installer\MonitorExtender.iss` lancia l'exe direttamente con `WorkingDir` esplicito (serve
  perché l'app legge `Dependencies\` e `SignedDrivers\` come percorsi relativi alla propria
  cartella) — nessun wrapper PowerShell.
- **Verifica fatta prima di fidarsi del download:** hash SHA256 dell'asset
  `VDD.Control.25.7.23.zip` letto sia dal digest riportato dalla GitHub Releases API sia
  ricalcolato in locale dopo il download — combaciano
  (`A701F2272E9FCF382849B24F913C6DD07597B3B1116525F2E90182F019609154`, 71.225.903 byte). Firma
  Authenticode di `VDD Control.exe` e `Dependencies\devcon.exe` verificata valida (SignPath
  Foundation), confermando quanto già scritto nel piano senza averlo mai controllato.
- **Alternative:** scriptare l'installazione chiamando `devcon.exe` direttamente sui `.inf` in
  `SignedDrivers\` (bundlati nello zip), bypassando la GUI — scartato: è esattamente la scelta di
  design già presa con l'utente ("non scriptare l'installazione, si lancia VDC e si lascia che
  l'utente clicchi Installa"), e replicare a mano la logica interna non documentata di VDC
  aumenterebbe la fragilità per un guadagno minimo.
- **Non verificato in questa sessione:** il click-through reale (UAC del driver, disinstallazione
  di MonitorExtender che lascia il monitor virtuale funzionante) — richiede interazione GUI
  manuale su un driver già installato e funzionante su questa macchina; rimandato all'utente per
  non rischiare di rompere il DISPLAY5 attualmente in uso.
- **Impatto:** `tools/fetch-vdd.ps1` (nuovo), `tools/build-installer.ps1`,
  `installer/MonitorExtender.iss`, `TrayIcon.cs` (voce facoltativa "Apri Virtual Driver Control",
  visibile solo se il file esiste). Commit `79d8579`.

### `applicationId` cambiato da `io.github.gioixxx.monitorextender` a `com.Monitor_Extender`
- **Data:** 2026-08-26, corretta e applicata davvero il 2026-08-27
- **Decisione:** l'`applicationId` Android è `com.Monitor_Extender` (maiuscole + underscore). Il
  namespace del codice resta separato e invariato (`com.monitorextender.viewer`).
- **Perché:** richiesta esplicita dell'utente, confermata due volte. Il 2026-08-26 era stata
  registrata qui una forma tutto minuscolo (`com.monitorextender`) come scelta finale — **ma quella
  voce non era mai stata applicata al codice** (`build.gradle.kts` è rimasto con il valore originale
  per un giorno intero) né propagata coerentemente a `docs/play-store.md`, che nel frattempo
  riportava proprio `com.Monitor_Extender`. Durante il check pre-pubblicazione del 2026-08-27,
  chiesto di nuovo esplicitamente all'utente quale valore pubblicare: ha confermato
  `com.Monitor_Extender` (tecnicamente valido per Gradle/Play, solo non convenzionale per il case),
  non la forma minuscola. Questa voce sostituisce quella del giorno precedente.
- **Nota — resta valido solo finché non si pubblica su Play:** la motivazione originale del
  2026-07-28 (il nome è definitivo dopo la prima pubblicazione) si applica a questo nome. La
  submission in Play Console non è ancora avvenuta (vedi [[sprint]]), quindi il valore resta
  cambiabile fino al primo upload dell'AAB — ma è l'ultima occasione prima che diventi permanente.
- **Alternative:** `com.monitorextender` (tutto minuscolo, preferenza espressa il 2026-08-26 ma
  mai applicata e poi non confermata il 27) — vedi sopra.
- **Impatto:** `android/app/build.gradle.kts` (applicato il 2026-08-27), `docs/play-store.md`.

### Lo stream deve parlare anche quando non ha niente da dire
- **Data:** 2026-09-07
- **Decisione:** `FrameBroker` ripubblica l'ultimo frame quando sono passati 2 secondi
  dall'ultima pubblicazione e c'è almeno un client collegato (`KeepAliveMs`). Riusa l'array JPEG
  già codificato, quindi non costa né cattura né encode: solo i byte che tornano sul filo.
- **Perché:** con Desktop Duplication un desktop immobile **non produce frame** — `Capture`
  restituisce `null` ed è il comportamento corretto, non un errore. Ma allora nessun byte
  raggiunge il socket, e il client Android ha `readTimeout(10, SECONDS)`: dopo dieci secondi di
  schermo fermo (un documento a tutto schermo, un video in pausa, una finestra ferma sul monitor
  virtuale) scatta `SocketTimeoutException`, l'app entra nel ramo di errore e si riconnette con
  backoff. Il sintomo — riconnessioni periodiche quando *non* si tocca nulla — sembra un problema
  di rete ed è invece l'assenza di traffico. **Riguarda solo DXGI:** con GDI ogni giro produce
  comunque un frame, ed è per questo che il difetto non era mai emerso in modalità compatibilità.
- **Perché 2 secondi:** deve stare comodamente sotto i 10 s del client lasciando margine a una
  rete lenta, e sopra l'intervallo di cattura (33-50 ms) per non interferire con la cadenza
  normale. Il costo è ~57 KB ogni 2 s a schermo fermo, cioè nulla.
- **Alternative:** alzare il `readTimeout` lato Android — scartato: sposta la soglia senza
  togliere il silenzio, e un client che non riceve nulla per un minuto non ha modo di distinguere
  un server vivo da uno morto. Inviare una parte multipart vuota come keep-alive — scartato:
  cambierebbe il contratto `/stream` e il parser Android, per risparmiare 57 KB ogni 2 s.
- **Misurato:** su un monitor fermo, attesa massima fra due frame **2040 ms** con 15 frame in
  25 secondi (`tools/test-stream.ps1`, a cui è stata aggiunta la misura del picco proprio per
  questo). Sul tablet, 100 secondi di sessione senza una riconnessione.
- **Nota onesta sulla verifica:** il "prima" non è stato riprodotto sul campo. Il monitor
  virtuale usato come banco di prova riceve comunque un frame ogni ~2 s anche senza la
  correzione, quindi lì il difetto non si manifesta; è stato accertato leggendo il codice, e la
  garanzia è stata verificata solo nel verso positivo.
- **Impatto:** `FrameBroker.cs` (`PublishKeepAlive`, `_lastPublishTicks`), `tools/test-stream.ps1`.

### Il ciclo di cattura ha una rete di sicurezza, ma non può essere risvegliato da fermo
- **Data:** 2026-09-07
- **Decisione:** il corpo del `while` di `CaptureLoop` è dentro un `try/catch` generale che
  registra l'errore e continua; un thread watchdog separato ricrea il thread di cattura se lo
  trova morto, e segnala nel registro se non pubblica da 15 s pur essendo vivo.
- **Perché:** il `try/catch` copriva solo `Capture` ed `Encode`. Restavano scoperte
  `ScreenSourceFactory.Create` (che lancia se il monitor scelto sparisce nell'istante in cui lo
  si seleziona dal menu — caso concreto con il driver virtuale), `MonitorEnumerator.Enumerate`,
  `UpdateDimensions` e `Publish`. Un'eccezione lì usciva dal ciclo e **terminava il thread**:
  `Program.cs` non installa alcun handler globale e non guarda mai `IsAlive`, quindi il server
  restava a rispondere su ogni endpoint con lo stream fermo per sempre e nessun errore visibile.
- **Limite accettato:** se il thread si blocca *dentro* una chiamata nativa che non torna, il
  watchdog può solo scriverlo nel registro — `Thread.Abort` non esiste in .NET Core e
  interrompere codice nativo non è sicuro. Metà del problema è risolta, ed è quella osservabile.
  Vedi [[tech-debt]].
- **Dettaglio non ovvio:** l'identificativo dei frame (`_frameId`) è diventato un campo della
  classe invece di una variabile locale del ciclo. Un thread ricreato ripartirebbe da 1, e
  `WriteStreamAsync` scarta i frame con l'Id già visto: i client avrebbero buttato via tutto
  fino a superare il vecchio conteggio.
- **Impatto:** `FrameBroker.cs`.

### Muovere il mouse non deve costare la copia dell'intero schermo
- **Data:** 2026-09-07
- **Decisione:** `DuplicationCapturer` legge `OutduplFrameInfo.LastPresentTime` (prima scartato
  con `out _`). Quando vale zero il desktop non è cambiato e la duplicazione ha consegnato il
  frame solo per il puntatore: si salta `CopyResource` e la copia integrale, e si rimettono a
  posto **solo le righe del rettangolo occupato dal cursore precedente**, prese dalla texture di
  staging che contiene ancora il frame pulito.
- **La trappola, che rende la cosa meno banale di come sembra:** saltare la copia non basta.
  Il cursore era stato disegnato *sopra* i pixel del desktop dentro `_full`, e finora era la
  ricopia integrale a cancellarlo; senza ripristino resterebbe una scia di frecce lungo tutto il
  percorso del mouse. Per questo `CursorOverlay.Draw` restituisce ora il rettangolo coperto e
  l'handle del cursore (`Drawn`), misurando l'icona con `GetObject` sulla sua bitmap invece di
  assumere `SM_CXCURSOR`: la misura di sistema sbaglia sui cursori ingranditi o personalizzati,
  e un rettangolo troppo piccolo lascerebbe proprio quella coda.
- **In più:** desktop fermo *e* puntatore fermo valgono ora come un timeout (`null`), quindi non
  si ricodifica un JPEG identico al precedente.
- **Guadagno reale, misurato A/B:** **1,8 ms/frame con, 2,6 ms/frame senza**, stessa prova
  (tablet via cavo, 1600x900 q85, 30 fps richiesti, solo il mouse in movimento su desktop fermo).
  Circa **−30%** sul costo di cattura; gli fps erano già al tetto di 30 in entrambi i casi. Meno
  dell'atteso: su questa iGPU `CopyResource` + `Map` di 5,7 MB costano 1-2 ms, non i 5-10
  ipotizzati. Verificato sul tablet che un percorso a zig-zag non lasci scie.
- **Alternative:** scalare sulla GPU per non trasferire mai il frame intero — non affrontato:
  richiede una pipeline D3D11 con shader, per un guadagno che dopo questa misura si stima piccolo.
  Usare i dirty rect di `GetFrameDirtyRects` per copiare solo le regioni cambiate — resta aperta,
  ma l'encode JPEG resterebbe comunque full-frame.
- **Impatto:** `DuplicationCapturer.cs` (`CopyToBitmap` → `CopyRegion(Rectangle)`),
  `CursorOverlay.cs`. `ScreenCapturer` (GDI) non è toccato: lì la ricopia integrale avviene
  comunque a ogni frame.

### Lato Android servono tre buffer, non due
- **Data:** 2026-09-07
- **Decisione:** lettura dello stream su una coroutine sua, decodifica e disegno su un'altra,
  collegate da un `Channel(capacity = 1, onBufferOverflow = DROP_OLDEST)`. I buffer dei frame
  girano in un pool di **tre**, e `MjpegStream.nextFrame` accetta ora il buffer da usare.
- **Perché separare:** leggere, decodificare e disegnare erano un ciclo solo sullo stesso thread.
  Per i 10-20 ms spesi a decodificare e disegnare il socket non veniva svuotato, i byte si
  accumulavano nel buffer del kernel e — siccome MJPEG su TCP non scarta niente — quei frame
  arretrati venivano comunque mostrati uno per uno: **la latenza cresceva e non rientrava** più
  nemmeno quando la rete tornava veloce. Il drop lato server esiste già (`NextFrameAsync`
  consegna il prossimo frame, non una coda) ma entra in gioco solo quando il buffer di invio è
  pieno, cioè a valle di parecchi frame già accodati.
- **Perché proprio tre:** uno in decodifica, uno in coda, uno in scrittura. Con due, il lettore
  torna a scrivere sul buffer che il decodificatore sta ancora leggendo e l'immagine esce
  strappata — errore commesso e corretto durante l'implementazione, prima di arrivare al codice
  definitivo. Anche il frame scartato dalla coda restituisce il proprio buffer
  (`onUndeliveredElement`), altrimenti il giro si svuoterebbe a ogni sorpasso e si tornerebbe ad
  allocare per frame.
- **Vincolo rispettato:** `nextFrame()` senza argomenti continua a riusare un buffer interno
  solo, come prima. Non è cortesia: c'è un test (`riusa lo stesso buffer tra un frame e
  l'altro`) che lo asserisce con `assertSame`, ed è stato quel test a impedire che il primo
  tentativo — due buffer alternati dentro il parser — passasse inosservato.
- **Non misurato:** il picco di latenza lato client prima/dopo. Servirebbe l'overlay statistiche
  aperto sotto carico, e il gesto a tre dita non è simulabile via `adb`. Verificate integrità
  (nessun frame strappato) e funzionamento via cavo e via WiFi su dispositivo reale.
- **Impatto:** `MjpegStream.kt`, `ViewerActivity.kt`.

### Persistono solo le impostazioni che descrivono la macchina
- **Data:** 2026-09-07
- **Decisione:** `SettingsStore` salva in `%LOCALAPPDATA%\MonitorExtender\settings.json`
  **soltanto** il monitor scelto e la modalità compatibilità. Scale, fps e qualità restano
  volatili come sempre.
- **Perché la distinzione:** scale, fps e qualità si cambiano dalla query string di `/stream` e
  descrivono la sessione di chi guarda — ricordarle significherebbe imporre al prossimo client i
  numeri scelti dal precedente. Monitor e modalità compatibilità si scelgono dal menu dell'icona
  di stato e descrivono la macchina: quale schermo trasmettere, quale sorgente funziona su questo
  hardware. Senza persistenza il server ripartiva sul primario a ogni login, e chi usa il tablet
  come secondo schermo doveva riselezionarlo ogni volta.
- **Dove sta la scrittura:** in `TrayIcon`, non in `LiveSettings`. Lì si scrive sotto lock, dal
  thread che serve le richieste HTTP: non è il posto per toccare il disco.
- **Preferenza e monitor attivo sono due cose diverse:** `PreferredMonitorKey` è la scelta
  dell'utente, `TargetMonitorKey` è quello che si sta catturando adesso. Se il monitor scelto
  sparisce si ripiega sul primario (`FallBackToPrimary`) **senza** perdere la preferenza, e
  `ReconcileMonitor` ci si riaggancia da solo appena ricompare — il caso tipico del driver
  virtuale che si reinstalla. All'avvio vale la stessa regola: la chiave salvata viene ricordata
  comunque, ma diventa attiva solo se quel monitor è collegato adesso.
- **Impatto:** `SettingsStore.cs` (nuovo), `LiveSettings.cs`, `TrayIcon.cs`, `Program.cs`.

### `/input` vuole il loopback vero, non `IsLocal`
- **Data:** 2026-09-07
- **Decisione:** il filtro di `HandleInputAsync` usa
  `IPAddress.IsLoopback(context.Request.RemoteEndPoint?.Address)` invece di
  `context.Request.IsLocal`.
- **Perché:** `IsLocal` è vero anche quando l'indirizzo remoto **coincide con quello locale**
  della connessione, non solo per il loopback. Su questa macchina, dove WSL e Hyper-V sono
  installati e hanno già causato il problema della discovery che rispondeva con l'IP di un
  adattatore virtuale (vedi la decisione del 2026-07-27), quella condizione può essere
  soddisfatta da traffico che non arriva dal cavo. Il commento sopra il metodo diceva già "solo
  loopback": la correzione allinea il codice a quello che dichiarava di fare.
- **Verificato:** 204 da `127.0.0.1`, 403 dall'IP di LAN, controllo del mouse dal tablet via
  `adb reverse` ancora funzionante (cursore spostato e riletto da `Cursor.Position`).
- **Impatto:** `MjpegServer.cs`.

### Libreria: da claude-libs a ConsoleClaude
- **Data:** 2026-10-30
- **Decisione:** `CLAUDE.md` importa solo i moduli di ConsoleClaude (`.claude/consoleclaude/`). I moduli della vecchia libreria claude-libs (`stacks/dotnet.md`, `arch/api-design.md`, snippet .NET) non sono più caricati nel contesto. Le 36 modifiche non committate di claude-libs 2.14.1 sono state scartate con `git restore`; backup fuori dal repo in `C:\tmp\` (`t0001-discarded.patch`, elenco, stat).
- **Perché:** il progetto è una console .NET 8 di qualche centinaio di righe, senza database né CQRS. Le regole .NET (Clean Architecture a 4 layer, CQRS con mediatore, multi-tenant, EF Core) non si applicavano e occupavano il contesto a ogni turno. Decisione dell'utente. ConsoleClaude non ha uno stack .NET nel manifest.
- **Alternative:** tenere claude-libs 2.14.1 con le sue modifiche: scartata, porta comandi, hook e contesto che non servono più.
- **Cosa si perde:** nessuna regola .NET nel contesto. Le convenzioni REST di `api-design` non si applicano più (vedi [[conventions]]).
- **Cosa resta su disco (aggiornato 2026-10-30, T-0002):** tolti junction `.claude/libs/`, `ralph/`, i comandi `lib-init`, `lib-new`, `lib-score`, `memory-write`, `multi-agent`, `stack-audit`, `vault`, `dot`, `dream`, gli hook di `.claude/settings.json` e il runner `memory-sync-runner.sh`. Restano: `workspace.json` ridotto a `name`+`stack` (letto da `precise-code`), `memory-sync.json`, e i 5 comandi ConsoleClaude da reinstallare. Debito in [[tech-debt]].
- **Stato:** il manifest ConsoleClaude installa stack non pertinenti (nestjs, nextjs, angular, fastapi, react-native, go): da correggere dalla console. Task T-0001 in [[sprint]].
- **Impatto:** `CLAUDE.md`, `.gitignore`, `.claude/memory/MEMORY.md`, `conventions.md`.

### write-dotnet e dotnet-check: regole di progetto, non quelle generiche
- **Data:** 2026-10-30 (T-0002)
- **Decisione:** `.claude/skills/write-dotnet/SKILL.md` (circa 28 righe, nessun `@`) e `.claude/commands/dotnet-check.md` sono riscritti e ridotti al progetto. Fonte delle regole: `conventions.md` e i segnalibri di `MEMORY.md`, verificati sul codice (`net8.0-windows`, WinForms, unico pacchetto `Vortice.Direct3D11`, nessun layer, MediatR o EF). Catch: quelli vuoti solo su un tipo di eccezione specifico e atteso, con un commento; mai un `catch (Exception)` muto nel ciclo di cattura.
- **Perché:** le regole di claude-libs (Clean Architecture a 4 layer, CQRS, EF Core, .NET 10) non si applicano a una console .NET 8 senza database. ConsoleClaude non ha uno stack .NET nel manifest. Scelta dell'utente: non togliere la guida .NET, non copiare i moduli originali.
- **Conseguenza:** se la console aggiungerà uno stack .NET, troverà il file modificato e lo segnalerà senza sovrascriverlo, come dice `INDEX.md`.
- **Impatto:** `.claude/skills/write-dotnet/SKILL.md`, `.claude/commands/dotnet-check.md`.

### workspace.json ridotto a name e stack
- **Data:** 2026-10-30 (T-0002)
- **Decisione:** `workspace.json` contiene solo `"name": "MonitorExtender"` e `"stack": "dotnet"`. Tolti `features`, `modules`, `claudeLibsVersion`, `kit`, `buildCommand`, `testCommand`, `githubRepo`, `createdAt`. Su `buildCommand` e `testCommand` la scelta è dello Sviluppatore, non dell'utente: da confermare.
- **Perché:** `precise-code/SKILL.md:12` legge solo `stack` (e `skills`, assente). Con i campi di claude-libs, `reconcile.ps1` ricreerebbe junction, hook e regione di CLAUDE.md. Il rischio resta finché il registro (riga 5) non viene tolto.
- **Non verificato:** come si comporta `reconcile` con un file minimo.
- **Impatto:** `workspace.json`.

### Sincronizzazione della memoria di ConsoleClaude accesa
- **Data:** 2026-10-30 (T-0002)
- **Decisione:** `.claude/memory-sync.json` (`enabled: true`) resta attivo. Il post-commit di claude-libs è disattivato (`.git/hooks/post-commit.disabled`), quindi la console aggiorna `sprint.md` e `tech-debt.md` dopo i commit fatti dalla sua vista Git. L'Archivista scrive per ultimo.
- **Perché:** scelta dell'utente, coerente con T-0001. Il rischio di sovrascrittura si gestisce con l'ordine.
- **Impatto:** `.git/hooks/`, `.claude/memory-sync.json`.

### PIN per chi guarda via rete, niente PIN dal cavo
- **Data:** 2026-12-22
- **Decisione:** `/`, `/stream` e `/snapshot` chiedono un PIN di 6 cifre come password
  dell'autenticazione Basic (nome utente qualsiasi). Esente solo chi arriva da loopback **e** con
  `Host` locale. `/info` resta aperto. 5 errori → indirizzo bloccato 15 minuti. Il PIN sta in
  `settings.json`, si legge dal menu del tray (con `--console` a schermo, mai nel registro).
- **Perché:** chiunque sulla stessa rete poteva guardare lo schermo. Il cavo non ne ha bisogno
  (richiesta dell'utente). Il controllo dell'`Host` chiude il DNS rebinding dal browser del PC.
- **Alternative:** interruttore "solo cavo" nel tray (scartato dall'utente in favore del PIN);
  PIN nella query string (finirebbe nell'indirizzo).
- **Limiti:** HTTP in chiaro, il PIN non protegge da chi intercetta il traffico. Le app
  precedenti non si collegano più via Wi-Fi.
- **Impatto:** `PinGate.cs`, `MjpegServer.cs`, `SettingsStore.cs`, `TrayIcon.cs`, `PinPrompt.kt`,
  `ViewerActivity.kt`, `WebViewerActivity.kt`.

### `/input`: il loopback non basta
- **Data:** 2026-12-22
- **Decisione:** oltre al loopback, solo `POST`, senza `Origin` e con `Host` locale.
- **Perché:** anche una pagina web aperta nel browser del PC arriva da loopback e poteva
  comandare il mouse (dedotto dal codice). L'app non manda `Origin`, quindi non cambia.
- **Impatto:** `MjpegServer.cs`.

### Il frame di prima di una pausa va confermato, non servito
- **Data:** 2026-12-22
- **Decisione:** quando il primo client torna, `FrameBroker` mette da parte l'ultimo frame e lo
  ripubblica solo se la cattura risponde "nessun cambiamento".
- **Perché:** `/snapshot` restituiva un'immagine vecchia anche di ore. Azzerarlo e basta non va:
  con DXGI a schermo fermo non arriva nessun frame nuovo.
- **Non verificato:** il caso dello schermo davvero immobile.
- **Impatto:** `FrameBroker.cs`.

### Annullare la coroutine non chiude lo stream: si annulla la chiamata
- **Data:** 2026-12-22
- **Decisione:** `ViewerActivity` tiene la `Call` OkHttp dello stream e la annulla in `onStop`.
- **Perché:** la lettura è bloccante; con la sola `Job.cancel()` la connessione restava aperta e il
  PC continuava a catturare (riprodotto 3 volte su 3, fino alla 1.2.0).
- **Come verificarlo:** nel registro del server deve comparire `client disconnesso` uscendo dal
  video, **senza** chiudere l'app a forza.

### Schermata iniziale: blu da selezione ingresso, firma in fondo
- **Data:** 2026-12-22
- **Decisione:** fondo `#1F3A93`, ambra `#FFC857` solo per ciò che è collegato o toccabile,
  Bricolage Grotesque (OFL), layout a due colonne da 900 dp. Firma «Gioele Mantello» con portfolio
  e GitHub, scelta dall'utente. Lo stesso disegno per l'installer.
