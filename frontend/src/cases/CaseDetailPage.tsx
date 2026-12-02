import { useState } from 'react'
import { Alert, Box, Button, Paper, Stack, Typography } from '@mui/material'
import { Link, Navigate, useLocation, useNavigate, useParams } from 'react-router'
import type { ApiResult, CaseResponse } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { CaseActionDialog } from './CaseActionDialog'
import type { CaseAction } from './CaseActionDialog'
import { CaseAssessmentSection } from './CaseAssessmentSection'
import {
  caseEditorRoles, casePath, deviceCategoryLabels, formatDate, formatDateTime, outcomeLabels, statusLabels,
} from './caseFields'
import { CaseStatusBadges, QueryFeedback } from './CaseUi'
import { useApiQuery } from './useApiQuery'
import { useCaseMutation } from './useCaseMutation'

function CaseFacts({ heading, facts }: { heading: string; facts: [string, string][] }) {
  return (
    <Paper component="section" variant="outlined" sx={{ p: 2.5, minWidth: 0 }}>
      <Typography component="h2" variant="h6">{heading}</Typography>
      <Box component="dl" sx={{ display: 'grid', gap: 1.5, m: 0, mt: 2 }}>
        {facts.map(([label, value]) => (
          <Box key={label}>
            <Typography component="dt" variant="body2" color="text.secondary">{label}</Typography>
            <Typography component="dd" sx={{ m: 0, overflowWrap: 'anywhere' }}>{value}</Typography>
          </Box>
        ))}
      </Box>
    </Paper>
  )
}

function CaseDetails({ id }: { id: string }) {
  const auth = useAuth()
  const navigate = useNavigate()
  const { state } = useLocation()
  const { result, replace, ...feedback } = useApiQuery<CaseResponse>(casePath(id))
  const assessmentMutation = useCaseMutation()
  const [action, setAction] = useState<CaseAction>()
  const [actionMessage, setActionMessage] = useState<string>()

  const record = result?.data
  const role = auth.status === 'signed-in' ? auth.user.role : undefined
  const canEdit = role && caseEditorRoles.includes(role)
  const canDelete = role === 'Manager'
  const open = record?.status !== 'Closed'
  const message: unknown = actionMessage ?? state?.caseMessage
  const createdCode: unknown = actionMessage ? undefined : state?.createdTrackingCode

  function showUpdate(updated: ApiResult<CaseResponse>) {
    replace(updated)
    setActionMessage(updated.message)
    setAction(undefined)
  }

  function showDeletion(message: string) {
    navigate('/cases', { replace: true, state: { caseMessage: message } })
  }

  return (
    <Stack spacing={2.5}>
      <Button component={Link} to="/cases" sx={{ alignSelf: 'flex-start' }}>Back to cases</Button>
      <Typography component="h1" variant="h4" fontWeight={700}>{record?.trackingCode ?? 'Case details'}</Typography>
      {typeof message === 'string' && (
        <Alert severity="success">
          {message}
          {typeof createdCode === 'string' && <> Give the customer tracking code <strong>{createdCode}</strong>.</>}
        </Alert>
      )}
      <QueryFeedback {...feedback} />
      {record && (
        <>
          <Stack direction={{ xs: 'column', sm: 'row' }} justifyContent="space-between" alignItems={{ xs: 'flex-start', sm: 'center' }} gap={1.5}>
            <CaseStatusBadges record={record} />
            <Stack direction="row" gap={0.75} flexWrap="wrap">
              {open && <Button variant="outlined" disabled={assessmentMutation.pending} onClick={() => setAction('status')}>Change status</Button>}
              {open && canEdit && <Button component={Link} to={`${casePath(id)}/edit`} disabled={assessmentMutation.pending}>Edit case</Button>}
              {open && canEdit && <Button disabled={assessmentMutation.pending} onClick={() => setAction('close')}>Close case</Button>}
              {canDelete && <Button color="error" disabled={assessmentMutation.pending} onClick={() => setAction('delete')}>Delete case</Button>}
            </Stack>
          </Stack>

          <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'repeat(2, minmax(0, 1fr))' } }}>
            <CaseFacts heading="Customer" facts={[
              ['Name', record.customer.name],
              ['Phone', record.customer.phone],
              ['Email', record.customer.email ?? '—'],
            ]} />
            <CaseFacts heading="Device and case" facts={[
              ['Device', record.device],
              ['Category', deviceCategoryLabels[record.deviceCategory]],
              ['Type', record.caseType],
              ['Assigned technician', record.assignedTechnician?.name ?? 'Unassigned'],
              ['Estimated completion', formatDate(record.estimatedCompletionDate)],
              ...(record.outcome ? [['Outcome', outcomeLabels[record.outcome]] as [string, string]] : []),
              ...(record.completedAt ? [['Completed', formatDateTime(record.completedAt)] as [string, string]] : []),
              ...(record.closedAt ? [['Closed', formatDateTime(record.closedAt)] as [string, string]] : []),
            ]} />
          </Box>

          <Paper component="section" variant="outlined" sx={{ p: 2.5 }}>
            <Typography component="h2" variant="h6">Reported issue</Typography>
            <Typography sx={{ mt: 1, whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{record.issueDescription}</Typography>
          </Paper>

          <CaseAssessmentSection record={record} role={role} mutation={assessmentMutation} onUpdate={replace} />

          <Paper component="section" variant="outlined" sx={{ p: 2.5 }}>
            <Typography component="h2" variant="h6">Status history</Typography>
            <Box component="ol" sx={{ listStyle: 'none', m: 0, mt: 2, pl: 2, borderLeft: 2, borderColor: 'divider' }}>
              {record.statusHistory.map((entry, index) => (
                <Box component="li" key={`${entry.changedAt}-${index}`} sx={{ '&:not(:last-child)': { mb: 2 } }}>
                  <Typography fontWeight={700}>{statusLabels[entry.status]}</Typography>
                  <Typography variant="body2" color="text.secondary">
                    {entry.changedBy.name} · <time dateTime={entry.changedAt}>{formatDateTime(entry.changedAt)}</time>
                  </Typography>
                  {entry.note && <Typography sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{entry.note}</Typography>}
                </Box>
              ))}
            </Box>
          </Paper>

          {action && (
            <CaseActionDialog action={action} record={record} onCancel={() => setAction(undefined)} onUpdate={showUpdate} onDelete={showDeletion} />
          )}
        </>
      )}
    </Stack>
  )
}

export default function CaseDetailPage() {
  const { id } = useParams()
  return id ? <CaseDetails key={id} id={id} /> : <Navigate to="/cases" replace />
}
