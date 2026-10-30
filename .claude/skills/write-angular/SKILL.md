---
name: write-angular
description: Writes production Angular standalone component code matching the project conventions. Use when creating or editing components, services, guards, interceptors, routes, or TypeScript/HTML in an Angular project.
---
# Write Angular code

Wrapper procedurale. Non copiare le regole qui: leggi i moduli.

## Prima di scrivere

1. Segui `precise-code`.
2. Read `.claude/consoleclaude/stacks/angular.md` — sezione **Obbligatorie**.
3. Read `.claude/consoleclaude/snippets/angular-patterns.md` — Component, Service, Guard.
4. Leggi 1–2 file nello stesso feature folder.
5. Serve il codice per esteso di una sezione che il reference copre → Read `.claude/consoleclaude/stacks/angular-reference.md` (solo allora).

## Checklist (puntatori, non duplicati)

Applica le **Obbligatorie** del modulo stack: TypeScript strict, standalone, signals, `inject()`, OnPush, control flow `@if`/`@for`, niente `NgModule` nuovi, niente `subscribe()` senza scadenza né HTML dell'utente non sanificato.
