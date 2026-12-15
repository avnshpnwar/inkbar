# Inkbar: Backend Architecture and Collaboration Contract

Status: **agreed design; M0 to M6 are done, M7 is in progress** (see
[requirements-status.md](requirements-status.md)). Last updated 2026-12-15.

The tables show where each item stands: 🟢 done, 🟡 in progress or not measured
yet, 🔴 not started or missed its target.

This document is the source of truth for the backend (`backend/Inkbar`) and for the
contract the frontend must follow. Code conventions live in `AGENTS.md`. This
file covers *what* we build and *why*.

---

## 1. Purpose and context

Inkbar is a self-hosted, real-time collaborative whiteboard built on the
`@excalidraw/excalidraw` npm package. It is meant for teams inside an
organization with limited public network access, running on a secure LAN.

- **No authentication, by design.** Anyone with a board link
  (`https://<frontend>/board/<uuid>`) can join with a display name.
- Every board has a name. Searchable boards can be found by the
  words of their name, while typing.
- **All times are UTC**, in code, in the database and on the wire.
- Backend: ASP.NET Core 11 minimal API + SignalR, Native AOT, C# 15.
- Database: MySQL/MariaDB first (MySqlConnector). SQLite is also shipped, for
  tests and home-LAN hosting. Postgres and SQL Server can be added later
  without changing existing code (section 10).
- Frontend: a separate project in `frontend/` ([frontend.md](frontend.md)).
  The backend (Kestrel) does **not** serve it. The shipped Docker image bundles
  the built frontend with nginx, which serves it and proxies to Kestrel
  (section 13). The frontend and the backend can still be deployed separately.
- License: MIT.

### Non-goals (v1)

- User accounts, permissions, SSO.
- A trash page or an undo for deleted boards. Whoever runs the server can bring
  one back in the database (D18).
- Browsing all boards. Search needs at least one word, and boards marked not
  searchable never appear in results. "Recent boards" is a frontend
  `localStorage` concern.
- Running more than one backend instance (section 13 describes the path).
- End-to-end encryption. The server must read element metadata to merge.

---

## 2. Decisions

| # | Decision | Why |
|---|---|---|
| D1 | The backend treats Excalidraw elements as **opaque JSON**. It reads only `id`, `version`, `versionNonce`, `isDeleted` and `fileId`. | Upgrading the npm package needs no backend change. Unknown fields round-trip byte for byte. |
| D2 | Merge rule: higher `version` wins. On equal `version`, lower `versionNonce` wins. | This is Excalidraw's own rule, so server and clients converge. The merge is idempotent and order-independent. |
| D3 | A board being edited lives **in memory**, and the server is the source of truth. | Edits cost no database access. The DB is used only for persistence. |
| D4 | **Server tick**: changes are merged immediately but broadcast as **one combined frame per board** every 100 ms for elements and 50 ms for presence (configurable). | Outgoing messages grow with *members × tick rate* instead of *members²*. This is what makes 2 vCPU sufficient. |
| D5 | One DB row per element. Autosave upserts **only changed** elements, at most 10 s after the first unsaved change. | Saving never rewrites a whole scene. DB load stays small and steady. |
| D6 | Each board in memory has an **epoch + seq** pair, so a client that reconnects receives only what changed (a delta token). | A Wi-Fi drop costs kilobytes, not a full scene download. |
| D7 | The first scene load goes over **HTTP** (gzip). SignalR carries only changes. | SignalR messages stay small, and HTTP compression and streaming do the heavy lifting. |
| D8 | Files (images) are **never held in server memory**. They're stored in their own table and served over HTTP with immutable caching. | Images are the real RAM risk. Browsers cache them. |
| D9 | Presence, viewport and summon payloads are **opaque** and never stored. Only the latest presence per user is kept. | No coupling to Excalidraw's collaborator format. |
| D10 | `boardId` appears in **every** request URL (REST path, hub query string). | A load balancer can later pin each board to one pod with no code change (section 13). |
| D11 | **Snapshots**: nightly at 03:00 UTC, only for boards changed since their last snapshot. The **3 most recent** per board are kept. A snapshot can only be restored into a **new** board. | Count-based retention means a board that was stable for a month and wiped today still has its pre-wipe snapshot. Restoring into a new board avoids conflicts with live users. |
| D12 | Boards are purged after **730 days** without activity. Activity means an edit or a join. | Boards that are read often but rarely edited must survive. |
| D13 | Native AOT, plain `Hub` (no `Hub<T>`), JSON hub protocol, source-generated JSON. | `Hub<T>` and MessagePack are not supported under Native AOT. |
| D14 | Kubernetes deployment strategy `Recreate`, 1 replica. | A rolling update briefly runs two pods. Users of the same board would split between them. |
| D15 | Board-name search uses each **database's own full-text search with its default settings** (MySQL `FULLTEXT` in boolean mode, SQLite FTS5). Every query word must match the start of a word. | No home-made search engine. Defaults apply: MySQL ignores stopwords ("of", "the") and words shorter than 3 characters (`innodb_ft_min_token_size`). |
| D16 | **UTC everywhere.** The code reads time only from `TimeProvider.GetUtcNow()`. The app writes every timestamp itself; DB defaults are UTC as a safety net. The API returns ISO 8601 with `Z`. | One clock, testable with a fake clock, and no time-zone conversion anywhere. |
| D17 | One Alpine image: built frontend + nginx + AOT backend, with `tini` as the container's first process and a small entrypoint script. | One artifact to deploy, same origin (no CORS). It stays small without a fixed limit: ~68 MB today, plus the frontend with all of Excalidraw's fonts. The supervisor makes SIGTERM reach Kestrel, so the shutdown flush runs, and stops the container when either process dies. |
| D18 | **Deleting a board only marks it** (`Boards.DeletedAt`). From then on it is gone for everyone, and nightly cleanup removes it 30 days later. Until then one database command brings it back. | There are no accounts, so anyone with the link can delete a board. A mistake must not destroy the work of a whole team. |

---

## 3. Functional requirements

| ID | Requirement | Status |
|---|---|---|
| FR1 | Create a board (`POST /api/boards`) with a **name** (1–100 characters, not unique) and an **isSearchable** flag (default `true`). It returns a new UUIDv7 id. | 🟢 |
| FR1a | Rename a board and change `isSearchable` at any time (`PATCH`). Members on the board receive a `BoardUpdated` event. Either change counts as activity. | 🟢 |
| FR1b | Search searchable boards by name. Every query word must match the start of a word of the name ("rev si" finds "Revenge of the Sith"; "ith" does not), so results appear while typing. Results are ordered by relevance, then latest activity, and paged. An empty query returns `400`. | 🟢 |
| FR1c | Copy a board into a new one with its own id, name and `isSearchable` flag: the drawing as it is now and the files it uses, without deleted elements and snapshots. With it, a team moves to a new link that people with the old one do not know. | 🟢 |
| FR1d | Delete a board for everyone (`DELETE`). Members receive a `BoardDeleted` event, and every endpoint, search and the hub treat the board as unknown. It is removed for good after `DeletedBoardRetentionDays` (D18). | 🟢 |
| FR2 | Check that a board exists, and fetch its scene. An unknown id returns **404**; a board is never created implicitly. | 🟢 |
| FR3 | Join a board over SignalR with a display name (1–50 characters, duplicates allowed). The server assigns a `userId` per connection. | 🟢 |
| FR4 | Sync elements in real time between all members of a board. | 🟢 |
| FR5 | Presence: cursor, laser pointer, selection, username and idle state, relayed as opaque payloads. Members are notified when someone joins or leaves. | 🟢 |
| FR6 | **Follow mode**: a user can follow another member's viewport. Viewport updates go only to that member's followers, and the member learns who follows them. | 🟢 |
| FR7 | **Summon** ("bring them to me"): a user sends their viewport to every member of the board once. | 🟢 |
| FR7a | **Present**: one member at a time shows their viewport to everyone on the board, including members who join later, until they stop or leave. Anyone can end it. | 🟢 |
| FR8 | Upload images and other binary files to a board, and download them. Uploads are idempotent per `fileId`. | 🟢 |
| FR9 | Autosave changed elements to the DB. Flush everything on last leave and on graceful shutdown. | 🟢 |
| FR10 | Evict boards from memory when nobody is connected, everything is saved, and a grace period has passed. Also evict when the memory budget requires it. | 🟢 |
| FR11 | Nightly snapshots (D11). List a board's snapshots, and restore one into a new board, including its files. | 🟢 |
| FR12 | Nightly cleanup: purge deleted elements older than 7 days, unreferenced files, extra snapshots, boards inactive for 730 days, and boards deleted more than 30 days ago. | 🟢 |
| FR13 | Health endpoints (`/health/live`, `/health/ready`), a version endpoint, and runtime metrics. | 🟢 |

