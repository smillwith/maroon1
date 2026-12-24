import { useQuery } from '@tanstack/react-query'
import { listChatAgentsOptions } from '../client/@tanstack/react-query.gen'

export function useAgentLabel(agentId: string): string | undefined {
  const { data } = useQuery({
    ...listChatAgentsOptions(),
    staleTime: 60_000,
  })
  return data?.agents.find((a) => a.id === agentId)?.displayName
}