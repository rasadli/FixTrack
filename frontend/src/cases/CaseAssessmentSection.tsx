import { useState } from 'react'
import { Button, Chip, Paper, Stack, TextField, Typography } from '@mui/material'
import type { ApiResult, CaseResponse, ReviewDecision, ReviewRequest, Role } from '../api/types'
import { useFeedback } from '../feedback/FeedbackContext'
import { AssessmentForm } from './AssessmentForm'
import { AssessmentSummary } from './AssessmentSummary'
import { casePath, fieldMessage, formatDateTime } from './caseFields'
import { ActionError } from './CaseUi'
import type { useCaseMutation } from './useCaseMutation'

interface AssessmentSectionProps {
  record: CaseResponse
  role: Role | undefined
  mutation: ReturnType<typeof useCaseMutation>
  onUpdate: (result: ApiResult<CaseResponse>) => void
}

function ReviewCard({
  record,
  mutation,
  onSaved,
}: {
  record: CaseResponse
  mutation: AssessmentSectionProps['mutation']
  onSaved: AssessmentSectionProps['onUpdate']
}) {
  const { problem, pending, setProblem, submit } = mutation
  const [note, setNote] = useState('')
  const noteError = fieldMessage(problem?.details ?? [], 'note')

  async function decide(decision: ReviewDecision) {
    if (pending) return
    const text = note.trim()
    if (text.length < 5 || text.length > 1000) {
      setProblem({
        message: 'Check the review note.',
        details: [{ field: 'note', message: 'Enter a review note of 5–1000 characters.' }],
      })
      return
    }

    const body: ReviewRequest = { decision, note: text }
    const result = await submit<CaseResponse>(`${casePath(record.id)}/review`, 'POST', body)
    if (result) onSaved(result)
  }

  return (
    <Paper component="section" variant="outlined" sx={{ p: 2.5 }}>
      <Stack spacing={2} aria-busy={pending}>
        <Typography component="h2" variant="h6">Manager review</Typography>
        {problem && <ActionError {...problem} fields={['note']} />}
        <TextField
          label="Review note"
          value={note}
          onChange={(event) => setNote(event.target.value)}
          error={Boolean(noteError)}
          helperText={noteError}
          disabled={pending}
          required
          multiline
          minRows={2}
        />
        <Stack direction="row" gap={1} flexWrap="wrap">
          <Button variant="contained" onClick={() => void decide('Approved')} disabled={pending}>Approve</Button>
          <Button variant="outlined" color="error" onClick={() => void decide('Rejected')} disabled={pending}>Reject</Button>
        </Stack>
      </Stack>
    </Paper>
  )
}

export function CaseAssessmentSection({ record, role, mutation, onUpdate }: AssessmentSectionProps) {
  const notify = useFeedback()
  const [editing, setEditing] = useState(false)
  const [savedWithoutAi, setSavedWithoutAi] = useState<string>()
  const open = record.status !== 'Closed'
  const canAssess = open && (role === 'Technician' || role === 'Manager')
  const canReview = open && role === 'Manager' && record.assessment?.flagged && !record.review
  const review = record.review

  function toggleEditing(next: boolean) {
    mutation.setProblem(undefined)
    setEditing(next)
  }

  function saved(result: ApiResult<CaseResponse>, kind: 'assessment' | 'review') {
    setEditing(false)
    if (kind === 'assessment' && !result.data.aiPrediction) {
      setSavedWithoutAi(result.message)
    } else {
      setSavedWithoutAi(undefined)
      notify(result.data.review?.decision === 'Rejected' ? 'Estimate rejected.' : result.message)
    }
    onUpdate(result)
  }

  return (
    <>
      <Paper component="section" variant="outlined" sx={{ p: 2.5, minWidth: 0 }}>
        <Stack spacing={2}>
          <Stack direction="row" alignItems="center" justifyContent="space-between" gap={1} flexWrap="wrap">
            <Typography component="h2" variant="h6">Assessment</Typography>
            {canAssess && !editing && (
              <Button variant="outlined" disabled={mutation.pending} onClick={() => toggleEditing(true)}>
                {review?.decision === 'Rejected' ? 'Submit new assessment' : record.assessment ? 'Edit assessment' : 'Add assessment'}
              </Button>
            )}
          </Stack>
          {canAssess && editing && (
            <AssessmentForm
              record={record}
              mutation={mutation}
              onSave={(result) => saved(result, 'assessment')}
              onCancel={() => toggleEditing(false)}
            />
          )}
          {record.assessment ? (
            <AssessmentSummary
              assessment={record.assessment}
              prediction={record.aiPrediction}
              unavailableMessage={savedWithoutAi}
            />
          ) : !editing && <Typography color="text.secondary">No assessment has been saved.</Typography>}
        </Stack>
      </Paper>
      {!editing && canReview && (
        <ReviewCard record={record} mutation={mutation} onSaved={(result) => saved(result, 'review')} />
      )}
      {review && (
        <Paper component="section" variant="outlined" sx={{ p: 2.5 }}>
          <Stack spacing={1.25}>
            <Stack direction="row" alignItems="center" gap={1} flexWrap="wrap">
              <Typography component="h2" variant="h6">Manager review</Typography>
              <Chip label={review.decision} color={review.decision === 'Approved' ? 'success' : 'error'} size="small" />
            </Stack>
            <Typography sx={{ overflowWrap: 'anywhere', whiteSpace: 'pre-wrap' }}>{review.note}</Typography>
            <Typography variant="body2" color="text.secondary">
              Reviewed by {review.reviewedBy.name} · <time dateTime={review.reviewedAt}>{formatDateTime(review.reviewedAt)}</time>
            </Typography>
            {review.decision === 'Rejected' && open && (
              <Typography color="text.secondary">The technician needs to submit a new assessment.</Typography>
            )}
          </Stack>
        </Paper>
      )}
    </>
  )
}
