# realtime-excalidraw-collab

Real-time collaborative whiteboarding built with Excalidraw, SignalR, and an
RDBMS. Self-hosted, built for teams on a private LAN: open a board link, enter
a name, draw together.

- **Backend**: `ExCollab`, an ASP.NET Core 11 minimal API + SignalR, Native AOT.
- **Database**: MySQL / MariaDB. SQLite works too, for small or home setups.
- **Frontend**: React + `@excalidraw/excalidraw` (in progress).
- **Image**: one Alpine container with nginx, the frontend and the native
  backend.

## Run it

```bash
# app + MySQL 8.4, then open http://localhost:8080
docker compose -f dev-compose.yml up --build
```

## Develop

```bash
dotnet build backend/src/ExCollab/ExCollab.csproj
dotnet test backend/src/ExCollab.slnx
dotnet run --project backend/src/ExCollab --launch-profile http   # http://localhost:5000/api/swagger
```

## Documentation

- [docs/architecture.md](docs/architecture.md): design, decisions,
  collaboration protocol, data model, configuration.
- [docs/requirements-status.md](docs/requirements-status.md): what is done and
  what is pending.
- [CLAUDE.md](CLAUDE.md): coding conventions for contributors and AI
  assistants.

## License

[MIT](LICENSE)
