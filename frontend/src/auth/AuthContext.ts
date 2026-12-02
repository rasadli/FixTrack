import { createContext, useContext } from 'react'
import type { createApiClient } from '../api/client'
import type { LoginRequest, UserResponse } from '../api/types'

export type AuthState =
  | { status: 'checking' }
  | { status: 'signed-out' }
  | { status: 'signed-in'; user: UserResponse }
  | { status: 'unavailable'; message: string }

type AuthValue = AuthState & {
  request: ReturnType<typeof createApiClient>
  signIn(credentials: LoginRequest): Promise<void>
  signOut(): void
  retryRestore(): void
}

export const AuthContext = createContext<AuthValue | null>(null)

export function useAuth() {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('useAuth requires an AuthProvider.')
  return auth
}
