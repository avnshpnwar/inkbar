<div align="center">

# Inkbar

**A self-hosted, real-time whiteboard for your team.**

Open a link, type your name and draw together. Inkbar is built on the
[Excalidraw](https://github.com/excalidraw/excalidraw) editor, through its npm
package [`@excalidraw/excalidraw`](https://www.npmjs.com/package/@excalidraw/excalidraw),
and everything stays on your own network.

[![CI](https://github.com/avnshpnwar/inkbar/actions/workflows/ci.yml/badge.svg)](https://github.com/avnshpnwar/inkbar/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4.svg)](https://dotnet.microsoft.com)
[![Native AOT](https://img.shields.io/badge/Native-AOT-success.svg)](docs/architecture.md)
[![React 19](https://img.shields.io/badge/React-19-61DAFB.svg)](docs/frontend.md)

[Quick start](#quick-start) ·
[How it works](#how-it-works) ·
[Hosting guide](docs/operations.md) ·
[Architecture](docs/architecture.md) ·
[Contributing](CONTRIBUTING.md)

</div>

---

> [!WARNING]
> **There is no login, by design.** Anyone who can reach the server can create
> and search boards, and anyone with a board's link can edit it. Run Inkbar on
> a private network or behind a VPN, not on the open internet.

## Why Inkbar

- **Your drawings stay with you.** One container on your own machine. No
  accounts, no cloud service, and the browser never talks to another server.
- **Small.** The image is about 105 MB and uses about 130 MB of memory with 100
  people connected.
- **Hard to lose work.** Changes are saved within 10 seconds and on every clean
  shutdown. Nightly snapshots let you go back.
- **Your choice of database.** SQLite to start, MariaDB or MySQL when you want a
  database server.

## Features

| | |
|---|---|
| **Draw together** | Everyone's changes merge with Excalidraw's own rule, so all screens end up the same. Your undo never undoes someone else's work |
| **See each other** | Cursors with names, laser pointers, selections, and who is idle |
| **Follow and present** | Follow someone's view, bring everyone to yours once, or present until you stop |
| **Bad Wi-Fi is fine** | Keep drawing while offline. Your changes are sent when you are back, and a reconnect fetches only what you missed |
| **Save status** | One icon shows whether everything is saved. A click saves at once |
| **Images** | Paste, drop or pick an image. Stored with the board, with size and type limits |
| **Find boards** | Search names as you type, or hide a board so only people with the link can open it. Your recent boards are one click away |
| **Board care** | Rename, copy to a new link, or delete a board. Restore a nightly snapshot into a new board |
| **Light and dark** | Follows your computer until you choose |
| **Phones** | View boards and follow presentations. Drawing needs a tablet or a computer |
| **Cleanup** | Old unused data and boards are removed on a schedule you control |

## Quick start

You need [Docker](https://docs.docker.com/get-docker/) with Compose, on an
x86-64 machine. The first build takes a few minutes.

```bash
git clone https://github.com/avnshpnwar/inkbar.git
cd inkbar
docker compose -f compose.yml up -d --build
```

Open <http://localhost:8080> and create a board. To try the API, open
<http://localhost:8080/api/swagger> or use the command line:

```bash
curl -X POST http://localhost:8080/api/boards \
     -H "Content-Type: application/json" \
     -d '{"name":"My first board"}'
```

- **Port 8080 already in use?** Choose another one:
  `INKYARD_PORT=9000 docker compose -f compose.yml up -d --build`.
  In PowerShell, run `$env:INKYARD_PORT = "9000"` first.
- **To stop it**, run `docker compose -f compose.yml down`. Your boards stay in
  the `inkyard-data` volume.

`compose.yml` runs Inkbar with SQLite. `dev-compose.yml` is only for working on
Inkbar itself. Ready to host it for your team? The
[hosting guide](docs/operations.md) covers MariaDB, HTTPS, backups, updates and
settings.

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

The reasons behind each choice are in
[docs/architecture.md](docs/architecture.md) and
[docs/frontend.md](docs/frontend.md).

## Good to know

A few things that may surprise you.

**Browsers**

- **Use Chrome or Edge.** We test only these two. Others may work; if something
  doesn't, please open an issue.

**Saving**

- **Wait for the save icon before you close the tab.** It is grey when everything
  is saved and green while changes are waiting. Saving takes up to 10 seconds; a
  click on the icon saves at once.
- **If you are offline, keep the tab open.** You can go on drawing, and your changes
  are sent when the connection is back. Until then they exist only in that tab.
  Closing or reloading it loses them.
- **Take the browser's warning seriously.** If you close the tab too early, the
  browser asks something like "Changes you made may not be saved". Browsers don't
  let us change that text or save after you leave, so choose to stay.
- **Two people changing the same shape** at the same moment: one version wins.
  Different shapes never get in each other's way.

**Images**

- **PNG, JPEG, GIF, WebP and SVG work.** An image that is too large or of another type
  is removed again, with a message that says why.
- **Undo does not remove an image by itself.** It removes the image together with the
  next thing you did. To remove only the image, select it and press Delete.

**People**

- **Names are not checked.** Two people can use the same name. There are no
  accounts, so a name is only a label.
- **Every tab counts as a person.** If you open a board in two tabs, you see
  yourself twice. All tabs of one browser share the same name; use a private window
  to try a second one.
- **After a lost connection, someone may appear twice** for up to about 30 seconds,
  until the server notices that the old connection is gone.
- **A dashed outline in someone's colour** shows what that person has selected.

**Presenting**

- **Viewers can only watch.** They can't move, draw, or use the menu and the save
  icon until the presentation ends. Their earlier changes are still saved.
- **Anyone can end a presentation**, after confirming twice.
- **If the presenter loses the connection,** the presentation may end. They can
  start it again.

**Boards**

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

## Performance

Measured on a laptop (Ryzen 3 5300U), with the server limited to **2 CPUs and
2 GB**, on MariaDB 11.4. 20 people per board, a quarter of them moving and
drawing all the time.

| People | 95% of edits arrive within | Server CPU (of 200%) | Server memory |
|---:|---:|---:|---:|
| 100 | 100 ms | 40% | 130 MB |
| 500 | 103 ms | 155% | 222 MB |
| 1,000 | 157 ms | at the limit | 318 MB |

No one was disconnected and no update was lost. The runs were short (30 seconds
to 2 minutes), and the people were simulated on the same laptop. Up to 100 ms
of each delay is the server's update interval. You can
[run the test yourself](CONTRIBUTING.md#load-test).

## Built with

- **Browser**: [Excalidraw](https://github.com/excalidraw/excalidraw),
  [React](https://react.dev), [MUI](https://mui.com),
  [Lucide](https://lucide.dev) icons and the SignalR client, built with
  [Vite](https://vite.dev).
- **Server**: [ASP.NET Core 11](https://github.com/dotnet/aspnetcore) and
  SignalR with Native AOT, [Dapper.AOT](https://github.com/DapperLib/DapperAOT),
  [MySqlConnector](https://github.com/mysql-net/MySqlConnector) and SQLite.
- **Container**: nginx and Alpine Linux.

## Contributing

Bug reports, ideas, docs and code are all welcome. Start with
[CONTRIBUTING.md](CONTRIBUTING.md). It explains the setup, our principles, and
where help is needed most. Please report security problems
[privately](SECURITY.md).

## License

Inkbar is released under the [MIT License](LICENSE).

It uses Excalidraw through the `@excalidraw/excalidraw` npm package, which is
also released under the
[MIT License](https://github.com/excalidraw/excalidraw/blob/master/LICENSE).
Inkbar is an independent project. It is not affiliated with or endorsed by
Excalidraw.

## Thank you, Excalidraw

Inkbar would not exist without [Excalidraw](https://excalidraw.com). The
drawing, the hand-drawn look and the editor everyone enjoys are their work. We
only connect people around it. Thank you to the Excalidraw team and every one of
its contributors for building it in the open and sharing it as a package anyone
can build on. If you like drawing in Inkbar, please give
[Excalidraw](https://github.com/excalidraw/excalidraw) a star.
