import { createContext, useContext, useEffect, useMemo, useState } from 'react'
import type { AuthSession } from './auth-session'
import { clearAuthSession, readAuthSession, writeAuthSession } from './auth-session'

type AuthContextValue = {
  session: AuthSession | null
  signIn: (session: AuthSession) => void
  signOut: () => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [session, setSession] = useState<AuthSession | null>(null)

  useEffect(() => {
    setSession(readAuthSession())
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({
      session,
      signIn: (next) => {
        writeAuthSession(next)
        setSession(next)
      },
      signOut: () => {
        clearAuthSession()
        setSession(null)
      },
    }),
    [session],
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
