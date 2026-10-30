# NestJS + TypeScript + TypeORM — Reference
> **Revisione doc:** 2026-10

> Contiene il codice di module, DTO con ValidationPipe o con Standard Schema (NestJS 12) e controller, più le pratiche su intestazioni e limiti, ordine del ciclo di richiesta, arresto pulito, health check e scope.

## Module verticale

```typescript
@Module({
  imports: [TypeOrmModule.forFeature([UserEntity])],
  controllers: [UsersController],
  providers: [UsersService],
  exports: [UsersService],
})
export class UsersModule {}
```

## DTO + ValidationPipe

```typescript
export class CreateUserDto {
  @IsEmail()
  email!: string;

  @IsString()
  @Length(2, 120)
  fullName!: string;
}
```

```typescript
app.useGlobalPipes(new ValidationPipe({ whitelist: true, forbidNonWhitelisted: true, transform: true }));
```

## DTO con Standard Schema (NestJS 12)

```typescript
const createUserSchema = z.object({ email: z.email(), fullName: z.string().min(2).max(120) });

@Post()
create(@Body({ schema: createUserSchema }) dto: z.infer<typeof createUserSchema>) {
  return this.usersService.create(dto);
}
```

```typescript
app.useGlobalPipes(new StandardSchemaValidationPipe());
```

Vale anche per `@Query()`, `@Param()` e `@RawBody()`. Le risposte si validano con `StandardSchemaSerializerInterceptor` e `@SerializeOptions({ schema })`. `class-validator` resta supportato e non è deprecato.

## Controller + Service

```typescript
@Controller('api/v1/users')
export class UsersController {
  constructor(private readonly usersService: UsersService) {}

  @Get()
  findAll() {
    return this.usersService.findAll();
  }
}
```

## Altre pratiche

- **Intestazioni, CORS e limiti.** In `main.ts`: `helmet()` per le intestazioni di sicurezza, `app.enableCors({ origin: [...] })` con le origini elencate (mai `origin: true` o `*` con le credenziali), e `@nestjs/throttler` come guard globale con un limite più stretto sugli endpoint di autenticazione.
  ```typescript
  ThrottlerModule.forRoot([{ ttl: 60_000, limit: 100 }])   // negli imports del modulo radice
  { provide: APP_GUARD, useClass: ThrottlerGuard }          // nei providers
  @Throttle({ default: { ttl: 60_000, limit: 5 } })         // sul login
  ```
- **Ordine del ciclo di una richiesta.** Middleware → guard → interceptor (prima) → pipe → handler → interceptor (dopo) → filter delle eccezioni. Un controllo di accesso va nel guard, non nel pipe o nel middleware; la validazione nel pipe, non nel guard; una trasformazione della risposta nell'interceptor.
- **Arresto pulito.** `app.enableShutdownHooks()` in `main.ts` e la chiusura delle risorse in `OnModuleDestroy`/`OnApplicationShutdown` (connessioni, code, timer): senza, un `SIGTERM` interrompe le richieste in corso e lascia connessioni aperte.
- **Health check.** `@nestjs/terminus` con un endpoint `/health` che prova il database e le dipendenze vere; è ciò che lo `HEALTHCHECK` del container o la sonda dell'orchestratore interrogano.
- **Dipendenze circolari e scope.** `forwardRef()` è un segnale: due moduli si conoscono troppo, si estrae un terzo modulo o si passa da un evento. `Scope.REQUEST` si propaga a tutta la catena di chi dipende dal provider e fa costruire un'istanza per richiesta: si usa solo quando serve davvero lo stato della richiesta, e `ClsModule`/`AsyncLocalStorage` sono l'alternativa per il contesto.

## Vedi anche
- Snippets: `.claude/consoleclaude/snippets/nestjs-patterns.md`
- Security: `.claude/consoleclaude/stacks/security.md` (se presente)
