import { Link, createFileRoute, useNavigate } from '@tanstack/react-router'
import { useEffect } from 'react'
import { useAuth } from '../lib/auth-context'
import { postAuthRoute } from '../lib/chat-navigation'

export const Route = createFileRoute('/')({ component: Home })

function Home() {
  const { session, hydrated } = useAuth()
  const navigate = useNavigate()

  useEffect(() => {
    if (hydrated && session) {
      void navigate(postAuthRoute(session.lastChatAgentId))
    }
  }, [hydrated, session, navigate])

  if (!hydrated) {
    return <p className="text-sm text-zinc-500">Loading…</p>
  }

  if (session) {
    return <p className="text-sm text-zinc-500">Loading…</p>
  }

  return (
    <div className="space-y-4">
      <h1 className="text-3xl font-bold">Maroon 1</h1>
      <p className="text-zinc-700">Register or log in with your phone number to chat.</p>
      <div className="flex gap-3">
        <Link to="/login" className="rounded-md border border-zinc-300 bg-white px-4 py-2 text-sm hover:bg-zinc-50">
          Log in
        </Link>
        <Link to="/register" className="rounded-md bg-maroon px-4 py-2 text-sm font-medium text-white hover:bg-maroon-dark">
          Register
        </Link>
      </div>
    </div>
  )
}