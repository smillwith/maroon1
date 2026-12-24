const STORAGE_KEY = 'maroon1.auth'

export type AuthSession = {
  subscriberId: string
  token: string
  lastChatAgentId?: string | null
}

export function readAuthSession(): AuthSession | null {
  if (typeof sessionStorage === 'undefined') {
    return null
  }

  const raw = sessionStorage.getItem(STORAGE_KEY)
  if (!raw) {
    return null
  }

  try {
    const parsed = JSON.parse(raw) as AuthSession
    if (parsed.subscriberId && parsed.token) {
      return parsed
    }
  } catch {
    sessionStorage.removeItem(STORAGE_KEY)
  }

  return null
}

export function writeAuthSession(session: AuthSession): void {
  sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session))
}

export function clearAuthSession(): void {
  sessionStorage.removeItem(STORAGE_KEY)
}
