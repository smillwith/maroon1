import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { getAuthMessageKey } from '../client/sdk.gen'
import type { ChatMessage } from '../client/types.gen'
import { decryptMessageBody, isProtectedMessageBody } from '../lib/message-crypto'
import { readMessageProtectionKey, writeMessageProtectionKey } from '../lib/message-protection-key'

export function useDecryptedMessages(
  messages: ChatMessage[],
  subscriberId: string | undefined,
  authToken: string | undefined,
): { bodies: Record<string, string>; cryptoNotice: string | null } {
  const [bodies, setBodies] = useState<Record<string, string>>({})
  const [cryptoNotice, setCryptoNotice] = useState<string | null>(null)

  const needsKey =
    Boolean(subscriberId)
    && messages.some((m) => isProtectedMessageBody(m.body))
    && !readMessageProtectionKey(subscriberId!)

  const keyQuery = useQuery({
    queryKey: ['auth', 'message-key', subscriberId],
    enabled: needsKey && Boolean(authToken),
    retry: false,
    queryFn: async () => {
      const { data } = await getAuthMessageKey({
        headers: { Authorization: `Bearer ${authToken}` },
        throwOnError: true,
      })
      writeMessageProtectionKey(subscriberId!, data.messageProtectionKey)
      return data.messageProtectionKey
    },
  })

  useEffect(() => {
    let cancelled = false

    async function decryptAll() {
      if (!subscriberId) {
        setBodies({})
        setCryptoNotice(null)
        return
      }

      const key = readMessageProtectionKey(subscriberId)
      const next: Record<string, string> = {}
      let missingKey = false
      let failed = false

      for (const message of messages) {
        if (!isProtectedMessageBody(message.body)) {
          next[message.id] = message.body
          continue
        }

        if (!key) {
          missingKey = true
          next[message.id] = '…'
          continue
        }

        try {
          next[message.id] = await decryptMessageBody(key, message.body)
        } catch {
          failed = true
          next[message.id] = '…'
        }
      }

      if (cancelled) {
        return
      }

      setBodies(next)
      if (failed) {
        setCryptoNotice('Some messages could not be decrypted.')
      } else if (missingKey) {
        setCryptoNotice(
          keyQuery.isFetching
            ? 'Loading message key…'
            : "Can't read protected messages. Sign in again to restore your key.",
        )
      } else {
        setCryptoNotice(null)
      }
    }

    void decryptAll()
    return () => {
      cancelled = true
    }
  }, [messages, subscriberId, keyQuery.isFetching, keyQuery.isSuccess])

  return { bodies, cryptoNotice }
}