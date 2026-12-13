import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Snackbar from '@mui/material/Snackbar';
import { useEffect, useState } from 'react';
import { type Board, type BoardScene, shortenBoardName } from '@/core/board';
import { toBoardError } from '@/core/boardError';
import type { BoardManager } from '@/core/boardManager';
import { LiveBoard, type LiveBoardServices } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';
import { type BoardDialog, BoardDialogs } from './BoardDialogs';
import { BoardEditor, type EditorScreen } from './BoardEditor';
import { BoardFailure } from './BoardFailure';
import { BoardMenu } from './BoardMenu';
import { FollowerCount } from './FollowerCount';
import { focusEditor } from './focusEditor';
import { isPhone } from './isPhone';
import { LeaveGuard } from './LeaveGuard';
import { OpenFileDialog } from './OpenFileDialog';
import { PresentationBar } from './PresentationBar';
import { PresentButton } from './PresentButton';
import { SaveButton } from './SaveButton';
import { useFileOpening } from './useFileOpening';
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
  const [screen, setScreen] = useState<EditorScreen | null>(null);
  const { board, error, saveStatus, hasRefusedChanges, imageError } = useObservable(liveBoard);
  const { presenter, summonedBy, otherCount } = useObservable(people);
  const [dialog, setDialog] = useState<BoardDialog | null>(null);
  const [notice, setNotice] = useState('');
  const [isViewOnly] = useState(isPhone);
  const [isPhoneNoteOpen, setIsPhoneNoteOpen] = useState(isViewOnly);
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

  const fileOpening = useFileOpening(screen?.editor ?? null, !isLocked && !isViewOnly, () =>
    showNotice('There is no drawing in this file.'),
  );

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
      <Box inert={isLocked} onDropCapture={fileOpening.handleDrop} sx={{ flex: 1, minHeight: 0 }}>
        <BoardEditor
          elements={scene.elements}
          isLocked={isLocked}
          isViewOnly={isViewOnly}
          onReady={setScreen}
          onChange={() => liveBoard.editorChanged()}
          onPointerChange={(pointer) => people.pointerChanged(pointer)}
          onFollow={(userId) => people.follow(userId)}
          menu={
            <BoardMenu
              isSearchable={board.isSearchable}
              canEdit={!isViewOnly}
              onHome={onHome}
              onRename={() => setDialog('rename')}
              onToggleSearch={toggleSearch}
              onCopy={() => setDialog('copy')}
              onSnapshots={() => setDialog('snapshots')}
              onDelete={() => setDialog('delete')}
              onOpenFile={fileOpening.openFile}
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
      <BoardDialogs
        openDialog={dialog}
        liveBoard={liveBoard}
        boardManager={boardManager}
        onOpenBoard={onOpenBoard}
        onNotice={showNotice}
        onClose={closeDialog}
      />
      {fileOpening.drawing !== null && (
        <OpenFileDialog
          drawing={fileOpening.drawing}
          otherCount={otherCount}
          onReplace={fileOpening.replaceWith}
          onClose={fileOpening.cancel}
        />
      )}
      <Snackbar open={isPhoneNoteOpen} anchorOrigin={{ vertical: 'top', horizontal: 'center' }}>
        <Alert severity="info" onClose={() => setIsPhoneNoteOpen(false)}>
          On a phone you can only look at the board. Use a tablet or a computer to draw.
        </Alert>
      </Snackbar>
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
