import {
  Box, Link as MuiLink, Paper, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography,
} from '@mui/material'
import { Link } from 'react-router'
import type { CaseStatus, CaseSummaryResponse, DashboardResponse } from '../api/types'
import { casePath, formatDate, statusLabels } from '../cases/caseFields'
import { CaseStatusBadges, QueryFeedback } from '../cases/CaseUi'
import { useApiQuery } from '../cases/useApiQuery'

const number = new Intl.NumberFormat()
const statuses = Object.keys(statusLabels) as CaseStatus[]

function StatusChart({ counts }: { counts: DashboardResponse['counts']['byStatus'] }) {
  const largest = Math.max(1, ...Object.values(counts))
  return (
    <Paper component="section" variant="outlined" sx={{ p: 2.5 }}>
      <Typography component="h2" variant="h6">Cases by status</Typography>
      <Stack component="ul" spacing={1} sx={{ m: 0, mt: 2, p: 0, listStyle: 'none' }}>
        {statuses.map((status) => (
          <Box
            component="li"
            key={status}
            sx={{ display: 'grid', gridTemplateColumns: { xs: '7.5rem 1fr auto', sm: '9rem 1fr auto' }, alignItems: 'center', gap: 1 }}
          >
            <Typography variant="body2">{statusLabels[status]}</Typography>
            <Box aria-hidden="true" sx={{ height: 8, bgcolor: 'action.hover', borderRadius: 1, overflow: 'hidden' }}>
              <Box sx={{ height: '100%', width: `${counts[status] / largest * 100}%`, bgcolor: 'primary.main' }} />
            </Box>
            <Typography variant="body2" textAlign="right" sx={{ minWidth: '2ch', fontVariantNumeric: 'tabular-nums' }}>
              {number.format(counts[status])}
            </Typography>
          </Box>
        ))}
      </Stack>
    </Paper>
  )
}

function CaseTable({ title, rows, empty }: { title: string; rows: CaseSummaryResponse[]; empty: string }) {
  return (
    <Paper component="section" variant="outlined">
      <Typography component="h2" variant="h6" sx={{ px: 2.5, pt: 2, pb: 1 }}>{title}</Typography>
      {rows.length === 0 ? (
        <Typography color="text.secondary" sx={{ px: 2.5, pb: 2 }}>{empty}</Typography>
      ) : (
        <TableContainer tabIndex={0} role="region" aria-label={title}>
          <Table size="small" sx={{ minWidth: 570 }}>
            <TableHead>
              <TableRow>
                <TableCell>Tracking code</TableCell>
                <TableCell>Device</TableCell>
                <TableCell>Status</TableCell>
                <TableCell>Est. completion</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {rows.map((record) => (
                <TableRow key={record.id} hover>
                  <TableCell component="th" scope="row" sx={{ whiteSpace: 'nowrap' }}>
                    <MuiLink component={Link} to={casePath(record.id)} fontWeight={700}>{record.trackingCode}</MuiLink>
                  </TableCell>
                  <TableCell>{record.device}</TableCell>
                  <TableCell><CaseStatusBadges record={record} /></TableCell>
                  <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDate(record.estimatedCompletionDate)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}
    </Paper>
  )
}

export default function DashboardPage() {
  const { result, ...feedback } = useApiQuery<DashboardResponse>('/dashboard')
  const dashboard = result?.data

  return (
    <Stack spacing={2.5}>
      <Typography component="h1" variant="h4" fontWeight={700}>Dashboard</Typography>
      <QueryFeedback {...feedback} loadingLabel="Loading dashboard" />
      {dashboard && (
        <>
          <Box component="dl" aria-label="Case counts" sx={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: { xs: 1, sm: 2 }, m: 0 }}>
            {([
              ['Open cases', dashboard.counts.open, 'primary.dark'],
              ['Overdue', dashboard.counts.overdue, 'error.dark'],
              ['Needs review', dashboard.counts.needsReview, 'warning.dark'],
            ] as const).map(([label, count, color]) => (
              <Paper key={label} variant="outlined" sx={{ p: { xs: 1.25, sm: 2.5 } }}>
                <Typography component="dt" variant="body2" color="text.secondary">{label}</Typography>
                <Typography component="dd" variant="h4" fontWeight={700} color={color} sx={{ m: 0, mt: 0.5, overflowWrap: 'anywhere' }}>
                  {number.format(count)}
                </Typography>
              </Paper>
            ))}
          </Box>
          <StatusChart counts={dashboard.counts.byStatus} />
          <CaseTable title="Overdue cases" rows={dashboard.overdue} empty="No overdue cases." />
          <CaseTable title="Cases needing review" rows={dashboard.needsReview} empty="No cases need review." />
          <CaseTable title="Recent cases" rows={dashboard.recent} empty="No recent cases." />
        </>
      )}
    </Stack>
  )
}
