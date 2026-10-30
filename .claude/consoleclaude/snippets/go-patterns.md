# Go — Pattern Code

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Esempi completi solo per alcune sezioni, in `.claude/consoleclaude/stacks/go-reference.md`.

## Handler HTTP (Gin)

```go
type UserHandler struct { svc service.UserService }
NewUserHandler(svc) → *UserHandler

GetUser(c *gin.Context)
  → id = ParseInt(c.Param("id")) → 400 if error
  → user, err = svc.GetUser(c.Request.Context(), id) → handleError(c, err) if error
  → c.JSON(200, user)

CreateUser(c *gin.Context)
  → var req service.CreateUserRequest → ShouldBindJSON(&req) → 400 if error
  → user, err = svc.CreateUser(c.Request.Context(), req) → handleError(c, err) if error
  → c.JSON(201, user)

handleError(c, err) → switch:
  → ErrNotFound → 404 | ErrUnauthorized → 401 | default → 500
```

Quando: endpoint REST con Gin.
- `c.Request.Context()` per propagation del context
- `handleError` centralizza mappatura errori → HTTP status

## Service Layer

```go
var ErrNotFound = errors.New("not found")
var ErrUnauthorized = errors.New("unauthorized")

type CreateUserRequest struct {
  Email    string `json:"email" binding:"required,email"`
  Password string `json:"password" binding:"required,min=8"`
}

type UserRepository interface {
  FindByID(ctx, id) (*domain.User, error)
  FindByEmail(ctx, email) (*domain.User, error)
  Save(ctx, user) error
}

type UserService interface {
  GetUser(ctx, id) (*domain.User, error)
  CreateUser(ctx, req) (*domain.User, error)
}

type userService struct { repo UserRepository; logger *zap.Logger }
NewUserService(repo, logger) → UserService

GetUser(ctx, id) → repo.FindByID(ctx, id) → fmt.Errorf("GetUser %d: %w", id, err) if error

CreateUser(ctx, req) → User
  → existing = repo.FindByEmail(ctx, req.Email) → if exists: ErrConflict
  → user = &domain.User{Email: req.Email}
  → repo.Save(ctx, user) → fmt.Errorf("CreateUser save: %w", err) if error
  → logger.Info("utente creato", email)
  → return user
```

Quando: business logic con interfaccia repository.
- Interfacce definite nel service, implementate in repository
- Error wrapping con `%w` per catena errori

## Repository GORM

```go
type userRepository struct { db *gorm.DB }
NewUserRepository(db) → service.UserRepository

FindByID(ctx, id) → db.WithContext(ctx).First(&user, id)
  → if gorm.ErrRecordNotFound → service.ErrNotFound
FindByEmail(ctx, email) → db.WithContext(ctx).Where("email = ?", email).First(&user)
  → if gorm.ErrRecordNotFound → service.ErrNotFound
Save(ctx, user) → db.WithContext(ctx).Save(user).Error
```

Quando: accesso dati con GORM.
- Mappare `gorm.ErrRecordNotFound` → `service.ErrNotFound`

## Repository sqlx

```go
type userRepositorySQLx struct { db *sqlx.DB }
NewUserRepositorySQLx(db) → service.UserRepository

FindByID(ctx, id) → db.GetContext(ctx, &user, "SELECT * FROM users WHERE id = $1", id)
  → if sql.ErrNoRows → service.ErrNotFound
```

Quando: accesso dati con SQL diretto (performance-critical).

## Middleware Gin

```go
Auth(jwtSecret) gin.HandlerFunc
  → authHeader = c.GetHeader("Authorization")
  → if missing or no "Bearer " prefix → 401
  → claims, err = parseJWT(token, jwtSecret) → 401 if error
  → c.Set("user_id", claims.UserID) → c.Next()

Logger(logger *zap.Logger) gin.HandlerFunc
  → start = time.Now() → c.Next()
  → logger.Info("request", method, path, status, latency)
```

Quando: autenticazione e logging per route.

## Config da environment

```go
type Config struct { Port, DBUrl, JWTSecret, LogLevel string }
Load() → Config {
  Port: getEnv("PORT", "8080")
  DBUrl: mustGetEnv("DATABASE_URL")
  JWTSecret: mustGetEnv("JWT_SECRET")
  LogLevel: getEnv("LOG_LEVEL", "info")
}
getEnv(key, fallback) → os.Getenv(key) || fallback
mustGetEnv(key) → os.Getenv(key) || log.Fatalf(...)
```

## main.go DI

```go
main()
  → cfg = config.Load()
  → logger = zap.NewProduction()
  → db = gorm.Open(postgres.Open(cfg.DBUrl))
  → userRepo = repository.NewUserRepository(db)
  → userSvc = service.NewUserService(userRepo, logger)
  → userH = handler.NewUserHandler(userSvc)
  → r = gin.New() → Use(Logger, Recovery)
  → v1.Group("/api/v1").Group("/users").Use(Auth(cfg.JWTSecret))
    → GET("/:id", userH.GetUser) | POST("", userH.CreateUser)
  → r.Run(":" + cfg.Port)
```

Quando: bootstrap applicazione con DI manuale.

## Goroutine con errgroup

```go
fetchAll(ctx, ids []int64) → ([]Result, error)
  → ctx, cancel = context.WithTimeout(ctx, 5s) → defer cancel()
  → g, ctx = errgroup.WithContext(ctx)
  → for i, id := range ids:
    → i, id := i, id  // capture
    → g.Go(func() error { results[i] = fetch(ctx, id); return nil })
  → g.Wait() → return results
```

Quando: fetch parallelo con cancellation.
- `errgroup` propaga il primo errore a tutte le goroutine

## Unit Test (testify/mock)

```go
type MockUserRepository struct { mock.Mock }
  → FindByID(ctx, id) → m.Called(ctx, id) → return args
  → FindByEmail(ctx, email) → m.Called(ctx, email) → return args
  → Save(ctx, user) → m.Called(ctx, user) → return args.Error(0)

TestGetUser_Found
  → repo.On("FindByID", mock.Anything, int64(1)).Return(expected, nil)
  → user, err = svc.GetUser(ctx, 1)
  → assert.NoError, assert.Equal, repo.AssertExpectations

TestGetUser_NotFound
  → repo.On("FindByID", mock.Anything, int64(99)).Return(nil, ErrNotFound)
  → _, err = svc.GetUser(ctx, 99)
  → assert.ErrorIs(err, ErrNotFound)
```

Quando: test unitari del service con mock repository.
- Mock dell'interfaccia, non dell'implementazione
