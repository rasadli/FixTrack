import { useState } from 'react'
import type { FormEvent } from 'react'
import { Alert, Box, Button, Card, Stack, TextField, Typography } from '@mui/material'
import { Link, Navigate } from 'react-router'
import { ApiError } from '../api/client'
import type { FieldError } from '../api/types'
import { useAuth } from './AuthContext'

export function LoginPage() {
  const { status, signIn } = useAuth()
  const [pending, setPending] = useState(false)
  const [error, setError] = useState('')
  const [fieldErrors, setFieldErrors] = useState<FieldError[]>([])

  if (status === 'signed-in') return <Navigate to="/cases" replace />

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (pending) return

    const form = new FormData(event.currentTarget)
    setPending(true)
    setError('')
    setFieldErrors([])
    try {
      await signIn({
        email: String(form.get('email') ?? '').trim(),
        password: String(form.get('password') ?? ''),
      })
    } catch (failure) {
      setError(failure instanceof ApiError ? failure.message : 'Could not sign in. Please try again.')
      if (failure instanceof ApiError) setFieldErrors(failure.details)
    } finally {
      setPending(false)
    }
  }

  const emailError = fieldErrors.find(({ field }) => field === 'email')?.message
  const passwordError = fieldErrors.find(({ field }) => field === 'password')?.message

  return (
    <Box component="main" sx={{ display: 'grid', minHeight: '100dvh', placeItems: 'center', p: { xs: 2, sm: 4 } }}>
      <Card
        variant="outlined"
        sx={{
          width: '100%',
          maxWidth: 760,
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', sm: '2fr 3fr' },
        }}
      >
        <Stack
          justifyContent="space-between"
          spacing={{ xs: 1, sm: 6 }}
          sx={{ bgcolor: 'primary.dark', color: 'primary.contrastText', p: { xs: 3, sm: 4 } }}
        >
          <Typography component="p" variant="h5" fontWeight={750}>FixTrack</Typography>
          <Typography sx={{ maxWidth: 215, color: '#dbf4ef' }}>
            Repair, warranty, and return cases
          </Typography>
        </Stack>
        <Stack
          component="form"
          onSubmit={handleSubmit}
          spacing={2.5}
          sx={{ minWidth: 0, p: { xs: 3, sm: 4 } }}
        >
          <Typography component="h1" variant="h5" fontWeight={700}>Staff sign in</Typography>
          {error && <Alert severity="error">{error}</Alert>}
          <TextField
            id="email"
            name="email"
            label="Email"
            type="email"
            autoComplete="username"
            required
            disabled={pending}
            error={Boolean(emailError)}
            helperText={emailError}
          />
          <TextField
            id="password"
            name="password"
            label="Password"
            type="password"
            autoComplete="current-password"
            required
            disabled={pending}
            error={Boolean(passwordError)}
            helperText={passwordError}
          />
          <Button type="submit" variant="contained" size="large" disabled={pending}>
            {pending ? 'Signing in…' : 'Sign in'}
          </Button>
          <Button component={Link} to="/track" sx={{ alignSelf: 'flex-start', px: 0 }}>
            Track a case
          </Button>
        </Stack>
      </Card>
    </Box>
  )
}
