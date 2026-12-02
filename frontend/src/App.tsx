import { Alert, Box, Button, CircularProgress, Stack, Typography } from '@mui/material'
import { Navigate, Outlet, Route, Routes } from 'react-router'
import { AppShell } from './AppShell'
import type { Role } from './api/types'
import { useAuth } from './auth/AuthContext'
import { LoginPage } from './auth/LoginPage'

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

function RequireRole({ role }: { role: Role }) {
  const auth = useAuth()
  const allowed = auth.status === 'signed-in' && auth.user.role === role
  return allowed ? <Outlet /> : <Navigate to="/cases" replace />
}

function PendingPage({ title, message }: { title: string; message: string }) {
  return (
    <Stack spacing={1}>
      <Typography component="h1" variant="h4" fontWeight={700}>{title}</Typography>
      <Typography color="text.secondary">{message}</Typography>
    </Stack>
  )
}

export function App() {
  return (
    <Routes>
      <Route element={<SessionGate />}>
        <Route path="/login" element={<LoginPage />} />
        <Route element={<RequireAuth />}>
          <Route element={<AppShell />}>
            <Route index element={<Navigate to="/cases" replace />} />
            <Route path="/cases" element={<PendingPage title="Cases" message="Case management is coming in the next step." />} />
            <Route element={<RequireRole role="Manager" />}>
              <Route path="/dashboard" element={<PendingPage title="Dashboard" message="The manager dashboard is coming in a later step." />} />
            </Route>
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/cases" replace />} />
      </Route>
    </Routes>
  )
}