## 4. Non-functional requirements

A target stays 🟡 until the load test in M7 has measured it.

| ID | Requirement | Target | Status |
|---|---|---|---|
| NFR1 | Hardware envelope | 2 vCPU, 4 GB RAM, 1 instance | 🟢 |
| NFR2 | Design load | 50 active boards × 20 members = 1,000 connections | 🟢 |
| NFR3 | Survivable load | 300 boards / 6,000 connections, slower but not crashing. Admission control prevents running out of memory. | 🟡 Not measured: the test laptop opened only 1,846 connections; the server stayed up |
| NFR4 | Edit latency (LAN, design load) | p95 < 250 ms end to end (100 ms tick + network + render) | 🔴 Missed: 355 to 401 ms at 1,000 people (README, Performance) |
| NFR5 | Durability | Crash: ≤ 10 s of edits at risk, and recovered from any open client (section 7.5). Graceful shutdown: no loss. | 🟢 |
| NFR6 | Board limits (configurable) | 50 members, 20,000 elements, 50 MB element data, 200 MB files | 🟢 |
| NFR7 | Cold board load | p95 < 500 ms for 5,000 elements | 🟢 172 ms |
| NFR8 | Memory | Board memory budget 1.5 GB; process stays below ~3 GB | 🟢 At most 445 MB |
| NFR9 | Startup | < 1 s to ready (AOT), excluding migrations | 🟢 About 0.5 s |
| NFR10 | Verification | NFR2–NFR8 are measured with `Inkbar.LoadTest` against the container limited to `--cpus=2 --memory=4g` | 🟢 |

### Capacity reasoning (estimates; the load test confirms or corrects them)

- **Fan-out** (D4): frames out per second = boards × members × ticks per second.
  - Worst case at design load: 50 × 20 × (10 element + 20 presence) = 30,000
    frames/s. That only happens if *every* board has *every* member moving at
    once. Ticks with no changes send nothing, so realistic load is a fraction.
  - Naive relay for comparison: ~190,000 frames/s, and it grows with users².
  - SignalR serializes a group message once, not once per recipient.
- **Memory**:
  - Runtime: ~100 MB.
  - Connections: ~40 KB each (40 MB at 1,000 connections).
  - Scenes: element JSON is ~0.5–1 KB for shapes and 5–50 KB for freedraw. A
    busy board with 2–3k elements is 2–5 MB as raw UTF-8.
- **Database**: autosave is staggered per board. At design load that's about
  5 small transactions per second.
- **An earlier run** at design load, faster than the results that count for
  NFR4 (README, Performance), used 2 CPUs, 2 GB, MariaDB 11.4, a quarter of the
  members active, for 2 minutes: p95 edit latency 157 ms, 26,000 frames/s,
  318 MB of memory, no disconnects. CPU was at its limit, so more members need
  more CPU, not more memory. At 500 connections it used 155% of 200%.

---

## 5. Core concepts

### 5.1 Elements are opaque

Each element is stored as:

```
ElementEntry (immutable)
  ElementId     string   from "id" (1..64 chars, required)
  Version       int      from "version" (integer 1..2^31-1, required)
  VersionNonce  long     from "versionNonce" (any 64-bit integer, required)
  IsDeleted     bool     from "isDeleted" (missing = false)
  FileId        string?  from "fileId" (image elements only)
  Data          byte[]   the element's exact UTF-8 JSON as received
```

`BoardSession` keeps a `ChangedSeq` (long) next to each entry: the frame seq
in which this version is broadcast, 0 for elements loaded from the database.
It is session state, not part of the element, so the repository never sees
it.

The server never rewrites `Data`. It doesn't sort or validate shapes and
doesn't run Excalidraw's restore logic. The fractional `index` (z-order) is
inside `Data`, and clients order by it.

An incoming element is **rejected** (skipped, and the sender gets one `Error`)
if any of these hold:

- It is not a JSON object (one object, nothing after it).
- `id` is missing, empty, longer than 64 characters or not printable ASCII
  without spaces (the column is ASCII).
- `version` is missing or not an integer in 1..2^31-1, or `versionNonce` is
  missing or not a 64-bit integer.
- `isDeleted` is present but not a boolean, or `fileId` is present but neither
  `null` nor a printable ASCII string of 1..128 characters.
- Its size is over `Collab:MaxElementBytes`.
- Accepting it would push the board over `MaxElementsPerBoard` or
  `MaxBoardBytes`.

Only top-level properties are read: an `id` or `version` inside a nested
object (for example `customData`) is skipped with the rest of that value.

### 5.2 Merge rule

```
incoming replaces current  ⇔  current is absent
                            ∨ incoming.Version > current.Version
                            ∨ (incoming.Version == current.Version
                               ∧ incoming.VersionNonce < current.VersionNonce)
```

- An element equal in both `Version` and `VersionNonce` is a no-op. It isn't
  marked changed and isn't broadcast.
- Deletion is a normal update with `isDeleted: true` and a higher version.
  Undo of a delete is another update with `isDeleted: false` and a higher
  version.
- Deleted elements (tombstones) are kept and persisted, then purged by the
  nightly job (section 9).

The rule is idempotent, commutative and associative. Applying any set of
updates in any order, any number of times, gives the same result. The join
and reconnect flows rely on this instead of strict ordering.

### 5.3 Board session (in memory)

```
BoardSession
  BoardId, Epoch (Guid, new on every load), Seq (long)
  SavedSeq        every change up to this Seq is in the database
  Elements        Dictionary<string, ElementEntry> (ordinal)
  Unsaved         set of ElementIds changed since the last save, with the
                  time of the oldest unsaved change
  PendingFrame    ElementIds changed since the last broadcast
  Members         userId → { connectionId, name, latest presence, viewport
                  not yet sent, the leader it follows }, and what changed
                  since the last presence tick
  Presentation    the presenter and their latest viewport, or nothing
  PendingSends    broadcasts that not every client has taken yet
  ResidentBytes   sum of Data lengths + fixed overhead per entry
  LastActivityAt  last edit, join or leave
  ActivityWrittenAt  Boards.LastActivityAt, as far as this session knows: read
                  on load, updated after a confirmed write or save
  IsEvicted       set once under the lock; an evicted session is never used
                  again
  IsDeleted       set once when someone deletes the board; nobody can join or
                  change it any more
```

