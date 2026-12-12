declare global {
  interface Window {
    EXCALIDRAW_ASSET_PATH?: string | string[];
  }
}

export async function loadBoardPage() {
  // Set before Excalidraw loads; without it, fonts come from a public CDN.
  // scripts/copy-fonts.mjs puts the files there.
  window.EXCALIDRAW_ASSET_PATH = '/assets/excalidraw/';

  const { BoardPage } = await import('./BoardPage');

  return BoardPage;
}
