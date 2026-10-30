# AI Patterns — FastAPI / Python

> **Compressione:** esempi → signature; le catene con → sono pseudo-codice da espandere. Non ha un reference con l'esempio completo: `.claude/consoleclaude/stacks/ai-integration.md` (se presente) ha principi e tabelle (provider, API Claude, use case), ma nessun esempio SDK.

## Setup

```bash
pip install anthropic  # SDK ufficiale; per OpenAI: pip install openai
# .env: ANTHROPIC_API_KEY=sk-ant-...  (mai hardcoded; il client la legge dall'ambiente)
```

## Client singleton

```python
# Singleton AsyncAnthropic
_client: AsyncAnthropic | None = None
get_ai_client() → AsyncAnthropic
  → if _client is None: _client = AsyncAnthropic()   # credenziali dall'ambiente
  → return _client

DEFAULT_MODEL = "claude-sonnet-5-5"
FAST_MODEL = "claude-haiku-4-5"
```

Niente `temperature`/`top_p`/`top_k`: sui modelli 5.x un valore non di default dà 400.

## Service AI base

```python
SYSTEM_PROMPT = """..."""  # costante separata

complete(user_message, max_tokens=1024) → str
  → client = get_ai_client()
  → message = await client.messages.create(model=DEFAULT_MODEL, max_tokens, system=SYSTEM_PROMPT, messages=[user])
  → if message.stop_reason == "refusal": log + risposta neutra
  → log(Ms, usage.input_tokens, usage.output_tokens, usage.cache_read_input_tokens)
  → return "".join(b.text for b in message.content if b.type == "text")
```

Quando: chiamate LLM async.
- System prompt mai inline, sempre costante
- `content` è una lista di blocchi: filtra per `type`, non indicizzare `content[0]`
- Profondità: `output_config={"effort": "low"}` per task semplici (default `high`, `medium` su Opus 5.5)

## Streaming SSE

```python
@router.get("/stream")
stream_response(message: str) → StreamingResponse
  → async with client.messages.stream(model, max_tokens, system=SYSTEM_PROMPT, messages=[user]) as stream
    → async for text in stream.text_stream: yield f"data: {text}\n\n"
  → yield "data: [DONE]\n\n"
```

Quando: output lunghi verso client browser.
- Formato SSE: `data: {chunk}\n\n`
- Serve solo il testo finale? `await stream.get_final_message()`

## Structured Output (Pydantic nativo)

```python
class ExtractedData(BaseModel):
  category: str
  confidence: float = Field(ge=0, le=1)
  keywords: list[str]

extract(text) → ExtractedData
  → response = await client.messages.parse(model, max_tokens, messages=[user], output_format=ExtractedData)
  → return response.parsed_output   # istanza Pydantic già validata
```

Quando: estrazione dati tipizzati e validati.
- Schema stretto al posto di `temperature=0` per il determinismo
- Controlla `stop_reason` (`refusal`, `max_tokens`) prima di usare `parsed_output`
- Nessuna libreria aggiuntiva (Instructor non serve)

## Tool Use (tool runner)

```python
@beta_async_tool
async def search_users(query: str) -> str:
  """Cerca utenti per nome."""   # la docstring diventa la description per l'LLM
  → ...

chat_with_tools(user_message) → str
  → runner = client.beta.messages.tool_runner(model, max_tokens, tools=[search_users], messages=[user])
  → async for message in runner: ...
  → return testo dell'ultimo messaggio
```

Quando: agente con accesso a funzioni esterne.
- Il tool runner (beta) esegue il loop; più `tool_result` vanno in un solo messaggio
- Loop a mano solo se serve controllo totale: continua finché `stop_reason == "tool_use"`
- `tool_choice` forzato (`any`/`tool`) dà 400 su Fable 5.1, Opus 5.5, Sonnet 5.5

## Prompt Caching

```python
await client.messages.create(..., cache_control={"type": "ephemeral"}, system=SYSTEM_PROMPT, ...)
// Top-level: cacha l'ultimo blocco cacheabile. Lettura ≈ 0,1× (0,05× su Opus 5.5)
// Prefisso minimo 512–4096 token a seconda del modello; verifica usage.cache_read_input_tokens > 0
```

## Integrazione Service Layer

```python
summarize(document_text) → str
  → if empty: raise ValueError
  → text = document_text[:10_000] + "..." if len > 10_000 else document_text
  → return complete(f"Riassumi:\n\n{text}")

@router.post("/{document_id}/summary")
  → doc = service.get_by_id(db, id) → 404 if not found
  → return {"summary": await summarize(doc.content)}
```

## Errori e retry

```python
AsyncAnthropic(max_retries=3)   # l'SDK ritenta 408/409/429/5xx e gli errori di rete (default 2): niente backoff a mano
complete_safe(user_message) → str
  → try: return await complete(user_message)
  → except RateLimitError: 503 + Retry-After
  → except APIStatusError as e: log(e.status_code, request_id) + errore gestito
  → except APIConnectionError: errore gestito
```

Quando: resilienza a rate limit e errori server.
- Cattura dalla classe più specifica alla più generica
- Mai ritentare 4xx a mano (tranne 429, già gestito dall'SDK)