- **One lock per board** (`System.Threading.Lock`), held only for CPU work
  (microseconds). Never held during DB or network I/O.
- Entries are immutable, so a frame or save only copies references under the
  lock.
- **Save handshake**: take the unsaved entries under the lock, release it,
  write to the DB, then take the lock again and clear the unsaved mark only on
  elements whose `Version`/`VersionNonce` haven't changed since. An edit that
  arrives during a save is never lost.
- **Saved position**: after a save, `SavedSeq` becomes the seq just before the
  oldest change that is still unsaved, or `Seq` when nothing is. A change that
  was saved before its frame went out counts once the frame is sent.

### 5.4 Board registry

A singleton `ConcurrentDictionary<Guid, Lazy<Task<OpenOutcome>>>`. A load
ends in a session, `BoardNotFound` or `ServerBusy` (a `readonly union`).

- **Single load**: concurrent first joins of the same board trigger exactly
  one DB load, and every caller awaits the same task. A caller that cancels
  only stops waiting; the load itself runs to the end.
- Only a loaded session stays in the dictionary. An unknown board, a refused
  load or a failed load is removed, so the next request tries again.
- **Load limit**: at most `Residency:MaxConcurrentLoads` (8) loads at a time,
  to absorb a reconnect storm after a restart.
- **Members**: at most `Collab:MaxMembersPerBoard` (50); one more join gets
  `BoardFull`. A join and a leave both count as activity.
- **Eviction**: a board is evicted when it has 0 members, no unsaved changes,
  and `EvictAfterSeconds` (60) have passed since its last activity. A
  page refresh therefore doesn't trigger a reload. `PersistenceWorker` runs
  the check after each save pass.
- **Hold**: nightly cleanup holds a board that is not in memory while it
  deletes from it (`TryHold`). Opening a held board waits until the cleanup
  of that board is done, so nobody joins a board that is being deleted. A
  board that is in memory cannot be held, and cleanup skips it.
- **Deletion**: the board is marked in the database first, then in memory. A
  load that is still running is waited for, so it cannot bring the board back.
  The session stays in memory until its last changes are saved, because the
  board may be brought back later, and is then evicted like any other.
- **Budget**: when loading a board would exceed `MaxResidentBytes`, idle saved
  boards are evicted first, least recently active, ignoring the grace period.
  If that isn't enough, the load is refused: HTTP **503** and hub error
  `ServerBusy`. Members already on a board are never cut off. Loads that
  finish at the same moment may overshoot the budget slightly; the gap
  between the budget (1.5 GB) and the process limit absorbs it.
- Eviction and joining take the board lock, so a join either lands before the
  eviction (and stops it) or sees `IsEvicted` and loads the board again from
  the database, with a new epoch.
---

## 6. Component architecture

Onion layering, identical to `resume-builder-be-aot`. Core holds board logic
and ports, Infra implements ports, Api adapts HTTP and SignalR.

```
backend/
├── Inkbar.slnx
├── .editorconfig                        copied from resume-builder-be-aot
├── dotnet-tools.json
├── Inkbar/
│   ├── Core/
│   │   ├── Entities/                    Board, BoardSnapshot, BoardFile
│   │   ├── Models/                      ElementEntry, BoardSession, ElementFrame,
│   │   │                                PresenceFrame, JoinOutcome (union), ...
│   │   ├── Plugins/                     PORTS: IBoardRepository, IBoardFileRepository,
│   │   │                                IBoardSnapshotRepository, IBoardBroadcaster
│   │   ├── Services/                    ElementMerge (pure), BoardRegistry,
│   │   │                                BoardService, BoardPersistenceService,
│   │   │                                BoardFileService, CollabService,
│   │   │                                BoardBroadcastService, SnapshotService,
│   │   │                                MaintenanceService, BoardMetrics
│   │   ├── Exceptions/                  ProblemException
│   │   └── Utils/                       CoreConstants, TimeIt, ElementReader,
│   │                                    SnapshotCodec
│   ├── Infra/
│   │   ├── Repositories/                BoardRepository, BoardFileRepository,
│   │   │                                BoardSnapshotRepository (shared logic),
│   │   │                                IBoardSql, IBoardFileSql, IBoardSnapshotSql,
│   │   │                                IDbErrorClassifier, IBoardSearchDialect, *Row.cs,
│   │   │                                MySql/  MySqlBoardSql, ..., MySqlDbErrorClassifier
│   │   │                                Sqlite/ SqliteBoardSql, ..., SqliteDbErrorClassifier
│   │   ├── Migrations/{MySql,Sqlite}/NNN_Name.sql
│   │   ├── Maintenance/                 BroadcastWorker, PersistenceWorker,
│   │   │                                NightlyMaintenanceWorker (thin timers)
│   │   └── Utils/                       DatabaseHealthCheck, BoardMemoryHealthCheck
│   │       └── Migrators/               DatabaseMigrator, IMigrationDialect,
│   │                                    MySqlMigrationDialect, SqliteMigrationDialect
│   ├── Api/
│   │   ├── Controllers/                 BoardGroup, BoardFileGroup, SnapshotGroup,
│   │   │                                VersionGroup, HealthGroup
│   │   ├── Hubs/                        BoardHub, BoardBroadcaster (implements
│   │   │                                IBoardBroadcaster via IHubContext),
│   │   │                                RawJson (+ RawJsonConverter)
│   │   ├── Schema/Request|Response/
│   │   └── ExceptionHandlers/           GenericExceptionHandler
│   ├── Extensions/                      DatabaseExtension (the only provider switch),
│   │                                    CollabExtension, AllowedSitesExtension, ...
│   ├── Middlewares/                     RequestSummaryMiddleware, BoardConnectionMiddleware
│   ├── Program.cs, Global.cs, AppConstants.cs (incl. hub method names),
│   ├── AppJsonContext.cs, DatabaseProvider.cs, Options.cs
├── Inkbar.Tests/                      mirrors the app folders, plus Fakes/
└── Inkbar.LoadTest/                   console: SignalR bot swarm + latency report
```

Dependency rules (in addition to `AGENTS.md`):

- Core never references SignalR. Broadcasting goes through the
  `IBoardBroadcaster` port, which Api implements with `IHubContext<BoardHub>`.
- Workers in `Infra/Maintenance` only own timers. Their logic lives in Core
  services, so tests can drive it with a fake `TimeProvider`.
- Every time-dependent component takes `TimeProvider`. Nothing calls
  `DateTime.UtcNow` directly.

### C# 15 usage

- `union` / `closed` for internal outcomes with exhaustive `switch`. Example:
  `JoinOutcome` = `Joined | InvalidMemberName | BoardNotFound | ServerBusy | BoardFull`. These
  types are **not** sent on the wire: whether the JSON source generator
  supports unions is unverified, so the Api layer maps them to plain DTOs.
- Collection expression arguments: `Dictionary<string, ElementEntry> elements = [with(StringComparer.Ordinal)];`
- C# 14 extension blocks for `Extensions/*`, the `field` keyword, primary
  constructors, and `System.Threading.Lock`, as in the reference project.

---

## 7. Collaboration protocol

### 7.1 HTTP API (prefix `/api`)

