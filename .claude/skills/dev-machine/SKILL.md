---
name: dev-machine
description: Keep the developer's PC usable while you work - keep an eye on free RAM (watch it closely below 1 GB, stop below 512 MB) and run one heavy task at a time. Use before starting anything heavy - dotnet build, test, format or run, pnpm install, check, build or dev, any Docker container or image build, the load test, a browser, or subagents that do any of these.
---

# Developer machine

The developer reads code and types on the same PC while you work. If memory
runs out, the keyboard and mouse stall. **Below 1 GB of free RAM, watch it closely,
but carry on. Stop only when less than 512 MB is free.** Do not wait for memory or
stop a task before that.

## The PC

- Windows 11, 16 GB RAM (14.8 GB usable), 4 cores / 8 threads.
- VS Code, the browsers and Docker Desktop (WSL) already use most of it. About
  5 GB is free on a normal day.
- WSL has no memory limit of its own and is slow to give memory back after a
  container or image build.

## 1. Keep an eye on memory

```powershell
"{0:N1} GB free" -f ((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB)
```

Measure before a heavy task, and during a long one. This is what tasks take:

| Task | Takes about |
|---|---|
| `dotnet build` of the solution, with the flags below | 0.5 GB |
| `dotnet test --no-build`, SQLite only | 0.3 GB |
| dev MySQL container | 0.7 GB, for as long as it runs |
| `pnpm check` | 0.4 GB |
| `pnpm test` | 0.2 GB |
| `pnpm build` | 0.7 GB |
| backend (SQLite), `vite preview` and headless Edge with 3 pages | 0.7 GB |
| `dotnet format` (style or analyzers) | 0.3 GB |
| image build | about 3 GB (measured 2.8 GB, December 2026), and WSL gives it back slowly |
| load test with 1,000 people, against the image limited to 2 CPUs | about 1.3 GB, and the laptop's CPU at 80–100% |

After a load test with thousands of connections, Docker Desktop's forward of that
container's published port can stop working while the container itself is fine
(`docker exec` still reaches it). Remove that container and use a new one; never
restart Docker Desktop for it.

When you measure a task that is not listed, or a number is wrong, tell the
user so this table can be corrected.

## 2. Run one heavy task at a time

- Never run builds, tests, containers or image builds in parallel, and never
  let subagents do so.
- Start only the container you need, by name
  (`docker compose -f dev-compose-mysql.yml up -d mysql`), never a whole stack
  for one service. Check `docker ps` first: it may already be running.
- Prefer the SQLite tests. Start MySQL only when SQL, a migration or a
  repository changed.
- Build with one worker and leave no compiler or MSBuild process behind:

```bash
dotnet build backend/InkYard.slnx -m:1 -nodeReuse:false -p:UseSharedCompilation=false
dotnet test backend/InkYard.slnx --no-build -m:1
```

## 3. Clean up

- Stop every app, dev server and container **you** started as soon as you are
  done with it. The exception is the dev MySQL: the user keeps it running.
- Remove temporary containers and images you made, by name. Never use
  `docker system prune` or `docker volume prune`: they also delete things that
  are not yours.

## 4. When less than 512 MB is free

- Stop the heavy task you started, with its child processes: stopping `docker`
  alone leaves `docker-buildx` building. Do work that needs no memory, then try
  again.
- Never close the user's programs, shut down WSL or restart Docker Desktop.
- If it still does not fit, tell the user what is waiting, how much memory it
  needs and how much is free. Never report a check you skipped as done.
