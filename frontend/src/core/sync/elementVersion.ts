export interface ElementVersion {
  readonly version: number;
  readonly versionNonce: number;
}

// The merge rule of Excalidraw and the server: the higher version wins, and for the
// same version the lower nonce.
export function isNewer(candidate: ElementVersion, current: ElementVersion | undefined): boolean {
  if (current === undefined) return true;

  return (
    candidate.version > current.version ||
    (candidate.version === current.version && candidate.versionNonce < current.versionNonce)
  );
}