| Method | Path | Result |
|---|---|---|
| POST | `/boards` | Body `{ name, isSearchable? }` → `201 { id }`, or `400` |
| GET | `/boards/{id}` | `200 { id, name, isSearchable, createdAt, updatedAt }`, or `404` |
| PATCH | `/boards/{id}` | Body `{ name?, isSearchable? }` → `200` board, `400` (also when both are missing), or `404` |
| DELETE | `/boards/{id}` | `204`, or `404` (also when it is already deleted) |
| POST | `/boards/{id}/copy` | Body `{ name, isSearchable? }` → `201 { id: newBoardId }`, `400`, `404`, or `503` (busy) |
| GET | `/boards/search?q=&page=&pageSize=` | `200 { items: [ { id, name, updatedAt } ], page, pageSize }`. `400` if `q` has no words. `page` starts at 1, maximum 1000. `pageSize` defaults to 20, maximum 50. |
| GET | `/boards/{id}/scene` | `200 { epoch, seq, elements: [ ...raw ] }` (gzip by nginx), `404`, or `503` (busy) |
| PUT | `/boards/{id}/files/{fileId}` | Raw bytes, `Content-Type` = mime. `201` new, `200` already present (even on a full board), `400` empty body or invalid `fileId`, `404`, `413` too large (file or board total), `415` mime type not allowed |
| GET | `/boards/{id}/files/{fileId}` | Bytes with `Cache-Control: public, max-age=31536000, immutable`, `ETag`; `400` invalid `fileId`, or `404` |
| GET | `/boards/{id}/snapshots` | `200 [ { id, takenAt, elementCount } ]`, newest first, or `404` |
| POST | `/boards/{id}/snapshots/{snapshotId}/restore` | `201 { id: newBoardId }`, or `404` |
| GET | `/version` | Build version |
| GET | `/health/live`, `/health/ready` | Liveness; readiness (DB reachable; degraded while saves fail or boards exceed the memory budget) |

- Elements in `/scene` include tombstones, so clients can reconcile deletes.
- `/scene` loads the board into memory if it isn't already there. So does
  `/copy`, which takes the elements from memory, because the newest changes may
  not be in the database yet.
- The response is written by streaming stored bytes through `Utf8JsonWriter`,
  so the whole scene is never built as one string.
- Files are served with `X-Content-Type-Options: nosniff` and
  `Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; sandbox`.
  An uploaded SVG therefore cannot run script on the API origin.
- A file never changes, so its `ETag` is its size and creation time, and
  `If-None-Match` gets `304`. `Content-Type` parameters (`; charset=...`)
  are ignored.
- `Files:MaxBoardFileBytes` is checked before the insert, so uploads that
  run at the same moment may pass it by a few files.

### 7.2 SignalR hub `/hubs/board?boardId={uuid}`

The connection is rejected before it opens if `boardId` is malformed (`400`)
or unknown (`404`). One connection belongs to exactly one board.

**Client → server** (hub methods; names are constants in `AppConstants`):

| Method | Payload | Notes |
|---|---|---|
| `Join` | `{ name, epoch?, lastSeq? }` → returns `JoinResult` | Must be the first call. Calling it again on the same connection (7.4) keeps the `userId` and the name and is not announced. |
| `PushElements` | `[ raw element, ... ]` → returns `{ seq }` | The answer means the server has merged the elements. They are in the database once the saved seq reaches `seq`. Total message ≤ `MaxReceiveMessageBytes`. |
| `UpdatePresence` | opaque JSON ≤ `MaxPresenceBytes` | Only the latest value per user is kept. |
| `Follow` | `{ userId }` | Must be a member of the same board, and not the caller. A user follows one member at a time; a new `Follow` replaces the old one. |
| `Unfollow` | none | |
| `UpdateViewport` | opaque JSON ≤ 1 KB | Forwarded to the caller's followers, or to all other members while the caller presents. Dropped otherwise. |
| `Summon` | opaque JSON ≤ 1 KB (viewport) | Sent once to all other members. |
| `StartPresenting` | opaque JSON ≤ 1 KB (viewport) | One presenter per board. |
| `StopPresenting` | `{ userId }` | Ends the presentation of this presenter. Any member may call it. Does nothing if that member no longer presents, so a late call never ends the next presentation. |
| `SaveNow` | none | Saves the board at the next check of the PersistenceWorker, at most 1 s later, instead of after `AutosaveSeconds`. Any number of calls costs one save per check, and the retry delay after a failed save still applies. |

`JoinResult`:

```
{
  userId,                      server-assigned, stable for this connection
  mode: "delta" | "full",
  epoch, seq,
  savedSeq,                    every change up to this seq is in the database
  elements: [ ... ],           only when mode = "delta": changed after lastSeq
  members: [ { userId, name } ],  everyone on the board, the caller included
  presenter: { userId, payload }  who presents and their viewport, or null
}
```

`Error` codes:

| Code | When | Connection |
|---|---|---|
| `InvalidName`, `NotFound`, `BoardFull`, `ServerBusy` | `Join` failed (it returns `null`) | closed |
| `NotJoined` | Another method was called before `Join` | closed |
| `NotFound` | Another method was called after the board was deleted | closed |
| `ElementsRejected` | Elements of a push were skipped (5.1); the rest was applied. One error per push | stays open |
| `PayloadTooLarge` | A presence, viewport, summon or presenting payload is over its limit | stays open |
| `InvalidFollow` | `Follow` named the caller or someone not on the board | stays open |
| `AlreadyPresenting` | `StartPresenting` while someone else presents | stays open |

A message over `MaxReceiveMessageBytes` closes the connection without an
`Error`.

**Server → client** (events):

| Event | Payload | When |
|---|---|---|
| `Elements` | `{ epoch, seq, elements: [...] }` | Every element tick that has changes. Includes the sender's own changes (echo). |
| `Saved` | `{ epoch, seq }` | On the element tick after a save: every change up to `seq` is in the database. |
| `Presence` | `{ users: [ { userId, payload } ] }` | Every presence tick, only for users whose presence changed. Also once to a new member, with everyone's latest presence |
| `MemberJoined` / `MemberLeft` | `{ userId, name }` / `{ userId }` | Immediately |
| `Followers` | `{ userIds: [...] }` | To a leader, on the next presence tick after its follower set changed |
| `Viewport` | `{ userId, payload }` | To followers, or to all other members while the user presents. At most once per presence tick |
| `Summoned` | `{ userId, payload }` | Immediately |
| `Presenting` | `{ presenter: { userId, payload } }`, or `{ presenter: null }` when it ended | On the next presence tick after someone started, stopped or left, to everyone |
| `BoardUpdated` | `{ name, isSearchable }` | After a successful `PATCH` |
| `BoardDeleted` | none | After a successful `DELETE`. The client leaves and does not reconnect |
| `Error` | `{ code, message }` | Rejected input or failed join |

When a leader leaves, its followers receive `MemberLeft` and the server drops
their follow. There is no separate event: a client that followed the leader
clears its follow on `MemberLeft`, without calling `Unfollow`. When a presenter
leaves, the presentation ends. The server does not stop anyone from drawing
during a presentation: the frontend locks the view.

### 7.3 Join flow

1. Connect to `/hubs/board?boardId=...`.
2. `Join({ name })`. The server adds the connection to the board group *before*
   computing the result. The client buffers every event from now on, because
   `Elements`, `Presence`, `MemberJoined` and `MemberLeft` may arrive before the
   `JoinResult`. It applies them after the result.
3. If `mode = "full"`: `GET /api/boards/{id}/scene`.
4. Apply the scene, then the buffered frames. They may overlap; the merge rule
   makes that harmless.
5. Set `lastSeq` to the highest seq seen, and keep it updated from each
   `Elements` frame.

### 7.4 Reconnect (delta token)

On reconnect, the client calls `Join({ name, epoch, lastSeq })`:

