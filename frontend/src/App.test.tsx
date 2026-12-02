import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { App } from './App'
import type { UserResponse } from './api/types'
import { AuthProvider } from './auth/AuthProvider'

const manager: UserResponse = {
  id: 'manager-id',
  name: 'Demo Manager',
  email: 'manager@example.test',
  role: 'Manager',
}
const session = { token: 'test-token', expiresAt: '2099-01-01T00:00:00Z', user: manager }
const sessionKey = 'fixtrack.session'

function emptyCaseList() {
  return Response.json({
    success: true,
    message: 'Cases retrieved.',
    data: [],
    meta: { total: 0, page: 1, perPage: 10, totalPages: 0 },
  })
}

function renderApp(path: string) {
  window.history.replaceState(null, '', path)
  render(
    <MemoryRouter initialEntries={[path]}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </MemoryRouter>,
  )
}

async function submitLogin() {
  const user = userEvent.setup()
  await user.type(screen.getByRole('textbox', { name: 'Email' }), manager.email)
  await user.type(screen.getByLabelText(/^Password\b/), 'test-password')
  await user.click(screen.getByRole('button', { name: 'Sign in' }))
  return user
}

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})

describe('staff authentication', () => {
  it('sends signed-out users to sign in from a protected route', async () => {
    renderApp('/cases')

    expect(await screen.findByRole('heading', { name: 'Staff sign in' })).toBeTruthy()
  })

  it('shows the backend message when login is rejected', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(Response.json({
      success: false,
      error: { code: 'UNAUTHORIZED', message: 'Invalid email or password.' },
    }, { status: 401 })))
    renderApp('/login')

    await submitLogin()

    expect((await screen.findByRole('alert')).textContent).toContain('Invalid email or password.')
    expect(localStorage.getItem(sessionKey)).toBeNull()
  })

  it('persists the signed-in session and clears it on sign out', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) => url.endsWith('/auth/login')
      ? Response.json({ success: true, message: 'Signed in.', data: session })
      : emptyCaseList()))
    renderApp('/login')

    const user = await submitLogin()

    expect(await screen.findByRole('heading', { name: 'Cases' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Dashboard' })).toBeTruthy()
    expect(JSON.parse(localStorage.getItem(sessionKey) ?? 'null')).toEqual(session)

    await user.click(screen.getByRole('button', { name: 'Sign out' }))
    expect(await screen.findByRole('heading', { name: 'Staff sign in' })).toBeTruthy()
    expect(localStorage.getItem(sessionKey)).toBeNull()
  })

  it('restores the server role and redirects a technician away from the manager dashboard', async () => {
    const technician: UserResponse = { ...manager, name: 'Demo Technician', role: 'Technician' }
    const fetchSession = vi.fn(async (url: string, options: RequestInit) => {
      if (!url.endsWith('/auth/me')) return emptyCaseList()
      expect(new Headers(options.headers).get('Authorization')).toBe('Bearer test-token')
      return Response.json({ success: true, message: 'Current user.', data: technician })
    })
    vi.stubGlobal('fetch', fetchSession)
    localStorage.setItem(sessionKey, JSON.stringify(session))
    renderApp('/dashboard')

    expect(await screen.findByRole('heading', { name: 'Cases' })).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Dashboard' })).toBeNull()
    expect(screen.queryByRole('heading', { name: 'Dashboard' })).toBeNull()
    expect(fetchSession.mock.calls[0]?.[0]).toMatch(/\/api\/v1\/auth\/me$/)
  })
})
