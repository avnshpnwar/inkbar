import Box from '@mui/material/Box';
import Tooltip from '@mui/material/Tooltip';
import { Eye } from 'lucide-react';
import type { BoardPeople } from '@/core/sync/boardPeople';
import { useObservable } from '@/ui/useObservable';

interface FollowerCountProps {
  people: BoardPeople;
}

// Next to the people on the board, and only while someone follows me. Excalidraw knows
// who does, but does not show it.
export function FollowerCount({ people }: FollowerCountProps) {
  const { followers } = useObservable(people);

  if (followers.length === 0) return null;

  const text = `Following you: ${followers.map((follower) => follower.name).join(', ')}`;

  return (
    <Tooltip title={text}>
      <Box
        role="img"
        aria-label={text}
        sx={{
          display: 'flex',
          alignItems: 'center',
          gap: 0.5,
          height: 'var(--lg-button-size)',
          px: 1,
          borderRadius: 'var(--border-radius-lg)',
          bgcolor: 'var(--color-surface-low)',
          color: 'primary.main',
          fontSize: 13,
        }}
      >
        <Eye size={16} />
        {followers.length}
      </Box>
    </Tooltip>
  );
}
