import Box from '@mui/material/Box';
import Card from '@mui/material/Card';
import CardActionArea from '@mui/material/CardActionArea';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import { EyeOff } from 'lucide-react';
import { Link } from 'react-router';
import { getBoardPath } from '@/core/board';
import type { RecentBoard } from '@/core/recentBoards';
import { formatTimeAgo } from '@/core/timeAgo';
import { BoardMenuButton } from './BoardMenuButton';

interface RecentBoardListProps {
  boards: readonly RecentBoard[];
  onCopyLink: (board: RecentBoard) => void;
  onRemove: (board: RecentBoard) => void;
}

export function RecentBoardList({ boards, onCopyLink, onRemove }: RecentBoardListProps) {
  const now = Date.now();

  return (
    <Box
      component="ul"
      sx={{
        display: 'grid',
        gridTemplateColumns: 'repeat(auto-fill, minmax(min(100%, 250px), 1fr))',
        gap: 2,
        p: 0,
        m: 0,
        listStyle: 'none',
      }}
    >
      {boards.map((board) => (
        <Card
          key={board.id}
          component="li"
          variant="outlined"
          sx={{
            position: 'relative',
            transition: 'border-color 200ms, transform 200ms',
            '&:hover': { borderColor: 'primary.main', transform: 'translateY(-2px)' },
          }}
        >
          <CardActionArea component={Link} to={getBoardPath(board.id)} sx={{ p: 2, pr: 7 }}>
            <Typography variant="h3" noWrap title={board.name}>
              {board.name}
            </Typography>
            <Box sx={{ display: 'flex', alignItems: 'center', gap: 0.75, color: 'text.secondary' }}>
              <Typography variant="body2">Opened {formatTimeAgo(board.openedAt, now)}</Typography>
              {!board.isSearchable && (
                <Tooltip title="Hidden from search">
                  <EyeOff size={15} aria-label="Hidden from search" />
                </Tooltip>
              )}
            </Box>
          </CardActionArea>
          <BoardMenuButton
            boardName={board.name}
            onCopyLink={() => onCopyLink(board)}
            onRemove={() => onRemove(board)}
          />
        </Card>
      ))}
    </Box>
  );
}
