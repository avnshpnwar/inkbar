import { Save, SaveOff } from 'lucide-react';
import type { SaveStatus } from '@/core/sync/liveBoard';
import { CornerButton } from './CornerButton';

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

export function SaveButton({ status, onSave }: SaveButtonProps) {
  const { text, color } = looks[status];

  return (
    <CornerButton tooltip={text} data-save-status={status} onClick={onSave} sx={{ color }}>
      {status === 'offline' ? <SaveOff /> : <Save />}
      {status === 'saving' && <Dot />}
    </CornerButton>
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
