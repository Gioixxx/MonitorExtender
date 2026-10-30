# Template Stili React Native + Expo

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Non ha un reference con l'esempio completo: `.claude/consoleclaude/stacks/style-system.md` dà solo token e convenzioni.

## Colors.ts

```typescript
const primitives = { blue500: '#3B82F6', blue700: '#1D4ED8', gray50: '#F9FAFB', gray100: '#F3F4F6', gray500: '#6B7280', gray900: '#111827', slate800: '#1E293B', slate900: '#0F172A', red500: '#EF4444', green500: '#22C55E', white: '#FFFFFF', black: '#000000' } as const

export const Colors = {
  light:  { primary: blue500, primaryHover: blue700, background: white, surface: gray50, card: white, border: gray100, text: gray900, textMuted: gray500, error: red500, success: green500, tabBarActive: blue500, tabBarInactive: gray500 },
  dark:   { primary: blue500, primaryHover: blue700, background: slate900, surface: slate800, card: '#1E293B', border: '#334155', text: white, textMuted: gray500, error: red500, success: green500, tabBarActive: blue500, tabBarInactive: gray500 },
} as const

export type ColorScheme = typeof Colors.light
```

Quando: palette light/dark completa.
- Primitivi → semantici (light/dark)

## Layout.ts

```typescript
export const Layout = {
  space:    { 1: 4, 2: 8, 3: 12, 4: 16, 5: 20, 6: 24, 8: 32, 10: 40, 12: 48 },
  fontSize: { xs: 12, sm: 14, md: 16, lg: 18, xl: 20, '2xl': 24, '3xl': 30 },
  fontWeight: { regular: '400', medium: '500', semibold: '600', bold: '700' },
  radius:   { sm: 4, md: 8, lg: 12, xl: 16, full: 9999 },
  shadow: {
    sm: { shadowColor: '#000', shadowOffset: { w:0, h:1 }, shadowOpacity: 0.05, shadowRadius: 2, elevation: 1 },
    md: { shadowColor: '#000', shadowOffset: { w:0, h:4 }, shadowOpacity: 0.07, shadowRadius: 6, elevation: 3 },
    lg: { shadowColor: '#000', shadowOffset: { w:0, h:10 }, shadowOpacity: 0.1, shadowRadius: 15, elevation: 6 },
  },
} as const
```

Quando: spacing, tipografia, radius, shadow.
- Multipli di 4 per spacing, mai numeri magici

## Hook useThemeColors

```typescript
export function useThemeColors(): ColorScheme
  → scheme = useColorScheme()
  → return Colors[scheme ?? 'light']

// Uso:
const colors = useThemeColors()
const styles = StyleSheet.create({
  card: { backgroundColor: colors.card, borderColor: colors.border, borderWidth: 1, borderRadius: Layout.radius.md, padding: Layout.space[4], ...Layout.shadow.sm },
  name: { fontSize: Layout.fontSize.md, fontWeight: Layout.fontWeight.semibold, color: colors.text },
})
```

Quando: accesso colori nel componente.
- Unico modo per accedere ai colori — mai `Colors.light` diretto

## StyleSheet — Statici vs Dinamici

```typescript
// Statici — fuori componente, creati una volta
const staticStyles = StyleSheet.create({ flex1: { flex: 1 }, row: { flexDirection: 'row', alignItems: 'center' } })

// Dinamici — dentro componente (dipendono dal tema)
const colors = useThemeColors()
const styles = StyleSheet.create({ container: { flex: 1, backgroundColor: colors.background, padding: Layout.space[4] } })

// Merge: <View style={[staticStyles.flex1, styles.container]} />
```

## Platform-specific

```typescript
header: {
  paddingTop: Platform.select({ ios: 16, android: 8, default: 12 }),
  ...Platform.select({
    ios: { shadowColor: '#000', shadowOffset: { w:0, h:2 }, shadowOpacity: 0.1, shadowRadius: 4 },
    android: { elevation: 4 },
  }),
}
```

Quando: differenze genuine iOS vs Android.
- Solo per piattaforma, non per workaround

## Tab Bar con tema

```typescript
export default function TabLayout()
  → colors = useThemeColors()
  → <Tabs screenOptions={{
      tabBarActiveTintColor: colors.tabBarActive,
      tabBarInactiveTintColor: colors.tabBarInactive,
      tabBarStyle: { backgroundColor: colors.surface, borderTopColor: colors.border },
      headerStyle: { backgroundColor: colors.surface },
      headerTintColor: colors.text,
    }}>
    <Tabs.Screen name="index" options={{ title: 'Home' }} />
    <Tabs.Screen name="profile" options={{ title: 'Profilo' }} />
  </Tabs>
```

## Regole generali

- `StyleSheet.create()` sempre — mai oggetti inline ripetuti
- Statici fuori componente, dinamici (tema) dentro
- `useThemeColors()` unico accesso colori — mai `Colors.light` diretto
- Shadow: sempre iOS + Android (`elevation`)
- `Platform.select` solo per differenze genuine
- Spacing: solo `Layout.space` — mai numeri magici
- Tema segue system preference via `useColorScheme()`
