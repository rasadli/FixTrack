import { Alert, Box, Chip, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography } from '@mui/material'
import type { AiPredictionResponse, AssessmentResponse, FlagReason } from '../api/types'
import { formatDateTime } from './caseFields'

const reasons: Record<FlagReason, string> = {
  COST_BELOW_RANGE: 'The cost is below the AI range.',
  COST_ABOVE_RANGE: 'The cost is above the AI range.',
  DAYS_BELOW_RANGE: 'The estimated time is below the AI range.',
  DAYS_ABOVE_RANGE: 'The estimated time is above the AI range.',
}

const number = new Intl.NumberFormat(undefined, { maximumFractionDigits: 2 })

export function AssessmentSummary({
  assessment,
  prediction,
  unavailableMessage,
}: {
  assessment: AssessmentResponse
  prediction: AiPredictionResponse | null
  unavailableMessage?: string
}) {
  const costFlagged = assessment.flagReasons.some((reason) => reason.startsWith('COST_'))
  const timeFlagged = assessment.flagReasons.some((reason) => reason.startsWith('DAYS_'))

  return (
    <Stack spacing={2}>
      <Stack direction="row" gap={1} alignItems="center" flexWrap="wrap">
        <Typography component="h3" variant="subtitle1" fontWeight={700}>Estimate comparison</Typography>
        {assessment.flagged && <Chip label="Flagged" size="small" color="error" variant="outlined" />}
      </Stack>
      <Table size="small" aria-label="Staff estimate and AI range" sx={{ tableLayout: 'fixed', '& th, & td': { px: { xs: 1, sm: 2 }, overflowWrap: 'anywhere' } }}>
        <TableHead>
          <TableRow>
            <TableCell>Measure</TableCell>
            <TableCell>Staff estimate</TableCell>
            <TableCell>AI range</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          <TableRow>
            <TableCell component="th" scope="row">Cost</TableCell>
            <TableCell sx={costFlagged ? { color: 'error.dark', fontWeight: 700 } : undefined}>
              {number.format(assessment.estimatedCost)} AZN
            </TableCell>
            <TableCell>{prediction ? `${number.format(prediction.costLow)}–${number.format(prediction.costHigh)} ${prediction.currency}` : '—'}</TableCell>
          </TableRow>
          <TableRow>
            <TableCell component="th" scope="row">Time</TableCell>
            <TableCell sx={timeFlagged ? { color: 'error.dark', fontWeight: 700 } : undefined}>
              {number.format(assessment.estimatedDays)} {assessment.estimatedDays === 1 ? 'day' : 'days'}
            </TableCell>
            <TableCell>{prediction ? `${number.format(prediction.daysLow)}–${number.format(prediction.daysHigh)} days` : '—'}</TableCell>
          </TableRow>
        </TableBody>
      </Table>

      {!prediction && <Alert severity="info">{unavailableMessage ?? 'The AI estimate is unavailable.'}</Alert>}
      {assessment.flagged && (
        <Alert severity="warning">
          <Box component="ul" sx={{ m: 0, pl: 2 }}>
            {assessment.flagReasons.map((reason) => <li key={reason}>{reasons[reason]}</li>)}
          </Box>
        </Alert>
      )}

      <Box>
        <Typography fontWeight={700}>Diagnosis</Typography>
        <Typography sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{assessment.diagnosis}</Typography>
      </Box>
      {assessment.repairNotes && (
        <Box>
          <Typography fontWeight={700}>Repair notes</Typography>
          <Typography sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{assessment.repairNotes}</Typography>
        </Box>
      )}
      <Box>
        <Typography fontWeight={700}>Parts</Typography>
        <Typography>{assessment.partsAvailable ? 'Parts available' : 'Parts unavailable'}</Typography>
        {assessment.partsNeeded.length > 0 && (
          <Stack direction="row" gap={0.75} flexWrap="wrap" sx={{ mt: 0.75 }}>
            {assessment.partsNeeded.map((part) => <Chip key={part} label={part} size="small" sx={{ maxWidth: '100%' }} />)}
          </Stack>
        )}
      </Box>
      {assessment.explanation && (
        <Box>
          <Typography fontWeight={700}>Explanation</Typography>
          <Typography sx={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>{assessment.explanation}</Typography>
        </Box>
      )}
      <Typography variant="body2" color="text.secondary">
        Assessed by {assessment.assessedBy.name} · <time dateTime={assessment.assessedAt}>{formatDateTime(assessment.assessedAt)}</time>
      </Typography>
    </Stack>
  )
}
