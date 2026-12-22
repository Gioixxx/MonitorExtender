# Go 1.27 (Servizio/CLI) — Reference
> **Revisione doc:** 2026-10

> Contiene la struttura dei package, il codice di handler HTTP e service con interfacce, le novità dalla 1.22 alla 1.27 le pratiche su goroutine, arresto del server, risorse da chiudere, controlli automatici ed errori, e una checklist di qualità.

## Struttura package

```text
cmd/api
internal/handler
internal/service
internal/repository
internal/model
```

## Handler HTTP

```go
func (h *UserHandler) List(w http.ResponseWriter, r *http.Request) {
	ctx := r.Context()
	items, err := h.service.List(ctx)
	if err != nil {
		writeError(w, http.StatusInternalServerError, "LIST_USERS_FAILED")
		return
	}
	writeJSON(w, http.StatusOK, items)
}
```

## Service con interfacce

```go
type UserRepository interface {
	List(ctx context.Context) ([]User, error)
}

type UserService struct {
	repo UserRepository
}

func (s *UserService) List(ctx context.Context) ([]User, error) {
	return s.repo.List(ctx)
}
```

## Novità utili dalla 1.22 alla 1.27
- **1.22**: `ServeMux` con metodo e wildcard (`"GET /users/{id}"`, `r.PathValue("id")`); `for i := range n`
- **1.23**: iteratori `range` su funzioni (`iter.Seq`)
- **1.24**: direttiva `tool` in `go.mod` per le dipendenze di strumenti; `testing.B.Loop`; `os.Root` per accesso confinato al filesystem
- **1.25**: `testing/synctest` stabile; `GOMAXPROCS` consapevole dei limiti del container
- **1.26**: `new(expr)` (`new(42)`, `new(time.Now())`); Green Tea GC di default; `go fix` riscritto con i *modernizer*
- **1.27**: metodi generici (i metodi possono dichiarare parametri di tipo); `encoding/json/v2` (default più stretti, rifiuta UTF-8 non valido e chiavi duplicate); profilo `goroutineleak` disponibile in `runtime/pprof`; `go test` esegue di default il controllo vet `stdversion`
- Dopo un aggiornamento di versione: `go fix ./...` applica i modernizer, poi `go vet ./...`

## Altre pratiche
- **Ogni goroutine ha un proprietario.** Chi la lancia sa come finisce: un `context` che si annulla, un canale che si chiude o un `errgroup` che la attende. Una goroutine senza condizione di uscita è una perdita che cresce a ogni richiesta; l'esempio con `errgroup` è in `.claude/consoleclaude/snippets/go-patterns.md`.
- **Arresto pulito del server.** `signal.NotifyContext` per SIGINT/SIGTERM, poi `srv.Shutdown(ctx)` con un tempo massimo: le richieste in corso finiscono prima che il processo esca. Il server ha anche `ReadHeaderTimeout`, `ReadTimeout`, `WriteTimeout` e `IdleTimeout`; `http.ListenAndServe` senza `http.Server` configurato non ne ha.
  ```go
  ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
  defer stop()
  done := make(chan struct{})
  go func() { defer close(done); <-ctx.Done(); sctx, c := context.WithTimeout(context.Background(), 10*time.Second); defer c(); _ = srv.Shutdown(sctx) }()
  if err := srv.ListenAndServe(); err != nil && !errors.Is(err, http.ErrServerClosed) { log.Fatal(err) }
  <-done // `ListenAndServe` torna appena parte `Shutdown`: si aspetta che finisca, o le richieste in corso vengono tagliate
  ```
- **Chiudere ciò che si apre.** `defer resp.Body.Close()` subito dopo il controllo dell'errore; con `database/sql`, `defer rows.Close()` e `rows.Err()` dopo il ciclo. Un `defer` dentro un ciclo si accumula fino alla fine della funzione: si sposta in una funzione a parte.
- **Controlli automatici.** `go test -race ./...` in CI (la corsa fra goroutine è un difetto, non un'opinione), `govulncheck ./...` per le vulnerabilità delle dipendenze e un linter (`golangci-lint`) con una configurazione nel repository.
- **Errori: si registrano una volta.** Chi riceve un errore lo avvolge con `%w` e lo restituisce, oppure lo gestisce; non fa entrambe le cose e non lo scrive nel log a ogni livello. Il log lo scrive il confine (handler, `main`). `errors.As` per i tipi, `errors.Is` per i valori, `errors.Join` per più errori.

## Checklist qualità
- Error wrapping con `%w`
- Context propagation su I/O
- Timeout server e client HTTP
- Test table-driven

## Vedi anche
- Snippets: `.claude/consoleclaude/snippets/go-patterns.md`
- Workflow testing: `.claude/consoleclaude/workflows/testing.md`
