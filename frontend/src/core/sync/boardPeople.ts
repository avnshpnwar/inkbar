import { Observable } from '../observable';
import {
  MAX_SHARED_SELECTION,
  type Member,
  type Person,
  type Pointer,
  type Presence,
  parsePresence,
  parseViewport,
  type Viewport,
} from '../people';
import type {
  BoardView,
  Clock,
  MemberPayload,
  PeopleAnswer,
  PeopleConnection,
  PeopleEvent,
} from '../ports';
import { ActivityTracker } from './activityTracker';

// the server passes presence and views on at the same rate
const SEND_INTERVAL_MS = 50;

export interface Presenter extends Member {
  isMe: boolean;
}

export interface BoardPeopleState {
  isConnected: boolean;
  // people on the board without me
  otherCount: number;
  // while someone else presents, this browser shows their view and cannot draw
  presenter: Presenter | null;
  // who follows me
  followers: readonly Member[];
  // who moved everyone's view last, until dismissed
  summonedBy: Member | null;
}

const disconnectedState: BoardPeopleState = {
  isConnected: false,
  otherCount: 0,
  presenter: null,
  followers: [],
  summonedBy: null,
};

// The other people on the board. LiveBoard owns the connection, calls joined and
// disconnected, and passes on what the server tells us.
//
// Presence   where everyone points, what they selected, and whether they are active.
// Following  my view moves with one person, until I move it myself.
// Summon     someone moves everyone's view to theirs, once.
// Presenting everyone sees the presenter's view and cannot move it, until it ends.
export class BoardPeople extends Observable<BoardPeopleState> {
  readonly #clock: Clock;
  readonly #tracker: ActivityTracker;

  #view: BoardView | null = null;
  #connection: PeopleConnection | null = null;
  #cancelUpdate: (() => void) | null = null;

  #myUserId = '';
  // The server notices a lost connection late, so I may still be on the board twice.
  readonly #myOldUserIds = new Set<string>();

  readonly #members = new Map<string, Member>();
  readonly #presences = new Map<string, Presence>();

  #pointer: Pointer | null = null;
  #followedUserId: string | null = null;
  #presenterViewport: Viewport | null = null;

  // what others have, to send only changes
  #sentPresence = '';
  #sentViewport = '';

  constructor(clock: Clock) {
    super(disconnectedState);
    this.#clock = clock;
    this.#tracker = new ActivityTracker(clock, () => this.#requestUpdate());
  }

  start(view: BoardView) {
    this.#view = view;
    this.#tracker.used();
  }

  stop() {
    this.disconnected();
    this.#tracker.stop();
    this.#view = null;
  }

