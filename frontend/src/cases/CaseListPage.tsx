import type { FormEvent } from 'react'
import {
  Alert, Box, Button, FormControlLabel, Link as MuiLink, Pagination, Paper, Stack, Switch,
  Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography,
} from '@mui/material'
import { Link, useLocation, useSearchParams } from 'react-router'
import type { CaseSummaryResponse } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { caseEditorRoles, casePath, formText, formatDate, statusLabels } from './caseFields'
import { CaseSelect, CaseStatusBadges, QueryFeedback } from './CaseUi'
import { useApiQuery } from './useApiQuery'

const columns = ['Tracking code', 'Customer', 'Device', 'Type', 'Status', 'Technician', 'Est. completion']

export default function CaseListPage() {
  const auth = useAuth()
  const { state } = useLocation()
  const [search, setSearch] = useSearchParams()
  const canCreate = auth.status === 'signed-in' && caseEditorRoles.includes(auth.user.role)
  const assignedByDefault = auth.status === 'signed-in' && auth.user.role === 'Technician'
  const assigned = (search.get('assignedToMe') ?? String(assignedByDefault)) === 'true'
  const q = (search.get('q') ?? '').trim()
  const trackingCode = (search.get('trackingCode') ?? '').trim()
  const status = search.get('status') ?? ''
  const requestedPage = Number(search.get('page') ?? '1')
  const page = Number.isSafeInteger(requestedPage) && requestedPage > 0 ? requestedPage : 1
  const query = new URLSearchParams({ page: String(page), perPage: '10', assignedToMe: String(assigned) })
  if (q) query.set('q', q)
  if (trackingCode) query.set('trackingCode', trackingCode)
  if (status) query.set('status', status)

  const { result, ...feedback } = useApiQuery<CaseSummaryResponse[]>(`/cases?${query}`)
  const meta = result?.meta
  const notice: unknown = state?.caseMessage

  function applyFilters(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const fields = new FormData(event.currentTarget)
    const next = new URLSearchParams()
    for (const name of ['q', 'trackingCode', 'status']) {
      const value = formText(fields, name)
      if (value) next.set(name, value)
    }
    next.set('assignedToMe', String(fields.has('assignedToMe')))
    setSearch(next)
  }

  function goToPage(nextPage: number) {
    const next = new URLSearchParams(search)
    next.set('page', String(nextPage))
    setSearch(next)
  }

  return (
    <Stack spacing={2.5}>
      <Stack direction="row" alignItems="center" justifyContent="space-between" gap={1}>
        <Typography component="h1" variant="h4" fontWeight={700}>Cases</Typography>
        {canCreate && <Button component={Link} to="/cases/new" variant="contained">New case</Button>}
      </Stack>
      {typeof notice === 'string' && <Alert severity="success">{notice}</Alert>}

      <Paper component="section" variant="outlined" sx={{ p: 2 }}>
        <Box
          key={JSON.stringify([q, trackingCode, status, assigned])}
          component="form"
          aria-label="Case filters"
          onSubmit={applyFilters}
          sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: '2fr 1fr 1fr' } }}
        >
          <TextField
            label="Search cases"
            name="q"
            fullWidth
            defaultValue={q}
            placeholder="Customer or device"
            slotProps={{ htmlInput: { maxLength: 100 } }}
          />
          <TextField label="Tracking code" name="trackingCode" fullWidth defaultValue={trackingCode} />
          <CaseSelect label="Status" name="status" options={Object.entries(statusLabels)} defaultValue={status} emptyLabel="All statuses" />
          <Stack direction="row" useFlexGap flexWrap="wrap" gap={1} alignItems="center" sx={{ gridColumn: '1 / -1' }}>
            <FormControlLabel
              control={<Switch name="assignedToMe" defaultChecked={assigned} />}
              label="Assigned to me"
            />
            <Button variant="outlined" type="submit">Apply filters</Button>
          </Stack>
        </Box>
      </Paper>

      <QueryFeedback {...feedback} />
      {result && !meta && <Alert severity="error">The API did not return case pagination.</Alert>}
      {result && meta && (
        <Paper variant="outlined">
          {result.data.length > 0 ? (
            <TableContainer tabIndex={0} role="region" aria-label="Case results">
              <Table size="small" sx={{ minWidth: 880 }}>
                <TableHead>
                  <TableRow>{columns.map((column) => <TableCell key={column}>{column}</TableCell>)}</TableRow>
                </TableHead>
                <TableBody>
                  {result.data.map((record) => (
                    <TableRow key={record.id} hover>
                      <TableCell component="th" scope="row" sx={{ whiteSpace: 'nowrap' }}>
                        <MuiLink component={Link} to={casePath(record.id)} fontWeight={700}>{record.trackingCode}</MuiLink>
                      </TableCell>
                      <TableCell>{record.customer.name}</TableCell>
                      <TableCell>{record.device}</TableCell>
                      <TableCell>{record.caseType}</TableCell>
                      <TableCell><CaseStatusBadges record={record} /></TableCell>
                      <TableCell>{record.assignedTechnician?.name ?? 'Unassigned'}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDate(record.estimatedCompletionDate)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
          ) : (
            <Typography sx={{ p: 2 }}>No cases match these filters.</Typography>
          )}
          <Stack direction="row" flexWrap="wrap" alignItems="center" justifyContent="space-between" gap={1} sx={{ p: 1.5 }}>
            <Typography color="text.secondary">{meta.total} {meta.total === 1 ? 'case' : 'cases'}</Typography>
            {page > Math.max(meta.totalPages, 1) ? (
              <Button onClick={() => goToPage(1)}>First page</Button>
            ) : meta.totalPages > 1 && (
              <Pagination
                aria-label="Case pages"
                page={meta.page}
                count={meta.totalPages}
                onChange={(_, nextPage) => goToPage(nextPage)}
                siblingCount={0}
                size="small"
              />
            )}
          </Stack>
        </Paper>
      )}
    </Stack>
  )
}
