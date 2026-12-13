import Alert from '@mui/material/Alert';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import FormControlLabel from '@mui/material/FormControlLabel';
import FormHelperText from '@mui/material/FormHelperText';
import Switch from '@mui/material/Switch';
import TextField from '@mui/material/TextField';
import { type SubmitEvent, useState } from 'react';

interface NewBoardDialogProps {
  title: string;
  text?: string;
  initialName: string;
  isHiddenAtFirst: boolean;
  maxNameLength: number;
  submitLabel: string;
  // what must finish before the board can be made
  waitingText?: string | undefined;
  // fails with an error whose message is shown
  onSubmit: (name: string, isSearchable: boolean) => Promise<void>;
  onClose: () => void;
}

export function NewBoardDialog(props: NewBoardDialogProps) {
  const { title, text, initialName, isHiddenAtFirst, maxNameLength, submitLabel } = props;
  const { waitingText, onSubmit, onClose } = props;
  const [name, setName] = useState(initialName);
  const [isHidden, setIsHidden] = useState(isHiddenAtFirst);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [errorText, setErrorText] = useState<string>();

  const handleSubmit = async (event: SubmitEvent) => {
    event.preventDefault();
    setIsSubmitting(true);
    setErrorText(undefined);

    try {
      await onSubmit(name.trim(), !isHidden);
    } catch (error) {
      setErrorText(error instanceof Error ? error.message : String(error));
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open fullWidth maxWidth="xs" onClose={isSubmitting ? undefined : onClose}>
      <form onSubmit={handleSubmit}>
        <DialogTitle>{title}</DialogTitle>
        <DialogContent>
          {text !== undefined && <DialogContentText sx={{ mb: 1.5 }}>{text}</DialogContentText>}
          <TextField
            autoFocus
            fullWidth
            margin="dense"
            label="Board name"
            placeholder="Sprint planning"
            value={name}
            onChange={(event) => setName(event.target.value)}
            onFocus={(event) => event.target.select()}
            slotProps={{ htmlInput: { maxLength: maxNameLength, autoComplete: 'off' } }}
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
          {waitingText !== undefined && (
            <Alert severity="info" sx={{ mt: 2 }}>
              {waitingText}
            </Alert>
          )}
          {errorText !== undefined && (
            <Alert severity="error" sx={{ mt: 2 }}>
              {errorText}
            </Alert>
          )}
        </DialogContent>
        <DialogActions>
          <Button onClick={onClose} disabled={isSubmitting}>
            Cancel
          </Button>
          <Button
            type="submit"
            variant="contained"
            disabled={name.trim() === '' || waitingText !== undefined}
            loading={isSubmitting}
          >
            {submitLabel}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
