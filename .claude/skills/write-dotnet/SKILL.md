---
name: write-dotnet
description: Writes production ASP.NET Core and C# code matching claude-libs Clean Architecture conventions. Use when creating or editing controllers, MediatR handlers, validators, entities, EF configurations, or .cs files in a .NET project.
---
# Write .NET code

Wrapper procedurale. Non copiare le regole qui: leggi i moduli.

## Prima di scrivere

1. Segui `precise-code`.
2. Read `.claude/libs/stacks/dotnet.md` — sezione **Obbligatorie**.
3. Read `.claude/libs/snippets/dotnet-patterns.md` — Command, Handler, Validator.
4. Leggi 1–2 file `.cs` nello stesso layer (Domain / Application / Infrastructure / API).
5. Serve un esempio completo → Read `.claude/libs/stacks/dotnet-reference.md` (solo allora).

## Checklist (puntatori, non duplicati)

Applica le **Obbligatorie** del modulo stack: 4 layer, niente business logic nei Controller, CQRS MediatR, `TenantId` dal contesto autenticato, entity senza attributi ORM, snake_case PostgreSQL.
