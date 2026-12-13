import Autocomplete from '@mui/material/Autocomplete';
import Box from '@mui/material/Box';
import CircularProgress from '@mui/material/CircularProgress';
import IconButton from '@mui/material/IconButton';
import InputBase from '@mui/material/InputBase';
import Tooltip from '@mui/material/Tooltip';
import { Search } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { type BoardSearchItem, MAX_BOARD_NAME_LENGTH } from '@/core/board';
import type { BoardSearch } from '@/core/boardSearch';
import { useObservable } from '@/ui/useObservable';

interface SearchBoxProps {
  boardSearch: BoardSearch;
  onSelect: (board: BoardSearchItem) => void;
}

// A round icon that opens into a field, also with the "/" key.
export function SearchBox({ boardSearch, onSelect }: SearchBoxProps) {
  const { status, items, error } = useObservable(boardSearch);
  const [isOpen, setIsOpen] = useState(false);
  const [isListOpen, setIsListOpen] = useState(false);
  const [text, setText] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  const open = () => {
    setIsOpen(true);
    inputRef.current?.focus();
  };

  const changeText = (newText: string) => {
    setText(newText);
    boardSearch.search(newText);
  };

  const close = () => {
    setIsOpen(false);
    changeText('');
    inputRef.current?.blur();
  };

  useEffect(() => {
    const openWithKey = (event: KeyboardEvent) => {
      if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey) return;

      // someone is typing, or a dialog is open
      if (event.target !== document.body && !(event.target instanceof HTMLButtonElement)) return;

      if (document.querySelector('[role="dialog"], [role="menu"]') !== null) return;

      event.preventDefault();
      setIsOpen(true);
      inputRef.current?.focus();
    };

    window.addEventListener('keydown', openWithKey);

    return () => window.removeEventListener('keydown', openWithKey);
  }, []);

  return (
    <Autocomplete
      autoHighlight
      // on a phone the open field covers the header
      sx={
        isOpen ? { position: { xs: 'absolute', sm: 'static' }, left: 16, right: 16, zIndex: 1 } : {}
      }
      forcePopupIcon={false}
      clearOnBlur={false}
      value={null}
      open={isListOpen && status !== 'idle'}
      onOpen={() => setIsListOpen(true)}
      onClose={() => setIsListOpen(false)}
      options={items}
      loading={status === 'searching'}
      loadingText="Searching..."
      noOptionsText={error?.message ?? 'No boards found. Hidden boards are not shown here.'}
      // the server has already filtered them
      filterOptions={(options) => options}
      getOptionLabel={(board) => board.name}
      getOptionKey={(board) => board.id}
      inputValue={text}
      onInputChange={(_event, newText, reason) => {
        if (reason === 'input') changeText(newText);
      }}
      onChange={(_event, board) => {
        if (board !== null) onSelect(board);
      }}
      onBlur={() => {
        if (text === '') setIsOpen(false);
      }}
      renderInput={(params) => (
        <Box
          ref={params.slotProps.input.ref}
          sx={{
            display: 'flex',
            alignItems: 'center',
            width: isOpen ? { xs: '100%', sm: 360 } : 40,
            height: 40,
            borderRadius: 20,
            overflow: 'hidden',
            border: 1,
            borderColor: isOpen ? 'primary.main' : 'transparent',
            backgroundColor: isOpen ? 'background.paper' : 'transparent',
            transition: 'width 220ms ease, border-color 220ms, background-color 220ms',
            '@media (prefers-reduced-motion: reduce)': { transition: 'none' },
          }}
        >
          <Tooltip title={isOpen ? '' : 'Search boards ( / )'}>
            <IconButton
              aria-label="Search boards"
              aria-expanded={isOpen}
              onMouseDown={(event) => event.preventDefault()}
              onClick={open}
              sx={{ width: 38, height: 38 }}
            >
              <Search size={20} />
            </IconButton>
          </Tooltip>
          <InputBase
            fullWidth
            placeholder="Search boards"
            inputRef={inputRef}
            onKeyDown={(event) => {
              if (event.key === 'Escape') close();
            }}
            slotProps={{
              input: {
                ...params.slotProps.htmlInput,
                'aria-label': 'Search boards',
                maxLength: MAX_BOARD_NAME_LENGTH,
                tabIndex: isOpen ? 0 : -1,
              },
            }}
          />
          {status === 'searching' && (
            <CircularProgress size={16} aria-label="Searching" sx={{ mx: 1.5, flexShrink: 0 }} />
          )}
        </Box>
      )}
    />
  );
}
