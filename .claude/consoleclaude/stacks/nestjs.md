# NestJS — Regole

> **Revisione doc:** 2026-10

## Obbligatorie
- Un modulo per feature — mai logica di più domini nello stesso modulo
- Logica di business nel Service — Controller delega e basta
- Validazione dichiarativa su tutti i DTO, mai manuale: `class-validator` + `ValidationPipe` globale con `whitelist: true, forbidNonWhitelisted: true, transform: true`; in NestJS 12 in alternativa uno schema Standard Schema (Zod, Valibot, ArkType) con `@Body({ schema })` + `StandardSchemaValidationPipe` globale. Uno solo dei due per modulo
- TypeScript strict — niente `any`
- Variabili d'ambiente via `@nestjs/config` con schema — mai `process.env` diretto
- `GlobalExceptionFilter` — risposta uniforme per tutti gli errori
- JWT Guard con `@Public()` decorator per endpoint pubblici
- In `main.ts` `helmet()` e CORS con origini elencate; `@nestjs/throttler` sugli endpoint di autenticazione

## Dipendenze core
NestJS 12 (2026-08-28; pacchetti core ESM, Node ≥ 20.19 o ≥ 22.12) · TypeScript strict · TypeORM/Prisma · class-validator o Standard Schema · `@nestjs/config` · `@nestjs/passport`

Novità 12: le app CommonJS continuano a funzionare (`require(esm)`); `nest upgrade` migra da 11; nei nuovi progetti Vitest (ESM) o Jest (CommonJS), oxlint al posto di ESLint, Rspack al posto di webpack; `@nestjs/config` vuole Joi ≥ 18 (o uno schema Standard Schema); `subscriptions-transport-ws` rimosso (usa `graphql-ws`).

## Struttura
```
src/
  main.ts                    → Bootstrap + GlobalPipes + GlobalFilters
  app.module.ts              → Root module
  common/
    decorators/              → @CurrentUser, @Public
    filters/                 → GlobalExceptionFilter
    guards/                  → JwtAuthGuard, RolesGuard
    interceptors/            → Logging, transform
    pipes/                   → Custom pipes
  modules/
    users/
      users.module.ts        → TypeOrmModule.forFeature([User])
      users.controller.ts    → Endpoint
      users.service.ts       → Business logic
      dto/                   → CreateUserDto, UserDto
      entities/              → User entity
```

## Pattern chiave
- **Bootstrap**: `NestFactory.create()` → `setGlobalPrefix('api/v1')` → `useGlobalPipes(ValidationPipe)` → `useGlobalFilters`
- **Entity TypeORM**: `@Entity('table')`, `@PrimaryGeneratedColumn('uuid')`, `@CreateDateColumn`
- **DTO**: class con `@IsEmail()`, `@IsNotEmpty()`, `@MinLength()` → `UserDto.from(entity)` per mapping
- **Service**: `@InjectRepository` → `find()`, `findOneBy()`, `create()`, `delete()` con eccezioni tipizzate
- **Controller**: decorator HTTP (`@Get`, `@Post`, `@Delete`) + `@HttpCode` + `@UseGuards`
- **JWT Guard**: estende `AuthGuard('jwt')` + `Reflector` per `@Public()`

## Snippets → `.claude/consoleclaude/snippets/nestjs-patterns.md`
## Reference → `.claude/consoleclaude/stacks/nestjs-reference.md`
