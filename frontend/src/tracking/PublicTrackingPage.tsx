import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { Alert, Box, Button, Chip, LinearProgress, Paper, Stack, TextField, Typography } from '@mui/material'
import { Link } from 'react-router'
import { ApiError, createApiClient } from '../api/client'
import type { PublicTrackingResponse } from '../api/types'
import { caseTypeLabels, formText, formatDate, formatDateTime, outcomeLabels, statusLabels } from '../cases/caseFields'

const request = createApiClient({ getToken: () => null, clearSession: () => undefined })
const amount = new Intl.NumberFormat(undefined, { maximumFractionDigits: 2 })

type Lookup =
  | { status: 'idle' | 'pending' }
  | { status: 'error'; message: string }
  | { status: 'found'; record: PublicTrackingResponse }

function lookupError(error: unknown) {
  if (!(error instanceof ApiError)) return 'Could not look up this case. Try again.'
  if (error.status === 404) return 'No case found for this tracking code. Check the code on your receipt and try again.'
  if (error.status === 429) return 'Too many tracking requests. Wait a minute before trying again.'
  return error.message
}

function TrackingResult({ record }: { record: PublicTrackingResponse }) {
  const facts = [
    ['Device', record.device],
    ['Case type', caseTypeLabels[record.caseType]],
    ['Registered', formatDateTime(record.createdAt)],
    ...(record.estimatedCompletionDate ? [['Estimated completion', formatDate(record.estimatedCompletionDate)]] : []),
    ...(record.estimatedCost !== undefined ? [['Estimated cost', `${amount.format(record.estimatedCost)} AZN`]] : []),
    ...(record.outcome ? [['Outcome', outcomeLabels[record.outcome]]] : []),
    ...(record.closedAt ? [['Closed', formatDateTime(record.closedAt)]] : []),
  ]

  return (
    <Paper component="section" variant="outlined" aria-labelledby="tracking-result" sx={{ p: { xs: 2, sm: 3 } }}>
      <Stack spacing={2.5}>
        <Stack direction="row" gap={1} flexWrap="wrap" alignItems="center" justifyContent="space-between">
          <Typography id="tracking-result" component="h2" variant="h5" fontWeight={700}>{record.trackingCode}</Typography>
          <Chip label={statusLabels[record.status]} color={record.status === 'Closed' ? 'default' : 'primary'} />
        </Stack>
        <Box component="dl" sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', sm: 'repeat(2, minmax(0, 1fr))' }, gap: 1.75, m: 0 }}>
          {facts.map(([label, value]) => (
            <Box key={label}>
              <Typography component="dt" variant="body2" color="text.secondary">{label}</Typography>
              <Typography component="dd" sx={{ m: 0, overflowWrap: 'anywhere' }}>{value}</Typography>
            </Box>
          ))}
        </Box>
        {record.statusHistory.length > 0 && (
          <Box>
            <Typography component="h3" variant="h6">Status history</Typography>
            <Box component="ol" sx={{ m: 0, mt: 1.5, pl: 2, borderLeft: 2, borderColor: 'divider', listStyle: 'none' }}>
              {record.statusHistory.map(({ status, at }, index) => (
                <Box component="li" key={`${at}-${index}`} sx={{ '&:not(:last-child)': { mb: 1.5 } }}>
                  <Typography fontWeight={700}>{statusLabels[status]}</Typography>
                  <Typography component="time" dateTime={at} variant="body2" color="text.secondary">
                    {formatDateTime(at)}
                  </Typography>
                </Box>
              ))}
            </Box>
          </Box>
        )}
      </Stack>
    </Paper>
  )
}

export default function PublicTrackingPage() {
  const active = useRef<AbortController | null>(null)
  const [lookup, setLookup] = useState<Lookup>({ status: 'idle' })
  const pending = lookup.status === 'pending'

  useEffect(() => () => active.current?.abort(), [])

  async function track(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (active.current) return
    const code = formText(new FormData(event.currentTarget), 'trackingCode').toUpperCase()
    if (!code) {
      setLookup({ status: 'error', message: 'Enter your tracking code.' })
      return
    }

    const controller = new AbortController()
    active.current = controller
    setLookup({ status: 'pending' })
    try {
      const { data } = await request<PublicTrackingResponse>(`/public/track/${encodeURIComponent(code)}`, {
        anonymous: true,
        signal: controller.signal,
      })
      if (!controller.signal.aborted) setLookup({ status: 'found', record: data })
    } catch (error) {
      if (!controller.signal.aborted) setLookup({ status: 'error', message: lookupError(error) })
    } finally {
      active.current = null
    }
  }

  return (
    <Box sx={{ minHeight: '100dvh' }}>
      <Stack
        component="header"
        direction="row"
        alignItems="center"
        justifyContent="space-between"
        gap={1}
        sx={{ px: { xs: 2, sm: 4 }, py: 1.5, bgcolor: 'background.paper', borderBottom: 1, borderColor: 'divider' }}
      >
        <Typography component="span" variant="h6" fontWeight={750} color="primary.dark">FixTrack</Typography>
        <Button component={Link} to="/login">Staff sign in</Button>
      </Stack>
      <Stack component="main" spacing={2.5} sx={{ maxWidth: 720, mx: 'auto', p: { xs: 2, sm: 4 } }}>
        <Box>
          <Typography component="h1" variant="h4" fontWeight={700}>Track a case</Typography>
          <Typography color="text.secondary" sx={{ mt: 0.5 }}>Use the tracking code on your receipt.</Typography>
        </Box>
        <Paper component="form" variant="outlined" noValidate onSubmit={track} aria-busy={pending} sx={{ p: { xs: 2, sm: 3 } }}>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5} alignItems={{ sm: 'center' }}>
            <TextField
              id="tracking-code"
              name="trackingCode"
              label="Tracking code"
              placeholder="FT-84A2"
              fullWidth
              required
              disabled={pending}
              slotProps={{ htmlInput: { autoCapitalize: 'characters', autoComplete: 'off', spellCheck: false } }}
            />
            <Button type="submit" variant="contained" disabled={pending} sx={{ flexShrink: 0 }}>
              {pending ? 'Looking up…' : 'Track case'}
            </Button>
          </Stack>
        </Paper>
        {pending && <LinearProgress aria-label="Looking up case" />}
        {lookup.status === 'error' && <Alert severity="error">{lookup.message}</Alert>}
        {lookup.status === 'found' && <TrackingResult record={lookup.record} />}
      </Stack>
    </Box>
  )
}
