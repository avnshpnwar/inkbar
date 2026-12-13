import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Container from '@mui/material/Container';
import Snackbar from '@mui/material/Snackbar';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import { UserRound } from 'lucide-react';
import { useState } from 'react';
import { useLocation, useNavigate } from 'react-router';
import { type Board, getBoardPath } from '@/core/board';
import type { BoardSearch } from '@/core/boardSearch';
import type { BoardApi } from '@/core/ports';
import type { RecentBoards } from '@/core/recentBoards';
import { MAX_USER_NAME_LENGTH, type UserName } from '@/core/userName';
import { APP_NAME } from '@/ui/appName';
import { copyText } from '@/ui/copyText';
import { NameDialog } from '@/ui/NameDialog';
import { ShareLinkDialog } from '@/ui/ShareLinkDialog';
import { SlidingViews } from '@/ui/SlidingViews';
import { ThemeToggle } from '@/ui/ThemeToggle';
import { useObservable } from '@/ui/useObservable';
import { getBoardLink } from './boardLink';
import { CreateBoardDialog } from './CreateBoardDialog';
import { RecentView } from './RecentView';
import { SearchBox } from './SearchBox';
import { StartView } from './StartView';

interface HomePageProps {
  boardApi: BoardApi;
  boardSearch: BoardSearch;
  recentBoards: RecentBoards;
  userName: UserName;
}

// part of the address, so the browser's back button slides back
const RECENT_HASH = '#recent';

type OpenDialog =
  | { kind: 'create' }
  | { kind: 'name' }
  | { kind: 'share'; board: Board; title: string };

export function HomePage({ boardApi, boardSearch, recentBoards, userName }: HomePageProps) {
  const navigate = useNavigate();
  const isRecentShown = useLocation().hash === RECENT_HASH;
  const boards = useObservable(recentBoards);
  const name = useObservable(userName);
  const [dialog, setDialog] = useState<OpenDialog>();
  const [message, setMessage] = useState('');
  const [isMessageOpen, setIsMessageOpen] = useState(false);

  const closeDialog = () => setDialog(undefined);

  const showMessage = (text: string) => {
    setMessage(text);
    setIsMessageOpen(true);
  };

  const handleCreated = (board: Board) => {
    recentBoards.add(board);
    setDialog({ kind: 'share', board, title: `"${board.name}" is ready` });
  };

  const handleCopyLink = async (board: Board) => {
    if (await copyText(getBoardLink(board.id))) showMessage('Link copied');
    else setDialog({ kind: 'share', board, title: `Share "${board.name}"` });
  };

  const handleRemove = (board: Board) => {
    recentBoards.remove(board.id);
    showMessage('Removed from this list. The board itself was not deleted.');
  };

  return (
    <Box
      sx={{
        minHeight: '100dvh',
        // the dots of a drawing grid, fading out below the first screen
        backgroundImage: 'radial-gradient(var(--mui-palette-divider) 1.2px, transparent 1.2px)',
        backgroundSize: '24px 24px',
      }}
    >
      <title>{APP_NAME}</title>
      <Box
        sx={{
          background:
            'linear-gradient(color-mix(in srgb, var(--mui-palette-background-default) 45%, transparent), var(--mui-palette-background-default) 720px)',
          display: 'flex',
          flexDirection: 'column',
          minHeight: '100dvh',
        }}
      >
        <Container
          component="header"
          maxWidth="xl"
          sx={{
            position: 'relative',
            display: 'flex',
            alignItems: 'center',
            gap: 0.5,
            height: 72,
            flexShrink: 0,
          }}
        >
          <Typography variant="h6" component="p" sx={{ flexGrow: 1 }}>
            {APP_NAME}
          </Typography>
          <SearchBox
            boardSearch={boardSearch}
            onSelect={(board) => navigate(getBoardPath(board.id))}
          />
          <Tooltip describeChild title="The name others see">
            <Button
              color="inherit"
              startIcon={<UserRound size={20} />}
              onClick={() => setDialog({ kind: 'name' })}
              sx={{ maxWidth: 180, flexShrink: 0 }}
            >
              <Box component="span" sx={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>
                {name === '' ? 'Set your name' : name}
              </Box>
            </Button>
          </Tooltip>
          <ThemeToggle />
        </Container>

        <Box component="main" sx={{ display: 'flex', flexGrow: 1 }}>
          <SlidingViews
            isSecondShown={isRecentShown}
            first={
              <StartView
                hasRecentBoards={boards.length > 0}
                onCreate={() => setDialog({ kind: 'create' })}
                onShowRecent={() => navigate(RECENT_HASH)}
              />
            }
            second={
              <RecentView
                boards={boards}
                onBack={() => navigate('/')}
                onCopyLink={handleCopyLink}
                onRemove={handleRemove}
              />
            }
          />
        </Box>
      </Box>

      {dialog?.kind === 'create' && (
        <CreateBoardDialog
          createBoard={(boardName, isSearchable) => boardApi.createBoard(boardName, isSearchable)}
          onCreated={handleCreated}
          onClose={closeDialog}
        />
      )}
      {dialog?.kind === 'share' && (
        <ShareLinkDialog
          title={dialog.title}
          path={getBoardPath(dialog.board.id)}
          onClose={closeDialog}
        />
      )}
      {dialog?.kind === 'name' && (
        <NameDialog
          initialName={name}
          maxLength={MAX_USER_NAME_LENGTH}
          submitLabel="Save"
          onSubmit={(newName) => {
            userName.change(newName);
            closeDialog();
          }}
          onCancel={closeDialog}
        />
      )}
      <Snackbar
        open={isMessageOpen}
        autoHideDuration={4000}
        onClose={(_event, reason) => {
          if (reason !== 'clickaway') setIsMessageOpen(false);
        }}
        message={message}
      />
    </Box>
  );
}
