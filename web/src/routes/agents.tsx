import { createFileRoute, useNavigate } from '@tanstack/react-router'
import { useEffect } from 'react'
import { AgentPicker } from '../components/AgentPicker'
import { useAuth } from '../lib/auth-context'

export const Route = createFileRoute('/agents')({
  component: AgentsPage,
})

function AgentsPage() {
  const { session, hydrated } = useAuth()
  const navigate = useNavigate()

  useEffect(() => {
    if (hydrated && !session) {
      void navigate({ to: '/login' })
    }
  }, [hydrated, session, navigate])

  if (!hydrated || !session) {
    return <p className="text-sm text-zinc-500">Loading…</p>
  }

  return <AgentPicker />
}