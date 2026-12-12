import Box from '@mui/material/Box';
import type { ReactNode } from 'react';

interface SlidingViewsProps {
  first: ReactNode;
  second: ReactNode;
  isSecondShown: boolean;
}

// Two views in the same place. The other one slides in from the side.
export function SlidingViews({ first, second, isSecondShown }: SlidingViewsProps) {
  const views = [
    { key: 'first', content: first, isShown: !isSecondShown },
    { key: 'second', content: second, isShown: isSecondShown },
  ];

  return (
    <Box sx={{ display: 'flex', flexGrow: 1, overflowX: 'clip' }}>
      {views.map(({ key, content, isShown }) => (
        <Box
          key={key}
          inert={!isShown}
          sx={{
            display: 'flex',
            flexDirection: 'column',
            flex: '0 0 100%',
            minWidth: 0,
            // a long hidden view must not make the page longer
            ...(!isShown && { maxHeight: 'calc(100dvh - 80px)', overflow: 'clip' }),
            visibility: isShown ? 'visible' : 'hidden',
            opacity: isShown ? 1 : 0,
            transform: isSecondShown ? 'translateX(-100%)' : 'none',
            // hidden only after it has moved away
            transition: `transform 600ms cubic-bezier(0.22, 1, 0.36, 1), opacity 450ms, visibility 0s ${isShown ? '0s' : '600ms'}`,
            '@media (prefers-reduced-motion: reduce)': { transition: 'none' },
          }}
        >
          {content}
        </Box>
      ))}
    </Box>
  );
}
