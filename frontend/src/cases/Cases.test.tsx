import { cleanup, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, it, vi } from 'vitest'
import { App } from '../App'
import type { AssessmentResponse, CaseResponse, DashboardResponse, EvidenceResponse, Role, UserResponse } from '../api/types'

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
const assessment: AssessmentResponse = {
  diagnosis: 'The charging port is damaged.',
  repairNotes: '',
  partsNeeded: ['Charging port'],
  partsAvailable: true,
  estimatedCost: 195,
  estimatedDays: 6,
  explanation: 'The replacement port must be imported.',
  flagged: true,
  flagReasons: ['COST_ABOVE_RANGE', 'DAYS_ABOVE_RANGE'],
  assessedBy: technician,
  assessedAt: '2026-12-01T15:00:00Z',
}
const flaggedCase: CaseResponse = {
  ...record,
  assessment,
  aiPrediction: {
    costLow: 80, costHigh: 170, daysLow: 2, daysHigh: 5, currency: 'AZN',
    modelVersion: 'test-model',
    predictedAt: assessment.assessedAt,
  },
}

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
      <App />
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
  const confirmation = await screen.findByText(`Case created. Give the customer tracking code ${record.trackingCode}.`)
  expect(confirmation.closest('[role="status"]')).toBeTruthy()
  expect(await screen.findByRole('heading', { name: record.trackingCode })).toBeTruthy()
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

it('delivers a save conflict in a dismissible snackbar and keeps the form values', async () => {
  const message = 'A closed case cannot be edited.'
  renderCases(`/cases/${record.id}/edit`, 'Manager', (url, options) => {
    if (url.pathname === '/api/v1/users') return ok([technician])
    if (options.method === 'PUT') {
      return Response.json({ success: false, error: { code: 'CONFLICT', message } }, { status: 409 })
    }
    return ok(record)
  })
  const user = userEvent.setup()
  const device = await screen.findByRole('textbox', { name: 'Device' }) as HTMLInputElement
  await user.clear(device)
  await user.type(device, 'Updated device name')
  await user.click(screen.getByRole('button', { name: 'Save changes' }))

  const alert = await screen.findByRole('alert')
  expect(alert.textContent).toContain(message)
  expect(screen.getByRole('heading', { name: 'Edit case' })).toBeTruthy()
  expect(device.value).toBe('Updated device name')
  await user.click(within(alert).getByRole('button', { name: 'Dismiss notification' }))
  await waitFor(() => expect(screen.queryByText(message)).toBeNull())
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

it('requires the AI explanation after a 400 and preserves the assessment for resubmission', async () => {
  const sent: unknown[] = []
  const rangeMessage = 'Explanation is required because the estimate is outside the AI range (cost 80–170 AZN, days 2–5).'
  renderCases(`/cases/${record.id}`, 'Technician', (url, options) => {
    if (url.pathname !== `${caseRoute}/assessment` || options.method !== 'PUT') {
      return ok({ ...record, estimatedCompletionDate: null })
    }
    sent.push(JSON.parse(String(options.body)))
    if (sent.length === 1) {
      return Response.json({
        success: false, error: {
          code: 'VALIDATION_ERROR', message: 'Invalid request.', details: [{ field: 'explanation', message: rangeMessage }],
        },
      }, { status: 400 })
    }
    return ok(flaggedCase, 'Assessment saved. The estimate is outside the AI range and needs manager review.')
  })
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: 'Add assessment' }))
  await user.type(screen.getByRole('textbox', { name: 'Diagnosis' }), assessment.diagnosis)
  await user.type(screen.getByRole('textbox', { name: 'Part needed' }), 'Charging port{Enter}')
  expect(screen.getByText('Charging port')).toBeTruthy()
  await user.selectOptions(screen.getByRole('combobox', { name: 'Parts availability' }), 'true')
  await user.type(screen.getByRole('spinbutton', { name: 'Estimated cost (AZN)' }), '195')
  await user.type(screen.getByRole('spinbutton', { name: 'Estimated days' }), '6')
  await user.click(screen.getByRole('button', { name: 'Save assessment' }))

  const range = await screen.findByText(rangeMessage)
  expect(screen.getByText('Check the highlighted fields.')).toBeTruthy()
  expect(screen.queryByText('Invalid request.')).toBeNull()
  const explanation = screen.getByRole('textbox', { name: 'Explanation' }) as HTMLTextAreaElement
  expect(explanation.required).toBe(true)
  expect(explanation.getAttribute('aria-describedby')).toBe(range.id)
  await user.click(screen.getByRole('button', { name: 'Save assessment' }))
  expect(sent).toHaveLength(1)

  await user.type(explanation, assessment.explanation ?? '')
  await user.click(screen.getByRole('button', { name: 'Save assessment' }))
  expect(await screen.findByText('Flagged')).toBeTruthy()
  expect(screen.getByText('The cost is above the AI range.')).toBeTruthy()
  expect(screen.getByText('The estimated time is above the AI range.')).toBeTruthy()
  const comparison = within(screen.getByRole('table', { name: 'Staff estimate and AI range' }))
  expect(comparison.getByText('195 AZN')).toBeTruthy()
  expect(comparison.getByText('80–170 AZN')).toBeTruthy()
  expect(comparison.getByText('6 days')).toBeTruthy()
  expect(comparison.getByText('2–5 days')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Approve' })).toBeNull()
  expect(sent).toEqual([
    {
      diagnosis: assessment.diagnosis, repairNotes: null, partsNeeded: ['Charging port'], partsAvailable: true,
      estimatedCost: 195, estimatedDays: 6, estimatedCompletionDate: null, explanation: null,
    },
    {
      diagnosis: assessment.diagnosis, repairNotes: null, partsNeeded: ['Charging port'], partsAvailable: true,
      estimatedCost: 195, estimatedDays: 6, estimatedCompletionDate: null, explanation: assessment.explanation,
    },
  ])
})

