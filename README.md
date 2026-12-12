<div align="center">

# Inkbar

**A self-hosted, real-time whiteboard for your team.**

Open a link, type your name, draw together. Built for
[Excalidraw](https://github.com/excalidraw/excalidraw), and it all stays on
your own network.

[![CI](https://github.com/avnshpnwar/realtime-excalidraw-collab/actions/workflows/ci.yml/badge.svg)](https://github.com/avnshpnwar/realtime-excalidraw-collab/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4.svg)](https://dotnet.microsoft.com)
[![Native AOT](https://img.shields.io/badge/Native-AOT-success.svg)](docs/architecture.md)

[Quick start](#quick-start) ·
[Hosting guide](docs/operations.md) ·
[Architecture](docs/architecture.md) ·
[Contributing](CONTRIBUTING.md)

</div>

---

> [!IMPORTANT]
> **The server works. The whiteboard page is under construction.** You can
> create, find and open boards in your browser, but drawing is not connected to
> the server yet: what you draw is not saved or shared. The [frontend plan](docs/frontend.md) shows
> what comes next, and [help is very welcome](CONTRIBUTING.md#where-help-is-needed).

> [!WARNING]
> **There is no login, by design.** Anyone who can reach the server can create
> and search boards, and anyone with a board's link can edit it. Run Inkbar on
> a private network or behind a VPN, not on the open internet.

## Why Inkbar

- **Your drawings stay with you.** One container on your own machine. No
  accounts, no cloud service.
- **Small.** The image is about 105 MB and uses about 130 MB of memory with 100
  people connected.
- **Hard to lose work.** Changes are saved within 10 seconds and on every clean
  shutdown. Nightly snapshots let you go back.
- **Your choice of database.** SQLite to start, MariaDB or MySQL when you want a
  database server.

## Features

| | |
|---|---|
| **Live drawing** | Everyone's changes merge with Excalidraw's own rule, so all screens end up the same |
| **Presence** | Cursors, selections, and who is on the board |
| **Follow and summon** | Follow someone's view, or bring everyone to yours |
| **Quick reconnect** | After a Wi-Fi drop, a client gets only what it missed |
| **Images** | Stored with the board, with size and type limits |
| **Snapshots** | Taken nightly; restored into a new board, so nothing is overwritten |
| **Search** | Find boards by name, or keep a board out of search |
| **Cleanup** | Old unused data and boards are removed on a schedule you control |

These are features of the server and its API. See
[what is done and what is pending](docs/requirements-status.md).

## Quick start

You need [Docker](https://docs.docker.com/get-docker/) with Compose, on an
x86-64 machine. The first build takes a few minutes.

```bash
git clone https://github.com/avnshpnwar/realtime-excalidraw-collab.git
cd realtime-excalidraw-collab
docker compose up -d --build
```

Open <http://localhost:8080> to see the page,
<http://localhost:8080/api/swagger> to try the API, or create a board from
the command line:

```bash
curl -X POST http://localhost:8080/api/boards \
     -H "Content-Type: application/json" \
     -d '{"name":"My first board"}'
```

Port 8080 already in use? Set `EXCOLLAB_PORT=9000` first. To stop it, run
`docker compose down`; your boards stay in the `excollab-data` volume.

Ready to host it for your team? The [hosting guide](docs/operations.md) covers
MariaDB, HTTPS, backups, updates and settings.

## How it works

```mermaid
flowchart LR
    B["Browsers"] -->|"HTTP + WebSocket"| N

    subgraph C["One container"]
        N["nginx"] --> K["Inkbar<br/>(.NET, native)"]
        K --- M["Open boards<br/>in memory"]
    end

    K -->|"changed shapes,<br/>within 10 s"| D[("SQLite, MariaDB<br/>or MySQL")]
```

- **Open boards live in memory**, so drawing never waits for the database.
- **Changes go out together.** The server merges edits as they arrive and sends
  each board one combined update every 100 ms. More people means more
  receivers, not a flood of messages.
- **Shapes are stored as they came.** The server reads only the five fields it
  needs to merge, so most new Excalidraw features need no server change.

The reasons behind each choice are in
[docs/architecture.md](docs/architecture.md).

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

[ASP.NET Core 11](https://github.com/dotnet/aspnetcore) and SignalR with Native
AOT, [Dapper.AOT](https://github.com/DapperLib/DapperAOT),
[MySqlConnector](https://github.com/mysql-net/MySqlConnector), SQLite, nginx and
Alpine Linux.

## Contributing

Bug reports, ideas, docs and code are all welcome. Start with
[CONTRIBUTING.md](CONTRIBUTING.md). It explains the setup, our principles, and
where help is needed most. Please report security problems
[privately](SECURITY.md).

## License

[MIT](LICENSE). Inkbar is an independent project. It is not affiliated with or
endorsed by Excalidraw.
