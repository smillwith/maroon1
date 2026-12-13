# Agent (Azure Foundry chat)

In **maroon1**, **Agent** means an application-layer client that sends **chat completion** requests to **Azure AI Foundry** (or the underlying Azure OpenAI-style endpoint exposed by your Foundry project). It is **not** a deployed Foundry “agent” with tools and threads in the MVP.

End-to-end flow: [CHAT.md](CHAT.md). Message history: [DATA-MODEL.md](DATA-MODEL.md).

## Responsibilities

| Responsibility | Owner |
|----------------|--------|
| Twilio trust boundary, webhooks, SMS send | `api/` Minimal API |
| Load Subscriber + recent `Messages` from SQL | Dapper repositories |
| Build chat messages (system + history + latest user text) | `IAgentClient` (name TBD) |
| Call Foundry / chat completions HTTP API | `IAgentClient` implementation |
| Log outbound `Message` and send SMS | Webhook pipeline |

## Request construction

1. Resolve **Conversation** and load the last *N* messages (newest first, presented in chronological order to the model)—limits TBD.
2. Add a **system** prompt (product tone, safety, “you are texting a Subscriber via SMS”).
3. Append the current inbound SMS as the latest **user** message.
4. Call the configured deployment; capture request id if returned for `Messages.AgentRequestId`.

## Configuration

App Configuration section **`Agent`** (label `staging` in deployed environments). Placeholders **`TBD`** mean the integration is not active until you replace them.

| Key | Purpose |
|-----|---------|
| `Agent:ServiceHost` | Base URL for the Foundry **threads / runs** API (no trailing slash). Example shape: `https://foundry-chat-staging.cognitiveservices.azure.com/openai/v1` — confirm against your project. |
| `Agent:AgentId` | Foundry **agent** id (Assistants wire protocol `assistant_id`). |
| `Agent:Model` | Optional per-run model override; leave `TBD` to use the agent’s configured model. |
| `Agent:Instructions` | Optional per-run system instructions override; leave `TBD` to use the agent default. |
| `Agent:ApiKey` | Optional; when empty, the function uses **Entra** (`DefaultAzureCredential`, scope `https://cognitiveservices.azure.com/.default`). |
| `Agent:TimeoutSeconds` | Run polling timeout (default `120`). |

Store secrets in Key Vault; never in git. Align with [ARCHITECTURE.md](ARCHITECTURE.md).

## Test endpoint (staging function)

`POST /api/agent/test` on **func-maroon1-stg** exercises the client before the SMS webhook pipeline uses it.

**Request:** `Content-Type: application/json`

```json
{ "question": "What is maroon1?" }
```

**Success (200):** forwards `question` to a new Foundry **conversation** (thread), runs the configured agent, and returns:

```json
{
  "answer": "...",
  "conversationId": "thread_...",
  "runId": "run_...",
  "runStatus": "completed"
}
```

**Errors:** `503` when `Agent:ServiceHost` / `Agent:AgentId` are still `TBD`; `502` when Foundry returns an error or the run does not complete.

Implementation: [`lib/Maroon1.Agent`](../lib/Maroon1.Agent/) (`IAgentConversationClient` → `POST {ServiceHost}/threads/runs` with a new thread + user message, poll run, read latest assistant message).

## Errors and Subscriber experience

| Scenario | Direction |
|----------|-----------|
| Foundry timeout or 5xx | Log; optional short SMS fallback (“Sorry, please try again.”)—copy TBD |
| Empty or blocked model output | Log; fallback or silence—TBD |
| Inbound pipeline failure before Agent | Twilio may retry; idempotency via `MessageSid` |

## Logging and privacy

- Log correlation ids, Subscriber id, Conversation id, latency—not full message bodies in production unless required (policy TBD).
- Agent request/response archival in **Blob** is a later option; MVP uses SQL `Messages` only.

## Future: Microsoft Foundry agents

Multi-step **Foundry agents** (tools, orchestration) may run behind private networking later. The API would likely remain the only Twilio-facing component; agents would receive structured events or call internal APIs. Boundaries: [ARCHITECTURE.md](ARCHITECTURE.md#microsoft-foundry-planned).

## Client in repo

| Type | Location |
|------|----------|
| `IAgentConversationClient` | [`lib/Maroon1.Agent`](../lib/Maroon1.Agent/) — ask a single question on a **new** conversation (MVP test path). |
| SMS pipeline (planned) | Richer `IAgentClient` with Subscriber + SQL message history per [DATA-MODEL.md](DATA-MODEL.md). |

Unit-test with a fake client before wiring live Foundry calls in the Twilio webhook handler.