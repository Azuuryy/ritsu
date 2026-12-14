#!/bin/bash
# Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
#
# Replaces an installed Ritsu.app with the one in a release archive.
# Usage: ritsu-mac-update.sh <pid> <archive.zip> <path to Ritsu.app>
# Exit status 0 means the application was replaced. Any other status means
# the installed application was left as it was (restored if a move failed).
#
# Only the temporary directory created by this script and the
# Ritsu.app.previous it moves aside are ever removed.
# RITSU_MAC_WAIT_LIMIT overrides the 60 second wait for the process (tests).

set -u

fail() {
    echo "ritsu-mac-update: $*" >&2
    exit 1
}

if [ "$#" -ne 3 ]; then
    echo "usage: ritsu-mac-update.sh <pid> <archive.zip> <path to Ritsu.app>" >&2
    exit 2
fi

PID=$1
ARCHIVE=$2
APP=${3%/}
WAIT_LIMIT=${RITSU_MAC_WAIT_LIMIT:-60}
PREV="$APP.previous"
PARENT=$(dirname -- "$APP")
WORK=

case $PID in
    ''|*[!0-9]*) fail "invalid process id: $PID" ;;
esac

case $ARCHIVE in
    -*) ARCHIVE=./$ARCHIVE ;;
esac

[ -f "$ARCHIVE" ] || fail "archive not found: $ARCHIVE"
[ -d "$PARENT" ] && [ -w "$PARENT" ] || fail "cannot write to $PARENT"

HAD_OLD=0
if [ -e "$APP" ]; then
    [ -d "$APP" ] || fail "not an application directory: $APP"
    if [ -e "$PREV" ] || [ -L "$PREV" ]; then
        fail "$PREV already exists; nothing was changed"
    fi
    HAD_OLD=1
fi

if command -v ditto >/dev/null 2>&1; then
    EXTRACTOR=ditto
elif command -v unzip >/dev/null 2>&1; then
    EXTRACTOR=unzip
else
    fail "neither ditto nor unzip is available"
fi

cleanup() {
    if [ -n "$WORK" ] && [ -d "$WORK" ]; then
        rm -rf -- "$WORK"
    fi
}
trap cleanup EXIT

# Wait for Ritsu to quit before touching the application.
waited=0
while kill -0 "$PID" 2>/dev/null; do
    if [ "$waited" -ge "$WAIT_LIMIT" ]; then
        fail "Ritsu (pid $PID) did not quit within ${WAIT_LIMIT}s; nothing was changed"
    fi
    sleep 1
    waited=$((waited + 1))
done

# The temporary directory sits beside the application so that the final move
# stays on the same volume (a rename, not a copy).
WORK=$(mktemp -d "$PARENT/.ritsu-update.XXXXXX") || fail "cannot create a temporary directory in $PARENT"
EXTRACT_DIR="$WORK/extract"
mkdir -- "$EXTRACT_DIR" || fail "cannot create $EXTRACT_DIR"

if [ "$EXTRACTOR" = ditto ]; then
    ditto -x -k "$ARCHIVE" "$EXTRACT_DIR" || fail "could not extract $ARCHIVE"
else
    unzip -q "$ARCHIVE" -d "$EXTRACT_DIR" || fail "could not extract $ARCHIVE"
fi

NEW_APP=
COUNT=0
for candidate in "$EXTRACT_DIR"/*/Ritsu.app; do
    if [ -d "$candidate" ]; then
        NEW_APP=$candidate
        COUNT=$((COUNT + 1))
    fi
done
[ "$COUNT" -eq 1 ] || fail "the archive must contain exactly one */Ritsu.app"
[ -f "$NEW_APP/Contents/MacOS/ritsu" ] || fail "the archive's Ritsu.app has no Contents/MacOS/ritsu"

chmod +x -- "$NEW_APP/Contents/MacOS/ritsu" || fail "cannot make the new binary executable"

if [ "$HAD_OLD" -eq 1 ]; then
    mv -- "$APP" "$PREV" || fail "could not move the current Ritsu.app aside; nothing was changed"
fi

if ! mv -- "$NEW_APP" "$APP"; then
    if [ "$HAD_OLD" -eq 1 ]; then
        if mv -- "$PREV" "$APP"; then
            fail "could not install the new Ritsu.app; the previous version was restored"
        fi
        fail "could not install the new Ritsu.app and could not restore the previous version; it is at $PREV"
    fi
    fail "could not install the new Ritsu.app"
fi

if [ "$HAD_OLD" -eq 1 ]; then
    rm -rf -- "$PREV" || echo "ritsu-mac-update: warning: could not remove $PREV" >&2
fi
rm -rf -- "$WORK"
WORK=

if [ -d "$APP" ]; then
    open "$APP" || echo "ritsu-mac-update: warning: could not relaunch Ritsu" >&2
fi

exit 0
