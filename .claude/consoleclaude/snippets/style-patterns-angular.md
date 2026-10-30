# Template Stili Angular

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Non ha un reference con l'esempio completo: `.claude/consoleclaude/stacks/style-system.md` (se presente) dà solo token e convenzioni.

## Struttura

```
src/styles/
  _tokens.scss        → CSS custom properties (colori, spacing, radius)
  _typography.scss    → Scale tipografica
  _mixins.scss        → Media query, flex, truncate
  _reset.scss         → Reset minimale
  styles.scss         → Entry point (@use tutti)
```

## CSS Custom Properties

```scss
:root {
  --color-primary: #3B82F6 | --color-primary-hover: #1D4ED8
  --color-bg: #FFFFFF | --color-surface: #F9FAFB | --color-border: #F3F4F6
  --color-text: #111827 | --color-text-muted: #6B7280 | --color-error: #EF4444
  --space-1: 4px | --space-2: 8px | --space-3: 12px | --space-4: 16px | --space-6: 24px | --space-8: 32px
  --radius-sm: 4px | --radius-md: 8px | --radius-lg: 12px | --radius-full: 9999px
}

body.dark-theme {
  --color-bg: #111827 | --color-surface: #1F2937 | --color-border: #374151
  --color-text: #FFFFFF | --color-text-muted: #6B7280
}
```

Quando: design tokens light/dark.
- Solo token semantici nei componenti, mai hex diretti

## BEM

```scss
.user-card {
  background: var(--color-surface) | border: 1px solid var(--color-border) | border-radius: var(--radius-md) | padding: var(--space-4)
  &__avatar { width: 40px | height: 40px | border-radius: var(--radius-full) }
  &__name { font-weight: 600 | color: var(--color-text) }
  &__role { font-size: 14px | color: var(--color-text-muted) }
  &--highlighted { border-color: var(--color-primary) | box-shadow: 0 0 0 2px rgba(59,130,246,0.2) }
  &--disabled { opacity: 0.5 | pointer-events: none }
}
```

Quando: stili componenti con naming BEM.
- Blocco = selettore componente Angular

## ViewEncapsulation

```
Emulated (default) → USARE SEMPRE
None → solo per overlay/portals — gli stili "escono" dal componente, usare prefisso selettore
```

## Dark Mode Service

```typescript
@Injectable({ providedIn: 'root' })
class ThemeService {
  private _isDark = signal(false)
  isDark = _isDark.asReadonly()
  toggle() → _isDark.update(v => !v) → document.body.classList.toggle('dark-theme', _isDark())
  init() → if matchMedia('(prefers-color-scheme: dark)').matches → toggle()
}

// AppComponent: constructor() { inject(ThemeService).init() }
```

Quando: toggle tema light/dark con signal.
- Unico service per il tema, nessun componente controlla il tema da solo

## Angular Material Theme

```scss
@use '@angular/material' as mat
$primary-palette: mat.define-palette(mat.$blue-palette, 500)
$light-theme: mat.define-light-theme(color: (primary, accent, warn), typography: mat.define-typography-config(font-family: 'Inter'))
@include mat.all-component-themes($light-theme)

// Override singolo: .mat-mdc-button.mat-primary { --mdc-filled-button-container-color: var(--color-primary) }
```

Quando: custom theme Material.
- Override via CSS custom properties, non `::ng-deep`

## Mixin

```scss
@mixin sm  { @media (min-width: 640px)  { @content; } }
@mixin md  { @media (min-width: 768px)  { @content; } }
@mixin lg  { @media (min-width: 1024px) { @content; } }
@mixin xl  { @media (min-width: 1280px) { @content; } }
@mixin line-clamp($n) { display: -webkit-box | -webkit-line-clamp: $n | -webkit-box-orient: vertical | overflow: hidden }
@mixin flex-center { display: flex | align-items: center | justify-content: center }
```

## Regole generali

- CSS custom properties (`var(--color-*)`) nei componenti — mai hex diretti
- BEM: blocco = tag componente Angular
- `::ng-deep` deprecated — preferire override via CSS properties
- `ViewEncapsulation.None` solo con prefisso selettore obbligatorio
- Mixin solo per logica ripetuta (media query, clamp)
- Dark mode gestito esclusivamente dal `ThemeService`
