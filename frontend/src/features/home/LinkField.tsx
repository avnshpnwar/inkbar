import TextField from '@mui/material/TextField';

interface LinkFieldProps {
  link: string;
}

// Selected as soon as it is focused, so it can also be copied by hand.
export function LinkField({ link }: LinkFieldProps) {
  return (
    <TextField
      fullWidth
      label="Link to the board"
      value={link}
      onFocus={(event) => event.target.select()}
      slotProps={{ htmlInput: { readOnly: true } }}
    />
  );
}
