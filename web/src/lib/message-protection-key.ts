const storagePrefix = 'maroon1.messageProtectionKey'

function storageKey(subscriberId: string): string {
  return `${storagePrefix}.${subscriberId}`
}

export function readMessageProtectionKey(subscriberId: string): string | null {
  if (typeof localStorage === 'undefined') {
    return null
  }

  return localStorage.getItem(storageKey(subscriberId))
}

export function writeMessageProtectionKey(subscriberId: string, base64Key: string): void {
  if (typeof localStorage === 'undefined') {
    return
  }

  localStorage.setItem(storageKey(subscriberId), base64Key)
}

export function clearMessageProtectionKey(subscriberId: string): void {
  if (typeof localStorage === 'undefined') {
    return
  }

  localStorage.removeItem(storageKey(subscriberId))
}