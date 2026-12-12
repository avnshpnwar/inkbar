import Alert from '@mui/material/Alert';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import FormControlLabel from '@mui/material/FormControlLabel';
import FormHelperText from '@mui/material/FormHelperText';
import Switch from '@mui/material/Switch';
import TextField from '@mui/material/TextField';
import { type SubmitEvent, useState } from 'react';
import { type Board, MAX_BOARD_NAME_LENGTH } from '@/core/board';
import { toBoardError } from '@/core/boardError';

interface CreateBoardDialogProps {
  createBoard: (name: string, isSearchable: boolean) => Promise<Board>;
  onCreated: (board: Board) => void;
  onClose: () => void;
}

export function CreateBoardDialog({ createBoard, onCreated, onClose }: CreateBoardDialogProps) {
  const [name, setName] = useState('');
  const [isHidden, setIsHidden] = useState(false);
  const [isCreating, setIsCreating] = useState(false);
  const [errorText, setErrorText] = useState<string>();

  const handleSubmit = async (event: SubmitEvent) => {
    event.preventDefault();
    setIsCreating(true);
    setErrorText(undefined);

    try {
      onCreated(await createBoard(name.trim(), !isHidden));
    } catch (error) {
      setErrorText(toBoardError(error).message);
      setIsCreating(false);
    }
  };

  return (
    <Dialog open fullWidth maxWidth="xs" onClose={isCreating ? undefined : onClose}>
      <form onSubmit={handleSubmit}>
        <DialogTitle>Create a board</DialogTitle>
        <DialogContent>
          <TextField
            autoFocus
            fullWidth
            margin="dense"
            label="Board name"
            placeholder="Sprint planning"
            value={name}
            onChange={(event) => setName(event.target.value)}
            slotProps={{ htmlInput: { maxLength: MAX_BOARD_NAME_LENGTH, autoComplete: 'off' } }}
          />
          <FormControlLabel
            sx={{ mt: 1.5 }}
            label="Hide from search"
            control={
              <Switch
                checked={isHidden}
                onChange={(event) => setIsHidden(event.target.checked)}
                slotProps={{ input: { 'aria-describedby': 'hide-board-help' } }}
              />
            }
          />
          <FormHelperText id="hide-board-help">
            {isHidden
              ? 'Only people with the link can find this board.'
              : 'Anyone who can open this site can find this board by its name.'}
          </FormHelperText>
          {errorText !== undefined && (
            <Alert severity="error" sx={{ mt: 2 }}>
              {errorText}
            </Alert>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={isCreating}>
            Cancel
          </Button>
          <Button
            type="submit"
            variant="contained"
            disabled={name.trim() === ''}
            loading={isCreating}
          >
            Create board
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
