# Scruffy — Agent Instructions

Scruffy is a Discord bot and a web application for a Guild Wars 2 guild: raid appointments, registrations and line-ups, guild ranks and points, a calendar, and DPS report analysis. These instructions apply to every agent and every contributor.

## Language

Everything is English: code, comments, documentation, commit messages, issues, pull requests, reviews, and every agent's chat replies, whatever language the user writes in.

The one exception is text a user of the bot or the web application reads. It is German and lives in `Scruffy.Data/Resources/Languages/de-DE.json`, in a group named after the class that uses it. The code passes an English fallback: `LocalizationGroup.GetText("Key", "English fallback")`. A new text needs both. Names and descriptions of slash commands and their parameters are not localized; they are English in the attributes, for example `[SlashCommand("roles", "Manage your prepared raid roles")]`.

## Build, test, format

Use the scripts instead of hand-written `dotnet` calls. They need Bash (Git Bash on Windows) and install .NET 11 into `$HOME/.dotnet` when it is missing; `--no-install` prevents that.

```shell
scripts/build.sh                       # Release build of the solution, with all analyzers
scripts/test.sh                        # all automated tests
scripts/test.sh --project services --filter "FullyQualifiedName~LocalizationServiceTests"
scripts/format.sh <path>...            # format C# files or directories; --check only reports
```

Before a change is complete:

1. Format the C# files you changed, and only those.
2. The Release build has no errors and no new warnings.
3. All tests pass.

`Scruffy.ManualTesting` is a developer playground, not a test suite. It connects to a real database and Discord. Never run it.

## Where code belongs

| Project | Responsibility |
|---|---|
| `Scruffy.Commands` | Discord slash commands, message components, and modals. Thin: each one calls a command handler. |
| `Scruffy.Services` | Business logic, grouped by area (`Raid`, `Guild`, `Calendar`, `GuildWars2`, ...), including command handlers, Discord dialogs, and scheduled jobs |
| `Scruffy.Data` | EF Core entities (`Entity/Tables`), repositories (`Entity/Repositories`), migrations, enumerations, JSON models, and resources |
| `Scruffy.WebApp` | Blazor web application: pages and controls under `Components`, view data under `DTOs` |
| `Scruffy.ServiceHosts.Discord` | Host process of the Discord bot |
| `tests/Scruffy.*.Test` | Automated tests, one project per tested assembly |
| `libs` | Third-party binaries that are referenced directly. Do not change them. |

- A typical bot feature runs through a command module in `Scruffy.Commands`, a `*CommandHandler` in `Scruffy.Services`, and a repository from `RepositoryFactory.GetRepository<T>()`.
- `ServiceProviderContainer` registers classes derived from `LocatedServiceBase`, `SingletonLocatedServiceBase`, `DialogElementBase`, and `LocatedAsyncJob` by itself. Register anything else there by hand.
- Settings named `SCRUFFY_*` are rows of the `CoreConfigurations` database table, read with `ConfigurationService.GetEntry`, which returns an empty string for a missing row. Only the database connection (`SCRUFFY_DB_*`) and `SCRUFFY_MAINTENANCE_MODE` are environment variables.

## Code style

The analyzers and the formatter enforce most of the style, so follow the surrounding code and let them check it. What they expect most often:

- Members are grouped in regions that are closed by name: `#region Methods` ... `#endregion // Methods`. Members implementing or overriding a base type sit in a region named after that type.
- Every type and member has XML documentation, always with a multi-line `<summary>`; overrides use `/// <inheritdoc/>`.
- Write `== false` instead of the `!` operator.
- Await with `.ConfigureAwait(false)`. In Blazor components, follow the component you are changing.
- C# files end without a trailing newline.
- The opening brace of a switch expression or an object initializer goes on its own line, below the expression:

  ```csharp
  return status switch
         {
             RaidParticipationStatus.Played => 1.0,
             _ => 0.0
         };

  var user = new RaidCommitUserDTO
             {
                 Status = RaidParticipationStatus.Played
             };
  ```

## Tests

- Tests use MSTest and cover logic that needs neither a database nor Discord. Prefer several small tests over one large one.
- Fix a bug by writing a failing test first when the logic can be tested. If it cannot, say so in the pull request instead of building a large mock setup.
- `Scruffy.Commands` and `Scruffy.ServiceHosts.Discord` have no test project, because they contain almost only Discord wiring. Add one when there is logic worth testing.

## Guard rails

- **A push to `main` is a release.** It publishes the `latest` Docker images. Work on a branch; only the maintainer merges.
- **Nothing applies migrations automatically.** A pull request with an EF Core migration says so prominently, because the maintainer has to update the database by hand. Migrations are named `Update<number>`, counting up. Never edit an existing one.
- **Never commit secrets**: no tokens, passwords, connection strings, or `Docker.env` files. Name every new setting in the pull request description, without its value, because the maintainer has to add it to the database by hand.
- **Never get to green by hiding a problem**: no disabled tests, no weakened assertions, no new analyzer suppressions or ruleset changes.
- **Stay in scope.** Mention unrelated problems you find; do not fix them along the way.

## Pull requests

Follow `.github/PULL_REQUEST_TEMPLATE.md`, keep the description short, and link the issue with `Closes #<number>`. Do not list locally executed tests; CI reports them.
