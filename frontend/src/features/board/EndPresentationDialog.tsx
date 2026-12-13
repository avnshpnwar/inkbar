import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import { useState } from 'react';

interface EndPresentationDialogProps {
  presenterName: string;
  onEnd: () => void;
  onClose: () => void;
}

// Asks twice, because it ends someone else's presentation for the whole board.
export function EndPresentationDialog(props: EndPresentationDialogProps) {
  const { presenterName, onEnd, onClose } = props;
  const [isSure, setIsSure] = useState(false);

  const end = () => {
    onClose();
    onEnd();
  };

  return (
    <Dialog open maxWidth="xs" onClose={onClose}>
      <DialogTitle>{isSure ? 'Are you sure?' : `End ${presenterName}'s presentation?`}</DialogTitle>
      <DialogContent>
        <DialogContentText>
          {isSure
            ? 'This ends it for everyone on the board.'
            : 'Until it ends, everyone sees the same view and only the presenter can draw.'}
        </DialogContentText>
      </DialogContent>
      <DialogActions>
        {/* on the other side of the next question, so a double click cannot answer both */}
        {isSure && (
          <Button color="error" onClick={end}>
            End for everyone
          </Button>
        )}
        <Button variant={isSure ? 'contained' : 'text'} onClick={onClose}>
          Cancel
        </Button>
        {!isSure && (
          <Button variant="contained" onClick={() => setIsSure(true)}>
            End presentation
          </Button>
        )}
      </DialogActions>
    </Dialog>
  );
}
