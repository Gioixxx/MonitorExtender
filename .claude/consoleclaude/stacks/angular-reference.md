# Angular — Reference
> **Revisione doc:** 2026-10

> Contiene l'albero di una feature e il codice di un component standalone con Signals, di un guard e di un interceptor function-based, più le pratiche su subscribe, HTML dell'utente, `@defer`, rendering sul server e test.

## Struttura feature consigliata

```text
src/app/features/users/
  components/
  pages/
  services/
  models/
  users.routes.ts
```

## Component standalone con Signals

```typescript
// Dalla 22: standalone e OnPush sono il default; CommonModule non serve con @if/@for.
// Prima della 22 aggiungi `changeDetection: ChangeDetectionStrategy.OnPush`.
@Component({
  selector: 'app-users-page',
  template: `
    <section>
      <h1>Utenti</h1>
      @if (loading()) { <p>Caricamento...</p> }
      @else {
        <ul>
          @for (item of users(); track item.id) {
            <li>{{ item.name }}</li>
          }
        </ul>
      }
    </section>
  `,
})
export class UsersPageComponent {
  private readonly api = inject(UsersApiService);
  readonly loading = signal(true);
  readonly users = signal<readonly UserDto[]>([]);

  async ngOnInit(): Promise<void> {
    this.users.set(await this.api.getAll());
    this.loading.set(false);
  }
}
```

## Guard function-based

```typescript
export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  return auth.isLoggedIn() ? true : router.parseUrl('/login');
};
```

## Interceptor function-based

```typescript
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const token = inject(AuthService).getAccessToken();
  const request = token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;
  return next(request);
};
```

## Altre pratiche

- **Subscribe con scadenza.** Un `subscribe()` manuale resta vivo oltre il componente e perde memoria. Per i flussi RxJS usa `toSignal()` o l'`async` pipe; se serve un `subscribe`, `pipe(takeUntilDestroyed())` (nel costruttore o con `DestroyRef`).
  ```typescript
  readonly query = new FormControl('', { nonNullable: true });
  constructor() {
    this.query.valueChanges.pipe(debounceTime(300), takeUntilDestroyed()).subscribe((q) => this.search(q));
  }
  ```
- **HTML dell'utente.** Il sanitizer di Angular è la difesa da XSS. Il binding `[innerHTML]` è sicuro per costruzione: il sanitizer toglie ciò che è pericoloso (ed è lecito mostrare così testo che arriva dall'utente). Vanno evitati `bypassSecurityTrustHtml`, `bypassSecurityTrustUrl` e simili con testo che arriva dall'utente o dalla rete, e le scritture che saltano il sanitizer: `nativeElement.innerHTML`, `outerHTML`, `insertAdjacentHTML` e `Renderer2.setProperty(el, 'innerHTML', …)`. Se un caso richiede HTML fidato, si sanifica prima con una libreria apposita e si annota il perché; chi usa `bypassSecurityTrust*` abilita anche la policy Trusted Types `angular#unsafe-bypass`.
- **`@defer` per le parti pesanti.** Grafici, editor e blocchi sotto la piega si caricano a richiesta: `@defer (on viewport) { <app-chart /> } @placeholder { <div class="skeleton"></div> }`. Riduce il bundle iniziale senza un `loadComponent` a mano.
- **Rendering sul server e idratazione.** Il codice che usa `window`, `document` o `localStorage` non gira sul server: va dentro `afterNextRender()` o dietro `isPlatformBrowser(inject(PLATFORM_ID))`. Un accesso diretto rompe il rendering lato server o la corrispondenza fra server e browser all'idratazione.
- **Test del comportamento.** `TestBed` con il componente vero e i soli servizi di confine sostituiti; gli input si impostano con `fixture.componentRef.setInput('nome', valore)` e si attende `await fixture.whenStable()`. Per i controlli di Angular Material si usano gli harness, non i selettori CSS interni.

## Vedi anche
- Snippets: `.claude/consoleclaude/snippets/angular-patterns.md`
- Workflow testing: `.claude/consoleclaude/workflows/testing.md`
