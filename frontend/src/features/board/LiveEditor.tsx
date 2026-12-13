import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import type { BoardScene } from '@/core/board';
import type { BoardScreen } from '@/core/ports';
import { LiveBoard, type LiveBoardServices } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';
import { BoardEditor } from './BoardEditor';
import { BoardFailure } from './BoardFailure';
import { FollowerCount } from './FollowerCount';
import { focusEditor } from './focusEditor';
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
  const [screen, setScreen] = useState<BoardScreen | null>(null);
  const { error, saveStatus, hasRefusedChanges, imageError } = useObservable(liveBoard);
  const { presenter, summonedBy } = useObservable(people);
  const isPresentation = presenter !== null;
  const isLocked = presenter !== null && !presenter.isMe;

  usePageActivity(people);

  useEffect(() => {
    if (screen === null) return;

    const handleOffline = () => liveBoard.networkLost();
    const handleOnline = () => liveBoard.networkReturned();

    liveBoard.start(screen);
    window.addEventListener('offline', handleOffline);
    window.addEventListener('online', handleOnline);

    return () => {
      window.removeEventListener('offline', handleOffline);
      window.removeEventListener('online', handleOnline);
      liveBoard.stop();
    };
  }, [screen, liveBoard]);

  useEffect(() => {
    // someone may be writing a text, which must not lose the focus
    if (!isPresentation && document.activeElement === document.body) focusEditor();
  }, [isPresentation]);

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
          onReady={setScreen}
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
        open={imageError !== null}
        anchorOrigin={{ vertical: 'top', horizontal: 'center' }}
        sx={{ mt: 7 }}
      >
        <Alert
          severity="error"
          onClose={() => {
            liveBoard.dismissImageError();
            focusEditor();
          }}
        >
          The image could not be added. {imageError?.message}
        </Alert>
      </Snackbar>
      <Snackbar
        open={hasRefusedChanges}
        anchorOrigin={{ vertical: 'top', horizontal: 'center' }}
        sx={{ mt: 7 }}
      >
        <Alert
          severity="error"
          onClose={() => {
            liveBoard.dismissRefusedChanges();
            focusEditor();
          }}
        >
          Some of your changes could not be saved, because a shape or the board is too large. Others
          cannot see them.
        </Alert>
      </Snackbar>
    </Box>
  );
}
