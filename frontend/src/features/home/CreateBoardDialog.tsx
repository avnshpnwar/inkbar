import { type Board, MAX_BOARD_NAME_LENGTH } from '@/core/board';
import { NewBoardDialog } from '@/ui/NewBoardDialog';

interface CreateBoardDialogProps {
  createBoard: (name: string, isSearchable: boolean) => Promise<Board>;
  onCreated: (board: Board) => void;
  onClose: () => void;
}

export function CreateBoardDialog({ createBoard, onCreated, onClose }: CreateBoardDialogProps) {
  return (
    <NewBoardDialog
      title="Create a board"
      initialName=""
      isHiddenAtFirst={false}
      maxNameLength={MAX_BOARD_NAME_LENGTH}
      submitLabel="Create board"
      onSubmit={async (name, isSearchable) => onCreated(await createBoard(name, isSearchable))}
      onClose={onClose}
    />
  );
}
