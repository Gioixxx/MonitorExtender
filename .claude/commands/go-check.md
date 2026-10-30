---
description: "Verifica convenzioni Go"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /go-check — Verifica convenzioni Go

## Input
Codice selezionato o progetto. `.claude/consoleclaude/stacks/go.md`, `.claude/consoleclaude/snippets/go-patterns.md`, `@.claude/memory/conventions.md`. Context7 (se disponibile) per API.

## Regole
- Checklist: Struttura (cmd/, internal/, pkg/), Naming (PascalCase exported, receiver breve, Err prefisso), Error handling (wrap con %w, no panic), Context (primo parametro, no Background), Interfacce (nel consumer, piccole), Concorrenza (goroutine chiuse, errgroup), HTTP (handler delegata, errori mappati)
- `gofmt`, `go vet` passano
- ✅/⚠️/❌ per categoria

## Output
Problema + file/riga + fix, riepilogo per categoria, valutazione (OK/da rivedere/critico)
