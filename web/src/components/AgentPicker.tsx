import { useMutation, useQuery } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'
import { listChatAgentsOptions, setActiveChatAgentMutation } from '../client/@tanstack/react-query.gen'
import type { ChatAgent } from '../client/types.gen'
import { useAuth } from '../lib/auth-context'
import { formatApiError } from '../lib/api-error'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

export function AgentPicker() {
  const navigate = useNavigate()
  const { session, updateLastChatAgentId } = useAuth()
  const agentsQuery = useQuery({
    ...listChatAgentsOptions(),
    refetchOnWindowFocus: true,
  })

  const selectMutation = useMutation({
    ...setActiveChatAgentMutation(),
    onSuccess: (data, variables) => {
      const chatAgentId = data.lastChatAgentId ?? variables.body?.chatAgentId
      if (chatAgentId) {
        updateLastChatAgentId(chatAgentId)
        void navigate({ to: '/chat/$agentId', params: { agentId: chatAgentId } })
      }
    },
  })

  const agents = agentsQuery.data?.agents ?? []

  function onSelect(agent: ChatAgent) {
    if (selectMutation.isPending) {
      return
    }
    selectMutation.mutate({ body: { chatAgentId: agent.id } })
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-zinc-900">Choose an agent</h1>
        <p className="mt-1 text-sm text-zinc-600">Pick who you want to chat with. You can switch agents anytime.</p>
      </div>
      {agentsQuery.isLoading ? <p className="text-sm text-zinc-500">Loading agents…</p> : null}
      {agentsQuery.isError ? (
        <p className="text-sm text-red-700">{formatApiError(agentsQuery.error)}</p>
      ) : null}
      {selectMutation.isError ? (
        <p className="text-sm text-red-700">{formatApiError(selectMutation.error)}</p>
      ) : null}
      {!agentsQuery.isLoading && !agentsQuery.isError && agents.length === 0 ? (
        <p className="text-sm text-zinc-600">No agents available.</p>
      ) : null}
      <div className="grid gap-4 sm:grid-cols-2">
        {agents.map((agent) => {
          const isLastUsed = agent.id === session?.lastChatAgentId
          return (
            <button
              key={agent.id}
              type="button"
              disabled={selectMutation.isPending}
              onClick={() => onSelect(agent)}
              className="rounded-xl text-left transition-shadow hover:shadow-md focus-visible:outline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-maroon disabled:opacity-60"
            >
              <Card className="h-full border-maroon-dark/25">
                <CardHeader className="flex-row items-start gap-4 space-y-0">
                  <img
                    src="/agent-placeholder.svg"
                    alt=""
                    width={56}
                    height={56}
                    className="h-14 w-14 shrink-0 rounded-lg"
                  />
                  <div className="min-w-0 flex-1 space-y-1">
                    <CardTitle className="text-maroon-dark">{agent.displayName}</CardTitle>
                    {isLastUsed ? (
                      <span className="inline-block rounded-full bg-maroon-surface px-2 py-0.5 text-xs font-medium text-maroon">
                        Last used
                      </span>
                    ) : null}
                  </div>
                </CardHeader>
                <CardContent>
                  <CardDescription className="line-clamp-4">{agent.description}</CardDescription>
                </CardContent>
              </Card>
            </button>
          )
        })}
      </div>
    </div>
  )
}