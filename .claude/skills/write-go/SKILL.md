---
name: write-go
description: Writes production Go service and CLI code matching the project conventions. Use when creating or editing handlers, services, repositories, middleware, or .go files in a Go project.
---
# Write Go code

Wrapper procedurale. Non copiare le regole qui: leggi i moduli.

## Prima di scrivere

1. Segui `precise-code`.
2. Read `.claude/consoleclaude/stacks/go.md` — sezione **Obbligatorie**.
3. Read `.claude/consoleclaude/snippets/go-patterns.md` — Handler, Service, Repository, Middleware.
4. Leggi 1–2 file `.go` nello stesso package.
5. Serve il codice per esteso di una sezione che il reference copre → Read `.claude/consoleclaude/stacks/go-reference.md` (solo allora).

## Checklist (puntatori, non duplicati)

Applica le **Obbligatorie** del modulo stack: `internal/` vs `pkg/`, errori espliciti, `context.Context` primo parametro, interfacce piccole dove si usano, niente `ctx` in struct, ogni goroutine con una condizione di uscita, `go test -race` verde.
