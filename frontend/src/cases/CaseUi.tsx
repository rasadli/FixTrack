import { useId } from 'react'
import { Alert, Button, Chip, LinearProgress, Stack, TextField, Typography } from '@mui/material'
import type { FieldError, CaseSummaryResponse } from '../api/types'
import { statusLabels } from './caseFields'

export function CaseStatusBadges({ record }: { record: CaseSummaryResponse }) {
  return (
    <Stack direction="row" gap={0.75} flexWrap="wrap">
      <Chip size="small" label={statusLabels[record.status]} color={record.status === 'Closed' ? 'default' : 'primary'} />
      {record.isOverdue && <Chip size="small" label="Overdue" color="error" variant="outlined" />}
      {record.needsReview && <Chip size="small" label="Needs review" color="warning" variant="outlined" />}
    </Stack>
  )
}

interface CaseSelectProps {
  label: string
  name: string
  options: readonly (readonly [string, string])[]
  defaultValue?: string
  emptyLabel: string
  required?: boolean
  error?: string
}

export function CaseSelect({ label, name, options, defaultValue = '', emptyLabel, required, error }: CaseSelectProps) {
  const id = useId()
  return (
    <TextField
      id={id}
      name={name}
      label={label}
      select
      fullWidth
      required={required}
      defaultValue={defaultValue}
      error={Boolean(error)}
      helperText={error}
      slotProps={{ select: { native: true }, inputLabel: { shrink: true } }}
    >
      <option value="" disabled={required}>{emptyLabel}</option>
      {options.map(([value, text]) => <option key={value} value={value}>{text}</option>)}
    </TextField>
  )
}

export function QueryFeedback({
  loading,
  error,
  retry,
  loadingLabel = 'Loading cases',
}: {
  loading: boolean
  error?: string
  retry: () => void
  loadingLabel?: string
}) {
  if (loading) return <LinearProgress aria-label={loadingLabel} />
  if (!error) return null
  return (
    <Alert severity="error" action={<Button color="inherit" onClick={retry}>Retry</Button>}>
      {error}
    </Alert>
  )
}

export function ActionError({
  message,
  details,
  fields = [],
}: {
  message: string
  details: FieldError[]
  fields?: readonly string[]
}) {
  const otherDetails = details.filter(({ field }) => !fields.includes(field))
  return (
    <Alert severity="error">
      {message}
      {otherDetails.map(({ field, message }, index) => (
        <Typography key={`${field}-${index}`} variant="body2">{message}</Typography>
      ))}
    </Alert>
  )
}
