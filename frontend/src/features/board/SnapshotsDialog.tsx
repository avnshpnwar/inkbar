import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import CircularProgress from '@mui/material/CircularProgress';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemText from '@mui/material/ListItemText';
import { useEffect, useState } from 'react';
import type { BoardSnapshot } from '@/core/board';
import { toBoardError } from '@/core/boardError';
import { formatTimeAgo } from '@/core/timeAgo';

interface SnapshotsDialogProps {
  loadSnapshots: () => Promise<BoardSnapshot[]>;
  // returns the id of the new board
  restore: (snapshotId: string) => Promise<string>;
  onRestored: (newBoardId: string) => void;
  onClose: () => void;
}

const dateFormat = new Intl.DateTimeFormat('en', { dateStyle: 'full', timeStyle: 'short' });

export function SnapshotsDialog(props: SnapshotsDialogProps) {
  const { loadSnapshots, restore, onRestored, onClose } = props;
  const [load] = useState(() => loadSnapshots);
  const [snapshots, setSnapshots] = useState<readonly BoardSnapshot[]>();
  const [restoringId, setRestoringId] = useState<string>();
  const [errorText, setErrorText] = useState<string>();

  const isLoading = snapshots === undefined && errorText === undefined;
  const isRestoring = restoringId !== undefined;

  useEffect(() => {
    load().then(setSnapshots, (error) => setErrorText(toBoardError(error).message));
  }, [load]);

  const handleRestore = async (snapshotId: string) => {
    setRestoringId(snapshotId);
    setErrorText(undefined);

    try {
      onRestored(await restore(snapshotId));
    } catch (error) {
      setErrorText(toBoardError(error).message);
      setRestoringId(undefined);
    }
  };

  return (
    <Dialog open fullWidth maxWidth="sm" onClose={isRestoring ? undefined : onClose}>
      <DialogTitle>Snapshots of this board</DialogTitle>
      <DialogContent>
        <DialogContentText>
          The server keeps a copy of the drawing from the last nights it was changed. Restoring one
          opens it as a new board. This board stays as it is.
        </DialogContentText>
        {isLoading && (
          <Box sx={{ display: 'flex', justifyContent: 'center', py: 3 }}>
            <CircularProgress size={28} aria-label="Loading snapshots" />
          </Box>
        )}
        {snapshots?.length === 0 && (
          <DialogContentText sx={{ mt: 2 }}>
            There are no snapshots yet. The first one is made in the night after the board was
            changed.
          </DialogContentText>
        )}
        {snapshots !== undefined && snapshots.length > 0 && (
          <List sx={{ mt: 1 }}>
            {snapshots.map(({ id, takenAt, elementCount }) => (
              <ListItem key={id} disableGutters divider sx={{ gap: 2 }}>
                <ListItemText
                  primary={dateFormat.format(new Date(takenAt))}
                  secondary={`${formatTimeAgo(Date.parse(takenAt), Date.now())}, ${formatShapeCount(elementCount)}`}
                />
                <Button
                  variant="outlined"
                  disabled={isRestoring}
                  loading={restoringId === id}
                  onClick={() => handleRestore(id)}
                  sx={{ flexShrink: 0 }}
                >
                  Restore
                </Button>
              </ListItem>
            ))}
          </List>
        )}
        {errorText !== undefined && (
          <Alert severity="error" sx={{ mt: 2 }}>
            {errorText}
          </Alert>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={isRestoring}>
          Close
        </Button>
      </DialogActions>
    </Dialog>
  );
}

function formatShapeCount(count: number): string {
  return count === 1 ? '1 shape' : `${count} shapes`;
}
