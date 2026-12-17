import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import { listChatMessagesOptions, sendChatMessageMutation } from '../client/@tanstack/react-query.gen'
import type { ChatMessage, ChatPendingWork } from '../client/types.gen'
import { formatApiError } from '../lib/api-error'
import { Button } from '@/components/ui/button'

const maxLength = 1000
const pollIntervalMs = 60_000

export function ChatPanel() {
  const queryClient = useQueryClient()
  const listRef = useRef<HTMLDivElement>(null)
  const hadPendingRef = useRef(false)
  const [draft, setDraft] = useState('')
  const [notice, setNotice] = useState<string | null>(null)

  const messagesQuery = useQuery({
    ...listChatMessagesOptions(),
    refetchOnWindowFocus: true,
    refetchInterval: pollIntervalMs,
  })

  const sendMutation = useMutation({
    ...sendChatMessageMutation(),
    onSuccess: (data) => {
      queryClient.setQueryData(listChatMessagesOptions().queryKey, data)
      setDraft('')
      setNotice(statusFromPending(data.pending, data.agentStatus))
    },
  })

  const messages = messagesQuery.data?.messages ?? []
  const pending = messagesQuery.data?.pending ?? []

  useEffect(() => {
    const el = listRef.current
    if (el) {
      el.scrollTop = el.scrollHeight
    }
  }, [messages])

  useEffect(() => {
    if (pending.length > 0) {
      hadPendingRef.current = true
      setNotice(statusFromPending(pending, messagesQuery.data?.agentStatus))
      return
    }
    if (hadPendingRef.current) {
      hadPendingRef.current = false
      const last = messages.at(-1)
      setNotice(last?.role === 'agent' ? null : 'The agent did not return a reply. Try again in a moment.')
    }
  }, [pending, messages, messagesQuery.data?.agentStatus])

  function onSubmit(event: FormEvent) {
    event.preventDefault()
    const body = draft.trim()
    if (!body || sendMutation.isPending) {
      return
    }
    setNotice(null)
    sendMutation.mutate({ body: { body } })
  }

  function onKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault()
      event.currentTarget.form?.requestSubmit()
    }
  }

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-3">
      <h1 className="text-xl font-semibold text-zinc-900">Chat</h1>
      <div
        ref={listRef}
        className="h-[calc(100vh-16rem)] min-h-48 space-y-3 overflow-y-auto rounded-lg border border-maroon-dark/20 bg-white p-4"
      >
        {messagesQuery.isLoading ? <p className="text-sm text-zinc-500">Loading messages…</p> : null}
        {messagesQuery.isError ? (
          <p className="text-sm text-red-700">{formatApiError(messagesQuery.error)}</p>
        ) : null}
        {!messagesQuery.isLoading && !messagesQuery.isError && messages.length === 0 ? (
          <p className="text-sm text-zinc-500">No messages yet. Say hello to get started.</p>
        ) : null}
        {messages.map((message) => (
          <ChatBubble key={message.id} message={message} />
        ))}
      </div>
      {notice ? <p className="text-sm text-zinc-600">{notice}</p> : null}
      {sendMutation.isError ? <p className="text-sm text-red-700">{formatApiError(sendMutation.error)}</p> : null}
      <form className="shrink-0 space-y-2" onSubmit={onSubmit}>
        <textarea
          className="h-24 w-full resize-none overflow-y-auto rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm"
          value={draft}
          maxLength={maxLength}
          onChange={(event) => setDraft(event.target.value.slice(0, maxLength))}
          onKeyDown={onKeyDown}
          placeholder="Message"
          aria-label="Message"
          disabled={sendMutation.isPending}
        />
        <div className="flex items-center justify-between gap-3">
          <span className="text-xs text-zinc-500">
            {draft.length}/{maxLength}
          </span>
          <Button type="submit" disabled={sendMutation.isPending || draft.trim().length === 0}>
            {sendMutation.isPending ? 'Sending…' : 'Send'}
          </Button>
        </div>
      </form>
    </div>
  )
}

function statusFromPending(pending: Array<ChatPendingWork> | undefined, agentStatus?: string | null) {
  const status = pending?.[0]?.status ?? agentStatus
  if (status === 'Processing') {
    return 'Waiting for reply…'
  }
  if (status === 'Queued' || (pending && pending.length > 0)) {
    return 'Waiting for reply…'
  }
  return null
}

function ChatBubble({ message }: { message: ChatMessage }) {
  const isAgent = message.role === 'agent'
  return (
    <div className={isAgent ? 'flex justify-start' : 'flex justify-end'}>
      <div
        className={
          isAgent
            ? 'max-w-[80%] rounded-2xl bg-maroon px-3 py-2 text-sm text-white'
            : 'max-w-[80%] rounded-2xl bg-zinc-200 px-3 py-2 text-sm text-zinc-900'
        }
      >
        <p className="whitespace-pre-wrap break-words">{message.body}</p>
      </div>
    </div>
  )
}
