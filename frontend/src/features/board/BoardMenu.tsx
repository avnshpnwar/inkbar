import { MainMenu } from '@excalidraw/excalidraw';
import { House } from 'lucide-react';

interface BoardMenuProps {
  onHome: () => void;
}

// Excalidraw's default menu without its links to GitHub, X and Discord.
export function BoardMenu({ onHome }: BoardMenuProps) {
  return (
    <MainMenu>
      <MainMenu.Item icon={<House />} onSelect={onHome}>
        Home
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
