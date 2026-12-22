---
description: "Verifica convenzioni stile"
disable-model-invocation: true
disallowed-tools: Edit Write NotebookEdit
---
# /style-check — Verifica convenzioni stile

## Input
File corrente. `.claude/consoleclaude/stacks/style-system.md` (se presente) + snippet stile per stack (Angular/Next.js/RN/WPF): `.claude/consoleclaude/snippets/style-patterns-<stack>.md` (se presente). `@.claude/memory/conventions.md`.

## Regole
- Checklist trasversale: colori token, spacing 4px, dark mode root, nomi semantici
- Angular: CSS vars, BEM, no ::ng-deep
- Next.js: cn(), Tailwind, dark: classes
- React Native: StyleSheet.create(), useThemeColors(), Layout.space
- WPF: {StaticResource}, {DynamicResource} per i brush che cambiano col tema, senza colori/dimensioni hardcoded, token semantici, BasedOn, ControlTemplate in Templates.xaml

## Output
✅/⚠️/❌ per criterio, fix suggeriti, X/Y rispettati, stato dark mode