it('lets the backend decide again once the refused estimate is changed', async () => {
  const sent: { estimatedCost: number, explanation: string | null }[] = []
  renderCases(`/cases/${record.id}`, 'Technician', (url, options) => {
    if (url.pathname !== `${caseRoute}/assessment` || options.method !== 'PUT') {
      return ok({ ...record, estimatedCompletionDate: null })
    }
    sent.push(JSON.parse(String(options.body)))
    if (sent.length === 1) {
      return Response.json({
        success: false, error: {
          code: 'VALIDATION_ERROR', message: 'Invalid request.',
          details: [{ field: 'explanation', message: 'Explanation is required because the estimate is outside the AI range.' }],
        },
      }, { status: 400 })
    }
    return ok(flaggedCase, 'Assessment saved.')
  })
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: 'Add assessment' }))
  await user.type(screen.getByRole('textbox', { name: 'Diagnosis' }), assessment.diagnosis)
  await user.selectOptions(screen.getByRole('combobox', { name: 'Parts availability' }), 'true')
  const cost = screen.getByRole('spinbutton', { name: 'Estimated cost (AZN)' })
  await user.type(cost, '195')
  await user.type(screen.getByRole('spinbutton', { name: 'Estimated days' }), '3')
  await user.click(screen.getByRole('button', { name: 'Save assessment' }))
  expect(((await screen.findByRole('textbox', { name: 'Explanation' })) as HTMLTextAreaElement).required).toBe(true)

  await user.clear(cost)
  await user.type(cost, '120')
  await user.click(screen.getByRole('button', { name: 'Save assessment' }))
  expect(await screen.findByText('Assessment saved.')).toBeTruthy()
  expect(sent.map(({ estimatedCost, explanation }) => [estimatedCost, explanation])).toEqual([[195, null], [120, null]])
})

