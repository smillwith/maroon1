import { writeMessageProtectionKey } from './message-protection-key'

export function persistMessageProtectionKeyFromAuth(
  subscriberId: string,
  messageProtectionKey: string | null | undefined,
): void {
  if (!messageProtectionKey) {
    return
  }

  writeMessageProtectionKey(subscriberId, messageProtectionKey)
}