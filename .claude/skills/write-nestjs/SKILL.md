---
name: write-nestjs
description: Writes production NestJS TypeScript code matching the project conventions. Use when creating or editing modules, controllers, services, DTOs, guards, entities, or TypeScript files in a NestJS project.
---
# Write NestJS code

Wrapper procedurale. Non copiare le regole qui: leggi i moduli.

## Prima di scrivere

1. Segui `precise-code`.
2. Read `.claude/consoleclaude/stacks/nestjs.md` — sezione **Obbligatorie**.
3. Read `.claude/consoleclaude/snippets/nestjs-patterns.md` — Module, Entity, DTO, Service, Guard.
4. Leggi 1–2 file nello stesso feature module.
5. Serve il codice per esteso di una sezione che il reference copre → Read `.claude/consoleclaude/stacks/nestjs-reference.md` (solo allora).

## Checklist (puntatori, non duplicati)

Applica le **Obbligatorie** del modulo stack: un modulo per feature, business logic nel Service, `class-validator` sui DTO, ValidationPipe globale, niente `any`, config via `@nestjs/config`, `helmet`, CORS con origini elencate e throttler sull'autenticazione.
