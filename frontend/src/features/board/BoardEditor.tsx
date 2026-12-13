import { Excalidraw, Footer } from '@excalidraw/excalidraw';
import '@excalidraw/excalidraw/index.css';
import type { AppState, ExcalidrawImperativeAPI } from '@excalidraw/excalidraw/types';
import { useColorScheme } from '@mui/material/styles';
import { type ReactNode, useEffect, useRef, useState } from 'react';
import type { SceneElements } from '@/core/board';
import type { Pointer } from '@/core/people';
import type { BoardView, SceneEditor } from '@/core/ports';
import { BoardMenu } from './BoardMenu';
import { ExcalidrawEditor } from './excalidrawEditor';
import { restoreShapes } from './excalidrawShapes';
import { ExcalidrawView } from './excalidrawView';
import { HelpWithoutLinks } from './HelpWithoutLinks';

// until images are uploaded (milestone F4), they would be missing for others and after
// a reload
const uiOptions = { tools: { image: false } };

interface BoardEditorProps {
  elements: SceneElements;
  // shows the drawing, but cannot be used
  isLocked: boolean;
  onHome: () => void;
  // the editor shows the elements and can be changed from now on
  onReady: (editor: SceneEditor, view: BoardView) => void;
  onChange: () => void;
  onPointerChange: (pointer: Pointer) => void;
  // null when the person stopped following
  onFollow: (userId: string | null) => void;
  // next to the help button
  footer: ReactNode;
  // next to the people on the board
  topRight: ReactNode;
}

export function BoardEditor(props: BoardEditorProps) {
  const { elements, isLocked, onHome, onReady, onChange, onPointerChange, onFollow } = props;
  const { footer, topRight } = props;
  const { colorScheme } = useColorScheme();
  const [isHelpOpen, setIsHelpOpen] = useState(false);
  const api = useRef<ExcalidrawImperativeAPI | null>(null);
  const view = useRef<ExcalidrawView | null>(null);
  const [initialData] = useState(() => ({
    elements: restoreShapes(elements),
    scrollToContent: true,
  }));

  // Excalidraw calls this for the first time when the drawing is loaded
  const handleChange = (_elements: unknown, appState: AppState) => {
    setIsHelpOpen(appState.openDialog?.name === 'help');

    if (view.current === null && api.current !== null) {
      view.current = new ExcalidrawView(api.current);
      api.current.onUserFollow(({ userToFollow, action }) =>
        onFollow(action === 'FOLLOW' ? userToFollow.socketId : null),
      );
      onReady(new ExcalidrawEditor(api.current, elements), view.current);
    }

    onChange();
  };

  useEffect(() => {
    if (isLocked) view.current?.closeWindows();
  }, [isLocked]);

  return (
    <>
      <HelpWithoutLinks isHelpOpen={isHelpOpen} />
      <Excalidraw
        initialData={initialData}
        theme={colorScheme ?? 'light'}
        autoFocus
        // Excalidraw's view mode still lets people move around, so LiveEditor also
        // keeps the pointer and the focus out
        {...(isLocked && { viewModeEnabled: true })}
        handleKeyboardGlobally={!isLocked}
        // shows the laser pointer in the toolbar
        isCollaborating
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
        onPointerUpdate={({ pointer, button }) =>
          onPointerChange({ ...pointer, isPressed: button === 'down' })
        }
        renderTopRightUI={() => <>{topRight}</>}
      >
        <BoardMenu onHome={onHome} />
        <Footer>
          <div style={{ marginInlineStart: 'auto', display: 'flex', gap: 8 }}>{footer}</div>
        </Footer>
      </Excalidraw>
    </>
  );
}
