# Angular — Regole

> **Revisione doc:** 2026-10

## Obbligatorie
- TypeScript strict — nessun `any`, nessun `!` senza commento
- Standalone components (è il default: `standalone: true` è superfluo) — niente `NgModule` per nuovi componenti
- Signals per state reattivo locale
- `inject()` al posto di constructor injection
- `OnPush` su tutti i componenti: dalla 22 è il default (`Default` si chiama `Eager`), prima va dichiarato
- Zoneless (default dalla 21): niente `zone.js` nei nuovi progetti; il rendering parte quando cambia un signal
- Template: `@if`, `@for`, `@switch` (sintassi Angular 17+) — no `*ngIf`, `*ngFor`
- Niente logica complessa nel template → computed signals o metodi
- Nomi file: `kebab-case.component.ts`, `kebab-case.service.ts`
- Niente `subscribe()` senza scadenza: `toSignal()`, `async` pipe o `takeUntilDestroyed()`
- Niente `bypassSecurityTrust*` con dati dell'utente, e niente `nativeElement.innerHTML` né `Renderer2.setProperty(el, 'innerHTML', …)`: il binding `[innerHTML]` passa dal sanitizer, quelle scritture dirette no

## Dipendenze core
Angular 22 (giugno 2026) · TypeScript strict · RxJS · Signal Forms (`@angular/forms/signals`, stabili dalla 22) · Vitest (test runner di default dalla 21)

## Struttura
```
src/app/
  core/
    services/         → Singleton (auth, http interceptors)
    guards/
    interceptors/
  shared/
    components/       → Riutilizzabili
    pipes/
    directives/
  features/
    pages/
      components/
      services/
      models/
      pages.routes.ts → Lazy loading
```

## Pattern chiave
- **Component standalone**: `@Component({ imports: [...] })` (+ `changeDetection: OnPush` prima della 22)
- **Signals**: `signal()`, `computed()`, `effect()` per state locale; dati async con `resource()`/`rxResource()`/`httpResource()` (stabili dalla 22)
- **HTTP**: `inject(HttpClient)` nei service con `@Injectable({ providedIn: 'root' })` (dalla 22 anche `@Service()`, con `injectAsync()` per la DI lazy)
- **Interceptors**: `HttpInterceptorFn` con `inject(AuthService)` per token
- **Form**: nuovi form con Signal Forms (`form()` su un modello a signal); Reactive Forms (`FormGroup` + `FormControl` con `nonNullable: true`) per il codice esistente
- **Routing**: `loadChildren: () => import(...)` per lazy loading

## Snippets → `.claude/consoleclaude/snippets/angular-patterns.md`
## Reference → `.claude/consoleclaude/stacks/angular-reference.md`
