import { lazy, Suspense } from 'react'
import { Alert, Box, Button, CircularProgress, Stack, Typography } from '@mui/material'
import { Navigate, Outlet, Route, Routes } from 'react-router'
import { AppShell } from './AppShell'
import type { Role } from './api/types'
import { useAuth } from './auth/AuthContext'
import { AuthProvider } from './auth/AuthProvider'
import { LoginPage } from './auth/LoginPage'
import { caseEditorRoles } from './cases/caseFields'
import { FeedbackProvider } from './feedback/FeedbackProvider'

const CaseDetailPage = lazy(() => import('./cases/CaseDetailPage'))
const CaseFormPage = lazy(() => import('./cases/CaseFormPage'))
const CaseListPage = lazy(() => import('./cases/CaseListPage'))
const DashboardPage = lazy(() => import('./dashboard/DashboardPage'))
const PublicTrackingPage = lazy(() => import('./tracking/PublicTrackingPage'))

function SessionGate() {
  const auth = useAuth()

  if (auth.status === 'checking') {
    return (
      <Box component="main" sx={{ display: 'grid', minHeight: '100dvh', placeItems: 'center' }}>
        <CircularProgress aria-label="Checking your session" />
      </Box>
    )
  }

  if (auth.status === 'unavailable') {
    return (
      <Stack component="main" spacing={2} sx={{ maxWidth: 460, mx: 'auto', p: 3, mt: 6 }}>
        <Alert severity="error">{auth.message}</Alert>
        <Stack direction="row" spacing={1}>
          <Button variant="contained" onClick={auth.retryRestore}>Try again</Button>
          <Button onClick={auth.signOut}>Sign out</Button>
        </Stack>
      </Stack>
    )
  }

  return <Outlet />
}

function RequireAuth() {
  const { status } = useAuth()
  return status === 'signed-in' ? <Outlet /> : <Navigate to="/login" replace />
}

function RequireRole({ roles }: { roles: readonly Role[] }) {
  const auth = useAuth()
  const allowed = auth.status === 'signed-in' && roles.includes(auth.user.role)
  return allowed ? <Outlet /> : <Navigate to="/cases" replace />
}

export function App() {
  return (
    <Routes>
      <Route path="/track" element={
        <Suspense fallback={<Typography role="status" sx={{ p: 2 }}>Loading tracking…</Typography>}>
          <PublicTrackingPage />
        </Suspense>
      } />
      <Route element={<AuthProvider><SessionGate /></AuthProvider>}>
        <Route path="/login" element={<LoginPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<FeedbackProvider><AppShell /></FeedbackProvider>}>
            <Route index element={<Navigate to="/cases" replace />} />
            <Route path="/cases" element={<CaseListPage />} />
            <Route path="/cases/:id" element={<CaseDetailPage />} />
            <Route element={<RequireRole roles={caseEditorRoles} />}>
              <Route path="/cases/new" element={<CaseFormPage />} />
              <Route path="/cases/:id/edit" element={<CaseFormPage />} />
            </Route>
            <Route element={<RequireRole roles={['Manager']} />}>
              <Route path="/dashboard" element={<DashboardPage />} />
            </Route>
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/cases" replace />} />
      </Route>
    </Routes>
  )
}
