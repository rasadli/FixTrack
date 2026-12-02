import { useCallback, useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { ApiError, createApiClient } from '../api/client'
import type { LoginRequest, LoginResponse, UserResponse } from '../api/types'
import { AuthContext } from './AuthContext'
import type { AuthState } from './AuthContext'

const storageKey = 'fixtrack.session'

function readSession(): LoginResponse | null {
  try {
    const raw = localStorage.getItem(storageKey)
    if (!raw) return null

    const session = JSON.parse(raw) as Partial<LoginResponse> | null
    if (
      !session ||
      typeof session.token !== 'string' ||
      !session.token ||
      typeof session.expiresAt !== 'string' ||
      !(Date.parse(session.expiresAt) > Date.now()) ||
      !session.user
    ) {
      return null
    }
    return { token: session.token, expiresAt: session.expiresAt, user: session.user }
  } catch {
    return null
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [savedSession] = useState(readSession)
  const session = useRef(savedSession)
  const [state, setState] = useState<AuthState>({ status: savedSession ? 'checking' : 'signed-out' })
  const [restoreAttempt, setRestoreAttempt] = useState(0)

  const updateSession = useCallback((next: LoginResponse | null) => {
    session.current = next
    try {
      if (next) localStorage.setItem(storageKey, JSON.stringify(next))
      else localStorage.removeItem(storageKey)
    } catch {
      // Keep the in-memory session when browser storage is unavailable.
    }
    setState(next ? { status: 'signed-in', user: next.user } : { status: 'signed-out' })
  }, [])

  const [request] = useState(() => createApiClient({
    getToken: () => session.current?.token ?? null,
    clearSession: () => updateSession(null),
  }))

  useEffect(() => {
    const saved = session.current
    if (!saved) return

    const controller = new AbortController()
    const isCurrent = () => !controller.signal.aborted && session.current === saved

    request<UserResponse>('/auth/me', { signal: controller.signal })
      .then(({ data: user }) => {
        if (isCurrent()) updateSession({ ...saved, user })
      })
      .catch((error: unknown) => {
        if (!isCurrent()) return
        setState({
          status: 'unavailable',
          message: error instanceof ApiError ? error.message : 'Could not verify your session.',
        })
      })

    return () => controller.abort()
  }, [request, restoreAttempt, updateSession])

  async function signIn(credentials: LoginRequest) {
    const { data } = await request<LoginResponse>('/auth/login', {
      method: 'POST',
      anonymous: true,
      body: credentials,
    })
    updateSession(data)
  }

  function retryRestore() {
    setState({ status: 'checking' })
    setRestoreAttempt((attempt) => attempt + 1)
  }

  return (
    <AuthContext.Provider value={{
      ...state,
      request,
      signIn,
      signOut: () => updateSession(null),
      retryRestore,
    }}>
      {children}
    </AuthContext.Provider>
  )
}
