---
description: "Verifica convenzioni Angular 22"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /angular-check — Verifica convenzioni Angular 22

## Input
File corrente. `.claude/consoleclaude/stacks/angular.md`, `.claude/consoleclaude/snippets/angular-patterns.md`, `.claude/consoleclaude/snippets/style-patterns-angular.md`, `@.claude/memory/conventions.md`. Context7 (se disponibile) per npm.

## Regole
- Checklist: Componente (standalone, OnPush — default dalla 22, inject(), signals, `@if`/`@for`), Form (Signal Forms nei nuovi), Service (providedIn root, Observable), Guard (CanActivateFn), Interceptor (HttpInterceptorFn), Route (lazy loading)
- Naming: kebab-case file, selector app-prefix
- ✅/⚠️/❌ per criterio

## Output
Checklist per tipo, punteggio X/Y
