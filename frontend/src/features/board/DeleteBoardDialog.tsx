import Alert from '@mui/material/Alert';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import TextField from '@mui/material/TextField';
import { type SubmitEvent, useState } from 'react';
import { isSameBoardName } from '@/core/board';
import { toBoardError } from '@/core/boardError';

interface DeleteBoardDialogProps {
  boardName: string;
  // people on the board now, without me
  otherCount: number;
  deleteBoard: () => Promise<void>;
  onDeleted: () => void;
  onClose: () => void;
}

// Asks for the name, because anyone with the link can delete the board for everyone.
export function DeleteBoardDialog(props: DeleteBoardDialogProps) {
  const { boardName, otherCount, deleteBoard, onDeleted, onClose } = props;
  const [typedName, setTypedName] = useState('');
  const [isDeleting, setIsDeleting] = useState(false);
  const [errorText, setErrorText] = useState<string>();

  const handleSubmit = async (event: SubmitEvent) => {
    event.preventDefault();
    setIsDeleting(true);
    setErrorText(undefined);

    try {
      await deleteBoard();
      onDeleted();
    } catch (error) {
      setErrorText(toBoardError(error).message);
      setIsDeleting(false);
    }
  };

  return (
    <Dialog open fullWidth maxWidth="xs" onClose={isDeleting ? undefined : onClose}>
      <form onSubmit={handleSubmit}>
        <DialogTitle>Delete this board for everyone?</DialogTitle>
        <DialogContent>
          <DialogContentText>
            The link stops working at once, and you cannot undo this. Only the person who runs the
            server can bring the board back, for a limited time.
          </DialogContentText>
          {otherCount > 0 && (
            <Alert severity="warning" sx={{ mt: 2 }}>
              {otherCount === 1
                ? '1 other person is on this board now.'
                : `${otherCount} other people are on this board now.`}
            </Alert>
          )}
          <DialogContentText sx={{ mt: 2, mb: 1, overflowWrap: 'anywhere' }}>
            To confirm, type the name of the board: <strong>{boardName}</strong>
          </DialogContentText>
          <TextField
            autoFocus
            fullWidth
            margin="dense"
            label="Board name"
            value={typedName}
            onChange={(event) => setTypedName(event.target.value)}
            slotProps={{ htmlInput: { autoComplete: 'off' } }}
          />
          {errorText !== undefined && (
            <Alert severity="error" sx={{ mt: 2 }}>
              {errorText}
            </Alert>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={isDeleting}>
            Cancel
          </Button>
          <Button
            type="submit"
            variant="contained"
            color="error"
            disabled={!isSameBoardName(typedName, boardName)}
            loading={isDeleting}
          >
            Delete board
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
