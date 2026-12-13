import { LiveBoard } from '@/core/sync/liveBoard';
import { UserName } from '@/core/userName';
import { type FakeClock, settle } from './fakeClock';
import { FakeEditor } from './fakeEditor';
import { FakeFiles } from './fakeFiles';
import type { FakeServer } from './fakeServer';
import { FakeStore } from './fakeStore';
import { FakeView } from './fakeView';

export interface OpenedBoard {
  board: LiveBoard;
  editor: FakeEditor;
  files: FakeFiles;
  view: FakeView;
}

// Opens the server's board the way the board page does, for one person.
export async function openBoard(
  server: FakeServer,
  clock: FakeClock,
  name = 'Ann',
): Promise<OpenedBoard> {
  const userName = new UserName(new FakeStore());
  const scene = await server.getScene();
  const editor = new FakeEditor(scene.elements);
  const files = new FakeFiles(editor);
  const view = new FakeView();

  userName.change(name);

  const board = new LiveBoard(server.board.id, scene, {
    boardApi: server,
    boardConnector: server,
    userName,
    clock,
  });

  editor.onChange = () => board.editorChanged();
  board.start({ editor, files, view });
  await settle();

  return { board, editor, files, view };
}
