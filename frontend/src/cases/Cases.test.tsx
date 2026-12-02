import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { App } from '../App'
import type { CaseResponse, Role, UserResponse } from '../api/types'
import { AuthProvider } from '../auth/AuthProvider'

const technician: UserResponse = { id: 'tech-id', name: 'Demo Technician', email: 'tech@example.test', role: 'Technician' }
const record: CaseResponse = {
  id: 'case-id',
  trackingCode: 'FT-84A2',
  caseType: 'Repair',
  status: 'Received',
  customer: { name: 'Demo Customer', phone: '+994501234567', email: null },
  deviceCategory: 'Laptop',
  device: 'Lenovo ThinkPad',
  assignedTechnician: technician,
  issueDescription: 'The laptop does not charge.',
  createdAt: '2024-12-01T09:00:00Z',
  createdBy: { id: 'staff-id', name: 'Demo Staff' },
  updatedAt: null,
  estimatedCompletionDate: '2026-12-05',
  completedAt: null,
  closedAt: null,
  outcome: null,
  isOverdue: true,
  needsReview: true,
  assessment: null,
  review: null,
  aiPrediction: null,
  statusHistory: [{ status: 'Received', changedBy: { id: 'staff-id', name: 'Demo Staff' }, changedAt: '2024-12-01T09:00:00Z', note: null }],
}
const route = '/api/v1/cases'
const caseRoute = `${route}/${record.id}`

function ok(data: unknown, message = 'Retrieved.', status = 200) {
  return Response.json({ success: true, message, data }, { status })
}

function caseList(page = 1, total = 1) {
  return Response.json({
    success: true,
    message: 'Cases retrieved.',
    data: total > 0 ? [record] : [],
    meta: { page, perPage: 10, total, totalPages: Math.ceil(total / 10) },
  })
}

function renderCases(path: string, role: Role, handler: (url: URL, options: RequestInit) => Response) {
  const user: UserResponse = { id: 'staff-id', name: 'Demo Staff', email: 'staff@example.test', role }
  localStorage.setItem('fixtrack.session', JSON.stringify({ token: 'test-token', expiresAt: '2099-01-01T00:00:00Z', user }))
  const fetchApi = vi.fn(async (input: string, options: RequestInit) => {
    const url = new URL(input)
    if (url.pathname === '/api/v1/auth/me') return ok(user)
    return handler(url, options)
  })
  vi.stubGlobal('fetch', fetchApi)
  render(
    <MemoryRouter initialEntries={[path]}>
      <AuthProvider><App /></AuthProvider>
    </MemoryRouter>,
  )
  return fetchApi
}

afterEach(() => {
  cleanup()
  localStorage.clear()
  vi.unstubAllGlobals()
})

it('applies technician defaults and sends all filters with the requested server page', async () => {
  const fetchApi = renderCases('/cases', 'Technician', (url) => caseList(Number(url.searchParams.get('page')), 21))
  const user = userEvent.setup()

  expect(await screen.findByRole('link', { name: record.trackingCode })).toBeTruthy()
  expect(screen.getByText('Overdue')).toBeTruthy()
  expect(screen.getByText('Needs review')).toBeTruthy()
  expect(screen.queryByRole('link', { name: 'New case' })).toBeNull()
  const assigned = screen.getByLabelText('Assigned to me') as HTMLInputElement
  expect(assigned.checked).toBe(true)
  expect(new URL(fetchApi.mock.calls[1][0]).searchParams.get('assignedToMe')).toBe('true')

  await user.click(assigned)
  await user.type(screen.getByRole('textbox', { name: 'Search cases' }), 'Lenovo')
  await user.type(screen.getByRole('textbox', { name: 'Tracking code' }), record.trackingCode)
  await user.selectOptions(screen.getByRole('combobox', { name: 'Status' }), 'Received')
  await user.click(screen.getByRole('button', { name: 'Apply filters' }))
  await user.click(await screen.findByRole('button', { name: 'Go to page 2' }))

  await waitFor(() => {
    const url = new URL(fetchApi.mock.lastCall![0])
    expect(Object.fromEntries(url.searchParams)).toEqual({
      page: '2', perPage: '10', assignedToMe: 'false', q: 'Lenovo', trackingCode: record.trackingCode, status: 'Received',
    })
  })
})

it('maps API validation to the customer field and shows the generated tracking code after creation', async () => {
  const sent: unknown[] = []
  renderCases('/cases/new', 'FrontDesk', (url, options) => {
    if (url.pathname === '/api/v1/users') return ok([technician])
    if (url.pathname === route && options.method === 'POST') {
      sent.push(JSON.parse(String(options.body)))
      if (sent.length === 1) {
        return Response.json({
          success: false,
          error: {
            code: 'VALIDATION_ERROR', message: 'Invalid request.',
            details: [{ field: 'customer.phone', message: 'Check the customer phone number.' }],
          },
        }, { status: 400 })
      }
      return ok(record, 'Case created.', 201)
    }
    return ok(record)
  })
  const user = userEvent.setup()
  const create = await screen.findByRole('button', { name: 'Create case' })
  await user.click(create)
  expect(await screen.findByText('Check the highlighted fields.')).toBeTruthy()
  expect(sent).toHaveLength(0)

  await user.type(screen.getByRole('textbox', { name: 'Customer name' }), record.customer.name)
  await user.type(screen.getByRole('textbox', { name: 'Customer phone' }), '+994 (50) 123-45-67')
  await user.selectOptions(screen.getByRole('combobox', { name: 'Case type' }), record.caseType)
  await user.selectOptions(screen.getByRole('combobox', { name: 'Device category' }), record.deviceCategory)
  await user.type(screen.getByRole('textbox', { name: 'Device' }), record.device)
  await user.type(screen.getByRole('textbox', { name: 'Issue description' }), record.issueDescription)
  await user.selectOptions(screen.getByRole('combobox', { name: 'Assigned technician' }), technician.id)
  await user.click(create)

  const phone = screen.getByRole('textbox', { name: 'Customer phone' })
  const feedback = await screen.findByText('Check the customer phone number.')
  expect(phone.getAttribute('aria-describedby')).toBe(feedback.id)
  await user.click(create)
  expect((await screen.findByRole('alert')).textContent).toContain(record.trackingCode)
  expect(sent[1]).toEqual({
    caseType: record.caseType,
    customer: { name: record.customer.name, phone: '+994 (50) 123-45-67', email: null },
    deviceCategory: record.deviceCategory,
    device: record.device,
    issueDescription: record.issueDescription,
    assignedTechnicianId: technician.id,
  })
})

