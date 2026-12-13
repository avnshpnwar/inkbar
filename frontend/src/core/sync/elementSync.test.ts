import { describe, expect, it } from 'vitest';
import { FakeEditor } from '@/testing/fakeEditor';
import { changeShape, createShape } from '@/testing/shapes';
import type { SceneElements } from '../board';
import { ElementSync } from './elementSync';

// An editor that shows exactly what the server has.
function createSync(shapes: SceneElements = []) {
  const editor = new FakeEditor(shapes);
  const sync = new ElementSync(editor, shapes, () => true);

  return { editor, sync };
}

describe('sending', () => {
  it('has nothing to send when nothing changed', () => {
    const { sync } = createSync([createShape('circle')]);

    expect(sync.hasChanges()).toBe(false);
    expect(sync.takeChanges().elements).toEqual([]);
  });

  it('offers a change again until the server confirmed it', () => {
    const { editor, sync } = createSync();

    editor.draw(createShape('circle'));

    const lost = sync.takeChanges();
    const repeated = sync.takeChanges();

    expect(repeated.elements).toEqual(lost.elements);

    sync.confirm(repeated);

    expect(sync.hasChanges()).toBe(false);
  });

  it('notices a change that was made while the answer was on its way', () => {
    const { editor, sync } = createSync();
    const circle = createShape('circle');

    editor.draw(circle);

    const changes = sync.takeChanges();

    // Excalidraw changes the same object instead of making a new one
    Object.assign(circle, { version: 2 });
    sync.confirm(changes);

    expect(sync.takeChanges().elements).toEqual([createShape('circle', { version: 2 })]);
  });

  it('waits with a shape that was only just started', () => {
    const { editor, sync } = createSync();

    editor.unfinishedIds.add('text');
    editor.draw(createShape('text'));
    expect(sync.hasChanges()).toBe(false);

    editor.unfinishedIds.delete('text');
    expect(sync.hasChanges()).toBe(true);
  });

  it('splits a large paste into messages that the server accepts', () => {
    const { editor, sync } = createSync();
    const text = 'x'.repeat(300 * 1024);

    editor.draw(createShape('a', { text }), createShape('b', { text }), createShape('c', { text }));

    const first = sync.takeChanges();

    sync.confirm(first);

    const second = sync.takeChanges();

    expect(first.elements.map(({ id }) => id)).toEqual(['a', 'b']);
    expect(first.isComplete).toBe(false);
    expect(second.elements.map(({ id }) => id)).toEqual(['c']);
    expect(second.isComplete).toBe(true);
  });

  it('tries a shape that was too large again only after it changed', () => {
    const { editor, sync } = createSync();
    const huge = createShape('drawing', { text: 'x'.repeat(600 * 1024) });
    const smaller = changeShape(huge, { text: 'short' });

    editor.draw(huge);
    expect(sync.takeChanges()).toMatchObject({ elements: [], hasTooLarge: true });
    expect(sync.hasChanges()).toBe(false);

    editor.draw(smaller);
    expect(sync.takeChanges().elements).toEqual([smaller]);
  });
});

describe('receiving', () => {
  it('ignores an older version of a shape', () => {
    const current = createShape('circle', { version: 5 });
    const { editor, sync } = createSync([current]);

    sync.receive([createShape('circle', { version: 4 })]);

    expect(editor.getShape('circle')).toEqual(current);
  });

  it('applies a change to the shape I am editing when I am done', () => {
    const text = createShape('text');
    const changedByOther = changeShape(text);
    const { editor, sync } = createSync([text]);

    editor.editedId = 'text';
    sync.receive([changedByOther]);
    expect(editor.getShape('text')).toEqual(text);

    editor.editedId = null;
    sync.applyPostponed();
    expect(editor.getShape('text')).toEqual(changedByOther);
  });

  it('keeps and sends my version when it is newer than what I received', () => {
    const text = createShape('text');
    const mine = createShape('text', { version: 9 });
    const { editor, sync } = createSync([text]);

    editor.editedId = 'text';
    sync.receive([changeShape(text)]);
    editor.draw(mine);
    editor.editedId = null;
    sync.applyPostponed();

    expect(editor.getShape('text')).toEqual(mine);
    expect(sync.takeChanges().elements).toEqual([mine]);
  });

  const old = createShape('circle', { version: 1 });
  const loser = createShape('circle', { version: 2, versionNonce: 8 });
  const winner = createShape('circle', { version: 2, versionNonce: 3 });

  it.each([
    { order: 'in order', updates: [old, loser, winner] },
    { order: 'in reverse', updates: [winner, loser, old] },
    { order: 'mixed', updates: [loser, winner, old] },
    { order: 'more than once', updates: [winner, old, winner, loser, old] },
  ])('ends with the same shape when updates arrive $order', ({ updates }) => {
    const { editor, sync } = createSync();

    for (const update of updates) sync.receive([update]);

    expect(editor.getShape('circle')).toEqual(winner);
  });
});

describe('shapes the editor does not have', () => {
  it('notices that a shape disappeared without being deleted', () => {
    const { editor, sync } = createSync([createShape('circle')]);

    expect(sync.isBehindServer()).toBe(false);

    editor.clearWithoutDeleting();

    expect(sync.isBehindServer()).toBe(true);
  });

  it('does not ask again for a shape that the editor cannot show', () => {
    const { editor, sync } = createSync();
    const unknown = createShape('from a newer version');

    editor.unknownIds.add(unknown.id);
    sync.receiveScene([unknown]);

    expect(sync.isBehindServer()).toBe(false);
  });
});
