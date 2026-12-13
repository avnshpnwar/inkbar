import Alert from '@mui/material/Alert';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import TextField from '@mui/material/TextField';
import { type SubmitEvent, useState } from 'react';
import { MAX_BOARD_NAME_LENGTH } from '@/core/board';
import { toBoardError } from '@/core/boardError';

interface RenameBoardDialogProps {
  currentName: string;
  rename: (name: string) => Promise<void>;
  onRenamed: () => void;
  onClose: () => void;
}

export function RenameBoardDialog(props: RenameBoardDialogProps) {
  const { currentName, rename, onRenamed, onClose } = props;
  const [name, setName] = useState(currentName);
  const [isSaving, setIsSaving] = useState(false);
  const [errorText, setErrorText] = useState<string>();

  const handleSubmit = async (event: SubmitEvent) => {
    event.preventDefault();
    setIsSaving(true);
    setErrorText(undefined);

    try {
      await rename(name);
      onRenamed();
    } catch (error) {
      setErrorText(toBoardError(error).message);
      setIsSaving(false);
    }
  };

  return (
    <Dialog open fullWidth maxWidth="xs" onClose={isSaving ? undefined : onClose}>
      <form onSubmit={handleSubmit}>
        <DialogTitle>Rename board</DialogTitle>
        <DialogContent>
          <TextField
            autoFocus
            fullWidth
            margin="dense"
            label="Board name"
            helperText="Everyone sees the new name. The link stays the same."
            value={name}
            onChange={(event) => setName(event.target.value)}
            onFocus={(event) => event.target.select()}
            slotProps={{ htmlInput: { maxLength: MAX_BOARD_NAME_LENGTH, autoComplete: 'off' } }}
          />
          {errorText !== undefined && (
            <Alert severity="error" sx={{ mt: 2 }}>
              {errorText}
            </Alert>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={isSaving}>
            Cancel
          </Button>
          <Button
            type="submit"
            variant="contained"
            disabled={name.trim() === '' || name.trim() === currentName}
            loading={isSaving}
          >
            Rename
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
