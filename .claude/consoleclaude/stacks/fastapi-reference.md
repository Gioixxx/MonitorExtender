# FastAPI + Pydantic v2 + SQLAlchemy 2.0 — Reference
> **Revisione doc:** 2026-10

> Contiene il codice di un router con dependency injection, degli schemi Pydantic v2 e di un repository async, più le pratiche su ciclo degli eventi, `lifespan`, CORS, lavoro in background e test.

## Router con dependency injection

```python
router = APIRouter(prefix="/api/v1/users", tags=["users"])

@router.get("", response_model=list[UserRead])
async def list_users(db: Annotated[AsyncSession, Depends(get_db)]) -> list[UserRead]:
    result = await db.execute(select(User).order_by(User.created_at.desc()))
    return [UserRead.model_validate(row, from_attributes=True) for row in result.scalars().all()]
```

## Schema Pydantic v2

```python
class UserCreate(BaseModel):
    email: EmailStr
    full_name: str = Field(min_length=2, max_length=120)

class UserRead(BaseModel):
    id: UUID
    email: EmailStr
    full_name: str
    created_at: datetime
```

## Repository async

```python
class UserRepository:
    async def add(self, db: AsyncSession, model: User) -> User:
        db.add(model)
        await db.flush()
        await db.refresh(model)
        return model
```

## Altre pratiche

- **Non bloccare il ciclo degli eventi.** Dentro una `async def` una chiamata sincrona (`requests`, `time.sleep`, un driver di database non async, lettura di un file grosso) ferma tutte le richieste. Si usa la versione async, oppure `await asyncio.to_thread(fn, ...)`. Un endpoint dichiarato con `def` (non `async def`) gira già in un pool di thread: è la scelta giusta per codice sincrono.
- **Avvio e chiusura con `lifespan`.** Risorse condivise (engine, client HTTP, cache) si creano e si chiudono in un gestore di contesto passato a `FastAPI(lifespan=...)`; i decoratori `on_event("startup")` e `on_event("shutdown")` sono deprecati.
  ```python
  @asynccontextmanager
  async def lifespan(app: FastAPI):
      app.state.http = httpx.AsyncClient(timeout=10)
      yield
      await app.state.http.aclose()

  app = FastAPI(lifespan=lifespan)
  ```
- **CORS esplicito.** `CORSMiddleware` con `allow_origins` elencate; `["*"]` insieme a `allow_credentials=True` è un errore: il browser rifiuta `*` con le credenziali, ma `CORSMiddleware` di Starlette in quel caso rimanda l'`Origin` della richiesta (almeno per le richieste con cookie e per il preflight), quindi l'API si apre a ogni sito. Si elencano le origini.
- **`BackgroundTasks` o una coda.** `BackgroundTasks` va bene per lavoro breve dopo la risposta (una mail, una scrittura di log): se il processo cade, il lavoro si perde. Per lavoro lungo, da ritentare o da non perdere si usa una coda con un processo a parte.
- **Test con sostituzione delle dipendenze.** `httpx.AsyncClient(transport=ASGITransport(app=app))` e `app.dependency_overrides[get_db] = ...` per sostituire database e utente; l'override si toglie a fine test (`app.dependency_overrides.clear()` in una fixture).

## Vedi anche
- Snippets: `.claude/consoleclaude/snippets/fastapi-patterns.md`
- Security: `.claude/consoleclaude/stacks/security.md` (se presente)
