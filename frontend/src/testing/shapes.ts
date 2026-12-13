import type { BoardFile, SceneElement } from '@/core/board';

export interface TestShape extends SceneElement {
  readonly text?: string;
}

export function createShape(id: string, values: Partial<TestShape> = {}): TestShape {
  return { id, version: 1, versionNonce: 1, isDeleted: false, ...values };
}

// The next version of a shape, as the editor makes it.
export function changeShape(shape: TestShape, values: Partial<TestShape> = {}): TestShape {
  return { ...shape, version: shape.version + 1, ...values };
}

export function createFile(id: string): BoardFile {
  return { id, mimeType: 'image/png', dataUrl: 'data:image/png;base64,AAAA' };
}
