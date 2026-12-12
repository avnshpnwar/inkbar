---
name: add-tests
description: Add or change xUnit tests in ExCollab.Tests using the project's fakes, NSubstitute, FakeTimeProvider, temporary SQLite database and in-memory API host. Use when the user asks for tests or coverage, and whenever a bug is fixed or behaviour changes.
---

# Add tests

Read the "Tests" section of `AGENTS.md` and section 12 of
`docs/architecture.md` (the required edge cases) first. Test what can break,
not every line. For a bug fix, write the test so that it fails without the
fix.

## 1. Pick the level

| What changed | Test class | Uses |
|---|---|---|
| Endpoint, validation, error mapping, CORS, health | `Api/*ApiTests` | `ApiFactory` (whole app over HTTP) |
| Pure Core logic (merge, element reading, session state) | `Core/...Tests` | nothing, or `FakeTimeProvider` |
| Core service rule | `Core/Services/*Tests` | fakes from `Fakes/`, NSubstitute for one-off behaviour |
| Timers, eviction, autosave, retention | `Core/Services/*Tests` | `FakeTimeProvider.Advance(...)`, never `Task.Delay` |
| Repository or SQL | `Infra/Repositories/*Tests` | the temporary SQLite database |
| MySQL-only SQL behaviour | `Infra/Repositories/MySql/*Tests` | `EXCOLLAB_TEST_MYSQL`; skipped when not set |
| Provider registration | `Extensions/*ExtensionTests` | in-memory configuration |

## 2. Helpers

- `ApiFactory`: the whole app in memory, environment `Testing`, logging off,
  `CorsOptions:AllowedUrls:0 = ApiFactory.ALLOWED_ORIGIN`. Share it with
  `IClassFixture<ApiFactory>` when tests don't change data. Create one per
  test when they do.
- Fakes in `Fakes/` are hand-written classes for stateful collaborators. Add
  one when several tests need the same in-memory behaviour.
- NSubstitute for one-off behaviour (not referenced yet: add the package to
  `ExCollab.Tests.csproj` with the first test that needs it):
  `repository.SaveElementsAsync(default!, default!, default).ThrowsAsync(...)`.
- `FakeTimeProvider`: register it in place of `TimeProvider.System` and move
  time with `Advance`. Set a non-UTC `LocalTimeZone` in tests that check UTC
  handling.
- `SqliteTestDatabase`: a temporary SQLite file (no pooling, foreign keys
  on). `MigrateAsync()`, `CreateRepository(dataSource?)`, `ExecuteAsync(sql)`
  for setup that has no repository method, `CountAsync(table)`. Create one
  per test class instance and dispose it.
- `MySqlTestDatabase.CreateAsync()`: a throwaway `excollab_test_<guid>`
  database on the server in `EXCOLLAB_TEST_MYSQL`, dropped on dispose. Mark
  its tests `[MySqlFact]` so they skip when the variable is unset.
- `BoardRepositoryScenarios` (`Infra/Repositories/`): repository behaviour
  that must hold on **every** database, written once against
  `IBoardRepository`. Its members are imported globally, so `T0`,
  `Element(...)`, `CreateBoardAsync(...)` and `SearchNamesAsync(...)` work
  in any test. Each scenario gets a one-line forwarder in
  `BoardRepositoryTests` and in `MySql/MySqlBoardRepositoryTests`.
- `FlakyDataSource(inner, exception, failures)`: fails the first `failures`
  connection opens with `exception` and counts `Attempts`. Use it for retry
  tests with a real driver exception (`new SqliteException("busy", 5)`).

## 3. Rules

- `ApiFactory` keeps `UseEnvironment("Testing")`. In `Development`,
  user-secrets override the test settings and tests would write to a real
  database.
- Use `[Theory]` for the same check with other input, and a separate `[Fact]`
  for different behaviour.
- Convergence tests apply the same updates in several orders, with
  duplicates, and assert an identical final state.
- Never assert on log output or Swagger.
- Do not change production code only to make it testable without saying so.

## 4. Verify

```bash
dotnet test backend/src/ExCollab.slnx
```

A change to SQL, migrations or search also runs the MySQL tests against the
dev container. Leave the container running afterwards: the user keeps it up
to save time.

```bash
docker compose -f dev-compose.yml up -d mysql
EXCOLLAB_TEST_MYSQL="Server=localhost;User ID=root;Password=excollab-root" \
    dotnet test backend/src/ExCollab.slnx
```

In PowerShell, set `$env:EXCOLLAB_TEST_MYSQL = "..."` first. MariaDB uses
the same tests: point the variable at a MariaDB server (for example
`mariadb:11.4` on port 3307). Report how many tests were skipped: a run
where the MySQL tests were skipped proves nothing about MySQL.

For a bug fix, undo the fix once and check that the new test fails. Then run
the `style-check` skill.
