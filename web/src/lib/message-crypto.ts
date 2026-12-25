const prefix = 'mrn1:v1:'
const nonceLength = 12
const tagLength = 16

export function isProtectedMessageBody(text: string): boolean {
  return text.startsWith(prefix)
}

function base64ToBytes(base64: string): Uint8Array {
  const binary = atob(base64)
  const bytes = new Uint8Array(binary.length)
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i)
  }
  return bytes
}

async function importAesKey(base64Key: string): Promise<CryptoKey> {
  const raw = base64ToBytes(base64Key)
  if (raw.length !== 32) {
    throw new Error('Invalid message protection key length.')
  }
  return crypto.subtle.importKey('raw', raw, 'AES-GCM', false, ['decrypt'])
}

export async function decryptMessageBody(base64Key: string, stored: string): Promise<string> {
  if (!isProtectedMessageBody(stored)) {
    return stored
  }

  const payload = base64ToBytes(stored.slice(prefix.length))
  if (payload.length < nonceLength + tagLength) {
    throw new Error('Invalid protected message payload.')
  }

  const nonce = payload.subarray(0, nonceLength)
  const tag = payload.subarray(payload.length - tagLength)
  const cipher = payload.subarray(nonceLength, payload.length - tagLength)
  const cipherWithTag = new Uint8Array(cipher.length + tagLength)
  cipherWithTag.set(cipher)
  cipherWithTag.set(tag, cipher.length)

  const key = await importAesKey(base64Key)
  const plainBuffer = await crypto.subtle.decrypt(
    { name: 'AES-GCM', iv: nonce, tagLength: tagLength * 8 },
    key,
    cipherWithTag,
  )
  return new TextDecoder().decode(plainBuffer)
}