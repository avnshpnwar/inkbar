import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { BoardOpening } from '@/core/boardOpening';
import type { BoardApi } from '@/core/ports';
import type { RecentBoards } from '@/core/recentBoards';
import { MAX_USER_NAME_LENGTH, type UserName } from '@/core/userName';
import { APP_NAME } from '@/ui/appName';
import { LoadingPage } from '@/ui/LoadingPage';
import { MessagePage } from '@/ui/MessagePage';
import { NameDialog } from '@/ui/NameDialog';
import { useObservable } from '@/ui/useObservable';
import { BoardEditor } from './BoardEditor';

export interface BoardPageProps {
  boardId: string;
  boardApi: BoardApi;
  recentBoards: RecentBoards;
  userName: UserName;
}

export function BoardPage({ boardId, boardApi, recentBoards, userName }: BoardPageProps) {
  const navigate = useNavigate();
  const [boardOpening] = useState(() => new BoardOpening(boardId, boardApi, recentBoards));
  const state = useObservable(boardOpening);
  const name = useObservable(userName);
  const [isNoticeOpen, setIsNoticeOpen] = useState(true);

  useEffect(() => {
    void boardOpening.start();
  }, [boardOpening]);

  if (state.status === 'loading') return <LoadingPage />;

  if (state.status === 'failed') {
    const isMissing = state.error.reason === 'notFound';

    return (
      <MessagePage
        title={isMissing ? 'Board not found' : 'The board could not be opened'}
        text={
          isMissing
            ? 'Please check the link, or ask the person who sent it to you.'
            : state.error.message
        }
        action={isMissing ? 'home' : 'reload'}
      />
    );
  }

  // before the editor, which takes the keyboard as soon as it is there
  if (name === '') {
    return (
      <NameDialog
        initialName=""
        maxLength={MAX_USER_NAME_LENGTH}
        submitLabel="Open board"
        onSubmit={(newName) => userName.change(newName)}
      />
    );
  }

  return (
    <Box component="main" sx={{ height: '100dvh' }}>
      <title>{`${state.board.name} - ${APP_NAME}`}</title>
      <BoardEditor elements={state.elements} onHome={() => navigate('/')} />
      {/* until drawings are sent to the server (milestone F2) */}
      <Snackbar
        open={isNoticeOpen}
        autoHideDuration={10_000}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'center' }}
        onClose={(_event, reason) => {
          if (reason !== 'clickaway') setIsNoticeOpen(false);
        }}
      >
        <Alert severity="warning" onClose={() => setIsNoticeOpen(false)}>
          This is an early version. What you draw here is not saved yet.
        </Alert>
      </Snackbar>
    </Box>
  );
}
