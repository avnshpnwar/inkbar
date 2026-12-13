import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import TextField from '@mui/material/TextField';
import { type SubmitEvent, useState } from 'react';

interface NameDialogProps {
  initialName: string;
  maxLength: number;
  submitLabel: string;
  onSubmit: (name: string) => void;
  // without it the dialog stays until a name is entered
  onCancel?: () => void;
}

export function NameDialog(props: NameDialogProps) {
  const { initialName, maxLength, submitLabel, onSubmit, onCancel } = props;
  const [name, setName] = useState(initialName);

  const handleSubmit = (event: SubmitEvent) => {
    event.preventDefault();
    onSubmit(name.trim());
  };

  return (
    <Dialog open fullWidth maxWidth="xs" onClose={() => onCancel?.()}>
      <form onSubmit={handleSubmit}>
        <DialogTitle>What's your name?</DialogTitle>
        <DialogContent>
          <DialogContentText sx={{ mb: 2 }}>
            Others on a board see it next to your cursor.
          </DialogContentText>
          <TextField
            autoFocus
            fullWidth
            label="Your name"
            value={name}
            onChange={(event) => setName(event.target.value)}
            slotProps={{ htmlInput: { maxLength, autoComplete: 'nickname' } }}
          />
        </DialogContent>
        <DialogActions>
          {onCancel !== undefined && <Button onClick={onCancel}>Cancel</Button>}
          <Button type="submit" variant="contained" disabled={name.trim() === ''}>
            {submitLabel}
          </Button>
        </DialogActions>
      </form>
    </Dialog>
  );
}
