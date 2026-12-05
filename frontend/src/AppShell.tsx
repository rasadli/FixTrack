import { Suspense } from 'react'
import { Box, Button, Chip, List, ListItemButton, Stack, Typography } from '@mui/material'
import { NavLink, Outlet } from 'react-router'
import type { Role } from './api/types'
import { useAuth } from './auth/AuthContext'

const roleLabels: Record<Role, string> = {
  FrontDesk: 'Front desk',
  Technician: 'Technician',
  Manager: 'Manager',
}

const activeLink = {
  flex: { md: '0 0 auto' },
  '&.active': { bgcolor: 'action.selected', color: 'primary.dark', fontWeight: 700 },
}

export function AppShell() {
  const auth = useAuth()
  if (auth.status !== 'signed-in') return null

  const { user, signOut } = auth

  return (
    <Box sx={{ minHeight: '100dvh' }}>
      <Box
        component="header"
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr auto', sm: '1fr auto auto' },
          alignItems: 'center',
          gap: { xs: 1, sm: 2 },
          px: { xs: 2, sm: 3 },
          py: 1.5,
          bgcolor: 'background.paper',
          borderBottom: 1,
          borderColor: 'divider',
        }}
      >
        <Typography
          component="span"
          variant="h6"
          fontWeight={750}
          color="primary.dark"
          sx={{ gridRow: 1, gridColumn: 1 }}
        >
          FixTrack
        </Typography>
        <Stack
          direction="row"
          alignItems="center"
          spacing={1}
          sx={{ gridColumn: { xs: '1 / -1', sm: 2 }, gridRow: { xs: 2, sm: 1 }, minWidth: 0 }}
        >
          <Typography sx={{ overflowWrap: 'anywhere' }}>{user.name}</Typography>
          <Chip label={roleLabels[user.role]} size="small" />
        </Stack>
        <Button sx={{ gridRow: 1, gridColumn: { xs: 2, sm: 3 } }} onClick={signOut}>
          Sign out
        </Button>
      </Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: '216px minmax(0, 1fr)' } }}>
        <List
          component="nav"
          aria-label="Staff navigation"
          sx={{
            display: 'flex',
            flexDirection: { xs: 'row', md: 'column' },
            gap: 0.75,
            p: 1.5,
            bgcolor: 'background.paper',
            borderBottom: { xs: 1, md: 0 },
            borderRight: { xs: 0, md: 1 },
            borderColor: 'divider',
            minHeight: { md: 'calc(100dvh - 62px)' },
          }}
        >
          <ListItemButton component={NavLink} to="/cases" sx={activeLink}>Cases</ListItemButton>
          {user.role === 'Manager' && (
            <ListItemButton component={NavLink} to="/dashboard" sx={activeLink}>
              Dashboard
            </ListItemButton>
          )}
        </List>
        <Box component="main" sx={{ p: { xs: 2, sm: 4 }, minWidth: 0 }}>
          <Suspense fallback={<Typography role="status" color="text.secondary">Loading page…</Typography>}>
            <Outlet />
          </Suspense>
        </Box>
      </Box>
    </Box>
  )
}
