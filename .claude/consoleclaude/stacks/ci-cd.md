# CI/CD — Regole

> **Revisione doc:** 2026-10

## Principio
La pipeline è l'unico modo di arrivare in produzione: ogni modifica passa dagli stessi controlli, produce un artefatto una volta sola e quell'artefatto, identico, è ciò che gira ovunque. Un deploy che non si può annullare in fretta non è pronto.

## Regole
- **Fasi nell'ordine**: lint → test → build → scansione → deploy. Una fase rossa ferma le successive. I controlli veloci vengono prima.
- **Un solo artefatto**: si costruisce una volta (immagine, pacchetto, bundle), con la versione o il commit nel nome, e si promuove tra gli ambienti. Mai una ricostruzione per ambiente: ciò che si è provato è ciò che si pubblica.
- **La configurazione sta fuori dall'artefatto**: cambia per ambiente, l'artefatto no.
- **Segreti dallo store della piattaforma** (variabili protette, gestore dei segreti, identità federata): mai nel repository, mai stampati nei log. Credenziali di breve durata al posto di chiavi fisse, con i permessi minimi per il lavoro.
- **Scansione** di dipendenze, segreti e artefatto prima del deploy, con una soglia che blocca.
- **Deploy a basso rischio**: blue/green o canary per i servizi, con il traffico che passa solo a versione sana. Produzione solo da `main` o da un tag, con approvazione dove serve.
- **Health check dopo il deploy** (stato dell'app e un controllo funzionale semplice); se fallisce, **rollback automatico** alla versione precedente, senza aspettare una persona.
- **Migrazioni del database come passo a parte**, prima del codice che le richiede, compatibili con la versione vecchia e con quella nuova: `.claude/consoleclaude/stacks/database.md` (se presente).
- **Pipeline come codice**, versionata e rivista come il resto; versioni delle azioni e delle immagini dei lavori fissate, non `latest`.
- **Cache e parallelismo** per tenere la pipeline sotto i dieci minuti; un test instabile si ripara o si isola, non si rilancia finché passa.
- **Tracciabilità**: da una versione in produzione si risale al commit, ai test e a chi ha approvato.

## Checklist di produzione (in breve)
- [ ] Artefatto unico, firmato o con un'impronta, promosso senza ricostruzioni.
- [ ] Segreti nello store, nessuno nei log.
- [ ] Scansione fatta, nessun rilievo critico aperto.
- [ ] Migrazioni eseguite prima del codice e compatibili con la versione vecchia e con quella nuova.
- [ ] Health check e rollback provati almeno una volta.
- [ ] Qualcuno sa chi è di turno e dove si guardano i log.

## Reference → `.claude/consoleclaude/stacks/ci-cd-reference.md`
