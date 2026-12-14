import { Link, createFileRoute, useNavigate } from '@tanstack/react-router'
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { loginMutation } from '../client/@tanstack/react-query.gen'
import { useAuth } from '../lib/auth-context'
import { formatApiError } from '../lib/api-error'

export const Route = createFileRoute('/login')({ component: LoginPage })

function LoginPage() {
  const navigate = useNavigate()
  const { signIn } = useAuth()
  const [phoneNumber, setPhoneNumber] = useState('')
  const [password, setPassword] = useState('')

  const mutation = useMutation({
    ...loginMutation(),
    onSuccess: (data) => {
      signIn({ subscriberId: data.subscriberId, token: data.token })
      void navigate({ to: '/' })
    },
  })

  return (
    <form
      className="mx-auto max-w-md space-y-4"
      onSubmit={(event) => {
        event.preventDefault()
        mutation.mutate({ body: { phoneNumber, password } })
      }}
    >
      <h1 className="text-2xl font-bold">Log in</h1>
      <label className="block space-y-1">
        <span className="text-sm font-medium">Phone number</span>
        <input
          className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2"
          autoComplete="tel"
          placeholder="+15551234567"
          value={phoneNumber}
          onChange={(event) => setPhoneNumber(event.target.value)}
          required
        />
      </label>
      <label className="block space-y-1">
        <span className="text-sm font-medium">Password</span>
        <input
          className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          required
        />
      </label>
      {mutation.isError ? <p className="text-sm text-red-700">{formatApiError(mutation.error)}</p> : null}
      <button
        type="submit"
        disabled={mutation.isPending}
        className="w-full rounded-md bg-zinc-900 py-2 text-white disabled:opacity-60"
      >
        {mutation.isPending ? 'Signing in…' : 'Log in'}
      </button>
      <p className="text-sm text-zinc-600">
        Need an account?{' '}
        <Link to="/register" className="underline">
          Register
        </Link>
      </p>
    </form>
  )
}
