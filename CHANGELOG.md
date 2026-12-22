# Changelog

Il formato segue [Keep a Changelog](https://keepachangelog.com/it/1.1.0/) e le versioni
seguono il [versionamento semantico](https://semver.org/lang/it/).

## [1.3.0] — 2026-12-22

### Correzioni

- **App:** uscendo dal video, o mettendo l'app in secondo piano, la connessione restava aperta e il
  PC continuava a catturare e trasmettere lo schermo. Presente fino alla 1.2.0 compresa.
- **App:** un indirizzo con spazi viene rifiutato; `HTTP://` in maiuscolo è accettato.
- **Server:** avviando il programma quando è già attivo, ora lo dice invece di chiudersi in silenzio.

### Server Windows

- Nel menu dell'icona, la firma dell'autore con i collegamenti a portfolio e GitHub.
- Installer con le stesse immagini dell'app e la pagina di benvenuto; alla fine si può aprire il
  portfolio (casella non selezionata).

### App Android

- Nuova schermata iniziale: disegno del secondo schermo, collegamento pronto in evidenza, indirizzo
  a mano che si apre su richiesta, disposizione a due colonne sugli schermi larghi.
- In fondo, la firma dell’autore con i collegamenti a portfolio e GitHub.
- Carattere Bricolage Grotesque (licenza OFL, inclusa nell’app).

## [1.2.0] — 2026-12-22

### Server Windows

- **Sicurezza, cambia il comportamento:** via rete lo schermo si vede solo con un PIN di 6 cifre
  (menu dell'icona → **PIN per il Wi-Fi**). Dal cavo USB non serve. Le versioni precedenti dell'app
  non si collegano più via Wi-Fi: vanno aggiornate insieme al server.
- **Sicurezza:** una pagina web aperta nel browser del PC non può più comandare il mouse: `/input`
  accetta solo `POST` senza `Origin` e rivolti a un nome locale. L'app Android non cambia.
- `/snapshot` non restituisce più un'immagine rimasta da prima di una pausa.
- Il controllo di `adb` non blocca più l'avvio dell'icona e il suo timeout ora funziona.
- La versione in esecuzione compare in `/info` (`version`, `built`), nel registro e nel menu.

### App Android

- Chiede il PIN del PC alla prima connessione via Wi-Fi e lo ricorda.
- La lettura dello stream è separata da decodifica e disegno: il ritardo non si accumula.
- Nella schermata iniziale, il link per scaricare il programma per PC.

## [1.1.0] — 2026-08-26

### Server Windows

- Secondo schermo vero (opzionale): cattura GDI+DXGI e comando del mouse parametrizzabili su
  un monitor qualsiasi, non solo il primario. Selezione dal tray → **Schermo**.
- Installer: componente opzionale che include e avvia [Virtual Display
  Driver](https://github.com/VirtualDrivers/Virtual-Display-Driver) (VirtualDrivers, MIT), il
  driver che rende il tablet un vero monitor esteso invece di un mirroring. Deselezionato di
  default; il monitor virtuale resta disponibile anche disinstallando MonitorExtender.
- `--list-monitors` elenca schede e uscite video, segnala qual è il primario.

## [1.0.0] — 2026-07-28

Prima versione pubblica.

### Server Windows

- Cattura dello schermo primario, ridimensionamento e codifica JPEG in un solo ciclo
  condiviso da tutti i client collegati, sospeso quando non c'è nessuno.
- Stream `multipart/x-mixed-replace` su `HttpListener`, con `/snapshot`, `/info` e una pagina
  di prova a schermo intero.
- Parametri modificabili a caldo dalla query string: `?scale=&fps=&q=`.
- Ricerca automatica del server sulla rete tramite sonda UDP in broadcast.
- Comando del mouse via `SendInput`, accettato **solo da loopback**, cioè solo attraverso il
  cavo USB.
- Avvio al login tramite Utilità di pianificazione, icona di stato accanto all'orologio,
  registro su file con rotazione.
- Sorveglianza dell'inoltro USB: `adb reverse` viene ristabilito da solo appena il
  dispositivo ricompare.
- Banco di prova `--compare` fra cattura GDI e Desktop Duplication API.

### App Android

- Viewer nativo con OkHttp, parser MJPEG scritto a mano e disegno su `SurfaceView`.
- Viewer alternativo su WebView, tenuto come riferimento diagnostico.
- Schermata di scelta con le due vie di collegamento esplicite e il proprio stato.
- Rilevamento automatico del server: prima il cavo, poi la rete.
- Comando del PC dal touchscreen con la mappatura di un monitor touch.
- Riconnessione automatica con attesa crescente, statistiche di fps e latenza,
  modalità a schermo intero.
- 16 test unitari, fra cui la verifica del parser su byte reali del server.

### Strumenti

- `setup-network.ps1`, `usb-link.ps1`, `autostart.ps1`, `test-stream.ps1`,
  `test-discovery.ps1`.
