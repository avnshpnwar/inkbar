# Contributing to Inkbar

Thank you for being here. You don't need to be an expert: a clear bug report or
a fixed typo helps too.

- [The Sith Coding Model](#the-sith-coding-model)
- [Where help is needed](#where-help-is-needed)
- [Our principles](#our-principles)
- [Set up your machine](#set-up-your-machine)
- [Make a change](#make-a-change)
- [Pull request checklist](#pull-request-checklist)
- [Using AI assistants](#using-ai-assistants)

**Be kind.** Assume good intent, discuss the code and not the person, and
remember that people here have different backgrounds and first languages.
Harassment is not accepted.

## The Sith Coding Model

Inkbar is an **AI-first** project: most of its code is written by an AI coding
assistant, under the direction of a developer. It follows the **Sith Coding
Model**. "Always two there are": a master and an apprentice.

- **The master** is the developer, who works as the architect and the reviewer.
  The master sets the direction and the architecture, reviews the code, and
  gives final approval.
- **The apprentice** is the AI assistant, which makes the changes and keeps the
  project's knowledge current. Whenever a change shows that an instruction in
  [AGENTS.md](AGENTS.md), a convention or a reusable
  [skill](.claude/skills) needs to be added or updated, the apprentice updates
  it in the same change, or clearly proposes the update, so future sessions stay
  sharp and consistent.
- **Nothing is committed without the master's say.**

**Pull requests from people are welcome**, and they are accepted on the same
terms as any other change, as long as they follow
[our principles](#our-principles) and [AGENTS.md](AGENTS.md).

## Where help is needed

| What | Good for |
|---|---|
| **Try it and tell us** what was confusing, on a board or in the [hosting guide](docs/operations.md) | Everyone |
| **The frontend**: React + `@excalidraw/excalidraw`. Start with the [plan](docs/frontend.md) and [liveBoard.test.ts](frontend/src/core/sync/liveBoard.test.ts) | React developers |
| **The 6,000-person load test** (NFR3), which our laptop was too small to run | People with bigger machines |
| **Less CPU per person**: CPU is the limit today, not memory | People who enjoy profiling |

[requirements-status.md](docs/requirements-status.md) lists everything that is
done, in progress or out of scope.

**For anything bigger than a small fix, open an issue first.** Ten minutes of
talking can save you a weekend of work that we can't merge.

## Our principles

These settle most discussions.

1. **Never lose someone's drawing.** If speed and safety conflict, safety wins.
2. **Easy to host for a team.** Inkbar runs on a server in the team's own
   network, such as an office LAN or a VPN, and everyone opens it in the
   browser. It is one container that one person can set up and look after. A
   new required service needs a very good reason.
3. **Works without the internet.** Once the image is built, Inkbar needs nothing
   outside the team's network. Fonts, icons and scripts come from the image, and
   neither the browser nor the server fetches anything from another server: no
   CDN, no web fonts, no telemetry, no update checks. A feature that needs the
   internet stays switched off.
4. **Shapes are not ours.** The server never interprets or rewrites Excalidraw
   elements. It reads five fields and keeps the rest byte for byte.
5. **One slow person never slows down the others.**
6. **Everything has a limit**, and the limits are settings.
7. **All times are UTC**, in code, in the database and in the API.
8. **Small on purpose.** We prefer deleting code to adding it. Every new package
   must work with Native AOT.
9. **Say what is true.** We publish what we measured and how, and we write down
   what doesn't work yet.

## Set up your machine

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and Git.
Docker is only needed for MySQL, MariaDB and the image.

```bash
git clone https://github.com/avnshpnwar/inkbar.git
cd inkbar

# build and test: no Docker or database needed
dotnet test backend/Inkbar.slnx
```

Run the server with a local MySQL, then open
<http://localhost:5000/api/swagger>:

```bash
docker compose -f dev-compose-mysql.yml up -d mysql
dotnet run --project backend/Inkbar --launch-profile http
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
| `backend/Inkbar/Core` | Board logic. Knows nothing about HTTP, SignalR or databases |
| `backend/Inkbar/Infra` | Databases and background workers |
| `backend/Inkbar/Api` | HTTP endpoints and the SignalR hub |
| `backend/Inkbar.Tests` | Tests |
| `backend/Inkbar.LoadTest` | Simulates many people |
| `frontend/src` | The web pages. [AGENTS.md](AGENTS.md#frontend-frontend) explains the folders |
| `deploy` | nginx config and container start script |
| `docs` | Design, status and hosting guide |

## Make a change

1. Fork the repository, create a branch from `main` in your fork, and open
   the pull request from that branch. Only maintainers can push to this
   repository itself, so a pull request always comes from a fork. If you edit a
   file on the GitHub website, GitHub makes the fork for you.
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
docker compose -f dev-compose-mysql.yml up -d mysql

INKBAR_TEST_MYSQL="Server=localhost;User ID=root;Password=root" \
    dotnet test backend/Inkbar.slnx
```

In PowerShell, run
`$env:INKBAR_TEST_MYSQL = "Server=localhost;User ID=root;Password=root"`
first. For MariaDB, use the same variable with a MariaDB 11.4 server. The tests
create their own databases and remove them.

### Native AOT

The server is compiled to a native program, and some .NET features don't work
there. Most problems show up as `IL2xxx` or `IL3xxx` warnings in a normal build.
Fix them; don't silence them. Tests don't run natively, so try bigger changes in
the real image too:

```bash
docker compose -f dev-compose-sqlite.yml up -d --build
```

### Load test

Run this if you change how updates are sent. It creates boards that stay in the
database, so use one you can throw away.

```bash
dotnet run -c Release --project backend/Inkbar.LoadTest -- \
    --url http://localhost:8080 --boards 5 --members 20 --seconds 30
```

Start small: the simulated people need CPU too.

## Pull request checklist

- [ ] It does one thing, and the description says what and why.
- [ ] `dotnet test backend/Inkbar.slnx` passes, with no new warnings.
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
