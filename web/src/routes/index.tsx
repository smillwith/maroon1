import { Link, createFileRoute } from '@tanstack/react-router'
import { useAuth } from '../lib/auth-context'

export const Route = createFileRoute('/')({ component: Home })

function Home() {
  const { session } = useAuth()

  return (
    <div className="space-y-4">
      <h1 className="text-3xl font-bold">maroon1</h1>
      {session ? (
        <p className="text-zinc-700">
          Signed in as Subscriber <span className="font-mono">{session.subscriberId}</span>.
        </p>
      ) : (
        <>
          <p className="text-zinc-700">Register or log in with your phone number to continue.</p>
          <div className="flex gap-3">
            <Link to="/login" className="rounded-md border border-zinc-300 px-4 py-2 hover:bg-white">
              Log in
            </Link>
            <Link to="/register" className="rounded-md bg-zinc-900 px-4 py-2 text-white hover:bg-zinc-700">
              Register
            </Link>
          </div>
        </>
      )}
    </div>
  )
}
