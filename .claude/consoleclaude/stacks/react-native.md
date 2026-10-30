# React Native + Expo — Regole

> **Revisione doc:** 2026-10

## Obbligatorie
- TypeScript strict — niente `any`, niente `!` assertion
- Niente logica nei componenti screen → spostala in custom hook
- `StyleSheet.create()` sempre — mai oggetti stile inline ripetuti
- `FlatList` per liste lunghe — mai `map()` dentro `ScrollView`
- `EXPO_PUBLIC_*` solo per dati pubblici — mai segreti (finiscono nel bundle)
- Testa su iOS e Android prima di considerare completo
- Custom hooks per data fetching (React Query) e state management
- I parametri di un deep link sono input non fidato: si validano prima di navigare o chiamare l'API

## Dipendenze core
Expo SDK 57 (2026-06-30: React Native 0.86, React 19.2) · Expo Router · TypeScript strict · React Query · Zustand · Expo SecureStore

Dalle ultime SDK: **New Architecture sempre attiva** dalla 55 (`newArchEnabled` non esiste più, nessun ritorno alla legacy); **Hermes v1** di default dalla 56; **Expo Router non dipende più da React Navigation** dalla 56 (migra con `npx expo-codemod sdk-56-expo-router-react-navigation-replace`); `expo/fetch` è il `fetch` globale; `@expo/vector-icons` deprecato → `@react-native-vector-icons/*`; Expo Go non è più sugli store (dev client o build di sviluppo). Minimi SDK 56+: Node ≥ 20.19.4, iOS ≥ 16.4, Xcode ≥ 26.4. `expo prebuild` rigenera `android/` e `ios/` da zero di default.

## Struttura
```
app/                    → Route file-based (Expo Router)
  (tabs)/               → Tab navigator
    _layout.tsx
    index.tsx
  (auth)/               → Route group auth
    login.tsx
  _layout.tsx           → Root con provider
  +not-found.tsx
components/
  ui/                   → Componenti base
  features/             → Componenti per feature
hooks/                  → Custom hooks (React Query)
stores/                 → Stato globale (Zustand + persist)
constants/
  Colors.ts             → Palette
  Layout.ts             → Spacing, font size
types/                  → TypeScript interfaces
lib/
  api.ts                → Fetch helpers con token
  storage.ts            → SecureStore helpers
```

## Pattern chiave
- **Root Layout**: `Stack` con `QueryClientProvider` e altri provider globali
- **Tab Layout**: `<Tabs>` con `screenOptions` e `tabBarIcon` (icone da `@react-native-vector-icons/*`)
- **Zustand Store**: `create()` + `persist()` middleware con `AsyncStorage` per auth state
- **SecureStore**: token e dati sensibili via `expo-secure-store` — mai in AsyncStorage
- **API Fetch**: `fetch()` con token dallo store → header `Authorization: Bearer` → gestione errori
- **React Query**: `useQuery` per fetch, `useMutation` + `invalidateQueries` per mutazioni
- **Platform-specific**: `Platform.OS === 'ios'` inline o file `.ios.tsx` / `.android.tsx` (Expo seleziona auto)

## Snippets → `.claude/consoleclaude/snippets/react-native-patterns.md`
## Reference → `.claude/consoleclaude/stacks/react-native-reference.md`
