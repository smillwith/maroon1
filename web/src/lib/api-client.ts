import { client } from '../client/client.gen'
import { readAuthSession } from './auth-session'

const functionsBaseUrl =
  import.meta.env.VITE_FUNCTIONS_BASE_URL ?? 'http://localhost:7071'

client.setConfig({
  baseUrl: functionsBaseUrl,
})

client.interceptors.request.use((request) => {
  const session = readAuthSession()
  if (!session?.token) {
    return request
  }

  const headers = new Headers(request.headers)
  headers.set('Authorization', `Bearer ${session.token}`)
  return new Request(request, { headers })
})

export { client }
