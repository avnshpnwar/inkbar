import { useEffect, useState } from 'react';
import { type Board, getBoardPath, getCopyName, MAX_BOARD_NAME_LENGTH } from '@/core/board';
import type { LiveBoard } from '@/core/sync/liveBoard';
import { NewBoardDialog } from '@/ui/NewBoardDialog';
import { ShareLinkDialog } from '@/ui/ShareLinkDialog';
import { useObservable } from '@/ui/useObservable';

interface CopyBoardDialogProps {
  liveBoard: LiveBoard;
  copyBoard: (name: string, isSearchable: boolean) => Promise<Board>;
  onClose: () => void;
}

// Asks for a name and then shows the link of the copy, which looks the same as this
// board.
export function CopyBoardDialog({ liveBoard, copyBoard, onClose }: CopyBoardDialogProps) {
  const { board, saveStatus, hasUnsavedWork } = useObservable(liveBoard);
  const [copy, setCopy] = useState<Board>();

  // the server makes the copy, so it must have everything
  useEffect(() => {
    liveBoard.saveNow();
  }, [liveBoard]);

  const getWaitingText = () => {
    if (saveStatus === 'offline')
      return "You're offline. You can copy the board when you reconnect.";

    return hasUnsavedWork ? 'Your latest changes are being saved first.' : undefined;
  };

  if (copy !== undefined) {
    return (
      <ShareLinkDialog
        title={`"${copy.name}" is ready`}
        path={getBoardPath(copy.id)}
        onClose={onClose}
      />
    );
  }

  return (
    <NewBoardDialog
      title="Copy board"
      text="The copy is a new board with its own link and this drawing. People on this board are not told about it."
      initialName={getCopyName(board.name)}
      isHiddenAtFirst={!board.isSearchable}
      maxNameLength={MAX_BOARD_NAME_LENGTH}
      submitLabel="Copy board"
      waitingText={getWaitingText()}
      onSubmit={async (name, isSearchable) => setCopy(await copyBoard(name, isSearchable))}
      onClose={onClose}
    />
  );
}
