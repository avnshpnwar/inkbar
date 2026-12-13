import { getVisibleSceneBounds, UserIdleState, zoomToFitBounds } from '@excalidraw/excalidraw';
import type {
  AppState,
  Collaborator,
  ExcalidrawImperativeAPI,
  SocketId,
} from '@excalidraw/excalidraw/types';
import type { Activity, Person, Viewport } from '@/core/people';
import type { BoardView } from '@/core/ports';

const idleStates: Record<Activity, UserIdleState> = {
  active: UserIdleState.ACTIVE,
  idle: UserIdleState.IDLE,
  away: UserIdleState.AWAY,
};

export class ExcalidrawView implements BoardView {
  readonly #api: ExcalidrawImperativeAPI;
  // Excalidraw shows whom I follow, but BoardEditor decides it
  readonly #onStopFollowing: () => void;

  constructor(api: ExcalidrawImperativeAPI, onStopFollowing: () => void) {
    this.#api = api;
    this.#onStopFollowing = onStopFollowing;
  }

  getSelectedIds(): readonly string[] {
    return Object.keys(this.#api.getAppState().selectedElementIds);
  }

  getViewport(): Viewport {
    const [left, top, right, bottom] = getVisibleSceneBounds(this.#api.getAppState());

    return { left, top, right, bottom };
  }

  showViewport({ left, top, right, bottom }: Viewport) {
    const appState = this.#api.getAppState();
    const { scrollX, scrollY, zoom } = zoomToFitBounds({
      bounds: [left, top, right, bottom],
      appState,
      fit: 'contain',
    }).appState;

    // every update is a change in the editor, which may ask for this view again
    if (
      scrollX === appState.scrollX &&
      scrollY === appState.scrollY &&
      zoom.value === appState.zoom.value
    ) {
      return;
    }

    this.#show({ scrollX, scrollY, zoom });
  }

  showPeople(people: readonly Person[]) {
    this.#api.updateScene({
      collaborators: new Map(
        people.map((person) => [person.userId as SocketId, toCollaborator(person)]),
      ),
    });
  }

  stopFollowing() {
    this.#onStopFollowing();
  }

  // they are drawn outside the board's element
  closeWindows() {
    this.#show({ openDialog: null, openMenu: null, openPopup: null, contextMenu: null });
  }

  // updateScene asks for the whole state, but only changes what it gets
  #show(change: Partial<AppState>) {
    this.#api.updateScene({ appState: change as AppState });
  }
}

function toCollaborator({ name, isMe, presence }: Person): Collaborator {
  const pointer = presence?.pointer ?? null;

  return {
    username: name,
    isCurrentUser: isMe,
    userState: idleStates[presence?.activity ?? 'active'],
    selectedElementIds: Object.fromEntries(
      (presence?.selectedIds ?? []).map((id): [string, true] => [id, true]),
    ),
    ...(pointer !== null && {
      pointer: { x: pointer.x, y: pointer.y, tool: pointer.tool },
      button: pointer.isPressed ? 'down' : 'up',
    }),
  };
}
