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

## Configuration (TBD)

Exact keys depend on your Foundry project setup. Document in App Configuration when known, for example:

| Key | Purpose |
|-----|---------|
| `Agent:Endpoint` | Base URL for chat completions |
| `Agent:DeploymentName` or `Agent:Model` | Model deployment |
| `Agent:ApiKey` or Azure AD | Authentication (prefer managed identity / Entra in Azure) |
| `Agent:TimeoutSeconds` | HTTP timeout |

Store secrets in Key Vault; never in git. Align with [ARCHITECTURE.md](ARCHITECTURE.md).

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

## Interface sketch (implementation phase)

```csharp
// Illustrative — not in codebase yet
public interface IAgentClient
{
    Task<AgentReply> GetReplyAsync(
        Subscriber subscriber,
        Conversation conversation,
        IReadOnlyList<Message> recentMessages,
        string inboundBody,
        CancellationToken cancellationToken);
}
```

Unit-test with a fake `IAgentClient` before wiring live Foundry calls in the webhook handler.