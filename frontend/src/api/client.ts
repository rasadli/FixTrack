import type { ApiEnvelope, ApiResult, FieldError } from './types'

const apiBaseUrl = (
  import.meta.env.VITE_API_BASE_URL?.trim() || 'http://localhost:5072'
).replace(/\/+$/, '')

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly code: string,
    message: string,
    public readonly details: FieldError[] = [],
  ) {
    super(message)
    this.name = 'ApiError'
  }
}

interface SessionAccess {
  getToken(): string | null
  clearSession(): void
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: object | FormData
  signal?: AbortSignal
  anonymous?: boolean
}

export function createApiClient({ getToken, clearSession }: SessionAccess) {
  async function request<T>(
    path: `/${string}`,
    { method = 'GET', body, signal, anonymous = false }: RequestOptions = {},
  ): Promise<ApiResult<T>> {
    const token = getToken()
    const headers = new Headers({ Accept: 'application/json' })
    const options: RequestInit = { method, headers }

    if (!anonymous && token) headers.set('Authorization', `Bearer ${token}`)
    if (body instanceof FormData) {
      // The browser sets the multipart Content-Type with its boundary.
      options.body = body
    } else if (body !== undefined) {
      headers.set('Content-Type', 'application/json')
      options.body = JSON.stringify(body)
    }
    if (signal) options.signal = signal

    let response: Response
    try {
      response = await fetch(`${apiBaseUrl}/api/v1${path}`, options)
    } catch (error) {
      if (signal?.aborted) throw error
      throw new ApiError(0, 'NETWORK_ERROR', 'Could not connect to the FixTrack API.')
    }

    if (response.status === 401 && getToken() === token) {
      clearSession()
      if (window.location.pathname !== '/login') window.location.replace('/login')
    }

    let envelope: ApiEnvelope<T> | undefined
    try {
      envelope = await response.json() as ApiEnvelope<T>
    } catch (error) {
      if (signal?.aborted) throw error
    }

    if (
      envelope?.success === false &&
      typeof envelope.error?.code === 'string' &&
      typeof envelope.error.message === 'string'
    ) {
      throw new ApiError(
        response.status,
        envelope.error.code,
        envelope.error.message,
        envelope.error.details,
      )
    }

    if (!response.ok) {
      throw new ApiError(response.status, 'HTTP_ERROR', `Request failed (HTTP ${response.status}).`)
    }

    if (envelope?.success !== true || !('data' in envelope) || typeof envelope.message !== 'string') {
      throw new ApiError(response.status, 'INVALID_RESPONSE', 'The FixTrack API returned an invalid response.')
    }

    const { data, message, meta } = envelope
    return meta === undefined ? { data, message } : { data, message, meta }
  }

  /** Downloads a file (for example case evidence) with the signed-in user's token. */
  async function download(path: `/${string}`, signal?: AbortSignal): Promise<Blob> {
    const token = getToken()
    const headers = new Headers()
    if (token) headers.set('Authorization', `Bearer ${token}`)

    let response: Response
    try {
      response = await fetch(`${apiBaseUrl}/api/v1${path}`, { headers, signal })
    } catch (error) {
      if (signal?.aborted) throw error
      throw new ApiError(0, 'NETWORK_ERROR', 'Could not connect to the FixTrack API.')
    }

    if (response.status === 401 && getToken() === token) {
      clearSession()
      if (window.location.pathname !== '/login') window.location.replace('/login')
    }
    if (!response.ok) {
      throw new ApiError(response.status, 'HTTP_ERROR', `Could not download the file (HTTP ${response.status}).`)
    }
    return response.blob()
  }

  return Object.assign(request, { download })
}
