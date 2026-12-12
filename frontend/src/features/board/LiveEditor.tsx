import Alert from '@mui/material/Alert';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import type { BoardScene } from '@/core/board';
import type { SceneEditor } from '@/core/ports';
import { LiveBoard, type LiveBoardServices } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';
import { BoardEditor } from './BoardEditor';
import { BoardFailure } from './BoardFailure';
import { LeaveGuard } from './LeaveGuard';
import { SaveButton } from './SaveButton';

interface LiveEditorProps {
  boardId: string;
  scene: BoardScene;
  services: LiveBoardServices;
  onHome: () => void;
}

export function LiveEditor({ boardId, scene, services, onHome }: LiveEditorProps) {
  const [liveBoard] = useState(() => new LiveBoard(boardId, scene, services));
  const [editor, setEditor] = useState<SceneEditor | null>(null);
  const { error, saveStatus, hasRefusedChanges } = useObservable(liveBoard);

  useEffect(() => {
    if (editor === null) return;

    const handleOffline = () => liveBoard.networkLost();
    const handleOnline = () => liveBoard.networkReturned();

    liveBoard.start(editor);
    window.addEventListener('offline', handleOffline);
    window.addEventListener('online', handleOnline);

    return () => {
      window.removeEventListener('offline', handleOffline);
      window.removeEventListener('online', handleOnline);
      liveBoard.stop();
    };
  }, [editor, liveBoard]);

  if (error !== null) return <BoardFailure error={error} />;

  return (
    <>
      <BoardEditor
        elements={scene.elements}
        onHome={onHome}
        onReady={setEditor}
        onChange={() => liveBoard.editorChanged()}
        footer={<SaveButton status={saveStatus} onSave={() => liveBoard.saveNow()} />}
      />
      <LeaveGuard liveBoard={liveBoard} />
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
    </>
  );
}
