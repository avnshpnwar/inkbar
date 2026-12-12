import type { RouteObject } from 'react-router';
import { loadBoardPage } from '@/features/board/loadBoardPage';
import { HomePage } from '@/features/home/HomePage';
import { LoadingPage } from '@/ui/LoadingPage';
import { MessagePage } from '@/ui/MessagePage';

export const routes: RouteObject[] = [
  {
    errorElement: (
      <MessagePage
        title="Something went wrong"
        text="The page could not be loaded. Please try again."
        actionLabel="Reload"
        actionHref=""
      />
    ),
    hydrateFallbackElement: <LoadingPage />,
    children: [
      { path: '/', element: <HomePage /> },
      {
        path: '/board/:boardId',
        // the editor is large, so the home page does not load it
        lazy: async () => ({ Component: await loadBoardPage() }),
      },
      {
        path: '*',
        element: (
          <MessagePage
            title="Page not found"
            text="Please check the link and try again."
            actionLabel="Go to the home page"
            actionHref="/"
          />
        ),
      },
    ],
  },
];
