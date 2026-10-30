---
description: "Verifica convenzioni React Native"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /react-native-check — Verifica convenzioni React Native

## Input
File corrente. `.claude/consoleclaude/stacks/react-native.md`, `.claude/consoleclaude/snippets/react-native-patterns.md`, `.claude/consoleclaude/snippets/style-patterns-react-native.md`, `@.claude/memory/conventions.md`. Context7 (se disponibile) per Expo/npm.

## Regole
- Checklist: Screen (StyleSheet.create, useThemeColors, FlatList), Data Fetching (React Query, invalidateQueries), Store Zustand (persist solo se serve, SecureStore), Navigazione (file-based), Form (react-hook-form + zod)
- Performance: useCallback, memo, keyExtractor con ID stabile
- ✅/⚠️/❌ per criterio

## Output
Checklist per tipo, punteggio X/Y
