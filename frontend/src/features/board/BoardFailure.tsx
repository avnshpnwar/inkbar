import type { BoardError } from '@/core/boardError';
import { MessagePage } from '@/ui/MessagePage';

interface BoardFailureProps {
  error: BoardError;
}

export function BoardFailure({ error }: BoardFailureProps) {
  if (error.reason === 'notFound') {
    return (
      <MessagePage
        title="Board not found"
        text="Please check the link, or ask the person who sent it to you."
        action="home"
      />
    );
  }

  if (error.reason === 'deleted') {
    return <MessagePage title="This board was deleted" text={error.message} action="home" />;
  }

  return (
    <MessagePage
      title={error.reason === 'full' ? 'This board is full' : 'The board could not be opened'}
      text={error.message}
      action="reload"
    />
  );
}
