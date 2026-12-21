#!/usr/bin/env bash
# Formats C# files or directories with the Reihitsu formatter pinned in .config/dotnet-tools.json.
#
#   scripts/format.sh [--check] [--no-install] <path>...
set -euo pipefail

# shellcheck source=lib/dotnet-env.sh
. "$(dirname "${BASH_SOURCE[0]}")/lib/dotnet-env.sh"

allow_install=1
options=()
paths=()

for argument in "$@"; do
    case "$argument" in
        --no-install) allow_install=0 ;;
        -*) options+=("$argument") ;;
        *)
            if [[ ! -e "$argument" ]]; then
                echo "Path not found: $argument" >&2
                exit 2
            fi

            paths+=("$(cd "$(dirname "$argument")" && pwd)/$(basename "$argument")")
            ;;
    esac
done

if [[ "${#paths[@]}" -eq 0 ]]; then
    echo "format.sh expects at least one path." >&2
    exit 2
fi

scruffy_ensure_dotnet "$allow_install"

# The local tool is resolved from the working directory
cd "$(scruffy_repo_root)"

# The formatter may target an older runtime than the installed one
export DOTNET_ROLL_FORWARD=LatestMajor

dotnet tool restore > /dev/null

# Without --force, the formatter asks for confirmation above 25 files, which fails without a terminal
dotnet tool run reihitsu-format -- --force ${options[@]+"${options[@]}"} "${paths[@]}"
