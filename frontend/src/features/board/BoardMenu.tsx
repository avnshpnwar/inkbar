import { MainMenu } from '@excalidraw/excalidraw';
import { Copy, Eye, EyeOff, History, House, Pencil, Trash2 } from 'lucide-react';

interface BoardMenuProps {
  isSearchable: boolean;
  onHome: () => void;
  onRename: () => void;
  onToggleSearch: () => void;
  onCopy: () => void;
  onSnapshots: () => void;
  onDelete: () => void;
}

// Excalidraw's default menu without its links to GitHub, X and Discord.
export function BoardMenu(props: BoardMenuProps) {
  const { isSearchable, onHome, onRename, onToggleSearch, onCopy, onSnapshots, onDelete } = props;

  return (
    <MainMenu>
      <MainMenu.Item icon={<House />} onSelect={onHome}>
        Home
      </MainMenu.Item>
      <MainMenu.Separator />
      <MainMenu.Item icon={<Pencil />} onSelect={onRename}>
        Rename board
      </MainMenu.Item>
      <MainMenu.Item icon={isSearchable ? <EyeOff /> : <Eye />} onSelect={onToggleSearch}>
        {isSearchable ? 'Hide from search' : 'Show in search'}
      </MainMenu.Item>
      <MainMenu.Item icon={<Copy />} onSelect={onCopy}>
        Copy board
      </MainMenu.Item>
      <MainMenu.Item icon={<History />} onSelect={onSnapshots}>
        Snapshots
      </MainMenu.Item>
      <MainMenu.Item icon={<Trash2 />} onSelect={onDelete}>
        Delete board
      </MainMenu.Item>
      <MainMenu.Separator />
      <MainMenu.DefaultItems.LoadScene />
      <MainMenu.DefaultItems.SaveToActiveFile />
      <MainMenu.DefaultItems.Export />
      <MainMenu.DefaultItems.SaveAsImage />
      <MainMenu.DefaultItems.SearchMenu />
      <MainMenu.DefaultItems.Help />
      <MainMenu.DefaultItems.ClearCanvas />
      <MainMenu.Separator />
      <MainMenu.DefaultItems.ChangeCanvasBackground />
    </MainMenu>
  );
}
