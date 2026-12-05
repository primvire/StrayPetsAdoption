#!/bin/sh
set -eu

# Railway tells the app which port to listen on through PORT.
export ASPNETCORE_HTTP_PORTS="${PORT:-8080}"
export HOME=/home/app

if ! mountpoint -q "$Storage__Root"; then
    echo "WARNING: no volume is mounted at $Storage__Root. Uploads and sign-in keys will be lost on the next deployment." >&2
fi

if [ "$(id -u)" = "0" ]; then
    mkdir -p "$Storage__Root"
    # Railway mounts volumes as root. Changing only what is not ours yet keeps restarts fast.
    find "$Storage__Root" ! -user "$APP_UID" -exec chown -h "$APP_UID:$APP_UID" {} +
    exec setpriv --reuid="$APP_UID" --regid="$APP_UID" --clear-groups dotnet StrayPetsAdoption.Web.dll
fi

exec dotnet StrayPetsAdoption.Web.dll
