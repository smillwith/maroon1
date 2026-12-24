import { useQuery } from '@tanstack/react-query'
import { listChatAgentsOptions } from '../client/@tanstack/react-query.gen'
import type { ChatAgent } from '../client/types.gen'

export function useChatAgent(agentId: string): ChatAgent | undefined {
  const { data } = useQuery({
    ...listChatAgentsOptions(),
    staleTime: 60_000,
  })
  return data?.agents.find((a) => a.id === agentId)
}

export function useAgentLabel(agentId: string): string | undefined {
  return useChatAgent(agentId)?.displayName
}