- If `epoch` matches the board in memory, the response has `mode: "delta"` and
  carries every element with `ChangedSeq > lastSeq`, tombstones included.
- Otherwise (the server restarted or the board was evicted), the response has
  `mode: "full"` and the client continues at step 3 of 7.3.

After joining, the client pushes any local changes it made while offline.

A client that sees an `Elements` frame whose seq is not `lastSeq + 1` re-joins
with its `lastSeq` to fill the gap.

### 7.5 Crash recovery

After a crash, up to 10 s of unsaved edits exist only in clients. When clients
reconnect, they receive `mode: "full"`, load the scene and push their local
changes (7.3, 7.4). The merge rule restores the newest state. Edits are lost
only if no member still has the board open.

### 7.6 Rules for the frontend (mandatory)

1. Send **only changed elements**: those whose version is newer than what was
   last sent or received. **Never** re-broadcast the full scene periodically.
   excalidraw.com's app does this; at our scale it costs too much.
2. Never send `appState`. Viewport, zoom, selection and tool are local, except
   through presence, viewport and summon.
3. Split pushes so that each SignalR message stays ≤ `MaxReceiveMessageBytes`
   (large pastes, library inserts).
4. Upload a file (`PUT`) **before** pushing the image element that references
   it. Fetch files that are missing locally with `GET`.
5. Apply remote elements with `CaptureUpdateAction.NEVER`, so they don't
   enter local undo, and reconcile them with the merge rule in 5.2.
6. Ignore your own echo in `Elements` and `Presence`, and ignore `Presence` of
   users who are not in the member list: a last one may arrive after
   `MemberLeft`.
7. Throttle `UpdatePresence` to the presence tick (50 ms). Send
   `UpdateViewport` only while the `Followers` list is non-empty or while
   presenting.
8. Reconnect with a random 0–5 s initial delay plus exponential backoff, using
   the delta-token join in 7.4.
9. Handle `Error` codes `BoardFull`, `ServerBusy`, `NotFound` and `InvalidName`
   with a user-facing message.
10. Serve the frontend over HTTPS in production. On plain HTTP to a non-
    localhost host the browser is not a "secure context":
    `crypto.subtle` and parts of the clipboard API are unavailable, which
    degrades Excalidraw (for example random file ids, and no copying images).

---

## 8. Data model

Identifiers are ASCII. MySQL types are shown here; each dialect maps them to
its own types. MySQL id columns (`Id`, `BoardId`, `ElementId`, `FileId`) use
`ascii_bin`, so element ids compare case-sensitively, as Excalidraw generates
them. Ids are passed to the database as text, because SQLite would otherwise
store a `Guid` as a BLOB.

### Time (D16)

- **Column types.** MySQL uses `DATETIME(3)`, not `TIMESTAMP`. `TIMESTAMP`
  converts values through the session time zone; `DATETIME` stores exactly
  what the app writes, which is always UTC. SQLite stores the text that
  Microsoft.Data.Sqlite writes, `yyyy-MM-dd HH:mm:ss.FFFFFFF` (UTC, no
  suffix), which sorts correctly as text.
- **Writes.** The app supplies every timestamp from `TimeProvider`. Column
  defaults (`UTC_TIMESTAMP(3)`, `CURRENT_TIMESTAMP`) exist only as a safety
  net.
- **Reads.** Row DTOs mark values read from the DB as `DateTimeKind.Utc`.
- **Time-based conditions in SQL.** Cutoffs such as "older than 30 days" are
  computed in code and passed as parameters, never computed with `NOW()` in
  SQL, so tests control them with the fake clock.
- **Server time zone.** The container's and the DB server's time zones
  don't matter.

**Boards**

| Column | Type | Notes |
|---|---|---|
| Id | CHAR(36) PK | UUIDv7 (`Guid.CreateVersion7()`), time-ordered for InnoDB inserts |
| Name | VARCHAR(100) utf8mb4 | `FULLTEXT` index (MySQL default parser) |
| IsSearchable | TINYINT(1) | Search filters on it |
| CreatedAt | DATETIME(3) | Set once at creation. Informational for the API and DBAs; the UUIDv7 encodes the same time, but not readably |
| UpdatedAt | DATETIME(3) | Last saved **content** change (written in the same transaction as the element upserts). Used for snapshot detection and shown in search results. Kept on the board so the nightly job reads only `Boards`, not millions of element rows |
| LastActivityAt | DATETIME(3) | Last edit, join or rename. Used **only** for 730-day retention. Indexed. A join writes it only if the stored value is more than 1 hour old. The session remembers that value (5.3), so other joins don't touch the database and don't wait for a running save. It remembers only a confirmed write, so after a failed one the next join writes again |
| DeletedAt | DATETIME(3) NULL | When someone deleted the board, otherwise `NULL`. Indexed. Setting it back to `NULL` brings the board back (D18) |

**BoardElements**: primary key `(BoardId, ElementId)`, clustered per board, so
loading a board is a range scan.

| Column | Type | Notes |
|---|---|---|
| BoardId | CHAR(36) | FK → Boards, `ON DELETE CASCADE` |
| ElementId | VARCHAR(64) | |
| Version | INT | A per-element counter: Excalidraw adds 1 per change. Values outside 1..2^31-1 are rejected, never truncated |
| VersionNonce | BIGINT | Excalidraw currently uses 0..2^31-1, so INT would fit today. BIGINT keeps us safe if a future package version widens the range (D1) |
| IsDeleted | TINYINT(1) | |
| FileId | VARCHAR(128) NULL | Index `(BoardId, FileId)` for the orphan-file check |
| Data | MEDIUMBLOB | Raw UTF-8 bytes. BLOB, so no charset conversion or escaping |
| UpdatedAt | DATETIME(3) | Tombstone age |

**BoardFiles**: primary key `(BoardId, FileId)`. Columns: `MimeType`
VARCHAR(100), `Size` INT, `Data` MEDIUMBLOB, `CreatedAt`. Uploading a file the
board already has renews `CreatedAt`, so its grace period (section 9) starts
again.

**BoardSnapshots**: columns `Id` CHAR(36) PK, `BoardId` (FK, cascade),
`TakenAt`, `ElementCount`, `Data` LONGBLOB (gzip of a JSON array of the board's
non-deleted elements). Index on `(BoardId, TakenAt)`.

**BoardSnapshotFiles**: `(SnapshotId, FileId)`, cascade from BoardSnapshots.
The fileIds a snapshot references, extracted when the snapshot is taken, so
file cleanup never has to decompress snapshots.

**InkbarMigrations**: the migration journal, as in the reference project.

### Board-name search (D15)

**Core** checks the query and splits it into words:

- trim, maximum 200 characters;
- split on whitespace;
- replace characters that are full-text operators with spaces:
  `+ - < > ( ) ~ * " @`. `real-time` becomes two words, as both databases
  index it;
- drop empty words;
- if no words remain, return `400`.

Core doesn't lowercase, remove stopwords or stem; that's left to the
database. A small **per-database search dialect** (`IBoardSearchDialect`)
turns the words into that database's full-text query:

**MySQL / MariaDB.** A `FULLTEXT` index on `Boards.Name`, queried in boolean
mode with `+` before and `*` after every word, so all words are required and
each one matches the start of a word:

```sql
SELECT Id, Name, IsSearchable, CreatedAt, UpdatedAt, LastActivityAt
FROM Boards
WHERE IsSearchable = 1 AND DeletedAt IS NULL AND MATCH (Name) AGAINST (@query IN BOOLEAN MODE)
ORDER BY MATCH (Name) AGAINST (@query IN BOOLEAN MODE) DESC, LastActivityAt DESC
LIMIT @limit OFFSET @offset;
-- @query = '+revenge* +sith*'
```

