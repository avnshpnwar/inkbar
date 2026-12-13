import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import { type Board, type BoardScene, shortenBoardName } from '@/core/board';
import { toBoardError } from '@/core/boardError';
import type { BoardManager } from '@/core/boardManager';
import type { BoardScreen } from '@/core/ports';
import { LiveBoard, type LiveBoardServices } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';
import { BoardEditor } from './BoardEditor';
import { BoardFailure } from './BoardFailure';
import { BoardMenu } from './BoardMenu';
import { FollowerCount } from './FollowerCount';
import { focusEditor } from './focusEditor';
import { LeaveGuard } from './LeaveGuard';
import { PresentationBar } from './PresentationBar';
import { PresentButton } from './PresentButton';
import { RenameBoardDialog } from './RenameBoardDialog';
import { SaveButton } from './SaveButton';
import { SnapshotsDialog } from './SnapshotsDialog';
import { usePageActivity } from './usePageActivity';

const NOTICE_MS = 4_000;

interface LiveEditorProps {
  // as it was when the page was opened
  openedBoard: Board;
  scene: BoardScene;
  services: LiveBoardServices;
  boardManager: BoardManager;
  onHome: () => void;
  onOpenBoard: (boardId: string) => void;
}

export function LiveEditor(props: LiveEditorProps) {
  const { openedBoard, scene, services, boardManager, onHome, onOpenBoard } = props;
  const [liveBoard] = useState(() => new LiveBoard(openedBoard, scene, services));
  const { people } = liveBoard;
  const [screen, setScreen] = useState<BoardScreen | null>(null);
  const { board, error, saveStatus, hasRefusedChanges, imageError } = useObservable(liveBoard);
  const { presenter, summonedBy } = useObservable(people);
  const [dialog, setDialog] = useState<'rename' | 'snapshots' | null>(null);
  const [notice, setNotice] = useState('');
  const [isNoticeOpen, setIsNoticeOpen] = useState(false);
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

  const showNotice = (text: string) => {
    setNotice(text);
    setIsNoticeOpen(true);
  };

  // the menu changes when the server tells everyone
  const toggleSearch = async () => {
    try {
      if (board.isSearchable) {
        await boardManager.hideFromSearch(board.id);
        showNotice('Hidden from search. People need the link to open this board.');
      } else {
        await boardManager.showInSearch(board.id);
        showNotice('Everyone can find this board in search now.');
      }
    } catch (error) {
      showNotice(toBoardError(error).message);
    }
  };

  const closeDialog = () => {
    setDialog(null);
    focusEditor();
  };

  if (error !== null) return <BoardFailure error={error} />;

  return (
    <Box sx={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
      <title>{shortenBoardName(board.name)}</title>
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
          onReady={setScreen}
          onChange={() => liveBoard.editorChanged()}
          onPointerChange={(pointer) => people.pointerChanged(pointer)}
          onFollow={(userId) => people.follow(userId)}
          menu={
            <BoardMenu
              isSearchable={board.isSearchable}
              onHome={onHome}
              onRename={() => setDialog('rename')}
              onToggleSearch={toggleSearch}
              onSnapshots={() => setDialog('snapshots')}
            />
          }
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
      {dialog === 'rename' && (
        <RenameBoardDialog
          currentName={board.name}
          rename={(name) => boardManager.rename(board.id, name)}
          onRenamed={() => {
            closeDialog();
            showNotice('Board renamed');
          }}
          onClose={closeDialog}
        />
      )}
      {dialog === 'snapshots' && (
        <SnapshotsDialog
          loadSnapshots={() => boardManager.getSnapshots(board.id)}
          restore={(snapshotId) => boardManager.restoreSnapshot(board.id, snapshotId)}
          onRestored={(newBoardId) => {
            setDialog(null);
            onOpenBoard(newBoardId);
          }}
          onClose={closeDialog}
        />
      )}
      <Snackbar
        open={isNoticeOpen}
        message={notice}
        autoHideDuration={NOTICE_MS}
        onClose={(_event, reason) => {
          if (reason === 'timeout') setIsNoticeOpen(false);
        }}
        anchorOrigin={{ vertical: 'top', horizontal: 'center' }}
        sx={{ mt: 7 }}
      />
      <Snackbar
        open={summonedBy !== null}
        message={summonedBy === null ? '' : `${summonedBy.name} brought everyone here`}
        autoHideDuration={NOTICE_MS}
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
