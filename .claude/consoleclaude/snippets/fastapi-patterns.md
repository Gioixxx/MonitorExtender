# Template FastAPI

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Esempi completi solo per alcune sezioni, in `.claude/consoleclaude/stacks/fastapi-reference.md`.

## Router base

```python
router = APIRouter(prefix="/users", tags=["users"])

@router.get("/", response_model=UserList)
list_users(page=1, limit=20, db=Depends(get_db))
  → service = UserService(db)
  → users, total = service.list(page, limit)
  → return UserList(data=users, total=total, page=page)

@router.post("/", response_model=UserRead, status_code=201)
create_user(body: UserCreate, db=Depends(get_db))
  → return UserService(db).create(body)

@router.get("/{user_id}", response_model=UserRead)
get_user(user_id, db=Depends(get_db))
  → user = service.get_by_id(user_id) → 404 if not found
  → return user
```

Quando: CRUD endpoints con service layer.
- `Depends(get_db)` per sessione DB

## Schema Pydantic v2

```python
class UserCreate(BaseModel):
  name: str | email: EmailStr | password: str

class UserRead(BaseModel):
  model_config = ConfigDict(from_attributes=True)
  id: str | name: str | email: str | created_at: datetime

class UserList(BaseModel):
  data: List[UserRead] | total: int | page: int
```

Quando: request/response DTO.
- `from_attributes=True` per serializzare ORM objects

## Model SQLAlchemy 2.0

```python
class User(Base):
  __tablename__ = "users"
  id: Mapped[str] = mapped_column(String, primary_key=True, default=uuid4)
  name: Mapped[str] = mapped_column(String(100), nullable=False)
  email: Mapped[str] = mapped_column(String(255), nullable=False, unique=True, index=True)
  hashed_password: Mapped[str] = mapped_column(String, nullable=False)
  created_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now())
  updated_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), server_default=func.now(), onupdate=func.now())
```

Quando: entità DB con SQLAlchemy 2.0.
- Usare `Mapped` + `mapped_column`, mai `Column()`

## Service Layer

```python
class UserService:
  __init__(db: AsyncSession)
  create(data: UserCreate) → User
    → if existsByEmail → 409 Conflict
    → user = User(name, email, hashed_password=pwd_context.hash(data.password))
    → db.add(user) → db.commit() → db.refresh(user) → return user
  get_by_id(id) → User | None → db.get(User, id)
  list(page, limit) → tuple[list[User], int]
    → total = db.scalar(select(func.count()).select_from(User))
    → result = db.execute(select(User).offset().limit().order_by(created_at.desc()))
    → return scalars, total
```

Quando: business logic separata dai router.
- Niente logica nei router, tutto nel service

## Database Async Setup

```python
engine = create_async_engine(settings.DATABASE_URL)
AsyncSessionLocal = async_sessionmaker(engine, expire_on_commit=False)
class Base(DeclarativeBase): pass
async def get_db() → async with AsyncSessionLocal() as session: yield session
```

## Auth Dependency

```python
bearer = HTTPBearer()
get_current_user(credentials=Depends(bearer), db=Depends(get_db)) → User
  → payload = jwt.decode(credentials.credentials, SECRET_KEY, algorithms=[ALGORITHM])
  → user_id = payload["sub"] → if not user_id: 401
  → user = db.get(User, user_id) → 404 if not found
  → return user

# Uso: user: User = Depends(get_current_user)
```

Quando: protezione endpoint con JWT Bearer.

## Global Exception Handler

```python
@app.exception_handler(RequestValidationError) → 422, { detail: exc.errors(), body: exc.body }
@app.exception_handler(Exception) → 500, { detail: "Errore interno del server" }
```

## Regole generali

- Service layer sempre — niente logica nei router
- Pydantic v2: `model_config = ConfigDict(from_attributes=True)`
- SQLAlchemy 2.0: `Mapped` + `mapped_column` — mai `Column()`
- `async/await` ovunque — niente operazioni bloccanti
- Password: `passlib` + `bcrypt` — mai hash manuale
- Eccezioni: `HTTPException` con status_code e detail in italiano
