# Template Angular 22

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Esempi completi solo per alcune sezioni, in `.claude/consoleclaude/stacks/angular-reference.md`.

## Standalone Component con Signals

```typescript
@Component({
  // standalone e OnPush sono il default dalla 22 (prima: changeDetection: OnPush)
  template: `@if (loading()) {...} @else { @for (user of users(); track user.id) {...} }`
})
export class UserListComponent implements OnInit {
  private userService = inject(UserService)
  users = signal<UserDto[]>([])
  loading = signal(false)
  error = signal<string | null>(null)
  count = computed(() => this.users().length)

  ngOnInit() → loadUsers()
  loadUsers() → loading.set(true) → userService.getAll().subscribe({ next: users.set, error: error.set, complete: () => loading.set(false) })
}
```

Quando: liste dati con stato reattivo.
- `OnPush` con Signals (default dalla 22)
- `computed()` per valori derivati

## Component con Input/Output

```typescript
@Component({ template: `...` })
export class UserCardComponent {
  user = input.required<UserDto>()
  delete = output<string>()
}
```

Quando: componenti figli riutilizzabili.
- `input.required()` e `output()` sostituiscono `@Input`/`@Output`

## Injectable Service

```typescript
@Injectable({ providedIn: 'root' })
export class UserService {
  private http = inject(HttpClient)
  private baseUrl = `${environment.apiUrl}/api/v1/users`

  getAll(): Observable<UserDto[]> → http.get(baseUrl)
  getById(id): Observable<UserDto> → http.get(`${baseUrl}/${id}`)
  create(req): Observable<UserDto> → http.post(baseUrl, req)
  delete(id): Observable<void> → http.delete(`${baseUrl}/${id}`)
}
```

Quando: accesso API REST.
- `inject()` al posto di constructor DI

## HttpInterceptor

```typescript
export const authInterceptor: HttpInterceptorFn = (req, next) =>
  → token = inject(AuthService).getToken()
  → authReq = token ? req.clone({ headers: req.headers.set('Authorization', `Bearer ${token}`) }) : req
  → return next(authReq).pipe(catchError(err) → if 401: logout() + navigate('/login') → throwError(err))

// Registrazione: provideHttpClient(withInterceptors([authInterceptor]))
```

Quando: auth token + gestione 401 globale.

## Guard

```typescript
export const authGuard: CanActivateFn = () =>
  → inject(AuthService).isAuthenticated() ? true : inject(Router).createUrlTree(['/login'])
```

Quando: protezione route autenticate.

## Signal Form (nuovi form, stabili dalla 22)

```typescript
// import da '@angular/forms/signals'
model = signal({ name: '', email: '' })
form = form(this.model, path → { required(path.name); required(path.email); email(path.email) })
// template: direttiva di binding del campo (`FormField`) su ogni input → form.name, form.email
onSubmit() → if form().valid(): submitted.emit(this.model())
```

Quando: form nuovi; il modello è un signal, niente `ControlValueAccessor`.
- I nomi di validatori e direttiva sono quelli di `@angular/forms/signals`: controllali sulla versione installata

## Reactive Form (codice esistente)

```typescript
@Component({ imports: [ReactiveFormsModule], template: `<form [formGroup]="form" (ngSubmit)="onSubmit()">...` })
export class CreateUserFormComponent {
  submitted = output<CreateUserRequest>()
  form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] })
  })
  onSubmit() → if valid: submitted.emit(form.getRawValue())
}
```

Quando: form con validazione.
- `nonNullable: true` per evitare `null` nei valori

## Routing

```typescript
// app.routes.ts
routes: Routes = [
  { path: 'login', loadComponent: () => import('...').then(m => m.LoginComponent) },
  { path: 'users', canActivate: [authGuard], loadChildren: () => import('...').then(m => m.USERS_ROUTES) },
  { path: '', redirectTo: 'users', pathMatch: 'full' },
]

// users.routes.ts
USERS_ROUTES: Routes = [
  { path: '', loadComponent: () => import('...').then(m => m.UserListComponent) },
  { path: ':id', loadComponent: () => import('...').then(m => m.UserDetailComponent) },
]
```

Quando: routing modulare con lazy loading.
- `loadComponent` / `loadChildren` per code splitting
