import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Box, Button, Chip, Stack, TextField, Typography } from '@mui/material'
import type { ApiResult, AssessmentRequest, CaseResponse, FieldError } from '../api/types'
import { casePath, fieldMessage, formText } from './caseFields'
import { ActionError, CaseSelect } from './CaseUi'
import type { useCaseMutation } from './useCaseMutation'

const fields = [
  'diagnosis', 'repairNotes', 'partsNeeded', 'partsAvailable', 'estimatedCost', 'estimatedDays',
  'estimatedCompletionDate', 'explanation',
]
const availabilityOptions = [['true', 'Available'], ['false', 'Unavailable']] as const

interface AssessmentFormProps {
  record: CaseResponse
  mutation: ReturnType<typeof useCaseMutation>
  onSave: (result: ApiResult<CaseResponse>) => void
  onCancel: () => void
}

export function AssessmentForm({ record, mutation, onSave, onCancel }: AssessmentFormProps) {
  const { pending, problem, setProblem, submit } = mutation
  const assessment = record.assessment
  const [parts, setParts] = useState(assessment?.partsNeeded ?? [])
  const [partDraft, setPartDraft] = useState('')
  const [partError, setPartError] = useState('')
  // The AI range depends on these inputs, so a refused estimate only stays refused while they are unchanged.
  const sentEstimate = useRef('')
  const [refusedEstimate, setRefusedEstimate] = useState<string | null>(null)
  const explanationRequired = refusedEstimate !== null

  useEffect(() => {
    if (problem?.status === 400 && fieldMessage(problem.details, 'explanation')) {
      setRefusedEstimate(sentEstimate.current)
    }
  }, [problem])

  const details = problem?.details ?? []
  const today = new Date().toISOString().slice(0, 10)
  const lastDay = new Date(today)
  lastDay.setUTCDate(lastDay.getUTCDate() + 365)
  const maxDate = lastDay.toISOString().slice(0, 10)

  function input(name: string, defaultValue: string | number = '') {
    const message = fieldMessage(details, name)
    return { name, defaultValue, error: Boolean(message), helperText: message }
  }

  function collectParts() {
    const part = partDraft.trim()
    setPartError('')
    if (!part || parts.some((existing) => existing.toLowerCase() === part.toLowerCase())) return parts
    if (parts.length >= 20 || part.length > 50) {
      setPartError('Enter up to 20 parts, with at most 50 characters per part.')
      return null
    }
    return [...parts, part]
  }

  function addPart() {
    const next = collectParts()
    if (next) {
      setParts(next)
      setPartDraft('')
    }
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending) return
    const form = new FormData(event.currentTarget)
    const diagnosis = formText(form, 'diagnosis')
    const repairNotes = formText(form, 'repairNotes')
    const available = formText(form, 'partsAvailable')
    const cost = formText(form, 'estimatedCost')
    const days = formText(form, 'estimatedDays')
    const estimatedCost = Number(cost)
    const estimatedDays = Number(days)
    const estimatedCompletionDate = formText(form, 'estimatedCompletionDate')
    const explanation = formText(form, 'explanation')
    const partsNeeded = collectParts()
    const estimateKey = JSON.stringify([diagnosis, partsNeeded, available, cost, days])
    const explanationNeeded = refusedEstimate === estimateKey

    const errors: FieldError[] = []
    if (diagnosis.length < 5 || diagnosis.length > 1000) {
      errors.push({ field: 'diagnosis', message: 'Enter a diagnosis of 5–1000 characters.' })
    }
    if (repairNotes.length > 2000) errors.push({ field: 'repairNotes', message: 'Use at most 2000 characters.' })
    if (available !== 'true' && available !== 'false') {
      errors.push({ field: 'partsAvailable', message: 'Select whether parts are available.' })
    }
    if (!cost || !Number.isFinite(estimatedCost) || estimatedCost < 0 || estimatedCost > 100000 ||
        Number(estimatedCost.toFixed(2)) !== estimatedCost) {
      errors.push({ field: 'estimatedCost', message: 'Enter 0–100,000 AZN with up to two decimal places.' })
    }
    if (!days || !Number.isInteger(estimatedDays) || estimatedDays < 0 || estimatedDays > 365) {
      errors.push({ field: 'estimatedDays', message: 'Enter a whole number from 0 to 365.' })
    }
    if (estimatedCompletionDate && (estimatedCompletionDate < today || estimatedCompletionDate > maxDate)) {
      errors.push({ field: 'estimatedCompletionDate', message: 'Choose a date from today through 365 days from now.' })
    }
    if (explanation.length > 1000 || (explanationNeeded && explanation.length < 20)) {
      errors.push({
        field: 'explanation',
        message: explanationNeeded ? 'Enter an explanation of 20–1000 characters.' : 'Use at most 1000 characters.',
      })
    }
    if (errors.length > 0 || !partsNeeded) {
      setProblem({ message: 'Check the highlighted fields.', details: errors })
      return
    }

    const body: AssessmentRequest = {
      diagnosis,
      repairNotes: repairNotes || null,
      partsNeeded,
      partsAvailable: available === 'true',
      estimatedCost,
      estimatedDays,
      estimatedCompletionDate: estimatedCompletionDate || null,
      explanation: explanation || null,
    }
    sentEstimate.current = estimateKey
    if (!explanationNeeded) setRefusedEstimate(null)
    const result = await submit<CaseResponse>(`${casePath(record.id)}/assessment`, 'PUT', body)
    if (result) onSave(result)
  }

  const partsMessage = partError || fieldMessage(details, 'partsNeeded')
  return (
    <Stack component="form" noValidate onSubmit={save} spacing={2} aria-busy={pending}>
      <Typography component="h3" variant="subtitle1" fontWeight={700}>
        {assessment ? 'Update assessment' : 'New assessment'}
      </Typography>
      {problem && <ActionError {...problem} fields={fields} />}
      <TextField label="Diagnosis" multiline minRows={2} required {...input('diagnosis', assessment?.diagnosis)} />
      <TextField label="Repair notes (optional)" multiline minRows={2} {...input('repairNotes', assessment?.repairNotes)} />
      <Stack spacing={1}>
        <Stack direction="row" gap={1} alignItems="flex-start">
          <TextField
            label="Part needed"
            fullWidth
            value={partDraft}
            onChange={(event) => {
              setPartDraft(event.target.value)
              setPartError('')
            }}
            onKeyDown={(event) => {
              if (event.key === 'Enter' && !event.nativeEvent.isComposing) {
                event.preventDefault()
                if (!pending) addPart()
              }
            }}
            error={Boolean(partsMessage)}
            helperText={partsMessage}
            disabled={pending}
          />
          <Button type="button" onClick={addPart} disabled={pending || !partDraft.trim()} sx={{ flexShrink: 0, mt: 1 }}>
            Add part
          </Button>
        </Stack>
        {parts.length > 0 && (
          <Stack direction="row" gap={0.75} flexWrap="wrap" aria-label="Parts needed">
            {parts.map((part) => (
              <Chip key={part} label={part} disabled={pending} onDelete={() => setParts(parts.filter((item) => item !== part))} sx={{ maxWidth: '100%' }} />
            ))}
          </Stack>
        )}
      </Stack>
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))' } }}>
        <CaseSelect
          label="Parts availability"
          name="partsAvailable"
          emptyLabel="Select availability"
          required
          options={availabilityOptions}
          defaultValue={assessment ? String(assessment.partsAvailable) : ''}
          error={fieldMessage(details, 'partsAvailable')}
        />
        <TextField
          label="Estimated cost (AZN)"
          type="number"
          required
          slotProps={{ htmlInput: { min: 0, max: 100000, step: 0.01 } }}
          {...input('estimatedCost', assessment?.estimatedCost)}
        />
        <TextField
          label="Estimated days"
          type="number"
          required
          slotProps={{ htmlInput: { min: 0, max: 365, step: 1 } }}
          {...input('estimatedDays', assessment?.estimatedDays)}
        />
        <TextField
          label="Completion date (optional)"
          type="date"
          slotProps={{ inputLabel: { shrink: true }, htmlInput: { min: today, max: maxDate } }}
          {...input('estimatedCompletionDate', record.estimatedCompletionDate ?? '')}
          helperText={fieldMessage(details, 'estimatedCompletionDate') ?? 'Leave blank to use the estimated days.'}
        />
      </Box>
      <TextField
        label={explanationRequired ? 'Explanation' : 'Explanation (optional)'}
        multiline
        minRows={2}
        required={explanationRequired}
        {...input('explanation', assessment?.explanation ?? '')}
        helperText={fieldMessage(details, 'explanation') ?? (explanationRequired ? 'Use at least 20 characters.' : undefined)}
      />
      <Stack direction="row" gap={1} flexWrap="wrap">
        <Button type="submit" variant="contained" disabled={pending}>{pending ? 'Saving…' : 'Save assessment'}</Button>
        <Button onClick={onCancel} disabled={pending}>Cancel</Button>
      </Stack>
    </Stack>
  )
}
