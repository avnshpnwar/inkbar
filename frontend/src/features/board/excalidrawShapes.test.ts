// Excalidraw needs a browser, so this file runs in an imitation of one.
// @vitest-environment happy-dom

import type { AppState } from '@excalidraw/excalidraw/types';
import { describe, expect, it, vi } from 'vitest';
import { replaceShapes, restoreShapes, ShapeMerger, type Shapes } from './excalidrawShapes';

// Excalidraw looks at a canvas while it loads, and the imitation has none.
vi.hoisted(() => {
  HTMLCanvasElement.prototype.getContext = vi.fn().mockReturnValue({ filter: 'none' });
});

type ShapeValues = Partial<Omit<Shapes[number], 'type'>>;

// nothing is being edited at the moment
const appState = {} as AppState;

function createRectangle(id: string, values: ShapeValues = {}): Shapes {
  const rectangle = {
    id,
    type: 'rectangle',
    index: 'a1',
    x: 0,
    y: 0,
    width: 100,
    height: 50,
    version: 1,
    versionNonce: 1,
    isDeleted: false,
    ...values,
  };

  return restoreShapes([rectangle]);
}

// One person's drawing.
class Drawing {
  shapes: Shapes;
  readonly #merger: ShapeMerger;

  // what the person drew, on a board that was empty when it was opened
  constructor(shapes: Shapes) {
    this.shapes = shapes;
    this.#merger = new ShapeMerger([]);
  }

  receive(shapes: Shapes) {
    // a copy, as it would arrive over the network
    this.shapes = this.#merger.merge(this.shapes, structuredClone(shapes), appState) ?? this.shapes;
  }

  getIds(): string[] {
    return this.shapes.map(({ id }) => id);
  }

  getShape(id: string) {
    return this.shapes.find((shape) => shape.id === id);
  }
}

describe('merging', () => {
  it('adds a shape that someone else drew', () => {
    const ann = new Drawing([]);

    ann.receive(createRectangle('from Bob'));

    expect(ann.getIds()).toEqual(['from Bob']);
  });

  it('takes a newer version of a shape', () => {
    const ann = new Drawing(createRectangle('box', { version: 1, x: 0 }));

    ann.receive(createRectangle('box', { version: 2, x: 300 }));

    expect(ann.getShape('box')).toMatchObject({ version: 2, x: 300 });
  });

  it('keeps my version when it is newer', () => {
    const ann = new Drawing(createRectangle('box', { version: 5, x: 300 }));

    ann.receive(createRectangle('box', { version: 4, x: 0 }));

    expect(ann.getShape('box')).toMatchObject({ version: 5, x: 300 });
  });

  it('follows a shape that someone else deleted', () => {
    const ann = new Drawing(createRectangle('box'));

    ann.receive(createRectangle('box', { version: 2, isDeleted: true }));

    expect(ann.getShape('box')?.isDeleted).toBe(true);
  });

  it('does not touch the editor when it only received something older', () => {
    const merger = new ShapeMerger([]);
    const mine = createRectangle('box', { version: 2 });
    const older = createRectangle('box', { version: 1 });

    expect(merger.merge(mine, older, appState)).toBeNull();
  });
});

describe('two people who add a shape at the same moment', () => {
  // both got the same place in the order, because neither knew about the other
  const annsShape = createRectangle('a from Ann', { index: 'a1' as Shapes[number]['index'] });
  const bobsShape = createRectangle('b from Bob', { index: 'a1' as Shapes[number]['index'] });

  function exchangeShapes() {
    const ann = new Drawing(structuredClone(annsShape));
    const bob = new Drawing(structuredClone(bobsShape));

    ann.receive(bobsShape);
    bob.receive(annsShape);

    return { ann, bob };
  }

  it('see both shapes in the same order', () => {
    const { ann, bob } = exchangeShapes();

    expect(ann.getIds()).toEqual(['a from Ann', 'b from Bob']);
    expect(bob.getIds()).toEqual(['a from Ann', 'b from Bob']);
  });

  it('do not change the version of the shape they received', () => {
    const { ann, bob } = exchangeShapes();

    // a new version would be sent, and could replace what the other is still drawing
    expect(ann.getShape('b from Bob')?.version).toBe(1);
    expect(bob.getShape('a from Ann')?.version).toBe(1);
  });
});

describe('opening a saved drawing', () => {
  it('keeps the version of a shape that had to be repaired', () => {
    // this one has no colours, for example, which Excalidraw adds
    const [shape] = createRectangle('box', { version: 7, versionNonce: 42 });

    expect(shape).toMatchObject({ version: 7, versionNonce: 42 });
    expect(shape?.strokeColor).toBeDefined();
  });

  it('puts the shapes in their order, however they were stored', () => {
    const front = createRectangle('front', { index: 'a2' as Shapes[number]['index'] });
    const back = createRectangle('back', { index: 'a1' as Shapes[number]['index'] });

    expect(restoreShapes([...front, ...back]).map(({ id }) => id)).toEqual(['back', 'front']);
  });
});

describe('replacing the drawing with a file', () => {
  it('deletes the old shapes for everyone', () => {
    const oldShapes = createRectangle('old', { version: 4 });
    const newShapes = createRectangle('new');

    const [old, added] = replaceShapes(oldShapes, newShapes);

    expect(old).toMatchObject({ id: 'old', isDeleted: true, version: 5 });
    expect(added).toMatchObject({ id: 'new', isDeleted: false });
  });

  it('brings a shape back that was changed or deleted after the file was saved', () => {
    const savedShapes = createRectangle('box', { version: 3, width: 100 });
    const currentShapes = createRectangle('box', { version: 8, width: 500, isDeleted: true });

    const shapes = replaceShapes(currentShapes, savedShapes);

    expect(shapes).toHaveLength(1);
    expect(shapes[0]).toMatchObject({ id: 'box', isDeleted: false, width: 100, version: 9 });
  });
});
