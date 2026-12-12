# Twilio integration

maroon1 is the HTTPS entrypoint for Twilio **inbound SMS** webhooks. Outbound messaging and status callbacks are planned follow-ups.

## Webhook URL

Configure your Twilio phone number (or Messaging Service) **A message comes in** webhook to:

```text
POST https://<your-host>/webhooks/twilio/sms/incoming
```

Content-Type: `application/x-www-form-urlencoded` (Twilio default).

For local development, expose the API with a tunnel (e.g. ngrok) and paste the public URL plus the path above into the Twilio Console.

## Configuration

| Key | Required | Purpose |
|-----|----------|---------|
| `Twilio:AuthToken` | Production: yes | Validates `X-Twilio-Signature` on every webhook request |
| `Twilio:WebhookBaseUrl` | When behind a reverse proxy | Public base URL Twilio uses for signing (scheme + host, no trailing slash). Combined with the request path and query for validation. |
| `Twilio:AccountSid` | No | Optional metadata; not required for signature validation |

Store `Twilio:AuthToken` in Key Vault / App Configuration in deployed environments. Do not commit tokens to git.

### Development without AuthToken

If `Twilio:AuthToken` is **empty**, signature validation is **skipped** so you can POST test forms locally. **Never deploy to production without a configured auth token.**

## Signature validation

The API uses Twilio’s [`RequestValidator`](https://www.twilio.com/docs/usage/security#validating-requests) with:

1. The full URL Twilio signed (either the incoming request URL or `Twilio:WebhookBaseUrl` + path + query).
2. The `X-Twilio-Signature` header.
3. The POST form parameters.

Invalid signatures return **403 Forbidden**. Valid requests are logged to SQL and return **200** with an empty TwiML body:

```xml
<Response></Response>
```

This tells Twilio not to send an auto-reply. Failed SQL inserts return **503** so Twilio can retry.

## Inbound fields (normalized)

The handler persists common SMS parameters: `MessageSid`, `AccountSid`, `From`, `To`, `Body`, `NumMedia`, plus a JSON snapshot of the entire form in `RawFormJson`.

## Subscription enforcement

Subscribers are identified by mobile number with an **Active** subscription (see [`docs/DATA.md`](DATA.md)). **This foundation round logs all validated webhooks** without checking subscription status. Enforcement will be added in a later iteration.

## Related documentation

- [`docs/OVERVIEW.md`](OVERVIEW.md) — product goals and endpoints
- [`docs/ARCHITECTURE.md`](ARCHITECTURE.md) — system flow