export function postAuthRoute(lastChatAgentId?: string | null) {
  return lastChatAgentId
    ? { to: '/chat/$agentId' as const, params: { agentId: lastChatAgentId } }
    : { to: '/agents' as const }
}