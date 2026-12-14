import type { AuthErrorResponse } from '../client/types.gen'

export function formatApiError(error: unknown): string {
  if (error && typeof error === 'object' && 'message' in error) {
    const message = (error as AuthErrorResponse).message
    if (typeof message === 'string' && message.length > 0) {
      return message
    }
  }

  if (error instanceof Error && error.message) {
    return error.message
  }

  return 'Something went wrong. Try again.'
}