it('shows the informational response when the assessment saves without AI', async () => {
  const saved = { ...assessment, flagged: false, flagReasons: [], estimatedCost: 0, estimatedDays: 0 }
  let sent: unknown
  renderCases(`/cases/${record.id}`, 'Manager', (url, options) => {
    if (url.pathname === `${caseRoute}/assessment`) {
      sent = JSON.parse(String(options.body))
      return ok({ ...flaggedCase, aiPrediction: null, assessment: saved }, 'Assessment saved, but the AI estimate is unavailable.')
    }
    return ok({ ...flaggedCase, assessment: saved, estimatedCompletionDate: null })
  })
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: 'Edit assessment' }))
  await user.click(screen.getByRole('button', { name: 'Save assessment' }))

  expect(await screen.findByText('Assessment saved, but the AI estimate is unavailable.')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Approve' })).toBeNull()
  expect(sent).toMatchObject({ estimatedCost: 0, estimatedDays: 0 })
})

it.each([
  ['Approve', 'Approved', 'Estimate approved.'],
  ['Reject', 'Rejected', 'Estimate rejected. The technician needs to submit a new assessment.'],
] as const)('lets a manager %s a flagged estimate with a note', async (button, decision, message) => {
  const reviewedAt = '2026-12-02T10:30:00Z'
  const note = 'Checked the supplier quote.'
  const sent: unknown[] = []
  renderCases(`/cases/${record.id}`, 'Manager', (url, options) => {
    if (url.pathname === `${caseRoute}/review` && options.method === 'POST') {
      sent.push(JSON.parse(String(options.body)))
      return ok({
        ...flaggedCase,
        needsReview: false,
        review: { decision, note, reviewedBy: { id: 'manager-id', name: 'Demo Manager' }, reviewedAt },
      }, message)
    }
    return ok(flaggedCase)
  })
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: button }))
  expect(await screen.findByText('Enter a review note of 5–1000 characters.')).toBeTruthy()
  expect(sent).toHaveLength(0)
  await user.type(screen.getByRole('textbox', { name: 'Review note' }), note)
  await user.click(screen.getByRole('button', { name: button }))

  expect(await screen.findByText(decision)).toBeTruthy()
  expect(screen.getByText(note)).toBeTruthy()
  expect(screen.getByText(/Reviewed by Demo Manager/).querySelector('time')?.dateTime).toBe(reviewedAt)
  expect(screen.queryByRole('button', { name: 'Approve' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Reject' })).toBeNull()
  expect(sent).toEqual([{ decision, note }])
  if (decision === 'Rejected') expect(screen.getByRole('button', { name: 'Submit new assessment' })).toBeTruthy()
})

it.each([
  ['FrontDesk', 'InRepair'],
  ['Manager', 'Closed'],
] as const)('keeps assessment and review read-only for %s when the case is %s', async (role, status) => {
  renderCases(`/cases/${record.id}`, role, () => ok({ ...flaggedCase, status }))
  expect(await screen.findByText('Flagged')).toBeTruthy()
  expect(screen.queryByRole('button', { name: 'Edit assessment' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Approve' })).toBeNull()
  expect(screen.queryByRole('button', { name: 'Reject' })).toBeNull()
})

it('shows manager dashboard counts and status totals from the server and links to case details', async () => {
  const dashboard: DashboardResponse = {
    counts: {
      open: 8,
      overdue: 0,
      needsReview: 1,
      byStatus: { Received: 2, Diagnosing: 3, AwaitingParts: 1, InRepair: 1, ReadyForPickup: 1, Closed: 2 },
    },
    overdue: [],
    needsReview: [{ ...record, isOverdue: false }],
    recent: [{ ...record, isOverdue: false }],
  }
  const fetchApi = renderCases('/dashboard', 'Manager', (url) => url.pathname.endsWith('/dashboard') ? ok(dashboard) : ok(record))
  const user = userEvent.setup()

  expect(await screen.findByRole('heading', { name: 'Dashboard' })).toBeTruthy()
  const counts = within(await screen.findByLabelText('Case counts'))
  expect(counts.getByText('Open cases').nextElementSibling?.textContent).toBe('8')
  expect(counts.getByText('Overdue').nextElementSibling?.textContent).toBe('0')
  expect(counts.getByText('Needs review').nextElementSibling?.textContent).toBe('1')
  expect(screen.getByText('Diagnosing').closest('li')?.textContent).toBe('Diagnosing3')
  expect(screen.getByText('No overdue cases.')).toBeTruthy()
  expect(within(screen.getByRole('region', { name: 'Cases needing review' })).getByRole('link', { name: record.trackingCode })).toBeTruthy()
  const dashboardRequest = fetchApi.mock.calls.find(([url]) => url.endsWith('/dashboard'))
  expect(new Headers(dashboardRequest?.[1].headers).get('Authorization')).toBe('Bearer test-token')

  await user.click(within(screen.getByRole('region', { name: 'Recent cases' })).getByRole('link', { name: record.trackingCode }))
  expect(await screen.findByRole('heading', { name: record.trackingCode })).toBeTruthy()
})

it('lists case evidence, uploads a photo with a note and lets only a manager delete it', async () => {
  const photo: EvidenceResponse = {
    id: 'evidence-id',
    fileName: 'screen.png',
    contentType: 'image/png',
    sizeBytes: 2048,
    note: 'Cracked screen at intake',
    uploadedBy: { id: 'tech-id', name: 'Demo Technician' },
    uploadedAt: '2024-12-01T10:00:00Z',
  }
  let evidence: EvidenceResponse[] = []
  const uploads: FormData[] = []
  const deletions: string[] = []
  renderCases(`/cases/${record.id}`, 'Manager', (url, options) => {
    if (url.pathname === `${caseRoute}/evidence/${photo.id}/file`) return new Response(new Blob(['png'], { type: 'image/png' }))
    if (url.pathname === `${caseRoute}/evidence` && options.method === 'POST') {
      uploads.push(options.body as FormData)
      evidence = [photo]
      return ok(photo, 'Evidence added.', 201)
    }
    if (url.pathname === `${caseRoute}/evidence/${photo.id}` && options.method === 'DELETE') {
      deletions.push(url.pathname)
      evidence = []
      return ok(null, 'Evidence deleted.')
    }
    if (url.pathname === `${caseRoute}/evidence`) return ok(evidence, 'Evidence retrieved.')
    return ok(record)
  })
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:evidence', revokeObjectURL: () => undefined }))
  const user = userEvent.setup()

  const section = within(await screen.findByRole('region', { name: 'Evidence' }))
  expect(await section.findByText('No evidence yet.')).toBeTruthy()

  const file = new File(['png'], 'screen.png', { type: 'image/png' })
  await user.upload(section.getByLabelText('Evidence file'), file)
  await user.type(section.getByRole('textbox', { name: 'Note (optional)' }), 'Cracked screen at intake')
  await user.click(section.getByRole('button', { name: 'Upload' }))

  expect(await screen.findByText('Evidence added.')).toBeTruthy()
  expect(await section.findByText('Cracked screen at intake')).toBeTruthy()
  expect(uploads).toHaveLength(1)
  expect((uploads[0].get('file') as File).name).toBe('screen.png')
  expect(uploads[0].get('note')).toBe('Cracked screen at intake')

  await user.click(section.getByRole('button', { name: 'Delete' }))
  expect(await screen.findByText('Evidence deleted.')).toBeTruthy()
  expect(deletions).toEqual([`${caseRoute}/evidence/${photo.id}`])
  expect(await section.findByText('No evidence yet.')).toBeTruthy()
})

it('hides evidence deletion from technicians and rejects files over 5 MB before uploading', async () => {
  const fetchApi = renderCases(`/cases/${record.id}`, 'Technician', (url) =>
    url.pathname === `${caseRoute}/evidence` ? ok([], 'Evidence retrieved.') : ok(record))
  const user = userEvent.setup()

  const section = within(await screen.findByRole('region', { name: 'Evidence' }))
  await section.findByText('No evidence yet.')
  const big = new File(['x'], 'big.png', { type: 'image/png' })
  Object.defineProperty(big, 'size', { value: 5 * 1024 * 1024 + 1 })
  await user.upload(section.getByLabelText('Evidence file'), big)
  expect(section.getByText('The file must be at most 5 MB.')).toBeTruthy()

  const calls = fetchApi.mock.calls.length
  await user.click(section.getByRole('button', { name: 'Upload' }))
  expect(fetchApi.mock.calls.length).toBe(calls)
  expect(section.queryByRole('button', { name: 'Delete' })).toBeNull()
})
