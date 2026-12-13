# Contributing to Inkbar

Thank you for being here. You don't need to be an expert: a clear bug report or
a fixed typo helps too.

- [Where help is needed](#where-help-is-needed)
- [Our principles](#our-principles)
- [Set up your machine](#set-up-your-machine)
- [Make a change](#make-a-change)
- [Pull request checklist](#pull-request-checklist)
- [Using AI assistants](#using-ai-assistants)

**Be kind.** Assume good intent, discuss the code and not the person, and
remember that people here have different backgrounds and first languages.
Harassment is not accepted.

## Where help is needed

| What | Good for |
|---|---|
| **The frontend**: React + `@excalidraw/excalidraw`. Start with the [plan](docs/frontend.md) and the [protocol](docs/architecture.md#7-collaboration-protocol) | React developers; the biggest gap |
| **Try it and tell us** what was confusing in the [hosting guide](docs/operations.md) | Everyone |
| **Runtime metrics**: boards in memory, people, save failures (FR13a) | .NET developers |
| **Less CPU per person**: CPU is the limit today, not memory | People who enjoy profiling |
| **An ARM64 image**, for example for a Raspberry Pi | Docker users |

[requirements-status.md](docs/requirements-status.md) lists everything that is
done, pending or out of scope.

**For anything bigger than a small fix, open an issue first.** Ten minutes of
talking can save you a weekend of work that we can't merge.

## Our principles

These settle most discussions.

1. **Never lose someone's drawing.** If speed and safety conflict, safety wins.
2. **Easy to host.** One container that one person can run. A new required
   service needs a very good reason.
3. **Shapes are not ours.** The server never interprets or rewrites Excalidraw
   elements. It reads five fields and keeps the rest byte for byte.
4. **One slow person never slows down the others.**
5. **Everything has a limit**, and the limits are settings.
6. **All times are UTC**, in code, in the database and in the API.
7. **Small on purpose.** We prefer deleting code to adding it. Every new package
   must work with Native AOT.
8. **Say what is true.** We publish what we measured and how, and we write down
   what doesn't work yet.

**What we will say no to:** deleting boards from the UI or API (people would lose
each other's work), listing all boards, and accounts or permissions in version
1. The reasons are in [architecture.md](docs/architecture.md#non-goals-v1).

## Set up your machine

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and Git.
Docker is only needed for MySQL, MariaDB and the image.

```bash
git clone https://github.com/avnshpnwar/realtime-excalidraw-collab.git
cd realtime-excalidraw-collab

# build and test: no Docker or database needed
dotnet test backend/InkYard.slnx
```

Run the server with a local MySQL, then open
<http://localhost:5000/api/swagger>:

```bash
docker compose -f dev-compose.yml up -d mysql
dotnet run --project backend/InkYard --launch-profile http
```

For the frontend you also need [Node.js](https://nodejs.org) 22.22 or newer and
[pnpm](https://pnpm.io/installation) 12. Start the server as above, then open
<http://localhost:3000>:

```bash
cd frontend
pnpm install
pnpm dev
```

`pnpm check` checks style, folder rules and types. `pnpm fix` formats the code.
`pnpm test` runs the tests, and `pnpm vitest` runs them again whenever you save a file.

### Where things are

| Folder | What |
|---|---|
| `backend/InkYard/Core` | Board logic. Knows nothing about HTTP, SignalR or databases |
| `backend/InkYard/Infra` | Databases and background workers |
| `backend/InkYard/Api` | HTTP endpoints and the SignalR hub |
| `backend/InkYard.Tests` | Tests |
| `backend/InkYard.LoadTest` | Simulates many people |
| `frontend/src` | The web pages. [AGENTS.md](AGENTS.md#frontend-frontend) explains the folders |
| `deploy` | nginx config and container start script |
| `docs` | Design, status and hosting guide |

## Make a change

1. Fork the repository and create a branch from `main`.
2. Read the part of [architecture.md](docs/architecture.md) you are touching. If
   your change goes against it, say so in the issue. Designs can change, but not
   by accident.
3. Follow [AGENTS.md](AGENTS.md). It holds the code style and rules for people
   and AI assistants. The [skills](.claude/skills) are short step-by-step guides
   for common tasks: a new endpoint, a query, a migration, a database.
4. Add a test. A bug fix needs a test that fails without the fix.

### Frontend tests

Start with [liveBoard.test.ts](frontend/src/core/sync/liveBoard.test.ts). It opens a
board for Ann and Bob on a fake server, and shows how drawing, saving and reconnecting
work. The fakes are in [frontend/src/testing](frontend/src/testing). Tests need no
browser and no backend. How a page looks is not tested, so please try that yourself
in a browser.

### Changes to SQL

Every query must work on SQLite, MySQL and MariaDB. SQL that works on one can
fail on another. The MySQL tests are skipped unless you point them at a server:

```bash
docker compose -f dev-compose.yml up -d mysql

INKYARD_TEST_MYSQL="Server=localhost;User ID=root;Password=inkyard-root" \
    dotnet test backend/InkYard.slnx
```

In PowerShell, run
`$env:INKYARD_TEST_MYSQL = "Server=localhost;User ID=root;Password=inkyard-root"`
first. For MariaDB, use the same variable with a MariaDB 11.4 server. The tests
create their own databases and remove them.

### Native AOT

The server is compiled to a native program, and some .NET features don't work
there. Most problems show up as `IL2xxx` or `IL3xxx` warnings in a normal build.
Fix them; don't silence them. Tests don't run natively, so try bigger changes in
the real image too:

```bash
docker compose up -d --build
```

### Load test

Run this if you change how updates are sent. It creates boards that stay in the
database, so use one you can throw away.

```bash
dotnet run -c Release --project backend/InkYard.LoadTest -- \
    --url http://localhost:8080 --boards 5 --members 20 --seconds 30
```

Start small: the simulated people need CPU too.

## Pull request checklist

- [ ] It does one thing, and the description says what and why.
- [ ] `dotnet test backend/InkYard.slnx` passes, with no new warnings.
- [ ] Frontend changes: `pnpm check`, `pnpm test` and `pnpm build` pass in `frontend/`.
- [ ] New behaviour has a test.
- [ ] SQL changes were tested on MySQL or MariaDB too. Say which.
- [ ] The docs match the new behaviour.
- [ ] Commit messages have a short subject line and say why.

CI runs all tests and the frontend checks, and builds the native image for every pull request.

## Using AI assistants

AI tools are fine, and this repository is set up for them: they read
[AGENTS.md](AGENTS.md). **You are still the author.** Understand every line you
send, run the tests yourself, and answer review questions in your own words.

## License

By contributing, you agree that your work is released under the
[MIT License](LICENSE).
