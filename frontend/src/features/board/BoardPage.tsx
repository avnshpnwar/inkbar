import Box from '@mui/material/Box';
import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { BoardOpening } from '@/core/boardOpening';
import type { RecentBoards } from '@/core/recentBoards';
import type { LiveBoardServices } from '@/core/sync/liveBoard';
import { MAX_USER_NAME_LENGTH } from '@/core/userName';
import { APP_NAME } from '@/ui/appName';
import { LoadingPage } from '@/ui/LoadingPage';
import { NameDialog } from '@/ui/NameDialog';
import { useObservable } from '@/ui/useObservable';
import { BoardFailure } from './BoardFailure';
import { LiveEditor } from './LiveEditor';

export interface BoardPageProps extends LiveBoardServices {
  boardId: string;
  recentBoards: RecentBoards;
}

export function BoardPage({ boardId, recentBoards, ...services }: BoardPageProps) {
  const { boardApi, userName } = services;
  const navigate = useNavigate();
  const [boardOpening] = useState(() => new BoardOpening(boardId, boardApi, recentBoards));
  const state = useObservable(boardOpening);
  const name = useObservable(userName);

  useEffect(() => {
    void boardOpening.start();
  }, [boardOpening]);

  if (state.status === 'loading') return <LoadingPage />;

  if (state.status === 'failed') return <BoardFailure error={state.error} />;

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
      <LiveEditor
        boardId={boardId}
        scene={state.scene}
        services={services}
        onHome={() => navigate('/')}
      />
    </Box>
  );
}
