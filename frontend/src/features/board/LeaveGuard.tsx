import Alert from '@mui/material/Alert';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogContentText from '@mui/material/DialogContentText';
import DialogTitle from '@mui/material/DialogTitle';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import { useBlocker } from 'react-router';
import type { LiveBoard } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';

interface LeaveGuardProps {
  liveBoard: LiveBoard;
}

// Nobody leaves by accident while their own work is not in the database. Leaving
// within the app waits for the save. Closing the tab can only be asked about by the
// browser, in its own words.
export function LeaveGuard({ liveBoard }: LeaveGuardProps) {
  const { hasUnsavedWork, saveStatus } = useObservable(liveBoard);
  const [isNoticeOpen, setIsNoticeOpen] = useState(false);
  const blocker = useBlocker(() => liveBoard.hasUnsavedWork());
  const isOffline = saveStatus === 'offline';

  useEffect(() => {
    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      if (!liveBoard.hasUnsavedWork()) return;

      event.preventDefault();
      liveBoard.saveNow();
      setIsNoticeOpen(true);
    };

    window.addEventListener('beforeunload', handleBeforeUnload);

    return () => window.removeEventListener('beforeunload', handleBeforeUnload);
  }, [liveBoard]);

  useEffect(() => {
    if (blocker.state === 'blocked') liveBoard.saveNow();
  }, [blocker.state, liveBoard]);

  useEffect(() => {
    // asked again, because the state is a moment older than the drawing
    if (hasUnsavedWork || liveBoard.hasUnsavedWork()) return;

    setIsNoticeOpen(false);
    blocker.proceed?.();
  }, [hasUnsavedWork, blocker, liveBoard]);

  return (
    <>
      <Dialog
        open={blocker.state === 'blocked'}
        maxWidth="xs"
        onClose={() => blocker.reset?.()}
        // usually saved before anyone can read it
        transitionDuration={{ enter: 400, exit: 0 }}
      >
        <DialogTitle>{isOffline ? "You're offline" : 'Saving your changes'}</DialogTitle>
        <DialogContent>
          <DialogContentText>
            {isOffline
              ? 'Your latest changes have not been saved. If you leave now, they will be lost.'
              : 'Your latest changes are still being saved. This takes a moment, and the board closes by itself afterwards.'}
          </DialogContentText>
        </DialogContent>
        <DialogActions>
          <Button color={isOffline ? 'error' : 'primary'} onClick={() => blocker.proceed?.()}>
            Leave anyway
          </Button>
          <Button variant="contained" onClick={() => blocker.reset?.()}>
            Stay on this board
          </Button>
        </DialogActions>
      </Dialog>
      <Snackbar
        open={isNoticeOpen}
        anchorOrigin={{ vertical: 'top', horizontal: 'center' }}
        sx={{ mt: 7 }}
      >
        <Alert severity={isOffline ? 'warning' : 'info'}>
          {isOffline
            ? "You're offline. Please keep this page open until your latest changes are saved."
            : 'Your latest changes are still being saved. Please keep this page open for a moment.'}
        </Alert>
      </Snackbar>
    </>
  );
}
