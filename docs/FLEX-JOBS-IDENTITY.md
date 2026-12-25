# Flex function app — jobs storage identity (canonical)

Staging web chat uses **async queue + `ChatProcessAgentTurn`**. One **user-assigned** managed identity must own **all** data-plane access to **jobs storage** (the storage account behind `AzureWebJobsStorage` on `func-maroon1-stg`). This is not the catalog storage account `stmaroon1staging`.

## Resources (staging)

| Resource | Name / note |
|----------|-------------|
| Function app | `func-maroon1-stg` (Flex Consumption, Linux, .NET isolated) |
| Jobs storage | `rgmaroon1staging8ec5` — from `AzureWebJobsStorage__queueServiceUri` on the function app |
| Chat queue | `chat-agent-turns` (`Chat__AgentTurnQueueName`) |
| User-assigned MI | `func-maroon1-stg-uami` — **this is the only identity used for jobs storage** |

## App settings (function app)

These must stay aligned. Set/sync via `infra/staging/run.ps1 -Phase roles` (`Sync-FunctionAsyncChatAppSettings`).

| Setting | Purpose |
|---------|---------|
| `AzureWebJobsStorage__blobServiceUri` | Host + extensions (identity binding) |
| `AzureWebJobsStorage__queueServiceUri` | Host queue listener + app enqueue client |
| `AzureWebJobsStorage__tableServiceUri` | Host internal tables |
| `AzureWebJobsStorage__credential` | `managedidentity` |
| `AzureWebJobsStorage__clientId` | User-assigned MI **client id** (must match UAMI below) |
| `AZURE_CLIENT_ID` | Same client id — `DefaultAzureCredential` in worker code |
| `Chat__AgentTurnQueueName` | `chat-agent-turns` |

**Do not** point `AzureWebJobsStorage` at `stmaroon1staging` for this app. **Do not** assign jobs-storage RBAC to the system-assigned principal when `AzureWebJobsStorage__clientId` is set.

## Who runs what

| Component | Runtime | Identity | Storage |
|-----------|---------|----------|---------|
| `ChatSendMessage` (HTTP) | Function worker | User-assigned (`AZURE_CLIENT_ID`) | Enqueue to `chat-agent-turns` on **jobs storage** |
| `ChatProcessAgentTurn` (queue) | Functions **host** scale + listener | User-assigned (`AzureWebJobsStorage__clientId`) | Dequeue from **jobs storage** |
| `StorageChatAgentTurnQueue` (app code) | Worker | Same as `AZURE_CLIENT_ID` / `AzureWebJobsStorage__clientId` | Same queue, **Base64** message encoding |

System-assigned principal on the function app is **not** used for jobs storage when `AzureWebJobsStorage__clientId` is configured.

## RBAC on jobs storage (`rgmaroon1staging8ec5`)

Assign **all** of the following to the **user-assigned** principal (`jobsIdentityPrincipalId` in inventory):

| Role | Why |
|------|-----|
| Storage Queue Data Contributor | Enqueue from HTTP worker |
| Storage Queue Data Reader | Flex scale controller reads queue depth |
| Storage Queue Data Message Processor | Queue trigger dequeue/process |
| Storage Blob Data Contributor | Host/blob lease paths on jobs account |

Apply with: `./infra/staging/run.ps1 -Phase roles`  
Verify principal: inventory `functionApp.jobsIdentityPrincipalId` must equal the UAMI principal id, not `functionApp.principalId` (system).

## Request flow (web)

1. POST `/api/chat/messages` → persist message → `AgentRequestLogs` = `Pending` → enqueue JSON → return `agentStatus: Pending`.
2. Flex scales on queue depth → `ChatProcessAgentTurn` → Foundry → complete log → outbound message.
3. GET `/api/chat/messages` polls until `agentStatus` is not `Pending`.

## Local dev

Either **Azurite only** (`AzureWebJobsStorage=UseDevelopmentStorage=true`, no `__queueServiceUri` overrides) or **same jobs storage + `az login`** with identical app settings as staging. Never mix Azurite host binding with cloud enqueue URIs.