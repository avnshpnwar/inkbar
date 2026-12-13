import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import type { BoardScene } from '@/core/board';
import type { BoardView, SceneEditor } from '@/core/ports';
import { LiveBoard, type LiveBoardServices } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';
import { BoardEditor } from './BoardEditor';
import { BoardFailure } from './BoardFailure';
import { FollowerCount } from './FollowerCount';
import { LeaveGuard } from './LeaveGuard';
import { PresentationBar } from './PresentationBar';
import { PresentButton } from './PresentButton';
import { SaveButton } from './SaveButton';
import { usePageActivity } from './usePageActivity';

const SUMMON_NOTICE_MS = 4_000;

interface LiveEditorProps {
  boardId: string;
  scene: BoardScene;
  services: LiveBoardServices;
  onHome: () => void;
}

export function LiveEditor({ boardId, scene, services, onHome }: LiveEditorProps) {
  const [liveBoard] = useState(() => new LiveBoard(boardId, scene, services));
  const { people } = liveBoard;
  const [ready, setReady] = useState<{ editor: SceneEditor; view: BoardView } | null>(null);
  const { error, saveStatus, hasRefusedChanges } = useObservable(liveBoard);
  const { presenter, summonedBy } = useObservable(people);
  const isLocked = presenter !== null && !presenter.isMe;

  usePageActivity(people);

  useEffect(() => {
    if (ready === null) return;

    const handleOffline = () => liveBoard.networkLost();
    const handleOnline = () => liveBoard.networkReturned();

    liveBoard.start(ready.editor, ready.view);
    window.addEventListener('offline', handleOffline);
    window.addEventListener('online', handleOnline);

    return () => {
      window.removeEventListener('offline', handleOffline);
      window.removeEventListener('online', handleOnline);
      liveBoard.stop();
    };
  }, [ready, liveBoard]);

  if (error !== null) return <BoardFailure error={error} />;

  return (
    <Box sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
      {presenter !== null && (
        <PresentationBar
          key={presenter.userId}
          presenter={presenter}
          onStop={() => people.stopPresenting(presenter.userId)}
        />
      )}
      <Box inert={isLocked} sx={{ flex: 1, minHeight: 0 }}>
        <BoardEditor
          elements={scene.elements}
          isLocked={isLocked}
          onHome={onHome}
          onReady={(editor, view) => setReady({ editor, view })}
          onChange={() => liveBoard.editorChanged()}
          onPointerChange={(pointer) => people.pointerChanged(pointer)}
          onFollow={(userId) => people.follow(userId)}
          footer={
            <>
              <PresentButton people={people} />
              <SaveButton status={saveStatus} onSave={() => liveBoard.saveNow()} />
            </>
          }
          topRight={<FollowerCount people={people} />}
        />
      </Box>
      <LeaveGuard liveBoard={liveBoard} />
      <Snackbar
        open={summonedBy !== null}
        message={summonedBy === null ? '' : `${summonedBy.name} brought everyone here`}
        autoHideDuration={SUMMON_NOTICE_MS}
        onClose={(_event, reason) => {
          if (reason === 'timeout') people.dismissSummon();
        }}
        anchorOrigin={{ vertical: 'top', horizontal: 'center' }}
        sx={{ mt: 7 }}
      />
      <Snackbar
        open={hasRefusedChanges}
        anchorOrigin={{ vertical: 'top', horizontal: 'center' }}
        sx={{ mt: 7 }}
      >
        <Alert severity="error" onClose={() => liveBoard.dismissRefusedChanges()}>
          Some of your changes could not be saved, because a shape or the board is too large. Others
          cannot see them.
        </Alert>
      </Snackbar>
    </Box>
  );
}
