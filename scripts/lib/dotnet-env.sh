#!/usr/bin/env bash
# Shared .NET helper for the repository scripts. Source this file, do not execute it.

SCRUFFY_DOTNET_MAJOR=11
SCRUFFY_DOTNET_ROOT="$HOME/.dotnet"

# Prints the absolute path of the repository root.
scruffy_repo_root()
{
    (cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
}

# Succeeds when the dotnet on PATH has an SDK of the required major version.
scruffy_has_sdk()
{
    command -v dotnet > /dev/null 2>&1 && dotnet --list-sdks 2> /dev/null | grep "^${SCRUFFY_DOTNET_MAJOR}\." > /dev/null
}

# Downloads and runs the official .NET installer.
scruffy_install_sdk()
{
    local installer
    local status=0

    installer="$(mktemp)"

    curl -fsSL --proto '=https' --proto-redir '=https' https://dot.net/v1/dotnet-install.sh -o "$installer" \
        && bash "$installer" --channel "${SCRUFFY_DOTNET_MAJOR}.0" --install-dir "$SCRUFFY_DOTNET_ROOT" >&2 \
        || status=1

    rm -f "$installer"

    return "$status"
}

# Puts the required SDK on PATH.
#
#   scruffy_ensure_dotnet <allow installation: 0|1>
scruffy_ensure_dotnet()
{
    if scruffy_has_sdk; then
        return 0
    fi

    if [[ -x "$SCRUFFY_DOTNET_ROOT/dotnet" ]]; then
        export DOTNET_ROOT="$SCRUFFY_DOTNET_ROOT"
        export PATH="$SCRUFFY_DOTNET_ROOT:$PATH"

        if scruffy_has_sdk; then
            return 0
        fi
    fi

    if [[ "$1" -eq 0 ]]; then
        echo "No .NET ${SCRUFFY_DOTNET_MAJOR} SDK found and --no-install was given." >&2

        return 2
    fi

    echo "Installing the .NET ${SCRUFFY_DOTNET_MAJOR} SDK into ${SCRUFFY_DOTNET_ROOT}" >&2

    if ! scruffy_install_sdk; then
        echo "The .NET SDK could not be installed." >&2

        return 2
    fi

    export DOTNET_ROOT="$SCRUFFY_DOTNET_ROOT"
    export PATH="$SCRUFFY_DOTNET_ROOT:$PATH"

    scruffy_has_sdk
}
