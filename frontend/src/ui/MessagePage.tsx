import Button from '@mui/material/Button';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';

interface MessagePageProps {
  title: string;
  text: string;
  actionLabel: string;
  actionHref: string;
}

// The link is a normal one on purpose: loading the page again also fixes a tab
// that was open while a new version was installed.
export function MessagePage({ title, text, actionLabel, actionHref }: MessagePageProps) {
  return (
    <Stack
      component="main"
      spacing={2}
      sx={{ minHeight: '100dvh', p: 3, alignItems: 'center', justifyContent: 'center' }}
    >
      <Typography component="h1" variant="h4" sx={{ textAlign: 'center' }}>
        {title}
      </Typography>
      <Typography sx={{ color: 'text.secondary', textAlign: 'center' }}>{text}</Typography>
      <Button variant="contained" href={actionHref}>
        {actionLabel}
      </Button>
    </Stack>
  );
}
