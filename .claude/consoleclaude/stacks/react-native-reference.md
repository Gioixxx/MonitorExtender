# React Native + Expo — Reference
> **Revisione doc:** 2026-10

> Contiene la struttura modulare e il codice di una screen con React Query e della persistenza del token con SecureStore, più le pratiche su deep link, area sicura, rete assente, liste e aggiornamenti EAS.

## Struttura modulare

```text
src/
  modules/
    users/
      screens/
      components/
      store/
      api/
```

## Screen con React Query

```typescript
export const UsersScreen = () => {
  const usersQuery = useQuery({
    queryKey: ['users'],
    queryFn: () => api.get<UserDto[]>('/users').then((r) => r.data),
  });

  if (usersQuery.isLoading) return <ActivityIndicator />;
  if (usersQuery.isError) return <Text>Errore caricamento utenti</Text>;

  return (
    <FlatList
      data={usersQuery.data}
      keyExtractor={(item) => item.id}
      renderItem={({ item }) => <Text>{item.fullName}</Text>}
    />
  );
};
```

## Persist token

```typescript
await SecureStore.setItemAsync('accessToken', token);
const restored = await SecureStore.getItemAsync('accessToken');
```

## Altre pratiche

- **Deep link come input non fidato.** Un link che apre l'app (`miaapp://ordine/42?redirect=...`) lo può costruire chiunque. I parametri si validano (tipo, formato, lista di valori ammessi) prima di navigare o di chiamare l'API, e un `redirect` verso un indirizzo esterno non si segue. Un link verso una schermata protetta passa comunque dal controllo di accesso.
- **Area sicura e tastiera.** Il contenuto sta dentro `SafeAreaView` di `react-native-safe-area-context` (notch e barre di sistema); i form stanno in `KeyboardAvoidingView` (`behavior="padding"` su iOS) con scorrimento, così il campo attivo non finisce sotto la tastiera. Si prova su un telefono piccolo.
- **Rete assente e errori.** Ogni query ha lo stato di errore con il pulsante «Riprova», non solo il caso felice. React Query collegato allo stato della rete (`onlineManager` con `@react-native-community/netinfo`) mette in pausa e riprende le richieste; le mutazioni che non devono perdersi si accodano.
- **Liste fluide.** `renderItem` come componente con `React.memo` e una funzione stabile (`useCallback`), `keyExtractor` stabile, `getItemLayout` se le righe hanno altezza fissa; immagini con `expo-image` (cache, dimensioni dichiarate). Per liste molto lunghe e variabili si valuta FlashList.
- **Aggiornamenti senza store.** Un aggiornamento via EAS Update porta solo JavaScript e risorse: se il codice nativo cambia (nuovo modulo, nuova versione di SDK) serve una build nuova. `runtimeVersion` lega ogni aggiornamento alla build che lo può eseguire; senza, un aggiornamento incompatibile manda in crash le app già installate.

## Vedi anche
- Snippets: `.claude/consoleclaude/snippets/react-native-patterns.md`
- Style patterns: `.claude/consoleclaude/snippets/style-patterns-react-native.md`
