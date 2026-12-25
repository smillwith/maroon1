import { createContext, useContext, useEffect, useMemo, useState } from 'react'
import type { AuthSession } from './auth-session'
import { clearAuthSession, readAuthSession, writeAuthSession } from './auth-session'
import { clearMessageProtectionKey } from './message-protection-key'

type AuthContextValue = {
  session: AuthSession | null
  hydrated: boolean
  signIn: (session: AuthSession) => void
  signOut: () => void
  updateLastChatAgentId: (chatAgentId: string | null) => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [session, setSession] = useState<AuthSession | null>(null)
  const [hydrated, setHydrated] = useState(false)

  useEffect(() => {
    setSession(readAuthSession())
    setHydrated(true)
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({
      session,
      hydrated,
      signIn: (next) => {
        writeAuthSession(next)
        setSession(next)
      },
      signOut: () => {
        setSession((current) => {
          if (current?.subscriberId) {
            clearMessageProtectionKey(current.subscriberId)
          }
          clearAuthSession()
          return null
        })
      },
      updateLastChatAgentId: (chatAgentId) => {
        setSession((current) => {
          if (!current) {
            return current
          }
          const next = { ...current, lastChatAgentId: chatAgentId }
          writeAuthSession(next)
          return next
        })
      },
    }),
    [session, hydrated],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext)
  if (!ctx) {
    throw new Error('useAuth must be used within AuthProvider')
  }
  return ctx
}