Server defaults are kept as they are:
- The built-in stopword list applies ("of", "the", …).
- `innodb_ft_min_token_size = 3`: words of 1–2 characters such as "AI" or "UI"
  are not indexed, so a search for them finds only longer words that start
  with them.
- A DBA can change both (server setting plus `OPTIMIZE TABLE`), without any
  code change. This is documented in `docs/operations.md`.

InnoDB matches **no rows** when a required (`+`) word is a stopword or shorter
than the minimum token size: `+revenge +of +sith` finds nothing (checked on
MySQL 8.4 and MariaDB 11.4). So the MySQL dialect drops those words before it
builds the query. It doesn't keep its own list. On the first search it reads
the server's settings once: `innodb_ft_min_token_size`,
`innodb_ft_enable_stopword`, and the stopword list in use (the table named by
`innodb_ft_server_stopword_table`, otherwise
`INFORMATION_SCHEMA.INNODB_FT_DEFAULT_STOPWORD`). Then:
- "revenge of sith" becomes `+revenge* +sith*` and finds "Revenge of the Sith";
- a query with no indexed word left uses its last word, which may still be
  incomplete: "of" becomes `+of*` and finds "Office layout".

The settings are read once per process because the index is built with them;
after a DBA changes them, restart the app together with the `OPTIMIZE TABLE`.

**SQLite.** An FTS5 table `BoardNameSearch(BoardId UNINDEXED, Name)` with the
default `unicode61` tokenizer: no stopwords, case-insensitive. The query
quotes each word, adds `*` and joins them with `AND`: `"revenge"* AND "sith"*`.

- The repository updates `BoardNameSearch` in the same transaction as
  `Boards` on create, rename and removal for good. A board that is only marked
  deleted keeps its row, so it can be found again once it is brought back; search
  skips it until then. There are no triggers, because the migrator splits scripts
  on `;`.
- Results differ slightly from MySQL (no stopwords, no minimum length).
  That's an accepted consequence of using each engine's defaults.

### Conditional upsert

Every element write applies the merge rule **in SQL** as well, so a stale
write can never overwrite a newer row (protection for restarts, overlaps and
any future multi-instance setup).

- **MySQL/MariaDB**: `INSERT ... ON DUPLICATE KEY UPDATE col = IF(<newer>, VALUES(col), col)`.
  - `VALUES()` works on both MySQL 8.x and MariaDB. The `AS new` row alias is
    MySQL-only.
  - MySQL evaluates these assignments left to right, and later ones see the
    already-updated values. **`Version` and `VersionNonce` must be assigned
    last.** This needs a dedicated test, run against real MySQL (section 12).
- **SQLite**: `INSERT ... ON CONFLICT(BoardId, ElementId) DO UPDATE ... WHERE <newer>`.

### Operational requirements

- MySQL 8.4+ or MariaDB 11.4+, InnoDB.
- `max_allowed_packet` ≥ 64 MB, because snapshots and files are written in a
  single statement.

---

## 9. Background work

| Worker | Cadence | Work (logic in Core services) |
|---|---|---|
| BroadcastWorker | `ElementTickMs` 100 / `PresenceTickMs` 50 | For each active board with pending changes, build one frame under the lock and send it to the group outside the lock. Viewport frames go to followers. A tick never waits for slow clients: a send runs on by itself, and SignalR drops a client that takes nothing for 10 s. A board with 300 unfinished sends is skipped, and its changes go out combined later. |
| PersistenceWorker | Checks every 1 s | Flush boards whose oldest unsaved change is ≥ `AutosaveSeconds` (10) old, or that have 0 members, or whose save was requested with `SaveNow`. At most `MaxConcurrentFlushes` (4) boards at a time, and one flush at a time. On failure: keep the changes unsaved and retry with exponential backoff up to 60 s. `/health/ready` reports degraded meanwhile. Also evicts idle boards (5.4). On shutdown: flush everything, with up to 3 attempts 1 s apart, and log an error if any board is still unsaved. |
| NightlyMaintenanceWorker | Daily at `Maintenance:RunAtUtc` (03:00) | The steps below, in order. If the app is down at that time, the run is skipped until the next day. |

Nightly steps. Tombstones and files are deleted in batches of
`DeleteBatchSize`, so no delete holds locks for long. Steps 4 to 6 skip boards
in memory and hold the others (5.4). A board that fails is logged and tried
again the next night; the other boards continue.

1. Flush all unsaved changes of boards in memory.
2. **Snapshot** every board whose `UpdatedAt` is later than its latest
   snapshot, or that has none and has elements. One board at a time, so at
   most one board's elements (`MaxBoardBytes`) are in memory. A snapshot first
   waits for saves that are already running, so it never misses a change that
   is older than its `TakenAt`.
3. **Prune snapshots**: keep the newest `SnapshotsToKeep` (3) per board.
4. **Purge tombstones**: delete elements marked deleted whose `UpdatedAt` is
   older than `TombstoneRetentionDays` (7). This is a grace period for open
   tabs that were offline, such as a closed laptop with the board open. Such
   a tab still holds the erased element and sends it again after reconnecting.
   While the tombstone exists, its higher version wins and the tab erases the
   element too. After it is purged, the server takes the tab's copy as a new
   element. Seven days covers nights and weekends.
5. **Purge orphan files**: delete files not referenced by any element row
   (tombstones included) nor by any retained snapshot, and older than
   `OrphanFileGraceHours` (24). The grace period covers a file uploaded just
   before its element is first saved.
6. **Purge stale boards**: delete boards whose `LastActivityAt` is older than
   `BoardRetentionDays` (730), one board per transaction. Their elements,
   files and snapshots cascade. With 0, unused boards are kept forever. Boards
   that someone deleted more than `DeletedBoardRetentionDays` (30) ago are
   removed in the same step, whatever `BoardRetentionDays` is.

Restoring a snapshot creates a new board. It inserts the snapshot's elements
(versions preserved) and copies the referenced `BoardFiles` rows with
`INSERT ... SELECT`, all in one transaction. The new board is named
"<name> (restored)", shortened to 100 characters if needed, and keeps the
original's `IsSearchable`.

---

## 10. Database extensibility (open/closed)

The pattern is the same as `resume-builder-be-aot`. One shared implementation
holds the logic, and each database contributes small parts:

| Per-database part | Responsibility |
|---|---|
| `I<Thing>Sql` implementations | SQL text only (upserts, batch deletes, paging) |
| `IDbErrorClassifier` | Which `DbException`s are retryable (deadlock, lock timeout), and which are a duplicate key (an upload of a file the board already has) |
| `IMigrationDialect` | Migrations table, migration lock (`GET_LOCK` on MySQL, none on SQLite) |
| `IBoardSearchDialect` | Builds the full-text query string from the words (MySQL `+a* +b*` without unindexed words, or the last word when none is left; FTS5 `"a"* AND "b"*`). Keeps a separate search table in sync on create, rename and removal for good (SQLite) |
| `Infra/Migrations/<Db>/` | Migration scripts. The migrator fails fast if folders differ. |

`Extensions/DatabaseExtension.cs` holds the **only** provider `switch`. The
`DatabaseProvider` enum has `MySql`, `MariaDb = MySql` and `Sqlite`.

Adding Postgres or SQL Server later means:

- the per-database parts above, as new classes;
- a migrations folder;
- one enum value and one `case`.

