#!/usr/bin/env bash
# Runs the automated tests: every test project of the solution, or the one --project names.
#
#   scripts/test.sh [--project <data|services|webapp>] [--filter <expression>]
#                   [--configuration <Release|Debug>] [--no-build] [--no-install]
set -euo pipefail

# shellcheck source=lib/dotnet-env.sh
. "$(dirname "${BASH_SOURCE[0]}")/lib/dotnet-env.sh"

configuration="Release"
allow_install=1
filtered=0
target="Scruffy.sln"
arguments=()

while [[ "$#" -gt 0 ]]; do
    case "$1" in
        --project)
            case "${2:-}" in
                data) target="tests/Scruffy.Data.Test/Scruffy.Data.Test.csproj" ;;
                services) target="tests/Scruffy.Services.Test/Scruffy.Services.Test.csproj" ;;
                webapp) target="tests/Scruffy.WebApp.Test/Scruffy.WebApp.Test.csproj" ;;
                *)
                    echo "--project expects data, services, or webapp." >&2
                    exit 2
                    ;;
            esac
            shift 2
            ;;
        --filter)
            filtered=1
            arguments+=("--filter" "${2:?--filter expects an expression}")
            shift 2
            ;;
        --configuration)
            configuration="${2:?--configuration expects Release or Debug}"
            shift 2
            ;;
        --no-build)
            arguments+=("--no-build")
            shift
            ;;
        --no-install)
            allow_install=0
            shift
            ;;
        *)
            echo "Unknown argument: $1" >&2
            exit 2
            ;;
    esac
done

scruffy_ensure_dotnet "$allow_install"

log="$(mktemp)"
trap 'rm -f "$log"' EXIT

dotnet test "$(scruffy_repo_root)/$target" -c "$configuration" --verbosity minimal ${arguments[@]+"${arguments[@]}"} | tee "$log"

# dotnet test succeeds when a filter matches nothing, which would hide a typo
if [[ "$filtered" -eq 1 ]] && ! grep "Passed! " "$log" > /dev/null; then
    echo "The filter matched no test." >&2
    exit 1
fi
