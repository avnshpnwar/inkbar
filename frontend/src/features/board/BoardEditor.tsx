import { Excalidraw, Footer } from '@excalidraw/excalidraw';
import '@excalidraw/excalidraw/index.css';
import type { AppState, ExcalidrawImperativeAPI } from '@excalidraw/excalidraw/types';
import { useColorScheme } from '@mui/material/styles';
import { type ReactNode, useRef, useState } from 'react';
import type { SceneElements } from '@/core/board';
import type { SceneEditor } from '@/core/ports';
import { BoardMenu } from './BoardMenu';
import { ExcalidrawEditor } from './excalidrawEditor';
import { restoreShapes } from './excalidrawShapes';
import { HelpWithoutLinks } from './HelpWithoutLinks';

// until images are uploaded (milestone F4), they would be missing for others and after
// a reload
const uiOptions = { tools: { image: false } };

interface BoardEditorProps {
  elements: SceneElements;
  onHome: () => void;
  // the editor shows the elements and can be changed from now on
  onReady: (editor: SceneEditor) => void;
  onChange: () => void;
  // next to the help button
  footer: ReactNode;
}

export function BoardEditor(props: BoardEditorProps) {
  const { elements, onHome, onReady, onChange, footer } = props;
  const { colorScheme } = useColorScheme();
  const [isHelpOpen, setIsHelpOpen] = useState(false);
  const api = useRef<ExcalidrawImperativeAPI | null>(null);
  const isReady = useRef(false);
  const [initialData] = useState(() => ({
    elements: restoreShapes(elements),
    scrollToContent: true,
  }));

  // Excalidraw calls this for the first time when the drawing is loaded
  const handleChange = (_elements: unknown, appState: AppState) => {
    setIsHelpOpen(appState.openDialog?.name === 'help');

    if (!isReady.current && api.current !== null) {
      isReady.current = true;
      onReady(new ExcalidrawEditor(api.current, elements));
    }

    onChange();
  };

  return (
    <>
      <HelpWithoutLinks isHelpOpen={isHelpOpen} />
      <Excalidraw
        initialData={initialData}
        theme={colorScheme ?? 'light'}
        autoFocus
        handleKeyboardGlobally
        aiEnabled={false}
        UIOptions={uiOptions}
        // web pages inside a board need other servers, which nginx.conf blocks
        validateEmbeddable={false}
        // by default "Browse libraries" sends excalidraw.com the link to this board
        libraryReturnUrl={window.location.origin}
        excalidrawAPI={(newApi) => {
          api.current = newApi;
        }}
        onChange={handleChange}
      >
        <BoardMenu onHome={onHome} />
        <Footer>
          <div style={{ marginInlineStart: 'auto' }}>{footer}</div>
        </Footer>
      </Excalidraw>
    </>
  );
}
