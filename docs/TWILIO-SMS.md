# Twilio SMS integration

**Twilio-first** MVP: inbound SMS webhooks drive logging and the **Agent**; outbound replies use the Twilio REST API. Product flow: [CHAT.md](CHAT.md). Subscriber lookup: [DATA-MODEL.md](DATA-MODEL.md).

## Inbound webhook

| Item | Choice |
|------|--------|
| Route (documented default) | `POST /webhooks/twilio/sms` |
| Content type | `application/x-www-form-urlencoded` (Twilio default) |
| Response | `200` with empty body or TwiML, depending on whether replies are sent synchronously or via REST (MVP: **REST after Agent**, empty 200 is typical) |

### Processing steps

1. **Validate** `X-Twilio-Signature` using the auth token and the full public URL + form parameters ([Twilio docs](https://www.twilio.com/docs/usage/security#validating-requests)).
2. **Parse** `MessageSid`, `From`, `To`, `Body`, and other fields as needed.
3. **Idempotency:** if `MessageSid` already exists in `Messages`, return `200` without re-invoking the Agent.
4. **Resolve Subscriber:** map `From` (E.164) via `ISubscriberRepository` (policy for unknown numbers: TBD in [CHAT.md](CHAT.md)).
5. **Persist** inbound `Message`; update `Conversation.LastMessageAt`.
6. **Invoke Agent** (phase 3); **send outbound SMS** via REST; **persist** outbound `Message`.
7. **Log** failures with correlation id; avoid leaking internals in SMS error text until copy is defined.

## Outbound SMS

- Use Twilio **Messages** resource (SDK or HTTP) after Agent returns text.
- Store returned `sid` on the outbound `Message` row when available.
- Note **segment limits** (GSM-7 vs UCS-2); long replies may split—logging and UX TBD.
- Configure **From** via Messaging Service Sid or a single `From` number in configuration.

## Configuration

| Setting | Purpose |
|---------|---------|
| `Twilio:AccountSid` | REST API |
| `Twilio:AuthToken` | REST + signature validation (or separate webhook secret if used) |
| `Twilio:FromNumber` or `Twilio:MessagingServiceSid` | Outbound sender |
| Public base URL | Required for signature validation (App Service hostname or tunnel URL) |

Secrets live in App Configuration / Key Vault; see [ARCHITECTURE.md](ARCHITECTURE.md#configuration--secrets).

## Local development

1. Run the API locally (`dotnet run --project api/Maroon1.Api.csproj`).
2. Expose HTTPS with **ngrok** (or similar) and set the Twilio phone number’s “A message comes in” webhook to `https://<tunnel>/webhooks/twilio/sms`.
3. Use Twilio trial numbers and verified Subscriber handsets as appropriate.
4. Point `ConnectionStrings:Maroon1` and Twilio keys at dev secrets or a dev App Configuration label.

## Security

- Reject requests with invalid signatures (403).
- Do not rely on IP allow lists alone.
- Treat webhook bodies as untrusted input; persist and pass only what the Agent needs.
- Rate limiting and abuse handling: future work.

## Testing (future)

- Unit tests for signature validation helpers.
- Integration tests with Twilio’s request validator and fixture payloads.
- Optional: Twilio dev tools or recorded `MessageSid` fixtures against test SQL.