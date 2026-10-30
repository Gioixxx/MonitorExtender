# Database e migrazioni — Regole

> **Revisione doc:** 2026-10

## Principio
Lo schema cambia in passi piccoli, versionati e reversibili, e ogni passo è compatibile con il codice che c'era prima e con quello che arriva dopo. Il deploy del codice e quello della migrazione non devono dipendere dall'ordine in cui avvengono.

## Regole
- **Migrazioni versionate nel repository**, una per cambiamento, piccole e con un nome che dice cosa fanno. Una migrazione già applicata altrove non si modifica: se ne scrive una nuova.
- **Reversibili**: ogni migrazione ha il suo `down`, oppure un piano di rollback scritto accanto. Se il ritorno perde dati (colonna eliminata), lo dice e si fa prima una copia.
- **Expand-contract** per rinominare, cambiare tipo o togliere una colonna: mai in un passo solo. Prima si aggiunge il nuovo (expand), il codice scrive in tutti e due e si riempie il nuovo, poi si legge dal nuovo, infine si toglie il vecchio (contract) in un rilascio successivo.
- **Colonna NOT NULL su tabella grande**: prima nullable (o con un default che non riscrive la tabella), backfill, poi il vincolo.
- **Indici senza bloccare**: `CREATE INDEX CONCURRENTLY` su PostgreSQL (fuori da una transazione), `ONLINE = ON` su SQL Server. Gli stessi accorgimenti per vincoli e chiavi esterne (aggiunti come non validati e poi validati).
- **Backfill a lotti**: a blocchi di dimensione limitata, fuori dalla migrazione di schema, idempotente e ripartibile (si può fermare e riprendere), con una pausa fra un lotto e l'altro.
- **Timeout sulle migrazioni**: `lock_timeout` e `statement_timeout` (o l'equivalente del motore), perché una migrazione che aspetta un blocco non fermi l'applicazione. Se scade, si riprova, non si forza.
- **Prova su una copia dei dati** (forma e volume di produzione) prima di eseguire in produzione; si misura il tempo e si guardano i blocchi.
- **Compatibile in tutti e due gli ordini**: il codice vecchio gira sullo schema nuovo e il codice nuovo sullo schema vecchio. Si fa prima l'expand, poi il codice, poi il contract.
- **Una migrazione in produzione non si lancia a mano**: passa dalla pipeline, come passo a parte, e prima del codice che la richiede (`.claude/consoleclaude/stacks/ci-cd.md` (se presente)).
- Dati e schema separati: una migrazione di schema non contiene trasformazioni lunghe sui dati.

## Per stack
| Stack | Strumento | Nota |
|-------|-----------|------|
| .NET | EF Core migrations | `dotnet ef migrations script` per rivedere l'SQL; un passo per rilascio |
| FastAPI | Alembic | `upgrade`/`downgrade`; autogenerate da rivedere a mano |
| Spring | Flyway o Liquibase | versioni a numero crescente, mai modificate dopo l'applicazione |
| Node/NestJS | migrazioni del proprio ORM | stesse regole, SQL rivisto |
| Prisma | `prisma migrate dev` / `deploy` | per Prisma valgono le regole dello stack che lo usa (Prisma 7: client senza motore, driver adapter, `prisma.config.ts`); expand-contract con migrazione scritta a mano |

## Reference → `.claude/consoleclaude/stacks/database-reference.md`
