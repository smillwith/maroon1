import { Link, createFileRoute, useNavigate } from '@tanstack/react-router'
import { useEffect } from 'react'
import { ChatPanel } from '../components/ChatPanel'
import { AgentAvatar } from '@/components/AgentAvatar'
import { useChatAgent } from '../hooks/use-chat-agent'
import { useAuth } from '../lib/auth-context'

export const Route = createFileRoute('/chat/$agentId')({
  component: ChatAgentPage,
})

function ChatAgentPage() {
  const { agentId } = Route.useParams()
  const { session, hydrated } = useAuth()
  const navigate = useNavigate()
  const agent = useChatAgent(agentId)
  const displayName = agent?.displayName

  useEffect(() => {
    if (hydrated && !session) {
      void navigate({ to: '/login' })
    }
  }, [hydrated, session, navigate])

  if (!hydrated || !session) {
    return <p className="text-sm text-zinc-500">Loading…</p>
  }

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-3">
      <nav className="flex flex-wrap items-center gap-3">
        <Link
          to="/agents"
          className="inline-flex items-center rounded-md px-2 py-1 text-sm font-medium text-maroon hover:bg-white/70"
        >
          ← Agents
        </Link>
        <div className="flex min-w-0 items-center gap-2">
          <AgentAvatar src={agent?.avatarUrl} alt={displayName ?? agentId} size="md" />
          <h1 className="truncate text-xl font-semibold text-zinc-900">{displayName ?? agentId}</h1>
        </div>
      </nav>
      <ChatPanel chatAgentId={agentId} displayName={displayName} avatarUrl={agent?.avatarUrl} />
    </div>
  )
}