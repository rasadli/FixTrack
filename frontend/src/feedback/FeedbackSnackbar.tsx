import { useState } from 'react'
import { Alert, Snackbar } from '@mui/material'
import type { FeedbackSeverity } from './FeedbackContext'

export default function FeedbackSnackbar({ message, severity }: { message: string; severity: FeedbackSeverity }) {
  const [open, setOpen] = useState(true)
  const close = () => setOpen(false)

  return (
    <Snackbar
      open={open}
      autoHideDuration={severity === 'success' ? 6500 : null}
      anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
      onClose={(_, reason) => {
        if (reason !== 'clickaway') close()
      }}
    >
      <Alert
        severity={severity}
        role={severity === 'error' ? 'alert' : 'status'}
        variant="filled"
        onClose={close}
        closeText="Dismiss notification"
        sx={{ width: '100%', overflowWrap: 'anywhere' }}
      >
        {message}
      </Alert>
    </Snackbar>
  )
}
