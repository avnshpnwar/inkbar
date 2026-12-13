import Box from '@mui/material/Box';
import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { getBoardPath } from '@/core/board';
import type { BoardManager } from '@/core/boardManager';
import { BoardOpening } from '@/core/boardOpening';
import type { RecentBoards } from '@/core/recentBoards';
import type { LiveBoardServices } from '@/core/sync/liveBoard';
import { MAX_USER_NAME_LENGTH } from '@/core/userName';
import { LoadingPage } from '@/ui/LoadingPage';
import { NameDialog } from '@/ui/NameDialog';
import { useObservable } from '@/ui/useObservable';
import { BoardFailure } from './BoardFailure';
import { LiveEditor } from './LiveEditor';

export interface BoardPageProps extends LiveBoardServices {
  boardId: string;
  boardManager: BoardManager;
  recentBoards: RecentBoards;
}

export function BoardPage(props: BoardPageProps) {
  const { boardId, boardManager, recentBoards, ...services } = props;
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
      <LiveEditor
        openedBoard={state.board}
        scene={state.scene}
        services={services}
        boardManager={boardManager}
        onHome={() => navigate('/')}
        onOpenBoard={(newBoardId) => navigate(getBoardPath(newBoardId))}
      />
    </Box>
  );
}
