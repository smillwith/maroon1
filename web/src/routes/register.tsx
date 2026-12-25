import { Link, createFileRoute, useNavigate } from '@tanstack/react-router'
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { registerMutation } from '../client/@tanstack/react-query.gen'
import { useAuth } from '../lib/auth-context'
import { postAuthRoute } from '../lib/chat-navigation'
import { Button } from '@/components/ui/button'
import { formatApiError } from '../lib/api-error'
import { persistMessageProtectionKeyFromAuth } from '../lib/persist-message-key-from-auth'

export const Route = createFileRoute('/register')({ component: RegisterPage })

function RegisterPage() {
  const navigate = useNavigate()
  const { signIn } = useAuth()
  const [phoneNumber, setPhoneNumber] = useState('')
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [accepted, setAccepted] = useState(false)
  const [formError, setFormError] = useState<string | null>(null)

  const mutation = useMutation({
    ...registerMutation(),
    onSuccess: (data) => {
      persistMessageProtectionKeyFromAuth(data.subscriberId, data.messageProtectionKey)
      signIn({
        subscriberId: data.subscriberId,
        token: data.token,
        lastChatAgentId: data.lastChatAgentId,
      })
      void navigate(postAuthRoute(data.lastChatAgentId))
    },
  })

  return (
    <form
      className="mx-auto max-w-md space-y-4"
      onSubmit={(event) => {
        event.preventDefault()
        setFormError(null)
        if (password !== confirmPassword) {
          setFormError('Passwords do not match.')
          return
        }
        if (!accepted) {
          setFormError('Accept the Terms of Service and Privacy Policy to register.')
          return
        }
        mutation.mutate({ body: { phoneNumber, password } })
      }}
    >
      <h1 className="text-2xl font-bold">Register</h1>
      <label className="block space-y-1">
        <span className="text-sm font-medium">Mobile number:</span>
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
        <span className="text-sm font-medium">Password: (8 characters minimum)</span>
        <input
          className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2"
          type="password"
          autoComplete="new-password"
          minLength={8}
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          required
        />
      </label>
      <label className="block space-y-1">
        <span className="text-sm font-medium">Confirm password:</span>
        <input
          className="w-full rounded-md border border-zinc-300 bg-white px-3 py-2"
          type="password"
          autoComplete="new-password"
          minLength={8}
          value={confirmPassword}
          onChange={(event) => setConfirmPassword(event.target.value)}
          required
        />
      </label>
      <label className="flex items-start gap-2 text-sm">
        <input
          type="checkbox"
          className="mt-1"
          checked={accepted}
          onChange={(event) => setAccepted(event.target.checked)}
        />
        <span>
          I agree to the{' '}
          <Link to="/terms" className="underline">
            Terms of Service
          </Link>{' '}
          and{' '}
          <Link to="/privacy" className="underline">
            Privacy Policy
          </Link>
          .
        </span>
      </label>
      {formError ? <p className="text-sm text-red-700">{formError}</p> : null}
      {mutation.isError ? <p className="text-sm text-red-700">{formatApiError(mutation.error)}</p> : null}
      <Button type="submit" disabled={mutation.isPending} className="w-full">
        {mutation.isPending ? 'Creating account…' : 'Register'}
      </Button>
      <p className="text-sm text-zinc-600">
        Already registered?{' '}
        <Link to="/login" className="underline">
          Log in
        </Link>
      </p>
    </form>
  )
}
