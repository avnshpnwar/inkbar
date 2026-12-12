import { createTheme } from '@mui/material/styles';

// Colours, corners and font follow Excalidraw, so both pages feel like one product.
export const theme = createTheme({
  cssVariables: true,
  colorSchemes: {
    light: {
      palette: {
        primary: { main: '#6965db' },
        background: { default: '#ffffff', paper: '#ffffff' },
        text: { primary: '#1b1b1f', secondary: '#5b5b66' },
      },
    },
    dark: {
      palette: {
        primary: { main: '#a8a5ff' },
        background: { default: '#121212', paper: '#232329' },
        text: { primary: '#e3e3e8', secondary: '#a9a9b4' },
      },
    },
  },
  shape: { borderRadius: 8 },
  typography: {
    fontFamily: 'system-ui, -apple-system, "Segoe UI", Roboto, sans-serif',
    h1: { fontSize: 'clamp(2.25rem, 6vw, 3.5rem)', fontWeight: 700, letterSpacing: '-0.02em' },
    button: { fontWeight: 600, textTransform: 'none' },
  },
  components: {
    MuiButton: { defaultProps: { disableElevation: true } },
  },
});
