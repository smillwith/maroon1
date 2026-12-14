# Agent (Azure Foundry)

In **maroon1**, **Agent** means an application-layer client that chats with a **prompt agent** in **Microsoft Foundry** via the [Foundry Projects SDK](https://learn.microsoft.com/en-us/azure/foundry/agents/quickstarts/prompt-agent?tabs=csharp) (`Azure.AI.Projects`, `Azure.AI.Extensions.OpenAI`). The MVP test path uses the quickstart’s **Chat with the agent** pattern: create a project **conversation**, call `CreateResponse` through a `ProjectResponsesClient` scoped to the agent—**no** subscriber/SQL context in this phase.

End-to-end flow: [CHAT.md](CHAT.md). Message history: [DATA-MODEL.md](DATA-MODEL.md).

## Responsibilities

| Responsibility | Owner |
|----------------|--------|
| Twilio trust boundary, webhooks, SMS send | `api/` Minimal API |
| Load Subscriber + recent `Messages` from SQL | Dapper repositories |
| Build chat messages (system + history + latest user text) | Planned `IAgentClient` |
| Call Foundry agent (Projects / Responses API) | `IAgentConversationClient` (test path today) |
| Log outbound `Message` and send SMS | Webhook pipeline |

## Configuration

App Configuration section **`Agent`**. Placeholders **`TBD`** mean the integration is not active until you replace them.

| Key | Purpose |
|-----|---------|
| `Agent:ProjectEndpoint` | Project URL for `AIProjectClient`. Shape: `https://{resource}.services.ai.azure.com/api/projects/{project_name}` — e.g. `https://foundry-chat-staging.services.ai.azure.com/api/projects/rg-maroon1-staging-proj` (confirm in the Foundry portal). |
| `Agent:AgentName` | Agent **name** in the portal (not a legacy Assistants `assistant_id`). |
| `Agent:ServiceHost` | Legacy alias for `ProjectEndpoint` if only the old key is set. |
| `Agent:AgentId` | Legacy alias for `AgentName` if only the old key is set. |
| `Agent:TimeoutSeconds` | Per-request timeout (default `120`). |

Authentication uses **Entra** via `DefaultAzureCredential` (local `az login`, managed identity on the function). Grant the function identity **Azure AI User** on the Foundry account. Store secrets in Key Vault; never in git. Align with [ARCHITECTURE.md](ARCHITECTURE.md).

Reference: [Quickstart: Create a prompt agent (C# — Chat with the agent)](https://learn.microsoft.com/en-us/azure/foundry/agents/quickstarts/prompt-agent?tabs=csharp).

## Test endpoint (staging function)

`POST /api/agent/test` on **func-maroon1-stg** exercises the client before the SMS webhook pipeline uses it.

**Request:** `Content-Type: application/json`

```json
{ "question": "What is maroon1?" }
```

**Success (200):** creates a new Foundry **conversation**, sends `question` to the configured agent, and returns:

```json
{
  "answer": "...",
  "conversationId": "...",
  "responseId": "...",
  "responseStatus": "Completed"
}
```

**Errors:** `503` when `Agent:ProjectEndpoint` / `Agent:AgentName` are still `TBD`; `502` when Foundry returns an error or the response is empty.

Implementation: [`lib/Maroon1.Agent`](../lib/Maroon1.Agent/) — `FoundryAgentConversationClient` mirrors the quickstart’s `CreateProjectConversation` + `GetProjectResponsesClientForAgent` + `CreateResponseAsync` flow.

## Errors and Subscriber experience

| Scenario | Direction |
|----------|-----------|
| Foundry timeout or 5xx | Log; optional short SMS fallback (“Sorry, please try again.”)—copy TBD |
| Empty or blocked model output | Log; fallback or silence—TBD |
| Inbound pipeline failure before Agent | Twilio may retry; idempotency via `MessageSid` |

## Logging and privacy

- Log correlation ids, Subscriber id, Conversation id, latency—not full message bodies in production unless required (policy TBD).
- Agent request/response archival in **Blob** is a later option. MVP writes **every** attempt (including errors and blocked/empty replies) to SQL `AgentRequestLogs`. `Messages` / `Conversations` receive only **accepted** Subscriber text and accepted assistant replies ([DATA-MODEL.md](DATA-MODEL.md)).

## Future: context and tools

- **Phase 3+ SMS:** Reuse or create `ProjectConversation` per Subscriber `Conversation` and pass SQL message history via conversation items or `CreateResponseOptions` (not implemented yet).
- **Foundry tools / orchestration:** Same SDK; boundaries in [ARCHITECTURE.md](ARCHITECTURE.md#microsoft-foundry-planned).

## Client in repo

| Type | Location |
|------|----------|
| `IAgentConversationClient` | [`lib/Maroon1.Agent`](../lib/Maroon1.Agent/) — single question on a **new** Foundry conversation (MVP test path). |
| SMS pipeline (planned) | Richer `IAgentClient` with Subscriber + SQL message history per [DATA-MODEL.md](DATA-MODEL.md). |

Unit-test with a fake client before wiring live Foundry calls in the Twilio webhook handler.