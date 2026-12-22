# FastAPI — Regole

> **Revisione doc:** 2026-10

## Obbligatorie
- `async def` per endpoint e funzioni che toccano il DB
- Validazione tutto con Pydantic v2 — niente dict grezzi in input/output
- Logica di business in `services/` — non negli endpoint
- `Depends()` per iniettare db, utente autenticato, permessi
- Alembic per migrazioni — mai modificare DB manualmente
- Variabili d'ambiente via `.env` + `pydantic-settings` — mai hardcode
- `model_config = ConfigDict(from_attributes=True)` sui DTO
- Schema di risposta esplicito: `response_model=...` su ogni endpoint
- Dentro `async def` niente chiamate bloccanti (`requests`, `time.sleep`, driver sincroni): `await` o `asyncio.to_thread`
- CORS con `allow_origins` elencate — mai `["*"]` con `allow_credentials=True` (Starlette risponderebbe con l'origine di chi chiede: ogni sito potrebbe fare richieste con i cookie)

## Dipendenze core
FastAPI 0.142 (2026-09-29) · Pydantic v2 (il supporto a Pydantic v1 è stato rimosso) · SQLAlchemy 2.0 (async) · Alembic · pydantic-settings

Python ≥ 3.10 (3.12 o 3.13 per i nuovi progetti; free-threaded 3.14t supportato dalla 0.136). Ambienti e dipendenze con **uv** (`uv init`, `uv add`, `uv run`): è ciò che la documentazione di FastAPI usa dalla 0.140. Osservabilità: OpenTelemetry nativo dalla 0.142.

## Struttura
```
app/
  main.py              → Entry point, CORS, router registration
  api/
    deps.py            → get_db, get_current_user
    v1/
      router.py        → APIRouter aggregato
      endpoints/       → Endpoint per risorsa
  core/
    config.py          → Settings con BaseSettings
    security.py        → JWT, hashing
    exceptions.py      → HTTPException custom
  models/              → SQLAlchemy ORM models
  schemas/             → Pydantic schemas (request/response)
  services/            → Business logic
  db/
    base.py            → Base declarativa
    session.py         → AsyncSession factory
```

## Pattern chiave
- **Config**: `class Settings(BaseSettings)` con `env_file = ".env"`
- **Model SQLAlchemy 2.0**: `Mapped[T] = mapped_column(...)` con tipi moderni
- **Schema Pydantic**: `BaseModel` con `ConfigDict(from_attributes=True)` per ORM mode
- **Async Session**: `create_async_engine()` + `async_sessionmaker()` + `AsyncGenerator` per Depends
- **Service**: funzioni `async` con `select()` + `db.execute()` + `db.commit()` + `db.refresh()`
- **Endpoint**: `@router.get("/", response_model=...)` con dipendenze `Annotated`: `db: Annotated[AsyncSession, Depends(get_db)]` (alias riusabile `DbSession = Annotated[...]`)
- **Errori globali**: `@app.exception_handler(Exception)` → `JSONResponse`

## Snippets → `.claude/consoleclaude/snippets/fastapi-patterns.md`
## Reference → `.claude/consoleclaude/stacks/fastapi-reference.md`
