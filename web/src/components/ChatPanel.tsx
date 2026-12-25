import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { useEffect, useMemo, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import { listChatMessagesOptions, sendChatMessageMutation } from '../client/@tanstack/react-query.gen'
import type { ChatMessage } from '../client/types.gen'
import { formatApiError } from '../lib/api-error'
import { useAuth } from '../lib/auth-context'
import { useDecryptedMessages } from '../hooks/use-decrypted-messages'
import { AgentAvatar } from '@/components/AgentAvatar'
import { Button } from '@/components/ui/button'

const maxLength = 1000
/** Poll while the agent turn is in flight (async queue + Foundry). */
const pendingAgentPollMs = 10_000

type ChatPanelProps = {
  chatAgentId: string
  displayName?: string
  avatarUrl?: string | null
}

export function ChatPanel({ chatAgentId, displayName, avatarUrl }: ChatPanelProps) {
  const queryClient = useQueryClient()
  const { session, updateLastChatAgentId } = useAuth()
  const listRef = useRef<HTMLDivElement>(null)
  const [draft, setDraft] = useState('')
  const [notice, setNotice] = useState<string | null>(null)

  const listOptions = useMemo(
    () => listChatMessagesOptions({ query: { chatAgentId } }),
    [chatAgentId],
  )

  const messagesQuery = useQuery({
    ...listOptions,
    refetchOnWindowFocus: true,
    refetchInterval: (query) =>
      query.state.data?.agentStatus === 'Pending' ? pendingAgentPollMs : false,
  })

  const sendMutation = useMutation({
    ...sendChatMessageMutation(),
    onSuccess: (data) => {
      queryClient.setQueryData(listOptions.queryKey, data)
      if (data.chatAgentId) {
        updateLastChatAgentId(data.chatAgentId)
      }
      setDraft('')
      setNotice(agentFailureNotice(data.agentStatus))
    },
  })

  const agentStatus = messagesQuery.data?.agentStatus
  const isAgentTyping = agentStatus === 'Pending'

  useEffect(() => {
    if (!agentStatus || agentStatus === 'Pending') {
      return
    }
    setNotice(agentFailureNotice(agentStatus))
  }, [agentStatus])

  const messages = messagesQuery.data?.messages ?? []
  const { bodies: decryptedBodies, cryptoNotice } = useDecryptedMessages(
    messages,
    session?.subscriberId,
    session?.token,
  )
  const agentError = isAgentRoutingError(messagesQuery.error) || isAgentRoutingError(sendMutation.error)

  useEffect(() => {
    const el = listRef.current
    if (el) {
      el.scrollTop = el.scrollHeight
    }
  }, [messages])

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    const body = draft.trim()
    if (!body || sendMutation.isPending) {
      return
    }
    setNotice(null)
    sendMutation.mutate({ body: { body, chatAgentId } })
  }

  function onKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault()
      event.currentTarget.form?.requestSubmit()
    }
  }

  const title = displayName ?? chatAgentId

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-3">
      <div
        ref={listRef}
        className="h-[calc(100vh-16rem)] min-h-48 space-y-3 overflow-y-auto rounded-lg border border-maroon-dark/20 bg-white p-4"
      >
        {messagesQuery.isLoading ? <p className="text-sm text-zinc-500">Loading messages…</p> : null}
        {messagesQuery.isError && !agentError ? (
          <p className="text-sm text-red-700">{formatApiError(messagesQuery.error)}</p>
        ) : null}
        {agentError ? (
          <p className="text-sm text-red-700">
            {formatApiError(messagesQuery.error ?? sendMutation.error)}{' '}
            <Link to="/agents" className="font-medium text-maroon underline">
              Choose an agent
            </Link>
          </p>
        ) : null}
        {!messagesQuery.isLoading && !messagesQuery.isError && messages.length === 0 ? (
          <p className="text-sm text-zinc-500">No messages yet with {title}. Say hello to get started.</p>
        ) : null}
        {messages.map((message) => (
          <ChatBubble
            key={message.id}
            message={message}
            displayBody={decryptedBodies[message.id] ?? message.body}
            agentAvatarUrl={avatarUrl}
            agentLabel={title}
          />
        ))}
        {isAgentTyping ? (
          <AgentTypingIndicator avatarUrl={avatarUrl} agentLabel={title} />
        ) : null}
      </div>
      {cryptoNotice ? <p className="text-sm text-amber-800">{cryptoNotice}</p> : null}
      {notice ? <p className="text-sm text-zinc-600">{notice}</p> : null}
      {sendMutation.isError && !agentError ? (
        <p className="text-sm text-red-700">{formatApiError(sendMutation.error)}</p>
      ) : null}
      <form className="shrink-0 space-y-2" onSubmit={onSubmit}>
        <textarea
          className="h-24 w-full resize-none overflow-y-auto rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm"
          value={draft}
          maxLength={maxLength}
          onChange={(event) => setDraft(event.target.value.slice(0, maxLength))}
          onKeyDown={onKeyDown}
          placeholder="Message"
          aria-label="Message"
          disabled={sendMutation.isPending || agentError}
        />
        <div className="flex items-center justify-between gap-3">
          <span className="text-xs text-zinc-500">
            {draft.length}/{maxLength}
          </span>
          <Button type="submit" disabled={sendMutation.isPending || draft.trim().length === 0 || agentError}>
            {sendMutation.isPending ? 'Sending…' : 'Send'}
          </Button>
        </div>
      </form>
    </div>
  )
}

function agentFailureNotice(agentStatus: string | null | undefined): string | null {
  if (!agentStatus || agentStatus === 'Accepted' || agentStatus === 'Pending') {
    return null
  }
  if (agentStatus === 'Blocked') {
    return 'The agent could not reply to that message.'
  }
  return 'The agent did not return a reply. Try again in a moment.'
}

function AgentTypingIndicator({
  avatarUrl,
  agentLabel,
}: {
  avatarUrl?: string | null
  agentLabel: string
}) {
  return (
    <div className="flex items-end justify-start gap-2">
      <AgentAvatar src={avatarUrl} alt={agentLabel} size="sm" className="mb-0.5" />
      <div className="rounded-2xl bg-maroon/80 px-3 py-2 text-sm text-white">Agent is typing…</div>
    </div>
  )
}

function isAgentRoutingError(error: unknown): boolean {
  if (!error || typeof error !== 'object') {
    return false
  }
  const code = 'error' in error ? (error as { error?: string }).error : undefined
  return code === 'agent_not_selected' || code === 'invalid_agent'
}

function ChatBubble({
  message,
  displayBody,
  agentAvatarUrl,
  agentLabel,
}: {
  message: ChatMessage
  displayBody: string
  agentAvatarUrl?: string | null
  agentLabel: string
}) {
  const isAgent = message.role === 'agent'
  return (
    <div className={isAgent ? 'flex items-end justify-start gap-2' : 'flex justify-end'}>
      {isAgent ? <AgentAvatar src={agentAvatarUrl} alt={agentLabel} size="sm" className="mb-0.5" /> : null}
      <div
        className={
          isAgent
            ? 'max-w-[80%] rounded-2xl bg-maroon px-3 py-2 text-sm text-white'
            : 'max-w-[80%] rounded-2xl bg-zinc-200 px-3 py-2 text-sm text-zinc-900'
        }
      >
        <p className="whitespace-pre-wrap break-words">{displayBody}</p>
      </div>
    </div>
  )
}