No existing class changes. If a driver is not AOT-safe, that provider's image
is published with JIT, as in the reference project's Oracle case.

---

## 11. Configuration

Options classes live in `Options.cs`. Secrets come from user-secrets in
Development and from environment variables in production.

| Key | Default | Notes |
|---|---|---|
| `Database:Provider` | `MySql` | `MySql`, `MariaDb`, `Sqlite` (case-insensitive) |
| `Database:ConnectionString` | required | Secret |
| `CorsOptions:AllowedUrls` | `[]` | CORS origins of the frontend, for split deployments and local frontend development (`AllowedSitesExtension`). List each origin: `*` does not work, because the policy allows credentials, which SignalR's browser client sends by default |
| `Collab:ElementTickMs` | 100 | |
| `Collab:PresenceTickMs` | 50 | |
| `Collab:MaxMembersPerBoard` | 50 | |
| `Collab:MaxReceiveMessageBytes` | 1 MB | SignalR `MaximumReceiveMessageSize` |
| `Collab:MaxElementBytes` | 512 KB | |
| `Collab:MaxElementsPerBoard` | 20,000 | Tombstones included |
| `Collab:MaxBoardBytes` | 50 MB | |
| `Collab:MaxPresenceBytes` | 2 KB | |
| `Residency:MaxResidentBytes` | 1.5 GB | |
| `Residency:EvictAfterSeconds` | 60 | |
| `Residency:MaxConcurrentLoads` | 8 | |
| `Persistence:AutosaveSeconds` | 10 | |
| `Persistence:MaxConcurrentFlushes` | 4 | |
| `Files:MaxFileBytes` | 5 MB | |
| `Files:MaxBoardFileBytes` | 200 MB | |
| `Files:AllowedMimeTypes` | `image/png,image/jpeg,image/gif,image/webp,image/svg+xml` | Comma-separated: the configuration binder appends to a default list, so a list could never drop a type |
| `Maintenance:RunAtUtc` | `03:00` | Time of day in UTC, `HH:mm`. India is UTC+5:30, so `03:00` runs at 08:30 India time; for 03:00 India time, set `21:30`. As an environment variable: `Maintenance__RunAtUtc`. A change needs a restart; an invalid time stops the app at startup |
| `Maintenance:SnapshotsToKeep` | 3 | |
| `Maintenance:TombstoneRetentionDays` | 7 | Grace period: an open tab that was offline longer can send erased elements back |
| `Maintenance:OrphanFileGraceHours` | 24 | |
| `Maintenance:BoardRetentionDays` | 730 | 0 or less: unused boards are kept forever |
| `Maintenance:DeletedBoardRetentionDays` | 30 | How long a deleted board can be brought back. 0: the next nightly run removes it |
| `Maintenance:DeleteBatchSize` | 1000 | |

Runtime settings:

- Server GC with DATAS (adaptive heap sizing).
- `DOTNET_GCHeapHardLimitPercent=4B` in the container. The value is
  hexadecimal: 0x4B = 75%.
- `HostOptions.ShutdownTimeout` = 25 s.

---

## 12. Testing strategy

xUnit. Mocking uses **NSubstitute** where a hand-written fake would be
boilerplate, for example "the second save throws". Stateful collaborators,
such as an in-memory board repository, stay hand-written fakes in `Fakes/`.
Moq is not used. Timers, eviction and all time-based rules are tested
through `TimeProvider` with `FakeTimeProvider`
(`Microsoft.Extensions.TimeProvider.Testing`). Both packages belong in the test
project only (NSubstitute is added with the first test that needs it), and no
test sleeps. Repository, migration, API and hub tests run on a
temporary SQLite file. The aim is sensible coverage of the logic that can
break, not a percentage.

Edge cases that **must** have tests:

**Merge (`ElementMerge`, `BoardSession`)**
- A higher version replaces the current element. A lower version is ignored.
- Equal version: the lower nonce wins and the higher nonce is ignored. An
  identical version and nonce is a no-op: not marked unsaved, not broadcast.
- A tombstone with a higher version deletes. An update with a higher version
  and `isDeleted: false` restores.
- Unknown fields and the exact bytes round-trip unchanged.
- Invalid elements are rejected and the rest of the batch is applied: missing
  `id`, missing `version`, non-object, oversized.
- The same id twice in one push resolves deterministically.
- **Convergence**: applying a set of updates in every order, including
  duplicates, gives an identical final state.
- Element-count and board-byte limits are enforced.

**Save / seq / delta**
- An edit made during a save stays unsaved after the save completes.
- A failed save keeps changes unsaved, retries with backoff, and finally
  succeeds.
- The saved position never passes a change that is still unsaved, also when a
  save is faster than its frame. `SaveNow` doesn't skip the retry delay.
- Only changed elements are written. Shutdown flushes every board.
- A delta join returns exactly the elements with `ChangedSeq > lastSeq`,
  tombstones included.
- An epoch mismatch returns `mode: "full"`.

**Registry**
- Concurrent first joins trigger exactly one load.
- A join during eviction gets a correct, freshly loaded board.
- A board is not evicted while it has members, has unsaved changes, or is
  within the grace period.
- Under budget pressure, the least recently used idle board is evicted. If
  nothing can be evicted, the join gets `ServerBusy`.
- A full board returns `BoardFull`.
- A deleted board cannot be joined, also when it was being loaded at that
  moment. Its last changes are still saved.

**Activity**
- Joins within the hour don't write the activity time again, and a failed write
  is tried again by the next join.

**Follow / summon / present**
- Viewport goes only to followers. Following yourself, or a user on another
  board, is rejected.
- When a leader leaves, its followers are cleared, on the server and in their
  own client.
- Only one member presents at a time. Everyone else gets the viewport, and so
  does a member who joins later. It ends when the presenter leaves, and a late
  stop does not end the next presentation.

**Files and maintenance**
- Re-uploading a file is idempotent. Size and mime limits are enforced.
- Orphan-file cleanup respects the grace period, tombstones and snapshot
  references.
- Unchanged boards get no new snapshot, and only 3 snapshots are kept.
- Restore creates a new board with its files. An unknown snapshot returns 404.
- A copy has the unsaved changes and only the files it uses.
- Stale-board purge skips boards in memory and boards with recent joins.

**Board name and search**
- Name validation: empty, whitespace only, or over 100 characters → `400`.
- Splitting a query into words: operator characters removed, extra
  whitespace collapsed, a query with no words → `400`, 200-character limit.
- The MySQL and FTS5 dialects build the expected query strings, including
  words with quotes or operator characters in them.
- Searches need the start of every word (every database):
  - "revenge sith" and "reve sit" find "Revenge of the Sith";
  - "ith" does not;
  - "revenge jedi" does not;
  - boards with `isSearchable = false` never appear;
  - after a rename, the old name no longer matches and the new one does.
- Every stored and returned timestamp is UTC (fake clock in a non-UTC
  offset, `Z` in the JSON).

**SQL**
- The conditional upsert never overwrites a newer row (SQLite, always run).
- MySQL full-text behaviour (gated, as below): stopwords, words under 3
  characters, every word required.
- MySQL assignment order (section 8): tests run only when
  `INKBAR_TEST_MYSQL` holds a connection string, and are skipped otherwise.
  Run them before releases against `docker compose -f dev-compose-mysql.yml up mysql`.

**API / hub (in-process server)**
- `404` for an unknown or deleted board on every endpoint and on hub connect.
- Everyone on a board is told when it is deleted.
- Two SignalR clients: A pushes and B receives a frame. The join, reconnect
  and delta flows work end to end.

