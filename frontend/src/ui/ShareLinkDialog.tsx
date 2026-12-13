import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import { Check, Copy } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router';
import { copyText } from './copyText';
import { LinkField } from './LinkField';

interface ShareLinkDialogProps {
  title: string;
  // of the board, without the name of the server
  path: string;
  onClose: () => void;
}

export function ShareLinkDialog({ title, path, onClose }: ShareLinkDialogProps) {
  const [copyResult, setCopyResult] = useState<'copied' | 'forbidden'>();
  const link = window.location.origin + path;

  const handleCopy = async () => {
    setCopyResult((await copyText(link)) ? 'copied' : 'forbidden');
  };

  return (
    <Dialog open fullWidth maxWidth="sm" onClose={onClose}>
      <DialogTitle sx={{ overflowWrap: 'anywhere' }}>{title}</DialogTitle>
      <DialogContent>
        <DialogContentText sx={{ mb: 2.5 }}>
          Send this link to everyone who should draw with you. Anyone who has it can open and edit
          the board.
        </DialogContentText>
        <LinkField link={link} />
        {copyResult === 'forbidden' && (
          <DialogContentText role="alert" variant="body2" sx={{ mt: 1.5 }}>
            Your browser does not allow copying here. Please select the link and copy it yourself.
          </DialogContentText>
        )}
      </DialogContent>
      <DialogActions>
        <Button component={Link} to={path}>
          Open board
        </Button>
        <Button
          autoFocus
          variant="contained"
          startIcon={copyResult === 'copied' ? <Check size={18} /> : <Copy size={18} />}
          onClick={handleCopy}
          sx={{ minWidth: 136 }}
        >
          {copyResult === 'copied' ? 'Link copied' : 'Copy link'}
        </Button>
      </DialogActions>
    </Dialog>
  );
}
