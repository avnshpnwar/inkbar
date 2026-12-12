import { Excalidraw } from '@excalidraw/excalidraw';
import '@excalidraw/excalidraw/index.css';
import type { ExcalidrawInitialDataState } from '@excalidraw/excalidraw/types';
import { useColorScheme } from '@mui/material/styles';
import { useState } from 'react';
import type { SceneElements } from '@/core/board';
import { BoardMenu } from './BoardMenu';
import { HelpWithoutLinks } from './HelpWithoutLinks';

interface BoardEditorProps {
  elements: SceneElements;
  onHome: () => void;
}

export function BoardEditor({ elements, onHome }: BoardEditorProps) {
  const { colorScheme } = useColorScheme();
  const [isHelpOpen, setIsHelpOpen] = useState(false);
  const [initialData] = useState(() => ({
    // the server returns what Excalidraw once produced; Excalidraw repairs the rest
    elements: elements as NonNullable<ExcalidrawInitialDataState['elements']>,
    scrollToContent: true,
  }));

  return (
    <>
      <HelpWithoutLinks isHelpOpen={isHelpOpen} />
      <Excalidraw
        initialData={initialData}
        theme={colorScheme ?? 'light'}
        autoFocus
        handleKeyboardGlobally
        aiEnabled={false}
        // web pages inside a board need other servers, which nginx.conf blocks
        validateEmbeddable={false}
        // by default "Browse libraries" sends excalidraw.com the link to this board
        libraryReturnUrl={window.location.origin}
        onChange={(_elements, appState) => setIsHelpOpen(appState.openDialog?.name === 'help')}
      >
        <BoardMenu onHome={onHome} />
      </Excalidraw>
    </>
  );
}