Not tested: `Program.cs`, log output, Swagger, plain DTOs. Native AOT is
covered by the `aot-check` skill and a real AOT publish in CI.

**Load test** (`Inkbar.LoadTest`): N boards × M bots. A share of them
(`--active`, 25%) moves the cursor at 20 Hz and drags shapes half of the time.
The others watch, and leave and come back. Latency is measured from a
timestamp embedded in the element, and the run reports p50/p95/p99 edit and
join latency, frames per second, disconnects and missed frames. It fails when
a target is missed, and says so when the test machine itself was too slow. The
server's memory and CPU are read with `docker stats`. It runs against the
container limited to `--cpus=2 --memory=4g` to verify NFR2–NFR8, with a
throwaway database, because the boards it creates stay there.

---

## 13. Deployment and operations

- **Root files**: `Dockerfile`, `dev-compose-sqlite.yml` (quick start with
  SQLite in the `/data` volume), `dev-compose-mysql.yml` (app + MySQL 8.4 for
  local runs), `.dockerignore`, `.gitignore` (backend and frontend),
  `deploy/nginx.conf`, `deploy/entrypoint.sh`.
- **Image (D17)**, built in stages:
  1. Node stage: Vite build of `frontend/`, with Excalidraw's fonts.
  2. .NET SDK Alpine stage: Native AOT publish for `linux-musl-x64`.
  3. Final stage on Alpine: `nginx`, `tini` and the AOT runtime dependencies
     (installed with `apk`), the frontend `dist/`, and the backend binary.
     Runs as non-root.
  - nginx listens on 8080 and is the only exposed port. Kestrel listens on
    `127.0.0.1:5000`.
  - No size limit. Excalidraw's fonts (14 MB) are part of the image, because
    the browser would otherwise load them from a public CDN.
- **Process supervision**: `tini` is the container's first process (PID 1)
  and runs `entrypoint.sh`. The script:
  - starts Kestrel, then nginx;
  - on SIGTERM, stops nginx first (no new requests), then sends SIGTERM to
    Kestrel and **waits** for it, so the shutdown flush completes;
  - if either process exits on its own, stops the other and exits non-zero,
    so Docker or Kubernetes restarts the container.
- **nginx routes**:
  - `/api/` and `/health/` → Kestrel.
  - `/hubs/` → Kestrel, with the WebSocket upgrade headers and
    `proxy_read_timeout 120s`.
  - Everything else → the SPA, with `try_files ... /index.html` so
    `/board/<uuid>` survives a refresh.
  - A Content Security Policy on the pages: the browser may only talk to this
    server. Web pages cannot be embedded in a board.
  - gzip for static assets, and long-term caching for hashed asset files.
  - `client_max_body_size` is 6 MB: `Files:MaxFileBytes` (5 MB) with headroom.
- **Self-hosted Excalidraw assets**: the frontend must bundle Excalidraw's
  fonts and assets and set `EXCALIDRAW_ASSET_PATH`. By default the package
  loads them from a public CDN, which the organization's network blocks.
- **CI** (GitHub Actions):
  - On pull requests: build, test, frontend checks, AOT publish.
  - On `main`: build and push to `ghcr.io/<owner>/inkbar` (`ghcr.io` is
    whitelisted on the deployment side).
- **Hosting is decoupled**: the bundled image is the default, but the pieces
  can also be split. The frontend can run on Cloudflare Pages or any static
  host, the backend on any container host (run the binary without nginx;
  Kestrel then listens publicly), and the database at any provider reachable
  by connection string. Only a split deployment needs CORS, configured
  through `CorsOptions:AllowedUrls`. Note: Cloudflare D1 is an HTTP API, not something .NET can
  reach with a normal database driver, so it would need its own adapter. The
  ports allow that, but it isn't v1.
- **Connections**: SignalR's 15 s keep-alive keeps an idle WebSocket open
  through anything in front of the image that allows 120 s. Forwarded headers
  are enabled so logs show the real client address.
- **Kubernetes**:
  - `replicas: 1` with `strategy: Recreate` (D14).
  - Limits: 2 CPU, 4 Gi.
  - `terminationGracePeriodSeconds: 30`, so the shutdown flush can finish.
  - Readiness probe on `/health/ready`.
- **Docker**: stop the container with a grace period of 30 s
  (`stop_grace_period: 30s`, `docker run --stop-timeout 30`). The default of
  10 s can cut off the shutdown flush.
- **Metrics**: a `System.Diagnostics.Metrics` meter `Inkbar`: boards in
  memory (`inkbar.boards`), their memory (`inkbar.boards.memory`), people
  (`inkbar.members`), frames sent (`inkbar.frames.sent`), how long a tick
  takes (`inkbar.tick.duration`), saves (`inkbar.save.duration`,
  `inkbar.save.failures`) and refused joins (`inkbar.joins.refused`). Read it
  with `dotnet-counters`; the native image keeps `EventSourceSupport` on for it.
  No exporter package in v1.
- **DBA**: `docs/operations.md` holds queries to find boards
  by `LastActivityAt`, to bring a deleted board back, and to remove one for
  good. Removing a board row cascades to everything that belongs to it.

### Path to multiple instances (not built, not blocked)

Each board lives on exactly one pod. The ingress routes by board instead of
round-robin (nginx `hash $arg_boardId consistent;` for the hub, and the same
on the `/boards/{id}` path). D10 already guarantees the id is in every URL,
and the conditional upsert keeps the DB safe. What's still missing, and is
only built if needed: handing boards over when pods are added or removed
(flush, evict, and clients reconnect to the new owner).

---

## 14. Build order

Each milestone ends with: build without new IL warnings, tests passing,
`aot-check` and `style-check`.

1. 🟢 **M0 Scaffold**:
   - Root files (`LICENSE` exists, `.gitignore`, `.dockerignore`,
     `Dockerfile` with a placeholder frontend stage, `dev-compose-mysql.yml`,
     `deploy/nginx.conf`, `deploy/entrypoint.sh`).
   - `AGENTS.md` (imported by `CLAUDE.md`) and `.claude/skills/`,
     adapted from the reference.
   - The solution, `.editorconfig`, `Global.cs`, `AppJsonContext`, options,
     logging, version and health endpoints.
   - CI workflow.
2. 🟢 **M1 Database layer**: migrator and dialects (MySQL, SQLite), migration
   `001_Init`, repositories with conditional upsert, repository and migration
   tests.
3. 🟢 **M2 Board core**: `ElementReader`, `ElementMerge`, `BoardSession` (merge,
   seq, frames, delta, unsaved tracking). The heaviest test suite.
4. 🟢 **M3 Memory management and saving**: `BoardRegistry` (single load,
   eviction, budget), `BoardPersistenceService`, `PersistenceWorker`,
   shutdown flush, tests with the fake clock.
5. 🟢 **M4 HTTP API**: boards (create, get, rename, change `isSearchable`),
   name search with the search dialects, scene streaming, files; API tests.
6. 🟢 **M5 Realtime**: `BoardHub`, `BoardBroadcaster`, `RawJsonConverter`,
   `BroadcastWorker`, presence, follow and summon; hub integration tests.
7. 🟢 **M6 Nightly maintenance**: snapshots, restore and cleanup jobs; tests.
8. 🟡 **M7 Hardening**: `Inkbar.LoadTest`, tuning against the NFRs, real AOT
   publish in Docker, `docs/operations.md` (hosting, Kubernetes, DBA queries).

Frontend: see [frontend.md](frontend.md), which builds on section 7 of this
document.
