import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Container from '@mui/material/Container';
import Typography from '@mui/material/Typography';
import { History, Plus } from 'lucide-react';
import { BoardAnimation } from './BoardAnimation';
import { HowItWorks } from './HowItWorks';

interface StartViewProps {
  hasRecentBoards: boolean;
  onCreate: () => void;
  onShowRecent: () => void;
}

// Fills the window without scrolling on a computer. Phones scroll.
export function StartView({ hasRecentBoards, onCreate, onShowRecent }: StartViewProps) {
  return (
    <Container
      maxWidth="xl"
      sx={{
        display: 'flex',
        flexDirection: 'column',
        justifyContent: 'space-evenly',
        flexGrow: 1,
        gap: { xs: 5, md: 3 },
        py: { xs: 4, md: 2 },
      }}
    >
      <Box
        sx={{
          display: 'grid',
          gridTemplateColumns: { xs: '1fr', md: '1fr 1.1fr' },
          alignItems: 'center',
          gap: { xs: 5, md: 8 },
        }}
      >
        <Box>
          <Typography variant="h1" sx={{ textWrap: 'balance' }}>
            Draw together, in real time.
          </Typography>
          <Typography sx={{ mt: 2.5, mb: 4, fontSize: '1.125rem', color: 'text.secondary' }}>
            Create a board, share the link, and start. No account needed.
          </Typography>
          <Box sx={{ display: 'flex', flexWrap: 'wrap', gap: 1.5 }}>
            <Button
              variant="contained"
              size="large"
              startIcon={<Plus size={20} />}
              onClick={onCreate}
            >
              Create board
            </Button>
            {hasRecentBoards && (
              <Button size="large" startIcon={<History size={20} />} onClick={onShowRecent}>
                Recent boards
              </Button>
            )}
          </Box>
        </Box>
        {/* as wide as its height allows: the header and the steps need about 270px */}
        <Box
          sx={{
            width: '100%',
            maxWidth: { md: 'calc((100dvh - 270px) * 520 / 380)' },
            justifySelf: 'center',
          }}
        >
          <BoardAnimation />
        </Box>
      </Box>
      <HowItWorks />
    </Container>
  );
}
