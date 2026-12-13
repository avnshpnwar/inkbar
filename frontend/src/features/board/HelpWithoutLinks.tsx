import GlobalStyles from '@mui/material/GlobalStyles';
import { useEffect } from 'react';

interface HelpWithoutLinksProps {
  isHelpOpen: boolean;
}

// Hides the links to other sites in Excalidraw's Help window, which has no setting
// for them. The window is drawn outside the board's element, so the style is global.
export function HelpWithoutLinks({ isHelpOpen }: HelpWithoutLinksProps) {
  useEffect(() => {
    if (!isHelpOpen) return;

    // Excalidraw focuses the first link. With it hidden nothing has the focus, and
    // Esc would not close the window.
    const frame = requestAnimationFrame(() => {
      document
        .querySelector('.HelpDialog__header')
        ?.closest<HTMLElement>('.Modal__content')
        ?.focus();
    });

    return () => cancelAnimationFrame(frame);
  }, [isHelpOpen]);

  return <GlobalStyles styles={{ 'body .excalidraw .HelpDialog__header': { display: 'none' } }} />;
}
