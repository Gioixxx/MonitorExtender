# Template React Native + Expo

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Esempi completi solo per alcune sezioni, in `.claude/consoleclaude/stacks/react-native-reference.md`.

## Zustand Store

```typescript
type UserStore = { user: User | null; token: string | null; setUser(user, token): void; logout(): void }

export const useUserStore = create<UserStore>()(
  persist(
    (set) => ({ user: null, token: null, setUser: (u, t) => set({ user: u, token: t }), logout: () => set({ user: null, token: null }) }),
    { name: 'user-storage', storage: createJSONStorage(() => AsyncStorage) }
  )
)
```

Quando: stato globale client con persistenza.
- `persist` + `AsyncStorage` per non sensibili
- `SecureStore` per token e dati sensibili

## React Query

```typescript
// Query
useUsers() → useQuery({ queryKey: ['users'], queryFn: () => api.get<User[]>('/users') })

// Mutation
useCreateUser()
  → queryClient = useQueryClient()
  → useMutation({ mutationFn: (data) => api.post<User>('/users', data), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['users'] }) })
```

Quando: server state con cache e invalidazione.
- Mai `useState` + `useEffect` per fetch

## API Client

```typescript
async function request<T>(method, path, body?): Promise<T>
  → token = useUserStore.getState().token
  → res = await fetch(`${BASE_URL}${path}`, { method, headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) }, body: body ? JSON.stringify(body) : undefined })
  → if !res.ok: throw Error(await res.json().catch(() => ({})))
  → return res.json()

export const api = { get: <T>(p) => request<T>('GET', p), post: <T>(p, b) => request<T>('POST', p, b), put, delete }
```

Quando: wrapper fetch centralizzato con auth.
- Accesso store fuori React: `useUserStore.getState()`

## SecureStore

```typescript
export const secureStorage = {
  set(key, value) → SecureStore.setItemAsync(key, value)
  get(key) → SecureStore.getItemAsync(key)
  delete(key) → SecureStore.deleteItemAsync(key)
}
```

Quando: token e dati sensibili.
- Mai AsyncStorage per questi

## Expo Router — Root Layout

```typescript
const queryClient = new QueryClient({ defaultOptions: { queries: { retry: 1, staleTime: 30_000 } } })

export default function RootLayout()
  → token = useUserStore(s => s.token)
  → useEffect(() => { if (!token) router.replace('/(auth)/login') }, [token])
  → return <QueryClientProvider client={queryClient}><Stack screenOptions={{ headerShown: false }} /></QueryClientProvider>
```

Quando: setup provider e auth redirect.

## Form con react-hook-form + zod

```typescript
const LoginSchema = z.object({ email: z.string().email(), password: z.string().min(8) })

export function LoginForm({ onSubmit })
  → { control, handleSubmit, formState: { errors, isSubmitting } } = useForm({ resolver: zodResolver(LoginSchema) })
  → styles = StyleSheet.create({ input: { borderColor: errors.email ? colors.error : colors.border, ... } })
  → <Controller control={control} name="email" render={({ field: { onChange, value } }) => <TextInput onChangeText={onChange} value={value} />} />
  → {errors.email && <Text style={styles.error}>{errors.email.message}</Text>}
  → <Pressable onPress={handleSubmit(onSubmit)} disabled={isSubmitting}>...</Pressable>
```

Quando: form con validazione tipizzata.
- Sempre `react-hook-form` + `zod`

## FlatList con paginazione

```typescript
export function UserListScreen()
  → { data, fetchNextPage, hasNextPage, isFetchingNextPage, refetch, isRefetching } = useInfiniteQuery({
      queryKey: ['users'],
      queryFn: ({ pageParam }) => api.get(`/users?cursor=${pageParam ?? ''}`),
      initialPageParam: '',
      getNextPageParam: (last) => last.nextCursor,
    })
  → users = data?.pages.flatMap(p => p.users) ?? []
  → <FlatList data={users} keyExtractor={item => item.id} renderItem={({ item }) => <UserCard {...item} />}
      onEndReached={() => hasNextPage && fetchNextPage()} onEndReachedThreshold={0.3}
      ListFooterComponent={isFetchingNextPage ? <ActivityIndicator /> : null}
      refreshControl={<RefreshControl refreshing={isRefetching} onRefresh={refetch} />} />
```

Quando: liste lunghe con cursor-based pagination.
- Mai `ScrollView` con `map()` per liste potenzialmente lunghe

## Regole generali

- Zustand per global state — `persist` + AsyncStorage per non sensibili, SecureStore per token
- React Query per server state — niente `useState`/`useEffect` per fetch
- `api.ts` centralizza header Auth — nessun componente tocca `fetch`
- `expo-router` per navigazione — niente React Navigation separato
- Form: sempre `react-hook-form` + `zod`
- `FlatList` per liste — mai `ScrollView` + `map()`
- Store fuori React: `useUserStore.getState()`
