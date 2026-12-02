import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { App } from './App'
import type { PublicTrackingResponse, UserResponse } from './api/types'

const manager: UserResponse = {
  id: 'manager-id',
  name: 'Demo Manager',
  email: 'manager@example.test',
  role: 'Manager',
}
const session = { token: 'test-token', expiresAt: '2099-01-01T00:00:00Z', user: manager }
const sessionKey = 'fixtrack.session'
const publicCase: PublicTrackingResponse = {
  trackingCode: 'FT-84A2',
  device: 'Lenovo ThinkPad T14',
  caseType: 'Repair',
  status: 'Closed',
  createdAt: '2024-12-01T09:00:00Z',
  estimatedCompletionDate: '2024-12-05',
  estimatedCost: 0,
  outcome: 'Repaired',
  closedAt: '2024-12-04T15:00:00Z',
  statusHistory: [{ status: 'Received', at: '2024-12-01T09:00:00Z' }, { status: 'Closed', at: '2024-12-04T15:00:00Z' }],
}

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
      <App />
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
    expect(fetchSession.mock.calls.some(([url]) => url.endsWith('/dashboard'))).toBe(false)
  })
})

describe('public tracking', () => {
  it('links to tracking from the sign-in screen', async () => {
    renderApp('/login')
    await userEvent.setup().click(screen.getByRole('link', { name: 'Track a case' }))

    expect(await screen.findByRole('heading', { name: 'Track a case' })).toBeTruthy()
  })

  it('looks up a case without restoring a saved staff session or sending its token', async () => {
    localStorage.setItem(sessionKey, JSON.stringify(session))
    const fetchTracking = vi.fn<(url: string, options: RequestInit) => Promise<Response>>().mockImplementation(async () => Response.json({
      success: true,
      message: 'Case status retrieved.',
      data: {
        ...publicCase,
        customer: { name: 'Private customer name' },
        assignedTechnician: { name: 'Private staff name' },
      },
    }))
    vi.stubGlobal('fetch', fetchTracking)
    renderApp('/track')
    const user = userEvent.setup()
    await user.type(await screen.findByRole('textbox', { name: 'Tracking code' }), ' ft-84a2 ')
    await user.click(screen.getByRole('button', { name: 'Track case' }))

    expect(await screen.findByRole('heading', { name: 'FT-84A2' })).toBeTruthy()
    expect(screen.getByText('Lenovo ThinkPad T14')).toBeTruthy()
    expect(screen.getByText('0 AZN')).toBeTruthy()
    expect(screen.getByText('Repaired')).toBeTruthy()
    expect(screen.getByText('Received').closest('li')?.querySelector('time')?.dateTime).toBe(publicCase.createdAt)
    expect(screen.queryByText('Private customer name')).toBeNull()
    expect(screen.queryByText('Private staff name')).toBeNull()
    expect(fetchTracking).toHaveBeenCalledTimes(1)
    const [url, options] = fetchTracking.mock.calls[0]
    expect(new URL(url).pathname).toBe('/api/v1/public/track/FT-84A2')
    expect(new Headers(options.headers).has('Authorization')).toBe(false)
  })

  it.each([
    [404, 'NOT_FOUND', /Check the code on your receipt/],
    [429, 'TOO_MANY_REQUESTS', /Wait a minute before trying again/],
  ] as const)('explains tracking error %s and removes the previous result', async (status, code, message) => {
    const fetchTracking = vi.fn()
      .mockResolvedValueOnce(Response.json({
        success: true,
        message: 'Case status retrieved.',
        data: {
          ...publicCase,
          status: 'InRepair',
          estimatedCompletionDate: undefined,
          estimatedCost: undefined,
          outcome: undefined,
          closedAt: undefined,
        },
      }))
      .mockResolvedValueOnce(Response.json({ success: false, error: { code, message: 'Request failed.' } }, { status }))
    vi.stubGlobal('fetch', fetchTracking)
    renderApp('/track')
    const user = userEvent.setup()
    const input = await screen.findByRole('textbox', { name: 'Tracking code' })
    await user.type(input, 'FT-84A2')
    await user.click(screen.getByRole('button', { name: 'Track case' }))

    expect(await screen.findByRole('heading', { name: 'FT-84A2' })).toBeTruthy()
    expect(screen.queryByText('Estimated cost')).toBeNull()
    expect(screen.queryByText('Estimated completion')).toBeNull()
    expect(screen.queryByText('Outcome')).toBeNull()

    await user.clear(input)
    await user.type(input, 'FT-AAAA')
    await user.click(screen.getByRole('button', { name: 'Track case' }))
    expect((await screen.findByRole('alert')).textContent).toMatch(message)
    expect(screen.queryByRole('heading', { name: 'FT-84A2' })).toBeNull()
  })
})
