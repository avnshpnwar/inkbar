import { createTheme } from '@mui/material/styles';

// Colours, corners and font follow Excalidraw, so both pages feel like one product.
export const theme = createTheme({
  cssVariables: true,
  colorSchemes: {
    light: {
      palette: {
        primary: { main: '#6965db' },
        background: { default: '#fdfdff', paper: '#ffffff' },
        text: { primary: '#1b1b1f', secondary: '#5b5b66' },
        divider: '#e6e6ef',
      },
    },
    dark: {
      palette: {
        primary: { main: '#a8a5ff' },
        background: { default: '#121216', paper: '#232329' },
        text: { primary: '#e3e3e8', secondary: '#a9a9b4' },
        divider: '#33333d',
      },
    },
  },
  shape: { borderRadius: 10 },
  typography: {
    fontFamily: 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    h1: {
      fontSize: 'clamp(2.5rem, 5.5vw, 4rem)',
      fontWeight: 750,
      letterSpacing: '-0.035em',
      lineHeight: 1.08,
    },
    h2: { fontSize: '1.25rem', fontWeight: 650, letterSpacing: '-0.01em' },
    h3: { fontSize: '1.0625rem', fontWeight: 650 },
    h6: { fontWeight: 650, letterSpacing: '-0.01em' },
    button: { fontWeight: 600, textTransform: 'none' },
  },
  components: {
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: { sizeLarge: { padding: '12px 24px', fontSize: '1rem' } },
    },
    MuiDialog: { styleOverrides: { paper: { borderRadius: 16, backgroundImage: 'none' } } },
    MuiDialogActions: { styleOverrides: { root: { padding: '8px 24px 20px' } } },
  },
});
