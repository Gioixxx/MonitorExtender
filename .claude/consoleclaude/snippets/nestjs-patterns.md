# Template NestJS

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Esempi completi solo per alcune sezioni, in `.claude/consoleclaude/stacks/nestjs-reference.md`.

## Feature Module

```typescript
@Module({
  imports: [TypeOrmModule.forFeature([User])],
  controllers: [UsersController],
  providers: [UsersService],
  exports: [UsersService],  // solo se serve ad altri moduli
})
export class UsersModule {}
```

Quando: modulo feature completo.
- Esportare service solo se cross-module dependency

## Entity TypeORM

```typescript
@Entity('users')
export class User {
  @PrimaryGeneratedColumn('uuid') id: string
  @Column({ length: 100 }) name: string
  @Index({ unique: true }) @Column({ length: 255 }) email: string
  @Column({ select: false }) password: string  // escluso default
  @CreateDateColumn({ name: 'created_at' }) createdAt: Date
  @UpdateDateColumn({ name: 'updated_at' }) updatedAt: Date
}
```

Quando: entità con TypeORM.
- `select: false` su password e campi sensibili

## DTO class-validator

```typescript
// Request DTO
class CreateUserDto {
  @IsString() @MinLength(2) @MaxLength(100) name: string
  @IsEmail() email: string
  @IsString() @MinLength(8) password: string
}

// Response DTO (esclude password)
@Exclude()
class UserDto {
  @Expose() id: string | @Expose() name: string | @Expose() email: string | @Expose() createdAt: Date
  constructor(partial: Partial<UserDto>) { Object.assign(this, partial) }
}
```

Quando: validazione input e sanitizzazione output.
- `@Exclude()` / `@Expose()` per filtrare response

## Service

```typescript
@Injectable()
export class UsersService {
  constructor(@InjectRepository(User) private repo: Repository<User>) {}

  create(dto: CreateUserDto): Promise<User>
    → if existsByEmail → ConflictException
    → hash = bcrypt.hash(dto.password, 10)
    → user = repo.create({ ...dto, password: hash })
    → return repo.save(user)

  findById(id): Promise<User>
    → user = repo.findOneBy({ id }) → NotFoundException if null
    → return user

  findAll(page=1, limit=20): Promise<[User[], number]>
    → repo.findAndCount({ skip, take, order: { createdAt: 'DESC' } })
}
```

Quando: CRUD con TypeORM repository.
- Lanciare NestJS exception, non codici raw

## Controller

```typescript
@Controller('users')
@UseInterceptors(ClassSerializerInterceptor)  // → UserDto via @Exclude
export class UsersController {
  constructor(private usersService: UsersService) {}

  @Post() @HttpCode(201) create(@Body() dto): Promise<UserDto>
    → new UserDto(await usersService.create(dto))

  @Get() @UseGuards(JwtAuthGuard) findAll(@Query('page') page, @Query('limit') limit)
    → [users, total] = service.findAll(+page, +limit)
    → { data: users.map(u => new UserDto(u)), total, page }

  @Get(':id') @UseGuards(JwtAuthGuard) findOne(@Param('id', ParseUUIDPipe) id): Promise<UserDto>
    → new UserDto(await service.findById(id))
}
```

Quando: routing con guards e pipes.
- `ParseUUIDPipe` su tutti i param `id`

## Global Exception Filter

```typescript
@Catch()
export class GlobalExceptionFilter implements ExceptionFilter {
  catch(exception: unknown, host: ArgumentsHost)
    → status = exception instanceof HttpException ? getStatus() : 500
    → message = exception instanceof HttpException ? getResponse() : 'Errore interno'
    → if status >= 500: logger.error(exception)
    → res.status(status).json({ statusCode, timestamp, path, message })
}
```

## JWT Guard + `@CurrentUser`

```typescript
@Injectable()
export class JwtAuthGuard extends AuthGuard('jwt') {}

@CurrentUser() = createParamDecorator((_, ctx) => ctx.switchToHttp().getRequest().user)
// Uso: @Get('me') @UseGuards(JwtAuthGuard) getMe(@CurrentUser() user: User)
```

## Regole generali

- Ogni feature ha il suo modulo — niente logica in AppModule
- `ValidationPipe` globale: `whitelist: true, transform: true`
- `ClassSerializerInterceptor` + `@Exclude()` per response
- Service lancia `HttpException` — mai codici numerici raw
- Controller solo routing e serializzazione
- `select: false` su password nell'entity
- `ParseUUIDPipe` su param `id`
