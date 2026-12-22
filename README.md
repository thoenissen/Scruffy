# Scruffy

Scruffy is a Discord bot with a web application for a Guild Wars 2 guild. It manages raid appointments and line-ups, guild ranks and points, a calendar, and DPS reports.

## Monitoring

The bot and the web application export logs, traces, and metrics via OpenTelemetry (OTLP over gRPC). [resources/grafana/scruffy.json](resources/grafana/scruffy.json) is a Grafana dashboard for them; import it and select the Loki, Tempo, and Prometheus (Mimir) data sources. It expects that Loki and Mimir receive the data via OTLP with their default attribute mapping, and that Mimir provides `target_info`.

## Development

The solution targets .NET 11. The scripts run in Bash (Git Bash on Windows) and install the SDK if it is missing.

```shell
scripts/build.sh           # build the solution
scripts/test.sh            # run the automated tests
scripts/format.sh <path>   # format C# files
```

Project structure, conventions, and rules for contributors and AI agents are described in [AGENTS.md](AGENTS.md).

Bugs, features, and maintenance tasks are tracked as [issues](https://github.com/thoenissen/Scruffy/issues). In Claude Code, `/squad <issue>` implements an issue and opens a pull request.