  // also called after joining again on the same connection
  joined(connection: PeopleConnection, answer: PeopleAnswer) {
    if (connection !== this.#connection) this.#startOver(connection, answer.userId);

    this.#replaceMembers(answer.members);
    this.#setState({ isConnected: true });
    this.#showPeople();

    if (answer.presenter !== null && this.#myOldUserIds.has(answer.presenter.userId)) {
      this.#continuePresenting(connection, answer.presenter.userId);
    } else {
      this.#setPresenter(answer.presenter);
    }

    this.#requestUpdate();
  }

  disconnected() {
    if (this.#connection === null) return;

    this.#myOldUserIds.add(this.#myUserId);
    this.#connection = null;
    this.#cancelUpdate?.();
    this.#cancelUpdate = null;
    this.#members.clear();
    this.#presences.clear();
    this.#presenterViewport = null;
    this.#followedUserId = null;
    this.#view?.stopFollowing();
    this.#showPeople();
    this.set(disconnectedState);
  }

  receive(event: PeopleEvent) {
    switch (event.type) {
      case 'joined':
        this.#members.set(event.member.userId, event.member);
        this.#showPeople();
        break;
      case 'left':
        this.#removeMember(event.userId);
        break;
      case 'presence':
        this.#receivePresence(event.users);
        break;
      case 'followers':
        this.#receiveFollowers(event.userIds);
        break;
      case 'viewport':
        this.#receiveViewport(event.user);
        break;
      case 'summoned':
        this.#receiveSummon(event.user);
        break;
      case 'presenting':
        this.#setPresenter(event.presenter);
        break;
    }
  }

  // The selection or the view may be different. Cheap, because the editor calls this
  // very often.
  editorChanged() {
    this.#requestUpdate();
  }

  pointerChanged(pointer: Pointer) {
    this.#pointer = pointer;
    this.#requestUpdate();
  }

  pageUsed() {
    this.#tracker.used();
  }

  pageHidden() {
    this.#tracker.hidden();
  }

  // null to stop following
  follow(userId: string | null) {
    if (userId === this.#followedUserId) return;

    this.#followedUserId = userId;

    if (userId === null) this.#connection?.unfollow();
    else this.#connection?.follow(userId);
  }

  bringEveryoneHere() {
    if (this.#view !== null) this.#connection?.summon(this.#view.getViewport());
  }

  // the server answers with an event, also when someone else was faster
  startPresenting() {
    if (this.#view === null) return;

    this.#view.stopFollowing();
    this.#connection?.startPresenting(this.#view.getViewport());
  }

  // my own presentation or someone else's
  stopPresenting(presenterUserId: string) {
    this.#connection?.stopPresenting(presenterUserId);
  }

  dismissSummon() {
    this.#setState({ summonedBy: null });
  }

  #startOver(connection: PeopleConnection, myUserId: string) {
    this.#connection = connection;
    this.#myUserId = myUserId;
    this.#presences.clear();
    this.#sentPresence = '';
    this.#sentViewport = '';
  }

  #replaceMembers(members: readonly Member[]) {
    this.#members.clear();

    for (const member of members) {
      if (!this.#myOldUserIds.has(member.userId)) this.#members.set(member.userId, member);
    }

    for (const userId of this.#presences.keys()) {
      if (!this.#members.has(userId)) this.#presences.delete(userId);
    }
  }

  // The connection was lost for a moment while I presented.
  #continuePresenting(connection: PeopleConnection, oldUserId: string) {
    connection.stopPresenting(oldUserId);
    this.startPresenting();
  }

  #removeMember(userId: string) {
    this.#myOldUserIds.delete(userId);
    this.#members.delete(userId);
    this.#presences.delete(userId);

    if (userId === this.#followedUserId) {
      this.#followedUserId = null;
      this.#view?.stopFollowing();
    }

    if (this.getSnapshot().presenter?.userId === userId) this.#setPresenter(null);

    this.#showPeople();
  }

  #receivePresence(users: readonly MemberPayload[]) {
    let isChanged = false;

    for (const { userId, payload } of users) {
      const presence = parsePresence(payload);

      // a last one may arrive after its member left
      if (presence === null || userId === this.#myUserId || !this.#members.has(userId)) continue;

      this.#presences.set(userId, presence);
      isChanged = true;
    }

    if (isChanged) this.#showPeople();
  }

  #receiveFollowers(userIds: readonly string[]) {
    const followers = userIds.flatMap((userId) => this.#members.get(userId) ?? []);

    this.#setState({ followers });

    // a new follower has not seen my view yet
    this.#sentViewport = '';
    this.#requestUpdate();
  }

  #receiveViewport({ userId, payload }: MemberPayload) {
    const viewport = parseViewport(payload);

    if (viewport === null) return;

    if (this.#isLocked()) {
      if (userId !== this.getSnapshot().presenter?.userId) return;

      this.#presenterViewport = viewport;
      this.#view?.showViewport(viewport);
    } else if (userId === this.#followedUserId) {
      this.#view?.showViewport(viewport);
    }
  }

  #receiveSummon({ userId, payload }: MemberPayload) {
    const viewport = parseViewport(payload);
    const summonedBy = this.#members.get(userId);

    if (viewport === null || summonedBy === undefined || this.#isPresentation()) return;

    this.#view?.stopFollowing();
    this.#view?.showViewport(viewport);
    this.#setState({ summonedBy: { ...summonedBy } });
  }

  #setPresenter(presentation: MemberPayload | null) {
    const member = presentation === null ? undefined : this.#members.get(presentation.userId);

    if (presentation === null || member === undefined) this.#presentationEnded();
    else this.#presentationStarted(member, presentation.payload);
  }

  #presentationEnded() {
    this.#presenterViewport = null;

    if (this.#isPresentation()) this.#setState({ presenter: null });
  }

  #presentationStarted(presenter: Member, viewport: unknown) {
    const isMe = presenter.userId === this.#myUserId;

    this.#presenterViewport = isMe ? null : parseViewport(viewport);
    // viewers have not seen my view yet
    this.#sentViewport = '';
    this.#setState({ presenter: { ...presenter, isMe }, summonedBy: null });

    if (!isMe) {
      this.#view?.stopFollowing();
      this.#keepPresenterViewport();
    }

    this.#requestUpdate();
  }

  // by me or by someone else
  #isPresentation(): boolean {
    return this.getSnapshot().presenter !== null;
  }

  // someone else presents, so my view is theirs
  #isLocked(): boolean {
    return this.getSnapshot().presenter?.isMe === false;
  }

  // also after the window changed its size, or something moved the view anyway
  #keepPresenterViewport() {
    if (this.#presenterViewport !== null) this.#view?.showViewport(this.#presenterViewport);
  }

  #requestUpdate() {
    if (this.#connection === null) return;

    this.#cancelUpdate ??= this.#clock.schedule(() => {
      this.#cancelUpdate = null;
      this.#update();
    }, SEND_INTERVAL_MS);
  }

  #update() {
    if (this.#view === null || this.#connection === null) return;

    this.#sendPresence(this.#view, this.#connection);

    if (this.#isLocked()) {
      this.#keepPresenterViewport();
    } else if (this.#isPresentation() || this.getSnapshot().followers.length > 0) {
      this.#sendViewport(this.#view, this.#connection);
    }
  }

  #sendPresence(view: BoardView, connection: PeopleConnection) {
    const presence: Presence = {
      pointer: this.#pointer,
      selectedIds: view.getSelectedIds().slice(0, MAX_SHARED_SELECTION),
      activity: this.#tracker.activity,
    };
    const text = JSON.stringify(presence);

    if (text === this.#sentPresence) return;

    this.#sentPresence = text;
    connection.updatePresence(presence);
  }

  #sendViewport(view: BoardView, connection: PeopleConnection) {
    const viewport = view.getViewport();
    const text = JSON.stringify(viewport);

    if (text === this.#sentViewport) return;

    this.#sentViewport = text;
    connection.updateViewport(viewport);
  }

  #showPeople() {
    const people = [...this.#members.values()].map(
      (member): Person => ({
        ...member,
        isMe: member.userId === this.#myUserId,
        presence: this.#presences.get(member.userId) ?? null,
      }),
    );

    this.#view?.showPeople(people);

    const otherCount = people.filter((person) => !person.isMe).length;

    // this runs for every move of a pointer
    if (otherCount !== this.getSnapshot().otherCount) this.#setState({ otherCount });
  }

  #setState(change: Partial<BoardPeopleState>) {
    this.set({ ...this.getSnapshot(), ...change });
  }
}
