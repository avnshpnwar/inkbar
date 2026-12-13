import ButtonBase, { type ButtonBaseProps } from '@mui/material/ButtonBase';
import Tooltip from '@mui/material/Tooltip';

interface CornerButtonProps extends ButtonBaseProps {
  tooltip: string;
}

// Has the size and the background of Excalidraw's help button, which is next to it.
export function CornerButton({ tooltip, sx, ...buttonProps }: CornerButtonProps) {
  return (
    <Tooltip title={tooltip} placement="top">
      <ButtonBase
        {...buttonProps}
        sx={[
          {
            width: 'var(--lg-button-size)',
            height: 'var(--lg-button-size)',
            borderRadius: 'var(--border-radius-lg)',
            bgcolor: 'var(--color-surface-low)',
            boxShadow: '0 0 0 1px var(--color-surface-lowest)',
            color: 'text.secondary',
            transition: 'color 200ms',
            '&.Mui-focusVisible': { outline: '2px solid', outlineColor: 'primary.main' },
            '& svg': { width: 'var(--lg-icon-size)', height: 'var(--lg-icon-size)' },
          },
          ...(Array.isArray(sx) ? sx : [sx]),
        ]}
      />
    </Tooltip>
  );
}
