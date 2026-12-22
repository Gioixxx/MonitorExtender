# Go — Regole

> **Revisione doc:** 2026-10

## Obbligatorie
- `internal/` per codice non esportabile, `pkg/` solo se libreria condivisa
- Error handling esplicito — mai `_` per scartare errori
- `context.Context` come primo parametro per funzioni con I/O o latenza
- Mai salvare `ctx` in struct — passa esplicitamente
- Interfacce definite dove vengono usate (dependency inversion) — non dove implementate
- Interfacce piccole: 1-2 metodi preferite a interfacce grandi
- `gofmt`/`goimports` prima di committare, `go vet ./...` deve passare
- Niente `init()` salvo casi strettamente necessari
- Niente variabili globali mutabili — DI via costruttore
- Ogni goroutine ha una condizione di uscita (context, canale o `errgroup`); `go test -race ./...` deve passare

## Dipendenze core
Go 1.27 (rilasciato il 2026-08-19; sono supportate le ultime due major: 1.26 e 1.27) · net/http (routing con metodo e pattern) · Gin (opzionale) · GORM/sqlx · `log/slog` (stdlib; Zap solo se serve) · testify

## Struttura
```
project/
  cmd/server/main.go       → Entry point
  internal/                → Codice privato
    domain/                → Entità e interfacce
    handler/               → HTTP handlers
    service/               → Business logic
    repository/            → Accesso dati
  pkg/                     → Codice esportabile (se library)
  config/                  → Configurazione
  migrations/              → SQL migrations
```

## Pattern chiave
- **Naming**: package lowercase (`handler`), exported PascalCase (`UserService`), unexported camelCase (`userRepo`), receiver 1-2 lettere
- **Errori**: `var ErrNotFound = errors.New("...")` → `fmt.Errorf("ctx: %w", err)` → `errors.Is(err, ErrNotFound)`
- **Context**: `func (s *Svc) Method(ctx context.Context, args) (R, error)`
- **Concorrenza**: `sync.WaitGroup` + `chan error` + `defer wg.Done()` — comunica con canali, non memoria condivisa
- **HTTP**: stdlib per semplicità (`mux.HandleFunc("GET /users/{id}", …)` + `r.PathValue("id")`), Gin per routing/middleware avanzato → `r.Group("/api/v1")`
- **Config**: variabili d'ambiente con `os.Getenv()` + `mustGetEnv()` per obbligatorie
- **DB**: GORM per CRUD, sqlx per query complesse — migration via `golang-migrate`, no `AutoMigrate` in prod
- **Logging**: `log/slog` → `slog.Info("msg", "id", id)` (JSON con `slog.NewJSONHandler`); Zap solo se serve — no `fmt.Println`
- **Testing**: `testify/assert` + `testify/mock` → `mock.On("Method").Return(...)` → `assert.Equal`

## Snippets → `.claude/consoleclaude/snippets/go-patterns.md`
## Reference → `.claude/consoleclaude/stacks/go-reference.md`
