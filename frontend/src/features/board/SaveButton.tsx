import ButtonBase from '@mui/material/ButtonBase';
import Tooltip from '@mui/material/Tooltip';
import { Save, SaveOff } from 'lucide-react';
import type { SaveStatus } from '@/core/sync/liveBoard';

const looks: Record<SaveStatus, { text: string; color: string }> = {
  saved: { text: 'All changes saved', color: 'text.secondary' },
  saving: { text: 'Saving changes. Click to save now.', color: 'success.main' },
  offline: {
    text: "You're offline. Your changes will be saved when you reconnect.",
    color: 'warning.main',
  },
};

interface SaveButtonProps {
  status: SaveStatus;
  onSave: () => void;
}

// Has the size and the background of Excalidraw's help button, which is next to it.
export function SaveButton({ status, onSave }: SaveButtonProps) {
  const { text, color } = looks[status];

  return (
    <Tooltip title={text} placement="top">
      <ButtonBase
        data-save-status={status}
        onClick={onSave}
        sx={{
          width: 'var(--lg-button-size)',
          height: 'var(--lg-button-size)',
          borderRadius: 'var(--border-radius-lg)',
          bgcolor: 'var(--color-surface-low)',
          boxShadow: '0 0 0 1px var(--color-surface-lowest)',
          color,
          transition: 'color 200ms',
          '&.Mui-focusVisible': { outline: '2px solid', outlineColor: 'primary.main' },
          '& svg': { width: 'var(--lg-icon-size)', height: 'var(--lg-icon-size)' },
        }}
      >
        {status === 'offline' ? <SaveOff /> : <Save />}
        {status === 'saving' && <Dot />}
      </ButtonBase>
    </Tooltip>
  );
}

function Dot() {
  return (
    <span
      style={{
        position: 'absolute',
        top: 5,
        right: 5,
        width: 7,
        height: 7,
        borderRadius: '50%',
        background: 'currentColor',
      }}
    />
  );
}
