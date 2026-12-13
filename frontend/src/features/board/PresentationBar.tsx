import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Typography from '@mui/material/Typography';
import { useState } from 'react';
import type { Presenter } from '@/core/sync/boardPeople';
import { EndPresentationDialog } from './EndPresentationDialog';

interface PresentationBarProps {
  presenter: Presenter;
  onStop: () => void;
}

// The only bar on the board page, and only during a presentation.
export function PresentationBar({ presenter, onStop }: PresentationBarProps) {
  const [isAsking, setIsAsking] = useState(false);

  return (
    <Box
      role="status"
      sx={{
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        gap: 2,
        minHeight: 40,
        px: 2,
        bgcolor: 'primary.main',
        color: 'primary.contrastText',
        userSelect: 'none',
      }}
    >
      <Typography variant="body2" noWrap>
        {presenter.isMe
          ? 'You are presenting. Everyone sees your view.'
          : `${presenter.name} is presenting`}
      </Typography>
      <Button
        size="small"
        color="inherit"
        variant="outlined"
        onClick={presenter.isMe ? onStop : () => setIsAsking(true)}
        sx={{ flexShrink: 0, py: 0 }}
      >
        {presenter.isMe ? 'Stop presenting' : 'End presentation'}
      </Button>
      {isAsking && (
        <EndPresentationDialog
          presenterName={presenter.name}
          onEnd={onStop}
          onClose={() => setIsAsking(false)}
        />
      )}
    </Box>
  );
}
