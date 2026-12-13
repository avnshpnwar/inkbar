# InkYard: Requirements Status

Tracks implementation progress against `docs/architecture.md`. Update a row
when its milestone is finished: tests pass, the build has no new IL warnings,
and `aot-check` and `style-check` are clean. The Status columns in
[architecture.md](architecture.md) and [frontend.md](frontend.md) show the same
dots.

| Mark | Meaning |
|---|---|
| 🟢 | Done |
| 🟡 | In progress, or not measured yet |
| 🔴 | Not started, missed its target, or out of scope |

## Milestones

| Milestone | Scope | Status |
|---|---|---|
| M0 | Scaffold: root files, image (nginx + tini + AOT), CI, `AGENTS.md`, skills, health and version | 🟢 |
| M1 | Database layer: migrator, MySQL and SQLite dialects, `001_Init`, repositories | 🟢 |
| M2 | Board core: element reading, merge, `BoardSession` | 🟢 |
| M3 | Memory management and saving: registry, eviction, autosave, shutdown flush | 🟢 |
| M4 | HTTP API: boards, search, scene, files | 🟢 |
| M5 | Realtime: hub, broadcaster, ticks, presence, follow, summon | 🟢 |
| M6 | Nightly maintenance: snapshots, restore, cleanup | 🟢 |
| M7 | Hardening: load test, tuning, operations docs. Open: edit latency at 1,000 people (NFR4), 6,000 connections (NFR3) | 🟡 |

## Frontend milestones

Scope and requirements are in [frontend.md](frontend.md).

| Milestone | Scope | Status |
|---|---|---|
| F0 | Foundation: project, folder rules, theme, Docker stage, CI | 🟢 |
| F1 | Home and boards: landing page, create, search, recent, open | 🟢 |
| F2 | Live drawing: sync, reconnect, save status | 🟢 |
| F3 | People: presence, follow, present | 🟢 |
| F4 | Images | 🟢 |
| F5 | Board care: rename, hide, copy, delete, snapshots, safe import, phone view | 🟢 |
| F6 | Ready to show: measured targets, browsers, screenshots | 🟢 |

How and where the measurements were made: [README, Performance](../README.md#performance)
and [frontend.md, section 9](frontend.md#9-milestones).

## Functional requirements

| ID | Requirement | Milestone | Status |
|---|---|---|---|
| FR1 | Create a board with a name and an `isSearchable` flag; returns a UUIDv7 id | M4 | 🟢 |
| FR1a | Rename a board and change `isSearchable`; members receive a `BoardUpdated` event | M4, M5 | 🟢 |
| FR1b | Search board names by the start of every word (MySQL `FULLTEXT`, searchable boards only) | M4, F1 | 🟢 |
| FR1c | Copy a board into a new one, with its files | F5 | 🟢 |
| FR1d | Delete a board for everyone; it can be brought back in the database for 30 days | F5 | 🟢 |
| FR2 | Get a board and its scene; unknown id returns `404`, never created implicitly | M4 | 🟢 |
| FR3 | Join a board over SignalR with a display name; server-assigned `userId` | M5 | 🟢 |
| FR4 | Real-time element sync (merge rule, server tick, echo, delta reconnect) | M2, M5 | 🟢 |
| FR5 | Presence (cursor, laser, selection, idle) as opaque payloads; join and leave events | M5 | 🟢 |
| FR6 | Follow mode: viewport goes only to followers; the leader is told who follows | M5 | 🟢 |
| FR7 | Summon ("bring them to me") | M5 | 🟢 |
| FR7a | Present: one presenter per board, shown to everyone until it ends | F3 | 🟢 |
| FR8 | Upload and download files (idempotent, size and mime limits, immutable caching) | M4 | 🟢 |
| FR9 | Autosave changed elements; flush on last leave and on graceful shutdown | M3 | 🟢 |
| FR10 | Evict idle boards; memory budget with admission control (`ServerBusy`) | M3 | 🟢 |
| FR11 | Nightly snapshots (configurable time, 03:00 UTC by default; newest 3 kept); list them; restore into a new board | M6 | 🟢 |
| FR12 | Nightly cleanup: tombstones (30 d), orphan files, extra snapshots, stale boards (730 d), deleted boards (30 d) | M6 | 🟢 |
| FR13 | Health (`/health/live`, `/health/ready`) and version endpoints | M0 | 🟢 |
| FR13a | Runtime metrics (`InkYard` meter), read with `dotnet-counters`, also from the native image | M7 | 🟢 |

## Non-functional requirements

| ID | Requirement | Milestone | Status |
|---|---|---|---|
| NFR1 | Runs in 2 vCPU / 4 GB, single instance. Measured: 1,000 people in a container limited to 2 CPUs and 4 GB | M7 | 🟢 |
| NFR2 | 50 boards × 20 members (1,000 connections). Measured: all connected, no disconnects, no missed frames | M7 | 🟢 |
| NFR3 | 300 boards / 6,000 connections, slower but not crashing. Not measured: the test laptop opened only 1,846 connections; the server stayed up | M7 | 🟡 |
| NFR4 | Edit latency p95 < 250 ms on LAN. Missed: 355 ms (SQLite) and 401 ms (MariaDB) at 1,000 people, 224 ms at 500, with the server at its CPU limit and the test laptop at 80–100% | M7 | 🔴 |
| NFR5 | Crash loses ≤ 10 s of edits (recovered from clients); graceful shutdown loses nothing | M3, M5 | 🟢 |
| NFR6 | Board limits (members, elements, bytes, files) enforced | M2, M4, M5 | 🟢 |
| NFR7 | Cold board load p95 < 500 ms for 5,000 elements. Measured: 172 ms over HTTP, SQLite | M7 | 🟢 |
| NFR8 | Board memory budget 1.5 GB; process stays below ~3 GB. Measured: at most 445 MB | M3, M7 | 🟢 |
| NFR9 | Native AOT; ready in < 1 s excluding migrations. Measured: about 0.5 s after `docker start` | M0, M7 | 🟢 |
| NFR10 | Load test project verifies NFR2–NFR8 | M7 | 🟢 |
| NFR11 | All times UTC in code, database and API | M1+ | 🟢 |
| NFR12 | Single Alpine image (frontend + nginx + AOT backend). Measured: 105 MB | M0, M7 | 🟢 |

## Out of scope

| Item | Reason | Status |
|---|---|---|
| Authentication, accounts, SSO | Trusted LAN, by design | 🔴 |
| A trash page or undo for deleted boards | Whoever runs the server can bring one back in the database | 🔴 |
| Browsing or listing all boards | Search requires at least one word | 🔴 |
| Server-side "recent boards" | Frontend `localStorage` | 🔴 |
| More than one backend instance | Path documented (pin each board to one pod); not built | 🔴 |
| End-to-end encryption | The server must read element metadata to merge | 🔴 |
| Postgres, SQL Server, Cloudflare D1 providers | Extension points exist; not v1 | 🔴 |
