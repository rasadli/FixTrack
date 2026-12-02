import type { FormEvent } from 'react'
import { Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material'
import type { ApiResult, CaseOutcome, CaseResponse, ChangeStatusRequest, CloseCaseRequest, FieldError } from '../api/types'
import { casePath, fieldMessage, formText, outcomeLabels, statusLabels } from './caseFields'
import { ActionError, CaseSelect } from './CaseUi'
import { useCaseMutation } from './useCaseMutation'

export type CaseAction = 'status' | 'close' | 'delete'

const titles: Record<CaseAction, string> = {
  status: 'Change status',
  close: 'Close case',
  delete: 'Delete case',
}

const actionFields: Record<CaseAction, string[]> = {
  status: ['status', 'note'],
  close: ['outcome', 'completedAt'],
  delete: [],
}

interface CaseActionDialogProps {
  action: CaseAction
  record: CaseResponse
  onCancel: () => void
  onUpdate: (result: ApiResult<CaseResponse>) => void
  onDelete: (message: string) => void
}

export function CaseActionDialog({ action, record, onCancel, onUpdate, onDelete }: CaseActionDialogProps) {
  const { pending, problem, setProblem, submit } = useCaseMutation()
  const details = problem?.details ?? []
  const noteError = fieldMessage(details, 'note')
  const completionError = fieldMessage(details, 'completedAt')
  const statusOptions = Object.entries(statusLabels).filter(([status]) => status !== record.status && status !== 'Closed')

  function rejectField(field: string, message: string) {
    const details: FieldError[] = [{ field, message }]
    setProblem({ message: 'Check the highlighted field.', details })
  }

  async function apply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending) return

    const path = casePath(record.id)
    const fields = new FormData(event.currentTarget)
    if (action === 'delete') {
      const result = await submit<null>(path, 'DELETE')
      if (result) onDelete(result.message)
      return
    }

    if (action === 'status') {
      const status = formText(fields, 'status') as ChangeStatusRequest['status']
      if (!statusOptions.some(([key]) => key === status)) {
        rejectField('status', 'Select a different status.')
        return
      }
      const note = formText(fields, 'note')
      if (note.length > 500) {
        rejectField('note', 'The note can contain at most 500 characters.')
        return
      }
      const body: ChangeStatusRequest = { status, note: note || null }
      const result = await submit<CaseResponse>(`${path}/status`, 'POST', body)
      if (result) onUpdate(result)
      return
    }

    const outcome = formText(fields, 'outcome') as CaseOutcome
    if (!Object.hasOwn(outcomeLabels, outcome)) {
      rejectField('outcome', 'Select a case outcome.')
      return
    }
    const completedAt = formText(fields, 'completedAt')
    const completionTime = completedAt ? new Date(completedAt) : null
    const timestamp = completionTime?.getTime()
    if (timestamp !== undefined && (!Number.isFinite(timestamp) || timestamp < Date.parse(record.createdAt) || timestamp > Date.now())) {
      rejectField('completedAt', 'Use a time between the case creation time and now.')
      return
    }
    const body: CloseCaseRequest = { outcome, completedAt: completionTime?.toISOString() ?? null }
    const result = await submit<CaseResponse>(`${path}/close`, 'POST', body)
    if (result) onUpdate(result)
  }

  return (
    <Dialog open fullWidth maxWidth="xs" onClose={pending ? undefined : onCancel} aria-labelledby="case-action-title">
      <form onSubmit={apply} noValidate aria-busy={pending}>
        <DialogTitle id="case-action-title">{titles[action]}</DialogTitle>
        <DialogContent>
          <Stack spacing={2} sx={{ pt: 1 }}>
            {problem && <ActionError {...problem} fields={actionFields[action]} />}
            {action === 'status' && (
              <>
                <CaseSelect label="New status" name="status" options={statusOptions} emptyLabel="Select a status" required error={fieldMessage(details, 'status')} />
                <TextField label="Note (optional)" name="note" multiline minRows={2} error={Boolean(noteError)} helperText={noteError} />
              </>
            )}
            {action === 'close' && (
              <>
                <CaseSelect label="Outcome" name="outcome" options={Object.entries(outcomeLabels)} emptyLabel="Select an outcome" required error={fieldMessage(details, 'outcome')} />
                <TextField
                  label="Completion time (optional)"
                  name="completedAt"
                  type="datetime-local"
                  slotProps={{ inputLabel: { shrink: true }, htmlInput: { step: 1 } }}
                  error={Boolean(completionError)}
                  helperText={completionError ?? 'Uses your local time.'}
                />
              </>
            )}
            {action === 'delete' && (
              <Typography>Permanently delete {record.trackingCode} and its history?</Typography>
            )}
          </Stack>
        </DialogContent>
        <DialogActions>
          <Button onClick={onCancel} disabled={pending}>Cancel</Button>
          <Button type="submit" variant="contained" color={action === 'delete' ? 'error' : 'primary'} disabled={pending}>
            {pending ? 'Saving…' : titles[action]}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  )
}
