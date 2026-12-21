#!/usr/bin/env bash
# Builds the solution, in Release configuration unless told otherwise.
#
#   scripts/build.sh [--configuration <Release|Debug>] [--no-install] [<dotnet build argument>...]
set -euo pipefail

# shellcheck source=lib/dotnet-env.sh
. "$(dirname "${BASH_SOURCE[0]}")/lib/dotnet-env.sh"

configuration="Release"
allow_install=1
arguments=()

while [[ "$#" -gt 0 ]]; do
    case "$1" in
        --configuration)
            configuration="${2:?--configuration expects Release or Debug}"
            shift 2
            ;;
        --no-install)
            allow_install=0
            shift
            ;;
        *)
            arguments+=("$1")
            shift
            ;;
    esac
done

scruffy_ensure_dotnet "$allow_install"

dotnet build "$(scruffy_repo_root)/Scruffy.sln" -c "$configuration" --verbosity minimal ${arguments[@]+"${arguments[@]}"}
