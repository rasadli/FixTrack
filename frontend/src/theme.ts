import { createTheme } from '@mui/material/styles'

export const theme = createTheme({
  palette: {
    primary: { main: '#08675d', dark: '#064c45', contrastText: '#fff' },
    background: { default: '#f4f7f7', paper: '#fff' },
    text: { primary: '#182c2d', secondary: '#405758' },
    divider: '#d4e1df',
  },
  typography: {
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif',
    button: { textTransform: 'none', fontWeight: 650 },
  },
  shape: { borderRadius: 10 },
  components: {
    MuiButton: { defaultProps: { disableElevation: true } },
  },
})
