---
description: "Verifica convenzioni NestJS"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /nestjs-check — Verifica convenzioni NestJS

## Input
File corrente. `.claude/consoleclaude/stacks/nestjs.md`, `.claude/consoleclaude/snippets/nestjs-patterns.md`, `@.claude/memory/conventions.md`. Context7 (se disponibile) per i pacchetti `@nestjs/*` e npm.

## Regole
- Checklist: Controller (no business, guards, ParseUUIDPipe), Service (inject repository, HttpException), DTO (class-validator, `@Exclude`), Entity (UUID, `@Index`, `@CreateDateColumn`), Module (TypeOrmModule.forFeature), Sicurezza (ValidationPipe globale, CORS)
- ✅/⚠️/❌ per criterio

## Output
Checklist per tipo, punteggio X/Y
