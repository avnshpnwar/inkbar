import { Excalidraw } from '@excalidraw/excalidraw';
import '@excalidraw/excalidraw/index.css';
import Box from '@mui/material/Box';
import { useColorScheme } from '@mui/material/styles';
import { useState } from 'react';
import { BoardMenu } from './BoardMenu';
import { HelpWithoutLinks } from './HelpWithoutLinks';

export function BoardPage() {
  const { colorScheme } = useColorScheme();
  const [isHelpOpen, setIsHelpOpen] = useState(false);

  return (
    <Box component="main" sx={{ height: '100dvh' }}>
      <title>Whiteboard</title>
      <HelpWithoutLinks isHelpOpen={isHelpOpen} />
      <Excalidraw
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
        <BoardMenu />
      </Excalidraw>
    </Box>
  );
}
