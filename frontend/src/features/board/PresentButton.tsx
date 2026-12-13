import ListItemIcon from '@mui/material/ListItemIcon';
import ListItemText from '@mui/material/ListItemText';
import Menu from '@mui/material/Menu';
import MenuItem from '@mui/material/MenuItem';
import { LocateFixed, Presentation } from 'lucide-react';
import { useState } from 'react';
import type { BoardPeople } from '@/core/sync/boardPeople';
import { useObservable } from '@/ui/useObservable';
import { CornerButton } from './CornerButton';

interface PresentButtonProps {
  people: BoardPeople;
}

export function PresentButton({ people }: PresentButtonProps) {
  const { isConnected, presenter } = useObservable(people);
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const isAvailable = isConnected && presenter === null;

  const choose = (action: () => void) => {
    setAnchor(null);
    action();
  };

  return (
    <>
      <CornerButton
        tooltip={getTooltip(isConnected, presenter !== null)}
        aria-label="Present"
        aria-haspopup="menu"
        // a disabled button would not show why
        aria-disabled={!isAvailable}
        onClick={(event) => {
          if (isAvailable) setAnchor(event.currentTarget);
        }}
        sx={isAvailable ? null : { opacity: 0.5 }}
      >
        <Presentation />
      </CornerButton>
      <Menu
        open={anchor !== null && isAvailable}
        anchorEl={anchor}
        onClose={() => setAnchor(null)}
        anchorOrigin={{ vertical: 'top', horizontal: 'right' }}
        transformOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        <MenuItem onClick={() => choose(() => people.bringEveryoneHere())}>
          <ListItemIcon>
            <LocateFixed size={20} />
          </ListItemIcon>
          <ListItemText
            primary="Bring everyone here"
            secondary="Moves everyone's view to yours once"
          />
        </MenuItem>
        <MenuItem onClick={() => choose(() => people.startPresenting())}>
          <ListItemIcon>
            <Presentation size={20} />
          </ListItemIcon>
          <ListItemText
            primary="Start presenting"
            secondary="Everyone sees your view until you stop"
          />
        </MenuItem>
      </Menu>
    </>
  );
}

function getTooltip(isConnected: boolean, isPresenting: boolean): string {
  if (!isConnected) return "You can't present while you're offline.";

  return isPresenting ? 'You are presenting' : 'Present';
}
