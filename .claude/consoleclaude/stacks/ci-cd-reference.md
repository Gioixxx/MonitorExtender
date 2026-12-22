# CI/CD (Reference)

> **Revisione doc:** 2026-10

> Contiene una pipeline d'esempio per GitHub Actions (con un cenno a GitLab CI), la checklist di produzione completa, il rollback passo per passo e le strategie di deploy a confronto. Le regole brevi stanno nel modulo base.

## Pipeline d'esempio (GitHub Actions)

Lint, test e build girano a ogni push e a ogni pull request; la pubblicazione e il deploy solo da `main`. Le versioni delle azioni sono segnaposto: in un progetto vero si fissano a un tag preciso (meglio a un hash di commit).

```yaml
name: pipeline

on:
  push:
    branches: [main]
  pull_request:

permissions:
  contents: read

concurrency:
  group: pipeline-${{ github.ref }}
  cancel-in-progress: ${{ github.ref != 'refs/heads/main' }}   # su main un deploy già partito non si annulla

jobs:
  qualita:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@<versione>
      - uses: actions/setup-node@<versione>
        with:
          node-version-file: .nvmrc
          cache: npm
      - run: npm ci
      - run: npm run lint
      - run: npm test

  build:
    needs: qualita
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write
    outputs:
      immagine: ${{ steps.meta.outputs.tags }}
    steps:
      - uses: actions/checkout@<versione>
      - id: meta
        run: echo "tags=ghcr.io/${GITHUB_REPOSITORY,,}:${GITHUB_SHA}" >> "$GITHUB_OUTPUT"   # il registro vuole il nome in minuscolo
      - run: docker build -t "${{ steps.meta.outputs.tags }}" .
      - name: Scansione dell'immagine
        run: echo "qui lo strumento di scansione scelto dal progetto, con soglia che blocca"
      - if: github.ref == 'refs/heads/main'
        run: |
          echo "${{ secrets.GITHUB_TOKEN }}" | docker login ghcr.io -u "${{ github.actor }}" --password-stdin
          docker push "${{ steps.meta.outputs.tags }}"

  deploy-staging:
    if: github.ref == 'refs/heads/main'
    needs: build
    runs-on: ubuntu-latest
    environment: staging
    steps:
      - uses: actions/checkout@<versione>
      - run: ci/deploy.sh staging "${{ needs.build.outputs.immagine }}"
      - run: ci/healthcheck.sh staging

  deploy-produzione:
    needs: [build, deploy-staging]
    runs-on: ubuntu-latest
    environment: produzione      # richiede l'approvazione di una persona
    steps:
      - uses: actions/checkout@<versione>
      - run: ci/deploy.sh produzione "${{ needs.build.outputs.immagine }}"
      - run: ci/healthcheck.sh produzione
      - if: failure()
        run: ci/rollback.sh produzione
```

Punti da guardare:
- `cancel-in-progress` è vero solo fuori da `main`: annullare un deploy a metà lascerebbe l'ambiente in uno stato intermedio, senza rollback. Su `main` le esecuzioni si mettono in coda.
- Per pubblicare su `ghcr.io` servono il `login` con `packages: write` e un nome di immagine tutto minuscolo (`${GITHUB_REPOSITORY,,}`).
- `permissions` minimi per il lavoro, non quelli larghi di default.
- Le credenziali dell'ambiente stanno nell'`environment` (segreti protetti, approvazione, branch ammessi), non nel repository.
- L'immagine ha come nome il commit: è lo stesso artefatto in staging e in produzione.
- `ci/deploy.sh`, `ci/healthcheck.sh` e `ci/rollback.sh` sono degli esempi: lo stesso comando vale da una macchina locale, così la pipeline non è l'unico posto in cui si sa pubblicare.

### Cenno a GitLab CI
Stessa forma con `stages: [qualita, build, scansione, deploy]`, `rules` per limitare il deploy a `main`, `environment` con `when: manual` per l'approvazione, variabili protette e mascherate per i segreti, `needs` per i lavori in parallelo. Vale la stessa regola: un artefatto costruito una volta e promosso.

## Strategie di deploy

| Strategia | Come funziona | Quando | Rischio |
|---|---|---|---|
| Rolling | si sostituiscono le istanze poche alla volta | servizi con più istanze | due versioni insieme per un po' |
| Blue/green | si alza la versione nuova accanto alla vecchia e si sposta il traffico | servizi con rollback immediato | doppia capacità durante il cambio |
| Canary | una piccola quota di traffico alla versione nuova, poi si allarga | servizi con molto traffico e buone metriche | serve osservabilità seria |
| Ricrea | si ferma la vecchia, si avvia la nuova | strumenti interni, finestre di manutenzione | interruzione del servizio |

Con le versioni insieme (rolling, canary) schema del database e API devono essere compatibili con tutte e due.

## Rollback passo per passo
1. **Decidere in fretta**: un health check rosso dopo il deploy, un picco di errori o una metrica sotto soglia bastano. Non si indaga prima: si torna indietro e si indaga dopo.
2. **Riportare il traffico alla versione precedente**: blue/green, ripristino del tag precedente o annullamento del canary. L'artefatto vecchio c'è ancora, perché non si cancella al deploy.
3. **Controllare** con lo stesso health check del deploy.
4. **Database**: se la migrazione era compatibile con la versione vecchia, non si tocca. Se non lo era, il piano di rollback scritto con la migrazione dice cosa fare; non si improvvisa in produzione.
5. **Segnalare** a chi è di turno e aprire la causa: cosa è stato pubblicato, quando, che cosa ha fallito.
6. **Dopo**: una correzione passa dalla stessa pipeline, non da un ritocco a mano sul server.

Il rollback si prova prima che serva (in staging, a ogni tanto): un rollback mai provato non si può considerare una garanzia.

## Checklist di produzione completa

**Pipeline**
- [ ] Fasi lint, test, build, scansione, deploy nell'ordine; una rossa blocca le altre.
- [ ] Pipeline come codice, rivista come il resto; versioni di azioni e immagini fissate.
- [ ] Tempi sotto controllo; nessun test instabile ignorato.

**Artefatto**
- [ ] Costruito una volta, con commit e versione nel nome o nei metadati.
- [ ] Promosso fra gli ambienti senza ricostruzioni.
- [ ] Le versioni precedenti restano disponibili per il rollback.

**Segreti e permessi**
- [ ] Segreti nello store, per ambiente, con accesso minimo.
- [ ] Credenziali di breve durata o identità federata dove la piattaforma le offre.
- [ ] Nessun segreto nei log né nell'artefatto.

**Deploy**
- [ ] Approvazione per la produzione dove serve.
- [ ] Blue/green o canary per i servizi esposti.
- [ ] Health check dopo il deploy e rollback automatico se fallisce.
- [ ] Migrazioni come passo a parte, compatibili in tutti e due gli ordini.

**Dopo il deploy**
- [ ] Metriche e allarmi su errori, latenza e saturazione.
- [ ] Log raggiungibili da chi è di turno.
- [ ] Si sa chi è di turno e come si torna indietro.
