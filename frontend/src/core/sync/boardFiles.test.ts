import { beforeEach, expect, it } from 'vitest';
import { FakeClock } from '@/testing/fakeClock';
import { FakeServer } from '@/testing/fakeServer';
import { type OpenedBoard, openBoard } from '@/testing/openBoard';
import { createFile, createShape } from '@/testing/shapes';
import { BoardError } from '../boardError';

// long enough to upload an image and to send its shape
const MOMENT = 200;
const RETRY = 5_000;

const photo = createFile('photo');
const photoShape = createShape('photo shape', { fileId: photo.id });

let server: FakeServer;
let clock: FakeClock;

beforeEach(() => {
  server = new FakeServer();
  clock = new FakeClock();
});

function addPhoto({ editor, files }: OpenedBoard) {
  files.addFile(photo);
  editor.draw(photoShape);
}

it('shows an added image to the other person', async () => {
  const ann = await openBoard(server, clock, 'Ann');
  const bob = await openBoard(server, clock, 'Bob');

  addPhoto(ann);
  await clock.advance(MOMENT);

  expect(bob.editor.getShape(photoShape.id)).toEqual(photoShape);
  expect(bob.files.getFile(photo.id)).toEqual(photo);
});

it('loads the images that are already on the board', async () => {
  const ann = await openBoard(server, clock, 'Ann');

  addPhoto(ann);
  await clock.advance(MOMENT);

  const bob = await openBoard(server, clock, 'Bob');

  await clock.advance(MOMENT);

  expect(bob.files.getFile(photo.id)).toEqual(photo);
  expect(server.uploadCount).toBe(1);
});

it('does not send the shape before its image is on the server', async () => {
  const ann = await openBoard(server, clock);

  server.uploadError = new BoardError('busy');
  addPhoto(ann);
  await clock.advance(MOMENT);

  expect(server.getShape(photoShape.id)).toBeUndefined();
  expect(ann.board.hasUnsavedWork()).toBe(true);

  server.uploadError = null;
  await clock.advance(RETRY + MOMENT);

  expect(server.files.get(photo.id)).toEqual(photo);
  expect(server.getShape(photoShape.id)).toEqual(photoShape);
});

it('sends other shapes while an image has to wait', async () => {
  const ann = await openBoard(server, clock);

  server.uploadError = new BoardError('busy');
  addPhoto(ann);
  ann.editor.draw(createShape('circle'));
  await clock.advance(MOMENT);

  expect(server.getShape('circle')).toBeDefined();
});

it('uploads an image that was added offline', async () => {
  const ann = await openBoard(server, clock);

  server.goOffline();
  addPhoto(ann);
  await clock.advance(MOMENT);
  server.isReachable = true;
  await clock.advance(30_000);

  expect(server.files.get(photo.id)).toEqual(photo);
  expect(server.getShape(photoShape.id)).toEqual(photoShape);
});

it('uploads an image once, also when two shapes show it', async () => {
  const ann = await openBoard(server, clock);

  addPhoto(ann);
  ann.editor.draw(createShape('copy', { fileId: photo.id }));
  await clock.advance(MOMENT);

  expect(server.uploadCount).toBe(1);
  expect(server.getShape('copy')).toBeDefined();
});

it('removes an image that the server refuses, and says why', async () => {
  const ann = await openBoard(server, clock);

  server.uploadError = new BoardError('tooLarge');
  addPhoto(ann);
  await clock.advance(MOMENT);

  expect(ann.editor.getShape(photoShape.id)?.isDeleted).toBe(true);
  expect(ann.board.getSnapshot().imageError?.reason).toBe('tooLarge');

  ann.board.dismissImageError();
  expect(ann.board.getSnapshot().imageError).toBeNull();
});

it('gives up after three unknown errors instead of trying forever', async () => {
  const ann = await openBoard(server, clock);

  server.uploadError = new BoardError('unknown');
  addPhoto(ann);
  await clock.advance(60_000);

  expect(server.uploadCount).toBe(3);
  expect(ann.board.getSnapshot().imageError?.reason).toBe('unknown');
});

it('still sends a shape whose image exists nowhere', async () => {
  const ann = await openBoard(server, clock);

  // for example copied from another board, without the image itself
  ann.editor.draw(photoShape);
  await clock.advance(MOMENT);

  expect(server.getShape(photoShape.id)).toEqual(photoShape);
});
