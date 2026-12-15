# Hosting Inkbar

How to run Inkbar for your team and keep it healthy. To just try it, use the
[quick start](../README.md#quick-start).

- [Before you start](#before-you-start)
- [Who can reach it](#who-can-reach-it)
- [Run it with SQLite](#run-it-with-sqlite)
- [Run it with MariaDB or MySQL](#run-it-with-mariadb-or-mysql)
- [HTTPS](#https)
- [Settings](#settings)
- [Backups](#backups)
- [Updates](#updates)
- [Monitoring](#monitoring)
- [Kubernetes](#kubernetes)
- [For database administrators](#for-database-administrators)
- [Troubleshooting](#troubleshooting)

## Before you start

| | |
|---|---|
| Machine | x86-64 Linux, or Docker Desktop on Windows or macOS. There is no ARM image yet |
| Docker | With Compose v2 (`docker compose version`) |
| CPU and memory | Start with 2 CPUs and 2 GB |
| Database | SQLite (built in), MariaDB 11.4+ or MySQL 8.4+ |

**How big?** CPU is the limit, not memory. In our
[load test](../README.md#performance), 2 CPUs were at their limit with both 500
and 1,000 people, and at 1,000 edits arrived later than our target. If drawing
feels slow with many people, add CPU. If the container has less than 4 GB, also
lower `Residency__MaxResidentBytes` (see [Settings](#settings)).

**Run exactly one copy.** An open board lives in the memory of one server. With
two copies, people on the same board would not see each other.

## Who can reach it

**Inkbar has no login.** Anyone who can open the address can create boards and
search their names. Anyone with a board's link can edit it.

- Keep it on your private network or behind a VPN.
- If people outside the office need it, give them VPN access. Never open it to
  the internet.
- Never publish the database port.
- For a board that others shouldn't find by name, set `isSearchable` to `false`.
  This hides it from search. It does not protect it from someone with the link.

## Run it with SQLite

The simplest setup: one container and one file,
[`dev-compose-sqlite.yml`](../dev-compose-sqlite.yml) in this repository.

```bash
git clone https://github.com/avnshpnwar/inkbar.git
cd inkbar
docker compose -f dev-compose-sqlite.yml up -d --build
```

The database is in the Docker volume `inkbar-data`. Keep that volume on a
local disk: SQLite files can break on network drives.

`docker compose -f dev-compose-sqlite.yml down` keeps your boards.
**`docker compose -f dev-compose-sqlite.yml down -v` deletes them.**

The commands in this guide use `-f dev-compose-sqlite.yml`. If you run MariaDB
or MySQL (below), use `-f compose.mariadb.yml` instead.

## Run it with MariaDB or MySQL

Choose this if you already run a database server or want its backup tools. Our
load test used MariaDB.

1. In the repository folder, create a file named `.env` with two passwords of
   your own. Git ignores this file. Use letters and numbers only, because `;`
   and `$` have a special meaning here.

   ```ini
   DB_PASSWORD=changeMe
   DB_ROOT_PASSWORD=changeMeToo
   ```

2. Create `compose.mariadb.yml`:

   ```yaml
   name: inkbar-mariadb

   services:
     db:
       image: mariadb:11.4
       restart: unless-stopped
       # snapshots and images are written in one statement
       command: --max-allowed-packet=64M
       environment:
         MARIADB_ROOT_PASSWORD: ${DB_ROOT_PASSWORD:?set it in .env}
         MARIADB_DATABASE: inkbar
         MARIADB_USER: inkbar
         MARIADB_PASSWORD: ${DB_PASSWORD:?set it in .env}
       volumes:
         - db:/var/lib/mysql
       healthcheck:
         test: ["CMD", "healthcheck.sh", "--connect", "--innodb_initialized"]
         interval: 5s
         retries: 20

     inkbar:
       build: .
       restart: unless-stopped
       stop_grace_period: 30s
       ports:
         - "${INKBAR_PORT:-8080}:8080"
       environment:
         Database__Provider: MariaDb
         Database__ConnectionString: Server=db;Database=inkbar;User ID=inkbar;Password=${DB_PASSWORD:?set it in .env}
       depends_on:
         db:
           condition: service_healthy

   volumes:
     db:
       name: inkbar-db
   ```

3. Start it:

   ```bash
   docker compose -f compose.mariadb.yml up -d --build
   ```

**Your own database server.** Leave out the `db` service and the `depends_on`
part, and point `Server=` at your server. Create an empty database and a user
with all rights on that database only. Inkbar creates its tables on the first
start. Set `max_allowed_packet` to at least 64 MB. For MySQL 8.4 or newer, set
`Database__Provider` to `MySql`.

Boards are not moved when you switch from SQLite to another database.

## HTTPS

Use HTTPS for a real installation. Browsers turn off some features, such as
parts of the clipboard, on plain HTTP pages.

The container serves plain HTTP on port 8080, so HTTPS comes from whatever your
network already uses in front of web applications. It must:

- pass WebSocket connections through,
- keep idle connections open for at least 120 seconds,
- accept uploads of up to 6 MB.

If it runs on the same machine, make port 8080 reachable from that machine only.
In the compose file, change the port line to `"127.0.0.1:8080:8080"`.

## Settings

Add settings to `environment:` in your compose file, then run
`docker compose -f dev-compose-sqlite.yml up -d` again. Write two underscores
between the group and the name.

| Setting | Default | What it does |
|---|---|---|
| `Maintenance__RunAtUtc` | `03:00` | When the nightly job runs, **in UTC**. See below |
| `Maintenance__SnapshotsToKeep` | `3` | Snapshots kept per board |
| `Maintenance__BoardRetentionDays` | `730` | Removes boards nobody has used for this many days. `0` means never |
| `Maintenance__DeletedBoardRetentionDays` | `30` | How many days a board that someone deleted [can be brought back](#bring-back-a-deleted-board). `0` means until the next nightly job |
| `Collab__MaxMembersPerBoard` | `50` | People on one board at the same time |
| `Files__MaxFileBytes` | `5242880` | Largest image (5 MB). nginx in the image stops uploads over 6 MB, so a higher value also needs a change in `deploy/nginx.conf` |
| `Files__MaxBoardFileBytes` | `209715200` | All images of one board together (200 MB) |
| `Residency__MaxResidentBytes` | `1610612736` | Memory for open boards (1.5 GB), meant for a 4 GB container. If yours is smaller, use about a third of its memory |
| `Persistence__AutosaveSeconds` | `10` | Longest time a change waits before it is saved |

All settings are in
[architecture.md, section 11](architecture.md#11-configuration).

**The nightly job's time is in UTC.** Subtract your time zone from the local time
you want. For 3 AM in India (UTC+5:30), set `21:30`. For 3 AM in Germany in
winter (UTC+1), set `02:00`. If the server is off at that moment, the job is
skipped until the next day.

## Backups

Nightly snapshots help when someone wipes a drawing. They are stored in the same
database, so **they are not a backup**. Copy the database to another machine
regularly, and test a restore before you need one.

### SQLite

Stop the app for a moment so the copy is complete:

```bash
docker compose -f dev-compose-sqlite.yml stop
docker run --rm -v inkbar-data:/data alpine \
    tar czf - -C /data . > inkbar-backup.tar.gz
docker compose -f dev-compose-sqlite.yml start
```

Check that the file is there and not empty: `tar tzf inkbar-backup.tar.gz` must
list `inkbar.db`.

To restore, which **replaces all current boards**:

```bash
docker compose -f dev-compose-sqlite.yml stop
docker run --rm -i -v inkbar-data:/data alpine \
    sh -c "mkdir /new && tar xzf - -C /new && rm -f /data/inkbar.db* && cp -p /new/inkbar.db* /data/" \
    < inkbar-backup.tar.gz
docker compose -f dev-compose-sqlite.yml start
```

### MariaDB

This works while people are drawing:

```bash
docker compose -f compose.mariadb.yml exec -T db \
    sh -c 'mariadb-dump --max-allowed-packet=1G --single-transaction --hex-blob -uroot -p"$MARIADB_ROOT_PASSWORD" inkbar' \
    > inkbar-backup.sql
```

Check that the last line of the file says `Dump completed`.

**Never restore a file without that line.** It is incomplete, and restoring it
can empty tables without showing an error.

To restore, which **replaces all current boards**:

```bash
docker compose -f compose.mariadb.yml stop inkbar
docker compose -f compose.mariadb.yml exec -T db \
    sh -c 'mariadb -uroot -p"$MARIADB_ROOT_PASSWORD" -e "SET GLOBAL max_allowed_packet = 1073741824" &&
           mariadb --max-allowed-packet=1G -uroot -p"$MARIADB_ROOT_PASSWORD" inkbar' \
    < inkbar-backup.sql
docker compose -f compose.mariadb.yml start inkbar
```

The 1 GB packet limit is needed because a large snapshot takes twice its size in
the backup file. The server goes back to its own limit when the database
restarts.

**On Windows**, run the backup and restore commands in WSL or Git Bash, not in
PowerShell, which can damage the files. In Git Bash, run
`export MSYS_NO_PATHCONV=1` first.

### Bring back a deleted board

Anyone with a board's link can delete it. For 30 days
(`Maintenance__DeletedBoardRetentionDays`) it is only marked as deleted, and you
can bring it back with its drawing, images, snapshots and link.

With MariaDB or MySQL, find the board and copy its id:

```sql
SELECT Id, Name, DeletedAt FROM Boards WHERE DeletedAt IS NOT NULL ORDER BY DeletedAt DESC;
```

Then bring it back:

```sql
UPDATE Boards SET DeletedAt = NULL WHERE Id = 'BOARD_ID';
```

If the board was deleted only a moment ago, its link works again after about two
minutes, when the server has forgotten it, or after a restart.

With SQLite, stop the app and open the database. The container needs internet
access to install `sqlite3`:

```bash
docker compose -f dev-compose-sqlite.yml stop
docker run --rm -it -v inkbar-data:/data alpine \
    sh -c "apk add -q sqlite && sqlite3 /data/inkbar.db"
```

Run the same two commands there, type `.quit`, and start the app again with
`docker compose -f dev-compose-sqlite.yml start`.

### Restore one board from a snapshot

This creates a **new** board and leaves the original alone:

```bash
# list the board's snapshots
curl http://localhost:8080/api/boards/BOARD_ID/snapshots

# restore one; the answer holds the new board's id
curl -X POST http://localhost:8080/api/boards/BOARD_ID/snapshots/SNAPSHOT_ID/restore
```

## Updates

1. Make a [backup](#backups). A new version may change the tables, and there is
   no way back without one.
2. Get the new version and start it:

   ```bash
   git pull
   docker compose -f dev-compose-sqlite.yml up -d --build
   ```

   With MariaDB, use `-f compose.mariadb.yml` instead.

The server saves unsaved changes before it stops. Connections drop for a few seconds.

**Always give the container 30 seconds to stop.** The compose files do this with
`stop_grace_period`. With plain Docker, use `--stop-timeout 30`. Docker's default
of 10 seconds can cut off the last save. On MariaDB and MySQL, tens of thousands
of unsaved shapes can take longer than 30 seconds to save. Docker then stops the
server before it has saved them all, so update when few people are drawing.

## Monitoring

| Address | Meaning |
|---|---|
| `/health/live` | The process is running |
| `/health/ready` | The database answers; if it doesn't, the status is `503`. The text is `Degraded`, still with `200`, while saves are failing or open boards use too much memory |
| `/api/version` | The version that is running. It is empty for an image you built with the commands in this guide; `git rev-parse --short HEAD` in the folder you built from shows it then |

```bash
docker compose -f dev-compose-sqlite.yml logs -f inkbar
```

Inkbar logs one plain-text line per entry: the time in UTC, the level, the
category, then the message and any exception. Two things look different: nginx's
warnings and errors, and a crash at startup, which prints its stack trace over
several lines. Logs hold ids and counts, never drawings.

**Keep logs private.** Request lines contain board ids, and a board's id is the
key to it: anyone who can read the logs can open those boards. nginx's warnings
also contain people's IP addresses.

If you watch only one thing, watch for `Saving board ... failed`: the
changes are still in memory and will be retried, but they are not safe yet.

**Metrics.** The server counts boards in memory and their memory, people, frames
sent, how long a tick takes, saves, failed saves and refused joins, in a meter
named `Inkbar`. Read it live with `dotnet-counters` from a second container. The
first run downloads the tool, so it needs the internet once:

```bash
docker run --rm -it --cap-add=SYS_PTRACE --pid=container:<inkbar container> \
    mcr.microsoft.com/dotnet/sdk:11.0-alpine sh -c \
    'dotnet tool install -g dotnet-counters > /dev/null &&
     ln -s /proc/8/root/tmp/dotnet-diagnostic-* /tmp/ &&
     /root/.dotnet/tools/dotnet-counters monitor -p 8 --counters Inkbar'
```

In the image the server is process 8. `inkbar.joins.refused` going up means the
memory budget or a board's member limit is reached.

## Kubernetes

A starting point. **We have not tested it on a cluster yet**; tell us how it
goes. Put the connection string in a secret named `inkbar`, and use an image
that you built and pushed to your own registry.

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: inkbar
spec:
  # exactly one copy: an open board lives in one server's memory
  replicas: 1
  strategy:
    type: Recreate
  selector:
    matchLabels:
      app: inkbar
  template:
    metadata:
      labels:
        app: inkbar
    spec:
      # time to save every board
      terminationGracePeriodSeconds: 30
      containers:
        - name: inkbar
          image: registry.example.com/inkbar:1
          ports:
            - containerPort: 8080
          env:
            - name: Database__Provider
              value: MariaDb
            - name: Database__ConnectionString
              valueFrom:
                secretKeyRef:
                  name: inkbar
                  key: connection-string
          resources:
            requests:
              cpu: 500m
              memory: 512Mi
            limits:
              cpu: "2"
              memory: 4Gi
          readinessProbe:
            httpGet:
              path: /health/ready
              port: 8080
          livenessProbe:
            httpGet:
              path: /health/live
              port: 8080
            initialDelaySeconds: 30
---
apiVersion: v1
kind: Service
metadata:
  name: inkbar
spec:
  selector:
    app: inkbar
  ports:
    - port: 80
      targetPort: 8080
```

Your ingress must allow WebSockets and keep idle connections open for at least
120 seconds.

## For database administrators

These queries are for MariaDB and MySQL. All times in the database are UTC.

The largest boards:

```sql
SELECT b.Id, b.Name, b.LastActivityAt,
    (SELECT COUNT(*) FROM BoardElements e WHERE e.BoardId = b.Id) AS Elements,
    (SELECT COALESCE(SUM(f.Size), 0) FROM BoardFiles f WHERE f.BoardId = b.Id) / 1048576 AS FilesMb
FROM Boards b
ORDER BY FilesMb DESC, Elements DESC
LIMIT 20;
```

Boards nobody has used for a year:

```sql
SELECT Id, Name, LastActivityAt
FROM Boards
WHERE LastActivityAt < UTC_TIMESTAMP() - INTERVAL 365 DAY
ORDER BY LastActivityAt;
```

Remove one board for good. There is no undo. Its shapes, images and snapshots go with it.
First make sure nobody has had it open for the last few minutes, because an open
board is still in the server's memory.

```sql
DELETE FROM Boards WHERE Id = 'BOARD_ID';
```

**Search and short words.** MariaDB and MySQL don't index words of one or two
letters or very common words, so a search for "AI" does not find "AI roadmap". It
finds only longer words that start with it, such as "Airport". To change that,
set `innodb_ft_min_token_size` in the server configuration, restart the database,
run `OPTIMIZE TABLE Boards;`, and restart Inkbar. SQLite has no such limit.

## Troubleshooting

| Problem | What to check |
|---|---|
| The container restarts again and again | `docker compose -f dev-compose-sqlite.yml logs inkbar`. The usual reasons are a wrong connection string, a database that isn't reachable, or an invalid `Maintenance__RunAtUtc` |
| `port is already allocated` | Choose another port, for example `INKBAR_PORT=9000` in `.env` |
| `502 Bad Gateway` right after starting | The server is still starting. If it lasts longer than a few seconds, read the logs |
| The page loads, but live updates don't work | Whatever is in front of Inkbar does not pass WebSockets through. See [HTTPS](#https) |
| An upload fails with `413` | The image is over `Files__MaxFileBytes`, or the board is over `Files__MaxBoardFileBytes` |
| `ServerBusy` when opening a board | Open boards use all of `Residency__MaxResidentBytes`. Add memory and raise it |
| A search finds nothing | A word must match from its start ("print" does not find "Sprint"). MariaDB and MySQL do not index common words and words under 3 letters |

Still stuck? Open an
[issue](https://github.com/avnshpnwar/inkbar/issues) with
your version, your database and the log lines. Remove passwords, board ids and
IP addresses first.
