// The smallest side of common tablets is 600 pixels or more. The screen is measured and
// not the window, because the window also changes with the keyboard on the screen.
const MAX_PHONE_SIDE = 599;

export function isPhone(): boolean {
  const isTouchScreen = window.matchMedia('(pointer: coarse)').matches;

  return isTouchScreen && Math.min(window.screen.width, window.screen.height) <= MAX_PHONE_SIDE;
}
