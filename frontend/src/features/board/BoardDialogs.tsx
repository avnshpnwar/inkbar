import type { BoardManager } from '@/core/boardManager';
import type { LiveBoard } from '@/core/sync/liveBoard';
import { useObservable } from '@/ui/useObservable';
import { CopyBoardDialog } from './CopyBoardDialog';
import { DeleteBoardDialog } from './DeleteBoardDialog';
import { RenameBoardDialog } from './RenameBoardDialog';
import { SnapshotsDialog } from './SnapshotsDialog';

export type BoardDialog = 'rename' | 'copy' | 'snapshots' | 'delete';

interface BoardDialogsProps {
  openDialog: BoardDialog | null;
  liveBoard: LiveBoard;
  boardManager: BoardManager;
  onOpenBoard: (boardId: string) => void;
  onNotice: (text: string) => void;
  onClose: () => void;
}

// The dialogs that belong to the items of BoardMenu.
export function BoardDialogs(props: BoardDialogsProps) {
  const { openDialog, liveBoard, boardManager, onOpenBoard, onNotice, onClose } = props;
  const { board } = useObservable(liveBoard);
  const { otherCount } = useObservable(liveBoard.people);

  switch (openDialog) {
    case 'rename':
      return (
        <RenameBoardDialog
          currentName={board.name}
          rename={(name) => boardManager.rename(board.id, name)}
          onRenamed={() => {
            onClose();
            onNotice('Board renamed');
          }}
          onClose={onClose}
        />
      );
    case 'copy':
      return (
        <CopyBoardDialog
          liveBoard={liveBoard}
          copyBoard={(name, isSearchable) => boardManager.copy(board.id, name, isSearchable)}
          onClose={onClose}
        />
      );
    case 'snapshots':
      return (
        <SnapshotsDialog
          loadSnapshots={() => boardManager.getSnapshots(board.id)}
          restore={(snapshotId) => boardManager.restoreSnapshot(board.id, snapshotId)}
          onRestored={(newBoardId) => {
            onClose();
            onOpenBoard(newBoardId);
          }}
          onClose={onClose}
        />
      );
    case 'delete':
      return (
        <DeleteBoardDialog
          boardName={board.name}
          otherCount={otherCount}
          deleteBoard={() => boardManager.delete(board.id)}
          onDeleted={() => liveBoard.boardDeleted()}
          onClose={onClose}
        />
      );
    default:
      return null;
  }
}
