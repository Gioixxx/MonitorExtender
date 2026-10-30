# Auth Patterns — JWT e RBAC (Reference)
> **Revisione doc:** 2026-04

> Contiene il flusso JWT e il codice di Auth.js (Next.js), Passport JWT (NestJS), python-jose (FastAPI), uno store React Native che usa un wrapper `secureStorage` (non definito) e un guard RBAC NestJS; niente sessioni con cookie né OAuth. Alcuni snippet sono parziali (`{ ... }`, import omessi) e `JwtAuthGuard` e `@Roles` sono usati senza essere definiti.

## Flusso JWT standard

```
1. Login:   POST /auth/login  { email, password }
            ← { accessToken, refreshToken }

2. Request: Authorization: Bearer <accessToken>
            ← risorsa protetta

3. Refresh: POST /auth/refresh  { refreshToken }
            ← { accessToken }  (nuovo)

4. Logout:  POST /auth/logout  { refreshToken }
            ← revoca il refreshToken nel DB
```

## Next.js — Auth con next-auth (Auth.js v5)

```typescript
// auth.ts (root del progetto)
import NextAuth from 'next-auth';
import Credentials from 'next-auth/providers/credentials';
import { z } from 'zod';

export const { handlers, auth, signIn, signOut } = NextAuth({
  providers: [
    Credentials({
      credentials: { email: { label: 'Email', type: 'email' }, password: { label: 'Password', type: 'password' } },
      async authorize(credentials) {
        const parsed = z.object({ email: z.string().email(), password: z.string().min(8) }).safeParse(credentials);
        if (!parsed.success) return null;
        const user = await getUserByEmail(parsed.data.email);
        if (!user) return null;
        const valid = await bcrypt.compare(parsed.data.password, user.hashedPassword);
        if (!valid) return null;
        return { id: user.id, name: user.name, email: user.email };
      },
    }),
  ],
  callbacks: {
    jwt({ token, user }) { if (user) token.id = user.id; return token; },
    session({ session, token }) { session.user.id = token.id as string; return session; },
  },
  pages: { signIn: '/login', error: '/login' },
});
```

```typescript
// middleware.ts (in Next.js 16: proxy.ts) — protezione route
import { auth } from '@/auth';

export default auth((req) => {
  const isLoggedIn = !!req.auth;
  const isPublic = ['/login', '/register'].some(p => req.nextUrl.pathname.startsWith(p));
  if (!isPublic && !isLoggedIn) return Response.redirect(new URL('/login', req.nextUrl));
});

export const config = { matcher: ['/((?!api|_next/static|_next/image|favicon.ico).*)'] };
```

## NestJS — JWT con Passport

```typescript
// src/auth/auth.module.ts
@Module({
  imports: [PassportModule, JwtModule.register({ secret: process.env.JWT_SECRET, signOptions: { expiresIn: '15m' } })],
  controllers: [AuthController],
  providers:   [AuthService, JwtStrategy],
})
export class AuthModule {}
```

```typescript
// src/auth/strategies/jwt.strategy.ts
@Injectable()
export class JwtStrategy extends PassportStrategy(Strategy) {
  constructor() {
    super({ jwtFromRequest: ExtractJwt.fromAuthHeaderAsBearerToken(), secretOrKey: process.env.JWT_SECRET!, ignoreExpiration: false });
  }
  validate(payload: JwtPayload) { return { id: payload.sub, email: payload.email }; }
}
```

```typescript
// src/auth/auth.service.ts
@Injectable()
export class AuthService {
  constructor(private readonly usersService: UsersService, private readonly jwtService: JwtService) {}

  async login(email: string, password: string) {
    const user = await this.usersService.findByEmailWithPassword(email);
    if (!user || !await bcrypt.compare(password, user.password)) throw new UnauthorizedException('Credenziali non valide');
    const payload = { sub: user.id, email: user.email };
    return {
      accessToken:  this.jwtService.sign(payload, { expiresIn: '15m' }),
      refreshToken: this.jwtService.sign(payload, { expiresIn: '7d' }),
    };
  }
}
```

## FastAPI — JWT con python-jose

```python
# app/auth/service.py
from datetime import datetime, timedelta
from jose import JWTError, jwt
from passlib.context import CryptContext
from fastapi import HTTPException, status

pwd_context = CryptContext(schemes=["bcrypt"], deprecated="auto")

def create_access_token(subject: str) -> str:
    expire = datetime.utcnow() + timedelta(minutes=15)
    return jwt.encode({"sub": subject, "exp": expire}, settings.SECRET_KEY, algorithm="HS256")

def create_refresh_token(subject: str) -> str:
    expire = datetime.utcnow() + timedelta(days=7)
    return jwt.encode({"sub": subject, "exp": expire, "type": "refresh"}, settings.SECRET_KEY, algorithm="HS256")

async def authenticate_user(email: str, password: str, db: AsyncSession) -> User:
    user = await db.scalar(select(User).where(User.email == email))
    if not user or not pwd_context.verify(password, user.hashed_password):
        raise HTTPException(status_code=status.HTTP_401_UNAUTHORIZED, detail="Credenziali non valide", headers={"WWW-Authenticate": "Bearer"})
    return user
```

## React Native — Token con SecureStore

```typescript
// stores/useAuthStore.ts
export const useAuthStore = create<AuthStore>((set) => ({
  token: null, user: null,
  login: async (email, password) => {
    const { accessToken, user } = await api.post<LoginResponse>('/auth/login', { email, password });
    await secureStorage.set('token', accessToken);
    set({ token: accessToken, user });
  },
  logout: async () => { await secureStorage.delete('token'); set({ token: null, user: null }); },
  hydrate: async () => {
    const token = await secureStorage.get('token');
    if (token) {
      try { const user = await api.get<User>('/auth/me'); set({ token, user }); }
      catch { await secureStorage.delete('token'); }
    }
  },
}));
```

## RBAC — Ruoli e permessi

```typescript
export enum Role { Admin = 'admin', User = 'user', Moderator = 'moderator' }

// NestJS Guard ruoli
@Injectable()
export class RolesGuard implements CanActivate {
  constructor(private reflector: Reflector) {}
  canActivate(ctx: ExecutionContext): boolean {
    const required = this.reflector.getAllAndOverride<Role[]>('roles', [ctx.getHandler(), ctx.getClass()]);
    if (!required) return true;
    const { user } = ctx.switchToHttp().getRequest();
    return required.some(role => user.roles?.includes(role));
  }
}

// Uso nel controller
@Roles(Role.Admin)
@UseGuards(JwtAuthGuard, RolesGuard)
@Delete(':id')
async deleteUser(@Param('id') id: string) { ... }
```
