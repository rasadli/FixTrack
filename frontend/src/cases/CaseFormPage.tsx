import type { FormEvent } from 'react'
import { Alert, Box, Button, Paper, Stack, TextField, Typography } from '@mui/material'
import { Link, useNavigate, useParams } from 'react-router'
import type { CaseRequest, CaseResponse, CaseType, DeviceCategory, FieldError, UserResponse } from '../api/types'
import { useFeedback } from '../feedback/FeedbackContext'
import { casePath, caseTypeLabels, deviceCategoryLabels, fieldMessage, formText } from './caseFields'
import { ActionError, CaseSelect, QueryFeedback } from './CaseUi'
import { useApiQuery } from './useApiQuery'
import { useCaseMutation } from './useCaseMutation'

const formFields = ['customer.name', 'customer.phone', 'customer.email', 'caseType', 'deviceCategory', 'device', 'issueDescription', 'assignedTechnicianId']

function validateCase(body: CaseRequest) {
  const errors: FieldError[] = []
  const { name, phone, email } = body.customer
  for (const [field, label, value, min, max] of [
    ['customer.name', 'Customer name', name, 2, 100],
    ['device', 'Device', body.device, 2, 100],
    ['issueDescription', 'Issue description', body.issueDescription, 10, 1000],
  ] as const) {
    if (value.length < min || value.length > max) {
      errors.push({ field, message: `${label} must be between ${min} and ${max} characters.` })
    }
  }
  if (!/^\+?(?:[\s()-]*\d){7,15}[\s()-]*$/.test(phone)) {
    errors.push({ field: 'customer.phone', message: 'Enter 7–15 digits. A leading +, spaces, dashes, and brackets are allowed.' })
  }
  if (email && (email.length > 254 || !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email))) {
    errors.push({ field: 'customer.email', message: 'Enter a valid email address.' })
  }
  if (!Object.hasOwn(caseTypeLabels, body.caseType)) {
    errors.push({ field: 'caseType', message: 'Select a case type.' })
  }
  if (!Object.hasOwn(deviceCategoryLabels, body.deviceCategory)) {
    errors.push({ field: 'deviceCategory', message: 'Select a device category.' })
  }
  return errors
}

function CaseForm({ record, technicians }: { record?: CaseResponse; technicians: UserResponse[] }) {
  const navigate = useNavigate()
  const notify = useFeedback()
  const { pending, problem, setProblem, submit } = useCaseMutation({ toastRequestErrors: true })
  const assignmentOptions = technicians.map(({ id, name }) => [id, name] as const)
  const assigned = record?.assignedTechnician
  if (assigned && !technicians.some(({ id }) => id === assigned.id)) {
    assignmentOptions.push([assigned.id, assigned.name])
  }
  const details = problem?.details ?? []
  const returnPath = record ? casePath(record.id) : '/cases'

  function fieldProps(name: string, defaultValue = '') {
    const message = fieldMessage(details, name)
    return { name, defaultValue, error: Boolean(message), helperText: message }
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending) return

    const fields = new FormData(event.currentTarget)
    const body: CaseRequest = {
      caseType: formText(fields, 'caseType') as CaseType,
      customer: {
        name: formText(fields, 'customer.name'),
        phone: formText(fields, 'customer.phone'),
        email: formText(fields, 'customer.email') || null,
      },
      deviceCategory: formText(fields, 'deviceCategory') as DeviceCategory,
      device: formText(fields, 'device'),
      issueDescription: formText(fields, 'issueDescription'),
      assignedTechnicianId: formText(fields, 'assignedTechnicianId') || null,
    }
    const errors = validateCase(body)
    if (errors.length > 0) {
      setProblem({ message: 'Check the highlighted fields.', details: errors })
      return
    }

    const result = await submit<CaseResponse>(returnPath, record ? 'PUT' : 'POST', body)
    if (!result) return

    const trackingCode = record ? undefined : result.data.trackingCode
    notify(trackingCode ? `${result.message} Give the customer tracking code ${trackingCode}.` : result.message)
    navigate(casePath(result.data.id), {
      replace: true,
      state: trackingCode ? { createdTrackingCode: trackingCode } : undefined,
    })
  }

  return (
    <Paper variant="outlined" component="form" onSubmit={save} noValidate aria-busy={pending} sx={{ p: { xs: 2, sm: 3 } }}>
      <Stack spacing={2.5}>
        {problem && <ActionError {...problem} fields={formFields} />}
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))' } }}>
          <TextField label="Customer name" autoComplete="name" required {...fieldProps('customer.name', record?.customer.name)} />
          <TextField label="Customer phone" type="tel" autoComplete="tel" required {...fieldProps('customer.phone', record?.customer.phone)} />
          <TextField label="Customer email" type="email" autoComplete="email" {...fieldProps('customer.email', record?.customer.email ?? '')} />
          <CaseSelect
            label="Case type"
            name="caseType"
            required
            emptyLabel="Select a case type"
            options={Object.entries(caseTypeLabels)}
            defaultValue={record?.caseType}
            error={fieldMessage(details, 'caseType')}
          />
          <CaseSelect
            label="Device category"
            name="deviceCategory"
            required
            emptyLabel="Select a category"
            options={Object.entries(deviceCategoryLabels)}
            defaultValue={record?.deviceCategory}
            error={fieldMessage(details, 'deviceCategory')}
          />
          <TextField label="Device" required {...fieldProps('device', record?.device)} />
          <CaseSelect
            label="Assigned technician"
            name="assignedTechnicianId"
            emptyLabel="Unassigned"
            options={assignmentOptions}
            defaultValue={assigned?.id}
            error={fieldMessage(details, 'assignedTechnicianId')}
          />
        </Box>
        <TextField
          label="Issue description"
          required
          multiline
          minRows={3}
          {...fieldProps('issueDescription', record?.issueDescription)}
        />
        <Stack direction="row" gap={1} flexWrap="wrap">
          <Button type="submit" variant="contained" disabled={pending}>
            {pending ? 'Saving…' : record ? 'Save changes' : 'Create case'}
          </Button>
          <Button component={Link} to={returnPath} disabled={pending}>Cancel</Button>
        </Stack>
      </Stack>
    </Paper>
  )
}

export default function CaseFormPage() {
  const { id } = useParams()
  const { result: existing, ...caseFeedback } = useApiQuery<CaseResponse>(id ? casePath(id) : null)
  const closed = existing?.data.status === 'Closed'
  const { result: users, ...userFeedback } = useApiQuery<UserResponse[]>('/users?role=Technician')

  return (
    <Stack spacing={2.5} sx={{ maxWidth: 860 }}>
      <Button component={Link} to={id ? casePath(id) : '/cases'} sx={{ alignSelf: 'flex-start' }}>
        {id ? 'Back to case' : 'Back to cases'}
      </Button>
      <Typography component="h1" variant="h4" fontWeight={700}>{id ? 'Edit case' : 'New case'}</Typography>
      <QueryFeedback {...caseFeedback} />
      {closed ? (
        <Alert severity="warning">This case is closed and cannot be edited.</Alert>
      ) : (
        <>
          <QueryFeedback {...userFeedback} />
          {users && (!id || existing) && (
            <CaseForm key={id ?? 'new'} record={existing?.data} technicians={users.data} />
          )}
        </>
      )}
    </Stack>
  )
}
