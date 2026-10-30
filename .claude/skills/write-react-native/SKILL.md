---
name: write-react-native
description: Writes production React Native and Expo code matching the project conventions. Use when creating or editing screens, Expo Router routes, hooks, Zustand stores, StyleSheet, or TypeScript/TSX in a React Native project.
---
# Write React Native code

Wrapper procedurale. Non copiare le regole qui: leggi i moduli.

## Prima di scrivere

1. Segui `precise-code`.
2. Read `.claude/consoleclaude/stacks/react-native.md` — sezione **Obbligatorie**.
3. Read `.claude/consoleclaude/snippets/react-native-patterns.md` — Zustand, React Query, SecureStore.
4. Leggi 1–2 file nello stesso route group o cartella hook.
5. Serve il codice per esteso di una sezione che il reference copre → Read `.claude/consoleclaude/stacks/react-native-reference.md` (solo allora).

## Checklist (puntatori, non duplicati)

Applica le **Obbligatorie** del modulo stack: TypeScript strict, niente logica negli screen, `StyleSheet.create()`, `FlatList` per liste lunghe, niente segreti in `EXPO_PUBLIC_*`, parametri dei deep link validati.
