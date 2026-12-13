import CssBaseline from '@mui/material/CssBaseline';
import { ThemeProvider } from '@mui/material/styles';
import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { createBrowserRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { theme } from '@/ui/theme';
import { createRoutes } from './routes';
import { createServices } from './services';

const root = document.getElementById('root');

if (root === null) throw new Error('index.html has no #root element.');

const router = createBrowserRouter(createRoutes(createServices()));

createRoot(root).render(
  <StrictMode>
    <ThemeProvider theme={theme}>
      <CssBaseline enableColorScheme />
      <RouterProvider router={router} />
    </ThemeProvider>
  </StrictMode>,
);
