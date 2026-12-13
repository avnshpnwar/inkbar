import IconButton from '@mui/material/IconButton';
import ListItemIcon from '@mui/material/ListItemIcon';
import Menu from '@mui/material/Menu';
import MenuItem from '@mui/material/MenuItem';
import { Copy, EllipsisVertical, X } from 'lucide-react';
import { useState } from 'react';

interface BoardMenuButtonProps {
  boardName: string;
  onCopyLink: () => void;
  onRemove: () => void;
}

export function BoardMenuButton({ boardName, onCopyLink, onRemove }: BoardMenuButtonProps) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);

  const closeAndRun = (action: () => void) => () => {
    setAnchor(null);
    action();
  };

  return (
    <>
      <IconButton
        aria-label={`Options for ${boardName}`}
        aria-haspopup="menu"
        onClick={(event) => setAnchor(event.currentTarget)}
        sx={{ position: 'absolute', top: '50%', right: 8, transform: 'translateY(-50%)' }}
      >
        <EllipsisVertical size={20} />
      </IconButton>
      <Menu anchorEl={anchor} open={anchor !== null} onClose={() => setAnchor(null)}>
        <MenuItem onClick={closeAndRun(onCopyLink)}>
          <ListItemIcon>
            <Copy size={18} />
          </ListItemIcon>
          Copy link
        </MenuItem>
        <MenuItem onClick={closeAndRun(onRemove)}>
          <ListItemIcon>
            <X size={18} />
          </ListItemIcon>
          Remove from this list
        </MenuItem>
      </Menu>
    </>
  );
}
