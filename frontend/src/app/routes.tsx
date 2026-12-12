import { type RouteObject, useParams } from 'react-router';
import { loadBoardPage } from '@/features/board/loadBoardPage';
import { HomePage } from '@/features/home/HomePage';
import { LoadingPage } from '@/ui/LoadingPage';
import { MessagePage } from '@/ui/MessagePage';
import type { Services } from './services';

export function createRoutes(services: Services): RouteObject[] {
  return [
    {
      errorElement: (
        <MessagePage
          title="Something went wrong"
          text="The page could not be loaded. Please try again."
          action="reload"
        />
      ),
      hydrateFallbackElement: <LoadingPage />,
      children: [
        { path: '/', element: <HomePage {...services} /> },
        {
          path: '/board/:boardId',
          // the editor is large, so the home page does not load it
          lazy: async () => {
            const BoardPage = await loadBoardPage();

            return {
              Component: () => {
                const { boardId = '' } = useParams();

                // the key starts over when the address changes to another board
                return <BoardPage key={boardId} boardId={boardId} {...services} />;
              },
            };
          },
        },
        {
          path: '*',
          element: (
            <MessagePage
              title="Page not found"
              text="Please check the link and try again."
              action="home"
            />
          ),
        },
      ],
    },
  ];
}
