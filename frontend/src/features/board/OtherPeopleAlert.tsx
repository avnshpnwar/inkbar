import Alert from '@mui/material/Alert';

interface OtherPeopleAlertProps {
  // people on the board now, without me
  otherCount: number;
}

// For dialogs about something that changes the board for everyone.
export function OtherPeopleAlert({ otherCount }: OtherPeopleAlertProps) {
  if (otherCount === 0) return null;

  return (
    <Alert severity="warning" sx={{ mt: 2 }}>
      {otherCount === 1
        ? '1 other person is on this board now.'
        : `${otherCount} other people are on this board now.`}
    </Alert>
  );
}
