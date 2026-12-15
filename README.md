<div align="center">

# Inkbar

**A self-hosted, real-time whiteboard for your team.**

Open a link, type your name and draw together. Inkbar is built on the
[Excalidraw](https://github.com/excalidraw/excalidraw) editor, through its npm
package [`@excalidraw/excalidraw`](https://www.npmjs.com/package/@excalidraw/excalidraw),
and everything stays on your own network.

[![CI](https://github.com/avnshpnwar/inkbar/actions/workflows/ci.yml/badge.svg)](https://github.com/avnshpnwar/inkbar/actions/workflows/ci.yml)
[![Image: ghcr.io](https://img.shields.io/badge/image-ghcr.io-2496ED.svg?logo=docker&logoColor=white)](https://github.com/users/avnshpnwar/packages/container/package/inkbar)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4.svg)](https://dotnet.microsoft.com)
[![Native AOT](https://img.shields.io/badge/Native-AOT-success.svg)](docs/architecture.md)
[![React 19](https://img.shields.io/badge/React-19-61DAFB.svg)](docs/frontend.md)

[Features](#features) ·
[Quick start](#quick-start) ·
[How it works](#how-it-works) ·
[Documentation](#documentation) ·
[Contributing](CONTRIBUTING.md)

<br>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/board-dark.png">
  <img src="docs/images/board-light.png" width="880"
       alt="A board called Sprint 42 with To do, Doing and Done columns of coloured cards, and the cursors of Ann, Bob and Kim, who are on the board at the same time.">
</picture>

</div>

---

> ⚠️ **Warning: there is no login, by design.** Anyone who can reach the server
> can create and search boards, and anyone with a board's link can edit it. Run
> Inkbar on a private network or behind a VPN, not on the open internet.

## Highlights

- **Runs on your team's own server.** One container on a machine in your
  office network or VPN, and everyone opens it in the browser. No accounts, no
  cloud service, and the browser never talks to another server.
- **Works without the internet.** Once the image is built, Inkbar runs on a
  network with no internet access at all. Fonts, icons and scripts are part of
  the image, and nothing is fetched from outside: no CDN, no web fonts, no
  telemetry, no update checks.
- **Small.** The image is about 105 MB and uses about 130 MB of memory with 100
  people connected.
- **Hard to lose work.** Changes are saved within 10 seconds and on every clean
  shutdown. Nightly snapshots let you go back.
- **Your choice of database.** SQLite to start, MariaDB or MySQL when you want a
  database server.

## Features

<table>
<tr>
<th colspan="3">✨&nbsp; Create</th>
</tr>
<tr>
<td width="33%" align="center" valign="top">
<h3>🎨</h3>
<b>Draw together</b><br>
Everyone's changes merge with Excalidraw's own rule, so all screens end up the same. Your undo never undoes someone else's work.
</td>
<td width="33%" align="center" valign="top">
<h3>🧰</h3>
<b>The whole editor</b><br>
Everything in Excalidraw's editor, including sticky notes, lasso selection, bucket fill and a minimap.
</td>
<td width="33%" align="center" valign="top">
<h3>🖼️</h3>
<b>Images</b><br>
Paste, drop or pick an image. It is stored with the board, with size and type limits.
</td>
</tr>
<tr>
<th colspan="3">🤝&nbsp; Collaborate</th>
</tr>
<tr>
<td width="33%" align="center" valign="top">
<h3>👀</h3>
<b>See each other</b><br>
Cursors with names, laser pointers, selections, and who is idle.
</td>
<td width="33%" align="center" valign="top">
<h3>🎤</h3>
<b>Follow and present</b><br>
Follow someone's view until you move or they leave, bring everyone to yours once, or present until you stop.
</td>
<td width="33%" align="center" valign="top">
<h3>📶</h3>
<b>Bad Wi-Fi is fine</b><br>
Keep drawing while offline. Your changes are sent when you are back, and a reconnect fetches only what you missed.
</td>
</tr>
<tr>
<th colspan="3">🛟&nbsp; Look after your work</th>
</tr>
<tr>
<td width="33%" align="center" valign="top">
<h3>💾</h3>
<b>Save status</b><br>
One icon shows whether everything is saved. A click saves at once.
</td>
<td width="33%" align="center" valign="top">
<h3>🗂️</h3>
<b>Board care</b><br>
Rename, copy to a new link, or delete a board. Restore a nightly snapshot into a new board.
</td>
<td width="33%" align="center" valign="top">
<h3>🧹</h3>
<b>Cleanup</b><br>
Old unused data and boards are removed on a schedule you control.
</td>
</tr>
<tr>
<th colspan="3">🧭&nbsp; Find and view</th>
</tr>
<tr>
<td width="33%" align="center" valign="top">
<h3>🔎</h3>
<b>Find boards</b><br>
Search names as you type, or hide a board so only people with the link can open it. Your recent boards are one click away.
</td>
<td width="33%" align="center" valign="top">
<h3>🌗</h3>
<b>Light and dark</b><br>
Follows your computer until you choose.
</td>
<td width="33%" align="center" valign="top">
<h3>📱</h3>
<b>Phones</b><br>
View boards and follow presentations. Drawing needs a tablet or a computer.
</td>
</tr>
</table>

## Quick start

**Requirements:** [Docker](https://docs.docker.com/get-docker/) with Compose v2,
on an x86-64 machine. The first build takes a few minutes.

Run this on the machine that will host Inkbar, for example a server in your
office network:

```bash
git clone https://github.com/avnshpnwar/inkbar.git
cd inkbar
docker compose -f dev-compose-sqlite.yml up -d --build
```

Everyone on the network can now open `http://<server>:8080` and create a board;
on the server itself, that is <http://localhost:8080>. To try the API, open
`/api/swagger` or use the command line:

```bash
curl -X POST http://localhost:8080/api/boards \
     -H "Content-Type: application/json" \
     -d '{"name":"My first board"}'
```

| To | Run |
|---|---|
| Use another port | `INKBAR_PORT=9000 docker compose -f dev-compose-sqlite.yml up -d --build` (PowerShell: `$env:INKBAR_PORT = "9000"` first) |
| Stop it | `docker compose -f dev-compose-sqlite.yml down`. Boards stay in the `inkbar-data` volume |
| See the logs | `docker compose -f dev-compose-sqlite.yml logs -f inkbar` |

`dev-compose-sqlite.yml` runs Inkbar with SQLite. `dev-compose-mysql.yml` is
only for working on Inkbar itself. For MariaDB, HTTPS and backups, follow the
[hosting guide](docs/operations.md).

## How it works

<p align="center">
  <img src="docs/images/how-it-works.svg" width="880"
       alt="Browsers send edits over HTTP and WebSocket to one container. nginx passes them to the Inkbar server, which keeps open boards in memory and sends one combined update to everyone on the board every 100 ms. Changed shapes are saved to SQLite, MariaDB or MySQL within 10 seconds.">
</p>

- **The editor is Excalidraw.** Each browser runs the `@excalidraw/excalidraw`
  editor. Inkbar adds the live connection, presence, saving and board
  management around it.
- **Open boards live in memory**, so drawing never waits for the database.
- **Changes go out together.** The server merges edits as they arrive and sends
  each board one combined update every 100 ms. More people means more
  receivers, not a flood of messages.
- **Shapes are stored as they came.** The server reads only the five fields it
  needs to merge, so most new Excalidraw features need no server change.

## Performance

Measured on 13 December 2026 on one laptop (Ryzen 3 5300U, 4 cores, 16 GB). The
server ran in the image, limited to **2 CPUs and 4 GB**. The simulated people ran
on the same laptop: 20 per board, a quarter of them moving and drawing all the
time.

| People | Database | 95% of edits arrive within | Server CPU (of 200%) | Server memory |
|---:|---|---:|---:|---:|
| 500 | MariaDB 11.4 | 224 ms | at the limit | 320 MB |
| 1,000 | SQLite | 355 ms | at the limit | 370 MB |
| 1,000 | MariaDB 11.4 | 401 ms | at the limit | 350 MB |

- **The target for 1,000 people, 250 ms, was not met.** Nobody was disconnected
  and no update was lost, but edits arrived late.
- **The laptop was the limit as well.** Its CPU was at 80–100% during every run,
  so part of each delay is simulated people waiting for their turn. Up to 100 ms
  is the server's update interval.
- **Earlier runs were faster.** On the same laptop, 500 people once measured
  103 ms at 155% CPU. We have not found the cause yet.
- **6,000 people is not measured.** The laptop could open only 1,846
  connections. The server stayed up, used 445 MB and reported no errors.

| Also measured | Result |
|---|---|
| Opening a board of 5,000 shapes that is not in memory | 95% within 172 ms |
| Ready after a restart | about 0.5 s |
| Opening a board of 1,000 shapes in the browser | 0.8 s the first time, 0.3 s later |
| 20 people on a board of 2,000 shapes, 5 of them drawing | every frame under 33 ms (headless Edge) |

The runs were short (30 to 60 seconds). You can
[run the load test yourself](CONTRIBUTING.md#load-test).

## Documentation

| Document | For |
|---|---|
| [Hosting guide](docs/operations.md) | Running Inkbar for a team: databases, HTTPS, settings, backups, updates |
| [Architecture](docs/architecture.md) | The server design, the collaboration protocol and the data model |
| [Frontend design](docs/frontend.md) | The screens, how live drawing works, and the frontend decisions |
| [Requirements status](docs/requirements-status.md) | What is done, what is in progress and what is out of scope |
| [Contributing](CONTRIBUTING.md) | Setting up a machine, making a change, using AI assistants |
| [Security](SECURITY.md) | Reporting a vulnerability, and what is not one |

## Things to know

Behaviour that may surprise new users.

<details>
<summary><b>Browsers</b></summary>

- **Use Chrome or Edge.** These two are tested. Others may work; if something
  doesn't, please open an issue.

</details>

<details>
<summary><b>Saving</b></summary>

- **Wait for the save icon before you close the tab.** It is grey when everything
  is saved and green while changes are waiting. Saving takes up to 10 seconds; a
  click on the icon saves at once.
- **If you are offline, keep the tab open.** You can go on drawing, and your changes
  are sent when the connection is back. Until then they exist only in that tab.
  Closing or reloading it loses them.
- **Take the browser's warning seriously.** If you close the tab too early, the
  browser asks something like "Changes you made may not be saved". Browsers don't
  let a page change that text or save after you leave, so choose to stay.
- **Two people changing the same shape** at the same moment: one version wins.
  Different shapes never get in each other's way.

</details>

<details>
<summary><b>Images</b></summary>

- **PNG, JPEG, GIF, WebP and SVG work.** An image that is too large or of another type
  is removed again, with a message that says why.

</details>

<details>
<summary><b>People</b></summary>

- **Names are not checked.** Two people can use the same name. There are no
  accounts, so a name is only a label.
- **Every tab counts as a person.** If you open a board in two tabs, you see
  yourself twice. All tabs of one browser share the same name; use a private window
  to try a second one.
- **After a lost connection, someone may appear twice** for up to about 30 seconds,
  until the server notices that the old connection is gone.
- **A dashed outline in someone's colour** shows what that person has selected.

</details>

<details>
<summary><b>Presenting</b></summary>

- **Viewers can only watch.** They can't move, draw, or use the menu and the save
  icon until the presentation ends. Their earlier changes are still saved.
- **Anyone can end a presentation**, after confirming twice.
- **If the presenter loses the connection,** the presentation may end. They can
  start it again.

</details>

<details>
<summary><b>Boards</b></summary>

- **Opening a file replaces the drawing for everyone.** Inkbar asks first, and you can
  undo it.
- **Phones can only look.** Use a tablet or a computer to draw.
- **Recent boards are kept in your browser,** not on the server. Clearing the
  browser's data empties the list, but the boards still exist. Keep the link of a
  board that is hidden from search: there is no other way to find it.
- **Anyone with the link can delete a board**, after typing its name. It is gone for
  everyone at once. Whoever runs the server can
  [bring it back](docs/operations.md#bring-back-a-deleted-board) for 30 days.
- **To keep earlier people out,** copy the board, hide the copy, share its link only
  with the right people, and delete the old board.

</details>

## Contributing

Bug reports, ideas, documentation and code are all welcome. Start with
[CONTRIBUTING.md](CONTRIBUTING.md), which covers the setup, the project's
principles and where help is needed most. Please report security problems
[privately](SECURITY.md).

## License

Inkbar is released under the [MIT License](LICENSE).

It uses Excalidraw through the `@excalidraw/excalidraw` npm package, which is
also released under the
[MIT License](https://github.com/excalidraw/excalidraw/blob/master/LICENSE).
Inkbar is an independent project. It is not affiliated with or endorsed by
Excalidraw.

## Acknowledgements

Inkbar is built on [Excalidraw](https://excalidraw.com). The editor, its
hand-drawn style and the drawing experience are the work of the Excalidraw team
and its contributors; Inkbar adds the live connection, saving and board
management around it. Thank you for building Excalidraw in the open and
publishing it as a package that others can build on.

Inkbar also stands on the work of these open-source projects. Thank you to
everyone who builds and maintains them.

| Area | Projects |
|---|---|
| Browser | [React](https://react.dev), [React Router](https://reactrouter.com), [MUI](https://mui.com), [Emotion](https://emotion.sh), [Lucide](https://lucide.dev) icons, the [SignalR](https://github.com/dotnet/aspnetcore) client |
| Frontend tooling | [TypeScript](https://www.typescriptlang.org), [Vite](https://vite.dev), [Vitest](https://vitest.dev), [happy-dom](https://github.com/capricorn86/happy-dom), [Biome](https://biomejs.dev), [pnpm](https://pnpm.io), [Node.js](https://nodejs.org) |
| Server | [.NET and ASP.NET Core](https://github.com/dotnet/aspnetcore) with SignalR and Native AOT, [Dapper](https://github.com/DapperLib/Dapper) and [Dapper.AOT](https://github.com/DapperLib/DapperAOT), [Swashbuckle](https://github.com/domaindrivendev/Swashbuckle.AspNetCore) |
| Databases | [MySqlConnector](https://mysqlconnector.net), [SQLite](https://sqlite.org) with [Microsoft.Data.Sqlite](https://github.com/dotnet/efcore) and [SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw), [MariaDB](https://mariadb.org), [MySQL](https://www.mysql.com) |
| Backend tests | [xUnit](https://xunit.net), [coverlet](https://github.com/coverlet-coverage/coverlet), [dotnet-outdated](https://github.com/dotnet-outdated/dotnet-outdated) |
| Container | [nginx](https://nginx.org), [Alpine Linux](https://alpinelinux.org), [tini](https://github.com/krallin/tini), [Docker](https://www.docker.com) |

Each project keeps its own license.
