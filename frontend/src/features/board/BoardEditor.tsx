import { Excalidraw, Region } from '@excalidraw/excalidraw';
import '@excalidraw/excalidraw/index.css';
import type { AppState, ExcalidrawImperativeAPI, UserToFollow } from '@excalidraw/excalidraw/types';
import { useColorScheme } from '@mui/material/styles';
import { type ReactNode, useEffect, useRef, useState } from 'react';
import type { SceneElements } from '@/core/board';
import type { Pointer } from '@/core/people';
import type { BoardScreen } from '@/core/ports';
import { ExcalidrawEditor } from './excalidrawEditor';
import { ExcalidrawFiles } from './excalidrawFiles';
import { restoreShapes } from './excalidrawShapes';
import { ExcalidrawView } from './excalidrawView';
import { HelpWithoutLinks } from './HelpWithoutLinks';

// opening a file goes through useFileOpening
const uiOptions = { canvasActions: { loadScene: false } };

export interface EditorScreen extends BoardScreen {
  editor: ExcalidrawEditor;
}

interface BoardEditorProps {
  elements: SceneElements;
  // shows the drawing, but cannot be used
  isLocked: boolean;
  // can be moved and zoomed, but not changed
  isViewOnly: boolean;
  // the editor shows the elements and can be changed from now on
  onReady: (screen: EditorScreen) => void;
  onChange: () => void;
  onPointerChange: (pointer: Pointer) => void;
  // null when the person stopped following
  onFollow: (userId: string | null) => void;
  menu: ReactNode;
  // next to the help button, from left to right; not shown on phones
  footer: readonly ReactNode[];
  // next to the people on the board
  topRight: ReactNode;
}

export function BoardEditor(props: BoardEditorProps) {
  const { elements, isLocked, isViewOnly, onReady, onChange, onPointerChange, onFollow } = props;
  const { menu, footer, topRight } = props;
  const { colorScheme } = useColorScheme();
  const [isHelpOpen, setIsHelpOpen] = useState(false);
  // Excalidraw only asks to follow or stop; what it shows comes from here
  const [userToFollow, setUserToFollow] = useState<UserToFollow | null>(null);
  const api = useRef<ExcalidrawImperativeAPI | null>(null);
  const view = useRef<ExcalidrawView | null>(null);
  const [initialData] = useState(() => ({
    elements: restoreShapes(elements),
    scrollToContent: true,
  }));

  // null to stop following
  const follow = (user: UserToFollow | null) => {
    setUserToFollow(user);
    onFollow(user?.socketId ?? null);
  };

  // Excalidraw calls this for the first time when the drawing is loaded
  const handleChange = (_elements: unknown, appState: AppState) => {
    setIsHelpOpen(appState.openDialog?.name === 'help');

    if (view.current === null && api.current !== null) {
      view.current = new ExcalidrawView(api.current, () => follow(null));
      // a click on someone, or moving my own view while I follow
      api.current.onUserFollow(({ userToFollow, action }) =>
        follow(action === 'FOLLOW' ? userToFollow : null),
      );
      onReady({
        editor: new ExcalidrawEditor(api.current, elements),
        files: new ExcalidrawFiles(api.current),
        view: view.current,
      });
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
        {...((isLocked || isViewOnly) && { viewModeEnabled: true })}
        handleKeyboardGlobally={!isLocked}
        // shows the laser pointer in the toolbar
        isCollaborating
        aiEnabled={false}
        UIOptions={uiOptions}
        // web pages inside a board need other servers, which nginx.conf blocks
        validateEmbeddable={false}
        // by default "Browse libraries" sends excalidraw.com the link to this board
        libraryReturnUrl={window.location.origin}
        userToFollow={userToFollow}
        onExcalidrawAPI={(newApi) => {
          api.current = newApi;
        }}
        onChange={handleChange}
        onPointerUpdate={({ pointer, button }) =>
          onPointerChange({ ...pointer, isPressed: button === 'down' })
        }
        renderTopRightUI={() => <>{topRight}</>}
      >
        {menu}
        {/* one item each, so Excalidraw spaces them like its help button (order 100) */}
        <Region area="bottom-right">
          {footer.map((item, index) => (
            <Region.Item key={index} order={index}>
              {item}
            </Region.Item>
          ))}
        </Region>
      </Excalidraw>
    </>
  );
}
