# Twilio SMS integration

**Twilio-first** MVP: inbound SMS webhooks drive logging and the **Agent**; outbound replies use the Twilio REST API. Product flow: [CHAT.md](CHAT.md). Subscriber lookup: [DATA-MODEL.md](DATA-MODEL.md). Hosted on **Azure Functions** (not the Minimal API).

## Inbound webhook

| Item | Choice |
|------|--------|
| Route | `POST /api/webhook` on the Functions app (existing staging URL) |
| Content type | `application/x-www-form-urlencoded` (Twilio default) |
| Response | `200` JSON (Twilio accepts this). Invalid `X-Twilio-Signature` → `403`. |

JSON Postman bodies are still logged to `WebhookRequestLogs` and skip the SMS pipeline (`sms.skipReason: not_twilio`).

### Processing steps

1. Persist raw HTTP to `WebhookRequestLogs`.
2. If the body looks like Twilio (`MessageSid` + `From`), **validate** `X-Twilio-Signature` when `Twilio:AuthToken` is set (HMAC-SHA1 over public URL + sorted form fields).
3. **Idempotency:** duplicate `MessageSid` in `Messages` returns `200` without invoking the Agent.
4. **Resolve Subscriber** by E.164 `From`. Unknown numbers get the enroll SMS and **do not** create a `Conversations` row (web register first).
5. Persist accepted inbound `Message` (lazy conversation).
6. `AgentChatService`: reuse Foundry ids, or recap older SQL history + last 20 messages.
7. Persist accepted outbound `Message`; send SMS via Twilio Messages API. Blocked/error agent output stays on `AgentRequestLogs` only; Subscriber gets a short failure SMS that is **not** stored on `Messages`.

## Outbound SMS

- POST `https://api.twilio.com/2010-04-01/Accounts/{AccountSid}/Messages.json` (`From` or `MessagingServiceSid`).
- Configure **From** via Messaging Service Sid or a single `From` number.

## Configuration

| Setting | Purpose |
|---------|---------|
| `Twilio:AccountSid` | REST API |
| `Twilio:AuthToken` | REST + signature validation |
| `Twilio:FromNumber` or `Twilio:MessagingServiceSid` | Outbound sender |
| `Twilio:WebhookBaseUrl` | Public origin for signature validation (Functions hostname or ngrok), e.g. `https://func-maroon1-stg-….azurewebsites.net` |
| `Twilio:EnrollMessage` / `Twilio:AgentFailureMessage` | Optional copy overrides |

Secrets live in App Configuration / Key Vault; see [ARCHITECTURE.md](ARCHITECTURE.md#configuration--secrets). Local keys: [`functions/Maroon1.Functions/local.settings.json.example`](../functions/Maroon1.Functions/local.settings.json.example).

## Local development

1. `func start` on [`functions/Maroon1.Functions`](../functions/Maroon1.Functions/).
2. Expose HTTPS with **ngrok** and set Twilio “A message comes in” to `https://<tunnel>/api/webhook`.
3. Set `Twilio:WebhookBaseUrl` to the same public origin (scheme + host, no path).
4. Point `ConnectionStrings:Maroon1` and Twilio keys at dev secrets or a dev App Configuration label. Unsigned form posts are accepted only when `Twilio:AuthToken` is empty (local).

## Security

- Reject requests with invalid signatures (403) when the auth token is configured.
- Do not rely on IP allow lists alone.
- Treat webhook bodies as untrusted input; persist and pass only what the Agent needs.
- Rate limiting and abuse handling: future work.
