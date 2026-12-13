import { expect, it } from 'vitest';
import { FakeStore } from '@/testing/fakeStore';
import { MAX_USER_NAME_LENGTH, UserName } from './userName';

it('remembers the name for the next visit', () => {
  const store = new FakeStore();

  new UserName(store).change('  Ann ');

  expect(new UserName(store).getSnapshot()).toBe('Ann');
});

it('keeps the old name when the new one is empty', () => {
  const userName = new UserName(new FakeStore());

  userName.change('Ann');
  userName.change('   ');

  expect(userName.getSnapshot()).toBe('Ann');
});

it('shortens a name that the server would refuse', () => {
  const userName = new UserName(new FakeStore());

  userName.change('x'.repeat(MAX_USER_NAME_LENGTH + 10));

  expect(userName.getSnapshot()).toHaveLength(MAX_USER_NAME_LENGTH);
});
