import Button from '@mui/material/Button';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import { APP_NAME } from './appName';

interface MessagePageProps {
  title: string;
  text: string;
  action: 'home' | 'reload';
}

// Both actions load the page again on purpose. That also fixes a tab that was open
// while a new version was installed.
export function MessagePage({ title, text, action }: MessagePageProps) {
  return (
    <Stack
      component="main"
      spacing={2}
      sx={{ minHeight: '100dvh', p: 3, alignItems: 'center', justifyContent: 'center' }}
    >
      <title>{APP_NAME}</title>
      <Typography component="h1" variant="h4" sx={{ textAlign: 'center' }}>
        {title}
      </Typography>
      <Typography sx={{ color: 'text.secondary', textAlign: 'center' }}>{text}</Typography>
      {action === 'home' ? (
        <Button variant="contained" href="/">
          Go to the home page
        </Button>
      ) : (
        <Button variant="contained" onClick={() => window.location.reload()}>
          Try again
        </Button>
      )}
    </Stack>
  );
}
