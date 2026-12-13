export type BoardErrorReason =
  | 'invalid'
  | 'notFound'
  | 'deleted'
  | 'tooLarge'
  | 'unsupportedType'
  | 'full'
  | 'busy'
  | 'unreachable'
  | 'unknown';

const messages: Record<BoardErrorReason, string> = {
  invalid: 'The server did not accept this. Please check what you entered.',
  notFound: 'This board does not exist.',
  deleted: 'Someone deleted this board, and its link no longer works.',
  tooLarge: 'It is too large, or this board has no room for more images.',
  unsupportedType: 'Please use a PNG, JPEG, GIF, WebP or SVG image.',
  full: 'This board has reached its limit of people. Please try again when someone has left.',
  busy: 'The server is busy. Please try again in a moment.',
  unreachable: 'The server cannot be reached. Please check your connection and try again.',
  unknown: 'Something went wrong. Please try again.',
};

export class BoardError extends Error {
  readonly reason: BoardErrorReason;

  constructor(reason: BoardErrorReason) {
    super(messages[reason]);
    this.reason = reason;
  }
}

export function toBoardError(error: unknown): BoardError {
  return error instanceof BoardError ? error : new BoardError('unknown');
}