it('prefills edit and sends null when a technician is removed', async () => {
  let put: unknown
  renderCases(`/cases/${record.id}/edit`, 'Manager', (url, options) => {
    if (url.pathname === '/api/v1/users') return ok([technician])
    if (options.method === 'PUT') put = JSON.parse(String(options.body))
    return ok(record, 'Case updated.')
  })
  const user = userEvent.setup()
  const selector = await screen.findByRole('combobox', { name: 'Assigned technician' }) as HTMLSelectElement
  expect(selector.value).toBe(technician.id)
  expect((screen.getByRole('textbox', { name: 'Customer name' }) as HTMLInputElement).value).toBe(record.customer.name)

  await user.selectOptions(selector, '')
  await user.click(screen.getByRole('button', { name: 'Save changes' }))

  expect(await screen.findByRole('heading', { name: record.trackingCode })).toBeTruthy()
  expect(put).toMatchObject({ assignedTechnicianId: null })
})

it('updates the case after a status change, closes it, and asks for confirmation before deleting it', async () => {
  const changes: { path: string; method: string | undefined; body: unknown }[] = []
  renderCases(`/cases/${record.id}`, 'Manager', (url, options) => {
    if (url.pathname === route) return caseList(1, 0)
    if (options.method === 'GET') return ok(record)
    const body = options.body ? JSON.parse(String(options.body)) : undefined
    changes.push({ path: url.pathname, method: options.method, body })
    if (url.pathname.endsWith('/status')) {
      return ok({
        ...record,
        status: 'Diagnosing',
        statusHistory: [...record.statusHistory, { ...record.statusHistory[0], status: 'Diagnosing', note: 'Started diagnostics.' }],
      }, 'Status changed.')
    }
    if (url.pathname.endsWith('/close')) return ok({ ...record, status: 'Closed', outcome: 'Repaired' }, 'Case closed.')
    return ok(null, 'Case deleted.')
  })
  const user = userEvent.setup()

  await user.click(await screen.findByRole('button', { name: 'Change status' }))
  const statusDialog = within(await screen.findByRole('dialog', { name: 'Change status' }))
  const status = statusDialog.getByRole('combobox', { name: 'New status' })
  expect(within(status).queryByRole('option', { name: 'Closed' })).toBeNull()
  expect(within(status).queryByRole('option', { name: 'Received' })).toBeNull()
  await user.selectOptions(status, 'Diagnosing')
  await user.type(statusDialog.getByRole('textbox', { name: 'Note (optional)' }), 'Started diagnostics.')
  await user.click(statusDialog.getByRole('button', { name: 'Change status' }))
  expect(await screen.findByText('Started diagnostics.')).toBeTruthy()

  await user.click(screen.getByRole('button', { name: 'Close case' }))
  const closeDialog = within(await screen.findByRole('dialog', { name: 'Close case' }))
  await user.selectOptions(closeDialog.getByRole('combobox', { name: 'Outcome' }), 'Repaired')
  const completedAt = '2024-12-01T15:00:00'
  fireEvent.change(closeDialog.getByLabelText('Completion time (optional)'), { target: { value: completedAt } })
  await user.click(closeDialog.getByRole('button', { name: 'Close case' }))
  expect(await screen.findByText('Case closed.')).toBeTruthy()
  expect(screen.queryByRole('link', { name: 'Edit case' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Change status' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Close case' })).toBeNull()

  await user.click(screen.getByRole('button', { name: 'Delete case' }))
  const deleteDialog = within(await screen.findByRole('dialog', { name: 'Delete case' }))
  expect(changes).toHaveLength(2)
  await user.click(deleteDialog.getByRole('button', { name: 'Delete case' }))
  expect(await screen.findByText('Case deleted.')).toBeTruthy()
  expect(changes).toEqual([
    { path: `${caseRoute}/status`, method: 'POST', body: { status: 'Diagnosing', note: 'Started diagnostics.' } },
    { path: `${caseRoute}/close`, method: 'POST', body: { outcome: 'Repaired', completedAt: new Date(completedAt).toISOString() } },
    { path: caseRoute, method: 'DELETE', body: undefined },
  ])
})

it('keeps case edit operations out of technician routes', async () => {
  const fetchApi = renderCases(`/cases/${record.id}/edit`, 'Technician', () => caseList())
  expect(await screen.findByRole('heading', { name: 'Cases' })).toBeTruthy()
  expect(screen.queryByRole('heading', { name: 'Edit case' })).toBeNull()
  expect(fetchApi.mock.calls.some(([url]) => new URL(url).pathname === '/api/v1/users')).toBe(false)
})
