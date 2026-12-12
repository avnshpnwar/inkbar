import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Container from '@mui/material/Container';
import Typography from '@mui/material/Typography';
import { ArrowLeft } from 'lucide-react';
import { MAX_RECENT_BOARDS, type RecentBoard } from '@/core/recentBoards';
import { RecentBoardList } from './RecentBoardList';

interface RecentViewProps {
  boards: readonly RecentBoard[];
  onBack: () => void;
  onCopyLink: (board: RecentBoard) => void;
  onRemove: (board: RecentBoard) => void;
}

export function RecentView({ boards, onBack, onCopyLink, onRemove }: RecentViewProps) {
  return (
    <Container maxWidth="xl" sx={{ py: 2 }}>
      <Button startIcon={<ArrowLeft size={18} />} onClick={onBack} sx={{ ml: -1 }}>
        Back
      </Button>
      <Box sx={{ mt: 1.5, mb: 3 }}>
        <Typography variant="h2" component="h1" sx={{ fontSize: '1.75rem' }}>
          Recent boards
        </Typography>
        <Typography sx={{ color: 'text.secondary' }}>
          {boards.length === 0
            ? 'Boards you open will appear here.'
            : `The last ${MAX_RECENT_BOARDS} boards you opened. This list is kept only in this browser.`}
        </Typography>
      </Box>
      <RecentBoardList boards={boards} onCopyLink={onCopyLink} onRemove={onRemove} />
    </Container>
  );
}
