import Button from '@mui/material/Button';
import Stack from '@mui/material/Stack';
import Typography from '@mui/material/Typography';
import { PenLine } from 'lucide-react';
import { Link } from 'react-router';

export function HomePage() {
  return (
    <Stack
      component="main"
      spacing={3}
      sx={{ minHeight: '100dvh', p: 3, alignItems: 'center', justifyContent: 'center' }}
    >
      <title>Whiteboard</title>
      <Typography variant="h1" sx={{ textAlign: 'center' }}>
        Draw together, in real time.
      </Typography>
      <Typography sx={{ color: 'text.secondary', textAlign: 'center' }}>
        This is an early version. You can try the canvas, but drawings are not saved yet.
      </Typography>
      <Button
        component={Link}
        to="/board/preview"
        variant="contained"
        size="large"
        startIcon={<PenLine size={20} />}
      >
        Open an empty board
      </Button>
    </Stack>
  );
}
