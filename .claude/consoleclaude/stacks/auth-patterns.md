# Auth Patterns — JWT e RBAC
> **Revisione doc:** 2026-04

## Principio
Access token breve e stateless + refresh token revocabile nel DB. Ogni stack adatta lo stesso pattern con le proprie librerie.

## Regole
- Access token vita breve (15-60 min), stateless, non revocabile
- Refresh token vita lunga (7-30 giorni), salvato nel DB, revocabile
- Token in memoria (non localStorage/AsyncStorage) — refresh in HttpOnly cookie (web) o SecureStore (mobile)
- JWT payload minimo: solo `sub` (userId), `email`, `roles` — niente logica di business
- Ogni endpoint protetto ha il guard dichiarato esplicitamente
- Logout invalida il refresh token nel DB
- Password: sempre bcrypt con cost factor ≥ 10
- HTTPS obbligatorio in produzione
- Rate limiting su `/auth/login`: max 5 tentativi per minuto per IP
- Ruoli definiti come enum, non stringhe magic

## Per stack
| Stack | Libreria | Token Storage | Guard |
|-------|----------|---------------|-------|
| Next.js | next-auth (Auth.js v5) | Secure cookie | middleware.ts (in Next.js 16: proxy.ts) |
| NestJS | `@nestjs/jwt` + passport | HttpOnly cookie | JwtAuthGuard + RolesGuard |
| FastAPI | python-jose + passlib | HttpOnly cookie | Depends(get_current_user) |
| React Native | zustand + SecureStore | SecureStore | useAuthStore |

## Reference → `.claude/consoleclaude/stacks/auth-patterns-reference.md`
