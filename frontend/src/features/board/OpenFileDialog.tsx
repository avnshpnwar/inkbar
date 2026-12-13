import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import type { Drawing } from './drawingFile';
import { OtherPeopleAlert } from './OtherPeopleAlert';

interface OpenFileDialogProps {
  drawing: Drawing;
  // people on the board now, without me
  otherCount: number;
  onReplace: (drawing: Drawing) => void;
  onClose: () => void;
}

export function OpenFileDialog({ drawing, otherCount, onReplace, onClose }: OpenFileDialogProps) {
  return (
    <Dialog open fullWidth maxWidth="xs" onClose={onClose}>
      <DialogTitle>Replace the drawing for everyone?</DialogTitle>
      <DialogContent>
        <DialogContentText>
          The drawing in the file replaces everything on this board. You can undo this. To keep
          both, open the file on a new board instead.
        </DialogContentText>
        <OtherPeopleAlert otherCount={otherCount} />
      </DialogContent>
      <DialogActions>
        <Button autoFocus onClick={onClose}>
          Cancel
        </Button>
        <Button variant="contained" onClick={() => onReplace(drawing)}>
          Replace drawing
        </Button>
      </DialogActions>
    </Dialog>
  );
}
